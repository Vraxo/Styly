using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Styly.Testing;

/// <summary>
/// One xUnit1051 diagnostic location, as reported in a SARIF error log.
/// <see cref="CharOffset"/> is -1 when the log only carries line/column
/// region fields; the span is then computed from those against the file text.
/// </summary>
public sealed record CancellationTokenFixSite(
    string FilePath,
    int CharOffset,
    int CharLength,
    int StartLine = 0,
    int StartColumn = 0,
    int EndLine = 0,
    int EndColumn = 0);

/// <summary>Outcome of applying the native rewrite to one file.</summary>
public sealed record TokenFixFileResult(int FixedCount, int SkippedNamedArguments, int SkippedUnmatched);

/// <summary>Outcome of a text rewrite, including skip reasons.</summary>
public sealed record TokenRewriteResult(string Text, int FixedCount, int SkippedNamedArguments, int SkippedUnmatched);

/// <summary>
/// Conservative native fallback for xUnit1051 ("pass
/// <c>TestContext.Current.CancellationToken</c>").
///
/// <c>styly fix</c> first asks the project's xunit code fix via
/// <c>dotnet format analyzers</c>, which batch-applies fixes through the
/// fixer's FixAllProvider. xunit's fixer has repeatedly been observed to
/// leave every xUnit1051 finding unchanged that way ("Unable to fix
/// xUnit1051" at normal verbosity; whether it applies depends on the
/// referenced xunit.analyzers version and SDK). When findings remain, the
/// diagnostic operation builds the affected project with a SARIF error log
/// to get exact invocation spans and applies this rewrite:
///
/// - an explicit <c>default</c>/<c>default(CancellationToken)</c> token
///   argument is replaced with the test token (keeping any argument name);
/// - an omitted token gets the test token appended positionally, but only
///   when every existing argument is positional — with named arguments the
///   token parameter's name cannot be known syntactically, so those call
///   sites are left reported for an IDE/hand fix instead of guessing.
///
/// The token is written fully qualified (<c>Xunit.TestContext...</c>) so the
/// edited file does not need a <c>using Xunit;</c> for the fix to compile.
/// </summary>
public static class TestCancellationTokenFixer
{
    public const string TokenExpression = "Xunit.TestContext.Current.CancellationToken";

    private static readonly HashSet<string> KnownTokenParameterNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "cancellationToken", "ct", "token", "cancellation"
    };

    /// <summary>
    /// Extracts xUnit1051 invocation spans from SARIF error-log JSON.
    /// Results with neither character offsets nor a start line are skipped.
    /// </summary>
    public static IReadOnlyList<CancellationTokenFixSite> ParseSarif(string? sarifJson)
    {
        if (string.IsNullOrWhiteSpace(sarifJson))
            return [];

        try
        {
            using JsonDocument document = JsonDocument.Parse(sarifJson);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("runs", out JsonElement runs)
                || runs.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            List<CancellationTokenFixSite> sites = [];
            foreach (JsonElement run in runs.EnumerateArray())
            {
                if (run.ValueKind != JsonValueKind.Object
                    || !run.TryGetProperty("results", out JsonElement results)
                    || results.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }

                foreach (JsonElement result in results.EnumerateArray())
                {
                    if (!IsXUnit1051(result))
                        continue;

                    CancellationTokenFixSite? site = ReadSite(result);
                    if (site is not null)
                        sites.Add(site);
                }
            }

            return sites.Distinct().ToArray();
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
        {
            return [];
        }
    }

    /// <summary>
    /// Rewrites the invocations at the given spans in <paramref name="sourceText"/>.
    /// Spans are processed from the end of the file backwards (innermost
    /// first for nested invocations sharing a start), so earlier spans stay
    /// valid; spans fully inside an already-edited invocation are adjusted
    /// by the accumulated length delta. Returns the new text and how many
    /// call sites were rewritten.
    /// </summary>
    public static (string Text, int FixedCount) Rewrite(string sourceText, IEnumerable<(int Start, int Length)> spans)
    {
        TokenRewriteResult result = RewriteDetailed(sourceText, spans);
        return (result.Text, result.FixedCount);
    }

    /// <summary>Like <see cref="Rewrite"/>, but also reports why spans were skipped.</summary>
    public static TokenRewriteResult RewriteDetailed(string sourceText, IEnumerable<(int Start, int Length)> spans)
    {
        List<(int Start, int Length)> ordered = spans
            .Where(span => span.Start >= 0 && span.Length > 0 && span.Start + span.Length <= sourceText.Length)
            .Distinct()
            .OrderByDescending(span => span.Start)
            .ThenBy(span => span.Length)
            .ToList();

        List<(int Start, int Length, int Delta)> applied = [];
        string text = sourceText;
        int fixedCount = 0;
        int skippedNamedArguments = 0;
        int skippedUnmatched = 0;
        foreach ((int start, int length) in ordered)
        {
            int adjustedLength = length + applied
                .Where(edit => edit.Start >= start && edit.Start < start + length)
                .Sum(edit => edit.Delta);
            if (adjustedLength <= 0 || start + adjustedLength > text.Length)
            {
                skippedUnmatched++;
                continue;
            }

            SyntaxTree tree = CSharpSyntaxTree.ParseText(text);
            // For Assert.True(task.Wait(...)), the argument and the inner
            // invocation have identical spans. FindNode's default tie-break
            // picks the outer ArgumentSyntax, which is not the reported call.
            SyntaxNode? node = tree.GetRoot().FindNode(
                new TextSpan(start, adjustedLength), getInnermostNodeForTie: true);
            if (node is not InvocationExpressionSyntax invocation
                || invocation.Span.Start != start
                || invocation.Span.Length != adjustedLength)
            {
                skippedUnmatched++;
                continue;
            }

            (InvocationExpressionSyntax? rewritten, bool namedArgumentSkip) = RewriteInvocation(invocation);
            if (rewritten is null)
            {
                if (namedArgumentSkip)
                    skippedNamedArguments++;
                else
                    skippedUnmatched++;

                continue;
            }

            string replacement = rewritten.ToString();
            int delta = replacement.Length - adjustedLength;
            text = text[..start] + replacement + text[(start + adjustedLength)..];
            applied.Add((start, length, delta));
            fixedCount++;
        }

        return new(text, fixedCount, skippedNamedArguments, skippedUnmatched);
    }

    /// <summary>
    /// Applies <see cref="RewriteDetailed"/> to one file on disk, resolving
    /// each site's span from its character offset when present and from its
    /// line/column region otherwise. A file that cannot be decoded safely
    /// reports all sites as unmatched.
    /// </summary>
    public static TokenFixFileResult ApplyToFile(string filePath, IReadOnlyList<CancellationTokenFixSite> sites)
    {
        TokenFixFileResult unmatched = new(0, 0, sites.Count);
        if (sites.Count == 0 || !File.Exists(filePath))
            return unmatched;

        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(filePath);
        }
        catch (IOException)
        {
            return unmatched;
        }

        if (!TryDecode(bytes, out string text, out Encoding encoding))
            return unmatched;

        SourceText sourceText = SourceText.From(text);
        List<(int Start, int Length)> spans = [];
        int unresolved = 0;
        foreach (CancellationTokenFixSite site in sites)
        {
            if (TryResolveSpan(sourceText, site, out (int Start, int Length) span))
                spans.Add(span);
            else
                unresolved++;
        }

        TokenRewriteResult result = RewriteDetailed(text, spans);
        if (result.FixedCount > 0 && result.Text != text)
            File.WriteAllText(filePath, result.Text, encoding);

        return new(result.FixedCount, result.SkippedNamedArguments, result.SkippedUnmatched + unresolved);
    }

    private static bool TryResolveSpan(SourceText text, CancellationTokenFixSite site, out (int Start, int Length) span)
    {
        span = (-1, 0);
        if (site.CharOffset >= 0 && site.CharLength > 0)
        {
            if (site.CharOffset + site.CharLength > text.Length)
                return false;

            span = (site.CharOffset, site.CharLength);
            return true;
        }

        if (site.StartLine < 1)
            return false;

        int startColumn = site.StartColumn > 0 ? site.StartColumn : 1;
        int endLine = site.EndLine > 0 ? site.EndLine : site.StartLine;
        if (site.StartLine > text.Lines.Count || endLine > text.Lines.Count)
            return false;

        int start = text.Lines[site.StartLine - 1].Start + (startColumn - 1);
        int end;
        if (site.EndColumn > 0)
        {
            // SARIF endColumn points just past the last character of the region.
            end = text.Lines[endLine - 1].Start + (site.EndColumn - 1);
        }
        else if (site.CharLength > 0)
        {
            end = start + site.CharLength;
        }
        else
        {
            return false;
        }

        if (start < 0 || end <= start || end > text.Length)
            return false;

        span = (start, end - start);
        return true;
    }

    /// <summary>
    /// Whether <paramref name="filePath"/> is covered by <c>--include</c>
    /// entries (workspace-relative paths, absolute paths, or globs, as
    /// resolved for <c>dotnet format --include</c>). Empty includes allow all files.
    /// </summary>
    public static bool IsIncluded(string filePath, IReadOnlyList<string> includes)
    {
        if (includes.Count == 0)
            return true;

        string normalizedFile;
        try
        {
            normalizedFile = Path.GetFullPath(filePath).Replace('\\', '/');
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            normalizedFile = filePath.Replace('\\', '/');
        }

        foreach (string rawInclude in includes)
        {
            if (string.IsNullOrWhiteSpace(rawInclude))
                continue;

            string include = rawInclude.Trim().Replace('\\', '/');
            if (Path.IsPathFullyQualified(rawInclude))
            {
                if (string.Equals(normalizedFile, include, StringComparison.OrdinalIgnoreCase))
                    return true;

                continue;
            }

            if (include.Contains('*') || include.Contains('?'))
            {
                if (Regex.IsMatch(normalizedFile, GlobToRegex(include), RegexOptions.IgnoreCase))
                    return true;

                continue;
            }

            string suffix = include.TrimStart('/');
            if (string.Equals(normalizedFile, suffix, StringComparison.OrdinalIgnoreCase)
                || normalizedFile.EndsWith("/" + suffix, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static (InvocationExpressionSyntax? Node, bool NamedArgumentSkip) RewriteInvocation(InvocationExpressionSyntax invocation)
    {
        SeparatedSyntaxList<ArgumentSyntax> arguments = invocation.ArgumentList.Arguments;
        if (arguments.Any(argument => argument.Expression.ToString().Contains("TestContext.Current", StringComparison.Ordinal)))
            return (null, false);

        int placeholder = FindPlaceholderArgument(arguments);
        if (placeholder >= 0)
        {
            ExpressionSyntax tokenExpression = SyntaxFactory.ParseExpression(TokenExpression)
                .WithLeadingTrivia(arguments[placeholder].Expression.GetLeadingTrivia())
                .WithTrailingTrivia(arguments[placeholder].Expression.GetTrailingTrivia());
            ArgumentSyntax fixedArgument = arguments[placeholder].WithExpression(tokenExpression);
            // Rebuild the separated list around the replaced argument,
            // keeping the original separator (comma) tokens and their trivia.
            SeparatedSyntaxList<ArgumentSyntax> replacedArguments = SyntaxFactory.SeparatedList(
                arguments.Select((argument, index) => index == placeholder ? fixedArgument : argument),
                arguments.GetSeparators());
            return (invocation.WithArgumentList(
                invocation.ArgumentList.WithArguments(replacedArguments)), false);
        }

        // No token argument to replace. Appending a positional token is only
        // safe when every existing argument is positional: a named argument
        // would make a following positional argument a compile error
        // (CS8323), and the token parameter's name is not known here.
        if (arguments.Any(argument => argument.NameColon is not null))
            return (null, true);

        ArgumentSyntax tokenArgument = SyntaxFactory.Argument(SyntaxFactory.ParseExpression(TokenExpression));
        if (arguments.Count > 0)
            tokenArgument = tokenArgument.WithLeadingTrivia(SyntaxFactory.Whitespace(" "));

        return (invocation.WithArgumentList(invocation.ArgumentList.AddArguments(tokenArgument)), false);
    }

    private static int FindPlaceholderArgument(SeparatedSyntaxList<ArgumentSyntax> arguments)
    {
        // `default(CancellationToken)` identifies the token parameter by type.
        for (int i = 0; i < arguments.Count; i++)
        {
            ExpressionSyntax expression = arguments[i].Expression;
            if (expression.Kind() == SyntaxKind.DefaultExpression && IsCancellationTokenType(expression))
                return i;
        }

        int bareDefaultIndex = -1;
        int bareDefaultCount = 0;
        for (int i = 0; i < arguments.Count; i++)
        {
            if (arguments[i].Expression.Kind() != SyntaxKind.DefaultLiteralExpression)
                continue;

            bareDefaultCount++;
            bareDefaultIndex = i;
            string? name = arguments[i].NameColon?.Name.Identifier.Text;
            if (name is not null && KnownTokenParameterNames.Contains(name))
                return i;
        }

        // A lone trailing bare `default` is the token slot in practice; a
        // bare default elsewhere may belong to another parameter while the
        // token itself is omitted, so leave those call sites alone.
        return bareDefaultCount == 1 && bareDefaultIndex == arguments.Count - 1 ? bareDefaultIndex : -1;
    }

    private static bool IsCancellationTokenType(ExpressionSyntax expression)
    {
        string text = expression.ToString().Trim();
        int open = text.IndexOf('(');
        int close = text.LastIndexOf(')');
        if (open < 0 || close <= open)
            return false;

        string type = text[(open + 1)..close].Trim();
        int leafStart = type.LastIndexOf('.') + 1;
        return string.Equals(type[leafStart..], "CancellationToken", StringComparison.Ordinal);
    }

    private static bool TryDecode(byte[] bytes, out string text, out Encoding encoding)
    {
        text = string.Empty;
        encoding = new UTF8Encoding(false, true);
        int offset = 0;
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            encoding = new UTF8Encoding(true, true);
            offset = 3;
        }
        else if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            encoding = Encoding.Unicode;
            offset = 2;
        }
        else if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
        {
            encoding = Encoding.BigEndianUnicode;
            offset = 2;
        }

        try
        {
            text = encoding.GetString(bytes, offset, bytes.Length - offset);
            return true;
        }
        catch (DecoderFallbackException)
        {
            return false;
        }
    }

    private static string GlobToRegex(string glob)
    {
        StringBuilder builder = new("^");
        // Include paths are workspace-relative; allow any directory prefix.
        builder.Append("(.*/)?");
        for (int i = 0; i < glob.Length; i++)
        {
            char c = glob[i];
            if (c == '*')
            {
                if (i + 1 < glob.Length && glob[i + 1] == '*')
                {
                    builder.Append(".*");
                    i++;
                }
                else
                {
                    builder.Append("[^/]*");
                }
            }
            else if (c == '?')
            {
                builder.Append("[^/]");
            }
            else
            {
                builder.Append(Regex.Escape(c.ToString()));
            }
        }

        builder.Append('$');
        return builder.ToString();
    }

    private static bool IsXUnit1051(JsonElement result)
    {
        if (result.ValueKind != JsonValueKind.Object)
            return false;

        if (result.TryGetProperty("ruleId", out JsonElement ruleId)
            && ruleId.ValueKind == JsonValueKind.String
            && string.Equals(ruleId.GetString(), "xUnit1051", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return result.TryGetProperty("rule", out JsonElement rule)
            && rule.ValueKind == JsonValueKind.Object
            && rule.TryGetProperty("id", out JsonElement id)
            && id.ValueKind == JsonValueKind.String
            && string.Equals(id.GetString(), "xUnit1051", StringComparison.OrdinalIgnoreCase);
    }

    private static CancellationTokenFixSite? ReadSite(JsonElement result)
    {
        if (!result.TryGetProperty("locations", out JsonElement locations)
            || locations.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (JsonElement location in locations.EnumerateArray())
        {
            if (location.ValueKind != JsonValueKind.Object)
                continue;

            // Roslyn's default error log is SARIF 1.0: both uri and
            // region live inside location.resultFile. SARIF 2.1 puts
            // region inside location.physicalLocation, alongside
            // artifactLocation.uri. Accept either layout.
            string? uri = null;
            JsonElement? region = null;
            if (location.TryGetProperty("physicalLocation", out JsonElement physical)
                && physical.ValueKind == JsonValueKind.Object)
            {
                uri = GetNestedString(physical, "artifactLocation", "uri");
                if (physical.TryGetProperty("region", out JsonElement physicalRegion)
                    && physicalRegion.ValueKind == JsonValueKind.Object)
                {
                    region = physicalRegion;
                }
            }

            if (location.TryGetProperty("resultFile", out JsonElement resultFile)
                && resultFile.ValueKind == JsonValueKind.Object)
            {
                uri ??= GetString(resultFile, "uri");
                if (region is null
                    && resultFile.TryGetProperty("region", out JsonElement resultRegion)
                    && resultRegion.ValueKind == JsonValueKind.Object)
                {
                    region = resultRegion;
                }
            }

            // Some third-party writers put the region on the location.
            if (region is null
                && location.TryGetProperty("region", out JsonElement locationRegion)
                && locationRegion.ValueKind == JsonValueKind.Object)
            {
                region = locationRegion;
            }

            if (string.IsNullOrWhiteSpace(uri) || region is null)
                continue;

            // Regions carry line/column fields (startColumn/endLine/
            // endColumn may be omitted per SARIF defaults); some producers
            // add charOffset/charLength. Keep whichever is present;
            // ApplyToFile resolves the span.
            int charOffset = GetInt(region.Value, "charOffset", -1);
            int charLength = GetInt(region.Value, "charLength", 0);
            int startLine = GetInt(region.Value, "startLine", 0);
            if (charOffset < 0 && startLine < 1)
                continue;

            string? path = NormalizeUri(uri);
            if (path is not null)
            {
                return new(
                    path,
                    charOffset,
                    charLength,
                    startLine,
                    GetInt(region.Value, "startColumn", 0),
                    GetInt(region.Value, "endLine", 0),
                    GetInt(region.Value, "endColumn", 0));
            }
        }

        return null;
    }

    private static string? GetString(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out JsonElement value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static string? GetNestedString(JsonElement element, string outerProperty, string innerProperty) =>
        element.TryGetProperty(outerProperty, out JsonElement outer)
        && outer.ValueKind == JsonValueKind.Object
            ? GetString(outer, innerProperty)
            : null;

    private static string? NormalizeUri(string uri)
    {
        string path = uri;
        if (path.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
        {
            path = Uri.TryCreate(uri, UriKind.Absolute, out Uri? fileUri) && fileUri.IsFile
                ? fileUri.LocalPath
                : path["file://".Length..];
        }

        path = Uri.UnescapeDataString(path);
        if (string.IsNullOrWhiteSpace(path))
            return null;

        // Keep relative URIs relative: the caller resolves them against
        // the project directory, not the process working directory.
        if (!Path.IsPathRooted(path))
            return path;

        try
        {
            return Path.GetFullPath(path);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    private static int GetInt(JsonElement element, string propertyName, int fallback) =>
        element.TryGetProperty(propertyName, out JsonElement value)
        && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt32(out int result)
            ? result
            : fallback;
}

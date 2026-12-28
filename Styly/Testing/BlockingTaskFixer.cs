using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using Styly.Diagnostics;

namespace Styly.Testing;

/// <summary>One xUnit1031 location from the analyzer's SARIF error log.</summary>
public sealed record BlockingTaskFixSite(
    string FilePath, int CharOffset, int CharLength,
    int StartLine = 0, int StartColumn = 0, int EndLine = 0, int EndColumn = 0);

/// <summary>Results of a conservative xUnit1031 rewrite in one file.</summary>
public sealed record BlockingTaskFixFileResult(int FixedCount, int SkippedCount);

/// <summary>
/// Rewrites supported xUnit1031 sites, never searching for suspicious code on
/// its own. A synchronous test is converted to async Task only when all its
/// reported sites can be handled together. The caller must rebuild and the
/// user must run tests: scheduling and timeout exception types may change.
/// </summary>
public static class BlockingTaskFixer
{
    private static readonly Regex WarningPattern = new(
        @"^[ \t]*(?:Warning:[ \t]*)?(?<file>[^\r\n]+?)\((?<line>\d+),(?<column>\d+)\):[ \t]*(?:warning|error)[ \t]+xUnit1031[ \t]*:",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Multiline);

    /// <summary>Only used to find affected projects; edits require SARIF spans.</summary>
    public static IReadOnlyList<(string FilePath, int Line, int Column)> ParseBuildWarnings(string output)
    {
        List<(string, int, int)> locations = [];
        foreach (Match match in WarningPattern.Matches(output))
        {
            if (int.TryParse(match.Groups["line"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int line)
                && int.TryParse(match.Groups["column"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int column)
                && line > 0 && column > 0)
            {
                locations.Add((match.Groups["file"].Value.Trim(), line, column));
            }
        }
        return locations.Distinct().ToArray();
    }

    public static IReadOnlyList<BlockingTaskFixSite> ParseSarif(string? sarifJson)
    {
        return DiagnosticSarif.Parse(sarifJson, "xUnit1031")
            .Select(site => new BlockingTaskFixSite(site.FilePath, site.CharOffset, site.CharLength,
                site.StartLine, site.StartColumn, site.EndLine, site.EndColumn))
            .ToArray();
    }

    /// <summary>Fix exactly the reported spans, preserving the file's BOM and encoding.</summary>
    public static BlockingTaskFixFileResult ApplyToFile(
        string filePath, IReadOnlyList<BlockingTaskFixSite> sites, bool supportsWaitAsync)
    {
        BlockingTaskFixSite[] distinct = [.. sites.Distinct()];
        if (distinct.Length == 0 || !DiagnosticSourceFile.TryRead(filePath, out string text, out Encoding encoding))
        {
            return new(0, distinct.Length);
        }

        SourceText source = SourceText.From(text);
        CompilationUnitSyntax root = CSharpSyntaxTree.ParseText(text).GetCompilationUnitRoot();
        Dictionary<MethodDeclarationSyntax, List<TextEdit>> plans = [];
        HashSet<MethodDeclarationSyntax> blockedMethods = [];
        foreach (BlockingTaskFixSite site in distinct)
        {
            if (!TryPlan(root, source, text, site, supportsWaitAsync,
                out MethodDeclarationSyntax? method, out TextEdit edit))
            {
                if (method is not null)
                {
                    blockedMethods.Add(method);
                }

                continue;
            }

            if (!plans.TryGetValue(method!, out List<TextEdit>? edits))
            {
                plans[method!] = edits = [];
            }

            edits.Add(edit);
        }

        List<TextEdit> accepted = [];
        int fixedCount = 0;
        foreach ((MethodDeclarationSyntax method, List<TextEdit> edits) in plans)
        {
            if (blockedMethods.Contains(method) || !CanRewriteMethod(method))
            {
                continue;
            }

            TextEdit[] sorted = [.. edits.OrderBy(edit => edit.Start)];
            if (sorted.Zip(sorted.Skip(1)).Any(pair => pair.First.End > pair.Second.Start))
            {
                continue;
            }

            accepted.AddRange(edits);
            if (!method.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.AsyncKeyword)))
            {
                string taskType = CanUseShortTask(root, method) ? "Task" : "global::System.Threading.Tasks.Task";
                accepted.Add(new(method.ReturnType.SpanStart, method.ReturnType.Span.Length,
                    $"async {taskType}"));
            }
            fixedCount += edits.Count;
        }

        if (fixedCount > 0)
        {
            StringBuilder updated = new(text);
            foreach (TextEdit edit in accepted.OrderByDescending(edit => edit.Start))
            {
                updated.Remove(edit.Start, edit.Length);
                updated.Insert(edit.Start, edit.Replacement);
            }
            File.WriteAllText(filePath, updated.ToString(), encoding);
        }

        return new(fixedCount, distinct.Length - fixedCount);
    }

    private static bool TryPlan(CompilationUnitSyntax root, SourceText source, string text,
        BlockingTaskFixSite site, bool supportsWaitAsync,
        out MethodDeclarationSyntax? method, out TextEdit edit)
    {
        method = null;
        edit = default;
        DiagnosticSite region = new(site.FilePath, site.CharOffset, site.CharLength,
            site.StartLine, site.StartColumn, site.EndLine, site.EndColumn);
        if (!DiagnosticSarif.TryResolveSpan(source, region, out TextSpan span))
        {
            return false;
        }

        SyntaxToken token = root.FindToken(span.Start);
        method = token.Parent?.AncestorsAndSelf().OfType<MethodDeclarationSyntax>().FirstOrDefault();
        if (method?.Body is null || !method.Body.Span.Contains(span)
            || token.SpanStart != span.Start
            || token.Parent is not IdentifierNameSyntax name
            || name.Parent is not MemberAccessExpressionSyntax member
            || !ReferenceEquals(member.Name, name)
            || HasUnsafeContext(member, method))
        {
            return false;
        }

        if (name.Identifier.ValueText == "Result")
        {
            if (span != name.Span || HasComment(member) || IsWithinNameof(member))
            {
                return false;
            }

            edit = new(member.SpanStart, member.Span.Length,
                AwaitedValue(member, member.Expression, text));
            return true;
        }

        if (member.Parent is not InvocationExpressionSyntax invocation
            || !ReferenceEquals(invocation.Expression, member)
            || span != TextSpan.FromBounds(name.SpanStart, invocation.Span.End)
            || IsWithinNameof(invocation))
        {
            return false;
        }

        if (name.Identifier.ValueText == "GetResult")
        {
            return TryPlanGetResult(text, invocation, member, out edit);
        }

        if (name.Identifier.ValueText != "Wait")
        {
            return false; // WaitAny/WaitAll and indirect awaiters stay reported.
        }

        string taskExpression = text[member.Expression.SpanStart..member.Expression.Span.End];
        SeparatedSyntaxList<ArgumentSyntax> args = invocation.ArgumentList.Arguments;
        if (args.Count == 0 && invocation.Parent is ExpressionStatementSyntax plainStatement
            && !HasComment(plainStatement))
        {
            edit = new(plainStatement.SpanStart, plainStatement.Span.Length, $"await {taskExpression};");
            return true;
        }

        if (!supportsWaitAsync || args.Any(arg => arg.NameColon is not null))
        {
            return false;
        }

        // After an xUnit1051 token fix, Wait(token) can be replaced only when
        // its void result is discarded. WaitAsync(token) needs net6.0+.
        if (args.Count == 1 && IsTestCancellationToken(args[0].Expression)
            && invocation.Parent is ExpressionStatementSyntax tokenStatement
            && !HasComment(tokenStatement))
        {
            edit = new(tokenStatement.SpanStart, tokenStatement.Span.Length,
                $"await {taskExpression}.WaitAsync{invocation.ArgumentList};");
            return true;
        }

        // Task.Wait(TimeSpan[, token]) returns bool; in Assert.True it means
        // "finish within the timeout". WaitAsync keeps the deadline and
        // cancellation but fails with TimeoutException instead of Assert.True.
        // Avoid Wait(int), branching on the bool, messages, and custom asserts.
        if (args.Count is not (1 or 2)
            || !IsTimeSpanFactory(args[0].Expression)
            || !TryGetAssertTrueStatement(invocation, out ExpressionStatementSyntax? statement)
            || statement is null || HasComment(statement))
        {
            return false;
        }

        edit = new(statement.SpanStart, statement.Span.Length,
            $"await {taskExpression}.WaitAsync{invocation.ArgumentList};");
        return true;
    }

    private static bool TryPlanGetResult(string text, InvocationExpressionSyntax invocation,
        MemberAccessExpressionSyntax member, out TextEdit edit)
    {
        edit = default;
        if (invocation.ArgumentList.Arguments.Count != 0
            || member.Expression is not InvocationExpressionSyntax getAwaiterCall
            || getAwaiterCall.Expression is not MemberAccessExpressionSyntax getAwaiter
            || getAwaiter.Name.Identifier.ValueText != "GetAwaiter"
            || getAwaiterCall.ArgumentList.Arguments.Count != 0
            || HasComment(invocation))
        {
            return false;
        }

        string task = text[getAwaiter.Expression.SpanStart..getAwaiter.Expression.Span.End];
        if (invocation.Parent is ExpressionStatementSyntax statement)
        {
            if (HasComment(statement))
            {
                return false;
            }

            edit = new(statement.SpanStart, statement.Span.Length, $"await {task};");
        }
        else
        {
            edit = new(getAwaiter.SpanStart, invocation.Span.End - getAwaiter.SpanStart,
                AwaitedValue(invocation, getAwaiter.Expression, text));
        }
        return true;
    }

    private static string AwaitedValue(ExpressionSyntax original, ExpressionSyntax task, string text)
    {
        string awaited = $"await {text[task.SpanStart..task.Span.End]}";
        // These are complete expression slots: (await ...) there introduces
        // SA1119, while an existing pair of parentheses already groups the
        // await. Keep grouping elsewhere: a following member access on the
        // awaited result, for example, requires it.
        bool ungrouped = original.Parent is ArgumentSyntax or ParenthesizedExpressionSyntax
            or EqualsValueClauseSyntax or IfStatementSyntax or WhileStatementSyntax
            || (original.Parent is AssignmentExpressionSyntax assignment
                && ReferenceEquals(assignment.Right, original));
        return ungrouped ? awaited : $"({awaited})";
    }

    private static bool CanUseShortTask(CompilationUnitSyntax root, MethodDeclarationSyntax method)
    {
        // Without a project semantic model we cannot assume implicit/global
        // usings, or introduce imports that might capture another Task type.
        // Prefer the idiomatic spelling when this file already imports the
        // namespace or has standard Task member usages in the same test class.
        if (root.DescendantNodes().OfType<UsingDirectiveSyntax>().Any(usingDirective =>
                usingDirective.Alias?.Name.Identifier.ValueText == "Task")
            || root.DescendantNodes().OfType<BaseTypeDeclarationSyntax>().Any(type =>
                type.Identifier.ValueText == "Task")
            || method.TypeParameterList?.Parameters.Any(parameter => parameter.Identifier.ValueText == "Task") == true
            || method.Ancestors().OfType<TypeDeclarationSyntax>().Any(type =>
                type.TypeParameterList?.Parameters.Any(parameter => parameter.Identifier.ValueText == "Task") == true))
        {
            return false;
        }

        bool imported = root.Usings.Concat(method.Ancestors().OfType<BaseNamespaceDeclarationSyntax>()
                .SelectMany(@namespace => @namespace.Usings))
            .Any(usingDirective => usingDirective.Alias is null
                && usingDirective.StaticKeyword.IsKind(SyntaxKind.None)
                && (usingDirective.Name?.ToString() is "System.Threading.Tasks" or "global::System.Threading.Tasks"));
        if (imported)
        {
            return true;
        }

        TypeDeclarationSyntax? containingType = method.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault();
        return containingType?.DescendantNodes().OfType<MemberAccessExpressionSyntax>().Any(access =>
            access.Expression is IdentifierNameSyntax { Identifier.ValueText: "Task" }
            && (access.Name.Identifier.ValueText is "CompletedTask" or "FromResult" or "Delay" or "WhenAll" or "WhenAny")) == true;
    }

    private static bool CanRewriteMethod(MethodDeclarationSyntax method)
    {
        // xUnit may recognize custom Fact derivatives semantically; without
        // symbols, only edit methods visibly attributed as Fact/Theory.
        if (!method.AttributeLists.SelectMany(list => list.Attributes).Any(attribute =>
                attribute.Name.ToString().Split('.').Last() is
                    "Fact" or "FactAttribute" or "Theory" or "TheoryAttribute")
            || method.Body is null || method.ExpressionBody is not null
            || method.ExplicitInterfaceSpecifier is not null
            || method.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.OverrideKeyword)
                || modifier.IsKind(SyntaxKind.VirtualKeyword) || modifier.IsKind(SyntaxKind.PartialKeyword)
                || modifier.IsKind(SyntaxKind.ExternKeyword) || modifier.IsKind(SyntaxKind.UnsafeKeyword))
            || method.ParameterList.Parameters.Any(parameter => parameter.Modifiers.Any(modifier =>
                modifier.IsKind(SyntaxKind.RefKeyword) || modifier.IsKind(SyntaxKind.OutKeyword)
                || modifier.IsKind(SyntaxKind.InKeyword)))
            || method.Body.DescendantNodes().OfType<LockStatementSyntax>().Any())
        {
            return false;
        }

        bool alreadyAsync = method.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.AsyncKeyword));
        if (alreadyAsync)
        {
            string type = method.ReturnType.ToString().Replace("global::", string.Empty, StringComparison.Ordinal);
            return type is "Task" or "System.Threading.Tasks.Task" or "ValueTask" or "System.Threading.Tasks.ValueTask";
        }

        return method.ReturnType is PredefinedTypeSyntax returnType
            && returnType.Keyword.IsKind(SyntaxKind.VoidKeyword);
    }

    private static bool HasUnsafeContext(SyntaxNode node, MethodDeclarationSyntax method)
    {
        for (SyntaxNode? parent = node.Parent; parent is not null && !ReferenceEquals(parent, method); parent = parent.Parent)
        {
            if (parent is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax
                or LockStatementSyntax or CatchFilterClauseSyntax or AttributeSyntax)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsWithinNameof(SyntaxNode node)
    {
        return node.Ancestors().OfType<InvocationExpressionSyntax>().Any(invocation =>
            invocation.Expression is IdentifierNameSyntax { Identifier.ValueText: "nameof" });
    }

    private static bool TryGetAssertTrueStatement(InvocationExpressionSyntax invocation,
        out ExpressionStatementSyntax? statement)
    {
        statement = null;
        if (invocation.Parent is not ArgumentSyntax argument
            || argument.NameColon is not null
            || argument.Parent is not ArgumentListSyntax argumentList
            || argumentList.Parent is not InvocationExpressionSyntax assertion
            || assertion.ArgumentList.Arguments.Count != 1
            || assertion.Expression.ToString() is not ("Assert.True" or "Xunit.Assert.True")
            || assertion.Parent is not ExpressionStatementSyntax outerStatement)
        {
            return false;
        }

        statement = outerStatement;
        return true;
    }

    private static bool IsTimeSpanFactory(ExpressionSyntax expression)
    {
        return expression is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax call }
        && (call.Expression.ToString() is "TimeSpan" or "System.TimeSpan" or "global::System.TimeSpan")
        && (call.Name.Identifier.ValueText is "FromDays" or "FromHours" or "FromMinutes"
            or "FromSeconds" or "FromMilliseconds" or "FromMicroseconds" or "FromTicks");
    }

    private static bool IsTestCancellationToken(ExpressionSyntax expression)
    {
        return expression.ToString() is "Xunit.TestContext.Current.CancellationToken"
            or "TestContext.Current.CancellationToken";
    }

    private static bool HasComment(SyntaxNode node)
    {
        return node.DescendantTrivia(descendIntoTrivia: true).Any(trivia =>
            trivia.SpanStart >= node.SpanStart && trivia.Span.End <= node.Span.End
            && (trivia.IsKind(SyntaxKind.SingleLineCommentTrivia)
                || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia)));
    }

    private readonly record struct TextEdit(int Start, int Length, string Replacement)
    {
        public int End => Start + Length;
    }
}

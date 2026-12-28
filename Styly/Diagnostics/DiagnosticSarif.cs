using System.Text.Json;
using Microsoft.CodeAnalysis.Text;

namespace Styly.Diagnostics;

/// <summary>A source location in a compiler/analyzer SARIF error log.</summary>
internal sealed record DiagnosticSite(
    string FilePath,
    int CharOffset,
    int CharLength,
    int StartLine = 0,
    int StartColumn = 0,
    int EndLine = 0,
    int EndColumn = 0);

internal static class DiagnosticSarif
{
    /// <summary>Read only the named diagnostic. Roslyn emits SARIF 1.0; other writers may emit 2.1.</summary>
    public static IReadOnlyList<DiagnosticSite> Parse(string? json, string ruleId)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("runs", out JsonElement runs)
                || runs.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            List<DiagnosticSite> sites = [];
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
                    if (!IsRule(result, ruleId))
                    {
                        continue;
                    }

                    DiagnosticSite? site = ReadSite(result);
                    if (site is not null)
                    {
                        sites.Add(site);
                    }
                }
            }
            return sites.Distinct().ToArray();
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
        {
            return [];
        }
    }

    /// <summary>Resolve an exact SARIF region. End columns are exclusive; reject stale or partial regions.</summary>
    public static bool TryResolveSpan(SourceText text, DiagnosticSite site, out TextSpan span)
    {
        span = default;
        if (site.CharOffset >= 0 && site.CharLength > 0)
        {
            if (site.CharOffset > text.Length - site.CharLength)
            {
                return false;
            }

            // If both location formats are available, make sure the offset
            // still points to the reported line/column in the current file.
            if (site.StartLine > 0 && site.StartColumn > 0)
            {
                TextLine line = text.Lines.GetLineFromPosition(site.CharOffset);
                if (line.LineNumber + 1 != site.StartLine
                    || site.CharOffset - line.Start + 1 != site.StartColumn)
                {
                    return false;
                }
            }

            span = new TextSpan(site.CharOffset, site.CharLength);
            return true;
        }

        if (site.StartLine < 1 || site.StartColumn < 1 || site.EndColumn < 1
            || site.StartLine > text.Lines.Count)
        {
            return false;
        }

        int endLineNumber = site.EndLine > 0 ? site.EndLine : site.StartLine;
        if (endLineNumber < site.StartLine || endLineNumber > text.Lines.Count)
        {
            return false;
        }

        TextLine startLine = text.Lines[site.StartLine - 1];
        TextLine endLine = text.Lines[endLineNumber - 1];
        long start = (long)startLine.Start + site.StartColumn - 1;
        long end = (long)endLine.Start + site.EndColumn - 1;
        if (start < startLine.Start || start >= startLine.End
            || end <= start || end > endLine.End)
        {
            return false;
        }

        span = TextSpan.FromBounds((int)start, (int)end);
        return true;
    }

    private static bool IsRule(JsonElement result, string ruleId)
    {
        if (result.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        if (string.Equals(GetString(result, "ruleId"), ruleId, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return result.TryGetProperty("rule", out JsonElement rule)
            && rule.ValueKind == JsonValueKind.Object
            && string.Equals(GetString(rule, "id"), ruleId, StringComparison.OrdinalIgnoreCase);
    }

    private static DiagnosticSite? ReadSite(JsonElement result)
    {
        if (!result.TryGetProperty("locations", out JsonElement locations)
            || locations.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (JsonElement location in locations.EnumerateArray())
        {
            if (location.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            // Roslyn's default ErrorLog is SARIF 1.0 (resultFile); SARIF
            // 2.1 places the region beside artifactLocation.
            string? uri = null;
            JsonElement? region = null;
            if (location.TryGetProperty("physicalLocation", out JsonElement physical)
                && physical.ValueKind == JsonValueKind.Object)
            {
                if (physical.TryGetProperty("artifactLocation", out JsonElement artifact)
                    && artifact.ValueKind == JsonValueKind.Object)
                {
                    uri = GetString(artifact, "uri");
                }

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
                if (region is null && resultFile.TryGetProperty("region", out JsonElement resultRegion)
                    && resultRegion.ValueKind == JsonValueKind.Object)
                {
                    region = resultRegion;
                }
            }

            if (region is null && location.TryGetProperty("region", out JsonElement locationRegion)
                && locationRegion.ValueKind == JsonValueKind.Object)
            {
                region = locationRegion;
            }

            if (string.IsNullOrWhiteSpace(uri) || region is null)
            {
                continue;
            }

            int charOffset = GetInt(region.Value, "charOffset", -1);
            int startLine = GetInt(region.Value, "startLine", 0);
            if (charOffset < 0 && startLine < 1)
            {
                continue;
            }

            string? file = NormalizeUri(uri);
            if (file is not null)
            {
                return new(file, charOffset, GetInt(region.Value, "charLength", 0),
                    startLine, GetInt(region.Value, "startColumn", 0),
                    GetInt(region.Value, "endLine", 0), GetInt(region.Value, "endColumn", 0));
            }
        }

        return null;
    }

    private static string? GetString(JsonElement element, string property)
    {
        return element.TryGetProperty(property, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() : null;
    }

    private static int GetInt(JsonElement element, string property, int fallback)
    {
        return element.TryGetProperty(property, out JsonElement value) && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt32(out int number) ? number : fallback;
    }

    private static string? NormalizeUri(string uri)
    {
        string path = uri;
        if (path.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
        {
            path = Uri.TryCreate(uri, UriKind.Absolute, out Uri? fileUri) && fileUri.IsFile
                ? fileUri.LocalPath : path["file://".Length..];
        }

        path = Uri.UnescapeDataString(path);
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        if (!Path.IsPathRooted(path))
        {
            return path;
        }

        try
        {
            return Path.GetFullPath(path);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }
}

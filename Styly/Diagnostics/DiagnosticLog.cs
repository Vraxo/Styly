using System.Text.RegularExpressions;

namespace Styly.Diagnostics;

public sealed record DiagnosticFinding(string Id, string Message);

public static class DiagnosticLog
{
    private static readonly Regex Pattern = new(
        @"^(?:Warning:\s*)?(?<finding>[^\r\n]*?\b(?:warning|error)\s+(?<id>CS\d+|CA\d+|NETSDK\d+|xUnit\d+)\s*:\s*[^\r\n]*)",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Multiline);

    public static IReadOnlyList<DiagnosticFinding> Parse(string log)
    {
        return Pattern.Matches(log)
            .Select(match => SupportedDiagnostics.Rules.TryGetValue(match.Groups["id"].Value, out var rule)
                ? new DiagnosticFinding(rule.Id, match.Groups["finding"].Value)
                : null)
            .OfType<DiagnosticFinding>()
            .Distinct()
            .ToArray();
    }
}

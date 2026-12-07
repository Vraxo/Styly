using System.Text.RegularExpressions;

namespace Styly.Diagnostics;

public sealed record DiagnosticFinding(string Id, string Message);

public static class DiagnosticLog
{
    private static readonly Regex Pattern = new(
        @"^(?:Warning:\s*)?(?<finding>[^\r\n]*?\b(?:warning|error)\s+(?<id>CS\d+|CA\d+|NETSDK\d+)\s*:\s*[^\r\n]*)",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Multiline);

    public static IReadOnlyList<DiagnosticFinding> Parse(string log)
    {
        return Pattern.Matches(log)
            .Select(match => new DiagnosticFinding(
                match.Groups["id"].Value.ToUpperInvariant(), match.Groups["finding"].Value))
            .Where(finding => SupportedDiagnostics.Rules.ContainsKey(finding.Id))
            .Distinct()
            .ToArray();
    }
}

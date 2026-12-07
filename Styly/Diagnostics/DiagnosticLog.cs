using System.Text.RegularExpressions;

namespace Styly.Diagnostics;

public sealed record DiagnosticFinding(string Id, string Message);

public static partial class DiagnosticLog
{
    [GeneratedRegex(@"^(?:Warning:\s*)?(?<finding>[^\r\n]*?\b(?:warning|error)\s+(?<id>CS\d+|CA\d+|NETSDK\d+)\s*:\s*[^\r\n]*)", RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex Pattern { get; }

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

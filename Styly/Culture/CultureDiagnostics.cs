using Styly.Diagnostics;

namespace Styly.Culture;

public static class CultureDiagnostics
{
    public static IEnumerable<DiagnosticAdvice> Rules =>
    [
        new("CA1305", "Choose an explicit IFormatProvider: invariant for machine-readable data, or the intended user culture for display. No culture is chosen automatically.", false),
        new("CA1310", "Choose an explicit StringComparison. Ordinal is suitable for identifiers, but may change culture-sensitive text behavior. No comparison is chosen automatically.", false)
    ];
}

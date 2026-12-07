using Styly.Diagnostics;

namespace Styly.Modifier;

public static class SealingDiagnostics
{
    public static DiagnosticAdvice Rule => new("CA1852",
        "Use the SDK analyzer/code fix to seal eligible internal types after project-wide inheritance analysis. Review reflection/proxy requirements before accepting changes.", true);
}

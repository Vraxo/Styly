using Styly.Diagnostics;

namespace Styly.ReturnType;

public static class ReturnTypeDiagnostics
{
    public static DiagnosticAdvice Rule => new("CA1859",
        "Use the SDK analyzer/code fix to narrow the type where supported. Review API and delegate compatibility; unsupported cases remain reported.", true);
}

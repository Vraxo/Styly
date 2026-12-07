using Styly.Diagnostics;

namespace Styly.Exceptions;

public static class ExceptionDiagnostics
{
    public static DiagnosticAdvice Rule => new("CA2201",
        "Replace the general exception with one describing the actual failure (for example InvalidOperationException for invalid state). Styly does not guess exception semantics.", false);
}

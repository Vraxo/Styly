using Styly.Diagnostics;

namespace Styly.Inheritance;

public static class InheritanceDiagnostics
{
    public static DiagnosticAdvice Rule => new("CA1061",
        "Determine whether this is a helper or an intended override. Rename the helper or implement the exact base signature; automatically changing traversal behavior is unsafe.", false);
}

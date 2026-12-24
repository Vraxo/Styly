using Styly.Diagnostics;

namespace Styly.Testing;

public static class XunitDiagnostics
{
    public static IEnumerable<DiagnosticAdvice> Rules =>
    [
        new("xUnit1051",
            "Pass TestContext.Current.CancellationToken instead of an omitted or default token. Note: xunit's fixer does not support Fix All, so 'dotnet format analyzers' (used by styly fix) may apply nothing and this finding can remain after fix; apply the fix per call site in your IDE, review the changed sites, and run the tests.",
            true),
        new("xUnit2017",
            "Use the xunit code fix to replace the boolean collection check with Assert.Contains or Assert.DoesNotContain. Review the changed assertions and run the tests.",
            true)
    ];
}

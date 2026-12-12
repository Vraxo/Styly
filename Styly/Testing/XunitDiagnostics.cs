using Styly.Diagnostics;

namespace Styly.Testing;

public static class XunitDiagnostics
{
    public static IEnumerable<DiagnosticAdvice> Rules =>
    [
        new("xUnit1051",
            "Use the xunit code fix to pass TestContext.Current.CancellationToken instead of an omitted or default token. Review the changed call sites and run the tests.",
            true),
        new("xUnit2017",
            "Use the xunit code fix to replace the boolean collection check with Assert.Contains or Assert.DoesNotContain. Review the changed assertions and run the tests.",
            true)
    ];
}

using Styly.Diagnostics;

namespace Styly.Testing;

public static class XunitDiagnostics
{
    public static IEnumerable<DiagnosticAdvice> Rules =>
    [
        new("xUnit1031",
            "Blocking Task.Wait/Result calls can deadlock tests. Convert the test to async/await; timed waits need careful review. Styly rewrites only supported call shapes, then rebuilds. Run the tests after reviewing the diff.",
            OfferSdkFix: false, OfferNativeFix: true),
        new("xUnit1051",
            "Pass TestContext.Current.CancellationToken to the call. If an omitted token with named arguments remains, use an IDE fix. Review the diff and run the tests.",
            true),
        new("xUnit2017",
            "Use the xunit code fix to replace the boolean collection check with Assert.Contains or Assert.DoesNotContain. Review the changed assertions and run the tests.",
            true)
    ];
}

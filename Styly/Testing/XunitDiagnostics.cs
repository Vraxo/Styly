using Styly.Diagnostics;

namespace Styly.Testing;

public static class XunitDiagnostics
{
    public static IEnumerable<DiagnosticAdvice> Rules =>
    [
        new("xUnit1051",
            "Pass TestContext.Current.CancellationToken instead of an omitted or default token. 'styly fix' asks xunit's code fix via 'dotnet format analyzers' first; when that leaves findings unchanged (its fixer may not batch-apply reliably at the referenced xunit.analyzers version), Styly applies a conservative native rewrite for omitted/default-token calls. Call sites it cannot rewrite safely (e.g. an omitted token in a call using named arguments) stay listed here — apply those per call site in your IDE, review the changed sites, and run the tests.",
            true),
        new("xUnit2017",
            "Use the xunit code fix to replace the boolean collection check with Assert.Contains or Assert.DoesNotContain. Review the changed assertions and run the tests.",
            true)
    ];
}

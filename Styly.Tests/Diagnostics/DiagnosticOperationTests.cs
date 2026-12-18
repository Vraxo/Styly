using Styly.Diagnostics;

namespace Styly.Tests.Diagnostics;

public class DiagnosticOperationTests
{
    [Fact]
    public async Task DiagnosticOperation_CheckBuildsWithoutRunningFixes()
    {
        List<string[]> calls = [];
        DiagnosticOperation operation = Fake(calls, new SdkResult(0, "warning CA1852: Seal A"));
        DiagnosticRunResult result = await operation.RunAsync("App.csproj", false, CancellationToken.None);
        Assert.Equal(1, result.ExitCode);
        Assert.Single(result.Findings);
        Assert.Equal("build", Assert.Single(calls)[0]);
    }

    [Fact]
    public async Task DiagnosticOperation_FailedInitialBuildDoesNotModifySources()
    {
        List<string[]> calls = [];
        DiagnosticOperation operation = Fake(calls, new SdkResult(1, "error CS0103: Undefined name"));
        DiagnosticRunResult result = await operation.RunAsync("App.csproj", true, CancellationToken.None);
        Assert.Equal(2, result.ExitCode);
        Assert.Single(calls);
    }

    [Fact]
    public async Task DiagnosticOperation_FixRunsProviderAndRebuildsReportingOnlyRemainingFindings()
    {
        List<string[]> calls = [];
        DiagnosticOperation operation = Fake(calls,
            new SdkResult(0, "warning CA1852: Seal A"), new SdkResult(0, "Fixed"),
            new SdkResult(0, "warning CS8602: Nullable receiver"));
        DiagnosticRunResult result = await operation.RunAsync("App.csproj", true, CancellationToken.None);
        Assert.Equal(1, result.ExitCode);
        Assert.Equal("CS8602", Assert.Single(result.Findings).Id);
        Assert.Equal(new[] { "build", "format", "build" }, calls.Select(args => args[0]).ToArray());
        Assert.Contains("CA1852", calls[1]);
        Assert.Contains("xUnit1051", calls[1]);
        Assert.Contains("xUnit2017", calls[1]);
        Assert.DoesNotContain("CS8602", calls[1]);
    }

    [Fact]
    public async Task DiagnosticOperation_SuccessfulFixReturnsZero()
    {
        List<string[]> calls = [];
        DiagnosticOperation operation = Fake(calls,
            new SdkResult(0, "warning CA1852: Seal A"), new SdkResult(0, "Fixed"), new SdkResult(0, "Build succeeded"));
        DiagnosticRunResult result = await operation.RunAsync("App.csproj", true, CancellationToken.None);
        Assert.Equal(0, result.ExitCode);
        Assert.Empty(result.Findings);
    }

    [Fact]
    public async Task DiagnosticOperation_FailedFixIsNotReportedAsSuccess()
    {
        List<string[]> calls = [];
        DiagnosticOperation operation = Fake(calls, new SdkResult(0, ""), new SdkResult(1, "Provider failed"));
        DiagnosticRunResult result = await operation.RunAsync("App.csproj", true, CancellationToken.None);
        Assert.Equal(2, result.ExitCode);
        Assert.Equal(2, calls.Count);
        Assert.Contains("review your diff", result.Output);
    }

    [Fact]
    public async Task DiagnosticOperation_FailedVerificationIsNotReportedAsSuccess()
    {
        List<string[]> calls = [];
        DiagnosticOperation operation = Fake(calls,
            new SdkResult(0, ""), new SdkResult(0, "Fixed"), new SdkResult(1, "error CS0103: Undefined name"));
        DiagnosticRunResult result = await operation.RunAsync("App.csproj", true, CancellationToken.None);
        Assert.Equal(2, result.ExitCode);
        Assert.Contains("not reverted", result.Output);
    }

    [Fact]
    public async Task DiagnosticOperation_CancellationReachesSdkRunner()
    {
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();
        DiagnosticOperation operation = new((_, token) =>
        {
            token.ThrowIfCancellationRequested();
            return Task.FromResult(new SdkResult(0, ""));
        });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            operation.RunAsync("App.csproj", true, cancellation.Token));
    }

    [Fact]
    public async Task DiagnosticOperation_ConfigSelectsActionsPerRule()
    {
        List<string[]> calls = [];
        DiagnosticOperation operation = Fake(calls,
            new SdkResult(0, "warning xUnit1051: Use token"), new SdkResult(0, ""),
            new SdkResult(0, "warning xUnit1051: Use token\nwarning CA1852: Seal A"));
        Styly.Core.DiagnosticOptions options = new() { Testing = new() { UseTestCancellationToken = "off" }, Types = new() { SealInternalTypes = "check" } };
        DiagnosticRunResult result = await operation.RunAsync("App.csproj", true, CancellationToken.None, options);
        Assert.Equal("CA1852", Assert.Single(result.Findings).Id);
        Assert.DoesNotContain("xUnit1051", calls[1]);
        Assert.DoesNotContain("CA1852", calls[1]);
        Assert.Contains("xUnit2017", calls[1]);
    }

    [Fact]
    public async Task DiagnosticOperation_AllFixesDisabledNeverInvokesUnrestrictedFormat()
    {
        List<string[]> calls = [];
        DiagnosticOperation operation = Fake(calls, new SdkResult(0, ""));
        Styly.Core.DiagnosticOptions options = new() { Types = new() { SealInternalTypes = "check", UseConcreteTypes = "check" }, Testing = new() { UseTestCancellationToken = "off", UseCollectionAssertions = "check" } };
        DiagnosticRunResult result = await operation.RunAsync("App.csproj", true, CancellationToken.None, options);
        Assert.Equal(0, result.ExitCode);
        Assert.Single(calls);
    }

    [Fact]
    public async Task DiagnosticOperation_InvalidActionIsRejectedBeforeBuild()
    {
        List<string[]> calls = [];
        DiagnosticOperation operation = Fake(calls);
        await Assert.ThrowsAsync<InvalidDataException>(() => operation.RunAsync("App.csproj", true, CancellationToken.None,
            new Styly.Core.DiagnosticOptions { Testing = new() { UseTestCancellationToken = "invalid" } }));
        Assert.Empty(calls);
    }

    private static DiagnosticOperation Fake(List<string[]> calls, params SdkResult[] results)
    {
        Queue<SdkResult> remaining = new(results);
        return new((arguments, _) =>
        {
            calls.Add(arguments.ToArray());
            return Task.FromResult(remaining.Dequeue());
        });
    }
}

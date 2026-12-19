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
        result.ExitCode.Should().Be(1);
        result.Findings.Should().ContainSingle();
        calls.Should().ContainSingle().Which[0].Should().Be("build");
    }

    [Fact]
    public async Task DiagnosticOperation_FailedInitialBuildDoesNotModifySources()
    {
        List<string[]> calls = [];
        DiagnosticOperation operation = Fake(calls, new SdkResult(1, "error CS0103: Undefined name"));
        DiagnosticRunResult result = await operation.RunAsync("App.csproj", true, CancellationToken.None);
        result.ExitCode.Should().Be(2);
        calls.Should().ContainSingle();
    }

    [Fact]
    public async Task DiagnosticOperation_FixRunsProviderAndRebuildsReportingOnlyRemainingFindings()
    {
        List<string[]> calls = [];
        DiagnosticOperation operation = Fake(calls,
            new SdkResult(0, "warning CA1852: Seal A"), new SdkResult(0, "Fixed"),
            new SdkResult(0, "warning CS8602: Nullable receiver"));
        DiagnosticRunResult result = await operation.RunAsync("App.csproj", true, CancellationToken.None);
        result.ExitCode.Should().Be(1);
        result.Findings.Should().ContainSingle().Which.Id.Should().Be("CS8602");
        calls.Select(args => args[0]).ToArray().Should().Equal(new[] { "build", "format", "build" });
        calls[1].Should().Contain("CA1852");
        calls[1].Should().Contain("xUnit1051");
        calls[1].Should().Contain("xUnit2017");
        calls[1].Should().NotContain("CS8602");
    }

    [Fact]
    public async Task DiagnosticOperation_SuccessfulFixReturnsZero()
    {
        List<string[]> calls = [];
        DiagnosticOperation operation = Fake(calls,
            new SdkResult(0, "warning CA1852: Seal A"), new SdkResult(0, "Fixed"), new SdkResult(0, "Build succeeded"));
        DiagnosticRunResult result = await operation.RunAsync("App.csproj", true, CancellationToken.None);
        result.ExitCode.Should().Be(0);
        result.Findings.Should().BeEmpty();
    }

    [Fact]
    public async Task DiagnosticOperation_FailedFixIsNotReportedAsSuccess()
    {
        List<string[]> calls = [];
        DiagnosticOperation operation = Fake(calls, new SdkResult(0, ""), new SdkResult(1, "Provider failed"));
        DiagnosticRunResult result = await operation.RunAsync("App.csproj", true, CancellationToken.None);
        result.ExitCode.Should().Be(2);
        calls.Count.Should().Be(2);
        result.Output.Should().Contain("review your diff");
    }

    [Fact]
    public async Task DiagnosticOperation_FailedVerificationIsNotReportedAsSuccess()
    {
        List<string[]> calls = [];
        DiagnosticOperation operation = Fake(calls,
            new SdkResult(0, ""), new SdkResult(0, "Fixed"), new SdkResult(1, "error CS0103: Undefined name"));
        DiagnosticRunResult result = await operation.RunAsync("App.csproj", true, CancellationToken.None);
        result.ExitCode.Should().Be(2);
        result.Output.Should().Contain("not reverted");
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
        await ((Func<Task>)(() =>
            operation.RunAsync("App.csproj", true, cancellation.Token))).Should().ThrowAsync<OperationCanceledException>();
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
        result.Findings.Should().ContainSingle().Which.Id.Should().Be("CA1852");
        calls[1].Should().NotContain("xUnit1051");
        calls[1].Should().NotContain("CA1852");
        calls[1].Should().Contain("xUnit2017");
    }

    [Fact]
    public async Task DiagnosticOperation_AllFixesDisabledNeverInvokesUnrestrictedFormat()
    {
        List<string[]> calls = [];
        DiagnosticOperation operation = Fake(calls, new SdkResult(0, ""));
        Styly.Core.DiagnosticOptions options = new() { Types = new() { SealInternalTypes = "check", UseConcreteTypes = "check" }, Testing = new() { UseTestCancellationToken = "off", UseCollectionAssertions = "check" } };
        DiagnosticRunResult result = await operation.RunAsync("App.csproj", true, CancellationToken.None, options);
        result.ExitCode.Should().Be(0);
        calls.Should().ContainSingle();
    }

    [Fact]
    public async Task DiagnosticOperation_InvalidActionIsRejectedBeforeBuild()
    {
        List<string[]> calls = [];
        DiagnosticOperation operation = Fake(calls);
        await ((Func<Task>)(() => operation.RunAsync("App.csproj", true, CancellationToken.None,
            new Styly.Core.DiagnosticOptions { Testing = new() { UseTestCancellationToken = "invalid" } }))).Should().ThrowExactlyAsync<InvalidDataException>();
        calls.Should().BeEmpty();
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

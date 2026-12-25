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
        List<DiagnosticProgress> updates = [];
        DiagnosticRunResult result = await operation.RunAsync("App.csproj", true, CancellationToken.None, progress: updates.Add);
        result.ExitCode.Should().Be(2);
        calls.Should().ContainSingle();
        updates.Where(update => update.State == DiagnosticProgressState.Started)
            .Select(update => update.Stage).Should().Equal(new[] { DiagnosticStage.Build });
        updates.Last().ExitCode.Should().Be(1);
    }

    [Fact]
    public async Task DiagnosticOperation_FixRunsProviderAndRebuildsReportingOnlyRemainingFindings()
    {
        List<string[]> calls = [];
        List<DiagnosticProgress> progress = [];
        DiagnosticOperation operation = Fake(calls,
            new SdkResult(0, "warning CA1852: Seal A"), new SdkResult(0, "Fixed"),
            new SdkResult(0, "warning CS8602: Nullable receiver"));
        DiagnosticRunResult result = await operation.RunAsync("App.csproj", true, CancellationToken.None, progress: progress.Add);
        result.ExitCode.Should().Be(1);
        progress.Where(update => update.State == DiagnosticProgressState.Started)
            .Select(update => update.Stage).Should().Equal(
                new[] { DiagnosticStage.Build, DiagnosticStage.ApplySdkFixes, DiagnosticStage.Verify });
        progress.Where(update => update.State == DiagnosticProgressState.Finished)
            .Select(update => update.ExitCode).Should().Equal(new int?[] { 0, 0, 0 });
        result.Findings.Should().ContainSingle().Which.Id.Should().Be("CS8602");
        calls.Select(args => args[0]).ToArray().Should().Equal(new[] { "build", "format", "build" });
        calls[1].Should().Contain("CA1852");
        calls[1].Should().Contain("xUnit1051");
        calls[1].Should().Contain("xUnit2017");
        calls[1].Should().NotContain("xUnit1031");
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
    public async Task DiagnosticOperation_ReportsStageStartBeforeSilentSdkFinishes()
    {
        TaskCompletionSource<SdkResult> release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        List<DiagnosticProgress> updates = [];
        DiagnosticOperation operation = new((_, _) => release.Task);

        Task<DiagnosticRunResult> run = operation.RunAsync("App.csproj", false, CancellationToken.None,
            progress: updates.Add);
        try
        {
            run.IsCompleted.Should().BeFalse();
            DiagnosticProgress started = updates.Should().ContainSingle().Which;
            started.Stage.Should().Be(DiagnosticStage.Build);
            started.State.Should().Be(DiagnosticProgressState.Started);
        }
        finally
        {
            release.TrySetResult(new SdkResult(0, "Build succeeded"));
        }

        (await run).ExitCode.Should().Be(0);
        updates.Select(update => update.State).Should().Equal(
            new[] { DiagnosticProgressState.Started, DiagnosticProgressState.Finished });
        updates.Last().ExitCode.Should().Be(0);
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
        Styly.Core.DiagnosticOptions options = new() { Types = new() { SealInternalTypes = "check", UseConcreteTypes = "check" }, Testing = new() { AvoidBlockingTaskOperations = "off", UseTestCancellationToken = "off", UseCollectionAssertions = "check" } };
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

    [Fact]
    public async Task DiagnosticOperation_OnlyRuleTrialsOneFixInOneFileAndIgnoresOtherRules()
    {
        List<string[]> calls = [];
        DiagnosticOperation operation = Fake(calls,
            new SdkResult(0, "warning xUnit1051: Use token"),
            new SdkResult(0, "Fixed"),
            new SdkResult(0, "warning CA1852: Seal A\nwarning xUnit1051: Still present"));
        // Both rules are "fix" in the file, but `--only xUnit1051` must trial
        // only that rule's preference (and only in the included file).
        Styly.Core.DiagnosticOptions options = new()
        {
            Testing = new() { UseTestCancellationToken = "fix" },
            Types = new() { SealInternalTypes = "fix" }
        };
        DiagnosticRunResult result = await operation.RunAsync("App.csproj", true, CancellationToken.None, options,
            onlyRuleIds: ["xunit1051"], includeFiles: ["Tests/Foo.cs"]);
        result.ExitCode.Should().Be(1);
        result.Findings.Should().ContainSingle().Which.Id.Should().Be("xUnit1051");
        calls.Select(args => args[0]).ToArray().Should().Equal(new[] { "build", "format", "build" });
        calls[1].Should().Contain("xUnit1051");
        calls[1].Should().NotContain("CA1852");
        calls[1].Should().NotContain("CA1859");
        calls[1].Should().NotContain("xUnit2017");
        calls[1].Should().Contain("--include");
        calls[1].Should().Contain("Tests/Foo.cs");
    }

    [Fact]
    public async Task DiagnosticOperation_OnlyRespectsCheckPreferenceAndDoesNotFix()
    {
        List<string[]> calls = [];
        DiagnosticOperation operation = Fake(calls,
            new SdkResult(0, "warning xUnit1051: Use token\nwarning CA1852: Seal A"));
        // `--only` applies the file preference: "check" reports the named rule
        // without fixing it, and the other rule is ignored entirely.
        Styly.Core.DiagnosticOptions options = new() { Testing = new() { UseTestCancellationToken = "check" } };
        DiagnosticRunResult result = await operation.RunAsync("App.csproj", true, CancellationToken.None, options,
            onlyRuleIds: ["xUnit1051"]);
        result.ExitCode.Should().Be(1);
        result.Findings.Should().ContainSingle().Which.Id.Should().Be("xUnit1051");
        calls.Should().ContainSingle().Which[0].Should().Be("build");
    }

    [Theory]
    [InlineData("CS8602")]
    [InlineData("NOPE9999")]
    public async Task DiagnosticOperation_OnlyRejectsUnknownOrNonFixableRulesBeforeBuild(string ruleId)
    {
        List<string[]> calls = [];
        DiagnosticOperation operation = Fake(calls);
        await ((Func<Task>)(() => operation.RunAsync("App.csproj", true, CancellationToken.None,
            null, onlyRuleIds: [ruleId]))).Should().ThrowExactlyAsync<InvalidDataException>();
        calls.Should().BeEmpty();
    }

    [Fact]
    public async Task DiagnosticOperation_NativeTokenFallbackFixesRemainingXUnit1051()
    {
        string directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string file = Path.Combine(directory, "ThemeTests.cs");
            // The diagnostic points to the inner Wait call, whose span is
            // identical to its enclosing bare Assert.True argument.
            const string source = "            Assert.True(completed.Task.Wait(TimeSpan.FromSeconds(5)));\r\n";
            await File.WriteAllTextAsync(file, source);

            string project = Path.Combine(directory, "ThemeTests.csproj");
            await File.WriteAllTextAsync(project, "<Project />");
            string warning = $"{file}(1,25): warning xUnit1051: Calls to methods which accept CancellationToken should use TestContext.Current.CancellationToken [{project}]";

            Queue<SdkResult> results = new(
            [
                new SdkResult(0, warning),
                new SdkResult(0, ""),
                new SdkResult(0, warning),
                new SdkResult(0, "Build succeeded")
            ]);
            List<string[]> calls = [];
            DiagnosticOperation operation = new(async (arguments, _) =>
            {
                string[] args = arguments.ToArray();
                calls.Add(args);
                string? sarifArgument = args.FirstOrDefault(arg => arg.StartsWith("-p:ErrorLog=", StringComparison.Ordinal));
                if (sarifArgument is not null)
                {
                    string sarifPath = sarifArgument["-p:ErrorLog=".Length..];
                    // Match Roslyn's default (SARIF 1.0) error log, not
                    // the SARIF 2.1 layout used by other writers.
                    string sarif = System.Text.Json.JsonSerializer.Serialize(new
                    {
                        version = "1.0.0",
                        runs = new[]
                        {
                            new
                            {
                                results = new[]
                                {
                                    new
                                    {
                                        ruleId = "xUnit1051",
                                        locations = new[]
                                        {
                                            new
                                            {
                                                resultFile = new
                                                {
                                                    uri = new Uri(file).AbsoluteUri,
                                                    region = new { startLine = 1, startColumn = 25, endLine = 1, endColumn = 69 }
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    });
                    await File.WriteAllTextAsync(sarifPath, sarif);
                    return new SdkResult(0, "");
                }

                return results.Dequeue();
            });

            List<DiagnosticProgress> progress = [];
            DiagnosticRunResult result = await operation.RunAsync(project, true, CancellationToken.None,
                onlyRuleIds: ["xUnit1051"], progress: progress.Add);

            result.ExitCode.Should().Be(0);
            result.Findings.Should().BeEmpty();
            result.NativeXunit1051FixedCount.Should().Be(1);
            result.Output.Should().Contain("Native xUnit1051 fallback: fixed 1 call site(s)");
            result.Note.Should().Contain("Native xUnit1051 fallback: fixed 1 call site(s)");
            progress.Where(update => update.State == DiagnosticProgressState.Started)
                .Select(update => update.Stage).Should().Equal(new[]
                {
                    DiagnosticStage.Build, DiagnosticStage.ApplySdkFixes, DiagnosticStage.Verify,
                    DiagnosticStage.LocateXunit1051, DiagnosticStage.VerifyNativeFixes
                });
            (await File.ReadAllTextAsync(file)).Should().Be(
                "            Assert.True(completed.Task.Wait(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken));\r\n");
            // build, format, build, SARIF build (of the affected project), rebuild.
            calls.Select(args => args[0]).Should().Equal(new[] { "build", "format", "build", "build", "build" });
            calls[3].Should().Contain(project);
            calls[3].Should().Contain("--no-dependencies");
            calls[3].Any(arg => arg.StartsWith("-p:ErrorLog=", StringComparison.Ordinal)).Should().BeTrue();
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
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

using Spectre.Console;
using Styly.Cli;
using Styly.Diagnostics;

namespace Styly.Tests.Cli;

public class DiagnosticCommandOutputTests
{
    [Fact]
    public void Progress_RedirectedOutputShowsPlainStagesWithoutSpinnerSequences()
    {
        using StringWriter writer = new();
        DiagnosticCommandOutput output = new(writer);
        output.Scope(["xUnit1051"], ["xUnit1051"], []);
        output.Progress(new(DiagnosticStage.Build, DiagnosticProgressState.Started, TimeSpan.Zero));
        output.Progress(new(DiagnosticStage.Build, DiagnosticProgressState.Finished, TimeSpan.FromSeconds(6), 0));
        output.Progress(new(DiagnosticStage.ApplySdkFixes, DiagnosticProgressState.Started, TimeSpan.Zero, Detail: "xUnit1051"));
        output.Progress(new(DiagnosticStage.LocateXunit1051, DiagnosticProgressState.Started, TimeSpan.Zero, Detail: "Tests[1].csproj"));
        output.Progress(new(DiagnosticStage.LocateXunit1031, DiagnosticProgressState.Started, TimeSpan.Zero, Detail: "Tests.csproj"));
        output.Progress(new(DiagnosticStage.ApplyNativeXunit1031, DiagnosticProgressState.Started, TimeSpan.Zero));

        string text = writer.ToString();
        text.Should().Contain("Building...");
        text.Should().Contain("Building: done (6.0s).");
        text.Should().Contain("Applying SDK fixes (xUnit1051)...");
        text.Should().Contain("Locating xUnit1051 sites (Tests[1].csproj)...");
        text.Should().Contain("Locating xUnit1031 sites (Tests.csproj)...");
        text.Should().Contain("Fixing xUnit1031 sites...");
        text.Should().NotContain("\u001b[");
        text.Should().NotContain("Nullable contracts");
    }

    [Fact]
    public async Task Spinner_LeavesOneCompletedRowPerStageAndEscapesProjectName()
    {
        using StringWriter writer = new();
        IAnsiConsole console = AnsiConsole.Create(new AnsiConsoleSettings
        {
            Out = new AnsiConsoleOutput(writer),
            Ansi = AnsiSupport.Yes,
            Interactive = InteractionSupport.Yes,
            // CI enrichers deliberately disable interactivity; exercise the real terminal renderer.
            Enrichment = new ProfileEnrichment { UseDefaultEnrichers = false }
        });
        console.Profile.Capabilities.Interactive.Should().BeTrue();
        console.Profile.Capabilities.Ansi.Should().BeTrue();

        DiagnosticRunResult result = await DiagnosticCommandRunner.RunWithSpinnerAsync(console, async progress =>
        {
            progress(new(DiagnosticStage.Build, DiagnosticProgressState.Started, TimeSpan.Zero));
            await Task.Delay(200); // The Dots spinner must remain live while the SDK is silent.
            progress(new(DiagnosticStage.Build, DiagnosticProgressState.Finished, TimeSpan.FromSeconds(6), 0));
            progress(new(DiagnosticStage.ApplySdkFixes, DiagnosticProgressState.Started, TimeSpan.Zero, Detail: "xUnit1051"));
            await Task.Delay(200);
            progress(new(DiagnosticStage.ApplySdkFixes, DiagnosticProgressState.Finished, TimeSpan.FromSeconds(2), 0, "xUnit1051"));
            progress(new(DiagnosticStage.LocateXunit1051, DiagnosticProgressState.Started, TimeSpan.Zero, Detail: "Tests[1].csproj"));
            progress(new(DiagnosticStage.LocateXunit1051, DiagnosticProgressState.Finished, TimeSpan.FromSeconds(1), 0, "Tests[1].csproj"));
            return new DiagnosticRunResult(0, "", []);
        });

        result.ExitCode.Should().Be(0);
        string text = writer.ToString();
        text.Should().Contain("Building...");
        text.Should().Contain("Building (6.0s)");
        text.Should().Contain("Applying SDK fixes (xUnit1051) (2.0s)");
        text.Should().Contain("Locating xUnit1051 sites (Tests[1].csproj) (1.0s)");
        text.LastIndexOf("Building (6.0s)", StringComparison.Ordinal).Should()
            .BeLessThan(text.LastIndexOf("Applying SDK fixes (xUnit1051) (2.0s)", StringComparison.Ordinal));
        text.LastIndexOf("Applying SDK fixes (xUnit1051) (2.0s)", StringComparison.Ordinal).Should()
            .BeLessThan(text.LastIndexOf("Locating xUnit1051 sites (Tests[1].csproj) (1.0s)", StringComparison.Ordinal));
        text.Should().NotContain("Building: done");
        text.Should().NotContain("interrupted");
    }

    [Fact]
    public async Task Spinner_RecordsFailureWithoutMarkingPriorStepsAsFailed()
    {
        using StringWriter writer = new();
        IAnsiConsole console = AnsiConsole.Create(new AnsiConsoleSettings
        {
            Out = new AnsiConsoleOutput(writer),
            Ansi = AnsiSupport.Yes,
            Interactive = InteractionSupport.Yes,
            // CI enrichers deliberately disable interactivity; exercise the real terminal renderer.
            Enrichment = new ProfileEnrichment { UseDefaultEnrichers = false }
        });
        DiagnosticRunResult result = await DiagnosticCommandRunner.RunWithSpinnerAsync(console, progress =>
        {
            progress(new(DiagnosticStage.Build, DiagnosticProgressState.Started, TimeSpan.Zero));
            progress(new(DiagnosticStage.Build, DiagnosticProgressState.Finished, TimeSpan.FromSeconds(1), 0));
            progress(new(DiagnosticStage.Verify, DiagnosticProgressState.Started, TimeSpan.Zero));
            progress(new(DiagnosticStage.Verify, DiagnosticProgressState.Finished, TimeSpan.FromSeconds(2), 1));
            return Task.FromResult(new DiagnosticRunResult(2, "", []));
        });

        result.ExitCode.Should().Be(2);
        string text = writer.ToString();
        text.Should().Contain("Building (1.0s)");
        text.Should().Contain("Verifying: exit 1 (2.0s)");
        text.LastIndexOf("Building (1.0s)", StringComparison.Ordinal).Should()
            .BeLessThan(text.LastIndexOf("Verifying: exit 1 (2.0s)", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Spinner_OnUnexpectedException_StopsTheActiveRow()
    {
        using StringWriter writer = new();
        IAnsiConsole console = AnsiConsole.Create(new AnsiConsoleSettings
        {
            Out = new AnsiConsoleOutput(writer),
            Ansi = AnsiSupport.Yes,
            Interactive = InteractionSupport.Yes,
            // CI enrichers deliberately disable interactivity; exercise the real terminal renderer.
            Enrichment = new ProfileEnrichment { UseDefaultEnrichers = false }
        });

        await ((Func<Task>)(() => DiagnosticCommandRunner.RunWithSpinnerAsync(console, progress =>
        {
            progress(new(DiagnosticStage.Build, DiagnosticProgressState.Started, TimeSpan.Zero));
            return Task.FromException<DiagnosticRunResult>(new InvalidOperationException("SDK stopped"));
        }))).Should().ThrowExactlyAsync<InvalidOperationException>();
        writer.ToString().Should().Contain("Building: interrupted");
    }

    [Fact]
    public void Scope_WithNoEnabledFixesSaysSourcesWillNotChange()
    {
        using StringWriter writer = new();
        new DiagnosticCommandOutput(writer).Scope(["xUnit1051"], [], []);
        writer.ToString().Should().Contain("No fixes enabled for xUnit1051; source files will not change.");
    }

    [Fact]
    public void Result_HidesDuplicatedSdkWarningsAndShowsOneTipPerRule()
    {
        using StringWriter writer = new();
        DiagnosticCommandOutput output = new(writer);
        string directory = Path.Combine(Path.GetTempPath(), "CherryCode");
        string file = Path.Combine(directory, "tests", "CherryCode.Tests", "Tui", "TuiThemeTests.cs");
        DiagnosticFinding[] findings = Enumerable.Range(1, 7)
            .Select(line => new DiagnosticFinding("xUnit1051", $"{file}({line},25): warning xUnit1051: Use a token"))
            .ToArray();
        string sdkOutput = string.Join('\n', Enumerable.Repeat("unrelated.cs(1,1): warning CA1707: Ignored", 100))
            + "\n" + string.Join('\n', findings.Select(f => f.Message));
        output.Result(new DiagnosticRunResult(1, sdkOutput, findings), directory, verbose: false, fix: true, only: ["xUnit1051"]);

        string text = writer.ToString();
        text.Should().Contain("xUnit1051: 7 finding(s).");
        foreach (int line in Enumerable.Range(1, 7))
            text.Should().Contain($"TuiThemeTests.cs:{line}:25");
        text.Should().NotContain("CA1707");
        text.Should().NotContain("warning xUnit1051");
        text.Split("Tip:", StringSplitOptions.None).Length.Should().Be(2);
        text.Should().Contain("TestContext.Current.CancellationToken");
    }

    [Fact]
    public void Result_SuccessfulNativeFixSummarizesFixAndVerificationOnce()
    {
        using StringWriter writer = new();
        const string note = "Native xUnit1051 fallback: fixed 7 call site(s). Review the diff and run tests.";
        DiagnosticRunResult result = new(0, note, []) { Note = note, NativeXunit1051FixedCount = 7 };

        new DiagnosticCommandOutput(writer).Result(result, Path.GetTempPath(), verbose: false,
            fix: true, only: ["xUnit1051"]);

        writer.ToString().Should().Be($"xUnit1051: 7 fixed, 0 remaining.{Environment.NewLine}");
    }

    [Fact]
    public void Result_SuccessfulBlockingTaskFixSummarizesBothRulesAndRemindsToTest()
    {
        using StringWriter writer = new();
        DiagnosticRunResult result = new(0, "", [])
        {
            NativeXunit1051FixedCount = 1,
            NativeXunit1031FixedCount = 2
        };
        new DiagnosticCommandOutput(writer).Result(result, Path.GetTempPath(), verbose: false,
            fix: true, only: []);

        writer.ToString().Should().Be(
            $"xUnit1051: 1 fixed, 0 remaining.{Environment.NewLine}" +
            $"xUnit1031: 2 fixed, 0 remaining. Review diff; run tests.{Environment.NewLine}");
    }

    [Fact]
    public void Result_SingleNativeFixUsesSameShortSummary()
    {
        using StringWriter writer = new();
        DiagnosticRunResult result = new(0, "", []) { NativeXunit1051FixedCount = 1 };
        new DiagnosticCommandOutput(writer).Result(result, Path.GetTempPath(), verbose: false,
            fix: true, only: ["xUnit1051"]);

        writer.ToString().Should().Be($"xUnit1051: 1 fixed, 0 remaining.{Environment.NewLine}");
    }

    [Fact]
    public void Result_PartialNativeFixStillShowsRemainingFindings()
    {
        using StringWriter writer = new();
        const string note = "Native xUnit1051 fallback: fixed 1 call site(s). Review the diff and run tests.";
        DiagnosticFinding[] findings = [new("xUnit1051", "Test.cs(2,7): warning xUnit1051: Use a token")];
        DiagnosticRunResult result = new(1, note, findings) { Note = note, NativeXunit1051FixedCount = 1 };

        new DiagnosticCommandOutput(writer).Result(result, Path.GetTempPath(), verbose: false,
            fix: true, only: ["xUnit1051"]);

        string text = writer.ToString();
        text.Should().Contain(note);
        text.Should().Contain("xUnit1051: 1 finding(s).");
        text.Should().NotContain("0 remaining");
    }

    [Fact]
    public void Result_VerboseNativeFixKeepsDetailedLog()
    {
        using StringWriter writer = new();
        const string note = "Native xUnit1051 fallback: fixed 1 call site(s). Review the diff and run tests.";
        DiagnosticRunResult result = new(0, $"Build output{Environment.NewLine}{note}", [])
        {
            Note = note, NativeXunit1051FixedCount = 1
        };
        new DiagnosticCommandOutput(writer).Result(result, Path.GetTempPath(), verbose: true,
            fix: true, only: ["xUnit1051"]);

        string text = writer.ToString();
        text.Should().Contain("Build output");
        text.Should().Contain(note);
        text.Should().Contain("Final build: no xUnit1051 findings remain.");
        text.Should().NotContain("xUnit1051: 1 fixed, 0 remaining.");
    }

    [Fact]
    public void Result_CheckWithNoFindingsDoesNotClaimPostFixBuild()
    {
        using StringWriter writer = new();
        new DiagnosticCommandOutput(writer).Result(new DiagnosticRunResult(0, "Build succeeded", []),
            Path.GetTempPath(), verbose: false, fix: false, only: []);

        writer.ToString().Should().Be($"No supported findings.{Environment.NewLine}");
    }

    [Fact]
    public void Result_KeepsSpecificDiagnosticMessageForOtherRules()
    {
        using StringWriter writer = new();
        DiagnosticFinding finding = new("CS8604", "Thing.cs(2,3): warning CS8604: Possible null reference argument for parameter 'name'.");
        new DiagnosticCommandOutput(writer).Findings([finding], Path.GetTempPath(), verbose: false, only: []);
        writer.ToString().Should().Contain("Thing.cs:2:3 — Possible null reference argument for parameter 'name'.");
    }

    [Fact]
    public void Result_LimitsFindingsByDefaultAndKeepsFullSdkLogWithVerbose()
    {
        string directory = Path.GetTempPath();
        DiagnosticFinding[] findings = Enumerable.Range(1, 25)
            .Select(line => new DiagnosticFinding("xUnit1051", $"Test.cs({line},1): warning xUnit1051: Use a token"))
            .ToArray();
        DiagnosticRunResult result = new(1, "unrelated.cs(1,1): warning CA1707: SDK detail", findings);

        using StringWriter briefWriter = new();
        new DiagnosticCommandOutput(briefWriter).Result(result, directory, verbose: false, fix: true, only: []);
        briefWriter.ToString().Should().Contain("... 5 more; use --verbose");
        briefWriter.ToString().Should().NotContain("Test.cs:25:1");

        using StringWriter verboseWriter = new();
        new DiagnosticCommandOutput(verboseWriter).Result(result, directory, verbose: true, fix: true, only: []);
        verboseWriter.ToString().Should().Contain("warning CA1707: SDK detail");
        verboseWriter.ToString().Should().Contain("xUnit1051: 25 finding(s).");
        verboseWriter.ToString().Should().NotContain("Test.cs:1:1");
    }

    [Fact]
    public void Result_FailedSdkStepShowsErrorsAndNoteWithoutHugeWarningLog()
    {
        using StringWriter writer = new();
        string sdkOutput = string.Join('\n', Enumerable.Repeat("Ignored.cs(1,1): warning CA1707: Ignored", 100))
            + "\nerror MSB1009: Project file does not exist.\nSDK fix failed. Some files may have changed; review your diff before continuing.";
        const string note = "SDK fix failed. Some files may have changed; review your diff before continuing.";
        DiagnosticRunResult result = new(2, sdkOutput, []) { Note = note };
        new DiagnosticCommandOutput(writer).Result(result, Path.GetTempPath(), verbose: false, fix: true, only: []);

        string text = writer.ToString();
        text.Should().Contain("error MSB1009");
        text.Should().NotContain("CA1707");
        text.Split(note, StringSplitOptions.None).Length.Should().Be(2);
        text.Should().Contain("Use --verbose for the full SDK log.");
    }
}

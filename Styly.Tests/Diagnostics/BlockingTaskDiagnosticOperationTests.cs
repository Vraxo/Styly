using System.Text.Json;
using Microsoft.CodeAnalysis.Text;
using Styly.Core;
using Styly.Diagnostics;

namespace Styly.Tests.Diagnostics;

public class BlockingTaskDiagnosticOperationTests
{
    [Fact]
    public async Task NativeOnly_UsesExactSarifSitesWithoutInvokingDotnetFormat()
    {
        string directory = NewDirectory();
        try
        {
            string file = Path.Combine(directory, "ThemeTests.cs");
            const string source = "class Tests { [Fact] public void Theme() { Assert.True(completed.Task.Wait(TimeSpan.FromSeconds(5))); Assert.Equal(1, received.Task.Result); } }\n";
            await File.WriteAllTextAsync(file, source);
            string project = await CreateProjectAsync(directory);
            string warnings = Warning(file, source, "Wait(TimeSpan.FromSeconds(5))") + "\n"
                + Warning(file, source, "Result");

            List<string[]> calls = [];
            List<DiagnosticProgress> progress = [];
            DiagnosticOperation operation = new(async (arguments, _) =>
            {
                string[] args = [.. arguments];
                calls.Add(args);
                string? sarif = args.FirstOrDefault(arg => arg.StartsWith("-p:ErrorLog=", StringComparison.Ordinal));
                if (sarif is not null)
                {
                    await File.WriteAllTextAsync(sarif["-p:ErrorLog=".Length..], Sarif(file, source, "xUnit1031", "Wait(TimeSpan.FromSeconds(5))", "Result"), _);
                    return new SdkResult(0, "");
                }
                if (args[0] == "msbuild")
                {
                    return new SdkResult(0, "net8.0");
                }

                return new SdkResult(0, calls.Count == 1 ? warnings : "Build succeeded");
            });

            DiagnosticRunResult result = await operation.RunAsync(project, true, CancellationToken.None,
                onlyRuleIds: ["xUnit1031"], progress: progress.Add);

            result.ExitCode.Should().Be(0);
            result.Findings.Should().BeEmpty();
            result.NativeXunit1031FixedCount.Should().Be(2);
            result.NativeXunit1031SkippedCount.Should().Be(0);
            calls.Select(args => args[0]).Should().Equal(["build", "build", "msbuild", "build"]);
            calls[1].Should().Contain("--no-dependencies");
            calls[1].Should().Contain(project);
            calls[2].Should().Contain("-getProperty:TargetFramework");
            progress.Where(update => update.State == DiagnosticProgressState.Started)
                .Select(update => update.Stage).Should().Equal(
                [
                    DiagnosticStage.Build, DiagnosticStage.LocateXunit1031,
                    DiagnosticStage.InspectTargetFramework, DiagnosticStage.ApplyNativeXunit1031,
                    DiagnosticStage.VerifyNativeFixes
                ]);
            string updated = await File.ReadAllTextAsync(file);
            updated.Should().Contain("public async global::System.Threading.Tasks.Task Theme()");
            updated.Should().Contain("await completed.Task.WaitAsync(TimeSpan.FromSeconds(5));");
            updated.Should().Contain("Assert.Equal(1, await received.Task);");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task DefaultFix_AppliesXUnit1051FirstThenXUnit1031AndVerifiesBoth()
    {
        string directory = NewDirectory();
        try
        {
            string file = Path.Combine(directory, "ThemeTests.cs");
            const string source = "class Tests { [Fact] public void Theme() { Assert.True(completed.Task.Wait(TimeSpan.FromSeconds(5))); Assert.Equal(1, received.Task.Result); } }\n";
            await File.WriteAllTextAsync(file, source);
            string project = await CreateProjectAsync(directory);
            List<string[]> calls = [];
            DiagnosticOperation operation = new(async (arguments, _) =>
            {
                string[] args = [.. arguments];
                calls.Add(args);
                if (args[0] == "format")
                {
                    return new SdkResult(0, ""); // xunit's FixAll can leave xUnit1051 unchanged.
                }

                if (args[0] == "msbuild")
                {
                    return new SdkResult(0, "net8.0");
                }

                string text = await File.ReadAllTextAsync(file, _);
                string? sarifArg = args.FirstOrDefault(arg => arg.StartsWith("-p:ErrorLog=", StringComparison.Ordinal));
                if (sarifArg is not null)
                {
                    string sarifPath = sarifArg["-p:ErrorLog=".Length..];
                    await File.WriteAllTextAsync(sarifPath, sarifPath.Contains("xunit1051", StringComparison.OrdinalIgnoreCase)
                        ? Sarif(file, text, "xUnit1051", "completed.Task.Wait(TimeSpan.FromSeconds(5))")
                        : Sarif(file, text, "xUnit1031",
                            "Wait(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken)", "Result"), _);
                    return new SdkResult(0, "");
                }

                if (!text.Contains("Wait(", StringComparison.Ordinal))
                {
                    return new SdkResult(0, "Build succeeded");
                }

                string wait = text.Contains("Xunit.TestContext.Current.CancellationToken", StringComparison.Ordinal)
                    ? "Wait(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken)"
                    : "Wait(TimeSpan.FromSeconds(5))";
                string warnings = Warning(file, text, wait) + "\n" + Warning(file, text, "Result");
                if (!text.Contains("Xunit.TestContext.Current.CancellationToken", StringComparison.Ordinal))
                {
                    warnings += "\n" + Warning(file, text, "completed.Task.Wait(TimeSpan.FromSeconds(5))", "xUnit1051");
                }

                return new SdkResult(0, warnings);
            });

            DiagnosticRunResult result = await operation.RunAsync(project, true, CancellationToken.None);

            result.ExitCode.Should().Be(0);
            result.NativeXunit1051FixedCount.Should().Be(1);
            result.NativeXunit1031FixedCount.Should().Be(2);
            result.Findings.Should().BeEmpty();
            calls.Select(args => args[0]).Should().Equal(
            [
                "build", "format", "build", "build", "build", "build", "msbuild", "build"
            ]);
            calls[1].Should().Contain("xUnit1051");
            calls[1].Should().NotContain("xUnit1031");
            string updated = await File.ReadAllTextAsync(file);
            updated.Should().Contain("await completed.Task.WaitAsync(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken);");
            updated.Should().Contain("Assert.Equal(1, await received.Task);");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task OnlyXUnit1031_RespectsCheckAndOffPreferencesWithoutAnyFixStep()
    {
        List<string[]> calls = [];
        const string warning = "Tests.cs(1,20): warning xUnit1031: Blocking operation";
        DiagnosticOperation operation = new((arguments, _) =>
        {
            calls.Add([.. arguments]);
            return Task.FromResult(new SdkResult(0, warning));
        });
        DiagnosticOptions options = new() { Testing = new() { AvoidBlockingTaskOperations = "check" } };
        DiagnosticRunResult check = await operation.RunAsync("Tests.csproj", true, CancellationToken.None,
            options, onlyRuleIds: ["xUnit1031"]);
        check.ExitCode.Should().Be(1);
        check.Findings.Should().ContainSingle().Which.Id.Should().Be("xUnit1031");
        options.Testing.AvoidBlockingTaskOperations = "off";
        DiagnosticRunResult off = await operation.RunAsync("Tests.csproj", true, CancellationToken.None,
            options, onlyRuleIds: ["xUnit1031"]);
        off.ExitCode.Should().Be(0);
        off.Findings.Should().BeEmpty();
        calls.Select(args => args[0]).Should().Equal(["build", "build"]);
    }

    [Fact]
    public async Task Include_OnlyChangesIncludedFileWhileReportingOtherFindings()
    {
        string directory = NewDirectory();
        try
        {
            string first = Path.Combine(directory, "First.cs");
            string other = Path.Combine(directory, "Other.cs");
            const string source = "class Tests { [Fact] public void Theme() { Assert.Equal(1, job.Result); } }\n";
            await File.WriteAllTextAsync(first, source);
            await File.WriteAllTextAsync(other, source);
            string project = await CreateProjectAsync(directory);
            string firstWarning = Warning(first, source, "Result");
            string otherWarning = Warning(other, source, "Result");
            int builds = 0;
            DiagnosticOperation operation = new(async (arguments, _) =>
            {
                string[] args = [.. arguments];
                string? sarif = args.FirstOrDefault(arg => arg.StartsWith("-p:ErrorLog=", StringComparison.Ordinal));
                if (sarif is not null)
                {
                    string mixedSarif = JsonSerializer.Serialize(new
                    {
                        runs = new[] { new { results = new[]
                        {
                            ResultFor(first, source, "xUnit1031", "Result"),
                            ResultFor(other, source, "xUnit1031", "Result")
                        } } }
                    });
                    await File.WriteAllTextAsync(sarif["-p:ErrorLog=".Length..], mixedSarif, _);
                    return new SdkResult(0, "");
                }
                if (args[0] == "msbuild")
                {
                    return new SdkResult(0, "net8.0");
                }

                return new SdkResult(0, builds++ == 0 ? firstWarning + "\n" + otherWarning : otherWarning);
            });

            DiagnosticRunResult result = await operation.RunAsync(project, true, CancellationToken.None,
                onlyRuleIds: ["xUnit1031"], includeFiles: [first]);
            result.ExitCode.Should().Be(1);
            result.NativeXunit1031FixedCount.Should().Be(1);
            result.NativeXunit1031SkippedCount.Should().Be(0);
            result.Findings.Should().ContainSingle().Which.Message.Should().Contain(other);
            (await File.ReadAllTextAsync(first)).Should().Contain("Assert.Equal(1, await job);");
            (await File.ReadAllTextAsync(other)).Should().Be(source);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Theory]
    [InlineData("net5.0", "xUnit1031")]
    [InlineData("net8.0", "xUnit1051")]
    public async Task UnsafeOrUnlocatedSite_RemainsReportedAndUntouched(string targetFramework, string sarifRule)
    {
        string directory = NewDirectory();
        try
        {
            string file = Path.Combine(directory, "ThemeTests.cs");
            const string source = "class Tests { [Fact] public void Theme() { Assert.True(job.Wait(TimeSpan.FromSeconds(5))); } }\n";
            await File.WriteAllTextAsync(file, source);
            string project = await CreateProjectAsync(directory);
            string warning = Warning(file, source, "Wait(TimeSpan.FromSeconds(5))");
            List<string[]> calls = [];
            DiagnosticOperation operation = new(async (arguments, _) =>
            {
                string[] args = [.. arguments];
                calls.Add(args);
                string? sarif = args.FirstOrDefault(arg => arg.StartsWith("-p:ErrorLog=", StringComparison.Ordinal));
                if (sarif is not null)
                {
                    await File.WriteAllTextAsync(sarif["-p:ErrorLog=".Length..], Sarif(file, source, sarifRule, "Wait(TimeSpan.FromSeconds(5))"), _);
                    return new SdkResult(0, "");
                }
                return args[0] == "msbuild"
                    ? new SdkResult(0, targetFramework)
                    : new SdkResult(0, warning);
            });

            DiagnosticRunResult result = await operation.RunAsync(project, true, CancellationToken.None,
                onlyRuleIds: ["xUnit1031"]);
            result.ExitCode.Should().Be(1);
            result.NativeXunit1031FixedCount.Should().Be(0);
            result.NativeXunit1031SkippedCount.Should().Be(1);
            result.Findings.Should().ContainSingle().Which.Id.Should().Be("xUnit1031");
            result.Note.Should().Contain("left unchanged");
            (await File.ReadAllTextAsync(file)).Should().Be(source);
            calls.Should().HaveCount(sarifRule == "xUnit1031" ? 3 : 2);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static string NewDirectory()
    {
        string directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static async Task<string> CreateProjectAsync(string directory)
    {
        string project = Path.Combine(directory, "ThemeTests.csproj");
        await File.WriteAllTextAsync(project, "<Project />");
        return project;
    }

    private static string Warning(string file, string source, string fragment, string id = "xUnit1031")
    {
        var (line, column, _, _) = Range(source, fragment);
        return $"{file}({line},{column}): warning {id}: Blocking operation";
    }

    private static string Sarif(string file, string source, string rule, params string[] fragments)
    {
        return JsonSerializer.Serialize(new
        {
            version = "1.0.0",
            runs = new[] { new { results = fragments.Select(fragment => ResultFor(file, source, rule, fragment)).ToArray() } }
        });
    }

    private static object ResultFor(string file, string source, string rule, string fragment)
    {
        var (line, column, endLine, endColumn) = Range(source, fragment);
        return new
        {
            ruleId = rule,
            locations = new[]
            {
                new
                {
                    resultFile = new
                    {
                        uri = new Uri(file).AbsoluteUri,
                        region = new { startLine = line, startColumn = column, endLine, endColumn }
                    }
                }
            }
        };
    }

    private static (int Line, int Column, int EndLine, int EndColumn) Range(string source, string fragment)
    {
        int start = source.IndexOf(fragment, StringComparison.Ordinal);
        start.Should().BeGreaterThanOrEqualTo(0);
        SourceText text = SourceText.From(source);
        TextLine first = text.Lines.GetLineFromPosition(start);
        TextLine last = text.Lines.GetLineFromPosition(start + fragment.Length - 1);
        return (first.LineNumber + 1, start - first.Start + 1,
            last.LineNumber + 1, start + fragment.Length - last.Start + 1);
    }
}

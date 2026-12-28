using Spectre.Console;
using System.Text.RegularExpressions;
using Styly.Cli;
using Styly.Core;

namespace Styly.Tests.Cli;

[Collection("CLI working directory")]
public sealed partial class ProjectFormatOutputTests
{
    [Fact]
    public async Task ProjectFormatOutput_ProjectFormatHidesFileDetailsUnlessVerboseAndReportsCounts()
    {
        string previousDirectory = Directory.GetCurrentDirectory();
        IAnsiConsole previousConsole = AnsiConsole.Console;
        string directory = Path.Combine(Path.GetTempPath(), $"styly-output-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        using StringWriter output = new();
        try
        {
            Directory.SetCurrentDirectory(directory);
            AnsiConsole.Console = AnsiConsole.Create(new AnsiConsoleSettings
            {
                Out = new AnsiConsoleOutput(output),
                Ansi = AnsiSupport.No,
                ColorSystem = ColorSystemSupport.NoColors
            });
            await File.WriteAllTextAsync(".styly.toml", "include = ['*.cs']");
            await File.WriteAllTextAsync("Stable.cs", CodeFormatter.Reformat("class Stable { }", new FormatOptions()));
            await File.WriteAllTextAsync("Changed.cs", "class Changed{}");
            await File.WriteAllTextAsync("Broken.cs", "class {");

            (await Styly.Cli.Program.Main([])).Should().Be(1);
            string text = StripAnsi(output.ToString());
            text.Should().NotContain("Formatted: Changed.cs");
            text.Should().NotContain("Unchanged: Stable.cs");
            text.Should().Contain("Found 3 files.");
            text.Should().Contain("Loading semantic context...");
            text.Should().Contain("Formatting 0/3 files");
            text.Should().Contain("Formatting 1/3 files");
            text.Should().Contain("Formatting 2/3 files");
            text.Should().Contain("Formatting 3/3 files"); // Failed files count as processed.
            text.Should().NotContain("\u001b[");
            text.Should().Contain("3 files checked, 1 changed, 1 unchanged, 1 failed");

            output.GetStringBuilder().Clear();
            await File.WriteAllTextAsync("Changed.cs", "class Changed{}");
            (await Styly.Cli.Program.Main(["--verbose"])).Should().Be(1);
            text = StripAnsi(output.ToString());
            text.Should().Contain("Unchanged: Stable.cs");
            text.Should().Contain("Formatted: Changed.cs");
            text.Should().NotContain("Formatting 0/3 files"); // File lines are progress in verbose mode.
            text.Should().Contain("3 files checked, 1 changed, 1 unchanged, 1 failed");
        }
        finally
        {
            AnsiConsole.Console = previousConsole;
            Directory.SetCurrentDirectory(previousDirectory);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ProjectFormatOutput_InteractiveBarShowsLiveCompletedCount()
    {
        using StringWriter writer = new();
        IAnsiConsole console = AnsiConsole.Create(new AnsiConsoleSettings
        {
            Out = new AnsiConsoleOutput(writer),
            Ansi = AnsiSupport.Yes,
            Interactive = InteractionSupport.Yes,
            // CI enrichment disables interactivity; test the real live renderer.
            Enrichment = new ProfileEnrichment { UseDefaultEnrichers = false }
        });
        console.Profile.Capabilities.Interactive.Should().BeTrue();
        console.Profile.Capabilities.Ansi.Should().BeTrue();

        await ProjectFormatCommand.RunWithProgressAsync(console, 3, check: false, async completed =>
        {
            writer.ToString().Should().Contain("Formatting 0/3 files");
            completed(1);
            writer.ToString().Should().Contain("Formatting 1/3 files");
            await Task.Delay(150); // The bar remains visible while a file is being formatted.
            completed(2);
            completed(3);
        });

        string text = writer.ToString();
        text.Should().Contain("Formatting 2/3 files");
        text.Should().Contain("Formatting 3/3 files");
        text.LastIndexOf("Formatting 1/3 files", StringComparison.Ordinal).Should()
            .BeLessThan(text.LastIndexOf("Formatting 2/3 files", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ProjectFormatOutput_PlainProgressShowsCountsWithoutSpammingLogs()
    {
        using StringWriter writer = new();
        IAnsiConsole console = AnsiConsole.Create(new AnsiConsoleSettings
        {
            Out = new AnsiConsoleOutput(writer),
            Ansi = AnsiSupport.No,
            Interactive = InteractionSupport.No
        });

        await ProjectFormatCommand.RunWithPlainProgressAsync(console, 322, check: true, completed =>
        {
            for (int count = 1; count <= 322; count++)
            {
                completed(count);
            }

            return Task.CompletedTask;
        });

        string[] lines = writer.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        lines[0].Should().Be("Checking 0/322 files");
        lines.Should().Contain("Checking 1/322 files");
        lines[^1].Should().Be("Checking 322/322 files");
        lines.Length.Should().BeLessThan(15);
        writer.ToString().Should().NotContain("\u001b[");
    }

    [Fact]
    public async Task ProjectFormatOutput_CheckDoesNotWriteAndSignalsNeededChanges()
    {
        string previousDirectory = Directory.GetCurrentDirectory();
        string directory = Path.Combine(Path.GetTempPath(), $"styly-check-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            Directory.SetCurrentDirectory(directory);
            await File.WriteAllTextAsync(".styly.toml", "include = ['*.cs']");
            const string original = "class Changed{}";
            await File.WriteAllTextAsync("Changed.cs", original);
            (await Styly.Cli.Program.Main(["format", "--check"])).Should().Be(1);
            (await File.ReadAllTextAsync("Changed.cs")).Should().Be(original);
            (await Styly.Cli.Program.Main([])).Should().Be(0);
            string formatted = await File.ReadAllTextAsync("Changed.cs");
            formatted.Should().NotBe(original);
            (await Styly.Cli.Program.Main(["format", "--check"])).Should().Be(0);
            (await File.ReadAllTextAsync("Changed.cs")).Should().Be(formatted);
        }
        finally
        {
            Directory.SetCurrentDirectory(previousDirectory);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ProjectFormatOutput_CheckReportsEnabledNamingFindingsWithoutRenaming()
    {
        string previousDirectory = Directory.GetCurrentDirectory();
        string directory = Path.Combine(Path.GetTempPath(), $"styly-naming-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            Directory.SetCurrentDirectory(directory);
            await File.WriteAllTextAsync(".styly.toml", "include = ['*.cs']\n[naming]\ncheck_interface_prefix = true");
            string source = CodeFormatter.Reformat("interface Widget {}", new FormatOptions());
            await File.WriteAllTextAsync("Widget.cs", source);
            (await Styly.Cli.Program.Main(["--check"])).Should().Be(1);
            (await File.ReadAllTextAsync("Widget.cs")).Should().Be(source);
            // The newer grouped rule must also be run by the CLI, independently of legacy switches.
            await File.WriteAllTextAsync(".styly.toml", "include = ['*.cs']\n[naming.interfaces]\nseverity = 'suggestion'");
            (await Styly.Cli.Program.Main(["--check"])).Should().Be(1);
            (await File.ReadAllTextAsync("Widget.cs")).Should().Be(source);
            // Plain formatting does not turn opt-in naming checks into unsafe renames.
            (await Styly.Cli.Program.Main([])).Should().Be(0);
            (await File.ReadAllTextAsync("Widget.cs")).Should().Be(source);
        }
        finally
        {
            Directory.SetCurrentDirectory(previousDirectory);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Check_WithTestMethodNaming_ReportsWithoutRenaming()
    {
        string previousDirectory = Directory.GetCurrentDirectory();
        string directory = Path.Combine(Path.GetTempPath(), $"styly-test-naming-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            Directory.SetCurrentDirectory(directory);
            await File.WriteAllTextAsync(".styly.toml", "include = ['*.cs']\n[naming.test_methods]\nseverity = 'error'");
            string source = CodeFormatter.Reformat(
                "class WidgetTests { [Fact] public void Create_WithNullRequest_ReturnsBadRequest() { } [Fact] public void CreateWithNullRequest() { } }",
                new FormatOptions());
            await File.WriteAllTextAsync("WidgetTests.cs", source);

            (await Styly.Cli.Program.Main(["--check"])).Should().Be(1);
            (await File.ReadAllTextAsync("WidgetTests.cs")).Should().Be(source);
            (await Styly.Cli.Program.Main([])).Should().Be(0);
            (await File.ReadAllTextAsync("WidgetTests.cs")).Should().Be(source);

            string validSource = source.Replace(
                "CreateWithNullRequest",
                "Update_ReturnsBadRequest",
                StringComparison.Ordinal);
            await File.WriteAllTextAsync("WidgetTests.cs", validSource);
            (await Styly.Cli.Program.Main(["--check"])).Should().Be(0);
            (await File.ReadAllTextAsync("WidgetTests.cs")).Should().Be(validSource);
        }
        finally
        {
            Directory.SetCurrentDirectory(previousDirectory);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ProjectFormatOutput_IndividualNativeChecksRunWithoutWritingAndFormattingCanBeDisabled()
    {
        string previousDirectory = Directory.GetCurrentDirectory();
        string directory = Path.Combine(Path.GetTempPath(), $"styly-native-check-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            Directory.SetCurrentDirectory(directory);
            const string source = "class C { int M() => 1; void N() { M(); } }";
            await File.WriteAllTextAsync("C.cs", source);
            await File.WriteAllTextAsync(".styly.toml", "include = ['*.cs']\n[checks]\nformatting = 'off'\nignored_invocation_result = 'warning'");
            (await Styly.Cli.Program.Main(["--check"])).Should().Be(1);
            (await File.ReadAllTextAsync("C.cs")).Should().Be(source);
            await File.WriteAllTextAsync(".styly.toml", "include = ['*.cs']\n[checks]\nformatting = 'off'\nignored_invocation_result = 'off'");
            (await Styly.Cli.Program.Main(["--check"])).Should().Be(0);
            (await File.ReadAllTextAsync("C.cs")).Should().Be(source);
        }
        finally
        {
            Directory.SetCurrentDirectory(previousDirectory);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ProjectFormatOutput_NamingCategoryCanSuppressEnabledNamingChecks()
    {
        string previousDirectory = Directory.GetCurrentDirectory();
        string directory = Path.Combine(Path.GetTempPath(), $"styly-naming-category-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            Directory.SetCurrentDirectory(directory);
            await File.WriteAllTextAsync(".styly.toml", "include = ['*.cs']\n[naming]\ncheck_interface_prefix = true\n[checks.categories]\nnaming = 'off'");
            string source = CodeFormatter.Reformat("interface Widget {}", new FormatOptions());
            await File.WriteAllTextAsync("Widget.cs", source);
            (await Styly.Cli.Program.Main(["--check"])).Should().Be(0);
            (await File.ReadAllTextAsync("Widget.cs")).Should().Be(source);
        }
        finally
        {
            Directory.SetCurrentDirectory(previousDirectory);
            Directory.Delete(directory, recursive: true);
        }
    }

    private static string StripAnsi(string text)
    {
        return MyRegex.Replace(text, "");
    }

    [GeneratedRegex(@"\x1B\[[0-9;]*m")]
    private static partial Regex MyRegex { get; }
}

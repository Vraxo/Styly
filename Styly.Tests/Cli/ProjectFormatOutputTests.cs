using Spectre.Console;
using System.Text.RegularExpressions;
using Styly.Core;

namespace Styly.Tests.Cli;

[Collection("CLI working directory")]
public sealed class ProjectFormatOutputTests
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

            Assert.Equal(1, await Styly.Cli.Program.Main([]));
            string text = StripAnsi(output.ToString());
            Assert.DoesNotContain("Formatted: Changed.cs", text);
            Assert.DoesNotContain("Unchanged: Stable.cs", text);
            Assert.Contains("3 files checked, 1 changed, 1 unchanged, 1 failed", text);

            output.GetStringBuilder().Clear();
            await File.WriteAllTextAsync("Changed.cs", "class Changed{}");
            Assert.Equal(1, await Styly.Cli.Program.Main(["--verbose"]));
            text = StripAnsi(output.ToString());
            Assert.Contains("Unchanged: Stable.cs", text);
            Assert.Contains("Formatted: Changed.cs", text);
            Assert.Contains("3 files checked, 1 changed, 1 unchanged, 1 failed", text);
        }
        finally
        {
            AnsiConsole.Console = previousConsole;
            Directory.SetCurrentDirectory(previousDirectory);
            Directory.Delete(directory, recursive: true);
        }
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
            Assert.Equal(1, await Styly.Cli.Program.Main(["format", "--check"]));
            Assert.Equal(original, await File.ReadAllTextAsync("Changed.cs"));
            Assert.Equal(0, await Styly.Cli.Program.Main([]));
            string formatted = await File.ReadAllTextAsync("Changed.cs");
            Assert.NotEqual(original, formatted);
            Assert.Equal(0, await Styly.Cli.Program.Main(["format", "--check"]));
            Assert.Equal(formatted, await File.ReadAllTextAsync("Changed.cs"));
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
            Assert.Equal(1, await Styly.Cli.Program.Main(["--check"]));
            Assert.Equal(source, await File.ReadAllTextAsync("Widget.cs"));
            // The newer grouped rule must also be run by the CLI, independently of legacy switches.
            await File.WriteAllTextAsync(".styly.toml", "include = ['*.cs']\n[naming.interfaces]\nseverity = 'suggestion'");
            Assert.Equal(1, await Styly.Cli.Program.Main(["--check"]));
            Assert.Equal(source, await File.ReadAllTextAsync("Widget.cs"));
            // Plain formatting does not turn opt-in naming checks into unsafe renames.
            Assert.Equal(0, await Styly.Cli.Program.Main([]));
            Assert.Equal(source, await File.ReadAllTextAsync("Widget.cs"));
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

            Assert.Equal(1, await Styly.Cli.Program.Main(["--check"]));
            Assert.Equal(source, await File.ReadAllTextAsync("WidgetTests.cs"));
            Assert.Equal(0, await Styly.Cli.Program.Main([]));
            Assert.Equal(source, await File.ReadAllTextAsync("WidgetTests.cs"));

            string validSource = source.Replace(
                "CreateWithNullRequest",
                "Update_ReturnsBadRequest",
                StringComparison.Ordinal);
            await File.WriteAllTextAsync("WidgetTests.cs", validSource);
            Assert.Equal(0, await Styly.Cli.Program.Main(["--check"]));
            Assert.Equal(validSource, await File.ReadAllTextAsync("WidgetTests.cs"));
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
            Assert.Equal(1, await Styly.Cli.Program.Main(["--check"]));
            Assert.Equal(source, await File.ReadAllTextAsync("C.cs"));
            await File.WriteAllTextAsync(".styly.toml", "include = ['*.cs']\n[checks]\nformatting = 'off'\nignored_invocation_result = 'off'");
            Assert.Equal(0, await Styly.Cli.Program.Main(["--check"]));
            Assert.Equal(source, await File.ReadAllTextAsync("C.cs"));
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
            Assert.Equal(0, await Styly.Cli.Program.Main(["--check"]));
            Assert.Equal(source, await File.ReadAllTextAsync("Widget.cs"));
        }
        finally
        {
            Directory.SetCurrentDirectory(previousDirectory);
            Directory.Delete(directory, recursive: true);
        }
    }

    private static string StripAnsi(string text) => Regex.Replace(text, @"\x1B\[[0-9;]*m", "");
}

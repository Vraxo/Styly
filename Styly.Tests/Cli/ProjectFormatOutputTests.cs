using Spectre.Console;
using System.Text.RegularExpressions;
using Styly.Core;

namespace Styly.Tests.Cli;

[Collection("CLI working directory")]
public sealed partial class ProjectFormatOutputTests
{
    [Fact]
    public async Task ProjectFormatHidesFileDetailsUnlessVerboseAndReportsCounts()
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
    private static string StripAnsi(string text)
    {
        return MyRegex.Replace(text, "");
    }

    [GeneratedRegex(@"\x1B\[[0-9;]*m")]
    private static partial Regex MyRegex { get; }
}

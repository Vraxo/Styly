using System.ComponentModel;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Styly.Cli;

public sealed class DiagnosticSettings : CommandSettings
{
    [CommandArgument(0, "[path]")]
    [Description("Solution, project, or directory (defaults to the current directory).")]
    public string Path { get; set; } = ".";

    [CommandOption("--log <file>")]
    [Description("Check a saved build/publish log instead of running the SDK (check only).")]
    public string? Log { get; set; }

    public override ValidationResult Validate()
    {
        if (Log is not null)
        {
            return File.Exists(Log)
                ? ValidationResult.Success()
                : ValidationResult.Error("The build log does not exist.");
        }

        return File.Exists(Path) || Directory.Exists(Path)
            ? ValidationResult.Success()
            : ValidationResult.Error("The project, solution, or directory does not exist.");
    }
}

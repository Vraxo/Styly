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

    [CommandOption("--only <ruleId>")]
    [Description("Limit this run to this diagnostic rule (repeatable or comma-separated, e.g. xUnit1051; 'fix' only), applying its .styly.toml preference ('fix' fixes it, 'check' reports only, 'off' ignores it) and ignoring all other rules. The file is not edited.")]
    public string[] Only { get; set; } = [];

    [CommandOption("--include <file>")]
    [Description("Only apply fixes to this file or folder, relative to the project/solution (repeatable or comma-separated; globs allowed; 'fix' only). Passed to 'dotnet format analyzers --include'.")]
    public string[] Include { get; set; } = [];

    [CommandOption("--verbose")]
    [Description("Print the full SDK log in addition to live progress and findings.")]
    public bool Verbose { get; set; }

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

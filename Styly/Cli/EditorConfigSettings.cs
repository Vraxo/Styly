using System.ComponentModel;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Styly.Cli;

/// <summary>Settings for the opt-in SDK EditorConfig operation.</summary>
public sealed class EditorConfigSettings : CommandSettings
{
    [CommandArgument(0, "[path]")]
    [Description("Solution, project, or directory (defaults to the current directory).")]
    public string Path { get; set; } = ".";

    [CommandOption("--fix")]
    [Description("Apply available SDK formatting and analyzer fixes in place instead of checking only.")]
    public bool Fix { get; set; }

    public override ValidationResult Validate()
    {
        return File.Exists(Path) || Directory.Exists(Path)
            ? ValidationResult.Success()
            : ValidationResult.Error("The project, solution, or directory does not exist.");
    }
}

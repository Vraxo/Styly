using System.ComponentModel;
using Spectre.Console.Cli;
using Spectre.Console;

namespace Styly.Cli;

/// <summary>Options for formatting files matched by the project configuration.</summary>
public sealed class ProjectFormatSettings : CommandSettings
{
    /// <summary>Report files that would change without writing them.</summary>
    [CommandOption("--check")]
    [Description("Check formatting without modifying files; return a nonzero status if changes are needed.")]
    public bool Check { get; set; }

    /// <summary>Load semantic context from this C# project instead of an ad hoc project.</summary>
    [CommandOption("--project <PROJECT>")]
    [Description("Load the specified .csproj for semantic context (restore first).")]
    public string? Project { get; set; }

    /// <summary>Load semantic context from a solution instead of an ad hoc project.</summary>
    [CommandOption("--solution <SOLUTION>")]
    [Description("Load the specified .sln or .slnx for semantic context (restore first).")]
    public string? Solution { get; set; }

    /// <inheritdoc />
    public override ValidationResult Validate() => Project is not null && Solution is not null
        ? ValidationResult.Error("Specify only one of --project and --solution.")
        : ValidationResult.Success();

    /// <summary>Print changed and unchanged files and full exception details for failures.</summary>
    [CommandOption("-v|--verbose")]
    [Description("Show changed and unchanged files and full exception details for failures.")]
    public bool Verbose { get; set; }
}

using System.ComponentModel;
using Spectre.Console.Cli;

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

    /// <summary>Print changed and unchanged files and full exception details for failures.</summary>
    [CommandOption("-v|--verbose")]
    [Description("Show changed and unchanged files and full exception details for failures.")]
    public bool Verbose { get; set; }
}

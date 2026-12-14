using System.ComponentModel;
using Spectre.Console.Cli;

namespace Styly.Cli;

/// <summary>Options for formatting files matched by the project configuration.</summary>
public sealed class ProjectFormatSettings : CommandSettings
{
    /// <summary>Print changed and unchanged files and full exception details for failures.</summary>
    [CommandOption("-v|--verbose")]
    [Description("Show changed and unchanged files and full exception details for failures.")]
    public bool Verbose { get; set; }
}

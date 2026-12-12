using System.ComponentModel;
using Spectre.Console.Cli;

namespace Styly.Cli;

/// <summary>Options for formatting files matched by the project configuration.</summary>
public sealed class ProjectFormatSettings : CommandSettings
{
    /// <summary>Print each unchanged file in addition to changed files and the summary.</summary>
    [CommandOption("-v|--verbose")]
    [Description("Show unchanged files as well as changed files.")]
    public bool Verbose { get; set; }
}

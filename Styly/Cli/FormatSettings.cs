using Spectre.Console;
using Spectre.Console.Cli;
using Styly.Namespace;
using System.ComponentModel;

namespace Styly.Cli;

/// <summary>
/// Settings for the format-file command.
/// </summary>
public sealed class FormatSettings : CommandSettings
{
    /// <summary>The C# file to format.</summary>
    [CommandArgument(0, "<file>")]
    [Description("The C# file to format.")]
    public string? File { get; set; }

    /// <summary>Namespace format override.</summary>
    [CommandOption("--namespace-format <format>")]
    [Description("Namespace format override.")]
    [DefaultValue(NamespaceFormat.File)]
    public NamespaceFormat NamespaceFormat { get; set; } = NamespaceFormat.File;

    /// <summary>Wrap unguarded JS interop calls in a try/catch (BL0016 fix).</summary>
    [CommandOption("--guard-js-interop")]
    [Description("Wrap unguarded JS interop calls in a try/catch (BL0016 fix).")]
    public bool GuardJsInterop { get; set; }

    /// <inheritdoc />
    public override ValidationResult Validate()
    {
        if (string.IsNullOrWhiteSpace(File))
        {
            return ValidationResult.Error("Missing required argument '<file>'.");
        }

        if (!System.IO.File.Exists(File))
        {
            return ValidationResult.Error($"File '{File}' does not exist.");
        }

        return ValidationResult.Success();
    }
}

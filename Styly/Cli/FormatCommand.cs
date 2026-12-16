using Spectre.Console;
using Spectre.Console.Cli;
using Styly.Core;
using Styly.JsInterop;

namespace Styly.Cli;

/// <summary>
/// Formats a single file without project context.
/// </summary>
public sealed class FormatCommand : AsyncCommand<FormatSettings>
{
    /// <inheritdoc />
    public override async Task<int> ExecuteAsync(CommandContext context, FormatSettings settings, CancellationToken cancellationToken)
    {
        FileInfo file = new(settings.File!);

        AnsiConsole.MarkupLine($"Processing [bold]{Markup.Escape(file.Name)}[/]...");

        try
        {
            var (source, encoding) = await SourceFile.ReadAsync(file.FullName, cancellationToken);
            string formatted = await CodeFormatter.ReformatScriptAsync(source, new FormatOptions
            {
                Namespace = settings.NamespaceFormat,
                JsInterop = new JsInteropOptions { GuardUnguardedCalls = settings.GuardJsInterop }
            });

            if (source != formatted)
            {
                await File.WriteAllTextAsync(file.FullName, formatted, encoding, cancellationToken);
                AnsiConsole.MarkupLine("  [green]Status: Formatted[/]");
            }
            else
            {
                AnsiConsole.MarkupLine("  [dim]Status: Unchanged[/]");
            }

            return 0;
        }
        catch (Exception ex)
        {
            CliOutput.Error($"  Failed: {file.Name} ({ex.Message})");
            return 1;
        }
    }
}

using Spectre.Console;

namespace Styly.Cli;

/// <summary>
/// Shared Spectre.Console-based output helpers used by the Styly command line.
/// </summary>
/// <remarks>
/// Messages passed to these helpers are plain text and are escaped before being rendered,
/// so callers never have to deal with markup injection from file names or exception messages.
/// </remarks>
public static class CliOutput
{
    private static readonly IAnsiConsole ErrorConsole = AnsiConsole.Create(new AnsiConsoleSettings
    {
        Out = new AnsiConsoleOutput(Console.Error)
    });

    /// <summary>Writes an informational message to the standard output.</summary>
    public static void Info(string message)
    {
        AnsiConsole.MarkupLine(Markup.Escape(message));
    }

    /// <summary>Writes a success message to the standard output.</summary>
    public static void Success(string message)
    {
        AnsiConsole.MarkupLine($"[green]{Markup.Escape(message)}[/]");
    }

    /// <summary>Writes a warning message to the standard output.</summary>
    public static void Warning(string message)
    {
        AnsiConsole.MarkupLine($"[yellow]{Markup.Escape(message)}[/]");
    }

    /// <summary>Writes a dimmed message to the standard output.</summary>
    public static void Dim(string message)
    {
        AnsiConsole.MarkupLine($"[dim]{Markup.Escape(message)}[/]");
    }

    /// <summary>Writes an error message to the standard error stream.</summary>
    public static void Error(string message)
    {
        ErrorConsole.MarkupLine($"[red]{Markup.Escape(message)}[/]");
    }
}

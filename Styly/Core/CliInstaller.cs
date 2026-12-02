using Spectre.Console;

namespace Styly.Core;

public static class CliInstaller
{
    /// <summary>
    /// Adds the tool's directory to the user's PATH.
    /// </summary>
    /// <returns>0 on success, 1 on failure.</returns>
    public static int InstallPath()
    {
        try
        {
            string? exeDir = AppContext.BaseDirectory;

            if (string.IsNullOrEmpty(exeDir))
            {
                CliOutput.Error("Error: Could not determine the application's directory.");
                return 1;
            }

            // Normalize the directory path by removing any trailing slashes.
            exeDir = exeDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            AnsiConsole.MarkupLine($"Application directory: [blue]{Markup.Escape(exeDir)}[/]");

            const EnvironmentVariableTarget scope = EnvironmentVariableTarget.User;

            string pathVar = Environment.GetEnvironmentVariable("PATH", scope)
                ?? string.Empty;

            string[] paths = pathVar.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);

            if (paths.Contains(exeDir, StringComparer.OrdinalIgnoreCase))
            {
                PrintAlreadyInstalled();
                return 0;
            }

            Install(exeDir, scope, pathVar);
            return 0;
        }
        catch (Exception ex)
        {
            CliOutput.Error($"An unexpected error occurred: {ex.Message}");
            return 1;
        }
    }

    private static void Install(string exeDir, EnvironmentVariableTarget scope, string pathVar)
    {
        string newPath = GetNewPath(exeDir, pathVar);

        Environment.SetEnvironmentVariable("PATH", newPath, scope);

        CliOutput.Success("Successfully added the application directory to your user PATH.");
        CliOutput.Success("Please restart your terminal session for the changes to take effect.");
    }

    private static string GetNewPath(string exeDir, string pathVar)
    {
        return string.IsNullOrEmpty(pathVar)
            ? exeDir
            : $"{pathVar}{Path.PathSeparator}{exeDir}";
    }

    private static void PrintAlreadyInstalled()
    {
        CliOutput.Warning("The application directory is already in your PATH.");
    }
}

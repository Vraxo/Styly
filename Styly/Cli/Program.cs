using Spectre.Console.Cli;
using Styly.Diagnostics;

namespace Styly.Cli;

/// <summary>
/// A .NET code formatter. Automatically finds .styly.toml and processes C# files.
/// </summary>
public static class Program
{
    public static Task<int> Main(string[] args)
    {
        CommandApp<ProjectFormatCommand> app = new();
        app.WithDescription("A .NET code formatter. Automatically finds .styly.toml and processes C# files.");

        app.Configure(config =>
        {
            config.SetApplicationName("styly");
            config.UseAssemblyInformationalVersion();
            config.AddCommand<ProjectFormatCommand>("format")
                .WithDescription("Formats files matched by the nearest .styly.toml file.");
            config.AddCommand<CheckCommand>("check")
                .WithDescription("Reports supported compiler/analyzer diagnostics and actionable guidance.");
            config.AddCommand<FixCommand>("fix")
                .WithDescription($"Applies available code fixes for {string.Join("/", SupportedDiagnostics.FixableRuleIds)} and reports remaining diagnostics. Use --only/--include to trial a single rule/file.");
            config.AddCommand<EditorConfigCommand>("editorconfig")
                .WithDescription("Check or apply SDK-supported EditorConfig formatting and analyzer fixes.");
            config.AddCommand<InitCommand>("init")
                .WithDescription("Initializes a default .styly.toml configuration file.");
            config.AddCommand<FormatCommand>("format-file")
                .WithDescription("Formats a single file without project context.");
        });

        return app.RunAsync(args);
    }
}

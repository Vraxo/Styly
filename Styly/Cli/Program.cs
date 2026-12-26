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
        // `--only`/`--include` belong to `fix`. Without the subcommand, args
        // fall through to the default `format` command, which would silently
        // reformat the whole tree instead of applying a diagnostic fix (and a
        // bare `styly --only xUnit1051` in a solution directory looks like it
        // should mean `styly fix --only xUnit1051`, whose path defaults to ".").
        // Reject explicitly before any command runs.
        if (args.Length > 0 && args[0] != "fix"
            && args.Any(arg => arg == "--only" || arg == "--include"
                || arg.StartsWith("--only=", StringComparison.Ordinal)
                || arg.StartsWith("--include=", StringComparison.Ordinal)))
        {
            CliOutput.Error("--only and --include require the 'fix' subcommand, e.g. 'styly fix --only xUnit1051' (the project/solution path defaults to the current directory). Bare 'styly' runs 'format' and would reformat files instead.");
            return Task.FromResult(2);
        }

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
            config.AddCommand<SchemaCommand>("schema")
                .WithDescription("Prints the JSON Schema for .styly.json (defaults are included as 'default').");
            config.AddCommand<FormatCommand>("format-file")
                .WithDescription("Formats a single file without project context.");
        });

        return app.RunAsync(args);
    }
}

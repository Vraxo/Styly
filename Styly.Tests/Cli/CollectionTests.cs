using Styly.Cli;
using Spectre.Console.Cli;

namespace Styly.Tests.Cli;

/// <summary>
/// Scratch copy of the Styly command line. Not part of the shipped tool.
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
            config.AddCommand<FormatCommand>("format-file")
                .WithDescription("Formats a single file without project context.");
            config.AddCommand<InitCommand>("init")
                .WithDescription("Initializes a default .styly.toml configuration file.");
        });

        return app.RunAsync(args);
    }
}

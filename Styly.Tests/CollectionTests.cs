using Spectre.Console.Cli;
using Styly.Configuration;
using Styly.Core;
using System.Text.Json;
using Tomlyn;

namespace Styly.Tests;

/// <summary>
/// Scratch copy of the Styly command line with an additional
/// 'init' command. Not part of the shipped tool.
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
            config.AddCommand<FormatCommand>("format")
                .WithDescription("Formats a single file without project context.");
            config.AddCommand<InitCommand>("init")
                .WithDescription("Initializes a default .styly.toml configuration file.");
            config.AddCommand<InstallPathCommand>("install-path")
                .WithDescription("Adds the tool to the user's PATH.");
        });

        return app.RunAsync(args);
    }
}

/// <summary>
/// Initializes a default .styly.toml configuration file.
/// </summary>
public sealed class InitCommand : Command
{
    /// <inheritdoc />
    public override int Execute(CommandContext context, CancellationToken cancellationToken)
    {
        string path = Path.Combine(Directory.GetCurrentDirectory(), ".styly.toml");

        if (File.Exists(path))
        {
            CliOutput.Error($"Error: Configuration file already exists at '{path}'.");
            return 1;
        }

        try
        {
            StylyConfig defaultConfig = new();
            TomlSerializerOptions options = new()
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            };

            string toml = TomlSerializer.Serialize(defaultConfig, options);
            File.WriteAllText(path, toml, cancellationToken);

            CliOutput.Success($"Successfully created '.styly.toml' at '{path}'.");
            return 0;
        }
        catch (Exception ex)
        {
            CliOutput.Error($"Error creating configuration file: {ex.Message}");
            return 1;
        }
    }
}

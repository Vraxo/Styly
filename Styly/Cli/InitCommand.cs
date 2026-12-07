using Spectre.Console.Cli;
using Styly.Core;
using System.Text.Json;
using Tomlyn;

namespace Styly.Cli;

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
            cancellationToken.ThrowIfCancellationRequested();
            using (FileStream stream = new(path, FileMode.CreateNew, FileAccess.Write))
            using (StreamWriter writer = new(stream))
            {
                writer.Write(toml);
            }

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

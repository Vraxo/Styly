using Spectre.Console.Cli;
using System.Text.Json;

namespace Styly.Cli;

/// <summary>
/// Prints the JSON Schema for .styly.json to standard output.
/// </summary>
public sealed class SchemaCommand : Command
{
    /// <inheritdoc />
    public override int Execute(CommandContext context, CancellationToken cancellationToken)
    {
        string json = ConfigurationJsonSchema.Create().ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        Console.Out.Write(json + Environment.NewLine);
        return 0;
    }
}

using Styly.Core;
using System.Text.Json;
using Tomlyn;
using Tomlyn.Model;

namespace Styly.Cli;

/// <summary>Shared TOML naming and layout for configuration generation and loading.</summary>
public static class ConfigurationToml
{
    private static readonly TomlSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    public static string SerializeDefault()
    {
        string toml = TomlSerializer.Serialize(new StylyConfig(), Options);
        // Apply layout only to serializer output, never to user strings or comments.
        // Defaults contain no multiline strings; table headers start at column zero.
        List<string> lines = [];
        foreach (string line in toml.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
        {
            if (line.StartsWith('[') && lines.Count > 0 && !string.IsNullOrWhiteSpace(lines[^1]))
            {
                lines.Add("");
            }
            lines.Add(line);
        }
        return string.Join(Environment.NewLine, lines).TrimEnd() + Environment.NewLine;
    }

    public static StylyConfig Deserialize(string toml)
    {
        // Normalize parsed keys, not raw text: values and quoted strings stay intact.
        // This accepts both earlier camelCase configs and new snake_case configs.
        TomlTable table = TomlSerializer.Deserialize<TomlTable>(toml) ?? new();
        TomlTable normalized = NormalizeKeys(table);
        if (normalized.TryGetValue("diagnostics", out object? diagnostics) && diagnostics is TomlTable diagnosticTable)
        {
            var names = typeof(DiagnosticOptions).GetProperties()
                .Select(property => JsonNamingPolicy.SnakeCaseLower.ConvertName(property.Name))
                .ToHashSet(StringComparer.Ordinal);
            foreach (var entry in diagnosticTable)
                if (!names.Contains(entry.Key))
                    throw new InvalidDataException($"Unknown diagnostics setting '{entry.Key}'.");
        }
        return TomlSerializer.Deserialize<StylyConfig>(TomlSerializer.Serialize(normalized), Options) ?? new();
    }

    private static TomlTable NormalizeKeys(TomlTable table)
    {
        TomlTable normalized = new();
        foreach (KeyValuePair<string, object> entry in table)
        {
            string key = JsonNamingPolicy.SnakeCaseLower.ConvertName(entry.Key);
            if (normalized.ContainsKey(key))
            {
                throw new InvalidDataException($"Configuration contains conflicting names for '{key}'. Use one spelling only.");
            }
            normalized.Add(key, entry.Value is TomlTable child ? NormalizeKeys(child) : entry.Value);
        }
        return normalized;
    }
}

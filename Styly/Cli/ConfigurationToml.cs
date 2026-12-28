using Styly.Core;
using System.Reflection;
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
        string serialized = TomlSerializer.Serialize(new StylyConfig(), Options);
        TomlTable table = TomlSerializer.Deserialize<TomlTable>(serialized) ?? [];
        ConvertEnumValues(table, typeof(StylyConfig), toNames: true);
        string toml = TomlSerializer.Serialize(table);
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
        return FromTable(TomlSerializer.Deserialize<TomlTable>(toml) ?? []);
    }

    /// <summary>Loads a .styly.json file. JSON is converted to the same table the TOML loader uses, so both formats share every rule.</summary>
    public static StylyConfig DeserializeJson(string json)
    {
        return FromTable(JsonToTomlTable(json));
    }

    /// <summary>Loads a configuration file, choosing the parser from its extension.</summary>
    public static StylyConfig LoadFile(string path)
    {
        return path.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
            ? DeserializeJson(File.ReadAllText(path))
            : Deserialize(File.ReadAllText(path));
    }

    private static TomlTable JsonToTomlTable(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json, new JsonDocumentOptions
        {
            AllowTrailingCommas = true,
            CommentHandling = JsonCommentHandling.Skip
        });
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("A JSON configuration must be an object at the top level.");
        }

        return (TomlTable)ToTomlValue(document.RootElement);
    }

    private static object ToTomlValue(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            TomlTable table = [];
            foreach (JsonProperty property in element.EnumerateObject())
            {
                table.Add(property.Name, ToTomlValue(property.Value));
            }

            return table;
        }

        if (element.ValueKind == JsonValueKind.Array)
        {
            TomlArray array = [];
            foreach (JsonElement item in element.EnumerateArray())
            {
                array.Add(ToTomlValue(item));
            }

            return array;
        }

        if (element.ValueKind == JsonValueKind.String)
        {
            return element.GetString()!;
        }

        if (element.ValueKind == JsonValueKind.True)
        {
            return true;
        }

        if (element.ValueKind == JsonValueKind.False)
        {
            return false;
        }

        if (element.ValueKind == JsonValueKind.Number)
        {
            return element.TryGetInt64(out long integer) ? integer : element.GetDouble();
        }

        throw new InvalidDataException("JSON null is not supported; omit the setting to use its default.");
    }

    private static StylyConfig FromTable(TomlTable table)
    {
        // Normalize parsed keys, not raw text: values and quoted strings stay intact.
        // This accepts both earlier camelCase configs and new snake_case configs.
        TomlTable normalized = NormalizeKeys(table);
        if (normalized.TryGetValue("diagnostics", out object? diagnostics))
        {
            if (diagnostics is not TomlTable diagnosticTable)
            {
                throw new InvalidDataException("'diagnostics' must be a table.");
            }

            NormalizeDiagnosticSettings(diagnosticTable);
        }
        ValidateKnownKeys(normalized, typeof(StylyConfig));
        ApplyNamingRuleDefaults(normalized);
        ConvertEnumValues(normalized, typeof(StylyConfig), toNames: false);
        return TomlSerializer.Deserialize<StylyConfig>(TomlSerializer.Serialize(normalized), Options) ?? new();
    }

    // Rejects keys that do not match a property of the option class, so typos fail
    // loudly instead of being silently ignored. Only nested option objects are
    // descended into; collections and scalar values are checked by the deserializer.
    private static void ValidateKnownKeys(TomlTable table, Type type, string path = "")
    {
        Dictionary<string, PropertyInfo> properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .ToDictionary(p => JsonNamingPolicy.SnakeCaseLower.ConvertName(p.Name), p => p, StringComparer.Ordinal);
        foreach (var entry in table)
        {
            string keyPath = path.Length == 0 ? entry.Key : $"{path}.{entry.Key}";
            if (!properties.TryGetValue(entry.Key, out PropertyInfo? property))
            {
                throw new InvalidDataException(
                    $"Unknown setting '{keyPath}'.{SuggestionFor(entry.Key, properties.Keys)}");
            }

            if (entry.Value is TomlTable child)
            {
                Type childType = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
                if (IsOptionsType(childType))
                {
                    ValidateKnownKeys(child, childType, keyPath);
                }
            }
        }
    }

    private static bool IsOptionsType(Type type)
    {
        return type.IsClass && type != typeof(string) && !typeof(System.Collections.IEnumerable).IsAssignableFrom(type);
    }

    private static string SuggestionFor(string key, IEnumerable<string> candidates)
    {
        string? best = null;
        int bestDistance = int.MaxValue;
        foreach (string candidate in candidates)
        {
            int distance = EditDistance(key, candidate);
            if (distance < bestDistance)
            {
                best = candidate;
                bestDistance = distance;
            }
        }

        int limit = Math.Max(2, key.Length / 3);
        return best is not null && bestDistance <= limit ? $" Did you mean '{best}'?" : "";
    }

    private static int EditDistance(string a, string b)
    {
        int[,] d = new int[a.Length + 1, b.Length + 1];
        for (int i = 0; i <= a.Length; i++)
        {
            d[i, 0] = i;
        }

        for (int j = 0; j <= b.Length; j++)
        {
            d[0, j] = j;
        }

        for (int i = 1; i <= a.Length; i++)
        {
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
            }
        }
        return d[a.Length, b.Length];
    }

    // Nested TOML tables are materialized as new objects by Tomlyn, which would
    // otherwise discard the per-rule scope and prefix defaults on NamingOptions.
    private static void ApplyNamingRuleDefaults(TomlTable table)
    {
        if (!table.TryGetValue("naming", out object? namingValue) || namingValue is not TomlTable naming)
        {
            return;
        }

        TomlTable defaults = TomlSerializer.Deserialize<TomlTable>(TomlSerializer.Serialize(new StylyConfig(), Options))!;
        TomlTable defaultNaming = (TomlTable)defaults["naming"]!;
        foreach (string name in new[] { "interfaces", "types", "members", "test_methods" })
        {
            if (!naming.TryGetValue(name, out object? value) || value is not TomlTable rule)
            {
                continue;
            }

            TomlTable defaultRule = (TomlTable)defaultNaming[name]!;
            foreach (var entry in defaultRule)
            {
                if (!rule.ContainsKey(entry.Key))
                {
                    rule.Add(entry.Key, entry.Value!);
                }
            }
        }
    }

    private static readonly IReadOnlyDictionary<string, (string Group, string Key)> LegacyDiagnostics =
        new Dictionary<string, (string, string)>(StringComparer.Ordinal)
        {
            ["nullable_assignment"] = ("nullability", "assignment"),
            ["nullable_dereference"] = ("nullability", "dereference"),
            ["nullable_argument"] = ("nullability", "argument"),
            ["nullable_value_access"] = ("nullability", "value_access"),
            ["explicit_format_provider"] = ("culture", "explicit_format_provider"),
            ["explicit_string_comparison"] = ("culture", "explicit_string_comparison"),
            ["seal_internal_types"] = ("types", "seal_internal_types"),
            ["use_concrete_types"] = ("types", "use_concrete_types"),
            ["specific_exceptions"] = ("api", "specific_exceptions"),
            ["hidden_base_members"] = ("api", "hidden_base_members"),
            ["single_file_publish_layout"] = ("publishing", "single_file_publish_layout"),
            ["avoid_blocking_task_operations"] = ("testing", "avoid_blocking_task_operations"),
            ["use_test_cancellation_token"] = ("testing", "use_test_cancellation_token"),
            ["use_collection_assertions"] = ("testing", "use_collection_assertions")
        };

    private static void NormalizeDiagnosticSettings(TomlTable table)
    {
        foreach (var (legacy, target) in LegacyDiagnostics)
        {
            if (!table.TryGetValue(legacy, out object? value))
            {
                continue;
            }

            if (!table.TryGetValue(target.Group, out object? groupValue))
            {
                groupValue = new TomlTable();
                table.Add(target.Group, groupValue);
            }
            if (groupValue is not TomlTable group)
            {
                throw new InvalidDataException($"'diagnostics.{target.Group}' must be a table.");
            }

            if (group.ContainsKey(target.Key))
            {
                throw new InvalidDataException($"Both 'diagnostics.{legacy}' and 'diagnostics.{target.Group}.{target.Key}' are set; use one only.");
            }

            group.Add(target.Key, value);
            table.Remove(legacy);
        }

        var groups = typeof(DiagnosticOptions).GetProperties()
            .ToDictionary(p => JsonNamingPolicy.SnakeCaseLower.ConvertName(p.Name), p => p.PropertyType, StringComparer.Ordinal);
        foreach (var entry in table)
        {
            if (!groups.TryGetValue(entry.Key, out Type? groupType))
            {
                throw new InvalidDataException($"Unknown diagnostics setting '{entry.Key}'.");
            }

            if (entry.Value is not TomlTable group)
            {
                throw new InvalidDataException($"'diagnostics.{entry.Key}' must be a table.");
            }

            var names = groupType.GetProperties().Select(p => JsonNamingPolicy.SnakeCaseLower.ConvertName(p.Name))
                .ToHashSet(StringComparer.Ordinal);
            foreach (var setting in group)
            {
                if (!names.Contains(setting.Key))
                {
                    throw new InvalidDataException($"Unknown diagnostics setting '{entry.Key}.{setting.Key}'.");
                }
            }
        }
    }

    // Tomlyn serializes enums as integers. Translate only known enum properties,
    // keeping legacy numeric files readable without changing arbitrary string values.
    private static void ConvertEnumValues(TomlTable table, Type type, bool toNames, string path = "")
    {
        foreach (PropertyInfo property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            string key = JsonNamingPolicy.SnakeCaseLower.ConvertName(property.Name);
            if (!table.TryGetValue(key, out object? value) || value is null)
            {
                continue;
            }

            string propertyPath = path.Length == 0 ? key : $"{path}.{key}";
            Type propertyType = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            if (propertyType.IsEnum)
            {
                string? name = null;
                if (value is string text)
                {
                    name = Enum.GetNames(propertyType).FirstOrDefault(candidate =>
                        string.Equals(candidate, text, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(JsonNamingPolicy.SnakeCaseLower.ConvertName(candidate), text, StringComparison.OrdinalIgnoreCase));
                }
                else if (value is long or int)
                {
                    long number = Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture);
                    if (number is >= int.MinValue and <= int.MaxValue)
                    {
                        object numeric = Enum.ToObject(propertyType, (int)number);
                        if (Enum.IsDefined(propertyType, numeric))
                        {
                            name = Enum.GetName(propertyType, numeric);
                        }
                    }
                }

                if (name is null)
                {
                    string allowed = string.Join(", ", Enum.GetNames(propertyType)
                        .Select(JsonNamingPolicy.SnakeCaseLower.ConvertName));
                    throw new InvalidDataException($"Invalid value '{value}' for '{propertyPath}'. Use one of: {allowed}.");
                }

                table[key] = toNames
                    ? JsonNamingPolicy.SnakeCaseLower.ConvertName(name)
                    : Convert.ToInt64(Enum.Parse(propertyType, name), System.Globalization.CultureInfo.InvariantCulture);
            }
            else if (value is TomlTable child)
            {
                ConvertEnumValues(child, propertyType, toNames, propertyPath);
            }
        }
    }

    private static TomlTable NormalizeKeys(TomlTable table)
    {
        TomlTable normalized = [];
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

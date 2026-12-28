using Styly.Core;
using System.Collections;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Styly.Cli;

/// <summary>
/// Builds a JSON Schema for .styly.json from the option classes, so the schema cannot drift from the code.
/// Each leaf carries its built-in value as <c>default</c>, which editors show on hover and completion.
/// </summary>
public static class ConfigurationJsonSchema
{
    public static JsonObject Create()
    {
        JsonObject schema = ObjectSchema(typeof(StylyConfig), new StylyConfig());
        schema["$schema"] = "https://json-schema.org/draft/2020-12/schema";
        schema["title"] = "Styly configuration";
        return schema;
    }

    private static JsonObject ObjectSchema(Type type, object? instance)
    {
        JsonObject properties = [];
        foreach (PropertyInfo property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            object? value = instance is null ? null : property.GetValue(instance);
            properties[JsonNamingPolicy.SnakeCaseLower.ConvertName(property.Name)] = PropertySchema(property.PropertyType, value);
        }

        return new JsonObject
        {
            ["type"] = "object",
            ["properties"] = properties,
            ["additionalProperties"] = false
        };
    }

    private static JsonObject PropertySchema(Type declaredType, object? value)
    {
        Type type = Nullable.GetUnderlyingType(declaredType) ?? declaredType;
        JsonObject schema = [];

        if (type == typeof(string))
        {
            schema["type"] = "string";
        }
        else if (type == typeof(bool))
        {
            schema["type"] = "boolean";
        }
        else if (type == typeof(int) || type == typeof(long))
        {
            schema["type"] = "integer";
        }
        else if (type.IsEnum)
        {
            schema["type"] = "string";
            JsonArray names = [];
            foreach (string name in Enum.GetNames(type))
            {
                names.Add(JsonNamingPolicy.SnakeCaseLower.ConvertName(name));
            }

            schema["enum"] = names;
        }
        else if (typeof(IEnumerable).IsAssignableFrom(type) && type != typeof(string))
        {
            Type element = type.IsGenericType ? type.GetGenericArguments()[0] : typeof(string);
            schema["type"] = "array";
            schema["items"] = PropertySchema(element, null);
        }
        else if (type.IsClass)
        {
            return ObjectSchema(type, value);
        }
        else
        {
            return schema;
        }

        JsonNode? defaultValue = DefaultNode(value);
        if (defaultValue is not null)
        {
            schema["default"] = defaultValue;
        }

        return schema;
    }

    private static JsonNode? DefaultNode(object? value)
    {
        if (value is null)
        {
            return null;
        }

        if (value is string text)
        {
            return JsonValue.Create(text);
        }

        if (value is bool flag)
        {
            return JsonValue.Create(flag);
        }

        if (value is int or long)
        {
            return JsonValue.Create(Convert.ToInt64(value));
        }

        if (value is Enum enumValue)
        {
            return JsonValue.Create(JsonNamingPolicy.SnakeCaseLower.ConvertName(enumValue.ToString()));
        }

        if (value is IEnumerable<string> items)
        {
            JsonArray array = [.. items];

            return array;
        }
        return null;
    }
}

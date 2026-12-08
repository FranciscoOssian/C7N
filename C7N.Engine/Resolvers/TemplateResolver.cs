using System.Collections;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace C7N.Engine.Resolvers;

/// <summary>
/// Provides utility methods to resolve placeholder expressions within templates using runtime data.
/// </summary>
public static partial class TemplateResolver
{
    private const string IdentifierPattern = "[a-zA-Z0-9_-]+";
    private const string PathPattern = IdentifierPattern + @"(?:\." + IdentifierPattern + @"|\[-?\d+\])*";

    [GeneratedRegex(@"\<\<\s*(" + PathPattern + @")\s*\>\>")]
    private static partial Regex PlaceholderRegex { get; }

    [GeneratedRegex(@"^\<\<\s*(" + PathPattern + @")\s*\>\>$")]
    private static partial Regex SinglePlaceholderRegex { get; }

    [GeneratedRegex("(" + IdentifierPattern + @")|\[(-?\d+)\]")]
    private static partial Regex PathTokenRegex { get; }

    private static bool CanResolveText(string text, Dictionary<string, object?> root)
    {
        foreach (Match match in PlaceholderRegex.Matches(text))
        {
            string path = match.Groups[1].Value;
            if (!TryGetValueByPath(root, path, out _))
                return false;
        }
        return true;
    }

    public static bool CanResolve(Dictionary<string, object?> values, Dictionary<string, object?> root)
    {
        Queue<Dictionary<string, object?>> toSearch = new();
        toSearch.Enqueue(values);
        while (toSearch.TryDequeue(out var current))
        {
            foreach (var (key, value) in current)
            {
                if (!CanResolveText(key, root))
                    return false;
                var unpacked = value is JsonElement el ? UnpackJsonElement(el) : value;

                if (unpacked is string v)
                {
                    if (!CanResolveText(v, root))
                        return false;
                }
                else if (unpacked is Dictionary<string, object?> dict)
                {
                    toSearch.Enqueue(dict);
                }
                else if (unpacked is JsonElement obj && obj.ValueKind == JsonValueKind.Object)
                {
                    toSearch.Enqueue(obj.EnumerateObject().ToDictionary(p => p.Name, p => (object?)p.Value));
                }
            }
        }
        return true;
    }

    /// <summary>
    /// Resolves placeholders inside the provided value against the root data dictionary.
    /// Non-string values are returned unchanged.
    /// Single placeholder expressions preserve their underlying primitive types.
    /// Multiple placeholders or mixed text produce a concatenated string.
    /// </summary>
    /// <param name="value">The raw input value to resolve.</param>
    /// <param name="root">The dictionary containing resolution data.</param>
    /// <returns>The resolved value or the original value if no resolution was required.</returns>
    public static object? Resolve(object? value, Dictionary<string, object?>? root)
    {
        if (value is JsonElement jsonElement)
        {
            value = UnpackJsonElement(jsonElement);
        }

        if (value is not string template)
        {
            return value;
        }

        if (string.IsNullOrEmpty(template))
        {
            return string.Empty;
        }

        if (!template.Contains("<<"))
        {
            return template;
        }

        var trimmed = template.Trim();

        if(SinglePlaceholderRegex.Match(trimmed) is { Success: true } match)
        {
            if(root is not { Count: > 0 }) return null;
            return TryGetValueByPath(root, match.Groups[1].Value, out var found) ? found : null;
        }

        if (root is not { Count: > 0 })
            return PlaceholderRegex.Replace(template, string.Empty);

        return PlaceholderRegex.Replace(template, match =>
        {
            string path = match.Groups[1].Value;
            var resolvedValue = TryGetValueByPath(root, path, out var found) ? found : null;
            return resolvedValue switch
            {
                int i => i.ToString(CultureInfo.InvariantCulture),
                long l => l.ToString(CultureInfo.InvariantCulture),
                decimal d => d.ToString(CultureInfo.InvariantCulture),
                float f => f.ToString(CultureInfo.InvariantCulture),
                double db => db.ToString(CultureInfo.InvariantCulture),
                bool b => b ? "true" : "false",
                null => string.Empty,
                string s => s,
                JsonElement je => je.GetRawText(),
                _ => JsonSerializer.Serialize(resolvedValue)
            };
        });
    }

    /// <summary>
    /// Traverses a nested dictionary, list, or JSON element structure following a path with dot notation and array indices.
    /// </summary>
    /// <param name="root">The root data dictionary.</param>
    /// <param name="path">The property path (e.g., "body.items[0].name").</param>
    /// <param name="found">The extracted value if the path is valid; otherwise, null.</param>
    /// <returns>True if the path was successfully resolved; otherwise, false.</returns>
    private static bool TryGetValueByPath(IDictionary<string, object?> root, string path, out object? found)
    {
        if (string.IsNullOrEmpty(path))
        {
            found = null;
            return false;
        }

        var tokens = PathTokenRegex.Matches(path);
        if (tokens.Count == 0)
        {
            found = null;
            return false;
        }

        object? current = root;

        foreach (Match token in tokens)
        {
            if (current is null)
            {
                found = null;
                return false;
            }

            if (token.Groups[1].Success)
            {
                var key = token.Groups[1].Value;

                if (current is IDictionary<string, object?> dict)
                {
                    if (!dict.TryGetValue(key, out current))
                    {
                        found = null;
                        return false;
                    }
                }
                else if (current is JsonElement element && element.ValueKind == JsonValueKind.Object)
                {
                    if (element.TryGetProperty(key, out var property))
                    {
                        current = property;
                    }
                    else
                    {
                        found = null;
                        return false;
                    }
                }
                else
                {
                    found = null;
                    return false;
                }
            }
            else if (token.Groups[2].Success)
            {
                if (!int.TryParse(token.Groups[2].Value, out var index) || index < 0)
                {
                    found = null;
                    return false;
                }

                if (current is JsonElement arrayElement && arrayElement.ValueKind == JsonValueKind.Array)
                {
                    if (index >= arrayElement.GetArrayLength())
                    {
                        found = null;
                        return false;
                    }

                    current = arrayElement[index];
                }
                else if (current is IList list)
                {
                    if (index >= list.Count)
                    {
                        found = null;
                        return false;
                    }

                    current = list[index];
                }
                else
                {
                    found = null;
                    return false;
                }
            }
        }

        if (current is JsonElement finalElement)
        {
            found = UnpackJsonElement(finalElement);
            return true;
        }

        found = current;
        return true;
    }

    private static object? UnpackJsonElement(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Number =>
                element.TryGetInt32(out var n1) ? n1
                : element.TryGetInt64(out var n2) ? n2
                : element.TryGetDouble(out var n3) ? n3
                : element,
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            _ => element
        };
    }
}
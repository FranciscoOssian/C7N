namespace C7N.Engine.Resolvers;

using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

/// <summary>
/// Provides utility methods to resolve placeholder expressions within templates using runtime data.
/// </summary>
public static partial class TemplateResolver
{
    [GeneratedRegex(@"\<\<\s*([a-zA-Z0-9_.]+)\s*\>\>")]
    private static partial Regex PlaceholderRegex { get; }

    [GeneratedRegex(@"^\<\<\s*([a-zA-Z0-9_.]+)\s*\>\>$")]
    private static partial Regex SinglePlaceholderRegex { get; }

    public static bool CanResolve(Dictionary<string, object?> values, Dictionary<string, object?> root)
    {
        Queue<Dictionary<string, object?>> toSearch = new();
        toSearch.Enqueue(values);
        while (toSearch.TryDequeue(out var current))
        {
            foreach (var (key, value) in current)
            {
                var unpacked = value is JsonElement el ? UnpackJsonElement(el) : value;

                if (unpacked is string v)
                {
                    if (PlaceholderRegex.IsMatch(v))
                    {
                        foreach (Match match in PlaceholderRegex.Matches(v))
                        {
                            string path = match.Groups[1].Value;
                            if (!TryGetValueByPath(root, path, out _))
                                return false;
                        }
                    }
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
            switch (resolvedValue)
            {
                case int i: return i.ToString(CultureInfo.InvariantCulture);
                case long l: return l.ToString(CultureInfo.InvariantCulture);
                case decimal d: return d.ToString(CultureInfo.InvariantCulture);
                case float f: return f.ToString(CultureInfo.InvariantCulture);
                case double db: return db.ToString(CultureInfo.InvariantCulture);
                case bool b: return b ? "true" : "false";
                case null: return string.Empty;
                case string s: return s;
                case JsonElement je: return je.GetRawText();
                default: return JsonSerializer.Serialize(resolvedValue);
            }
        });
    }

    /// <summary>
    /// Traverses a nested dictionary or JSON element structure following a dot-separated path.
    /// </summary>
    /// <param name="root">The root data dictionary.</param>
    /// <param name="path">The dot-separated property path.</param>
    /// <param name="found">The extracted value if the path is valid; otherwise, null.</param>
    /// <returns>True if the path was successfully resolved; otherwise, false.</returns>
    private static bool TryGetValueByPath(IDictionary<string, object?> root, string path, out object? found)
    {
        string[] parts = path.Split('.');
        object? current = root;

        foreach (var part in parts)
        {
            if (current is null)
            {
                found = null;
                return false;
            }

            if (current is IDictionary<string, object?> dict)
            {
                if (!dict.TryGetValue(part, out current))
                {
                    found = null;
                    return false;
                }
            }
            else if (current is JsonElement element && element.ValueKind == JsonValueKind.Object)
            {
                if (element.TryGetProperty(part, out var property))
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
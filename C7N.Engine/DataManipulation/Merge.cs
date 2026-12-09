using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace C7N.Engine.DataManipulation;

public static class Merge
{
    /// <summary>
    /// Recursively merges source key-value pairs into the target.
    /// </summary>
    /// <param name="target">The base dictionary.</param>
    /// <param name="source">The dictionary containing updates and additions.</param>
    /// <returns>A new dictionary containing the merged result.</returns>
    public static Dictionary<string, object?> DeepMerge(
        IDictionary<string, object?> target,
        IDictionary<string, object?> source)
    {
        ArgumentNullException.ThrowIfNull(target, nameof(target));
        ArgumentNullException.ThrowIfNull(source, nameof(source));
        var output = new Dictionary<string, object?>(target);

        foreach (var (key, value) in source)
        {

            if (output.TryGetValue(key, out var existing) &&
                TryAsDictionary(existing, out var existingDict) &&
                TryAsDictionary(value, out var incomingDict))
            {
                output[key] = DeepMerge(existingDict, incomingDict);
            }
            else
            {
                output[key] = value;
            }
        }

        return output;
    }

    public static bool TryAsDictionary(
        object? value,
        [NotNullWhen(true)] out IDictionary<string, object?>? dictionary)
    {
        if (value is IDictionary<string, object?> dict)
        {
            dictionary = dict;
            return true;
        }

        if (value is JsonElement { ValueKind: JsonValueKind.Object } element)
        {
            var result = new Dictionary<string, object?>();
            foreach (var prop in element.EnumerateObject())
            {
                result[prop.Name] = prop.Value.Clone();
            }

            dictionary = result;
            return true;
        }

        dictionary = null;
        return false;
    }
}
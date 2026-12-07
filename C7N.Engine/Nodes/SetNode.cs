using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace C7N.Engine.Nodes;

using C7N.Engine.Resolvers;

/// <summary>
/// Represents the parameters for configuring a SetNode operation.
/// </summary>
public record SetNodeParams(
    Dictionary<string, object?> values
);

/// <summary>
/// Workflow node that merges configured values into the incoming execution data,
/// resolving any template placeholders present in keys or values.
/// </summary>
public class SetNode(
    string id,
    string name,
    SetNodeParams parameters
) : Node<SetNodeParams>(id, name, parameters)
{
    /// <summary>
    /// Executes the node operation by merging parameters into the provided input payload.
    /// </summary>
    /// <param name="input">The incoming dictionary from previous execution steps.</param>
    /// <returns>A task containing the merged and resolved output dictionary.</returns>
    public override Task<NodeOutput> Execute(Dictionary<string, object?>? input)
    {
        Console.WriteLine("Node-Set started");

        var safeInput = input ?? [];
        var safeValues = Parameters?.values ?? new Dictionary<string, object?>();
        var output = DeepMerge(safeInput, safeValues, safeInput);

        return Task.FromResult(new NodeOutput { Data = output, OutputChannel = "main" });
    }

    /// <summary>
    /// Recursively merges source key-value pairs into the target dictionary while resolving templates.
    /// </summary>
    /// <param name="target">The base dictionary to be modified.</param>
    /// <param name="source">The dictionary containing updates and additions.</param>
    /// <param name="context">The root lookup dictionary used for template resolution.</param>
    /// <returns>A new dictionary containing the merged and resolved result.</returns>
    private static Dictionary<string, object?> DeepMerge(
        IDictionary<string, object?> target,
        IDictionary<string, object?> source,
        Dictionary<string, object?> context)
    {
        var output = new Dictionary<string, object?>(target);

        foreach (var (key, value) in source)
        {
            var resolvedKey = TemplateResolver.Resolve(key, context)?.ToString() ?? key;

            if (TryAsDictionary(value, out var incomingDict))
            {
                if (output.TryGetValue(resolvedKey, out var existing) &&
                    TryAsDictionary(existing, out var existingDict))
                {
                    output[resolvedKey] = DeepMerge(existingDict, incomingDict, context);
                }
                else
                {
                    output[resolvedKey] = DeepMerge(new Dictionary<string, object?>(), incomingDict, context);
                }
            }
            else
            {
                output[resolvedKey] = TemplateResolver.Resolve(value, context);
            }
        }

        return output;
    }

    private static bool TryAsDictionary(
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
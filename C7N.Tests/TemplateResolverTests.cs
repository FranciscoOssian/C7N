using System.Text.Json;
using C7N.Engine.Resolvers;

namespace C7N.Tests;

public class TemplateResolverTests
{
    static readonly Dictionary<string, object?> root = new()
        {
            { "key", "value" },
            { "car", "fast" },
            { "age", 42 },
            { "isReal", true },
            { "bull", null },
            { "nested", new Dictionary<string, object?>
                {
                    { "innerKey", "innerValue" }
                }
            }
        };

    [Theory]
    [InlineData(123)]
    [InlineData(false)]
    [InlineData(true)]
    [InlineData(1.5)]
    [InlineData(null)]
    [InlineData(new int[] { 1, 2, 3 })]
    public void Resolve_NonStringInput_And_EmptyDictionary_ReturnsOriginalValue(object? testValue)
    {
        var result = TemplateResolver.Resolve(testValue, []);
        Assert.Equal(testValue, result);
    }

    [Theory]
    [InlineData("<<2")]
    [InlineData("2>>")]
    [InlineData("3<<2")]
    [InlineData("2>>3")]
    public void Resolve_StringWithUnclosedDelimiter_ReturnsOriginalString(string template)
    {
        var result = TemplateResolver.Resolve(template, []);
        Assert.Equal(template, result);
    }

    [Theory]
    [InlineData("<< key >>", "value")]
    [InlineData("<< car >>", "fast")]
    [InlineData("<< age >>", 42)]
    [InlineData("<< isReal >>", true)]
    [InlineData("<< bull >>", null)]
    [InlineData("<< nested.innerKey >>", "innerValue")]
    public void Resolve_SinglePlaceholder_ReturnsResolvedValueTyped(string template, object? expected)
    {
        var result = TemplateResolver.Resolve(template, root);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("<< key >> << car >>", "value fast")]
    [InlineData("<< age >> << isReal >>", "42 true")]
    [InlineData("!<< age >> _+-=...x@; << isReal >>", "!42 _+-=...x@; true")]
    [InlineData("<< nested.innerKey >> << key >>", "innerValue value")]
    public void Resolve_MultiplePlaceholders_ReturnsResolvedValueTyped(string template, object? expected)
    {
        var result = TemplateResolver.Resolve(template, root);
        Assert.Equal(expected, result);
    }
}
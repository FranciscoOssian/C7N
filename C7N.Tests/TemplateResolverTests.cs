using System.Text.Json;
using System.Text.Json.Nodes;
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
            { "price", 1.5 },
            { "isDisabled", false },
            { "nested", new Dictionary<string, object?>
                {
                    { "innerKey", "innerValue" }
                }
            },
            { "myMatrix", new List<List<object?>>
                {
                    new List<object?> { "a", "b" },
                    new List<object?> { "c", "d" }
                }
            },
            { "myCars", new List<Dictionary<string, object?>>
                {
                    new Dictionary<string, object?>
                    {
                        { "make", "Toyota" },
                        { "model", "Camry" },
                        { "car-id", 1 }
                    },
                    new Dictionary<string, object?>
                    {
                        { "make", "Honda" },
                        { "model", "Civic" },
                        { "car-id", 2 }
                    }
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
    [InlineData("<< key >>", true)]
    [InlineData("<< car >>", true)]
    [InlineData("<< age >>", true)]
    [InlineData("prefix_<< key >>", true)]
    [InlineData("<< bull >>", true)]
    [InlineData("foo: << myMatrix[0][1] >> << nested.innerKey >>", true)]
    [InlineData("prefix_<< missing >>", false)]
    [InlineData("<< carlow >>", false)]
    public void CanResolve_PlaceholderInKeys_ReturnsExpected(string template, bool expected)
    {
        var result = TemplateResolver.CanResolve(new Dictionary<string, object?> { { template, null } }, root);
        Assert.Equal(expected, result);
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

    [Fact]
    public void Resolve_Method_CanResolve()
    {
        var dict_1 = new Dictionary<string, object?> { { "my car", "<< nested.innerKey >>" } };
        var dict_3 = new Dictionary<string, object?> { { "my car", "<< car.slow >>" } };
        var canResolve = TemplateResolver.CanResolve(dict_1, root);
        var canResolve3 = TemplateResolver.CanResolve(dict_3, root);
        Assert.True(canResolve);
        Assert.False(canResolve3);
    }

    [Fact]
    public void Resolve_ResolveWithRemainingDelimiter()
    {
        var result = TemplateResolver.Resolve("<< key >> trash >>", root);
        Assert.Equal("value trash >>", result);
    }

    [Fact]
    public void Resolve_StringfyNestedResults()
    {
        
        var jsonStringWithPlaceholders = """
        {
            "user": << nested >>,
            "car": "<< car >>"
        }
        """;
        var expectedJsonString = """
        {
            "user": {
                "innerKey": "innerValue"
            },
            "car": "fast"
        }
        """;
        
        var result = TemplateResolver.Resolve(jsonStringWithPlaceholders, root);
        var resultString = Assert.IsType<string>(result);
        
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse(expectedJsonString), 
            JsonNode.Parse(resultString)
        ));
    }

    [Theory]
    [InlineData("<< nested.innerKey >>", true)]
    [InlineData("<< bull >>", true)]
    [InlineData("<< car.slow >>", false)]
    [InlineData("<< missing >>", false)]
    public void CanResolve_SingleLevelPlaceholder_ReturnsExpected(string template, bool expected)
    {
        var values = new Dictionary<string, object?> { ["field"] = template };
        var result = TemplateResolver.CanResolve(values, root);
        Assert.Equal(expected, result);
    }

    [Fact]
    public void CanResolve_NestedDictionaryAndJsonElement_TraversesAllLevels()
    {
        using var doc = JsonDocument.Parse("""{ "nested": { "ok": "<< key >>", "bad": "<< missing >>" } }""");
        var validValues = new Dictionary<string, object?>
        {
            ["level1"] = new Dictionary<string, object?> { ["val"] = "<< bull >>" }
        };
        var invalidValues = new Dictionary<string, object?>
        {
            ["payload"] = doc.RootElement.Clone()
        };

        Assert.True(TemplateResolver.CanResolve(validValues, root));
        Assert.False(TemplateResolver.CanResolve(invalidValues, root));
    }

    [Fact]
    public void Resolve_JsonElementRoot_PreservesInt64PrecisionAndNestedTypes()
    {
        using var doc = JsonDocument.Parse("""
        {
            "bigId": 9007199254740993,
            "count": 42,
            "ratio": 1.5,
            "active": false,
            "empty": null,
            "user": { "name": "Ana" }
        }
        """);
        var jsonRoot = new Dictionary<string, object?> { ["body"] = doc.RootElement.Clone() };

        var bigId = TemplateResolver.Resolve("<< body.bigId >>", jsonRoot);
        Assert.IsType<long>(bigId);
        Assert.Equal(9007199254740993L, bigId);

        Assert.Equal(42, TemplateResolver.Resolve("<< body.count >>", jsonRoot));
        Assert.Equal(1.5, TemplateResolver.Resolve("<< body.ratio >>", jsonRoot));
        Assert.Equal(false, TemplateResolver.Resolve("<< body.active >>", jsonRoot));
        Assert.Null(TemplateResolver.Resolve("<< body.empty >>", jsonRoot));
        Assert.Equal("Ana", TemplateResolver.Resolve("<< body.user.name >>", jsonRoot));
    }

    [Fact]
    public void Resolve_MixedTemplateWithDecimalAndBool_UsesInvariantCultureAndLowercase()
    {
        var result = TemplateResolver.Resolve("price=<< price >>&disabled=<< isDisabled >>", root);

        Assert.Equal("price=1.5&disabled=false", result);
    }

    [Theory]
    [InlineData("<< key >>", true, null)]
    [InlineData("<< key >>", false, null)]
    [InlineData("oi << key >>!", true, "oi !")]
    [InlineData("oi << key >>!", false, "oi !")]
    public void Resolve_NullOrEmptyRoot_HandlesSingleAndMixedPlaceholders(
        string template, bool useNullRoot, string? expected)
    {
        Dictionary<string, object?>? targetRoot = useNullRoot ? null : [];

        var result = TemplateResolver.Resolve(template, targetRoot);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("<< nope >>", null)]
    [InlineData("oi << nope >>!", "oi !")]
    public void Resolve_MissingKeyInPopulatedRoot_ReturnsNullOrEmptyReplacement(
        string template, string? expected)
    {
        var result = TemplateResolver.Resolve(template, root);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("<< myMatrix[0][1] >>", "b")]
    [InlineData("<< myMatrix[1][0] >>", "c")]
    [InlineData("<< myCars[0].make >>", "Toyota")]
    [InlineData("<< myCars[1].model >>", "Civic")]
    [InlineData("<< myCars[0].car-id >>", 1)]
    public void Resolve_JsonElementArrayAndMatrix_ReturnsExpectedElements(string template, object expected)
    {
        var result = TemplateResolver.Resolve(template, root);
        Assert.Equal(expected, result);
    }

    [Fact]
    public void Resolve_IndexOutOfBoundsOrOverflow_ReturnsNull()
    {
        var result1 = TemplateResolver.Resolve("<< myMatrix[2][0] >>", root);
        var result2 = TemplateResolver.Resolve("<< myCars[10].make >>", root);
        var result3 = TemplateResolver.Resolve("<< myCars[-1].model >>", root);

        Assert.Null(result1);
        Assert.Null(result2);
        Assert.Null(result3);
    }

    [Theory]
    [InlineData("<< myMatrix[0][ >>", "<< myMatrix[0][ >>")]
    [InlineData("<< myCars[0].make >>]", "Toyota]")]
    [InlineData("<< myCars[0].model[ >>", "<< myCars[0].model[ >>")]
    public void Resolve_MalformedArraySyntax_ReturnsOriginalTemplate(string template, string expected)
    {
        var result = TemplateResolver.Resolve(template, root);
        Assert.Equal(expected, result);
    }
}
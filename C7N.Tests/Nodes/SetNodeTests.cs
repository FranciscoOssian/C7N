using System.Text.Json;
using C7N.Engine.Nodes;

namespace C7N.Tests;

public class SetNodeTests
{
    [Fact]
    public async Task Execute_MergesJsonAndResolvesNested()
    {
        var input = new Dictionary<string, object?>
        {
            ["app"] = "C7N",
            ["obj"] = "old",
            ["body"] = JsonSerializer.SerializeToElement(new { id = 1, name = "old" })
        };
        var values = new Dictionary<string, object?>
        {
            ["obj"] = new Dictionary<string, object?> { ["k"] = "<< app >>" },
            ["body"] = JsonSerializer.SerializeToElement(new
            {
                name = "new",
                meta = new { app = "<< app >>" }
            })
        };

        var output = await new SetNode("n1", "Set", new SetNodeParams(values)).Execute(input);

        var body = Assert.IsType<Dictionary<string, object?>>(output.Data!["body"]);
        var meta = Assert.IsType<Dictionary<string, object?>>(body["meta"]);
        var obj = Assert.IsType<Dictionary<string, object?>>(output.Data["obj"]);

        Assert.Equal(1, Assert.IsType<JsonElement>(body["id"]).GetInt32());
        Assert.Equal("new", body["name"]);
        Assert.Equal("C7N", meta["app"]);
        Assert.Equal("C7N", obj["k"]);
    }
}
using C7N.Engine.Registry;
using C7N.Engine.Registry.Definitions;

namespace C7N.Api.Endpoints;

public static class NodeEndpoints
{
    public static RouteGroupBuilder MapNodeEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/nodes").WithTags("Nodes");
        
        group.MapGet("", (NodeRegistry registry) => Results.Ok(registry.GetAvailableNodes()))
            .Produces<List<NodeDefinition>>(200)
            .WithDescription("""
                             Returns metadata for building the visual node palette, inspector forms, and output handles:
                             - `outputs`: output handle IDs to render on the node (e.g., `["main"]` or `["true", "false"]` for `IfNode`), used as `Connection.sourceOutputId`.
                             - When `parameters[].type` is `"Options"`, populate the select dropdown from `parameters[].options`.
                             """);
        
        return group;
    }
}
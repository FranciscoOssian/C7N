namespace C7N.Engine.Nodes;
using C7N.Engine.Workflows;

public record ManualTriggerNodeParams();

public class ManualTriggerNode(string id, string name, ManualTriggerNodeParams parameters) : Node<ManualTriggerNodeParams>(id, name, parameters)
{
    public override Task<NodeOutput> Execute(Dictionary<string, object?>? input, CancellationToken ct = default)
    {
        if (ct.IsCancellationRequested) return Task.FromCanceled<NodeOutput>(ct);
        Console.WriteLine("Workflow started");
        return Task.FromResult<NodeOutput>(new NodeOutput(){OutputChannel = "main", Data = null});
    }
    
}
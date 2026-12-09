namespace C7N.Tests.DebuggingNodes;

using C7N.Engine.Nodes;

public sealed class BlockingNode(
    string id,
    string name,
    TaskCompletionSource started
) : Node(id, name)
{
    /// <summary>
    /// Node for test workflows
    /// </summary>
    /// <returns>A task</returns>
    public override async Task<NodeOutput> Execute(
        Dictionary<string, object?>? input,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        await Task.Yield();
        started.TrySetResult();

        await Task.Delay(Timeout.InfiniteTimeSpan, ct);
        return new NodeOutput();
    }
}
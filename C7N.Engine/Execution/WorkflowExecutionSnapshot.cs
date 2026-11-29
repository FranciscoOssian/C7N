namespace C7N.Engine.Execution;

public record NodeExecutionSnapshot(
    NodeExecutionStatus Status,
    Dictionary<string, object?>? Data = null,
    string? Error = null
);

public record WorkflowExecutionSnapshot(
    string Id,
    string WorkflowId,
    WorkflowExecutionStatus Status,
    Dictionary<string, NodeExecutionSnapshot> Nodes,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    string? Error
);
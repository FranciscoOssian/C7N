namespace C7N.Api.Contracts;

public record WorkflowSummary(string Id, string Name);
public record ExecuteWorkflowResponse(string ExecutionId);
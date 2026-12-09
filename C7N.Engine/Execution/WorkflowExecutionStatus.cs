using System.Text.Json.Serialization;

namespace C7N.Engine.Execution;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum WorkflowExecutionStatus
{
    Pending,
    Running,
    Completed,
    Failed,
    Cancelled
}
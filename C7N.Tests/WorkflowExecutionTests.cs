using C7N.Engine.Connections;
using C7N.Engine.Execution;
using C7N.Engine.Nodes;
using C7N.Engine.Workflows;

namespace C7N.Tests;

public class WorkflowExecutionTests
{
    [Fact]
    public async Task Execute_WithOnlyManualTrigger_ShouldComplete()
    {
        var workflow = new Workflow
        {
            Id = "wf-1",
            Name = "Simple test",
            Nodes = [new ManualTriggerNode("n1", "Start", new ManualTriggerNodeParams())],
            Connections = []
        };
        var execution = new WorkflowExecution(workflow);
        
        var executionId = await execution.Execute();

        Assert.NotNull(executionId);
        Assert.Equal(WorkflowExecutionStatus.Completed, execution.Status);
    }

    [Fact]
    public async Task Execute_WithoutManualTrigger_ShouldFail()
    {
        var workflow = new Workflow
        {
            Id = "wf-1",
            Name = "Simple test",
            Nodes = [new IfNode("n1", "Start", new IfNodeParams())],
            Connections = []
        };
        var execution = new WorkflowExecution(workflow);
        
        var executionId = await execution.Execute();

        Assert.Null(executionId);
        Assert.Equal(WorkflowExecutionStatus.Failed, execution.Status);
    }
}
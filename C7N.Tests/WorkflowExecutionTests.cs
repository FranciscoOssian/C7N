using C7N.Engine.Connections;
using C7N.Engine.Execution;
using C7N.Engine.Nodes;
using C7N.Engine.Workflows;
using C7N.Tests.DebuggingNodes;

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
    public async Task Execute_WhenCancelled_ShouldCancelRunningNodeAndWorkflow()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var workflow = new Workflow
        {
            Id = "wf-cancel",
            Name = "Cancel test",
            Nodes =
            [
                new ManualTriggerNode("start", "Start", new ManualTriggerNodeParams()),
                new BlockingNode("slow", "Slow", started)
            ],
            Connections =
            [
                new Connection("start", "main", "slow", "main")
            ]
        };
        var execution = new WorkflowExecution(workflow);

        var runTask = execution.Execute();
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        execution.Cancel();
        var executionId = await runTask.WaitAsync(TimeSpan.FromSeconds(5));

        var snapshot = execution.GetWorkflowSnapshot();
        Assert.Null(executionId);
        Assert.Equal(WorkflowExecutionStatus.Cancelled, execution.Status);
        Assert.Equal(NodeExecutionStatus.Completed, snapshot.Nodes["start"].Status);
        Assert.Equal(NodeExecutionStatus.Cancelled, snapshot.Nodes["slow"].Status);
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
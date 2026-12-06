using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using C7N.Api.Repositories;
using C7N.Engine.Execution;

namespace C7N.Api.Endpoints;

public static class ExecutionsEndpoints
{
    public static RouteGroupBuilder MapExecutionsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/executions").WithTags("Executions");
        
        group.MapGet("/{id}", GetExecution)
            .Produces<WorkflowExecutionSnapshot>(200).Produces(404);
        
        group.MapGet("", GetExecutions)
            .Produces<IReadOnlyCollection<string>>(200);
        
        group.MapDelete("/{id}", DeleteExecution)
            .Produces(204).Produces(404);
        
        group.MapGet("/{id}/events", GetExecutionEvents)
            .Produces<ExecutionEvent>(200, contentType: "text/event-stream").Produces(404)
            .WithDescription("""
                 Server-Sent Events (EventSource) stream for live execution updates.
                 Each SSE message uses `ExecutionEventType` as the `event` name (listen with `addEventListener`) and sends the unwrapped payload directly in `data`:
                 - `NodeRunning`, `NodeCompleted`, `NodeFailed` -> `NodeEventPayload`
                 - `WorkflowRunning`, `WorkflowCompleted`, `WorkflowFailed` -> `WorkflowEventPayload`
                 Important for clients:
                 - Fast nodes may complete before SSE connects; open the EventSource and also fetch `GET /executions/{id}` to sync the full snapshot.
                 - Call `eventSource.close()` when receiving `WorkflowCompleted` or `WorkflowFailed` so the browser does not auto-reconnect.
            """);

        return group;
    }

    private static async Task<IResult> GetExecution(string id, IWorkflowExecutionSnapshotRepository workflowExecutionSnapshotRepository, InMemoryWorkflowExecutionRepository workflowExecutionRepository,  CancellationToken ct)
    {
        if (workflowExecutionRepository.GetById(id) is { } execution)
            return Results.Ok(execution.GetWorkflowSnapshot()); 
        if (await workflowExecutionSnapshotRepository.GetByIdAsync(id, ct) is not { } snapshot)
            return Results.NotFound(); 
        return Results.Ok(snapshot); 
    }

    private static async Task<IResult> GetExecutions(
        IWorkflowExecutionSnapshotRepository workflowExecutionSnapshotRepository, CancellationToken ct)
    {
        var snapshots = await workflowExecutionSnapshotRepository.GetAllAsync(ct);
        return Results.Ok(snapshots.Select(snapshot => snapshot.Id));
    }

    private static async Task<IResult> DeleteExecution(string id,
        IWorkflowExecutionSnapshotRepository workflowExecutionSnapshotRepository, CancellationToken ct)
    {
        if (!await workflowExecutionSnapshotRepository.DeleteByIdAsync(id, ct)) return Results.NotFound();
        return Results.NoContent();
    }

    private static async Task<IResult> GetExecutionEvents(string id,
        IWorkflowExecutionSnapshotRepository workflowExecutionSnapshotRepository,
        InMemoryWorkflowExecutionRepository workflowExecutionRepository, CancellationToken ct)
    {
        if(workflowExecutionRepository.GetById(id) is not {} execution)
        {
            var response = await workflowExecutionSnapshotRepository.GetByIdAsync(id, ct);
            if (response is not {} snapshot) return Results.NotFound();
            async IAsyncEnumerable<SseItem<object?>> Finish(
                [EnumeratorCancellation] CancellationToken cancellationToken)
            {
                await Task.CompletedTask;
                yield return new SseItem<object?>(new WorkflowEventPayload(snapshot.Status, snapshot.Error),
                    eventType: snapshot.Status == WorkflowExecutionStatus.Completed
                        ? nameof(ExecutionEventType.WorkflowCompleted)
                        : nameof(ExecutionEventType.WorkflowFailed));
            }
            return Results.ServerSentEvents(Finish(ct));
        }


        async IAsyncEnumerable<SseItem<object?>> StreamEvents(
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            var (subscriptionId, reader) = execution.Subscribe();
            try
            {
                await foreach (var evt in reader.ReadAllAsync(cancellationToken))
                {
                    yield return new SseItem<object?>(evt.Payload, eventType: evt.EventType.ToString());
                }
            }
            finally
            {
                execution?.Unsubscribe(subscriptionId);
            }
        }

        return Results.ServerSentEvents(StreamEvents(ct));
    }
    
    
}
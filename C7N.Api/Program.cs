using System.Collections.Concurrent;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using C7N.Api.Contracts;
using C7N.Api.Repositories;
using C7N.Engine.Registry;
using C7N.Engine.Execution;
using C7N.Engine.Registry.Definitions;
using C7N.Api.Endpoints;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddOpenApi();
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.AllowOutOfOrderMetadataProperties = true;
});
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
            .AllowAnyMethod()
            .AllowAnyHeader();
    });
});
builder.Services.AddSingleton<IWorkflowRepository, InMemoryWorkflowRepository>();
builder.Services.AddSingleton<NodeRegistry, NodeRegistry>();

var app = builder.Build();
app.UseCors();
if (app.Environment.IsDevelopment())
    app.MapOpenApi();
else
    app.UseHttpsRedirection();

var executions = new ConcurrentDictionary<string, WorkflowExecution>();
var executionsSnapshot = new ConcurrentDictionary<string, WorkflowExecutionSnapshot>();

app.MapWorkflowEndpoints();

app.MapGet("/executions/{id}", (string id) =>
{
    if(executions.TryGetValue(id, out var execution)) return Results.Ok(execution.GetWorkflowSnapshot());
    if (executionsSnapshot.TryGetValue(id, out var snapshot)) return Results.Ok(snapshot);
    return Results.NotFound();
})
.Produces<WorkflowExecutionSnapshot>(200).Produces(404);

app.MapGet("/executions", () => Results.Ok(executionsSnapshot.Keys))
    .Produces<IEnumerable<string>>(200);

app.MapDelete("/executions/{id}", (string id) =>
{
    if(executionsSnapshot.TryRemove(id, out _)) return Results.NoContent();
    return Results.NotFound();
})
.Produces(204).Produces(404);

app.MapPost("/workflows/{id}/execute", async (string id, IWorkflowRepository workflowRepository, CancellationToken ct) =>
{
    if(await workflowRepository.GetByIdAsync(id, ct) is not {} workflow) 
        return Results.NotFound();
    WorkflowExecution executor = new(workflow);
    executions.TryAdd(executor.Id, executor);
    executionsSnapshot.TryAdd(executor.Id, executor.GetWorkflowSnapshot());
    _ = Task.Run(async () => {
        try
        {
            await executor.Execute();
        }
        finally
        {
            executionsSnapshot[executor.Id] = executor.GetWorkflowSnapshot();
            executions.TryRemove(executor.Id, out _);
        }
    });
    
    return Results.Accepted($"/executions/{executor.Id}", new ExecuteWorkflowResponse(executor.Id));
})
    .Produces<ExecuteWorkflowResponse>(202).Produces(404)
    .WithSummary("Start an asynchronous workflow execution")
    .WithDescription("""
                     Starts execution in the background and immediately returns `202 Accepted` with `{ "executionId": "string" }`.
                     Use the returned `executionId` to subscribe to `GET /executions/{id}/events` (SSE) and/or fetch `GET /executions/{id}` for the full snapshot.
                     """);

app.MapGet("/nodes", (NodeRegistry registry) => Results.Ok(registry.GetAvailableNodes()))
    .Produces<List<NodeDefinition>>(200)
    .WithDescription("""
                     Returns metadata for building the visual node palette, inspector forms, and output handles:
                     - `outputs`: output handle IDs to render on the node (e.g., `["main"]` or `["true", "false"]` for `IfNode`), used as `Connection.sourceOutputId`.
                     - When `parameters[].type` is `"Options"`, populate the select dropdown from `parameters[].options`.
                     """);

app.MapGet("/executions/{id}/events", (string id, CancellationToken ct) =>
{
    if (!executions.TryGetValue(id, out var execution))
        if (executionsSnapshot.TryGetValue(id, out var snapshot))
        {
            async IAsyncEnumerable<SseItem<object?>> Finish(
                [EnumeratorCancellation] CancellationToken cancellationToken)
            {
                await Task.CompletedTask;
                yield return new SseItem<object?>(new WorkflowEventPayload(snapshot.Status, snapshot.Error), eventType: snapshot.Status == WorkflowExecutionStatus.Completed ? nameof(ExecutionEventType.WorkflowCompleted) : nameof(ExecutionEventType.WorkflowFailed));
            }
            return Results.ServerSentEvents(Finish(ct));
        }
        else
        {
            return Results.NotFound();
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
})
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

app.Run();
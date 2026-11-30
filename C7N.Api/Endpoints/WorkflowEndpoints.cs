using C7N.Api.Contracts;
using C7N.Api.Repositories;
using C7N.Engine.Execution;
using C7N.Engine.Workflows;

namespace C7N.Api.Endpoints;

public static class WorkflowEndpoints
{
    public static RouteGroupBuilder MapWorkflowEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/workflows").WithTags("Workflows");
        
        group.MapPost("/{id}/execute", PostWorkflowExecution)
            .Produces<ExecuteWorkflowResponse>(202).Produces(404)
            .WithSummary("Start an asynchronous workflow execution")
            .WithDescription("""
                             Starts execution in the background and immediately returns `202 Accepted` with `{ "executionId": "string" }`.
                             Use the returned `executionId` to subscribe to `GET /executions/{id}/events` (SSE) and/or fetch `GET /executions/{id}` for the full snapshot.
                             """);
        
        group.MapPost("/", PostWorflow)
            .Produces<Workflow>(201).Produces(409)
            .WithSummary("Create a new workflow")
            .WithDescription("""
                             Workflow engine rules:
                             - Every workflow must include a `ManualTriggerNode` as its entry point.
                             - `Connection.sourceOutputId` must match one of the source node's `outputs` (`"main"`, `"true"`, `"false"`). `targetInputId` is `"main"`.
                             - Node parameters (URLs, headers, queryParameters, body, SetNode values, IfNode leftValue/rightValue) support template placeholders using `<< path.to.field >>` (e.g. `<< body.userId >>`) resolved against merged incoming node outputs.
                             """);
        
        group.MapGet("/", GetWorkflows)
            .Produces<IEnumerable<WorkflowSummary>>(200);
        
        group.MapDelete("/{id}", DeleteWorkflow)
            .Produces(204).Produces(404);
        
        group.MapPut("/{id}", PutWorkflow)
            .Produces<Workflow>(200).Produces(400).Produces(404)
            .WithSummary("Update an existing workflow")
            .WithDescription("Body workflow must match the {id} path parameter (returns 400 otherwise).");
        
        group.MapGet("/{id}", GetWorkflow)
            .Produces<Workflow>(200).Produces(404);
        
        return group;
    }

    private static async Task<IResult> PostWorkflowExecution(string id, IWorkflowRepository workflowRepository,
        IWorkflowExecutionSnapshotRepository workflowExecutionSnapshotRepository,
        InMemoryWorkflowExecutionRepository workflowExecutionRepository, CancellationToken ct)
    {
        if(await workflowRepository.GetByIdAsync(id, ct) is not {} workflow) 
            return Results.NotFound();
        WorkflowExecution executor = new(workflow);
        if(!await workflowExecutionSnapshotRepository.CreateAsync(executor.GetWorkflowSnapshot(), ct)) return Results.InternalServerError("Fail to create snapshot");
        workflowExecutionRepository.Create(executor);
        _ = Task.Run(async () => {
            try
            {
                await executor.Execute();
                await workflowExecutionSnapshotRepository.UpdateAsync(executor.GetWorkflowSnapshot(), CancellationToken.None);
            }
            finally
            {
                workflowExecutionRepository.DeleteById(executor.Id);
            }
        });
    
        return Results.Accepted($"/executions/{executor.Id}", new ExecuteWorkflowResponse(executor.Id));
    }

    private static async Task<IResult> PostWorflow(Workflow workflow, IWorkflowRepository workflowRepository,
        CancellationToken ct)
    {
        if (!await workflowRepository.CreateAsync(workflow, ct))
            return Results.Conflict($"Workflow {workflow.Id} already exists");

        return Results.Created($"/workflows/{workflow.Id}", workflow);
    }

    private static async Task<IResult> GetWorkflows(IWorkflowRepository workflowRepository,
        CancellationToken ct)
    {
        var workflowCollection = await workflowRepository.GetAllAsync(ct);
        return Results.Ok(workflowCollection.Select(w => new WorkflowSummary(w.Id, w.Name)));
    }

    private static async Task<IResult> GetWorkflow(string id, IWorkflowRepository workflowRepository,
        CancellationToken ct)
    {
        if(await workflowRepository.GetByIdAsync(id, ct) is not {} workflow) 
            return Results.NotFound();
        return Results.Ok(workflow);
    }

    private static async Task<IResult> DeleteWorkflow(string id, IWorkflowRepository workflowRepository,
        CancellationToken ct)
    {
        if(await workflowRepository.DeleteByIdAsync(id, ct)) return Results.NoContent();
        return Results.NotFound();
    }

    private static async Task<IResult> PutWorkflow(string id,
        Workflow workflow,
        IWorkflowRepository workflowRepository,
        CancellationToken ct)
    {
        if (workflow.Id != id)
            return Results.BadRequest();

        if (!await workflowRepository.UpdateAsync(workflow, ct))
            return Results.NotFound();

        return Results.Ok(workflow);
    }
}
using C7N.Engine.Execution;

namespace C7N.Api.Repositories;

public interface IWorkflowExecutionSnapshotRepository
{
    Task<bool> CreateAsync(WorkflowExecutionSnapshot snapshot, CancellationToken ct);
    Task<WorkflowExecutionSnapshot?> GetByIdAsync(string id, CancellationToken ct);
    Task<bool> UpdateAsync(WorkflowExecutionSnapshot newSnapshot, CancellationToken ct);
    Task<bool> DeleteByIdAsync(string id, CancellationToken ct);
    Task<IReadOnlyCollection<WorkflowExecutionSnapshot>> GetAllAsync(CancellationToken ct);
}
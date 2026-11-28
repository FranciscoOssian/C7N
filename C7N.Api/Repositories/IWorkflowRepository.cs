using C7N.Engine.Workflows;

namespace C7N.Api.Repositories;

public interface IWorkflowRepository
{
    Task<bool> CreateAsync(Workflow workflow, CancellationToken ct);
    Task<Workflow?> GetByIdAsync(string id, CancellationToken ct);
    Task<bool> UpdateAsync(Workflow workflow, CancellationToken ct);
    Task<bool> DeleteByIdAsync(string id, CancellationToken ct);
    Task<IReadOnlyCollection<Workflow>> GetAllAsync(CancellationToken ct);
}
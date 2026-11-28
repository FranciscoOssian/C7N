using System.Collections.Concurrent;
using C7N.Engine.Workflows;

namespace C7N.Api.Repositories;

public class InMemoryWorkflowRepository : IWorkflowRepository
{
    private readonly ConcurrentDictionary<string, Workflow> _workflows = new();
    
    public Task<bool> CreateAsync(Workflow workflow, CancellationToken ct = default)
    {
        if (!_workflows.TryAdd(workflow.Id, workflow))
            return Task.FromResult(false);
        return Task.FromResult(true);
    }

    public Task<Workflow?> GetByIdAsync(string id, CancellationToken ct = default)
    {
        if(!_workflows.TryGetValue(id, out var workflow)) return Task.FromResult((Workflow?)null);
        return Task.FromResult<Workflow?>(workflow);
    }

    public Task<bool> UpdateAsync(Workflow newWorkflow, CancellationToken ct = default)
    {
        while (_workflows.TryGetValue(newWorkflow.Id, out var currentWorkflow))
            if (_workflows.TryUpdate(newWorkflow.Id, newWorkflow, currentWorkflow))
                return Task.FromResult(true);
        return Task.FromResult(false);
    }

    public Task<bool> DeleteByIdAsync(string id, CancellationToken ct = default)
    {
        if(_workflows.TryRemove(id, out _)) return Task.FromResult(true);
        return Task.FromResult(false);
    }

    public Task<IReadOnlyCollection<Workflow>> GetAllAsync(CancellationToken ct = default)
    {
        return Task.FromResult<IReadOnlyCollection<Workflow>>(_workflows.Values.ToList());
    }
}
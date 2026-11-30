using System.Collections.Concurrent;
using C7N.Engine.Execution;

namespace C7N.Api.Repositories;

public class InMemoryWorkflowExecutionSnapshotRepository : IWorkflowExecutionSnapshotRepository
{
    private readonly ConcurrentDictionary<string, WorkflowExecutionSnapshot> _executionsSnapshot = new();
    
    public Task<bool> CreateAsync(WorkflowExecutionSnapshot snapshot, CancellationToken ct = default)
    {
        if (!_executionsSnapshot.TryAdd(snapshot.Id, snapshot))
            return Task.FromResult(false);
        return Task.FromResult(true);
    }

    public Task<WorkflowExecutionSnapshot?> GetByIdAsync(string id, CancellationToken ct = default)
    {
        if(!_executionsSnapshot.TryGetValue(id, out var snapshot)) return Task.FromResult((WorkflowExecutionSnapshot?)null);
        return Task.FromResult<WorkflowExecutionSnapshot?>(snapshot);
    }

    public Task<bool> UpdateAsync(WorkflowExecutionSnapshot newSnapshot, CancellationToken ct = default)
    {
        while (_executionsSnapshot.TryGetValue(newSnapshot.Id, out var currentSnapshot))
            if (_executionsSnapshot.TryUpdate(newSnapshot.Id, newSnapshot, currentSnapshot))
                return Task.FromResult(true);
        return Task.FromResult(false);
    }

    public Task<bool> DeleteByIdAsync(string id, CancellationToken ct = default)
    {
        if(_executionsSnapshot.TryRemove(id, out _)) return Task.FromResult(true);
        return Task.FromResult(false);
    }

    public Task<IReadOnlyCollection<WorkflowExecutionSnapshot>> GetAllAsync(CancellationToken ct = default)
    {
        return Task.FromResult<IReadOnlyCollection<WorkflowExecutionSnapshot>>(_executionsSnapshot.Values.ToList());
    }
}
using System.Collections.Concurrent;
using C7N.Engine.Execution;

namespace C7N.Api.Repositories;

public class InMemoryWorkflowExecutionRepository
{
    private readonly ConcurrentDictionary<string, WorkflowExecution> _executions = new();
    
    public bool Create(WorkflowExecution execution)
    {
        if (!_executions.TryAdd(execution.Id, execution))
            return false;
        return true;
    }

    public WorkflowExecution? GetById(string id)
    {
        return _executions.GetValueOrDefault(id);
    }

    public bool DeleteById(string id)
    {
        if(_executions.TryRemove(id, out _)) return true;
        return false;
    }

    public IReadOnlyCollection<WorkflowExecution> GetAll()
    {
        return _executions.Values.ToList();
    }
}
using System.Collections.Concurrent;

namespace ApiGuardian;

public sealed class MonitorState
{
    private readonly ConcurrentDictionary<Guid, Target> _targets = new();
    private readonly ConcurrentDictionary<Guid, ConcurrentQueue<CheckResult>> _checks = new();
    private readonly ConcurrentQueue<Alert> _alerts = new();

    public IReadOnlyCollection<Target> Targets => _targets.Values.ToArray();

    public void Seed(params Target[] targets)
    {
        foreach (var target in targets)
            _targets[target.Id] = target;
    }

    public Target Add(CreateTargetRequest request)
    {
        var target = new Target(Guid.NewGuid(), request.Name.Trim(), request.Url.Trim(),
            request.ExpectedStatus, request.TimeoutMilliseconds, request.MaxLatencyMilliseconds);
        _targets[target.Id] = target;
        return target;
    }

    public bool Remove(Guid id) => _targets.TryRemove(id, out _);

    public Target? Get(Guid id) => _targets.TryGetValue(id, out var target) ? target : null;

    public void Record(CheckResult result)
    {
        var queue = _checks.GetOrAdd(result.TargetId, _ => new ConcurrentQueue<CheckResult>());
        queue.Enqueue(result);
        while (queue.Count > 100 && queue.TryDequeue(out _)) { }

        if (!string.IsNullOrWhiteSpace(result.Alert))
        {
            _alerts.Enqueue(new Alert(Guid.NewGuid(), result.TargetId, result.CheckedAt, result.Alert));
            while (_alerts.Count > 100 && _alerts.TryDequeue(out _)) { }
        }
    }

    public IReadOnlyCollection<CheckResult> GetChecks(Guid targetId) =>
        _checks.TryGetValue(targetId, out var checks) ? checks.Reverse().Take(100).ToArray() : Array.Empty<CheckResult>();

    public IReadOnlyCollection<Alert> Alerts => _alerts.Reverse().Take(50).ToArray();
}

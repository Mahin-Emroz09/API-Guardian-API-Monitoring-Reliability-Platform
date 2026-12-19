namespace ApiGuardian;

public sealed record Target(
    Guid Id,
    string Name,
    string Url,
    int ExpectedStatus = 200,
    int TimeoutMilliseconds = 5000,
    int MaxLatencyMilliseconds = 1000,
    bool Enabled = true);

public sealed record CreateTargetRequest(
    string Name,
    string Url,
    int ExpectedStatus = 200,
    int TimeoutMilliseconds = 5000,
    int MaxLatencyMilliseconds = 1000);

public sealed record CheckResult(
    Guid TargetId,
    DateTimeOffset CheckedAt,
    int StatusCode,
    long LatencyMilliseconds,
    bool Healthy,
    string? Error,
    string? Alert);

public sealed record Alert(
    Guid Id,
    Guid TargetId,
    DateTimeOffset CreatedAt,
    string Message);

public sealed record Dashboard(
    int TargetCount,
    int HealthyCount,
    int UnhealthyCount,
    double AvailabilityPercent,
    IReadOnlyCollection<TargetStatus> Targets,
    IReadOnlyCollection<Alert> Alerts);

public sealed record TargetStatus(
    Target Target,
    CheckResult? Latest,
    double AvailabilityPercent,
    double AverageLatencyMilliseconds);

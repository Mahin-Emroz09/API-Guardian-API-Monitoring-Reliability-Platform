using ApiGuardian;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://0.0.0.0:8080");

builder.Services.AddHttpClient("monitor", client =>
{
    client.DefaultRequestHeaders.Add("User-Agent", "ApiGuardian/1.0");
});

var redisConfiguration = builder.Configuration["Redis:Configuration"];
if (!string.IsNullOrWhiteSpace(redisConfiguration))
{
    builder.Services.AddStackExchangeRedisCache(options =>
    {
        options.Configuration = redisConfiguration;
        options.InstanceName = builder.Configuration["Redis:InstanceName"] ?? "api-guardian:";
    });
}

var state = new MonitorState();
state.Seed(new Target(Guid.Parse("11111111-1111-1111-1111-111111111111"),
    "API Guardian health", "http://localhost:8080/health"));
builder.Services.AddSingleton(state);
builder.Services.AddSingleton<MonitorWorker>();
builder.Services.AddSingleton<IHostedService>(sp => sp.GetRequiredService<MonitorWorker>());

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/health", () => Results.Ok(new { status = "healthy", timestamp = DateTimeOffset.UtcNow }));

app.MapGet("/api/targets", (MonitorState monitor) => Results.Ok(monitor.Targets));

app.MapPost("/api/targets", (CreateTargetRequest request, MonitorState monitor) =>
{
    if (string.IsNullOrWhiteSpace(request.Name) ||
        !Uri.TryCreate(request.Url, UriKind.Absolute, out var uri) ||
        (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        return Results.BadRequest("Name and a valid HTTP(S) URL are required.");
    if (request.ExpectedStatus is < 100 or > 599 ||
        request.TimeoutMilliseconds <= 0 ||
        request.MaxLatencyMilliseconds <= 0)
        return Results.BadRequest("Status, timeout, and latency thresholds must be valid.");
    var target = monitor.Add(request);
    return Results.Created($"/api/targets/{target.Id}", target);
}).WithName("CreateTarget");

app.MapDelete("/api/targets/{id:guid}", (Guid id, MonitorState monitor) =>
    monitor.Remove(id) ? Results.NoContent() : Results.NotFound());

app.MapGet("/api/checks/{targetId:guid}", (Guid targetId, MonitorState monitor) =>
    monitor.Get(targetId) is null ? Results.NotFound() : Results.Ok(monitor.GetChecks(targetId)));

app.MapPost("/api/checks/{targetId:guid}", async (
    Guid targetId, MonitorState monitor, MonitorWorker worker, CancellationToken cancellationToken) =>
{
    var target = monitor.Get(targetId);
    return target is null
        ? Results.NotFound()
        : Results.Ok(await worker.CheckAsync(target, cancellationToken));
});

app.MapGet("/api/alerts", (MonitorState monitor) => Results.Ok(monitor.Alerts));

app.MapGet("/api/dashboard", (MonitorState monitor) =>
{
    var targetStatuses = monitor.Targets.Select(target =>
    {
        var checks = monitor.GetChecks(target.Id);
        var availability = checks.Count == 0 ? 100d :
            checks.Count(c => c.Healthy) * 100d / checks.Count;
        var averageLatency = checks.Count == 0 ? 0d :
            checks.Average(c => c.LatencyMilliseconds);
        return new TargetStatus(target, checks.FirstOrDefault(), availability, averageLatency);
    }).ToArray();
    var withChecks = targetStatuses.Where(t => t.Latest is not null).ToArray();
    var healthy = withChecks.Count(t => t.Latest!.Healthy);
    var unhealthy = withChecks.Length - healthy;
    var availability = withChecks.Length == 0 ? 100d :
        withChecks.Sum(t => t.AvailabilityPercent) / withChecks.Length;
    return Results.Ok(new Dashboard(monitor.Targets.Count, healthy, unhealthy,
        Math.Round(availability, 2), targetStatuses, monitor.Alerts));
});

app.Run();

public partial class Program;

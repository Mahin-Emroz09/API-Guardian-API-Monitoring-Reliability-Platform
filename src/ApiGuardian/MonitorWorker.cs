using Microsoft.Extensions.Caching.Distributed;
using System.Diagnostics;
using System.Text.Json;

namespace ApiGuardian;

public sealed class MonitorWorker : BackgroundService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly MonitorState _state;
    private readonly ILogger<MonitorWorker> _logger;
    private readonly IConfiguration _configuration;
    private readonly IDistributedCache? _cache;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public MonitorWorker(IHttpClientFactory httpClientFactory, MonitorState state,
        ILogger<MonitorWorker> logger, IConfiguration configuration,
        IServiceProvider services)
    {
        _httpClientFactory = httpClientFactory;
        _state = state;
        _logger = logger;
        _configuration = configuration;
        _cache = services.GetService<IDistributedCache>();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(_configuration.GetValue("Monitor:IntervalSeconds", 30));
        while (!stoppingToken.IsCancellationRequested)
        {
            foreach (var target in _state.Targets.Where(t => t.Enabled))
            {
                await CheckAsync(target, stoppingToken);
            }
            await Task.Delay(interval, stoppingToken);
        }
    }

    public async Task<CheckResult> CheckAsync(Target target, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        var statusCode = 0;
        string? error = null;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(target.TimeoutMilliseconds);
            using var client = _httpClientFactory.CreateClient("monitor");
            using var response = await client.GetAsync(target.Url, timeout.Token);
            statusCode = (int)response.StatusCode;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            error = "Request timed out";
        }
        catch (Exception ex)
        {
            error = ex.Message;
            _logger.LogWarning(ex, "Check failed for {Target}", target.Name);
        }
        stopwatch.Stop();

        var healthy = error is null &&
                      statusCode == target.ExpectedStatus &&
                      stopwatch.ElapsedMilliseconds <= target.MaxLatencyMilliseconds;
        var alert = !healthy
            ? error ?? (statusCode != target.ExpectedStatus
                ? $"Expected status {target.ExpectedStatus}, received {statusCode}"
                : $"Latency exceeded {target.MaxLatencyMilliseconds} ms")
            : null;
        var result = new CheckResult(target.Id, DateTimeOffset.UtcNow, statusCode,
            stopwatch.ElapsedMilliseconds, healthy, error, alert);
        _state.Record(result);

        if (_cache is not null)
        {
            await _cache.SetStringAsync($"target:{target.Id}", JsonSerializer.Serialize(result, JsonOptions),
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(24) },
                cancellationToken);
        }
        return result;
    }
}

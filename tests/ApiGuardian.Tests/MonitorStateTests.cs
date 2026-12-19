using ApiGuardian;
using Xunit;

namespace ApiGuardian.Tests;

public class MonitorStateTests
{
    [Fact]
    public void AddAndRemoveTargetUpdatesState()
    {
        var state = new MonitorState();
        var target = state.Add(new CreateTargetRequest("Example", "https://example.com"));

        Assert.Single(state.Targets);
        Assert.True(state.Remove(target.Id));
        Assert.Empty(state.Targets);
    }

    [Fact]
    public void RecordKeepsLatestChecksAndCreatesAlert()
    {
        var state = new MonitorState();
        var target = state.Add(new CreateTargetRequest("Example", "https://example.com"));

        state.Record(new CheckResult(target.Id, DateTimeOffset.UtcNow, 503, 1200, false,
            null, "Expected status 200, received 503"));

        Assert.False(state.GetChecks(target.Id).Single().Healthy);
        Assert.Single(state.Alerts);
    }
}

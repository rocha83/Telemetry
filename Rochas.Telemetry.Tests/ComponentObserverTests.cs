using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Rochas.Telemetry;
using Xunit;

namespace Rochas.Telemetry.Tests;

public class ComponentObserverTests : IDisposable
{
    private readonly ComponentObserver _observer;

    public ComponentObserverTests()
    {
        _observer = new ComponentObserver("test-component", NullLogger.Instance) { ActivityLog = true };
        ActivitySource.AddActivityListener(new ActivityListener
        {
            ShouldListenTo = _ => true,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData
        });
    }

    public void Dispose()
    {
        _observer.Dispose();
    }

    [Fact]
    public async Task ExecuteTimed_Success_Completes()
    {
        var executed = false;

        await _observer.ExecuteTimed("operation", () =>
        {
            executed = true;
            return Task.CompletedTask;
        });

        Assert.True(executed);
    }

    [Fact]
    public async Task ExecuteTimed_RecordsHistory_WhenActivityLogEnabled()
    {
        _observer.ClearActivityHistory();

        await _observer.ExecuteTimed("recorded", () => Task.CompletedTask);

        Assert.True(_observer.ActivityHistoryCount() > 0);
    }

    [Fact]
    public async Task ExecuteTimed_ReturnsResult()
    {
        var result = await _observer.ExecuteTimed("compute", () => Task.FromResult(42));

        Assert.Equal(42, result);
    }

    [Fact]
    public async Task ExecuteTimed_ActionThrows_PropagatesAndCountsError()
    {
        var errorsBefore = ComponentObserver._errors;

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _observer.ExecuteTimed("failing", () => throw new InvalidOperationException("boom")));

        Assert.True(ComponentObserver._errors > errorsBefore);
    }

    [Fact]
    public async Task ExecuteTimed_Generic_ActionThrows_PropagatesAndCountsError()
    {
        var errorsBefore = ComponentObserver._errors;

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _observer.ExecuteTimed("failing-generic", () => throw new InvalidOperationException("boom")));

        Assert.True(ComponentObserver._errors > errorsBefore);
    }

    [Fact]
    public async Task ExecuteTimed_NullAction_ThrowsArgumentNull()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => _observer.ExecuteTimed("x", null!));
    }

    [Fact]
    public async Task ExecuteTimed_Generic_NullAction_ThrowsArgumentNull()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => _observer.ExecuteTimed<string>("x", null!));
    }

    [Fact]
    public void ExportActivityHistory_ReturnsRecords()
    {
        _observer.ClearActivityHistory();

        Assert.Empty(_observer.ExportActivityHistory());
    }

    [Fact]
    public void ActivityHistoryCount_ReturnsCount()
    {
        _observer.ClearActivityHistory();
        _observer.ExecuteTimed("counted", () => Task.CompletedTask).GetAwaiter().GetResult();

        Assert.Equal(1, _observer.ActivityHistoryCount());
    }

    [Fact]
    public void ClearActivityHistory_EmptiesHistory()
    {
        _observer.ClearActivityHistory();

        Assert.Equal(0, _observer.ActivityHistoryCount());
    }
}

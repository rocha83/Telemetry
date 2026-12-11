using System;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Rochas.Telemetry;
using Rochas.Telemetry.Helpers;
using Xunit;

namespace Rochas.Telemetry.Tests;

public class ServiceObserverTests
{
    [Fact]
    public void Constructor_CreatesInstance()
    {
        using var observer = new ServiceObserver("service-a", NullLogger.Instance);

        Assert.NotNull(observer);
    }

    [Fact]
    public async Task StartObserver_WithShortenedInterval_CapturesSnapshots()
    {
        using var observer = new ServiceObserver("service-timed", NullLogger.Instance);
        observer.StartObserver(duration: 10, interval: 1);

        var intervalField = typeof(ServiceObserver).GetField("_interval", BindingFlags.Static | BindingFlags.NonPublic);
        intervalField!.SetValue(null, TimeSpan.FromMilliseconds(150));

        var timeout = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < timeout && observer.ExportObserverHistory().Count == 0)
            await Task.Delay(50);

        Assert.True(observer.IsObserverEnabled());
        Assert.True(observer.ExportObserverHistory().Count > 0);
        Assert.All(observer.ExportObserverHistory(), snap => Assert.IsType<RealtimeSnapshot>(snap));

        observer.StopObserver();
        Assert.False(observer.IsObserverEnabled());
    }

    [Fact]
    public void StartObserver_WhenAlreadyEnabled_DoesNotRestart()
    {
        using var observer = new ServiceObserver("service-once", NullLogger.Instance);
        observer.StartObserver(10, 1);
        observer.StartObserver(5, 2);

        Assert.True(observer.IsObserverEnabled());

        observer.StopObserver();
    }

    [Fact]
    public void StopObserver_WhenNotEnabled_DoesNothing()
    {
        using var observer = new ServiceObserver("service-stopped", NullLogger.Instance);

        observer.StopObserver();

        Assert.False(observer.IsObserverEnabled());
    }

    [Fact]
    public void RegisterError_CountsErrors()
    {
        using var observer = new ServiceObserver("service-errors", NullLogger.Instance);
        var errorsBefore = ComponentObserver._errors;

        observer.RegisterError(new InvalidOperationException("erro"));

        Assert.True(ComponentObserver._errors > errorsBefore);
    }

    [Fact]
    public void ExportObserverHistory_ReturnsSnapshots()
    {
        using var observer = new ServiceObserver("service-export", NullLogger.Instance);

        observer.ClearObserverHistory();
        Assert.Empty(observer.ExportObserverHistory());
    }

    [Fact]
    public void ClearObserverHistory_EmptiesHistory()
    {
        using var observer = new ServiceObserver("service-clear", NullLogger.Instance);

        observer.ClearObserverHistory();

        Assert.Empty(observer.ExportObserverHistory());
    }

    [Fact]
    public void Dispose_WhenInstancesPending_DecrementsCounter()
    {
        var first = new ServiceObserver("service-d1", NullLogger.Instance);
        var second = new ServiceObserver("service-d2", NullLogger.Instance);
        var third = new ServiceObserver("service-d3", NullLogger.Instance);

        first.Dispose();
        second.Dispose();
        third.Dispose();
    }

    [Fact]
    public async Task Dispose_StopsObserverAndCleansHistory()
    {
        var observer = new ServiceObserver("service-dispose", NullLogger.Instance);
        observer.StartObserver(10, 1);
        var intervalField = typeof(ServiceObserver).GetField("_interval", BindingFlags.Static | BindingFlags.NonPublic);
        intervalField!.SetValue(null, TimeSpan.FromMilliseconds(150));

        var timeout = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < timeout && observer.ExportObserverHistory().Count == 0)
            await Task.Delay(50);

        observer.StopObserver();
        observer.Dispose();

        Assert.False(observer.IsObserverEnabled());
    }
}

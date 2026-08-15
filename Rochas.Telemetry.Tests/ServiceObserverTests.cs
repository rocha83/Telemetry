using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace Rochas.Telemetry.Tests
{
    [Collection("Telemetry")]
    public class ServiceObserverTests
    {
        [Fact]
        public void Constructor_DefaultsToDisabledAndStartsHistoryEmpty()
        {
            using var observer = new ServiceObserver("TestService", TelemetryTestHelpers.Logger);
            observer.ClearObserverHistory();

            Assert.False(observer.IsObserverEnabled());
            Assert.Empty(observer.ExportObserverHistory());
        }

        [Fact]
        public void RegisterError_WithoutLogger_IncrementsErrors()
        {
            var baseline = ComponentObserver._errors;
            using var observer = new ServiceObserver("TestService", null);

            observer.RegisterError(new System.Exception("unlogged"));

            Assert.True(ComponentObserver._errors > baseline);
        }

        [Fact]
        public void RegisterError_WithLogger_LogsAndIncrementsErrors()
        {
            var baseline = ComponentObserver._errors;
            using var observer = new ServiceObserver("TestService", TelemetryTestHelpers.Logger);

            observer.RegisterError(new System.Exception("logged"));

            Assert.True(ComponentObserver._errors > baseline);
        }

        [Fact]
        public void StartObserver_Twice_SecondCallIsNoOp()
        {
            using var observer = new ServiceObserver("TestService", TelemetryTestHelpers.Logger);

            observer.StartObserver(1, 1);
            observer.StartObserver(1, 1);

            Assert.True(observer.IsObserverEnabled());

            observer.StopObserver();
            Assert.False(observer.IsObserverEnabled());
        }

        [Fact]
        public void StopObserver_WhenNotStarted_IsNoOp()
        {
            using var observer = new ServiceObserver("TestService");

            observer.StopObserver();

            Assert.False(observer.IsObserverEnabled());
        }

        [Fact]
        public async Task StartAndStopObserver_CapturesSnapshots()
        {
            using var observer = new ServiceObserver("TestService", TelemetryTestHelpers.Logger);

            observer.StartObserver(1, 1);
            TelemetryTestHelpers.ObserveMetrics("TestService");

            Assert.True(observer.IsObserverEnabled());

            await Task.Delay(150);
            observer.StopObserver();

            Assert.False(observer.IsObserverEnabled());

            var history = observer.ExportObserverHistory();
            Assert.NotEmpty(history);

            var snap = history.First();
            Assert.True(snap.Timestamp != default);
            Assert.True(snap.Threads > 0);
            Assert.True(snap.Instances > 0);
        }

        [Fact]
        public async Task ClearObserverHistory_EmptiesHistory()
        {
            using var observer = new ServiceObserver("TestService", TelemetryTestHelpers.Logger);

            observer.StartObserver(1, 1);
            await Task.Delay(120);
            observer.StopObserver();

            Assert.NotEmpty(observer.ExportObserverHistory());

            observer.ClearObserverHistory();

            Assert.Empty(observer.ExportObserverHistory());
        }

        [Fact]
        public void StartObserver_EnablesActivityLog_AndComponentHistoryWorks()
        {
            using var observer = new ServiceObserver("TestService", TelemetryTestHelpers.Logger);
            observer.ClearActivityHistory();

            observer.StartObserver(1, 1);

            Assert.True(observer.ActivityLog);

            var spy = observer.StartActivity("Service.Op");
            Assert.NotNull(spy);
            Assert.True(observer.ActivityHistoryCount() >= 1);

            spy?.Stop();
            observer.StopObserver();
            observer.ClearActivityHistory();
        }
    }
}
using Microsoft.Extensions.Logging.Abstractions;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace Rochas.Telemetry.Tests
{
    [Collection("Telemetry")]
    public class ComponentObserverTests
    {
        [Fact]
        public void Constructor_Defaults_ActivityLogDisabled()
        {
            using var observer = TelemetryTestHelpers.CreateComponent();

            Assert.False(observer.ActivityLog);
        }

        [Fact]
        public void ActivityLog_CanBeToggled()
        {
            using var observer = TelemetryTestHelpers.CreateComponent();

            observer.ActivityLog = true;
            Assert.True(observer.ActivityLog);

            observer.ActivityLog = false;
            Assert.False(observer.ActivityLog);
        }

        [Fact]
        public void StartActivity_ReturnsActiveActivity_WithActionName()
        {
            using var observer = TelemetryTestHelpers.CreateComponent();

            var activity = observer.StartActivity("LoadFile");

            Assert.NotNull(activity);
            Assert.Equal("LoadFile", activity!.OperationName);
            Assert.True(activity.IsAllDataRequested);

            activity.Stop();
            observer.ClearActivityHistory();
        }

        [Fact]
        public void StartActivity_WhenLogDisabled_DoesNotEnqueue()
        {
            using var observer = TelemetryTestHelpers.CreateComponent(activityLog: false);
            observer.ClearActivityHistory();

            var activity = observer.StartActivity("NoLog");

            Assert.Equal(0, observer.ActivityHistoryCount());
            Assert.Empty(observer.ExportActivityHistory());

            activity?.Stop();
        }

        [Fact]
        public void StartActivity_WhenLogEnabled_EnqueuesActivity()
        {
            using var observer = TelemetryTestHelpers.CreateComponent(activityLog: true);
            observer.ClearActivityHistory();

            var activity = observer.StartActivity("TrackedOp");

            Assert.Single(observer.ExportActivityHistory());
            Assert.Equal(1, observer.ActivityHistoryCount());

            activity?.Stop();
            observer.ClearActivityHistory();
        }

        [Fact]
        public async Task ExecuteTimed_Success_RecordsCallTimeAndHistory()
        {
            using var observer = TelemetryTestHelpers.CreateComponent(activityLog: true);
            observer.ClearActivityHistory();

            await observer.ExecuteTimed("TimedOp", async () =>
            {
                await Task.Delay(5);
            });

            Assert.Equal(1, observer.ActivityHistoryCount());
            var exported = observer.ExportActivityHistory();
            var activity = Assert.Single(exported);
            Assert.NotNull(activity);
            Assert.NotNull(activity!.GetTagItem("CallTimeMs"));
            Assert.Null(activity.GetTagItem("Error"));

            observer.ClearActivityHistory();
        }

        [Fact]
        public async Task ExecuteTimed_Exception_LogsErrorTagAndRethrows()
        {
            var baseline = ComponentObserver._errors;
            using var observer = TelemetryTestHelpers.CreateComponent(activityLog: true, logger: TelemetryTestHelpers.Logger);
            observer.ClearActivityHistory();

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                observer.ExecuteTimed("FailingOp", () => throw new InvalidOperationException("boom")));

            Assert.StartsWith("boom", ex.Message);
            Assert.True(ComponentObserver._errors > baseline);
            Assert.Equal(1, observer.ActivityHistoryCount());

            var activity = Assert.Single(observer.ExportActivityHistory());
            Assert.NotNull(activity);
            Assert.NotNull(activity!.GetTagItem("Error"));

            observer.ClearActivityHistory();
        }

        [Fact]
        public async Task ExecuteTimed_NullAction_ThrowsArgumentNullException()
        {
            using var observer = TelemetryTestHelpers.CreateComponent();

            await Assert.ThrowsAsync<ArgumentNullException>(() =>
                observer.ExecuteTimed("Op", (Func<Task>)null!));
        }

        [Fact]
        public async Task ExecuteTimed_Generic_Success_ReturnsResult()
        {
            using var observer = TelemetryTestHelpers.CreateComponent(activityLog: true);
            observer.ClearActivityHistory();

            int result = await observer.ExecuteTimed("SumOp", async () =>
            {
                await Task.Delay(2);
                return 21 + 21;
            });

            Assert.Equal(42, result);

            var activity = Assert.Single(observer.ExportActivityHistory());
            Assert.NotNull(activity!.GetTagItem("CallTimeMs"));

            observer.ClearActivityHistory();
        }

        [Fact]
        public async Task ExecuteTimed_Generic_Exception_AddsErrorAndRethrows()
        {
            var baseline = ComponentObserver._errors;
            using var observer = TelemetryTestHelpers.CreateComponent(activityLog: true, logger: TelemetryTestHelpers.Logger);
            observer.ClearActivityHistory();

            await Assert.ThrowsAsync<ApplicationException>(() =>
                observer.ExecuteTimed("Fail", async () =>
                {
                    await Task.Yield();
                    throw new ApplicationException("generic fail");
                }));

            Assert.True(ComponentObserver._errors > baseline);
            var activity = Assert.Single(observer.ExportActivityHistory());
            Assert.NotNull(activity!.GetTagItem("Error"));

            observer.ClearActivityHistory();
        }

        [Fact]
        public async Task ExecuteTimed_Generic_NullAction_ThrowsArgumentNullException()
        {
            using var observer = TelemetryTestHelpers.CreateComponent();

            await Assert.ThrowsAsync<ArgumentNullException>(() =>
                observer.ExecuteTimed("Op", (Func<Task<int>>)null!));
        }

        [Fact]
        public void ExportActivityHistory_ReturnsSnapshotOfEnqueuedActivities()
        {
            using var observer = TelemetryTestHelpers.CreateComponent(activityLog: true);
            observer.ClearActivityHistory();

            var a1 = observer.StartActivity("Op.A");
            var a2 = observer.StartActivity("Op.B");

            var history = observer.ExportActivityHistory();

            Assert.Equal(2, history.Count);
            Assert.Contains(history, a => a?.OperationName == "Op.A");
            Assert.Contains(history, a => a?.OperationName == "Op.B");

            a1?.Stop();
            a2?.Stop();
            observer.ClearActivityHistory();
        }

        [Fact]
        public void ClearActivityHistory_EmptiesQueue()
        {
            using var observer = TelemetryTestHelpers.CreateComponent(activityLog: true);
            observer.ClearActivityHistory();

            observer.StartActivity("Op.A");
            observer.StartActivity("Op.B");
            Assert.Equal(2, observer.ActivityHistoryCount());

            observer.ClearActivityHistory();

            Assert.Equal(0, observer.ActivityHistoryCount());
            Assert.Empty(observer.ExportActivityHistory());
        }

        [Fact]
        public void Dispose_DoesNotThrow()
        {
            var observer = TelemetryTestHelpers.CreateComponent();
            observer.Dispose();
        }
    }
}
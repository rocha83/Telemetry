using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.Logging;

namespace Rochas.Telemetry.Tests
{
    internal static class TelemetryTestHelpers
    {
        private static readonly ActivityListener _activityListener;

        public static readonly ILogger Logger = Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;

        static TelemetryTestHelpers()
        {
            _activityListener = new ActivityListener
            {
                ShouldListenTo = _ => true,
                Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
                ActivityStopped = _ => { }
            };

            ActivitySource.AddActivityListener(_activityListener);
        }

        public static ComponentObserver CreateComponent(bool activityLog = false, ILogger? logger = null)
        {
            var observer = new ComponentObserver("TestComponent", logger);
            observer.ActivityLog = activityLog;
            return observer;
        }

        public static void ObserveMetrics(string meterName)
        {
            using var listener = new MeterListener();

            listener.InstrumentPublished = (instrument, meterListener) =>
            {
                if (instrument.Meter.Name == meterName)
                    meterListener.EnableMeasurementEvents(instrument);
            };

            listener.SetMeasurementEventCallback<long>((_, _, _, _) => { });
            listener.SetMeasurementEventCallback<double>((_, _, _, _) => { });
            listener.SetMeasurementEventCallback<int>((_, _, _, _) => { });

            listener.Start();
            listener.RecordObservableInstruments();
        }
    }
}
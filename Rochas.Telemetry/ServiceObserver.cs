using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Rochas.Extensions;
using Rochas.Telemetry.Helpers;
using Rochas.Telemetry.Interfaces;

namespace Rochas.Telemetry
{
    public class ServiceObserver : ComponentObserver, IServiceObserver
    {
        private static readonly ConcurrentQueue<RealtimeSnapshot> _history = new ConcurrentQueue<RealtimeSnapshot>();
        private static int _instances = 0;
        private readonly ILogger? _logger;

        private static bool _observerEnable = false;
        private static TimeSpan _duration = TimeSpan.FromMinutes(60);
        private static TimeSpan _interval = TimeSpan.FromMinutes(1);

        private string _serviceName;
        private readonly Process _process;
        private Meter _meter;

        private Task? _observerTask;
        private CancellationTokenSource? _cts;
        private bool _metricsRegistered = false;

        public ServiceObserver(string name, ILogger? logger = null) : base(name, logger)
        {
            _logger = logger;
            _serviceName = name;
            _process = Process.GetCurrentProcess();
            _meter = new Meter(_serviceName);
            Interlocked.Increment(ref _instances);
        }

        public void StartObserver(int duration, int interval)
        {
            _duration = TimeSpan.FromMinutes(duration);
            _interval = TimeSpan.FromMinutes(interval);

            if (_observerEnable) return;
            _observerEnable = true;
            _logger?.LogDebug($"{_serviceName} Observer Started.");

            RegisterMetrics();
            ActivityLog = true;

            _cts = new CancellationTokenSource();
            var token = _cts.Token;
            var finish = DateTime.UtcNow + _duration;

            _observerTask = Task.Run(async () =>
            {
                try
                {
                    while (_observerEnable && !token.IsCancellationRequested && DateTime.UtcNow < finish)
                    {
                        var snap = BuildSnapshot();
                        _history.Enqueue(snap);

                        _logger?.LogDebug($"{_serviceName} Observer Snapshot: {snap.ToJson()}");

                        await Task.Delay(_interval, token);
                    }
                }
                catch (Exception ex)
                {
                    RegisterError(ex);
                }
                finally
                {
                    _observerEnable = false;
                    _logger?.LogDebug($"{_serviceName} Observer Stoped.");
                }

            }, token);
        }

        public void StopObserver()
        {
            if (!_observerEnable) return;

            _observerEnable = false;
            _cts?.Cancel();

            try { _observerTask?.Wait(); } catch { }

            _logger?.LogDebug($"{_serviceName} Observer Stoped.");
        }

        public void RegisterError(Exception ex)
        {
            if (_logger != null)
                _logger.LogError(ex.Message, ex.GetResume());

            Interlocked.Increment(ref _errors);
        }

        public bool IsObserverEnabled() => _observerEnable;
        public IList<RealtimeSnapshot> ExportObserverHistory() => _history.ToList();

        public void ClearObserverHistory()
        {
            while (_history.TryDequeue(out _)) { }
        }

        private void RegisterMetrics()
        {
            if (_metricsRegistered) return;
            _metricsRegistered = true;

            _meter.CreateObservableGauge<long>("process.uptime.seconds",
                () => (long)(DateTime.UtcNow - _process.StartTime.ToUniversalTime()).TotalSeconds,
                "Process Uptime");

            _meter.CreateObservableGauge<double>("process.cpu.percent",
                () => GetCpuPercent(),
                "Process CPU %");

            _meter.CreateObservableGauge<double>("process.memory.mb",
                () => GC.GetTotalMemory(false) / 1024 / 1024,
                "Memory (MB)");

            _meter.CreateObservableGauge<int>("process.threads.count",
                () => _process.Threads.Count,
                "Threads");

            _meter.CreateObservableGauge<int>("service.instances.count",
                () => _instances,
                "Instances");

            _meter.CreateObservableGauge<long>("service.errors.count",
                () => _errors,
                "Errors");
        }

        private RealtimeSnapshot BuildSnapshot()
        {
            var cpu = GetCpuPercent();
            var memory = GC.GetTotalMemory(false) / 1024 / 1024;
            var threads = _process.Threads.Count;
            var uptimeSec = (long)(DateTime.UtcNow - _process.StartTime.ToUniversalTime()).TotalSeconds;

            return new RealtimeSnapshot
            {
                Timestamp = DateTime.UtcNow,
                CpuPercent = cpu,
                Memory = memory,
                Threads = threads,
                Uptime = uptimeSec,
                Instances = _instances,
                Errors = _errors,
                Operations = ActivityHistoryCount()
            };
        }

        private int lastCpuPercent = 0;
        private DateTime lastCpuTime = DateTime.UtcNow;
        private TimeSpan lastCpuProcess = TimeSpan.Zero;

        private int GetCpuPercent()
        {
            var now = DateTime.UtcNow;
            var cpuTime = _process.TotalProcessorTime;

            var cpuDelta = (cpuTime - lastCpuProcess).TotalMilliseconds;
            var timeDelta = (now - lastCpuTime).TotalMilliseconds;

            lastCpuProcess = cpuTime;
            lastCpuTime = now;

            if (timeDelta <= 0) return lastCpuPercent;

            lastCpuPercent = (int)Math.Round(
                (cpuDelta / (timeDelta * Environment.ProcessorCount)) * 100
            );

            return lastCpuPercent;
        }

        public new void Dispose()
        {
            if (_instances > 0)
                Interlocked.Decrement(ref _instances);
            else
            {
                StopObserver();
                _meter.Dispose();

                ClearActivityHistory();
                ClearObserverHistory();

                base.Dispose();
            }

            GC.SuppressFinalize(this);
        }
    }
}

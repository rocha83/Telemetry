using Microsoft.Extensions.Logging;
using Rochas.Extensions;
using Rochas.Telemetry.Interfaces;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Rochas.Telemetry
{
    public class ComponentObserver : IComponentObserver
    {
        private readonly ILogger? _logger;
        private readonly string _componentName;
        private readonly ActivitySource _activitySource;
        private static readonly ConcurrentQueue<Activity?> _activityHistory = new ConcurrentQueue<Activity?>();
        public static int _errors = 0;

        public ComponentObserver(string componentName, ILogger? logger = null)
        {
            _logger = logger;
            _componentName = componentName;
            _activitySource = new ActivitySource(componentName);
        }

        public bool ActivityLog { get; set; }

        public Activity? StartActivity(string actionName)
        {
            var activity = _activitySource.StartActivity(actionName);
            if (ActivityLog && activity != null)
                _activityHistory.Enqueue(activity);
            return activity;
        }

        public async Task ExecuteTimed(string actionName, Func<Task> action)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));

            string error = string.Empty;
            var stopWatch = Stopwatch.StartNew();

            var activity = _activitySource.StartActivity(actionName);

            try
            {
                await action();
            }
            catch (Exception ex)
            {
                error = ex.GetResume().ToJson();
                _logger?.LogError(error);
                Interlocked.Increment(ref _errors);

                throw;
            }
            finally
            {
                stopWatch.Stop();

                activity?.AddTag("CallTimeMs", stopWatch.ElapsedMilliseconds);
                if (!string.IsNullOrWhiteSpace(error))
                    activity?.AddTag("Error", error);

                if (ActivityLog)
                    _activityHistory.Enqueue(activity);

                _logger?.LogDebug($"Activity recorded: {_componentName}.{activity?.OperationName} - {stopWatch.ElapsedMilliseconds}ms");

                activity?.Stop();
            }
        }

        public async Task<TResult> ExecuteTimed<TResult>(string actionName, Func<Task<TResult>> action)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));

            TResult result = default;
            string error = string.Empty;
            var stopwatch = Stopwatch.StartNew();

            var activity = _activitySource.StartActivity(actionName);

            try
            {
                result = await action();
                return result;
            }
            catch (Exception ex)
            {
                error = ex.GetResume().ToJson();
                _logger?.LogError(error);
                Interlocked.Increment(ref _errors);

                throw;
            }
            finally
            {
                stopwatch.Stop();

                activity?.AddTag("CallTimeMs", stopwatch.ElapsedMilliseconds);
                if (!string.IsNullOrWhiteSpace(error))
                    activity?.AddTag("Error", error);

                if (ActivityLog)
                    _activityHistory.Enqueue(activity);

                _logger?.LogDebug($"Activity recorded: {activity?.OperationName} - {stopwatch.ElapsedMilliseconds}ms");

                activity?.Stop();
            }
        }

        public IList<Activity?> ExportActivityHistory() => _activityHistory.ToList();

        public int ActivityHistoryCount()
        {
            return _activityHistory.Count;
        }

        public void ClearActivityHistory()
        {
            while (_activityHistory.TryDequeue(out _)) { }
        }

        public void Dispose()
        {
            _activitySource.Dispose();

            GC.SuppressFinalize(this);
        }
    }
}
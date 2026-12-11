using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;

namespace Rochas.Telemetry.Interfaces
{
    public interface IComponentObserver : IDisposable
    {
        bool ActivityLog { get; set; }

        int ActivityHistoryCount();
        void ClearActivityHistory();
        Task ExecuteTimed(string actionName, Func<Task> action);
        Task<TResult> ExecuteTimed<TResult>(string actionName, Func<Task<TResult>> action);
        IList<Activity?> ExportActivityHistory();
    }
}
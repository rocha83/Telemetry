using Rochas.Telemetry.Helpers;
using System;
using System.Collections.Generic;

namespace Rochas.Telemetry.Interfaces
{
    public interface IServiceObserver : IComponentObserver, IDisposable
    {
        void ClearObserverHistory();
        IList<RealtimeSnapshot> ExportObserverHistory();
        bool IsObserverEnabled();
        void RegisterError(Exception ex);
        void StartObserver(int duration, int interval);
        void StopObserver();
    }
}
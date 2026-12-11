using System;
using System.Collections.Generic;
using System.Diagnostics.Metrics;
using System.Text;

namespace Rochas.Telemetry.Helpers
{
    public class RealtimeSnapshot
    {
        public DateTime Timestamp { get; set; }
        public int CpuPercent { get; set; }
        public long Memory { get; set; }
        public int Threads { get; set; }
        public long Uptime { get; set; }
        public int Instances { get; set; }
        public int Operations { get; set; }
        public int Errors { get; set; }
    }
}

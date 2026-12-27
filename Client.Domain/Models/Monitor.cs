using System;

namespace Client.Domain.Models
{
    public enum MonitorLevel
    {
        Info,
        Warning,
        Error
    }

    /// <summary>Represents the progress and outcome of a long-running operation.</summary>
    public class Monitor
    {
        public string Operation { get; set; } = string.Empty;

        public string Status { get; set; } = "Idle";

        public double ProgressPercent { get; set; }

        public string Message { get; set; } = string.Empty;

        public MonitorLevel Level { get; set; } = MonitorLevel.Info;

        public DateTimeOffset TimestampUtc { get; set; } = DateTimeOffset.UtcNow;
    }
}

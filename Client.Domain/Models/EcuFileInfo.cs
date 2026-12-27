using System;

namespace Client.Domain.Models
{
    /// <summary>Metadata extracted from an ECU binary file.</summary>
    public class EcuFileInfo
    {
        public string FilePath { get; set; } = string.Empty;

        public string FileName { get; set; } = string.Empty;

        public long SizeBytes { get; set; }

        public string Sha256 { get; set; } = string.Empty;

        public string Format { get; set; } = "Unknown";

        public string HardwareId { get; set; } = string.Empty;

        public string SoftwareId { get; set; } = string.Empty;

        public string Vendor { get; set; } = string.Empty;

        public string Family { get; set; } = string.Empty;

        public string MatchedProfileId { get; set; } = string.Empty;

        public DateTimeOffset ParsedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    }
}

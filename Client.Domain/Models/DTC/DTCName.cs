namespace Client.Domain.Models.DTC
{
    /// <summary>Normalized diagnostic trouble code and its descriptive metadata.</summary>
    public class DTCName
    {
        public string Code { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public string Severity { get; set; } = "Unknown";
    }
}

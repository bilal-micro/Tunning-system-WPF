namespace Client.Domain.Models
{
    /// <summary>Descriptive metadata for a tuning solution (no binary patches).</summary>
    public class Solution
    {
        public string Id { get; set; } = string.Empty;

        public string Code { get; set; } = string.Empty;

        public string DisplayName { get; set; } = string.Empty;

        public string Category { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public bool Enabled { get; set; }

        public bool Supported { get; set; }
    }
}

namespace Client.Domain.Models.DTC
{
    /// <summary>Single diagnostic trouble code entry within a table.</summary>
    public class DTCItem
    {
        public DTCName Name { get; set; } = new DTCName();

        public long? Offset { get; set; }

        public byte[] RawValue { get; set; } = new byte[0];

        public bool Enabled { get; set; } = true;

        public bool Masked { get; set; }

        public string Code => Name != null ? Name.Code : string.Empty;
    }
}

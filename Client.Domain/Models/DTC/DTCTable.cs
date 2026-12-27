using System;
using System.Collections.Generic;
using System.Linq;

namespace Client.Domain.Models.DTC
{
    /// <summary>Aggregate of diagnostic trouble code entries parsed from an ECU file.</summary>
    public class DTCTable
    {
        public EcuFileInfo FileInfo { get; set; } = new EcuFileInfo();

        public List<DTCItem> Items { get; set; } = new List<DTCItem>();

        public DTCTable()
        {
        }

        public DTCTable(EcuFileInfo fileInfo, IEnumerable<DTCItem> items)
        {
            FileInfo = fileInfo ?? throw new ArgumentNullException(nameof(fileInfo));
            Items = items != null ? new List<DTCItem>(items) : new List<DTCItem>();
        }

        public DTCItem FindByCode(string code)
        {
            if (string.IsNullOrWhiteSpace(code) || Items == null)
            {
                return null;
            }

            var trimmed = code.Trim();
            return Items.FirstOrDefault(item =>
                item != null &&
                string.Equals(item.Code, trimmed, StringComparison.OrdinalIgnoreCase));
        }

        public DTCTable Clone()
        {
            var copy = new DTCTable(FileInfo, (Items ?? new List<DTCItem>()).Select(item => new DTCItem
            {
                Name = new DTCName
                {
                    Code = item.Name != null ? item.Name.Code : string.Empty,
                    Description = item.Name != null ? item.Name.Description : string.Empty,
                    Severity = item.Name != null ? item.Name.Severity : "Unknown"
                },
                Offset = item.Offset,
                RawValue = item.RawValue != null ? (byte[])item.RawValue.Clone() : new byte[0],
                Enabled = item.Enabled,
                Masked = item.Masked
            }));

            return copy;
        }
    }
}

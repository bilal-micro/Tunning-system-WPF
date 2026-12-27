using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Client.Domain.Models;
using Client.Domain.Models.DTC;
using Client.Domain.Services;

namespace Client.DTC.Services
{
    /// <summary>
    /// Deterministic in-memory DTC service. Validates real DTC code shapes and returns
    /// stub table entries without fabricating vendor-specific offsets.
    /// </summary>
    public class Tool : ITool, IDtcService
    {
        private static readonly Regex CodePattern = new Regex(
            "^[PCBU][0-3][0-9A-F]{3}$",
            RegexOptions.CultureInvariant);

        private static readonly string[] StubCodes = { "P0001", "C0035", "U0100" };

        public string Name => "DTC Tool";

        public bool TryNormalizeCode(string rawCode, out DTCName normalized)
        {
            normalized = null;
            if (string.IsNullOrWhiteSpace(rawCode))
            {
                return false;
            }

            var candidate = rawCode.Trim().ToUpperInvariant();
            if (!CodePattern.IsMatch(candidate))
            {
                return false;
            }

            normalized = new DTCName
            {
                Code = candidate,
                Description = "Diagnostic trouble code " + candidate,
                Severity = "Unknown"
            };
            return true;
        }

        public DTCTable BuildStubTable(EcuFileInfo fileInfo)
        {
            if (fileInfo == null)
            {
                throw new ArgumentNullException(nameof(fileInfo));
            }

            var items = new List<DTCItem>();
            foreach (var code in StubCodes)
            {
                DTCName name;
                if (!TryNormalizeCode(code, out name))
                {
                    continue;
                }

                items.Add(new DTCItem
                {
                    Name = name,
                    Offset = null,
                    RawValue = new byte[0],
                    Enabled = true,
                    Masked = false
                });
            }

            return new DTCTable(fileInfo, items);
        }

        public DTCTable SetEnabled(DTCTable table, string code, bool enabled)
        {
            if (table == null)
            {
                throw new ArgumentNullException(nameof(table));
            }

            var copy = table.Clone();
            DTCName normalized;
            if (!TryNormalizeCode(code, out normalized))
            {
                return copy;
            }

            var item = copy.FindByCode(normalized.Code);
            if (item != null)
            {
                item.Enabled = enabled;
            }

            return copy;
        }

        public Task<DTCTable> ParseAsync(EcuFileInfo fileInfo, CancellationToken cancellationToken = default)
        {
            if (fileInfo == null)
            {
                throw new ArgumentNullException(nameof(fileInfo));
            }

            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(BuildStubTable(fileInfo));
        }
    }
}

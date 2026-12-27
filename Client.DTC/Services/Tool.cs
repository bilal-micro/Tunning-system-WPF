using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Client.Domain.Models;
using Client.Domain.Models.DTC;
using Client.Domain.Services;

namespace Client.DTC.Services
{
    /// <summary>
    /// Deterministic DTC service. Parses profile-defined binary DTC tables when a caller-supplied
    /// vendor profile matches and otherwise falls back to the validated stub table.
    /// </summary>
    public class Tool : ITool, IDtcService
    {
        private const int FileBufferSize = 81920;
        private const string DescriptionPrefix = "Diagnostic trouble code ";

        private static readonly string[] StubCodes = { "P0001", "C0035", "U0100" };

        private readonly IEcuVendorProfileProvider _profileProvider;
        private readonly VendorProfileMatcher _matcher;
        private readonly IDtcTableParser _tableParser;

        public Tool() : this(null, null)
        {
        }

        public Tool(IEcuVendorProfileProvider? profileProvider, IDtcTableParser? tableParser)
        {
            _profileProvider = profileProvider ?? new InMemoryVendorProfileProvider();
            _matcher = new VendorProfileMatcher();
            _tableParser = tableParser ?? new DtcTableBinaryParser();
        }

        public string Name => "DTC Tool";

        public bool TryNormalizeCode(string rawCode, out DTCName normalized)
        {
            normalized = null;
            if (string.IsNullOrWhiteSpace(rawCode))
            {
                return false;
            }

            var candidate = rawCode.Trim().ToUpperInvariant();
            if (!DtcBinaryDecoder.IsValidCodeShape(candidate))
            {
                return false;
            }

            normalized = new DTCName
            {
                Code = candidate,
                Description = DescriptionPrefix + candidate,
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

            return ParseFileAsync(fileInfo, cancellationToken);
        }

        public async Task<DTCTable> ParseAsync(
            Stream stream,
            EcuFileInfo fileInfo,
            string? profileId = null,
            CancellationToken cancellationToken = default)
        {
            if (stream == null)
            {
                throw new ArgumentNullException(nameof(stream));
            }

            if (fileInfo == null)
            {
                throw new ArgumentNullException(nameof(fileInfo));
            }

            if (!stream.CanRead)
            {
                throw new ArgumentException("Stream must be readable.", nameof(stream));
            }

            cancellationToken.ThrowIfCancellationRequested();

            var match = await _matcher.MatchAsync(stream, _profileProvider, profileId, cancellationToken)
                .ConfigureAwait(false);
            if (match == null || match.Profile == null)
            {
                return BuildStubTable(fileInfo);
            }

            if (match.Profile.DtcTable == null)
            {
                return new DTCTable(fileInfo, new List<DTCItem>());
            }

            return await _tableParser.ParseAsync(stream, fileInfo, match.Profile, cancellationToken)
                .ConfigureAwait(false);
        }

        private async Task<DTCTable> ParseFileAsync(EcuFileInfo fileInfo, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(fileInfo.FilePath) || !File.Exists(fileInfo.FilePath))
            {
                return BuildStubTable(fileInfo);
            }

            try
            {
                using (var stream = new FileStream(
                    fileInfo.FilePath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read,
                    FileBufferSize,
                    useAsync: true))
                {
                    return await ParseAsync(stream, fileInfo, null, cancellationToken).ConfigureAwait(false);
                }
            }
            catch (IOException)
            {
                return BuildStubTable(fileInfo);
            }
            catch (UnauthorizedAccessException)
            {
                return BuildStubTable(fileInfo);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Client.Domain.Models;
using Client.Domain.Models.ECU;
using Client.Domain.Services;

namespace Client.DTC.Services
{
    /// <summary>
    /// Streams an ECU binary to compute its digest and size. When a caller-supplied vendor profile
    /// matches, metadata is read from the profile's declared offsets; otherwise it scans a bounded
    /// prefix for printable metadata. No vendor-specific offsets are bundled.
    /// </summary>
    public class EcuBinaryParser : IEcuFileParser
    {
        private const int PrefixLimit = 64 * 1024;
        private const int BufferSize = 81920;
        private const int MaxExtractedStrings = 200;
        private const int MinStringLength = 4;
        private const int MaxMetadataFieldBytes = 1024;

        private static readonly Regex HardwarePattern = new Regex(
            @"(?:HW|HARDWARE)[\s:=_-]*([A-Z0-9][A-Z0-9._-]{3,})",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex SoftwarePattern = new Regex(
            @"(?:SW|SOFTWARE)[\s:=_-]*([A-Z0-9][A-Z0-9._-]{3,})",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private readonly IEcuVendorProfileProvider _profileProvider;
        private readonly VendorProfileMatcher _matcher;

        public EcuBinaryParser() : this(null)
        {
        }

        public EcuBinaryParser(IEcuVendorProfileProvider? profileProvider)
        {
            _profileProvider = profileProvider ?? new InMemoryVendorProfileProvider();
            _matcher = new VendorProfileMatcher();
        }

        public async Task<EcuFileInfo> ParseAsync(string filePath, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                throw new ArgumentException("File path is required.", nameof(filePath));
            }

            cancellationToken.ThrowIfCancellationRequested();

            using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, useAsync: true))
            {
                var fileName = Path.GetFileName(filePath);
                var info = await ParseAsync(stream, fileName, cancellationToken).ConfigureAwait(false);
                info.FilePath = filePath;
                info.FileName = fileName;
                return info;
            }
        }

        public async Task<EcuFileInfo> ParseAsync(Stream stream, string fileName, CancellationToken cancellationToken = default)
        {
            if (stream == null)
            {
                throw new ArgumentNullException(nameof(stream));
            }

            if (!stream.CanRead)
            {
                throw new ArgumentException("Stream must be readable.", nameof(stream));
            }

            cancellationToken.ThrowIfCancellationRequested();

            var prefix = new byte[PrefixLimit];
            var prefixCount = 0;
            var buffer = new byte[BufferSize];
            long sizeBytes = 0;
            byte[] hash;

            using (var sha = SHA256.Create())
            {
                int read;
                while ((read = await stream.ReadAsync(buffer, 0, buffer.Length, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    sizeBytes += read;

                    if (prefixCount < PrefixLimit)
                    {
                        var copyCount = Math.Min(PrefixLimit - prefixCount, read);
                        Buffer.BlockCopy(buffer, 0, prefix, prefixCount, copyCount);
                        prefixCount += copyCount;
                    }

                    sha.TransformBlock(buffer, 0, read, null, 0);
                }

                sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
                hash = sha.Hash ?? Array.Empty<byte>();
            }

            var strings = ExtractAsciiStrings(prefix, prefixCount, MaxExtractedStrings);
            var combined = string.Join("\n", strings);

            var info = new EcuFileInfo
            {
                FilePath = string.Empty,
                FileName = fileName ?? string.Empty,
                SizeBytes = sizeBytes,
                Sha256 = ToHex(hash),
                Format = DetectFormat(combined),
                HardwareId = MatchFirst(HardwarePattern, combined),
                SoftwareId = MatchFirst(SoftwarePattern, combined),
                ParsedAtUtc = DateTimeOffset.UtcNow
            };

            EcuProfileMatch? match = null;
            if (stream.CanSeek && _profileProvider.GetProfiles().Count > 0)
            {
                match = await _matcher.MatchAsync(stream, _profileProvider, null, cancellationToken).ConfigureAwait(false);
            }

            if (match != null && match.Profile != null)
            {
                var profile = match.Profile;
                info.Vendor = profile.Vendor ?? string.Empty;
                info.Family = profile.Family ?? string.Empty;
                info.MatchedProfileId = profile.ProfileId ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(profile.Format) &&
                    !string.Equals(profile.Format, "Unknown", StringComparison.OrdinalIgnoreCase))
                {
                    info.Format = profile.Format;
                }

                var hardware = await ReadMetadataValueAsync(stream, sizeBytes, profile.HardwareIdOffset, cancellationToken)
                    .ConfigureAwait(false);
                if (!string.IsNullOrEmpty(hardware))
                {
                    info.HardwareId = hardware;
                }

                var software = await ReadMetadataValueAsync(stream, sizeBytes, profile.SoftwareIdOffset, cancellationToken)
                    .ConfigureAwait(false);
                if (!string.IsNullOrEmpty(software))
                {
                    info.SoftwareId = software;
                }
            }

            return info;
        }

        private static async Task<string> ReadMetadataValueAsync(
            Stream stream,
            long streamLength,
            EcuOffsetRange? range,
            CancellationToken cancellationToken)
        {
            if (range == null || range.Offset < 0 || range.Length <= 0 || range.Length > MaxMetadataFieldBytes)
            {
                return string.Empty;
            }

            if (!stream.CanSeek || range.Offset > streamLength - range.Length)
            {
                return string.Empty;
            }

            try
            {
                var bytes = await BinaryEndianHelper
                    .ReadExactAtAsync(stream, range.Offset, range.Length, cancellationToken)
                    .ConfigureAwait(false);
                return BinaryEndianHelper.DecodePrintableAscii(bytes, 0, bytes.Length);
            }
            catch (InvalidDataException)
            {
                return string.Empty;
            }
        }

        private static List<string> ExtractAsciiStrings(byte[] data, int count, int maxStrings)
        {
            var results = new List<string>();
            if (data == null || count <= 0)
            {
                return results;
            }

            var builder = new StringBuilder();
            var limit = Math.Min(count, data.Length);

            for (var i = 0; i < limit && results.Count < maxStrings; i++)
            {
                var value = data[i];
                if (value >= 32 && value <= 126)
                {
                    builder.Append((char)value);
                }
                else
                {
                    FlushString(builder, results);
                }
            }

            FlushString(builder, results);
            return results;
        }

        private static void FlushString(StringBuilder builder, List<string> results)
        {
            if (builder.Length >= MinStringLength)
            {
                results.Add(builder.ToString());
            }

            builder.Clear();
        }

        private static string DetectFormat(string combined)
        {
            if (!string.IsNullOrEmpty(combined) &&
                combined.IndexOf("EDC17", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Bosch EDC17";
            }

            return "Unknown";
        }

        private static string MatchFirst(Regex pattern, string input)
        {
            if (pattern == null || string.IsNullOrEmpty(input))
            {
                return string.Empty;
            }

            var match = pattern.Match(input);
            return match.Success ? match.Groups[1].Value : string.Empty;
        }

        private static string ToHex(byte[] bytes)
        {
            const string digits = "0123456789abcdef";
            var chars = new char[bytes.Length * 2];

            for (var i = 0; i < bytes.Length; i++)
            {
                chars[i * 2] = digits[bytes[i] >> 4];
                chars[i * 2 + 1] = digits[bytes[i] & 0xF];
            }

            return new string(chars);
        }
    }
}

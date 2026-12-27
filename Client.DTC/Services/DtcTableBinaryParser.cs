using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Client.Domain.Models;
using Client.Domain.Models.DTC;
using Client.Domain.Models.ECU;
using Client.Domain.Services;

namespace Client.DTC.Services
{
    /// <summary>
    /// Reads a profile-defined binary DTC table from a seekable ECU binary stream.
    /// Supports fixed-count and sentinel-terminated tables plus optional switch and mask tables.
    /// </summary>
    public class DtcTableBinaryParser : IDtcTableParser
    {
        private const string DescriptionPrefix = "Diagnostic trouble code ";

        private readonly IDtcBinaryDecoder _decoder;

        public DtcTableBinaryParser() : this(new DtcBinaryDecoder())
        {
        }

        public DtcTableBinaryParser(IDtcBinaryDecoder decoder)
        {
            _decoder = decoder ?? throw new ArgumentNullException(nameof(decoder));
        }

        public async Task<DTCTable> ParseAsync(
            Stream stream,
            EcuFileInfo fileInfo,
            EcuVendorProfile profile,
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

            if (profile == null)
            {
                throw new ArgumentNullException(nameof(profile));
            }

            if (!stream.CanRead)
            {
                throw new ArgumentException("Stream must be readable.", nameof(stream));
            }

            if (!stream.CanSeek)
            {
                throw new ArgumentException("Stream must be seekable for offset-based DTC parsing.", nameof(stream));
            }

            var layout = profile.DtcTable;
            if (layout == null)
            {
                throw new ArgumentException(
                    "Vendor profile '" + profile.ProfileId + "' does not define a DTC table layout.",
                    nameof(profile));
            }

            cancellationToken.ThrowIfCancellationRequested();
            ValidateLayout(layout);

            long streamLength = stream.Length;
            long originalPosition = stream.Position;
            try
            {
                var items = await ReadItemsAsync(stream, streamLength, layout, cancellationToken).ConfigureAwait(false);
                return new DTCTable(fileInfo, items);
            }
            finally
            {
                stream.Position = originalPosition;
            }
        }

        private async Task<List<DTCItem>> ReadItemsAsync(
            Stream stream,
            long streamLength,
            DtcTableLayout layout,
            CancellationToken cancellationToken)
        {
            var items = new List<DTCItem>();
            var fixedCount = layout.EntryCount.HasValue;
            var limit = fixedCount
                ? Math.Min(layout.EntryCount.Value, layout.MaxEntries)
                : layout.MaxEntries;

            for (var index = 0; index < limit; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var codeOffset = BinaryEndianHelper.ComputeTableOffset(
                    layout.CodeTableOffset,
                    index,
                    layout.EntryStrideBytes,
                    layout.CodeFieldOffsetBytes,
                    "code");

                if (codeOffset > streamLength - layout.CodeWidthBytes)
                {
                    throw new InvalidDataException(
                        "DTC code entry " + index + " at offset " + codeOffset +
                        " exceeds stream length " + streamLength + ".");
                }

                var rawCode = await BinaryEndianHelper
                    .ReadExactAtAsync(stream, codeOffset, layout.CodeWidthBytes, cancellationToken)
                    .ConfigureAwait(false);

                if (!fixedCount && IsSentinel(rawCode, layout))
                {
                    break;
                }

                string code;
                if (!_decoder.TryDecode(rawCode, 0, rawCode.Length, layout.Encoding, layout.Endianness, out code))
                {
                    continue;
                }

                var enabled = true;
                if (layout.SwitchTableOffset.HasValue)
                {
                    var switchOffset = BinaryEndianHelper.ComputeTableOffset(
                        layout.SwitchTableOffset.Value,
                        index,
                        layout.SwitchEntryStrideBytes,
                        0,
                        "switch");
                    var switchByte = await ReadRequiredByteAsync(
                        stream, streamLength, switchOffset, "switch", index, cancellationToken).ConfigureAwait(false);
                    enabled = switchByte == layout.EnabledValue;
                }

                var masked = false;
                if (layout.MaskTableOffset.HasValue)
                {
                    var maskOffset = BinaryEndianHelper.ComputeTableOffset(
                        layout.MaskTableOffset.Value,
                        index,
                        layout.MaskEntryStrideBytes,
                        0,
                        "mask");
                    var maskByte = await ReadRequiredByteAsync(
                        stream, streamLength, maskOffset, "mask", index, cancellationToken).ConfigureAwait(false);
                    masked = maskByte == layout.MaskedValue;
                }

                items.Add(new DTCItem
                {
                    Name = new DTCName
                    {
                        Code = code,
                        Description = DescriptionPrefix + code,
                        Severity = "Unknown"
                    },
                    Offset = codeOffset,
                    RawValue = rawCode,
                    Enabled = enabled,
                    Masked = masked
                });
            }

            return items;
        }

        private static void ValidateLayout(DtcTableLayout layout)
        {
            var errors = new List<ProfileValidationError>();
            EcuVendorProfileValidator.ValidateDtcTableLayout(layout, null, "profile", errors);
            if (errors.Count > 0)
            {
                throw new ArgumentException(errors[0].Message, nameof(layout));
            }
        }

        private static async Task<byte> ReadRequiredByteAsync(
            Stream stream,
            long streamLength,
            long offset,
            string tableName,
            int index,
            CancellationToken cancellationToken)
        {
            if (offset < 0 || offset >= streamLength)
            {
                throw new InvalidDataException(
                    "DTC " + tableName + " table entry " + index + " at offset " + offset +
                    " exceeds stream length " + streamLength + ".");
            }

            var data = await BinaryEndianHelper
                .ReadExactAtAsync(stream, offset, 1, cancellationToken)
                .ConfigureAwait(false);
            return data[0];
        }

        private static bool IsSentinel(byte[] rawCode, DtcTableLayout layout)
        {
            if (layout.Encoding == DtcEncoding.Ascii5Char)
            {
                return IsAllSame(rawCode, 0x00) || IsAllSame(rawCode, 0xFF);
            }

            if (rawCode == null || rawCode.Length < 2)
            {
                return false;
            }

            var sentinels = layout.SentinelValues;
            if (sentinels == null || sentinels.Length == 0)
            {
                return false;
            }

            var value = BinaryEndianHelper.ReadUInt16(rawCode, 0, layout.Endianness);
            for (var i = 0; i < sentinels.Length; i++)
            {
                if (sentinels[i] == value)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsAllSame(byte[] data, byte expected)
        {
            if (data == null || data.Length == 0)
            {
                return false;
            }

            for (var i = 0; i < data.Length; i++)
            {
                if (data[i] != expected)
                {
                    return false;
                }
            }

            return true;
        }
    }
}

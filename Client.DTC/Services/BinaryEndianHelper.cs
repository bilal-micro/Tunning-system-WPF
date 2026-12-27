using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Client.Domain.Models.ECU;

namespace Client.DTC.Services
{
    /// <summary>
    /// net48-safe binary primitives: explicit endianness readers, bounded stream reads,
    /// printable ASCII decoding, and masked byte-pattern matching.
    /// </summary>
    internal static class BinaryEndianHelper
    {
        internal static ushort ReadUInt16(byte[] buffer, int offset, EcuEndianness endianness)
        {
            if (buffer == null)
            {
                throw new ArgumentNullException(nameof(buffer));
            }

            if (offset < 0 || offset > buffer.Length - 2)
            {
                throw new ArgumentOutOfRangeException(nameof(offset), "Buffer does not contain a 16-bit value at the requested offset.");
            }

            return endianness == EcuEndianness.BigEndian
                ? (ushort)((buffer[offset] << 8) | buffer[offset + 1])
                : (ushort)(buffer[offset] | (buffer[offset + 1] << 8));
        }

        internal static uint ReadUInt32(byte[] buffer, int offset, EcuEndianness endianness)
        {
            if (buffer == null)
            {
                throw new ArgumentNullException(nameof(buffer));
            }

            if (offset < 0 || offset > buffer.Length - 4)
            {
                throw new ArgumentOutOfRangeException(nameof(offset), "Buffer does not contain a 32-bit value at the requested offset.");
            }

            if (endianness == EcuEndianness.BigEndian)
            {
                return ((uint)buffer[offset] << 24)
                    | ((uint)buffer[offset + 1] << 16)
                    | ((uint)buffer[offset + 2] << 8)
                    | buffer[offset + 3];
            }

            return buffer[offset]
                | ((uint)buffer[offset + 1] << 8)
                | ((uint)buffer[offset + 2] << 16)
                | ((uint)buffer[offset + 3] << 24);
        }

        /// <summary>Reads exactly <paramref name="length"/> bytes at an absolute offset, restoring the stream position.</summary>
        internal static async Task<byte[]> ReadExactAtAsync(Stream stream, long offset, int length, CancellationToken cancellationToken)
        {
            if (stream == null)
            {
                throw new ArgumentNullException(nameof(stream));
            }

            if (!stream.CanRead)
            {
                throw new ArgumentException("Stream must be readable.", nameof(stream));
            }

            if (!stream.CanSeek)
            {
                throw new ArgumentException("Stream must be seekable.", nameof(stream));
            }

            if (offset < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(offset), "Offset must be non-negative.");
            }

            if (length <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(length), "Length must be positive.");
            }

            long streamLength = stream.Length;
            if (offset > streamLength - length)
            {
                throw new InvalidDataException(
                    "Requested range [" + offset + ", +" + length + ") exceeds stream length " + streamLength + ".");
            }

            var buffer = new byte[length];
            long originalPosition = stream.Position;
            try
            {
                stream.Seek(offset, SeekOrigin.Begin);
                var total = 0;
                while (total < length)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var read = await stream.ReadAsync(buffer, total, length - total, cancellationToken).ConfigureAwait(false);
                    if (read <= 0)
                    {
                        throw new InvalidDataException(
                            "Unexpected end of stream while reading " + length + " bytes at offset " + offset + ".");
                    }

                    total += read;
                }
            }
            finally
            {
                stream.Position = originalPosition;
            }

            return buffer;
        }

        /// <summary>Decodes printable ASCII bytes, stopping at NUL or the first non-printable byte, and trims whitespace.</summary>
        internal static string DecodePrintableAscii(byte[] buffer, int offset, int count)
        {
            if (buffer == null || count <= 0)
            {
                return string.Empty;
            }

            var start = Math.Max(0, offset);
            var end = (int)Math.Min(buffer.Length, (long)start + count);
            if (start >= end)
            {
                return string.Empty;
            }

            var builder = new StringBuilder(end - start);
            for (var i = start; i < end; i++)
            {
                var value = buffer[i];
                if (value < 32 || value > 126)
                {
                    break;
                }

                builder.Append((char)value);
            }

            return builder.ToString().Trim();
        }

        /// <summary>Compares pattern bytes at a position, applying the mask when supplied.</summary>
        internal static bool MatchesAt(byte[] data, int dataIndex, byte[] pattern, byte[]? mask)
        {
            if (data == null || pattern == null || pattern.Length == 0)
            {
                return false;
            }

            if (dataIndex < 0 || dataIndex > data.Length - pattern.Length)
            {
                return false;
            }

            var activeMask = mask != null && mask.Length > 0 ? mask : null;
            if (activeMask != null && activeMask.Length < pattern.Length)
            {
                throw new ArgumentException("Signature mask must be empty or at least as long as its pattern.", nameof(mask));
            }

            for (var i = 0; i < pattern.Length; i++)
            {
                if (activeMask != null)
                {
                    if ((data[dataIndex + i] & activeMask[i]) != (pattern[i] & activeMask[i]))
                    {
                        return false;
                    }
                }
                else if (data[dataIndex + i] != pattern[i])
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Returns the first absolute index of the pattern inside the given window, or -1.</summary>
        internal static int FindPattern(byte[] data, int start, int count, byte[] pattern, byte[]? mask)
        {
            if (data == null || pattern == null || pattern.Length == 0)
            {
                return -1;
            }

            if (start < 0 || count <= 0 || start >= data.Length || count > data.Length - start)
            {
                return -1;
            }

            var last = start + count - pattern.Length;
            for (var i = start; i <= last; i++)
            {
                if (MatchesAt(data, i, pattern, mask))
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Encodes bytes as lowercase hexadecimal without separators.</summary>
        internal static string ToHex(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0)
            {
                return string.Empty;
            }

            const string digits = "0123456789abcdef";
            var chars = new char[bytes.Length * 2];
            for (var i = 0; i < bytes.Length; i++)
            {
                chars[i * 2] = digits[bytes[i] >> 4];
                chars[i * 2 + 1] = digits[bytes[i] & 0xF];
            }

            return new string(chars);
        }

        /// <summary>Computes the lowercase SHA-256 hex digest of a byte buffer.</summary>
        internal static string ComputeSha256Hex(byte[] data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            using (var sha = SHA256.Create())
            {
                return ToHex(sha.ComputeHash(data));
            }
        }

        /// <summary>
        /// Parses hex bytes separated by whitespace, dashes, commas, colons, or underscores.
        /// Each token may optionally start with "0x" and must contain an even number of hex digits.
        /// </summary>
        internal static bool TryParseHexBytes(string? text, out byte[] bytes)
        {
            bytes = new byte[0];
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            var tokens = text!.Split(
                new[] { ' ', '\t', '\r', '\n', '-', ',', ':', '_' },
                StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0)
            {
                return false;
            }

            var result = new List<byte>();
            for (var t = 0; t < tokens.Length; t++)
            {
                var token = tokens[t];
                if (token.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                {
                    token = token.Substring(2);
                }

                if (token.Length == 0 || (token.Length % 2) != 0)
                {
                    return false;
                }

                for (var i = 0; i < token.Length; i += 2)
                {
                    byte value;
                    if (!byte.TryParse(
                        token.Substring(i, 2),
                        NumberStyles.HexNumber,
                        CultureInfo.InvariantCulture,
                        out value))
                    {
                        return false;
                    }

                    result.Add(value);
                }
            }

            if (result.Count == 0)
            {
                return false;
            }

            bytes = result.ToArray();
            return true;
        }

        /// <summary>Returns true when both byte arrays have identical lengths and contents.</summary>
        internal static bool BytesEqual(byte[]? left, byte[]? right)
        {
            if (left == null || right == null || left.Length != right.Length)
            {
                return false;
            }

            for (var i = 0; i < left.Length; i++)
            {
                if (left[i] != right[i])
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Computes a table-field offset with overflow checking, throwing <see cref="InvalidDataException"/> on overflow.
        /// Shared by the DTC table parser and the binary DTC patcher.
        /// </summary>
        internal static long ComputeTableOffset(long tableOffset, int index, int strideBytes, int fieldOffsetBytes, string tableName)
        {
            try
            {
                return checked(tableOffset + checked((long)index * strideBytes) + fieldOffsetBytes);
            }
            catch (OverflowException)
            {
                throw new InvalidDataException(
                    "DTC " + tableName + " table offset overflow at entry " + index + ".");
            }
        }
    }
}

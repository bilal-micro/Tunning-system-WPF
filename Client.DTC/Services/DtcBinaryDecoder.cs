using System;
using System.Globalization;
using System.Text.RegularExpressions;
using Client.Domain.Models.ECU;
using Client.Domain.Services;

namespace Client.DTC.Services
{
    /// <summary>
    /// Decodes raw DTC code bytes using ISO 15031-6 / SAE J2012 bit layout or plain hex/ASCII encodings.
    /// </summary>
    public class DtcBinaryDecoder : IDtcBinaryDecoder
    {
        private const int AsciiCodeLength = 5;

        private static readonly Regex CodeShapePattern = new Regex(
            "^[PCBU][0-3][0-9A-F]{3}$",
            RegexOptions.CultureInvariant);

        /// <summary>Returns true when the value matches the five-character ISO 15031-6 / SAE J2012 DTC shape.</summary>
        public static bool IsValidCodeShape(string? code)
        {
            return !string.IsNullOrEmpty(code) && CodeShapePattern.IsMatch(code!);
        }

        public bool TryDecode(byte[] buffer, int offset, int length, DtcEncoding encoding, EcuEndianness endianness, out string code)
        {
            code = string.Empty;
            if (buffer == null)
            {
                throw new ArgumentNullException(nameof(buffer));
            }

            if (length <= 0 || offset < 0 || offset > buffer.Length - length)
            {
                return false;
            }

            switch (encoding)
            {
                case DtcEncoding.UInt16Iso15031:
                    if (length < 2)
                    {
                        return false;
                    }

                    code = FormatIso15031(BinaryEndianHelper.ReadUInt16(buffer, offset, endianness));
                    return true;

                case DtcEncoding.UInt16RawHex:
                    if (length < 2)
                    {
                        return false;
                    }

                    code = BinaryEndianHelper.ReadUInt16(buffer, offset, endianness).ToString("X4", CultureInfo.InvariantCulture);
                    return true;

                case DtcEncoding.Ascii5Char:
                    code = DecodeAsciiCode(buffer, offset, Math.Min(length, AsciiCodeLength));
                    return IsValidCodeShape(code);

                default:
                    return false;
            }
        }

        /// <summary>Formats a 16-bit ISO 15031-6 value (bits 15-14 system, 13-12 digit, 11-0 tail).</summary>
        public static string FormatIso15031(ushort value)
        {
            var system = "PCBU"[(value >> 14) & 0x3];
            var digit = ((value >> 12) & 0x3).ToString(CultureInfo.InvariantCulture);
            var tail = (value & 0x0FFF).ToString("X3", CultureInfo.InvariantCulture);
            return system + digit + tail;
        }

        private static string DecodeAsciiCode(byte[] buffer, int offset, int count)
        {
            if (count <= 0)
            {
                return string.Empty;
            }

            var chars = new char[count];
            for (var i = 0; i < count; i++)
            {
                var value = buffer[offset + i];
                if (value < 32 || value > 126)
                {
                    return string.Empty;
                }

                chars[i] = char.ToUpperInvariant((char)value);
            }

            return new string(chars).Trim();
        }
    }
}

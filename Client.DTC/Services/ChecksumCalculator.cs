using System;
using System.Collections.Generic;
using System.IO;
using Client.Domain.Models.ECU;
using Client.Domain.Services;

namespace Client.DTC.Services
{
    /// <summary>
    /// Standard parameterized checksum engine (Sum/Xor byte or word mode, CRC-16, CRC-32).
    /// No proprietary OEM formulas are bundled; callers declare algorithm parameters per region.
    /// When <see cref="EcuChecksumRegion.ExcludeChecksumField"/> is true, bytes overlapping
    /// [ChecksumOffset, ChecksumOffset + WidthBytes) are omitted from the computed input stream.
    /// </summary>
    public class ChecksumCalculator : IChecksumCalculator
    {
        public byte[] Compute(byte[] data, EcuChecksumRegion region)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            ValidateOrThrow(data, region);
            return EncodeValue(ComputeValue(data, region), region.WidthBytes, region.Endianness);
        }

        public ChecksumEvaluationResult Verify(byte[] data, EcuChecksumRegion region)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            ValidateOrThrow(data, region);
            var computed = EncodeValue(ComputeValue(data, region), region.WidthBytes, region.Endianness);
            var stored = new byte[region.WidthBytes];
            Buffer.BlockCopy(data, (int)region.ChecksumOffset, stored, 0, region.WidthBytes);
            return new ChecksumEvaluationResult
            {
                RegionId = region.RegionId ?? string.Empty,
                Offset = region.ChecksumOffset,
                ExpectedBytes = stored,
                ComputedBytes = computed,
                IsValid = BytesEqual(stored, computed)
            };
        }

        public IReadOnlyList<ChecksumEvaluationResult> VerifyAll(byte[] data, IEnumerable<EcuChecksumRegion> regions)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            if (regions == null)
            {
                throw new ArgumentNullException(nameof(regions));
            }

            var ordered = new List<EcuChecksumRegion>();
            foreach (var region in regions)
            {
                if (region == null)
                {
                    throw new ArgumentException("Checksum region collection cannot contain null entries.", nameof(regions));
                }

                ordered.Add(region);
            }

            ordered.Sort(CompareRegions);
            var results = new List<ChecksumEvaluationResult>(ordered.Count);
            for (var i = 0; i < ordered.Count; i++)
            {
                results.Add(Verify(data, ordered[i]));
            }

            return results;
        }

        internal static byte[] EncodeValue(ulong value, int widthBytes, EcuEndianness endianness)
        {
            var bytes = new byte[widthBytes];
            if (endianness == EcuEndianness.BigEndian)
            {
                for (var i = 0; i < widthBytes; i++)
                {
                    bytes[i] = (byte)((value >> (8 * (widthBytes - 1 - i))) & 0xFFUL);
                }
            }
            else
            {
                for (var i = 0; i < widthBytes; i++)
                {
                    bytes[i] = (byte)((value >> (8 * i)) & 0xFFUL);
                }
            }

            return bytes;
        }

        internal static void WriteChecksum(byte[] data, EcuChecksumRegion region, byte[] computed)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            if (region == null)
            {
                throw new ArgumentNullException(nameof(region));
            }

            if (computed == null)
            {
                throw new ArgumentNullException(nameof(computed));
            }

            if (computed.Length != region.WidthBytes)
            {
                throw new ArgumentException("Computed checksum length must match region WidthBytes.", nameof(computed));
            }

            if (!EcuVendorProfileValidator.FitsWithin(region.ChecksumOffset, computed.Length, data.LongLength))
            {
                throw new InvalidDataException("Checksum output field extends beyond data length.");
            }

            Buffer.BlockCopy(computed, 0, data, (int)region.ChecksumOffset, computed.Length);
        }

        internal static int CompareRegions(EcuChecksumRegion left, EcuChecksumRegion right)
        {
            var byOrder = left.Order.CompareTo(right.Order);
            if (byOrder != 0)
            {
                return byOrder;
            }

            return string.Compare(left.RegionId ?? string.Empty, right.RegionId ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        }

        private static void ValidateOrThrow(byte[] data, EcuChecksumRegion region)
        {
            if (region == null)
            {
                throw new ArgumentNullException(nameof(region));
            }

            var errors = new List<ProfileValidationError>();
            EcuVendorProfileValidator.ValidateChecksumRegion(region, "checksum", "region", null, errors);
            if (errors.Count > 0)
            {
                throw new ArgumentException(errors[0].Message, nameof(region));
            }

            if (!EcuVendorProfileValidator.FitsWithin(region.StartOffset, region.Length, data.LongLength))
            {
                throw new InvalidDataException(
                    "Checksum region '" + region.RegionId + "' extends beyond data length " + data.LongLength + ".");
            }

            if (!EcuVendorProfileValidator.FitsWithin(region.ChecksumOffset, region.WidthBytes, data.LongLength))
            {
                throw new InvalidDataException(
                    "Checksum output field for region '" + region.RegionId + "' extends beyond data length " + data.LongLength + ".");
            }
        }

        private static ulong ComputeValue(byte[] data, EcuChecksumRegion region)
        {
            switch (region.Algorithm)
            {
                case ChecksumAlgorithm.Sum8:
                case ChecksumAlgorithm.Sum16:
                case ChecksumAlgorithm.Sum32:
                    return ComputeSumOrXor(data, region, true);
                case ChecksumAlgorithm.Xor8:
                case ChecksumAlgorithm.Xor16:
                case ChecksumAlgorithm.Xor32:
                    return ComputeSumOrXor(data, region, false);
                case ChecksumAlgorithm.Crc16:
                case ChecksumAlgorithm.Crc32:
                    return ComputeCrc(data, region);
                default:
                    throw new ArgumentException("Unsupported checksum algorithm.", nameof(region));
            }
        }

        private static ulong ComputeSumOrXor(byte[] data, EcuChecksumRegion region, bool sum)
        {
            var width = region.WidthBytes;
            var mask = WidthMask(width);
            var value = region.InitialValue & mask;
            var start = (int)region.StartOffset;
            var end = start + (int)region.Length;

            if (region.WordMode == ChecksumWordMode.Word && width > 1)
            {
                for (var offset = start; offset < end; offset += width)
                {
                    if (IsExcluded(offset, region))
                    {
                        continue;
                    }

                    ulong word = width == 2
                        ? BinaryEndianHelper.ReadUInt16(data, offset, region.Endianness)
                        : BinaryEndianHelper.ReadUInt32(data, offset, region.Endianness);
                    value = sum ? unchecked(value + word) : (value ^ word);
                }
            }
            else
            {
                for (var offset = start; offset < end; offset++)
                {
                    if (IsExcluded(offset, region))
                    {
                        continue;
                    }

                    value = sum ? unchecked(value + data[offset]) : (value ^ data[offset]);
                }
            }

            value = (value & mask) ^ (region.FinalXor & mask);
            return ApplyFinalTransform(value, region.FinalTransform, mask);
        }

        private static ulong ComputeCrc(byte[] data, EcuChecksumRegion region)
        {
            var width = region.WidthBytes;
            var bitWidth = width * 8;
            var mask = WidthMask(width);
            var topBit = (ulong)1 << (bitWidth - 1);
            var polynomial = region.Polynomial & mask;
            var crc = region.InitialValue & mask;
            var start = (int)region.StartOffset;
            var end = start + (int)region.Length;

            for (var offset = start; offset < end; offset++)
            {
                if (IsExcluded(offset, region))
                {
                    continue;
                }

                var current = data[offset];
                if (region.ReflectInput)
                {
                    current = ReflectByte(current);
                }

                crc ^= ((ulong)current) << (bitWidth - 8);
                for (var bit = 0; bit < 8; bit++)
                {
                    if ((crc & topBit) != 0)
                    {
                        crc = ((crc << 1) ^ polynomial) & mask;
                    }
                    else
                    {
                        crc = (crc << 1) & mask;
                    }
                }
            }

            if (region.ReflectOutput)
            {
                crc = Reflect(crc, bitWidth);
            }

            crc = (crc ^ (region.FinalXor & mask)) & mask;
            return ApplyFinalTransform(crc, region.FinalTransform, mask);
        }

        private static ulong ApplyFinalTransform(ulong value, ChecksumFinalTransform transform, ulong mask)
        {
            value &= mask;
            switch (transform)
            {
                case ChecksumFinalTransform.OnesComplement:
                    return (~value) & mask;
                case ChecksumFinalTransform.TwosComplement:
                    return unchecked((0UL - value)) & mask;
                default:
                    return value;
            }
        }

        private static bool IsExcluded(int offset, EcuChecksumRegion region)
        {
            if (!region.ExcludeChecksumField)
            {
                return false;
            }

            long position = offset;
            return position >= region.ChecksumOffset && position < region.ChecksumOffset + region.WidthBytes;
        }

        private static ulong WidthMask(int widthBytes)
        {
            switch (widthBytes)
            {
                case 1:
                    return 0xFFUL;
                case 2:
                    return 0xFFFFUL;
                case 4:
                    return 0xFFFFFFFFUL;
                default:
                    throw new ArgumentOutOfRangeException(nameof(widthBytes), "Checksum width must be 1, 2, or 4 bytes.");
            }
        }

        private static ulong Reflect(ulong value, int bitCount)
        {
            ulong result = 0;
            for (var i = 0; i < bitCount; i++)
            {
                result = (result << 1) | (value & 1UL);
                value >>= 1;
            }

            return result;
        }

        private static byte ReflectByte(byte value)
        {
            byte result = 0;
            for (var i = 0; i < 8; i++)
            {
                result = (byte)((result << 1) | (value & 1));
                value = (byte)(value >> 1);
            }

            return result;
        }

        private static bool BytesEqual(byte[] left, byte[] right)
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
    }
}

using System;
using System.Collections.Generic;
using System.Text;
using Client.Domain.Models.ECU;

namespace Client.Tests
{
    internal static class VendorProfileTestData
    {
        internal static EcuVendorProfile CreateProfile(DtcTableLayout layout = null)
        {
            return new EcuVendorProfile
            {
                ProfileId = "synthetic-em1000",
                Vendor = "Example Motors",
                Family = "EM-1000",
                Format = "Synthetic EM-1000",
                ExpectedSizeBytes = 128,
                SignatureRules = new List<EcuSignatureRule>
                {
                    new EcuSignatureRule
                    {
                        Pattern = Encoding.ASCII.GetBytes("SYNTH-ECU"),
                        ScanStart = 0,
                        ScanLength = 32
                    }
                },
                HardwareIdOffset = new EcuOffsetRange { Offset = 32, Length = 12 },
                SoftwareIdOffset = new EcuOffsetRange { Offset = 48, Length = 12 },
                DtcTable = layout
            };
        }

        internal static byte[] CreateSyntheticBinary(int size = 128)
        {
            var data = new byte[size];
            CopyAscii(data, 0, "SYNTH-ECU");
            CopyAscii(data, 32, "HW-SYNTH-1\0");
            CopyAscii(data, 48, "SW-SYNTH-2\0");
            return data;
        }

        internal static void CopyAscii(byte[] target, int offset, string value)
        {
            var bytes = Encoding.ASCII.GetBytes(value);
            Buffer.BlockCopy(bytes, 0, target, offset, bytes.Length);
        }

        internal static DtcTableLayout FixedDtcLayout(long offset, int count, int stride = 2, int codeWidth = 2)
        {
            return new DtcTableLayout
            {
                CodeTableOffset = offset,
                EntryCount = count,
                EntryStrideBytes = stride,
                CodeFieldOffsetBytes = 0,
                CodeWidthBytes = codeWidth,
                Endianness = EcuEndianness.LittleEndian,
                Encoding = DtcEncoding.UInt16Iso15031
            };
        }

        internal static void WriteIsoCode(byte[] buffer, int offset, ushort value)
        {
            buffer[offset] = (byte)(value & 0xFF);
            buffer[offset + 1] = (byte)((value >> 8) & 0xFF);
        }

        internal static EcuChecksumRegion CreateCrc32Region(long size = 128, long checksumOffset = 124, int order = 0, string regionId = "crc32")
        {
            return new EcuChecksumRegion
            {
                RegionId = regionId,
                StartOffset = 0,
                Length = size,
                ChecksumOffset = checksumOffset,
                WidthBytes = 4,
                Algorithm = ChecksumAlgorithm.Crc32,
                Endianness = EcuEndianness.BigEndian,
                WordMode = ChecksumWordMode.Byte,
                InitialValue = 0xFFFFFFFFUL,
                Polynomial = 0x04C11DB7UL,
                FinalXor = 0xFFFFFFFFUL,
                ReflectInput = true,
                ReflectOutput = true,
                ExcludeChecksumField = true,
                Order = order
            };
        }

        internal static string CreateValidProfileElement(string profileId = "synthetic-em1000", string extraChecksumRegions = "")
        {
            return "<EcuVendorProfile profileId=\"" + profileId + "\" vendor=\"Example Motors\" family=\"EM-1000\" " +
                "format=\"Synthetic EM-1000\" expectedSizeBytes=\"128\">" +
                "<SignatureRules><SignatureRule scanStart=\"0\" scanLength=\"32\">" +
                "<Pattern>53 59 4E 54 48 2D 45 43 55</Pattern><Mask>FF FF FF FF FF FF FF FF FF</Mask>" +
                "</SignatureRule></SignatureRules>" +
                "<HardwareIdOffset offset=\"32\" length=\"12\" />" +
                "<SoftwareIdOffset offset=\"48\" length=\"12\" />" +
                "<DtcTable codeTableOffset=\"64\" entryStrideBytes=\"2\" codeFieldOffsetBytes=\"0\" codeWidthBytes=\"2\" " +
                "entryCount=\"2\" endianness=\"LittleEndian\" encoding=\"UInt16Iso15031\" switchTableOffset=\"80\" " +
                "switchEntryStrideBytes=\"1\" enabledValue=\"0x01\" disabledValue=\"0x00\" maskTableOffset=\"84\" " +
                "maskEntryStrideBytes=\"1\" maskedValue=\"0x01\" unmaskedValue=\"0x00\" />" +
                extraChecksumRegions +
                "</EcuVendorProfile>";
        }

        internal static string CreateValidProfileXml(string profileId = "synthetic-em1000", string extraChecksumRegions = "")
        {
            return "<EcuProfiles schemaVersion=\"1\">" +
                CreateValidProfileElement(profileId, extraChecksumRegions) +
                "</EcuProfiles>";
        }

        internal static string CreateChecksumRegionElement(
            string regionId = "crc32",
            int startOffset = 0,
            int length = 128,
            int checksumOffset = 124,
            int widthBytes = 4,
            string algorithm = "Crc32",
            int order = 0)
        {
            return "<ChecksumRegion regionId=\"" + regionId + "\" startOffset=\"" + startOffset + "\" length=\"" + length + "\" " +
                "checksumOffset=\"" + checksumOffset + "\" widthBytes=\"" + widthBytes + "\" algorithm=\"" + algorithm + "\" " +
                "endianness=\"BigEndian\" wordMode=\"Byte\" initialValue=\"0xFFFFFFFF\" polynomial=\"0x04C11DB7\" " +
                "finalXor=\"0xFFFFFFFF\" reflectInput=\"true\" reflectOutput=\"true\" finalTransform=\"None\" " +
                "excludeChecksumField=\"true\" order=\"" + order + "\" />";
        }

        internal static string CreateChecksumRegionsXml(params string[] regionElements)
        {
            var builder = new StringBuilder();
            builder.Append("<ChecksumRegions>");
            for (var i = 0; i < regionElements.Length; i++)
            {
                builder.Append(regionElements[i]);
            }

            builder.Append("</ChecksumRegions>");
            return builder.ToString();
        }
    }
}

using System.Collections.Generic;

namespace Client.Domain.Models.ECU
{
    /// <summary>Byte order used when reading multi-byte integers from an ECU binary.</summary>
    public enum EcuEndianness
    {
        LittleEndian = 0,
        BigEndian = 1
    }

    /// <summary>Binary layout used to decode one diagnostic trouble code entry.</summary>
    public enum DtcEncoding
    {
        /// <summary>ISO 15031-6 / SAE J2012 16-bit code (e.g. 0x0300 -&gt; P0300).</summary>
        UInt16Iso15031 = 0,

        /// <summary>Raw 16-bit value rendered as four uppercase hex digits.</summary>
        UInt16RawHex = 1,

        /// <summary>Five character ASCII DTC (e.g. "P0300").</summary>
        Ascii5Char = 2
    }

    /// <summary>Length-bounded region inside an ECU binary.</summary>
    public class EcuOffsetRange
    {
        public long Offset { get; set; }

        public int Length { get; set; }
    }

    /// <summary>Byte pattern (optionally masked) used to identify a vendor profile.</summary>
    public class EcuSignatureRule
    {
        /// <summary>Signature bytes to locate.</summary>
        public byte[] Pattern { get; set; } = new byte[0];

        /// <summary>Optional per-byte mask; an empty mask treats every byte as significant.</summary>
        public byte[] Mask { get; set; } = new byte[0];

        /// <summary>When set, the pattern is verified only at this exact offset instead of being scanned for.</summary>
        public long? ExactOffset { get; set; }

        /// <summary>Start offset of the bounded scan window.</summary>
        public long ScanStart { get; set; }

        /// <summary>Maximum number of bytes to inspect during the scan.</summary>
        public int ScanLength { get; set; } = 4096;
    }

    /// <summary>Describes where and how the DTC table is stored for a vendor profile.</summary>
    public class DtcTableLayout
    {
        public long CodeTableOffset { get; set; }

        public int EntryStrideBytes { get; set; } = 2;

        public int CodeFieldOffsetBytes { get; set; }

        public int CodeWidthBytes { get; set; } = 2;

        /// <summary>Fixed entry count; when null the table is terminated by <see cref="SentinelValues"/> or EOF-safe sentinel decoding.</summary>
        public int? EntryCount { get; set; }

        /// <summary>Raw 16-bit sentinel values that terminate a sentinel-based table.</summary>
        public ushort[] SentinelValues { get; set; } = new ushort[] { 0x0000, 0xFFFF };

        /// <summary>Upper bound of entries read from a single table.</summary>
        public int MaxEntries { get; set; } = 4096;

        public EcuEndianness Endianness { get; set; } = EcuEndianness.LittleEndian;

        public DtcEncoding Encoding { get; set; } = DtcEncoding.UInt16Iso15031;

        public long? SwitchTableOffset { get; set; }

        public int SwitchEntryStrideBytes { get; set; } = 1;

        public byte EnabledValue { get; set; } = 0x01;

        public byte DisabledValue { get; set; } = 0x00;

        public long? MaskTableOffset { get; set; }

        public int MaskEntryStrideBytes { get; set; } = 1;

        public byte MaskedValue { get; set; } = 0x01;

        public byte UnmaskedValue { get; set; } = 0x00;
    }

    /// <summary>
    /// Declarative, caller-supplied description of one ECU vendor/family binary layout.
    /// Addresses are never bundled by the application; callers supply verified definitions.
    /// </summary>
    public class EcuVendorProfile
    {
        public int SchemaVersion { get; set; } = 1;

        public string ProfileId { get; set; } = string.Empty;

        public string Vendor { get; set; } = string.Empty;

        public string Family { get; set; } = string.Empty;

        /// <summary>Optional exact binary size required for a size-qualified match.</summary>
        public long? ExpectedSizeBytes { get; set; }

        /// <summary>Signature rules that must all match for automatic profile detection.</summary>
        public List<EcuSignatureRule> SignatureRules { get; set; } = new List<EcuSignatureRule>();

        public EcuOffsetRange? HardwareIdOffset { get; set; }

        public EcuOffsetRange? SoftwareIdOffset { get; set; }

        public DtcTableLayout? DtcTable { get; set; }

        public List<EcuChecksumRegion> ChecksumRegions { get; set; } = new List<EcuChecksumRegion>();

        public string Format { get; set; } = "Unknown";
    }

    /// <summary>Confidence tier for a matched ECU vendor profile.</summary>
    public enum EcuMatchConfidence
    {
        None = 0,
        SignatureOnly = 1,
        SizeAndSignature = 2,
        ExplicitOverride = 3
    }

    /// <summary>Result of matching a binary stream against a vendor profile.</summary>
    public class EcuProfileMatch
    {
        public EcuProfileMatch()
        {
        }

        public EcuProfileMatch(EcuVendorProfile profile, EcuMatchConfidence confidence)
        {
            Profile = profile;
            Confidence = confidence;
        }

        public EcuVendorProfile? Profile { get; set; }

        public EcuMatchConfidence Confidence { get; set; }
    }
}

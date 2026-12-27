namespace Client.Domain.Models.ECU
{
    /// <summary>Standard parameterized checksum algorithms supported by the patcher.</summary>
    public enum ChecksumAlgorithm
    {
        Sum8 = 0,
        Sum16 = 1,
        Sum32 = 2,
        Xor8 = 3,
        Xor16 = 4,
        Xor32 = 5,
        Crc16 = 6,
        Crc32 = 7
    }

    /// <summary>Whether checksum inputs are accumulated byte-wise or as endian-aware aligned words.</summary>
    public enum ChecksumWordMode
    {
        Byte = 0,
        Word = 1
    }

    /// <summary>Optional post-accumulation transform applied before encoding the checksum bytes.</summary>
    public enum ChecksumFinalTransform
    {
        None = 0,
        OnesComplement = 1,
        TwosComplement = 2
    }

    /// <summary>
    /// Caller-supplied declarative description of one checksum region inside an ECU binary.
    /// Algorithm parameters are standard (parameterized polynomial CRC / sum / xor); no OEM formulas are bundled.
    /// </summary>
    public class EcuChecksumRegion
    {
        public string RegionId { get; set; } = string.Empty;

        public long StartOffset { get; set; }

        public long Length { get; set; }

        public long ChecksumOffset { get; set; }

        public int WidthBytes { get; set; } = 1;

        public ChecksumAlgorithm Algorithm { get; set; } = ChecksumAlgorithm.Sum8;

        public EcuEndianness Endianness { get; set; } = EcuEndianness.LittleEndian;

        public ChecksumWordMode WordMode { get; set; } = ChecksumWordMode.Byte;

        public ulong InitialValue { get; set; }

        public ulong Polynomial { get; set; }

        public ulong FinalXor { get; set; }

        public bool ReflectInput { get; set; }

        public bool ReflectOutput { get; set; }

        public ChecksumFinalTransform FinalTransform { get; set; } = ChecksumFinalTransform.None;

        /// <summary>When true, bytes overlapping the checksum output field are omitted from the computed input.</summary>
        public bool ExcludeChecksumField { get; set; } = true;

        public int Order { get; set; }
    }

    /// <summary>Verification outcome for one checksum region.</summary>
    public class ChecksumEvaluationResult
    {
        public string RegionId { get; set; } = string.Empty;

        public long Offset { get; set; }

        public byte[] ExpectedBytes { get; set; } = new byte[0];

        public byte[] ComputedBytes { get; set; } = new byte[0];

        public bool IsValid { get; set; }
    }
}

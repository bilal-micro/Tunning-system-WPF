using System.Collections.Generic;

namespace Client.Domain.Models.ECU
{
    /// <summary>Policy applied when a patched profile declares no checksum regions.</summary>
    public enum ChecksumPolicy
    {
        /// <summary>Fail closed: refuse to patch binaries without declared checksum regions.</summary>
        RequireRegions = 0,

        /// <summary>Allow patching without checksum recalculation and emit a warning.</summary>
        AllowUnchecksummed = 1
    }

    /// <summary>Caller request to change one DTC entry in a binary.</summary>
    public class DtcEditRequest
    {
        public string Code { get; set; } = string.Empty;

        /// <summary>Optional zero-based physical table entry index; required to disambiguate duplicate codes.</summary>
        public int? EntryIndex { get; set; }

        public bool? Enabled { get; set; }

        public bool? Masked { get; set; }

        /// <summary>Optional expected raw code bytes for optimistic original-state verification.</summary>
        public byte[]? ExpectedOriginalRawValue { get; set; }
    }

    /// <summary>Fail-closed safety options for binary DTC patching.</summary>
    public class DtcPatchOptions
    {
        public string? ExpectedInputSha256 { get; set; }

        public bool VerifyExistingChecksums { get; set; } = true;

        public bool VerifyOriginalState { get; set; } = true;

        public bool RequireKnownSwitchMaskValues { get; set; } = true;

        public bool DryRun { get; set; }

        public bool AllowInPlaceOverwrite { get; set; }

        public bool CreateBackupOnOverwrite { get; set; } = true;

        public ChecksumPolicy ChecksumPolicy { get; set; } = ChecksumPolicy.RequireRegions;
    }

    /// <summary>One byte-range mutation performed on the binary (DTC field or checksum field).</summary>
    public class BinaryPatchRecord
    {
        public long Offset { get; set; }

        public byte[] OldBytes { get; set; } = new byte[0];

        public byte[] NewBytes { get; set; } = new byte[0];

        public string Reason { get; set; } = string.Empty;
    }

    /// <summary>Auditable result of a DTC patching operation.</summary>
    public class DtcPatchResult
    {
        public bool Success { get; set; }

        public string InputSha256 { get; set; } = string.Empty;

        public string OutputSha256 { get; set; } = string.Empty;

        public int EditsApplied { get; set; }

        public List<BinaryPatchRecord> Patches { get; set; } = new List<BinaryPatchRecord>();

        public List<ChecksumEvaluationResult> ChecksumsVerified { get; set; } = new List<ChecksumEvaluationResult>();

        public List<ChecksumEvaluationResult> ChecksumsUpdated { get; set; } = new List<ChecksumEvaluationResult>();

        public List<string> Warnings { get; set; } = new List<string>();

        public List<string> Errors { get; set; } = new List<string>();
    }
}

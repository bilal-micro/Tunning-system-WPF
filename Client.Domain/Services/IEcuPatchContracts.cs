using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Client.Domain.Models.ECU;

namespace Client.Domain.Services
{
    /// <summary>Validates externally supplied ECU vendor profiles before they are used.</summary>
    public interface IEcuVendorProfileValidator
    {
        ProfileValidationResult Validate(EcuVendorProfile profile, string source = "");
    }

    /// <summary>Parses a profile document/stream into vendor profile objects (format-specific).</summary>
    public interface IEcuProfileFormatReader
    {
        IReadOnlyList<EcuVendorProfile> Read(Stream stream, string source);
    }

    /// <summary>Loads and validates external vendor profile files/streams.</summary>
    public interface IEcuVendorProfileLoader
    {
        Task<ProfileLoadResult> LoadFromFileAsync(string filePath, string? expectedSha256 = null, CancellationToken cancellationToken = default);

        Task<ProfileLoadResult> LoadFromStreamAsync(Stream stream, string source, string? expectedSha256 = null, CancellationToken cancellationToken = default);

        Task<ProfileLoadResult> LoadFromDirectoryAsync(string directoryPath, string searchPattern = "*.xml", bool recursive = false, CancellationToken cancellationToken = default);
    }

    /// <summary>Provides checksum computation and verification for profile-declared regions.</summary>
    public interface IChecksumCalculator
    {
        byte[] Compute(byte[] data, EcuChecksumRegion region);

        ChecksumEvaluationResult Verify(byte[] data, EcuChecksumRegion region);

        IReadOnlyList<ChecksumEvaluationResult> VerifyAll(byte[] data, IEnumerable<EcuChecksumRegion> regions);
    }

    /// <summary>Applies DTC edits to ECU binaries and recalculates declared checksums.</summary>
    public interface IDtcBinaryPatcher
    {
        Task<DtcPatchResult> PatchAsync(
            Stream input,
            Stream output,
            EcuVendorProfile profile,
            IReadOnlyList<DtcEditRequest> edits,
            DtcPatchOptions? options = null,
            CancellationToken cancellationToken = default);

        Task<DtcPatchResult> PatchFileAsync(
            string inputPath,
            string outputPath,
            EcuVendorProfile profile,
            IReadOnlyList<DtcEditRequest> edits,
            DtcPatchOptions? options = null,
            CancellationToken cancellationToken = default);
    }
}

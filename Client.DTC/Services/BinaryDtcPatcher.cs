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
    /// Fail-closed binary DTC patcher: resolves edits against parsed DTC tables, rewrites switch/mask bytes,
    /// recalculates declared checksum regions in deterministic order, and writes outputs atomically.
    /// </summary>
    public class BinaryDtcPatcher : IDtcBinaryPatcher
    {
        public const long DefaultMaxBinaryBytes = 64L * 1024 * 1024;

        private const int BufferSize = 81920;

        private readonly IDtcTableParser _tableParser;
        private readonly IChecksumCalculator _checksums;
        private readonly IEcuVendorProfileValidator _validator;
        private readonly long _maxBinaryBytes;

        public BinaryDtcPatcher()
            : this(null, null, null, null, DefaultMaxBinaryBytes)
        {
        }

        public BinaryDtcPatcher(
            IDtcTableParser? tableParser,
            IDtcBinaryDecoder? decoder,
            IChecksumCalculator? checksumCalculator,
            IEcuVendorProfileValidator? validator,
            long maxBinaryBytes = DefaultMaxBinaryBytes)
        {
            _tableParser = tableParser ?? new DtcTableBinaryParser();
            _checksums = checksumCalculator ?? new ChecksumCalculator();
            _validator = validator ?? new EcuVendorProfileValidator();
            if (maxBinaryBytes <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxBinaryBytes), "Maximum binary size must be positive.");
            }

            _maxBinaryBytes = maxBinaryBytes;
        }

        public async Task<DtcPatchResult> PatchAsync(
            Stream input,
            Stream output,
            EcuVendorProfile profile,
            IReadOnlyList<DtcEditRequest> edits,
            DtcPatchOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (!input.CanRead)
            {
                throw new ArgumentException("Input stream must be readable.", nameof(input));
            }

            var opts = options ?? new DtcPatchOptions();
            var result = new DtcPatchResult();
            var inputBytes = await ReadAllBytesWithLimitAsync(input, _maxBinaryBytes, cancellationToken).ConfigureAwait(false);
            if (inputBytes == null)
            {
                result.Errors.Add("Input binary exceeds maximum supported size of " + _maxBinaryBytes + " bytes.");
                return result;
            }

            var outputBytes = await ExecuteAsync(inputBytes, profile, edits, opts, result, cancellationToken).ConfigureAwait(false);
            if (!result.Success || outputBytes == null)
            {
                return result;
            }

            if (!opts.DryRun)
            {
                if (!output.CanWrite)
                {
                    throw new ArgumentException("Output stream must be writable.", nameof(output));
                }

                await output.WriteAsync(outputBytes, 0, outputBytes.Length, cancellationToken).ConfigureAwait(false);
                await output.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            return result;
        }

        public async Task<DtcPatchResult> PatchFileAsync(
            string inputPath,
            string outputPath,
            EcuVendorProfile profile,
            IReadOnlyList<DtcEditRequest> edits,
            DtcPatchOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(inputPath))
            {
                throw new ArgumentException("Input path is required.", nameof(inputPath));
            }

            if (string.IsNullOrWhiteSpace(outputPath))
            {
                throw new ArgumentException("Output path is required.", nameof(outputPath));
            }

            var opts = options ?? new DtcPatchOptions();
            var result = new DtcPatchResult();
            cancellationToken.ThrowIfCancellationRequested();
            if (!File.Exists(inputPath))
            {
                result.Errors.Add("Input file does not exist: " + inputPath);
                return result;
            }

            var fullInput = Path.GetFullPath(inputPath);
            var fullOutput = Path.GetFullPath(outputPath);
            var samePath = string.Equals(fullInput, fullOutput, StringComparison.OrdinalIgnoreCase);
            if (samePath && !opts.AllowInPlaceOverwrite)
            {
                result.Errors.Add("Refusing to overwrite the input file in place; choose a different outputPath or set AllowInPlaceOverwrite = true.");
                return result;
            }

            byte[] inputBytes;
            try
            {
                using (var stream = new FileStream(fullInput, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, useAsync: true))
                {
                    var read = await ReadAllBytesWithLimitAsync(stream, _maxBinaryBytes, cancellationToken).ConfigureAwait(false);
                    if (read == null)
                    {
                        result.Errors.Add("Input file exceeds maximum supported binary size of " + _maxBinaryBytes + " bytes.");
                        return result;
                    }

                    inputBytes = read;
                }
            }
            catch (IOException ex)
            {
                result.Errors.Add("Failed to read input file: " + ex.Message);
                return result;
            }
            catch (UnauthorizedAccessException ex)
            {
                result.Errors.Add("Access denied reading input file: " + ex.Message);
                return result;
            }

            var outputBytes = await ExecuteAsync(inputBytes, profile, edits, opts, result, cancellationToken).ConfigureAwait(false);
            if (!result.Success || outputBytes == null || opts.DryRun)
            {
                return result;
            }

            try
            {
                if (samePath && opts.CreateBackupOnOverwrite)
                {
                    var backupPath = AtomicFileWriter.CreateBackup(fullInput);
                    result.Warnings.Add("Backup written to " + backupPath + ".");
                }

                AtomicFileWriter.WriteAllBytes(fullOutput, outputBytes);
            }
            catch (IOException ex)
            {
                result.Success = false;
                result.Errors.Add("Failed to write patched output: " + ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                result.Success = false;
                result.Errors.Add("Access denied writing patched output: " + ex.Message);
            }

            return result;
        }

        private async Task<byte[]?> ExecuteAsync(
            byte[] inputBytes,
            EcuVendorProfile profile,
            IReadOnlyList<DtcEditRequest> edits,
            DtcPatchOptions options,
            DtcPatchResult result,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (profile == null)
            {
                throw new ArgumentNullException(nameof(profile));
            }

            if (edits == null)
            {
                throw new ArgumentNullException(nameof(edits));
            }

            result.InputSha256 = BinaryEndianHelper.ComputeSha256Hex(inputBytes);
            if (!string.IsNullOrWhiteSpace(options.ExpectedInputSha256) &&
                !string.Equals(options.ExpectedInputSha256!.Trim(), result.InputSha256, StringComparison.OrdinalIgnoreCase))
            {
                result.Errors.Add(
                    "Input SHA-256 mismatch. Expected " + options.ExpectedInputSha256!.Trim() + " but actual is " + result.InputSha256 + ".");
                return null;
            }

            var validation = _validator.Validate(profile, "profile");
            if (validation == null || !validation.IsValid)
            {
                if (validation != null && validation.Errors != null)
                {
                    for (var i = 0; i < validation.Errors.Count; i++)
                    {
                        result.Errors.Add(validation.Errors[i].ToString());
                    }
                }
                else
                {
                    result.Errors.Add("Vendor profile failed validation.");
                }

                return null;
            }

            var layout = profile.DtcTable;
            if (layout == null)
            {
                result.Errors.Add("Vendor profile does not define a DTC table layout.");
                return null;
            }

            if (profile.ExpectedSizeBytes.HasValue && profile.ExpectedSizeBytes.Value != inputBytes.LongLength)
            {
                result.Errors.Add(
                    "Input binary is " + inputBytes.LongLength + " bytes but profile expects " + profile.ExpectedSizeBytes.Value + " bytes.");
                return null;
            }

            if (!layout.SwitchTableOffset.HasValue && !layout.MaskTableOffset.HasValue)
            {
                result.Errors.Add("Vendor profile DTC table defines neither a switch table nor a mask table.");
                return null;
            }

            var regions = profile.ChecksumRegions ?? new List<EcuChecksumRegion>();
            if (regions.Count == 0)
            {
                if (options.ChecksumPolicy == ChecksumPolicy.RequireRegions)
                {
                    result.Errors.Add("Vendor profile declares no checksum regions and ChecksumPolicy is RequireRegions.");
                    return null;
                }

                result.Warnings.Add("Vendor profile declares no checksum regions; patching proceeds without checksum recalculation.");
            }

            if (options.VerifyExistingChecksums && regions.Count > 0)
            {
                IReadOnlyList<ChecksumEvaluationResult> existing;
                try
                {
                    existing = _checksums.VerifyAll(inputBytes, regions);
                }
                catch (ArgumentException ex)
                {
                    result.Errors.Add("Existing checksum verification failed: " + ex.Message);
                    return null;
                }
                catch (InvalidDataException ex)
                {
                    result.Errors.Add("Existing checksum verification failed: " + ex.Message);
                    return null;
                }

                var checksumErrors = false;
                for (var i = 0; i < existing.Count; i++)
                {
                    result.ChecksumsVerified.Add(existing[i]);
                    if (!existing[i].IsValid)
                    {
                        checksumErrors = true;
                        result.Errors.Add("Existing checksum mismatch for region '" + existing[i].RegionId + "' at offset " + existing[i].Offset + ".");
                    }
                }

                if (checksumErrors)
                {
                    return null;
                }
            }

            DTCTable table;
            try
            {
                using (var parseStream = new MemoryStream(inputBytes, false))
                {
                    table = await _tableParser
                        .ParseAsync(parseStream, new EcuFileInfo { FileName = "input.bin" }, profile, cancellationToken)
                        .ConfigureAwait(false);
                }
            }
            catch (InvalidDataException ex)
            {
                result.Errors.Add("Failed to parse DTC table: " + ex.Message);
                return null;
            }
            catch (ArgumentException ex)
            {
                result.Errors.Add("Failed to parse DTC table: " + ex.Message);
                return null;
            }

            var errorsBefore = result.Errors.Count;
            var planned = DtcEditResolver.Resolve(layout, table, inputBytes, edits, options, result.Errors);
            if (result.Errors.Count > errorsBefore)
            {
                return null;
            }

            var working = (byte[])inputBytes.Clone();
            for (var i = 0; i < planned.Count; i++)
            {
                var patch = planned[i];
                var index = (int)patch.Offset;
                var oldBytes = new[] { working[index] };
                working[index] = patch.NewValue;
                result.Patches.Add(new BinaryPatchRecord
                {
                    Offset = patch.Offset,
                    OldBytes = oldBytes,
                    NewBytes = new[] { patch.NewValue },
                    Reason = patch.Reason
                });
            }

            result.EditsApplied = edits.Count;

            if (regions.Count > 0 && !RecomputeChecksums(working, regions, result))
            {
                return null;
            }

            result.OutputSha256 = BinaryEndianHelper.ComputeSha256Hex(working);
            result.Success = true;
            return working;
        }

        private bool RecomputeChecksums(byte[] working, IList<EcuChecksumRegion> regions, DtcPatchResult result)
        {
            var ordered = new List<EcuChecksumRegion>(regions);
            ordered.Sort(ChecksumCalculator.CompareRegions);
            for (var i = 0; i < ordered.Count; i++)
            {
                var region = ordered[i];
                byte[] computed;
                try
                {
                    computed = _checksums.Compute(working, region);
                }
                catch (ArgumentException ex)
                {
                    result.Errors.Add("Checksum computation failed for region '" + region.RegionId + "': " + ex.Message);
                    return false;
                }
                catch (InvalidDataException ex)
                {
                    result.Errors.Add("Checksum computation failed for region '" + region.RegionId + "': " + ex.Message);
                    return false;
                }

                var offset = (int)region.ChecksumOffset;
                var oldBytes = new byte[region.WidthBytes];
                Buffer.BlockCopy(working, offset, oldBytes, 0, region.WidthBytes);
                if (BinaryEndianHelper.BytesEqual(oldBytes, computed))
                {
                    continue;
                }

                try
                {
                    ChecksumCalculator.WriteChecksum(working, region, computed);
                }
                catch (ArgumentException ex)
                {
                    result.Errors.Add("Failed to write checksum '" + region.RegionId + "': " + ex.Message);
                    return false;
                }
                catch (InvalidDataException ex)
                {
                    result.Errors.Add("Failed to write checksum '" + region.RegionId + "': " + ex.Message);
                    return false;
                }

                result.Patches.Add(new BinaryPatchRecord
                {
                    Offset = region.ChecksumOffset,
                    OldBytes = oldBytes,
                    NewBytes = (byte[])computed.Clone(),
                    Reason = "Checksum: " + region.RegionId
                });
                result.ChecksumsUpdated.Add(new ChecksumEvaluationResult
                {
                    RegionId = region.RegionId ?? string.Empty,
                    Offset = region.ChecksumOffset,
                    ExpectedBytes = oldBytes,
                    ComputedBytes = computed,
                    IsValid = true
                });
            }

            IReadOnlyList<ChecksumEvaluationResult> verification;
            try
            {
                verification = _checksums.VerifyAll(working, regions);
            }
            catch (ArgumentException ex)
            {
                result.Errors.Add("Post-patch checksum verification failed: " + ex.Message);
                return false;
            }
            catch (InvalidDataException ex)
            {
                result.Errors.Add("Post-patch checksum verification failed: " + ex.Message);
                return false;
            }

            for (var i = 0; i < verification.Count; i++)
            {
                if (!verification[i].IsValid)
                {
                    result.Errors.Add("Post-patch checksum verification failed for region '" + verification[i].RegionId + "'.");
                    return false;
                }
            }

            return true;
        }

        private static async Task<byte[]?> ReadAllBytesWithLimitAsync(Stream stream, long maxBytes, CancellationToken cancellationToken)
        {
            using (var memory = new MemoryStream())
            {
                var buffer = new byte[BufferSize];
                long total = 0;
                while (true)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var read = await stream.ReadAsync(buffer, 0, buffer.Length, cancellationToken).ConfigureAwait(false);
                    if (read <= 0)
                    {
                        break;
                    }

                    total += read;
                    if (total > maxBytes)
                    {
                        return null;
                    }

                    memory.Write(buffer, 0, read);
                }

                return memory.ToArray();
            }
        }
    }
}

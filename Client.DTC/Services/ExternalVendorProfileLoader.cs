using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using Client.Domain.Models.ECU;
using Client.Domain.Services;

namespace Client.DTC.Services
{
    /// <summary>
    /// Loads caller-supplied external vendor profile files/streams, enforces size and SHA-256 limits,
    /// validates every profile, rejects duplicates, and reports structured errors without crashing batches.
    /// </summary>
    public class ExternalVendorProfileLoader : IEcuVendorProfileLoader
    {
        public const long DefaultMaxFileSizeBytes = 1024 * 1024;

        private const int BufferSize = 81920;

        private readonly IEcuProfileFormatReader _reader;
        private readonly IEcuVendorProfileValidator _validator;
        private readonly long _maxFileSizeBytes;

        public ExternalVendorProfileLoader()
            : this(new XmlVendorProfileReader(), new EcuVendorProfileValidator(), DefaultMaxFileSizeBytes)
        {
        }

        public ExternalVendorProfileLoader(
            IEcuProfileFormatReader reader,
            IEcuVendorProfileValidator validator,
            long maxFileSizeBytes = DefaultMaxFileSizeBytes)
        {
            _reader = reader ?? throw new ArgumentNullException(nameof(reader));
            _validator = validator ?? throw new ArgumentNullException(nameof(validator));
            if (maxFileSizeBytes <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxFileSizeBytes), "Maximum file size must be positive.");
            }

            _maxFileSizeBytes = maxFileSizeBytes;
        }

        public async Task<ProfileLoadResult> LoadFromStreamAsync(
            Stream stream,
            string source,
            string? expectedSha256 = null,
            CancellationToken cancellationToken = default)
        {
            if (stream == null)
            {
                throw new ArgumentNullException(nameof(stream));
            }

            if (!stream.CanRead)
            {
                throw new ArgumentException("Stream must be readable.", nameof(stream));
            }

            if (string.IsNullOrWhiteSpace(source))
            {
                throw new ArgumentException("Profile source name is required.", nameof(source));
            }

            cancellationToken.ThrowIfCancellationRequested();
            var result = new ProfileLoadResult();
            var data = await ReadAllBytesAsync(stream, _maxFileSizeBytes, cancellationToken).ConfigureAwait(false);
            if (data == null)
            {
                result.Errors.Add(new ProfileValidationError(
                    source,
                    "FileSize",
                    "Profile source exceeds maximum size of " + _maxFileSizeBytes + " bytes."));
                result.RejectedSources.Add(source);
                return result;
            }

            var actualSha256 = BinaryEndianHelper.ComputeSha256Hex(data);
            if (!string.IsNullOrWhiteSpace(expectedSha256) &&
                !string.Equals(expectedSha256!.Trim(), actualSha256, StringComparison.OrdinalIgnoreCase))
            {
                result.Errors.Add(new ProfileValidationError(
                    source,
                    "ExpectedSha256",
                    "Profile SHA-256 mismatch. Expected " + expectedSha256!.Trim() + " but source hashed to " + actualSha256 + "."));
                result.RejectedSources.Add(source);
                return result;
            }

            IReadOnlyList<EcuVendorProfile> parsed;
            try
            {
                using (var memory = new MemoryStream(data, false))
                {
                    parsed = _reader.Read(memory, source);
                }
            }
            catch (XmlException ex)
            {
                return CreateErrorResult(source, "Xml", "Malformed or disallowed XML: " + ex.Message);
            }
            catch (FormatException ex)
            {
                return CreateErrorResult(source, "Format", ex.Message);
            }
            catch (InvalidDataException ex)
            {
                return CreateErrorResult(source, "Format", ex.Message);
            }

            if (parsed == null || parsed.Count == 0)
            {
                return CreateErrorResult(source, "Profile", "No vendor profiles were found in the source.");
            }

            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var acceptedAny = false;
            var rejectedAny = false;
            for (var i = 0; i < parsed.Count; i++)
            {
                var profile = parsed[i];
                var validation = _validator.Validate(profile, source);
                if (profile == null || validation == null || !validation.IsValid)
                {
                    rejectedAny = true;
                    if (validation != null && validation.Errors != null)
                    {
                        result.Errors.AddRange(validation.Errors);
                    }
                    else
                    {
                        result.Errors.Add(new ProfileValidationError(source, "Profile", "Vendor profile failed validation."));
                    }

                    continue;
                }

                var id = profile.ProfileId.Trim();
                if (!seenIds.Add(id))
                {
                    rejectedAny = true;
                    result.Errors.Add(new ProfileValidationError(source, "ProfileId", "Duplicate vendor profile id: " + id));
                    continue;
                }

                result.Profiles.Add(profile);
                acceptedAny = true;
            }

            if (acceptedAny)
            {
                result.LoadedSources.Add(source);
            }

            if (rejectedAny)
            {
                result.RejectedSources.Add(source);
            }

            return result;
        }

        public async Task<ProfileLoadResult> LoadFromFileAsync(
            string filePath,
            string? expectedSha256 = null,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                throw new ArgumentException("File path is required.", nameof(filePath));
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (!File.Exists(filePath))
            {
                return CreateErrorResult(filePath, "FilePath", "Profile file does not exist.");
            }

            try
            {
                using (var stream = new FileStream(
                    filePath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read,
                    BufferSize,
                    useAsync: true))
                {
                    return await LoadFromStreamAsync(stream, filePath, expectedSha256, cancellationToken).ConfigureAwait(false);
                }
            }
            catch (IOException ex)
            {
                return CreateErrorResult(filePath, "File", "Failed to read profile file: " + ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                return CreateErrorResult(filePath, "File", "Access denied reading profile file: " + ex.Message);
            }
        }

        public async Task<ProfileLoadResult> LoadFromDirectoryAsync(
            string directoryPath,
            string searchPattern = "*.xml",
            bool recursive = false,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(directoryPath))
            {
                throw new ArgumentException("Directory path is required.", nameof(directoryPath));
            }

            if (string.IsNullOrWhiteSpace(searchPattern))
            {
                throw new ArgumentException("Search pattern is required.", nameof(searchPattern));
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (!Directory.Exists(directoryPath))
            {
                return CreateErrorResult(directoryPath, "DirectoryPath", "Profile directory does not exist.");
            }

            string[] files;
            try
            {
                files = Directory.GetFiles(
                    directoryPath,
                    searchPattern,
                    recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);
            }
            catch (IOException ex)
            {
                return CreateErrorResult(directoryPath, "Directory", "Failed to enumerate profile directory: " + ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                return CreateErrorResult(directoryPath, "Directory", "Access denied enumerating profile directory: " + ex.Message);
            }

            Array.Sort(files, StringComparer.Ordinal);
            var combined = new ProfileLoadResult();
            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < files.Length; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var file = files[i];
                var fileResult = await LoadFromFileAsync(file, null, cancellationToken).ConfigureAwait(false);
                combined.Errors.AddRange(fileResult.Errors);
                combined.RejectedSources.AddRange(fileResult.RejectedSources);
                var acceptedHere = false;
                for (var p = 0; p < fileResult.Profiles.Count; p++)
                {
                    var profile = fileResult.Profiles[p];
                    var id = profile.ProfileId.Trim();
                    if (!seenIds.Add(id))
                    {
                        combined.Errors.Add(new ProfileValidationError(file, "ProfileId", "Duplicate vendor profile id across directory: " + id));
                        if (!combined.RejectedSources.Contains(file))
                        {
                            combined.RejectedSources.Add(file);
                        }

                        continue;
                    }

                    combined.Profiles.Add(profile);
                    acceptedHere = true;
                }

                if (acceptedHere && !combined.LoadedSources.Contains(file))
                {
                    combined.LoadedSources.Add(file);
                }
            }

            return combined;
        }

        private static async Task<byte[]?> ReadAllBytesAsync(Stream stream, long maxBytes, CancellationToken cancellationToken)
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

        private static ProfileLoadResult CreateErrorResult(string source, string field, string message)
        {
            var result = new ProfileLoadResult();
            result.Errors.Add(new ProfileValidationError(source, field, message));
            result.RejectedSources.Add(source);
            return result;
        }
    }
}

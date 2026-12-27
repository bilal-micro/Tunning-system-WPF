using System;
using System.Collections.Generic;
using Client.Domain.Models.ECU;

namespace Client.DTC.Services
{
    public partial class EcuVendorProfileValidator
    {
        internal static void ValidateChecksumRegion(
            EcuChecksumRegion region,
            string source,
            string fieldPrefix,
            long? expectedSizeBytes,
            List<ProfileValidationError> errors)
        {
            if (region == null)
            {
                errors.Add(new ProfileValidationError(source, fieldPrefix, "Checksum region cannot be null."));
                return;
            }

            var errorCountBefore = errors.Count;
            var name = fieldPrefix + " (" + (string.IsNullOrWhiteSpace(region.RegionId) ? "?" : region.RegionId) + ")";
            if (string.IsNullOrWhiteSpace(region.RegionId))
            {
                errors.Add(new ProfileValidationError(source, fieldPrefix + ".RegionId", "Checksum RegionId is required."));
            }

            AddIf(errors, source, name + ".StartOffset", region.StartOffset < 0, "StartOffset must be non-negative.");
            AddIf(errors, source, name + ".Length", region.Length <= 0, "Length must be positive.");
            AddIf(errors, source, name + ".ChecksumOffset", region.ChecksumOffset < 0, "ChecksumOffset must be non-negative.");

            var algorithmWidth = GetAlgorithmWidth(region.Algorithm);
            if (algorithmWidth == 0)
            {
                errors.Add(new ProfileValidationError(source, name + ".Algorithm", "Unsupported checksum algorithm."));
            }
            else if (region.WidthBytes != algorithmWidth)
            {
                errors.Add(new ProfileValidationError(
                    source,
                    name + ".WidthBytes",
                    "WidthBytes must be " + algorithmWidth + " for " + region.Algorithm + "."));
            }

            if (!Enum.IsDefined(typeof(EcuEndianness), region.Endianness))
            {
                errors.Add(new ProfileValidationError(source, name + ".Endianness", "Unsupported endianness."));
            }

            if (!Enum.IsDefined(typeof(ChecksumWordMode), region.WordMode))
            {
                errors.Add(new ProfileValidationError(source, name + ".WordMode", "Unsupported word mode."));
            }

            if (!Enum.IsDefined(typeof(ChecksumFinalTransform), region.FinalTransform))
            {
                errors.Add(new ProfileValidationError(source, name + ".FinalTransform", "Unsupported final transform."));
            }

            if (region.WordMode == ChecksumWordMode.Word && region.WidthBytes > 0 && region.Length > 0 &&
                (region.Length % region.WidthBytes) != 0)
            {
                errors.Add(new ProfileValidationError(
                    source,
                    name + ".Length",
                    "Length must be a multiple of WidthBytes when WordMode is Word."));
            }

            if ((region.Algorithm == ChecksumAlgorithm.Crc16 || region.Algorithm == ChecksumAlgorithm.Crc32) &&
                region.Polynomial == 0)
            {
                errors.Add(new ProfileValidationError(source, name + ".Polynomial", "CRC Polynomial must be non-zero."));
            }

            if (region.Algorithm == ChecksumAlgorithm.Crc16 && region.Polynomial > 0xFFFFUL)
            {
                errors.Add(new ProfileValidationError(source, name + ".Polynomial", "CRC-16 Polynomial must fit in 16 bits."));
            }

            if (region.Algorithm == ChecksumAlgorithm.Crc32 && region.Polynomial > 0xFFFFFFFFUL)
            {
                errors.Add(new ProfileValidationError(source, name + ".Polynomial", "CRC-32 Polynomial must fit in 32 bits."));
            }

            if (region.StartOffset >= 0 && region.Length > 0 && region.ChecksumOffset >= 0 && region.WidthBytes > 0)
            {
                var overlap = RangesOverlap(region.StartOffset, region.Length, region.ChecksumOffset, region.WidthBytes);
                if (overlap && region.ExcludeChecksumField && region.WordMode == ChecksumWordMode.Word &&
                    region.WidthBytes > 0 && ((region.ChecksumOffset - region.StartOffset) % region.WidthBytes) != 0)
                {
                    errors.Add(new ProfileValidationError(
                        source,
                        name + ".ChecksumOffset",
                        "ChecksumOffset must align to WidthBytes within the covered region in Word mode."));
                }
            }

            if (expectedSizeBytes.HasValue && errors.Count == errorCountBefore)
            {
                var expected = expectedSizeBytes.Value;
                if (!FitsWithin(region.StartOffset, region.Length, expected))
                {
                    errors.Add(new ProfileValidationError(
                        source,
                        name + ".Length",
                        "Checksum region extends beyond ExpectedSizeBytes."));
                }

                if (!FitsWithin(region.ChecksumOffset, region.WidthBytes, expected))
                {
                    errors.Add(new ProfileValidationError(
                        source,
                        name + ".ChecksumOffset",
                        "Checksum output field extends beyond ExpectedSizeBytes."));
                }
            }
        }

        internal static void ValidateChecksumRegions(
            IList<EcuChecksumRegion>? regions,
            long? expectedSizeBytes,
            string source,
            List<ProfileValidationError> errors)
        {
            if (regions == null || regions.Count == 0)
            {
                return;
            }

            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < regions.Count; i++)
            {
                var region = regions[i];
                var fieldPrefix = "ChecksumRegions[" + i + "]";
                ValidateChecksumRegion(region, source, fieldPrefix, expectedSizeBytes, errors);
                if (region == null)
                {
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(region.RegionId) && !seenIds.Add(region.RegionId.Trim()))
                {
                    errors.Add(new ProfileValidationError(source, fieldPrefix + ".RegionId", "Duplicate checksum RegionId: " + region.RegionId.Trim()));
                }
            }

            for (var i = 0; i < regions.Count; i++)
            {
                var left = regions[i];
                if (left == null || left.ChecksumOffset < 0 || left.WidthBytes <= 0)
                {
                    continue;
                }

                for (var j = i + 1; j < regions.Count; j++)
                {
                    var right = regions[j];
                    if (right == null || right.ChecksumOffset < 0 || right.WidthBytes <= 0)
                    {
                        continue;
                    }

                    if (RangesOverlap(left.ChecksumOffset, left.WidthBytes, right.ChecksumOffset, right.WidthBytes))
                    {
                        errors.Add(new ProfileValidationError(
                            source,
                            "ChecksumRegions[" + j + "].ChecksumOffset",
                            "Checksum output field overlaps region '" + (left.RegionId ?? string.Empty) + "'."));
                    }
                }
            }
        }
    }
}

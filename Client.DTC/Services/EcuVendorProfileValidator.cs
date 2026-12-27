using System;
using System.Collections.Generic;
using Client.Domain.Models.ECU;
using Client.Domain.Services;

namespace Client.DTC.Services
{
    /// <summary>
    /// Single source of truth for validating caller-supplied ECU vendor profiles, DTC table layouts,
    /// and checksum region definitions before parsing, loading, checksum calculation, or patching.
    /// </summary>
    public partial class EcuVendorProfileValidator : IEcuVendorProfileValidator
    {
        internal const int MaxCodeWidthBytes = 64;
        internal const int MaxMetadataFieldBytes = 1024;

        public ProfileValidationResult Validate(EcuVendorProfile profile, string source = "")
        {
            var errors = new List<ProfileValidationError>();
            var label = source ?? string.Empty;

            if (profile == null)
            {
                errors.Add(new ProfileValidationError(label, "Profile", "Vendor profile cannot be null."));
                return new ProfileValidationResult { Errors = errors };
            }

            if (profile.SchemaVersion != 1)
            {
                errors.Add(new ProfileValidationError(
                    label,
                    "SchemaVersion",
                    "Unsupported schema version " + profile.SchemaVersion + "; expected 1."));
            }

            if (string.IsNullOrWhiteSpace(profile.ProfileId))
            {
                errors.Add(new ProfileValidationError(label, "ProfileId", "ProfileId is required."));
            }
            else if (!IsSafeIdentifier(profile.ProfileId.Trim()))
            {
                errors.Add(new ProfileValidationError(
                    label,
                    "ProfileId",
                    "ProfileId may contain only letters, digits, '.', '_' and '-'."));
            }

            if (string.IsNullOrWhiteSpace(profile.Vendor))
            {
                errors.Add(new ProfileValidationError(label, "Vendor", "Vendor is required."));
            }

            if (string.IsNullOrWhiteSpace(profile.Family))
            {
                errors.Add(new ProfileValidationError(label, "Family", "Family is required."));
            }

            long? expectedSize = null;
            if (profile.ExpectedSizeBytes.HasValue)
            {
                if (profile.ExpectedSizeBytes.Value <= 0)
                {
                    errors.Add(new ProfileValidationError(
                        label,
                        "ExpectedSizeBytes",
                        "ExpectedSizeBytes must be positive when supplied."));
                }
                else
                {
                    expectedSize = profile.ExpectedSizeBytes.Value;
                }
            }

            if (profile.SignatureRules != null)
            {
                for (var i = 0; i < profile.SignatureRules.Count; i++)
                {
                    ValidateSignatureRule(
                        profile.SignatureRules[i],
                        label,
                        "SignatureRules[" + i + "]",
                        expectedSize,
                        errors);
                }
            }

            ValidateOffsetRange(profile.HardwareIdOffset, "HardwareIdOffset", label, expectedSize, errors);
            ValidateOffsetRange(profile.SoftwareIdOffset, "SoftwareIdOffset", label, expectedSize, errors);

            if (profile.DtcTable != null)
            {
                ValidateDtcTableLayout(profile.DtcTable, expectedSize, label, errors, "DtcTable");
            }

            ValidateChecksumRegions(profile.ChecksumRegions, expectedSize, label, errors);
            return new ProfileValidationResult { Errors = errors };
        }

        internal static int GetAlgorithmWidth(ChecksumAlgorithm algorithm)
        {
            switch (algorithm)
            {
                case ChecksumAlgorithm.Sum8:
                case ChecksumAlgorithm.Xor8:
                    return 1;
                case ChecksumAlgorithm.Sum16:
                case ChecksumAlgorithm.Xor16:
                case ChecksumAlgorithm.Crc16:
                    return 2;
                case ChecksumAlgorithm.Sum32:
                case ChecksumAlgorithm.Xor32:
                case ChecksumAlgorithm.Crc32:
                    return 4;
                default:
                    return 0;
            }
        }

        internal static bool RangesOverlap(long firstOffset, long firstLength, long secondOffset, long secondLength)
        {
            if (firstOffset < 0 || firstLength <= 0 || secondOffset < 0 || secondLength <= 0)
            {
                return false;
            }

            long firstEnd;
            long secondEnd;
            try
            {
                firstEnd = checked(firstOffset + firstLength);
                secondEnd = checked(secondOffset + secondLength);
            }
            catch (OverflowException)
            {
                return true;
            }

            return firstOffset < secondEnd && secondOffset < firstEnd;
        }

        internal static bool FitsWithin(long offset, long length, long totalLength)
        {
            if (offset < 0 || length < 0 || totalLength < 0)
            {
                return false;
            }

            try
            {
                return checked(offset + length) <= totalLength;
            }
            catch (OverflowException)
            {
                return false;
            }
        }

        private void ValidateSignatureRule(
            EcuSignatureRule? rule,
            string source,
            string field,
            long? expectedSizeBytes,
            List<ProfileValidationError> errors)
        {
            if (rule == null)
            {
                errors.Add(new ProfileValidationError(source, field, "Signature rule cannot be null."));
                return;
            }

            var pattern = rule.Pattern;
            if (pattern == null || pattern.Length == 0)
            {
                errors.Add(new ProfileValidationError(source, field + ".Pattern", "Signature Pattern is required."));
            }

            if (pattern != null && pattern.Length > 0 && rule.Mask != null && rule.Mask.Length > 0 && rule.Mask.Length < pattern.Length)
            {
                errors.Add(new ProfileValidationError(source, field + ".Mask", "Signature Mask must be empty or at least as long as Pattern."));
            }

            if (rule.ExactOffset.HasValue)
            {
                if (rule.ExactOffset.Value < 0)
                {
                    errors.Add(new ProfileValidationError(source, field + ".ExactOffset", "ExactOffset must be non-negative."));
                }
                else if (expectedSizeBytes.HasValue && pattern != null && pattern.Length > 0 &&
                         !FitsWithin(rule.ExactOffset.Value, pattern.Length, expectedSizeBytes.Value))
                {
                    errors.Add(new ProfileValidationError(source, field + ".ExactOffset", "Signature extends beyond ExpectedSizeBytes."));
                }
            }
            else
            {
                if (rule.ScanStart < 0)
                {
                    errors.Add(new ProfileValidationError(source, field + ".ScanStart", "ScanStart must be non-negative."));
                }

                if (rule.ScanLength <= 0)
                {
                    errors.Add(new ProfileValidationError(source, field + ".ScanLength", "ScanLength must be positive."));
                }

                if (expectedSizeBytes.HasValue && rule.ScanStart >= expectedSizeBytes.Value)
                {
                    errors.Add(new ProfileValidationError(source, field + ".ScanStart", "ScanStart must be inside ExpectedSizeBytes."));
                }
            }
        }

        private static void ValidateOffsetRange(
            EcuOffsetRange? range,
            string field,
            string source,
            long? expectedSizeBytes,
            List<ProfileValidationError> errors)
        {
            if (range == null)
            {
                return;
            }

            if (range.Offset < 0)
            {
                errors.Add(new ProfileValidationError(source, field + ".Offset", "Offset must be non-negative."));
            }

            if (range.Length <= 0 || range.Length > MaxMetadataFieldBytes)
            {
                errors.Add(new ProfileValidationError(
                    source,
                    field + ".Length",
                    "Length must be between 1 and " + MaxMetadataFieldBytes + "."));
            }

            if (expectedSizeBytes.HasValue && range.Offset >= 0 && range.Length > 0 &&
                !FitsWithin(range.Offset, range.Length, expectedSizeBytes.Value))
            {
                errors.Add(new ProfileValidationError(source, field, "Range extends beyond ExpectedSizeBytes."));
            }
        }

        private static bool ValidateTableBounds(
            long tableOffset,
            int? entryCount,
            int strideBytes,
            int fieldOffsetBytes,
            int fieldWidthBytes,
            long expectedSize)
        {
            if (tableOffset < 0 || strideBytes <= 0 || fieldWidthBytes <= 0 || fieldOffsetBytes < 0)
            {
                return false;
            }

            if (!entryCount.HasValue)
            {
                return tableOffset < expectedSize;
            }

            if (entryCount.Value == 0)
            {
                return tableOffset <= expectedSize;
            }

            try
            {
                var lastRow = checked(tableOffset + checked((long)(entryCount.Value - 1) * strideBytes));
                var lastField = checked(lastRow + fieldOffsetBytes);
                return FitsWithin(lastField, fieldWidthBytes, expectedSize);
            }
            catch (OverflowException)
            {
                return false;
            }
        }

        private static bool IsSafeIdentifier(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return false;
            }

            for (var i = 0; i < value.Length; i++)
            {
                var c = value[i];
                var allowed = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '.' || c == '_' || c == '-';
                if (!allowed)
                {
                    return false;
                }
            }

            return true;
        }

        private static void AddIf(List<ProfileValidationError> errors, string source, string field, bool condition, string message)
        {
            if (condition)
            {
                errors.Add(new ProfileValidationError(source, field, message));
            }
        }
    }
}

using System.Collections.Generic;
using Client.Domain.Models.ECU;

namespace Client.DTC.Services
{
    public partial class EcuVendorProfileValidator
    {
        internal static void ValidateDtcTableLayout(
            DtcTableLayout layout,
            long? expectedSizeBytes,
            string source,
            List<ProfileValidationError> errors,
            string fieldPrefix = "DtcTable")
        {
            if (layout == null)
            {
                errors.Add(new ProfileValidationError(source, fieldPrefix, "DtcTable layout cannot be null."));
                return;
            }

            var errorCountBefore = errors.Count;
            AddIf(errors, source, fieldPrefix + ".CodeTableOffset", layout.CodeTableOffset < 0, "CodeTableOffset must be non-negative.");
            AddIf(errors, source, fieldPrefix + ".EntryStrideBytes", layout.EntryStrideBytes <= 0, "EntryStrideBytes must be positive.");

            if (layout.CodeWidthBytes <= 0 || layout.CodeWidthBytes > MaxCodeWidthBytes)
            {
                errors.Add(new ProfileValidationError(
                    source,
                    fieldPrefix + ".CodeWidthBytes",
                    "CodeWidthBytes must be between 1 and " + MaxCodeWidthBytes + "."));
            }

            if (layout.EntryStrideBytes > 0 && layout.CodeWidthBytes > layout.EntryStrideBytes)
            {
                errors.Add(new ProfileValidationError(
                    source,
                    fieldPrefix + ".CodeWidthBytes",
                    "CodeWidthBytes cannot exceed EntryStrideBytes."));
            }

            if (layout.EntryStrideBytes > 0 && layout.CodeWidthBytes > 0 &&
                (layout.CodeFieldOffsetBytes < 0 || layout.CodeFieldOffsetBytes > layout.EntryStrideBytes - layout.CodeWidthBytes))
            {
                errors.Add(new ProfileValidationError(
                    source,
                    fieldPrefix + ".CodeFieldOffsetBytes",
                    "CodeFieldOffsetBytes must keep the code field within one entry stride."));
            }

            AddIf(errors, source, fieldPrefix + ".MaxEntries", layout.MaxEntries <= 0, "MaxEntries must be positive.");
            AddIf(
                errors,
                source,
                fieldPrefix + ".EntryCount",
                layout.EntryCount.HasValue && layout.EntryCount.Value < 0,
                "EntryCount cannot be negative.");

            if (layout.SwitchTableOffset.HasValue)
            {
                AddIf(errors, source, fieldPrefix + ".SwitchTableOffset", layout.SwitchTableOffset.Value < 0, "SwitchTableOffset must be non-negative.");
                AddIf(errors, source, fieldPrefix + ".SwitchEntryStrideBytes", layout.SwitchEntryStrideBytes <= 0, "SwitchEntryStrideBytes must be positive.");
                AddIf(
                    errors,
                    source,
                    fieldPrefix + ".EnabledValue",
                    layout.EnabledValue == layout.DisabledValue,
                    "EnabledValue and DisabledValue must differ when a switch table is declared.");
            }

            if (layout.MaskTableOffset.HasValue)
            {
                AddIf(errors, source, fieldPrefix + ".MaskTableOffset", layout.MaskTableOffset.Value < 0, "MaskTableOffset must be non-negative.");
                AddIf(errors, source, fieldPrefix + ".MaskEntryStrideBytes", layout.MaskEntryStrideBytes <= 0, "MaskEntryStrideBytes must be positive.");
                AddIf(
                    errors,
                    source,
                    fieldPrefix + ".MaskedValue",
                    layout.MaskedValue == layout.UnmaskedValue,
                    "MaskedValue and UnmaskedValue must differ when a mask table is declared.");
            }

            if (!expectedSizeBytes.HasValue || errors.Count > errorCountBefore)
            {
                return;
            }

            var expected = expectedSizeBytes.Value;

            if (!ValidateTableBounds(
                layout.CodeTableOffset,
                layout.EntryCount,
                layout.EntryStrideBytes,
                layout.CodeFieldOffsetBytes,
                layout.CodeWidthBytes,
                expected))
            {
                errors.Add(new ProfileValidationError(
                    source,
                    fieldPrefix + ".CodeTableOffset",
                    "DTC code table extends beyond ExpectedSizeBytes."));
            }

            if (layout.SwitchTableOffset.HasValue &&
                !ValidateTableBounds(
                    layout.SwitchTableOffset.Value,
                    layout.EntryCount,
                    layout.SwitchEntryStrideBytes,
                    0,
                    1,
                    expected))
            {
                errors.Add(new ProfileValidationError(
                    source,
                    fieldPrefix + ".SwitchTableOffset",
                    "DTC switch table extends beyond ExpectedSizeBytes."));
            }

            if (layout.MaskTableOffset.HasValue &&
                !ValidateTableBounds(
                    layout.MaskTableOffset.Value,
                    layout.EntryCount,
                    layout.MaskEntryStrideBytes,
                    0,
                    1,
                    expected))
            {
                errors.Add(new ProfileValidationError(
                    source,
                    fieldPrefix + ".MaskTableOffset",
                    "DTC mask table extends beyond ExpectedSizeBytes."));
            }
        }
    }
}

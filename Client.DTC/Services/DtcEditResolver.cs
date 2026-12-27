using System;
using System.Collections.Generic;
using System.Globalization;
using Client.Domain.Models.DTC;
using Client.Domain.Models.ECU;

namespace Client.DTC.Services
{
    /// <summary>Resolves DTC edit requests against a parsed DTC table into planned byte-level patches.</summary>
    internal static class DtcEditResolver
    {
        internal sealed class PlannedBytePatch
        {
            public long Offset { get; set; }

            public byte NewValue { get; set; }

            public string Reason { get; set; } = string.Empty;
        }

        internal static List<PlannedBytePatch> Resolve(
            DtcTableLayout layout,
            DTCTable table,
            byte[] buffer,
            IReadOnlyList<DtcEditRequest> edits,
            DtcPatchOptions options,
            List<string> errors)
        {
            var planned = new List<PlannedBytePatch>();
            var targetedOffsets = new HashSet<long>();
            for (var i = 0; i < edits.Count; i++)
            {
                ResolveEdit(edits[i], i, layout, table, buffer, options, planned, targetedOffsets, errors);
            }

            return planned;
        }

        private static void ResolveEdit(
            DtcEditRequest request,
            int requestIndex,
            DtcTableLayout layout,
            DTCTable table,
            byte[] buffer,
            DtcPatchOptions options,
            List<PlannedBytePatch> planned,
            HashSet<long> targetedOffsets,
            List<string> errors)
        {
            if (request == null)
            {
                errors.Add("Edit " + requestIndex + " is null.");
                return;
            }

            if (!request.Enabled.HasValue && !request.Masked.HasValue)
            {
                errors.Add("Edit " + requestIndex + " must request an Enabled and/or Masked change.");
                return;
            }

            var entry = SelectEntry(request, requestIndex, layout, table, errors);
            if (entry == null)
            {
                return;
            }

            var entryIndex = ResolveEntryIndex(entry, layout);
            if (!entryIndex.HasValue)
            {
                errors.Add("Edit " + requestIndex + ": could not resolve a physical DTC entry index.");
                return;
            }

            if (options.VerifyOriginalState && request.ExpectedOriginalRawValue != null &&
                !BinaryEndianHelper.BytesEqual(entry.RawValue ?? new byte[0], request.ExpectedOriginalRawValue))
            {
                errors.Add("Edit " + requestIndex + ": original raw value for '" + entry.Code + "' does not match ExpectedOriginalRawValue.");
                return;
            }

            var label = string.IsNullOrEmpty(entry.Code)
                ? "#" + entryIndex.Value.ToString(CultureInfo.InvariantCulture)
                : entry.Code;

            if (request.Enabled.HasValue)
            {
                if (!layout.SwitchTableOffset.HasValue)
                {
                    errors.Add("Edit " + requestIndex + ": profile has no SwitchTableOffset; cannot change Enabled state.");
                    return;
                }

                var switchOffset = SafeTableOffset(
                    layout.SwitchTableOffset.Value,
                    entryIndex.Value,
                    layout.SwitchEntryStrideBytes,
                    "switch",
                    requestIndex,
                    buffer,
                    errors);
                if (switchOffset.HasValue)
                {
                    var current = buffer[switchOffset.Value];
                    if (!IsKnownValueEnumError(options, current, layout.EnabledValue, layout.DisabledValue, "switch", switchOffset.Value, requestIndex, errors))
                    {
                        QueueBytePatch(
                            switchOffset.Value,
                            current,
                            request.Enabled.Value ? layout.EnabledValue : layout.DisabledValue,
                            (request.Enabled.Value ? "Enable DTC " : "Disable DTC ") + label,
                            planned,
                            targetedOffsets,
                            errors);
                    }
                }
            }

            if (request.Masked.HasValue)
            {
                if (!layout.MaskTableOffset.HasValue)
                {
                    errors.Add("Edit " + requestIndex + ": profile has no MaskTableOffset; cannot change Masked state.");
                    return;
                }

                var maskOffset = SafeTableOffset(
                    layout.MaskTableOffset.Value,
                    entryIndex.Value,
                    layout.MaskEntryStrideBytes,
                    "mask",
                    requestIndex,
                    buffer,
                    errors);
                if (maskOffset.HasValue)
                {
                    var current = buffer[maskOffset.Value];
                    if (!IsKnownValueEnumError(options, current, layout.MaskedValue, layout.UnmaskedValue, "mask", maskOffset.Value, requestIndex, errors))
                    {
                        QueueBytePatch(
                            maskOffset.Value,
                            current,
                            request.Masked.Value ? layout.MaskedValue : layout.UnmaskedValue,
                            (request.Masked.Value ? "Mask DTC " : "Unmask DTC ") + label,
                            planned,
                            targetedOffsets,
                            errors);
                    }
                }
            }
        }

        private static DTCItem? SelectEntry(
            DtcEditRequest request,
            int requestIndex,
            DtcTableLayout layout,
            DTCTable table,
            List<string> errors)
        {
            var code = (request.Code ?? string.Empty).Trim();
            if (request.EntryIndex.HasValue)
            {
                if (request.EntryIndex.Value < 0)
                {
                    errors.Add("Edit " + requestIndex + ": EntryIndex must be non-negative.");
                    return null;
                }

                DTCItem? entry = null;
                for (var i = 0; i < table.Items.Count; i++)
                {
                    if (ResolveEntryIndex(table.Items[i], layout) == request.EntryIndex.Value)
                    {
                        entry = table.Items[i];
                        break;
                    }
                }

                if (entry == null)
                {
                    errors.Add("Edit " + requestIndex + ": entry index " + request.EntryIndex.Value + " was not found in the DTC table.");
                    return null;
                }

                if (code.Length > 0 && !string.Equals(code, (entry.Code ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    errors.Add(
                        "Edit " + requestIndex + ": entry index " + request.EntryIndex.Value +
                        " has code '" + entry.Code + "' but request specifies code '" + code + "'.");
                    return null;
                }

                return entry;
            }

            if (code.Length == 0)
            {
                errors.Add("Edit " + requestIndex + " must specify Code or EntryIndex.");
                return null;
            }

            var matches = new List<DTCItem>();
            for (var i = 0; i < table.Items.Count; i++)
            {
                if (string.Equals((table.Items[i].Code ?? string.Empty).Trim(), code, StringComparison.OrdinalIgnoreCase))
                {
                    matches.Add(table.Items[i]);
                }
            }

            if (matches.Count == 0)
            {
                errors.Add("Edit " + requestIndex + ": DTC code '" + code + "' was not found in the DTC table.");
                return null;
            }

            if (matches.Count > 1)
            {
                errors.Add(
                    "Edit " + requestIndex + ": DTC code '" + code + "' matches " + matches.Count +
                    " entries; specify EntryIndex to disambiguate.");
                return null;
            }

            return matches[0];
        }

        private static long? SafeTableOffset(
            long tableOffset,
            int entryIndex,
            int strideBytes,
            string tableName,
            int requestIndex,
            byte[] buffer,
            List<string> errors)
        {
            long offset;
            try
            {
                offset = BinaryEndianHelper.ComputeTableOffset(tableOffset, entryIndex, strideBytes, 0, tableName);
            }
            catch (System.IO.InvalidDataException ex)
            {
                errors.Add("Edit " + requestIndex + ": " + ex.Message);
                return null;
            }

            if (offset < 0 || offset >= buffer.LongLength)
            {
                errors.Add(
                    "Edit " + requestIndex + ": " + tableName + " table offset " + offset +
                    " is outside binary length " + buffer.LongLength + ".");
                return null;
            }

            return offset;
        }

        private static bool IsKnownValueEnumError(
            DtcPatchOptions options,
            byte current,
            byte first,
            byte second,
            string tableName,
            long offset,
            int requestIndex,
            List<string> errors)
        {
            if (!options.RequireKnownSwitchMaskValues || current == first || current == second)
            {
                return false;
            }

            errors.Add(
                "Edit " + requestIndex + ": " + tableName + " byte 0x" +
                current.ToString("X2", CultureInfo.InvariantCulture) + " at offset " + offset +
                " is not a known value (expected 0x" + first.ToString("X2", CultureInfo.InvariantCulture) +
                " or 0x" + second.ToString("X2", CultureInfo.InvariantCulture) + ").");
            return true;
        }

        private static void QueueBytePatch(
            long offset,
            byte current,
            byte target,
            string reason,
            List<PlannedBytePatch> planned,
            HashSet<long> targetedOffsets,
            List<string> errors)
        {
            if (!targetedOffsets.Add(offset))
            {
                errors.Add("Conflicting edits target the same byte offset " + offset + ".");
                return;
            }

            if (current == target)
            {
                return;
            }

            planned.Add(new PlannedBytePatch { Offset = offset, NewValue = target, Reason = reason });
        }

        private static int? ResolveEntryIndex(DTCItem item, DtcTableLayout layout)
        {
            if (item == null || !item.Offset.HasValue || layout.EntryStrideBytes <= 0)
            {
                return null;
            }

            try
            {
                var baseOffset = checked(layout.CodeTableOffset + layout.CodeFieldOffsetBytes);
                var delta = checked(item.Offset.Value - baseOffset);
                if (delta < 0 || (delta % layout.EntryStrideBytes) != 0)
                {
                    return null;
                }

                var index = delta / layout.EntryStrideBytes;
                return index > int.MaxValue ? (int?)null : (int)index;
            }
            catch (OverflowException)
            {
                return null;
            }
        }
    }
}

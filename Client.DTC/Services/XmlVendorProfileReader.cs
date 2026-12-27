using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using System.Xml.Linq;
using Client.Domain.Models.ECU;
using Client.Domain.Services;
using static Client.DTC.Services.XmlProfileValueParser;

namespace Client.DTC.Services
{
    /// <summary>
    /// Strict, XXE-safe XML reader for caller-supplied ECU vendor profiles.
    /// No OEM profile data is embedded; only document parsing logic lives here.
    /// </summary>
    public class XmlVendorProfileReader : IEcuProfileFormatReader
    {
        private const int DefaultScanLength = 4096;

        public IReadOnlyList<EcuVendorProfile> Read(Stream stream, string source)
        {
            if (stream == null)
            {
                throw new ArgumentNullException(nameof(stream));
            }

            if (!stream.CanRead)
            {
                throw new ArgumentException("Stream must be readable.", nameof(stream));
            }

            var label = string.IsNullOrWhiteSpace(source) ? "profile" : source;
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                IgnoreComments = true,
                IgnoreWhitespace = true,
                MaxCharactersFromEntities = 1024,
                MaxCharactersInDocument = 8 * 1024 * 1024,
                CheckCharacters = true
            };

            XDocument document;
            using (var reader = XmlReader.Create(stream, settings))
            {
                document = XDocument.Load(reader, LoadOptions.SetLineInfo);
            }

            var root = document.Root;
            if (root == null)
            {
                throw new FormatException(label + ": XML document has no root element.");
            }

            var profiles = new List<EcuVendorProfile>();
            if (root.Name.LocalName == "EcuProfiles")
            {
                var rootSchema = 1;
                var schemaText = GetOptionalAttribute(root, "schemaVersion");
                if (schemaText != null)
                {
                    rootSchema = ParseInt(schemaText, label, "EcuProfiles/@schemaVersion");
                }

                RejectUnknownAttributes(root, label, "EcuProfiles", "schemaVersion");
                RejectUnexpectedText(root, label, "EcuProfiles");
                foreach (var child in root.Elements())
                {
                    if (child.Name.LocalName != "EcuVendorProfile")
                    {
                        throw new FormatException(label + ": unexpected element <" + child.Name.LocalName + "> inside <EcuProfiles>.");
                    }

                    profiles.Add(ReadProfile(child, rootSchema, label));
                }

                if (profiles.Count == 0)
                {
                    throw new FormatException(label + ": <EcuProfiles> must contain at least one <EcuVendorProfile>.");
                }
            }
            else if (root.Name.LocalName == "EcuVendorProfile")
            {
                profiles.Add(ReadProfile(root, 1, label));
            }
            else
            {
                throw new FormatException(label + ": unexpected root element <" + root.Name.LocalName + ">.");
            }

            return profiles;
        }

        private static EcuVendorProfile ReadProfile(XElement element, int defaultSchemaVersion, string source)
        {
            RejectUnknownAttributes(element, source, "EcuVendorProfile", "profileId", "vendor", "family", "format", "schemaVersion", "expectedSizeBytes");
            RejectUnexpectedText(element, source, "EcuVendorProfile");

            var profile = new EcuVendorProfile
            {
                ProfileId = GetOptionalAttribute(element, "profileId") ?? string.Empty,
                Vendor = GetOptionalAttribute(element, "vendor") ?? string.Empty,
                Family = GetOptionalAttribute(element, "family") ?? string.Empty,
                Format = GetOptionalAttribute(element, "format") ?? "Unknown",
                SchemaVersion = defaultSchemaVersion
            };

            var schemaText = GetOptionalAttribute(element, "schemaVersion");
            if (schemaText != null)
            {
                profile.SchemaVersion = ParseInt(schemaText, source, "EcuVendorProfile/@schemaVersion");
            }

            var sizeText = GetOptionalAttribute(element, "expectedSizeBytes");
            if (sizeText != null)
            {
                profile.ExpectedSizeBytes = ParseLong(sizeText, source, "EcuVendorProfile/@expectedSizeBytes");
            }

            foreach (var child in element.Elements())
            {
                switch (child.Name.LocalName)
                {
                    case "SignatureRules":
                        ReadSignatureRules(child, profile, source);
                        break;
                    case "HardwareIdOffset":
                        profile.HardwareIdOffset = ReadOffsetRange(child, source, "HardwareIdOffset");
                        break;
                    case "SoftwareIdOffset":
                        profile.SoftwareIdOffset = ReadOffsetRange(child, source, "SoftwareIdOffset");
                        break;
                    case "DtcTable":
                        profile.DtcTable = ReadDtcTable(child, source);
                        break;
                    case "ChecksumRegions":
                        ReadChecksumRegions(child, profile, source);
                        break;
                    default:
                        throw new FormatException(source + ": unknown element <" + child.Name.LocalName + "> inside <EcuVendorProfile>.");
                }
            }

            return profile;
        }

        private static void ReadSignatureRules(XElement container, EcuVendorProfile profile, string source)
        {
            RejectUnknownAttributes(container, source, "SignatureRules");
            RejectUnexpectedText(container, source, "SignatureRules");
            foreach (var element in container.Elements())
            {
                if (element.Name.LocalName != "SignatureRule")
                {
                    throw new FormatException(source + ": unknown element <" + element.Name.LocalName + "> inside <SignatureRules>.");
                }

                RejectUnknownAttributes(element, source, "SignatureRule", "exactOffset", "scanStart", "scanLength");
                var rule = new EcuSignatureRule { ScanStart = 0, ScanLength = DefaultScanLength };
                var exact = GetOptionalAttribute(element, "exactOffset");
                if (exact != null)
                {
                    rule.ExactOffset = ParseLong(exact, source, "SignatureRule/@exactOffset");
                }

                var scanStart = GetOptionalAttribute(element, "scanStart");
                if (scanStart != null)
                {
                    rule.ScanStart = ParseLong(scanStart, source, "SignatureRule/@scanStart");
                }

                var scanLength = GetOptionalAttribute(element, "scanLength");
                if (scanLength != null)
                {
                    rule.ScanLength = ParseInt(scanLength, source, "SignatureRule/@scanLength");
                }

                var hasPattern = false;
                foreach (var child in element.Elements())
                {
                    if (child.Name.LocalName == "Pattern")
                    {
                        RejectUnknownAttributes(child, source, "Pattern");
                        rule.Pattern = ParseHexBytes(child.Value, source, "Pattern");
                        hasPattern = true;
                    }
                    else if (child.Name.LocalName == "Mask")
                    {
                        RejectUnknownAttributes(child, source, "Mask");
                        var maskText = child.Value;
                        rule.Mask = string.IsNullOrWhiteSpace(maskText)
                            ? new byte[0]
                            : ParseHexBytes(maskText, source, "Mask");
                    }
                    else
                    {
                        throw new FormatException(source + ": unknown element <" + child.Name.LocalName + "> inside <SignatureRule>.");
                    }
                }

                if (!hasPattern)
                {
                    throw new FormatException(source + ": <SignatureRule> requires a <Pattern> child element.");
                }

                profile.SignatureRules.Add(rule);
            }
        }

        private static EcuOffsetRange ReadOffsetRange(XElement element, string source, string elementName)
        {
            RejectUnknownAttributes(element, source, elementName, "offset", "length");
            RejectUnexpectedText(element, source, elementName);
            var offsetText = GetOptionalAttribute(element, "offset");
            var lengthText = GetOptionalAttribute(element, "length");
            if (offsetText == null || lengthText == null)
            {
                throw new FormatException(source + ": <" + elementName + "> requires 'offset' and 'length' attributes.");
            }

            return new EcuOffsetRange
            {
                Offset = ParseLong(offsetText, source, elementName + "/@offset"),
                Length = ParseInt(lengthText, source, elementName + "/@length")
            };
        }

        private static DtcTableLayout ReadDtcTable(XElement element, string source)
        {
            RejectUnknownAttributes(
                element,
                source,
                "DtcTable",
                "codeTableOffset",
                "entryStrideBytes",
                "codeFieldOffsetBytes",
                "codeWidthBytes",
                "entryCount",
                "maxEntries",
                "endianness",
                "encoding",
                "switchTableOffset",
                "switchEntryStrideBytes",
                "enabledValue",
                "disabledValue",
                "maskTableOffset",
                "maskEntryStrideBytes",
                "maskedValue",
                "unmaskedValue");
            RejectUnexpectedText(element, source, "DtcTable");

            var codeOffset = GetOptionalAttribute(element, "codeTableOffset");
            if (codeOffset == null)
            {
                throw new FormatException(source + ": <DtcTable> requires a 'codeTableOffset' attribute.");
            }

            var layout = new DtcTableLayout
            {
                CodeTableOffset = ParseLong(codeOffset, source, "DtcTable/@codeTableOffset")
            };

            ApplyIntAttribute(element, "entryStrideBytes", source, "DtcTable", value => layout.EntryStrideBytes = value);
            ApplyIntAttribute(element, "codeFieldOffsetBytes", source, "DtcTable", value => layout.CodeFieldOffsetBytes = value);
            ApplyIntAttribute(element, "codeWidthBytes", source, "DtcTable", value => layout.CodeWidthBytes = value);
            ApplyIntAttribute(element, "maxEntries", source, "DtcTable", value => layout.MaxEntries = value);

            var entryCount = GetOptionalAttribute(element, "entryCount");
            if (entryCount != null)
            {
                layout.EntryCount = ParseInt(entryCount, source, "DtcTable/@entryCount");
            }

            var endianness = GetOptionalAttribute(element, "endianness");
            if (endianness != null)
            {
                layout.Endianness = ParseEnum<EcuEndianness>(endianness, source, "DtcTable/@endianness");
            }

            var encoding = GetOptionalAttribute(element, "encoding");
            if (encoding != null)
            {
                layout.Encoding = ParseEnum<DtcEncoding>(encoding, source, "DtcTable/@encoding");
            }

            var switchOffset = GetOptionalAttribute(element, "switchTableOffset");
            if (switchOffset != null)
            {
                layout.SwitchTableOffset = ParseLong(switchOffset, source, "DtcTable/@switchTableOffset");
            }

            ApplyIntAttribute(element, "switchEntryStrideBytes", source, "DtcTable", value => layout.SwitchEntryStrideBytes = value);
            ApplyByteAttribute(element, "enabledValue", source, "DtcTable", value => layout.EnabledValue = value);
            ApplyByteAttribute(element, "disabledValue", source, "DtcTable", value => layout.DisabledValue = value);

            var maskOffset = GetOptionalAttribute(element, "maskTableOffset");
            if (maskOffset != null)
            {
                layout.MaskTableOffset = ParseLong(maskOffset, source, "DtcTable/@maskTableOffset");
            }

            ApplyIntAttribute(element, "maskEntryStrideBytes", source, "DtcTable", value => layout.MaskEntryStrideBytes = value);
            ApplyByteAttribute(element, "maskedValue", source, "DtcTable", value => layout.MaskedValue = value);
            ApplyByteAttribute(element, "unmaskedValue", source, "DtcTable", value => layout.UnmaskedValue = value);

            foreach (var child in element.Elements())
            {
                if (child.Name.LocalName != "SentinelValues")
                {
                    throw new FormatException(source + ": unknown element <" + child.Name.LocalName + "> inside <DtcTable>.");
                }

                RejectUnknownAttributes(child, source, "SentinelValues");
                RejectUnexpectedText(child, source, "SentinelValues");
                var sentinels = new List<ushort>();
                foreach (var sentinel in child.Elements())
                {
                    if (sentinel.Name.LocalName != "Sentinel")
                    {
                        throw new FormatException(source + ": unknown element <" + sentinel.Name.LocalName + "> inside <SentinelValues>.");
                    }

                    RejectUnknownAttributes(sentinel, source, "Sentinel", "value");
                    var valueText = GetOptionalAttribute(sentinel, "value") ?? sentinel.Value;
                    sentinels.Add(ParseUShort(valueText, source, "Sentinel"));
                }

                layout.SentinelValues = sentinels.ToArray();
            }

            return layout;
        }

        private static void ReadChecksumRegions(XElement container, EcuVendorProfile profile, string source)
        {
            RejectUnknownAttributes(container, source, "ChecksumRegions");
            RejectUnexpectedText(container, source, "ChecksumRegions");
            foreach (var element in container.Elements())
            {
                if (element.Name.LocalName != "ChecksumRegion")
                {
                    throw new FormatException(source + ": unknown element <" + element.Name.LocalName + "> inside <ChecksumRegions>.");
                }

                RejectUnknownAttributes(
                    element,
                    source,
                    "ChecksumRegion",
                    "regionId",
                    "startOffset",
                    "length",
                    "checksumOffset",
                    "widthBytes",
                    "algorithm",
                    "endianness",
                    "wordMode",
                    "initialValue",
                    "polynomial",
                    "finalXor",
                    "reflectInput",
                    "reflectOutput",
                    "finalTransform",
                    "excludeChecksumField",
                    "order");
                RejectUnexpectedText(element, source, "ChecksumRegion");

                var regionId = GetOptionalAttribute(element, "regionId");
                var startText = GetOptionalAttribute(element, "startOffset");
                var lengthText = GetOptionalAttribute(element, "length");
                var checksumText = GetOptionalAttribute(element, "checksumOffset");
                var algorithmText = GetOptionalAttribute(element, "algorithm");
                if (regionId == null || startText == null || lengthText == null || checksumText == null || algorithmText == null)
                {
                    throw new FormatException(
                        source + ": <ChecksumRegion> requires 'regionId', 'startOffset', 'length', 'checksumOffset' and 'algorithm' attributes.");
                }

                var region = new EcuChecksumRegion
                {
                    RegionId = regionId,
                    StartOffset = ParseLong(startText, source, "ChecksumRegion/@startOffset"),
                    Length = ParseLong(lengthText, source, "ChecksumRegion/@length"),
                    ChecksumOffset = ParseLong(checksumText, source, "ChecksumRegion/@checksumOffset"),
                    Algorithm = ParseEnum<ChecksumAlgorithm>(algorithmText, source, "ChecksumRegion/@algorithm")
                };

                var widthText = GetOptionalAttribute(element, "widthBytes");
                if (widthText != null)
                {
                    region.WidthBytes = ParseInt(widthText, source, "ChecksumRegion/@widthBytes");
                }
                else
                {
                    var width = EcuVendorProfileValidator.GetAlgorithmWidth(region.Algorithm);
                    region.WidthBytes = width > 0 ? width : 1;
                }

                var endianness = GetOptionalAttribute(element, "endianness");
                if (endianness != null)
                {
                    region.Endianness = ParseEnum<EcuEndianness>(endianness, source, "ChecksumRegion/@endianness");
                }

                var wordMode = GetOptionalAttribute(element, "wordMode");
                if (wordMode != null)
                {
                    region.WordMode = ParseEnum<ChecksumWordMode>(wordMode, source, "ChecksumRegion/@wordMode");
                }

                ApplyULongAttribute(element, "initialValue", source, "ChecksumRegion", value => region.InitialValue = value);
                ApplyULongAttribute(element, "polynomial", source, "ChecksumRegion", value => region.Polynomial = value);
                ApplyULongAttribute(element, "finalXor", source, "ChecksumRegion", value => region.FinalXor = value);
                ApplyBoolAttribute(element, "reflectInput", source, "ChecksumRegion", value => region.ReflectInput = value);
                ApplyBoolAttribute(element, "reflectOutput", source, "ChecksumRegion", value => region.ReflectOutput = value);

                var transform = GetOptionalAttribute(element, "finalTransform");
                if (transform != null)
                {
                    region.FinalTransform = ParseEnum<ChecksumFinalTransform>(transform, source, "ChecksumRegion/@finalTransform");
                }

                ApplyBoolAttribute(element, "excludeChecksumField", source, "ChecksumRegion", value => region.ExcludeChecksumField = value);

                var order = GetOptionalAttribute(element, "order");
                if (order != null)
                {
                    region.Order = ParseInt(order, source, "ChecksumRegion/@order");
                }

                profile.ChecksumRegions.Add(region);
            }
        }
    }
}

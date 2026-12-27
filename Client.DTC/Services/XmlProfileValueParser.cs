using System;
using System.Globalization;
using System.Xml.Linq;

namespace Client.DTC.Services
{
    /// <summary>Strict XML attribute/text/value parsing helpers shared by the vendor profile reader.</summary>
    internal static class XmlProfileValueParser
    {
        internal static string? GetOptionalAttribute(XElement element, string name)
        {
            var attribute = element.Attribute(name);
            return attribute == null ? null : attribute.Value;
        }

        internal static void RejectUnknownAttributes(XElement element, string source, string elementName, params string[] allowed)
        {
            foreach (var attribute in element.Attributes())
            {
                if (attribute.IsNamespaceDeclaration)
                {
                    continue;
                }

                var allowedFound = false;
                for (var i = 0; i < allowed.Length; i++)
                {
                    if (string.Equals(allowed[i], attribute.Name.LocalName, StringComparison.Ordinal))
                    {
                        allowedFound = true;
                        break;
                    }
                }

                if (!allowedFound)
                {
                    throw new FormatException(source + ": unknown attribute '" + attribute.Name.LocalName + "' on <" + elementName + ">.");
                }
            }
        }

        internal static void RejectUnexpectedText(XElement element, string source, string elementName)
        {
            foreach (var node in element.Nodes())
            {
                var text = node as XText;
                if (text != null && !string.IsNullOrWhiteSpace(text.Value))
                {
                    throw new FormatException(source + ": unexpected text inside <" + elementName + ">.");
                }
            }
        }

        internal static void ApplyIntAttribute(XElement element, string name, string source, string owner, Action<int> apply)
        {
            var text = GetOptionalAttribute(element, name);
            if (text != null)
            {
                apply(ParseInt(text, source, owner + "/@" + name));
            }
        }

        internal static void ApplyByteAttribute(XElement element, string name, string source, string owner, Action<byte> apply)
        {
            var text = GetOptionalAttribute(element, name);
            if (text != null)
            {
                apply(ParseByte(text, source, owner + "/@" + name));
            }
        }

        internal static void ApplyULongAttribute(XElement element, string name, string source, string owner, Action<ulong> apply)
        {
            var text = GetOptionalAttribute(element, name);
            if (text != null)
            {
                apply(ParseULong(text, source, owner + "/@" + name));
            }
        }

        internal static void ApplyBoolAttribute(XElement element, string name, string source, string owner, Action<bool> apply)
        {
            var text = GetOptionalAttribute(element, name);
            if (text != null)
            {
                apply(ParseBool(text, source, owner + "/@" + name));
            }
        }

        internal static byte[] ParseHexBytes(string text, string source, string context)
        {
            byte[] parsed;
            if (!BinaryEndianHelper.TryParseHexBytes(text, out parsed))
            {
                throw new FormatException(source + ": invalid hexadecimal byte sequence for " + context + ".");
            }

            return parsed;
        }

        internal static int ParseInt(string text, string source, string context)
        {
            var value = ParseLong(text, source, context);
            if (value < int.MinValue || value > int.MaxValue)
            {
                throw new FormatException(source + ": value for " + context + " is out of 32-bit range.");
            }

            return (int)value;
        }

        internal static long ParseLong(string text, string source, string context)
        {
            var trimmed = text == null ? string.Empty : text.Trim();
            if (trimmed.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                ulong hex;
                if (!ulong.TryParse(trimmed.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out hex) ||
                    hex > (ulong)long.MaxValue)
                {
                    throw new FormatException(source + ": invalid hexadecimal value '" + text + "' for " + context + ".");
                }

                return (long)hex;
            }

            long parsed;
            if (!long.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
            {
                throw new FormatException(source + ": invalid integer value '" + text + "' for " + context + ".");
            }

            return parsed;
        }

        internal static ulong ParseULong(string text, string source, string context)
        {
            var trimmed = text == null ? string.Empty : text.Trim();
            if (trimmed.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                ulong hex;
                if (!ulong.TryParse(trimmed.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out hex))
                {
                    throw new FormatException(source + ": invalid hexadecimal value '" + text + "' for " + context + ".");
                }

                return hex;
            }

            ulong parsed;
            if (!ulong.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
            {
                throw new FormatException(source + ": invalid unsigned integer value '" + text + "' for " + context + ".");
            }

            return parsed;
        }

        internal static byte ParseByte(string text, string source, string context)
        {
            var value = ParseLong(text, source, context);
            if (value < 0 || value > 255)
            {
                throw new FormatException(source + ": value for " + context + " must be between 0 and 255.");
            }

            return (byte)value;
        }

        internal static ushort ParseUShort(string text, string source, string context)
        {
            var value = ParseLong(text, source, context);
            if (value < 0 || value > 0xFFFF)
            {
                throw new FormatException(source + ": value for " + context + " must be between 0 and 65535.");
            }

            return (ushort)value;
        }

        internal static bool ParseBool(string text, string source, string context)
        {
            var trimmed = text == null ? string.Empty : text.Trim();
            if (string.Equals(trimmed, "true", StringComparison.OrdinalIgnoreCase) || trimmed == "1")
            {
                return true;
            }

            if (string.Equals(trimmed, "false", StringComparison.OrdinalIgnoreCase) || trimmed == "0")
            {
                return false;
            }

            throw new FormatException(source + ": invalid boolean value '" + text + "' for " + context + ".");
        }

        internal static T ParseEnum<T>(string text, string source, string context) where T : struct
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                throw new FormatException(source + ": missing value for " + context + ".");
            }

            var trimmed = text.Trim();
            var names = Enum.GetNames(typeof(T));
            for (var i = 0; i < names.Length; i++)
            {
                if (string.Equals(names[i], trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    return (T)Enum.Parse(typeof(T), names[i]);
                }
            }

            throw new FormatException(source + ": invalid " + typeof(T).Name + " value '" + text + "' for " + context + ".");
        }
    }
}

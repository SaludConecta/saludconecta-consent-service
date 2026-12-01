using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SaludConecta.Consent.Application.Integrity;

/// <summary>
/// JSON Canonicalization Scheme (RFC 8785): object members sorted by UTF-16 code units, no whitespace and the
/// minimal ECMAScript string escaping. Evidence content only uses strings, integers, booleans, null, arrays and
/// objects, so non-integer numbers are rejected instead of approximating the ECMAScript number formatting.
/// </summary>
public static class CanonicalJson
{
    public static string Serialize(JsonNode? node)
    {
        var builder = new StringBuilder();
        Write(builder, node);
        return builder.ToString();
    }

    public static byte[] SerializeToUtf8(JsonNode? node) => Encoding.UTF8.GetBytes(Serialize(node));

    private static void Write(StringBuilder builder, JsonNode? node)
    {
        switch (node)
        {
            case null:
                builder.Append("null");
                break;
            case JsonObject jsonObject:
                builder.Append('{');
                var first = true;
                foreach (var (key, value) in jsonObject.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                {
                    if (!first)
                    {
                        builder.Append(',');
                    }

                    first = false;
                    WriteString(builder, key);
                    builder.Append(':');
                    Write(builder, value);
                }

                builder.Append('}');
                break;
            case JsonArray jsonArray:
                builder.Append('[');
                for (var i = 0; i < jsonArray.Count; i++)
                {
                    if (i > 0)
                    {
                        builder.Append(',');
                    }

                    Write(builder, jsonArray[i]);
                }

                builder.Append(']');
                break;
            case JsonValue jsonValue:
                WriteValue(builder, jsonValue);
                break;
            default:
                throw new NotSupportedException($"Unsupported JSON node {node.GetType().Name}.");
        }
    }

    private static void WriteValue(StringBuilder builder, JsonValue value)
    {
        switch (value.GetValueKind())
        {
            case JsonValueKind.String:
                WriteString(builder, value.GetValue<string>());
                break;
            case JsonValueKind.True:
                builder.Append("true");
                break;
            case JsonValueKind.False:
                builder.Append("false");
                break;
            case JsonValueKind.Null:
                builder.Append("null");
                break;
            case JsonValueKind.Number:
                builder.Append(FormatInteger(value));
                break;
            default:
                throw new NotSupportedException($"Unsupported JSON value kind {value.GetValueKind()}.");
        }
    }

    private static string FormatInteger(JsonValue value)
    {
        if (value.TryGetValue<long>(out var integer) || (value.TryGetValue<JsonElement>(out var element) && element.TryGetInt64(out integer)))
        {
            const long maxSafeInteger = 9_007_199_254_740_991; // 2^53 - 1, exact in an ECMAScript number
            if (integer is > maxSafeInteger or < -maxSafeInteger)
            {
                throw new NotSupportedException("Integers outside ±(2^53 - 1) are not supported in canonical content.");
            }

            return integer.ToString(CultureInfo.InvariantCulture);
        }

        if (value.TryGetValue<int>(out var small))
        {
            return small.ToString(CultureInfo.InvariantCulture);
        }

        throw new NotSupportedException("Only integer numbers are supported in canonical content.");
    }

    private static void WriteString(StringBuilder builder, string value)
    {
        builder.Append('"');
        for (var i = 0; i < value.Length; i++)
        {
            var character = value[i];
            switch (character)
            {
                case '"':
                    builder.Append("\\\"");
                    break;
                case '\\':
                    builder.Append("\\\\");
                    break;
                case '\b':
                    builder.Append("\\b");
                    break;
                case '\f':
                    builder.Append("\\f");
                    break;
                case '\n':
                    builder.Append("\\n");
                    break;
                case '\r':
                    builder.Append("\\r");
                    break;
                case '\t':
                    builder.Append("\\t");
                    break;
                default:
                    if (character < 0x20)
                    {
                        builder.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else if (char.IsSurrogate(character))
                    {
                        if (!char.IsHighSurrogate(character) || i + 1 >= value.Length || !char.IsLowSurrogate(value[i + 1]))
                        {
                            throw new NotSupportedException("Strings with lone surrogates cannot be canonicalized.");
                        }

                        builder.Append(character).Append(value[++i]);
                    }
                    else
                    {
                        builder.Append(character);
                    }

                    break;
            }
        }

        builder.Append('"');
    }
}

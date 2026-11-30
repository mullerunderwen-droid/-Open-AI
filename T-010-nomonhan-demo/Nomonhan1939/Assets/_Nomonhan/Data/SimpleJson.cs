using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Nomonhan.Data
{
    /// <summary>
    /// Pure C# minimal recursive-descent JSON parser with zero external/Unity dependencies.
    /// Returns nested Dictionary<string, object>, List<object>, string, double, long, bool, or null.
    /// </summary>
    public static class SimpleJson
    {
        public static object Parse(string json)
        {
            if (string.IsNullOrEmpty(json))
                return null;

            int index = 0;
            SkipWhitespace(json, ref index);
            object result = ParseValue(json, ref index);
            SkipWhitespace(json, ref index);
            return result;
        }

        public static Dictionary<string, object> ParseObject(string json)
        {
            return Parse(json) as Dictionary<string, object>;
        }

        public static List<object> ParseArray(string json)
        {
            return Parse(json) as List<object>;
        }

        private static object ParseValue(string json, ref int index)
        {
            SkipWhitespace(json, ref index);
            if (index >= json.Length)
                return null;

            char c = json[index];
            if (c == '{')
                return ParseObjectInternal(json, ref index);
            if (c == '[')
                return ParseArrayInternal(json, ref index);
            if (c == '"')
                return ParseString(json, ref index);
            if (c == 't' || c == 'f')
                return ParseBool(json, ref index);
            if (c == 'n')
                return ParseNull(json, ref index);
            if (c == '-' || (c >= '0' && c <= '9'))
                return ParseNumber(json, ref index);

            throw new FormatException(string.Format("Unexpected character '{0}' at index {1}", c, index));
        }

        private static Dictionary<string, object> ParseObjectInternal(string json, ref int index)
        {
            var dict = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            index++; // skip '{'

            while (index < json.Length)
            {
                SkipWhitespace(json, ref index);
                if (index >= json.Length)
                    throw new FormatException("Unterminated object at end of input");

                if (json[index] == '}')
                {
                    index++;
                    return dict;
                }

                if (json[index] == ',')
                {
                    index++;
                    continue;
                }

                string key = ParseString(json, ref index);
                SkipWhitespace(json, ref index);

                if (index >= json.Length || json[index] != ':')
                    throw new FormatException(string.Format("Expected ':' after key '{0}' at index {1}", key, index));

                index++; // skip ':'
                object value = ParseValue(json, ref index);
                dict[key] = value;

                SkipWhitespace(json, ref index);
                if (index < json.Length && json[index] == ',')
                {
                    index++;
                }
                else if (index < json.Length && json[index] == '}')
                {
                    index++;
                    return dict;
                }
            }

            throw new FormatException("Unterminated object");
        }

        private static List<object> ParseArrayInternal(string json, ref int index)
        {
            var list = new List<object>();
            index++; // skip '['

            while (index < json.Length)
            {
                SkipWhitespace(json, ref index);
                if (index >= json.Length)
                    throw new FormatException("Unterminated array at end of input");

                if (json[index] == ']')
                {
                    index++;
                    return list;
                }

                if (json[index] == ',')
                {
                    index++;
                    continue;
                }

                object item = ParseValue(json, ref index);
                list.Add(item);

                SkipWhitespace(json, ref index);
                if (index < json.Length && json[index] == ',')
                {
                    index++;
                }
                else if (index < json.Length && json[index] == ']')
                {
                    index++;
                    return list;
                }
            }

            throw new FormatException("Unterminated array");
        }

        private static string ParseString(string json, ref int index)
        {
            if (json[index] != '"')
                throw new FormatException(string.Format("Expected '\"' at index {0}", index));

            index++; // skip opening '"'
            var sb = new StringBuilder();

            while (index < json.Length)
            {
                char c = json[index++];
                if (c == '"')
                    return sb.ToString();

                if (c == '\\')
                {
                    if (index >= json.Length)
                        throw new FormatException("Unterminated string escape sequence");

                    char esc = json[index++];
                    switch (esc)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (index + 4 > json.Length)
                                throw new FormatException("Invalid unicode escape");
                            string hex = json.Substring(index, 4);
                            index += 4;
                            sb.Append((char)int.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            break;
                        default:
                            sb.Append(esc);
                            break;
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }

            throw new FormatException("Unterminated string");
        }

        private static object ParseNumber(string json, ref int index)
        {
            int start = index;
            bool isFloating = false;

            if (json[index] == '-')
                index++;

            while (index < json.Length && (char.IsDigit(json[index]) || json[index] == '.' || json[index] == 'e' || json[index] == 'E' || json[index] == '+' || json[index] == '-'))
            {
                if (json[index] == '.' || json[index] == 'e' || json[index] == 'E')
                    isFloating = true;
                index++;
            }

            string numStr = json.Substring(start, index - start);
            if (isFloating)
            {
                if (double.TryParse(numStr, NumberStyles.Float, CultureInfo.InvariantCulture, out double dVal))
                    return dVal;
            }
            else
            {
                if (long.TryParse(numStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out long lVal))
                    return lVal;
            }

            return double.Parse(numStr, CultureInfo.InvariantCulture);
        }

        private static bool ParseBool(string json, ref int index)
        {
            if (json.Length >= index + 4 && json.Substring(index, 4) == "true")
            {
                index += 4;
                return true;
            }
            if (json.Length >= index + 5 && json.Substring(index, 5) == "false")
            {
                index += 5;
                return false;
            }
            throw new FormatException(string.Format("Invalid boolean at index {0}", index));
        }

        private static object ParseNull(string json, ref int index)
        {
            if (json.Length >= index + 4 && json.Substring(index, 4) == "null")
            {
                index += 4;
                return null;
            }
            throw new FormatException(string.Format("Invalid null literal at index {0}", index));
        }

        private static void SkipWhitespace(string json, ref int index)
        {
            while (index < json.Length && char.IsWhiteSpace(json[index]))
            {
                index++;
            }
        }

        // Helper getters for extracting strongly-typed values from parsed objects
        public static string GetString(IDictionary<string, object> dict, string key, string fallback = "")
        {
            if (dict != null && dict.TryGetValue(key, out object val) && val != null)
                return Convert.ToString(val, CultureInfo.InvariantCulture);
            return fallback;
        }

        public static float GetFloat(IDictionary<string, object> dict, string key, float fallback = 0f)
        {
            if (dict != null && dict.TryGetValue(key, out object val) && val != null)
            {
                if (val is double d) return (float)d;
                if (val is float f) return f;
                if (val is long l) return (float)l;
                if (val is int i) return (float)i;
                if (float.TryParse(Convert.ToString(val, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed))
                    return parsed;
            }
            return fallback;
        }

        public static int GetInt(IDictionary<string, object> dict, string key, int fallback = 0)
        {
            if (dict != null && dict.TryGetValue(key, out object val) && val != null)
            {
                if (val is long l) return (int)l;
                if (val is int i) return i;
                if (val is double d) return (int)d;
                if (int.TryParse(Convert.ToString(val, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
                    return parsed;
            }
            return fallback;
        }

        public static bool GetBool(IDictionary<string, object> dict, string key, bool fallback = false)
        {
            if (dict != null && dict.TryGetValue(key, out object val) && val != null)
            {
                if (val is bool b) return b;
                if (bool.TryParse(Convert.ToString(val, CultureInfo.InvariantCulture), out bool parsed))
                    return parsed;
            }
            return fallback;
        }

        public static List<string> GetStringList(IDictionary<string, object> dict, string key)
        {
            var list = new List<string>();
            if (dict != null && dict.TryGetValue(key, out object val) && val is IList rawList)
            {
                foreach (object item in rawList)
                {
                    if (item != null)
                        list.Add(Convert.ToString(item, CultureInfo.InvariantCulture));
                }
            }
            return list;
        }
    }
}

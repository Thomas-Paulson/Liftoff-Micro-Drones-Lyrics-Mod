using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// Small JSON reader/writer for the emphasis files. It keeps the shared core free of
    /// extra packages so the plugin, the desktop app and the offline tests all read the
    /// same text without a new dependency.
    /// </summary>
    public static class SimpleJson
    {
        public static bool TryParse(string text, out object value, out string error)
        {
            value = null;
            error = string.Empty;
            if (text == null)
            {
                error = "empty JSON";
                return false;
            }

            var reader = new Reader(text);
            try
            {
                reader.SkipSpace();
                value = reader.ReadValue(0);
                reader.SkipSpace();
                if (!reader.AtEnd)
                {
                    error = "extra text after JSON";
                    return false;
                }

                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                value = null;
                return false;
            }
        }

        public static string Escape(string text)
        {
            var sb = new StringBuilder();
            AppendString(sb, text);
            return sb.ToString();
        }

        public static void AppendString(StringBuilder sb, string text)
        {
            sb.Append('"');
            if (!string.IsNullOrEmpty(text))
            {
                for (var i = 0; i < text.Length; i++)
                {
                    var c = text[i];
                    switch (c)
                    {
                        case '"':
                            sb.Append("\\\"");
                            break;
                        case '\\':
                            sb.Append("\\\\");
                            break;
                        case '\b':
                            sb.Append("\\b");
                            break;
                        case '\f':
                            sb.Append("\\f");
                            break;
                        case '\n':
                            sb.Append("\\n");
                            break;
                        case '\r':
                            sb.Append("\\r");
                            break;
                        case '\t':
                            sb.Append("\\t");
                            break;
                        default:
                            if (c < ' ')
                            {
                                sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                            }
                            else
                            {
                                sb.Append(c);
                            }

                            break;
                    }
                }
            }

            sb.Append('"');
        }

        private sealed class Reader
        {
            private readonly string _text;
            private int _at;

            public Reader(string text)
            {
                _text = text;
            }

            public bool AtEnd
            {
                get { return _at >= _text.Length; }
            }

            public void SkipSpace()
            {
                while (_at < _text.Length)
                {
                    var c = _text[_at];
                    if (c == ' ' || c == '\t' || c == '\r' || c == '\n')
                    {
                        _at++;
                    }
                    else
                    {
                        break;
                    }
                }
            }

            public object ReadValue(int depth)
            {
                if (depth > 32)
                {
                    throw new FormatException("JSON is too deep");
                }

                SkipSpace();
                if (_at >= _text.Length)
                {
                    throw new FormatException("JSON ended early");
                }

                var c = _text[_at];
                if (c == '{')
                {
                    return ReadObject(depth + 1);
                }

                if (c == '[')
                {
                    return ReadArray(depth + 1);
                }

                if (c == '"')
                {
                    return ReadString();
                }

                if (c == 't' && Match("true"))
                {
                    return true;
                }

                if (c == 'f' && Match("false"))
                {
                    return false;
                }

                if (c == 'n' && Match("null"))
                {
                    return null;
                }

                return ReadNumber();
            }

            private Dictionary<string, object> ReadObject(int depth)
            {
                var map = new Dictionary<string, object>(StringComparer.Ordinal);
                _at++;
                SkipSpace();
                if (TryChar('}'))
                {
                    return map;
                }

                while (true)
                {
                    SkipSpace();
                    if (_at >= _text.Length || _text[_at] != '"')
                    {
                        throw new FormatException("JSON key must be a string");
                    }

                    var key = ReadString();
                    SkipSpace();
                    if (!TryChar(':'))
                    {
                        throw new FormatException("JSON key has no value");
                    }

                    map[key] = ReadValue(depth);
                    SkipSpace();
                    if (TryChar('}'))
                    {
                        return map;
                    }

                    if (!TryChar(','))
                    {
                        throw new FormatException("JSON object needs a comma");
                    }
                }
            }

            private List<object> ReadArray(int depth)
            {
                var list = new List<object>();
                _at++;
                SkipSpace();
                if (TryChar(']'))
                {
                    return list;
                }

                while (true)
                {
                    list.Add(ReadValue(depth));
                    SkipSpace();
                    if (TryChar(']'))
                    {
                        return list;
                    }

                    if (!TryChar(','))
                    {
                        throw new FormatException("JSON array needs a comma");
                    }
                }
            }

            private string ReadString()
            {
                _at++;
                var sb = new StringBuilder();
                while (_at < _text.Length)
                {
                    var c = _text[_at++];
                    if (c == '"')
                    {
                        return sb.ToString();
                    }

                    if (c != '\\')
                    {
                        sb.Append(c);
                        continue;
                    }

                    if (_at >= _text.Length)
                    {
                        throw new FormatException("JSON string ended early");
                    }

                    var esc = _text[_at++];
                    switch (esc)
                    {
                        case '"':
                            sb.Append('"');
                            break;
                        case '\\':
                            sb.Append('\\');
                            break;
                        case '/':
                            sb.Append('/');
                            break;
                        case 'b':
                            sb.Append('\b');
                            break;
                        case 'f':
                            sb.Append('\f');
                            break;
                        case 'n':
                            sb.Append('\n');
                            break;
                        case 'r':
                            sb.Append('\r');
                            break;
                        case 't':
                            sb.Append('\t');
                            break;
                        case 'u':
                            if (_at + 4 > _text.Length)
                            {
                                throw new FormatException("JSON unicode escape is short");
                            }

                            int code;
                            if (!int.TryParse(_text.Substring(_at, 4), NumberStyles.HexNumber,
                                    CultureInfo.InvariantCulture, out code))
                            {
                                throw new FormatException("JSON unicode escape is bad");
                            }

                            sb.Append((char)code);
                            _at += 4;
                            break;
                        default:
                            throw new FormatException("JSON escape is bad");
                    }
                }

                throw new FormatException("JSON string has no closing quote");
            }

            private object ReadNumber()
            {
                var start = _at;
                if (_at < _text.Length && (_text[_at] == '-' || _text[_at] == '+'))
                {
                    _at++;
                }

                while (_at < _text.Length)
                {
                    var c = _text[_at];
                    if ((c >= '0' && c <= '9') || c == '.' || c == 'e' || c == 'E' || c == '+' || c == '-')
                    {
                        _at++;
                    }
                    else
                    {
                        break;
                    }
                }

                if (_at == start)
                {
                    throw new FormatException("JSON value is not valid");
                }

                double value;
                if (!double.TryParse(_text.Substring(start, _at - start), NumberStyles.Float,
                        CultureInfo.InvariantCulture, out value) ||
                    double.IsNaN(value) || double.IsInfinity(value))
                {
                    throw new FormatException("JSON number is not valid");
                }

                return value;
            }

            private bool Match(string word)
            {
                if (_at + word.Length > _text.Length ||
                    string.CompareOrdinal(_text, _at, word, 0, word.Length) != 0)
                {
                    return false;
                }

                _at += word.Length;
                return true;
            }

            private bool TryChar(char c)
            {
                if (_at < _text.Length && _text[_at] == c)
                {
                    _at++;
                    return true;
                }

                return false;
            }
        }
    }
}

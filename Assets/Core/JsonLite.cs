using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace EchoLocation.Core
{
    public sealed class JsonParseException : Exception
    {
        public JsonParseException(string message) : base(message) { }
    }

    // A small JSON reader for level files, engine-free so the level loader
    // and its tests run anywhere (Unity's JsonUtility can't live in Core).
    // Values come back as Dictionary<string, object>, List<object>, double,
    // string, bool or null. Friendlier than strict JSON for hand-edited
    // files: // and /* */ comments and trailing commas are allowed.
    public static class JsonLite
    {
        public static object Parse(string text)
        {
            if (text == null) throw new JsonParseException("no text");
            var reader = new Reader(text);
            reader.SkipSpace();
            var value = reader.ReadValue();
            reader.SkipSpace();
            if (!reader.AtEnd) throw reader.Error("unexpected text after the end");
            return value;
        }

        private sealed class Reader
        {
            private readonly string _s;
            private int _i;

            public Reader(string s)
            {
                // A UTF-8 BOM shows up as U+FEFF at the start.
                _s = s.Length > 0 && s[0] == '\uFEFF' ? s.Substring(1) : s;
            }

            public bool AtEnd => _i >= _s.Length;

            public JsonParseException Error(string what)
            {
                int line = 1, col = 1;
                for (int k = 0; k < _i && k < _s.Length; k++)
                {
                    if (_s[k] == '\n') { line++; col = 1; }
                    else col++;
                }
                return new JsonParseException($"line {line}, column {col}: {what}");
            }

            public void SkipSpace()
            {
                while (_i < _s.Length)
                {
                    char c = _s[_i];
                    if (char.IsWhiteSpace(c)) { _i++; continue; }
                    if (c == '/' && _i + 1 < _s.Length && _s[_i + 1] == '/')
                    {
                        while (_i < _s.Length && _s[_i] != '\n') _i++;
                        continue;
                    }
                    if (c == '/' && _i + 1 < _s.Length && _s[_i + 1] == '*')
                    {
                        int end = _s.IndexOf("*/", _i + 2, StringComparison.Ordinal);
                        if (end < 0) throw Error("comment /* is never closed");
                        _i = end + 2;
                        continue;
                    }
                    break;
                }
            }

            public object ReadValue()
            {
                if (AtEnd) throw Error("expected a value, found the end of the file");
                char c = _s[_i];
                switch (c)
                {
                    case '{': return ReadObject();
                    case '[': return ReadArray();
                    case '"': return ReadString();
                    case 't': Expect("true"); return true;
                    case 'f': Expect("false"); return false;
                    case 'n': Expect("null"); return null;
                }
                if (c == '-' || (c >= '0' && c <= '9')) return ReadNumber();
                throw Error($"unexpected '{c}'");
            }

            private void Expect(string word)
            {
                if (string.CompareOrdinal(_s, _i, word, 0, word.Length) != 0) throw Error($"expected '{word}'");
                _i += word.Length;
            }

            private Dictionary<string, object> ReadObject()
            {
                var result = new Dictionary<string, object>();
                _i++; // {
                while (true)
                {
                    SkipSpace();
                    if (AtEnd) throw Error("object is never closed with }");
                    if (_s[_i] == '}') { _i++; return result; }
                    if (_s[_i] != '"') throw Error("expected a \"key\" in quotes");
                    string key = ReadString();
                    SkipSpace();
                    if (AtEnd || _s[_i] != ':') throw Error($"expected ':' after \"{key}\"");
                    _i++;
                    SkipSpace();
                    if (result.ContainsKey(key)) throw Error($"\"{key}\" appears twice");
                    result[key] = ReadValue();
                    SkipSpace();
                    if (AtEnd) throw Error("object is never closed with }");
                    if (_s[_i] == ',') { _i++; continue; }
                    if (_s[_i] == '}') { _i++; return result; }
                    throw Error("expected ',' or '}' (missing comma?)");
                }
            }

            private List<object> ReadArray()
            {
                var result = new List<object>();
                _i++; // [
                while (true)
                {
                    SkipSpace();
                    if (AtEnd) throw Error("list is never closed with ]");
                    if (_s[_i] == ']') { _i++; return result; }
                    result.Add(ReadValue());
                    SkipSpace();
                    if (AtEnd) throw Error("list is never closed with ]");
                    if (_s[_i] == ',') { _i++; continue; }
                    if (_s[_i] == ']') { _i++; return result; }
                    throw Error("expected ',' or ']' (missing comma?)");
                }
            }

            private string ReadString()
            {
                var sb = new StringBuilder();
                _i++; // opening quote
                while (true)
                {
                    if (AtEnd) throw Error("text in quotes is never closed");
                    char c = _s[_i++];
                    if (c == '"') return sb.ToString();
                    if (c == '\n') throw Error("text in quotes runs past the end of the line");
                    if (c != '\\') { sb.Append(c); continue; }
                    if (AtEnd) throw Error("text in quotes is never closed");
                    char e = _s[_i++];
                    switch (e)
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
                            if (_i + 4 > _s.Length) throw Error("bad \\u escape");
                            sb.Append((char)int.Parse(_s.Substring(_i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            _i += 4;
                            break;
                        default: throw Error($"unknown escape \\{e}");
                    }
                }
            }

            private double ReadNumber()
            {
                int start = _i;
                if (_s[_i] == '-') _i++;
                while (_i < _s.Length && (char.IsDigit(_s[_i]) || _s[_i] == '.' || _s[_i] == 'e' || _s[_i] == 'E' || _s[_i] == '+' || _s[_i] == '-'))
                {
                    _i++;
                }
                string token = _s.Substring(start, _i - start);
                if (!double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
                {
                    _i = start;
                    throw Error($"'{token}' is not a number");
                }
                return value;
            }
        }
    }
}

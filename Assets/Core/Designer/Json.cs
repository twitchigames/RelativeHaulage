using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// Reads and writes JSON as plain values: Dictionary&lt;string, object&gt;, List&lt;object&gt;, string, double, bool and null.
    /// Unity's JsonUtility cannot do this, and a design file needs it: the options of a part and the paint are lists of names
    /// that are not known beforehand, and the first part hangs on nothing (null). No Unity code, so it can be tested.
    /// </summary>
    public static class Json
    {
        // A file can come from anybody. Without a limit, a file that is nested very deeply would crash the game.
        private const int DeepestNesting = 64;

        /// <summary>Reads a JSON text. Returns false, and says what is wrong, if it is not valid.</summary>
        public static bool TryParse(string text, out object value, out string problem)
        {
            value = null;
            problem = null;
            try
            {
                value = new Reader(text ?? "").ReadAll();
                return true;
            }
            catch (FormatException e)
            {
                problem = e.Message;
                return false;
            }
        }

        /// <summary>Writes a value as JSON. Numbers are written the same way in every language setting of the computer.</summary>
        public static string Write(object value)
        {
            var text = new StringBuilder();
            WriteValue(value, text);
            return text.ToString();
        }

        // ---- Writing ----

        private static void WriteValue(object value, StringBuilder text)
        {
            if (value == null) { text.Append("null"); return; }
            if (value is bool) { text.Append((bool)value ? "true" : "false"); return; }
            string words = value as string;
            if (words != null) { WriteString(words, text); return; }
            var named = value as IDictionary<string, object>;
            if (named != null) { WriteObject(named, text); return; }
            var list = value as IList;
            if (list != null) { WriteList(list, text); return; }
            if (value is double || value is float || value is int || value is long) { WriteNumber(Convert.ToDouble(value, CultureInfo.InvariantCulture), text); return; }
            throw new ArgumentException("JSON has no form for a " + value.GetType().Name + ".");
        }

        private static void WriteNumber(double number, StringBuilder text)
        {
            if (double.IsNaN(number) || double.IsInfinity(number)) throw new ArgumentException("JSON has no form for the number " + number + ".");
            text.Append(number.ToString("R", CultureInfo.InvariantCulture));
        }

        private static void WriteObject(IDictionary<string, object> named, StringBuilder text)
        {
            text.Append('{');
            bool first = true;
            foreach (KeyValuePair<string, object> pair in named)
            {
                if (!first) text.Append(',');
                first = false;
                WriteString(pair.Key, text);
                text.Append(':');
                WriteValue(pair.Value, text);
            }
            text.Append('}');
        }

        private static void WriteList(IList list, StringBuilder text)
        {
            text.Append('[');
            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0) text.Append(',');
                WriteValue(list[i], text);
            }
            text.Append(']');
        }

        private static void WriteString(string words, StringBuilder text)
        {
            text.Append('"');
            foreach (char c in words)
            {
                if (c == '"' || c == '\\') text.Append('\\').Append(c);
                else if (c < ' ') text.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else text.Append(c);
            }
            text.Append('"');
        }

        // ---- Reading ----

        private sealed class Reader
        {
            private readonly string _text;
            private int _at;
            private int _depth;

            public Reader(string text) { _text = text; }

            public object ReadAll()
            {
                if (_text.Length > 0 && _text[0] == '\uFEFF') _at = 1;   // the mark some editors put in front of a text
                object value = ReadValue();
                SkipSpace();
                if (_at < _text.Length) throw Wrong("there is something after the end");
                return value;
            }

            private FormatException Wrong(string what) { return new FormatException("Not valid JSON at character " + _at + ": " + what + "."); }

            private void SkipSpace()
            {
                while (_at < _text.Length && (_text[_at] == ' ' || _text[_at] == '\n' || _text[_at] == '\r' || _text[_at] == '\t')) _at++;
            }

            private char Peek()
            {
                SkipSpace();
                if (_at >= _text.Length) throw Wrong("the text stops too early");
                return _text[_at];
            }

            private void Expect(char wanted)
            {
                if (Peek() != wanted) throw Wrong("expected '" + wanted + "'");
                _at++;
            }

            private object ReadValue()
            {
                switch (Peek())
                {
                    case '{': return Nested(ReadObject);
                    case '[': return Nested(ReadList);
                    case '"': return ReadString();
                    case 't': return ReadWord("true", true);
                    case 'f': return ReadWord("false", false);
                    case 'n': return ReadWord("null", null);
                    default: return ReadNumber();
                }
            }

            private object Nested(Func<object> read)
            {
                if (++_depth > DeepestNesting) throw Wrong("it is nested too deeply");
                object value = read();
                _depth--;
                return value;
            }

            private object ReadWord(string word, object value)
            {
                if (string.CompareOrdinal(_text, _at, word, 0, word.Length) != 0) throw Wrong("unknown word");
                _at += word.Length;
                return value;
            }

            private object ReadNumber()
            {
                int start = _at;
                while (_at < _text.Length && "+-.0123456789eE".IndexOf(_text[_at]) >= 0) _at++;
                double number;
                if (!double.TryParse(_text.Substring(start, _at - start), NumberStyles.Float, CultureInfo.InvariantCulture, out number)
                    || double.IsInfinity(number))
                {
                    _at = start;
                    throw Wrong("expected a value");
                }
                return number;
            }

            private object ReadObject()
            {
                var named = new Dictionary<string, object>();
                Expect('{');
                if (Peek() == '}') { _at++; return named; }
                while (true)
                {
                    if (Peek() != '"') throw Wrong("expected a name");
                    string name = ReadString();
                    Expect(':');
                    named[name] = ReadValue();
                    if (Peek() == '}') { _at++; return named; }
                    Expect(',');
                }
            }

            private object ReadList()
            {
                var list = new List<object>();
                Expect('[');
                if (Peek() == ']') { _at++; return list; }
                while (true)
                {
                    list.Add(ReadValue());
                    if (Peek() == ']') { _at++; return list; }
                    Expect(',');
                }
            }

            private string ReadString()
            {
                var words = new StringBuilder();
                Expect('"');
                while (_at < _text.Length)
                {
                    char c = _text[_at++];
                    if (c == '"') return words.ToString();
                    if (c < ' ') throw Wrong("a line break or control character inside a text");
                    words.Append(c == '\\' ? ReadEscape() : c);
                }
                throw Wrong("a text has no end");
            }

            private char ReadEscape()
            {
                if (_at >= _text.Length) throw Wrong("a text has no end");
                char c = _text[_at++];
                switch (c)
                {
                    case '"': case '\\': case '/': return c;
                    case 'n': return '\n';
                    case 'r': return '\r';
                    case 't': return '\t';
                    case 'b': return '\b';
                    case 'f': return '\f';
                    case 'u':
                        int code;
                        if (_at + 4 > _text.Length || !int.TryParse(_text.Substring(_at, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out code))
                            throw Wrong("a bad \\u code");
                        _at += 4;
                        return (char)code;
                    default: throw Wrong("unknown escape");
                }
            }
        }
    }
}

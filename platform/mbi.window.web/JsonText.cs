using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace mbi.window.web
{
    /// <summary>Writes one JSON object with unique field names in the order they are added.</summary>
    public sealed class JsonText
    {
        private readonly HashSet<string> _names = new HashSet<string>(StringComparer.Ordinal);
        private readonly StringBuilder _fields = new StringBuilder();

        /// <summary>Adds a text field and returns this object.</summary>
        public JsonText Add(string name, string value)
        {
            if (value == null) throw new ArgumentNullException(nameof(value));
            WriteName(name);
            WriteString(value);
            return this;
        }

        /// <summary>Adds a flag and returns this object.</summary>
        public JsonText Add(string name, bool value) => AddLiteral(name, value ? "true" : "false");

        /// <summary>Adds an integer and returns this object.</summary>
        public JsonText Add(string name, int value) => AddLiteral(name, value.ToString(CultureInfo.InvariantCulture));

        /// <summary>Adds the current contents of another object and returns this object.</summary>
        public JsonText Add(string name, JsonText value)
        {
            if (value == null) throw new ArgumentNullException(nameof(value));
            return AddLiteral(name, value.ToString());
        }

        /// <summary>The complete JSON object, including the braces.</summary>
        public override string ToString() => "{" + _fields.ToString() + "}";

        private JsonText AddLiteral(string name, string literal)
        {
            WriteName(name);
            _fields.Append(literal);
            return this;
        }

        private void WriteName(string name)
        {
            if (name == null) throw new ArgumentNullException(nameof(name));
            if (!_names.Add(name))
                throw new ArgumentException("The object already has a field named \"" + name + "\".", nameof(name));

            if (_names.Count > 1) _fields.Append(',');
            WriteString(name);
            _fields.Append(':');
        }

        private void WriteString(string text)
        {
            _fields.Append('"');
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '"' || c == '\\')
                    _fields.Append('\\').Append(c);
                else if (char.IsSurrogatePair(text, i))
                    _fields.Append(c).Append(text[++i]);
                else if (c < ' ' || char.IsSurrogate(c))
                    _fields.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else
                    _fields.Append(c);
            }
            _fields.Append('"');
        }
    }
}

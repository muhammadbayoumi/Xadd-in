using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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
            return AddLiteral(name, Quoted(value));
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

        /// <summary>Adds a field with no value and returns this object.</summary>
        public JsonText AddNull(string name) => AddLiteral(name, "null");

        /// <summary>Adds a list of the current contents of other objects and returns this object.</summary>
        public JsonText Add(string name, IEnumerable<JsonText> values) => AddList(name, values, value => value.ToString());

        /// <summary>Adds a list of texts and returns this object.</summary>
        public JsonText Add(string name, IEnumerable<string> values) => AddList(name, values, Quoted);

        /// <summary>Adds a list of whole numbers and returns this object.</summary>
        public JsonText Add(string name, IEnumerable<int> values)
        {
            if (values == null) throw new ArgumentNullException(nameof(values));
            return AddLiteral(name, "[" + string.Join(",", values.Select(value => value.ToString(CultureInfo.InvariantCulture))) + "]");
        }

        /// <summary>The complete JSON object, including the braces.</summary>
        public override string ToString() => "{" + _fields.ToString() + "}";

        // The list is written out before its name is, so a list that is refused leaves the object as it was.
        private JsonText AddList<T>(string name, IEnumerable<T> values, Func<T, string> write) where T : class
        {
            if (values == null) throw new ArgumentNullException(nameof(values));
            var written = new List<string>();
            foreach (T value in values)
                written.Add(value == null ? throw new ArgumentException("A list holds no null.", nameof(values)) : write(value));
            return AddLiteral(name, "[" + string.Join(",", written) + "]");
        }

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
            _fields.Append(Quoted(name)).Append(':');
        }

        private static string Quoted(string text)
        {
            var written = new StringBuilder(text.Length + 2).Append('"');
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '"' || c == '\\')
                    written.Append('\\').Append(c);
                else if (char.IsSurrogatePair(text, i))
                    written.Append(c).Append(text[++i]);
                else if (char.IsSurrogate(c))
                    // Half an emoji, as Excel's LEFT can leave: WebView2 refuses the whole message for it, even escaped.
                    written.Append('\ufffd');
                else if (c < ' ')
                    written.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else
                    written.Append(c);
            }
            return written.Append('"').ToString();
        }
    }
}

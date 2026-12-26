using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;

namespace mbi.window.web
{
    /// <summary>One message from the page, read and checked: a flat JSON object with a name in "t" and <see cref="WebMessages.Protocol"/> in "v".</summary>
    public sealed class PageMessage
    {
        /// <summary>The longest message read, in characters. Our own limit: phase 1's messages are a few hundred at most.</summary>
        public const int MaximumLength = 100000;

        // Each field's kind, as JsonReaderWriterFactory names it ("string", "number", "boolean", "null"), and its text.
        private readonly Dictionary<string, KeyValuePair<string, string>> _fields;

        private PageMessage(string name, Dictionary<string, KeyValuePair<string, string>> fields)
        {
            Name = name;
            _fields = fields;
        }

        /// <summary>The message's name, the field "t". It may be one <see cref="WebMessages.ToWindow"/> does not hold.</summary>
        public string Name { get; }

        /// <summary>Reads one message.</summary>
        /// <param name="json">The JSON text WebView2 gives for what the page posted (WebMessageAsJson).</param>
        /// <exception cref="ArgumentNullException">The text is null.</exception>
        /// <exception cref="PageMessageException">The text is not a message; its words say why.</exception>
        public static PageMessage Read(string json)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            if (json.Length > MaximumLength)
                throw new PageMessageException("The page's message is " + json.Length + " characters long; " + MaximumLength + " is the most.");

            Dictionary<string, KeyValuePair<string, string>> fields;
            try
            {
                fields = Fields(json);
            }
            catch (Exception problem) when (!(problem is PageMessageException))
            {
                throw new PageMessageException("The page's message is not JSON text.", problem);
            }

            if (!fields.TryGetValue("t", out KeyValuePair<string, string> name) || name.Key != "string" || name.Value.Length == 0)
                throw new PageMessageException("The page's message has no name in \"t\".");
            var message = new PageMessage(name.Value, fields);
            int protocol = message.Number("v");
            if (protocol != WebMessages.Protocol)
                throw new PageMessageException("The page's message \"" + message.Name + "\" is of protocol " + protocol + ", not " + WebMessages.Protocol + ".");
            return message;
        }

        /// <summary>The text of a field.</summary>
        /// <exception cref="PageMessageException">The message has no such field, or it is not text.</exception>
        public string Text(string field)
        {
            if (_fields.TryGetValue(field, out KeyValuePair<string, string> value) && value.Key == "string") return value.Value;
            throw new PageMessageException("The page's message \"" + Name + "\" has no text in \"" + field + "\".");
        }

        /// <summary>The whole number of a field.</summary>
        /// <exception cref="PageMessageException">The message has no such field, or it is not a whole number.</exception>
        public int Number(string field)
        {
            if (_fields.TryGetValue(field, out KeyValuePair<string, string> value) && value.Key == "number"
                && int.TryParse(value.Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int number)) return number;
            throw new PageMessageException("The page's message \"" + Name + "\" has no whole number in \"" + field + "\".");
        }

        private static Dictionary<string, KeyValuePair<string, string>> Fields(string json)
        {
            string trimmed = json.Trim();
            if (trimmed.Length < 2 || trimmed[0] != '{' || trimmed[trimmed.Length - 1] != '}')
                throw new PageMessageException("The page's message is not a JSON object.");

            var fields = new Dictionary<string, KeyValuePair<string, string>>(StringComparer.Ordinal);
            using (XmlDictionaryReader reader = JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(json), XmlDictionaryReaderQuotas.Max))
            {
                reader.MoveToContent();
                reader.ReadStartElement();
                while (reader.NodeType == XmlNodeType.Element)
                {
                    string name = reader.GetAttribute("item") ?? reader.LocalName;
                    string kind = reader.GetAttribute("type");
                    if (kind == "object" || kind == "array")
                        throw new PageMessageException("The field \"" + name + "\" of the page's message holds an object or a list, not one value.");
                    if (fields.ContainsKey(name))
                        throw new PageMessageException("The page's message has two fields named \"" + name + "\".");
                    fields.Add(name, new KeyValuePair<string, string>(kind, reader.ReadElementContentAsString()));
                }
                while (reader.Read()) { }
            }
            return fields;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;

namespace mbi.window.web
{
    /// <summary>A message from the page with a checked name and protocol. The receiver chooses which fields to read.</summary>
    public sealed class PageMessage
    {
        /// <summary>Our own limit in characters, far above today's messages of a few hundred characters.</summary>
        public const int MaximumLength = 100000;

        /// <summary>The name supplied by the page, including names this window does not yet handle.</summary>
        public string Name { get; }

        private readonly Dictionary<string, (string Kind, string Value)> _fields =
            new Dictionary<string, (string Kind, string Value)>(StringComparer.Ordinal);

        private PageMessage(string json)
        {
            using (var reader = JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(json), XmlDictionaryReaderQuotas.Max))
            {
                reader.MoveToContent();
                reader.ReadStartElement();
                while (reader.NodeType == XmlNodeType.Element)
                {
                    // For a name that XML cannot use, the reader puts the original name in an attribute.
                    string field = reader.GetAttribute("item") ?? reader.LocalName;
                    string kind = reader.GetAttribute("type");
                    if (kind == "object" || kind == "array")
                        throw new PageMessageException($"The field \"{field}\" of the page's message holds an object or a list, not one value.");
                    if (_fields.ContainsKey(field))
                        throw new PageMessageException($"The page's message has two fields named \"{field}\".");

                    // Reading the value also advances to the next field or the end of the object.
                    _fields.Add(field, (kind, reader.ReadElementContentAsString()));
                }
                // Force the reader to check any trailing text.
                while (reader.Read()) { }
            }

            if (!_fields.TryGetValue("t", out var name) || name.Kind != "string" || string.IsNullOrEmpty(name.Value))
                throw new PageMessageException("The page's message has no name in \"t\".");
            Name = name.Value;
            int version = Number("v");
            if (version != WebMessages.Protocol)
                throw new PageMessageException(FormattableString.Invariant(
                    $"The page's message \"{Name}\" is of protocol {version}, not {WebMessages.Protocol}."));
        }

        /// <summary>
        /// Reads the text WebView2 supplies as <c>WebMessageAsJson</c>. A malformed message is reported
        /// as a <see cref="PageMessageException"/> so the window can keep running.
        /// </summary>
        public static PageMessage Read(string json)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            if (json.Length > MaximumLength)
                throw new PageMessageException(FormattableString.Invariant(
                    $"The page's message is {json.Length} characters long; {MaximumLength} is the most."));

            // The reader alone can accept a truncated object.
            string text = json.Trim();
            if (text.Length < 2 || text[0] != '{' || text[text.Length - 1] != '}')
                throw new PageMessageException("The page's message is not a JSON object.");
            try
            {
                return new PageMessage(text);
            }
            catch (Exception problem) when (!(problem is PageMessageException))
            {
                throw new PageMessageException("The page's message is not JSON text.", problem);
            }
        }

        /// <summary>Returns a text field, including an empty string. Refuses a missing field or another kind of value.</summary>
        public string Text(string field)
        {
            if (_fields.TryGetValue(field, out var entry) && entry.Kind == "string")
                return entry.Value;
            throw new PageMessageException($"The page's message \"{Name}\" has no text in \"{field}\".");
        }

        /// <summary>Returns a whole number. Refuses a missing field, a fraction or another kind of value.</summary>
        public int Number(string field)
        {
            if (_fields.TryGetValue(field, out var entry) && entry.Kind == "number" &&
                int.TryParse(entry.Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int number))
                return number;
            throw new PageMessageException($"The page's message \"{Name}\" has no whole number in \"{field}\".");
        }

        /// <summary>Whether the message has the field, for one that an older page leaves out.</summary>
        internal bool Has(string field) => _fields.ContainsKey(field);

        /// <summary>Returns a flag. Refuses a missing field or another kind of value.</summary>
        public bool Flag(string field)
        {
            if (_fields.TryGetValue(field, out var entry) && entry.Kind == "boolean")
                return entry.Value == "true";
            throw new PageMessageException($"The page's message \"{Name}\" has no true or false in \"{field}\".");
        }
    }
}

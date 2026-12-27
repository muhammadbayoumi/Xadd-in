using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace mbi.rebarx.ui
{
    /// <summary>Display metadata shared with the Settings study (#1948). No project values or defaults.</summary>
    internal sealed class ApprovedField
    {
        internal string Id { get; }
        internal string Decision { get; }
        internal string Label { get; }
        internal string IfBlank { get; }
        internal string Source { get; }
        internal string Help { get; }
        internal IReadOnlyList<Option> Options { get; }

        internal sealed class Option
        {
            internal string Id { get; }
            internal string Label { get; }
            internal bool Conditional { get; }

            internal Option(XElement element)
            {
                Check(element, "option", "id", "label", "applicability");
                Id = (string)element.Attribute("id");
                Label = (string)element.Attribute("label");
                string applicability = (string)element.Attribute("applicability");
                Conditional = applicability == "conditional";
                if (element.HasElements || (!Conditional && applicability != "supported"))
                    throw new InvalidDataException("Invalid option " + Id);
            }
        }

        private ApprovedField(XElement field)
        {
            Check(field, "field", "id", "decision", "status", "label", "ifBlank", "source", "help");
            Id = (string)field.Attribute("id");
            if ((string)field.Attribute("status") != "approved")
                throw new InvalidDataException("Unapproved field " + Id);
            Decision = (string)field.Attribute("decision");
            Label = (string)field.Attribute("label");
            IfBlank = (string)field.Attribute("ifBlank");
            Source = (string)field.Attribute("source");
            Help = (string)field.Attribute("help");
            var options = field.Elements().Select(e => new Option(e)).ToList();
            if (options.Select(o => o.Id).Distinct().Count() != options.Count ||
                options.Select(o => o.Label).Distinct().Count() != options.Count)
                throw new InvalidDataException("Duplicate option in " + Id);
            Options = options.AsReadOnly();
        }

        // The assembly owns its snapshot. Opening Settings never contacts GitHub or reads a workbook.
        internal static IReadOnlyList<ApprovedField> Load()
        {
            using (var stream = typeof(ApprovedField).Assembly.GetManifestResourceStream("RebarX.Settings.Approved.xml"))
                return Read(XElement.Load(stream ?? throw new InvalidDataException("Missing Settings catalog.")));
        }

        internal static IReadOnlyList<ApprovedField> Read(XElement root)
        {
            Check(root, "settings", "version");
            if ((string)root.Attribute("version") != "1" || !root.HasElements)
                throw new InvalidDataException("Unknown or empty Settings catalog.");
            var fields = root.Elements().Select(e => new ApprovedField(e)).ToList();
            if (fields.Select(f => f.Id).Distinct().Count() != fields.Count)
                throw new InvalidDataException("Duplicate Settings field.");
            return fields.AsReadOnly();
        }

        private static void Check(XElement element, string name, params string[] attributes)
        {
            if (element.Name != name || element.Attributes().Count() != attributes.Length ||
                attributes.Any(a => string.IsNullOrWhiteSpace((string)element.Attribute(a))) ||
                element.Attributes().Any(a => a.Value.Trim() != a.Value) ||
                element.Nodes().OfType<XText>().Any(n => !string.IsNullOrWhiteSpace(n.Value)))
                throw new InvalidDataException("Invalid Settings " + name);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;

namespace mbi.window.pages
{
    /// <summary>Annotations for the pile head elevation. Current values, units and blank rules come from the rows.</summary>
    public sealed class RecordHead
    {
        /// <summary>Supplies the two group titles, words in row order and dimension references.</summary>
        public RecordHead(IEnumerable<string> headings, IEnumerable<string> hints, IEnumerable<string> captions,
            IEnumerable<string> labels, IEnumerable<string> units, int setback, string cutOff, string soffit,
            string ends, string automatic, string scope)
        {
            Headings = Words(headings, 2);
            Hints = Words(hints, 5);
            Captions = Words(captions, 5);
            Labels = Words(labels, 5);
            Units = Words(units, 2);
            if (setback <= 0) throw new ArgumentOutOfRangeException(nameof(setback));
            Setback = setback;
            CutOff = Required(cutOff);
            Soffit = Required(soffit);
            Ends = Required(ends);
            Automatic = Required(automatic);
            Scope = Required(scope);
        }

        private static string Required(string text) => string.IsNullOrWhiteSpace(text)
            ? throw new ArgumentException("An elevation annotation cannot be blank.", nameof(text)) : text;

        private static IReadOnlyList<string> Words(IEnumerable<string> words, int count)
        {
            var list = words?.Select(Required).ToList();
            if (list == null || list.Count != count)
                throw new ArgumentException("Expected " + count + " elevation annotations.", nameof(words));
            return list.AsReadOnly();
        }

        /// <summary>Titles of the two groups.</summary>
        public IReadOnlyList<string> Headings { get; }
        /// <summary>One definition per setting.</summary>
        public IReadOnlyList<string> Hints { get; }
        /// <summary>Elevation captions in settings order.</summary>
        public IReadOnlyList<string> Captions { get; }
        /// <summary>Dimension labels in settings order.</summary>
        public IReadOnlyList<string> Labels { get; }
        /// <summary>Projection units in the order offered by the table.</summary>
        public IReadOnlyList<string> Units { get; }
        /// <summary>Distance below cut-off for the first transverse reinforcement when enabled, in millimetres.</summary>
        public int Setback { get; }
        /// <summary>Label for the top of the pile.</summary>
        public string CutOff { get; }
        /// <summary>Label for the underside of the cap.</summary>
        public string Soffit { get; }
        /// <summary>Label for the ends of the projecting bars.</summary>
        public string Ends { get; }
        /// <summary>Dimension label for an automatically calculated projection.</summary>
        public string Automatic { get; }
        /// <summary>Explanation of the projection units.</summary>
        public string Scope { get; }
    }
}

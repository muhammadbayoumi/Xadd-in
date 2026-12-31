using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;

namespace mbi.window.pages
{
    /// <summary>What the three lap settings take when blank, for the current material grades.</summary>
    public sealed class RecordLapDefaults
    {
        /// <summary>Supplies the two diameter ranges for longitudinal and spiral bars, and a single value for rings.</summary>
        public RecordLapDefaults(string materials, (int Small, int Large) longitudinal, (int Small, int Large) spiral, int ring)
        {
            Materials = RecordLaps.Required(materials);
            if (longitudinal.Small <= 0 || longitudinal.Large <= 0 || spiral.Small <= 0 || spiral.Large <= 0 || ring <= 0)
                throw new ArgumentException("Each automatic lap needs a positive number of bar diameters.");
            Lengths = Array.AsReadOnly(new (int Small, int? Large)[]
            {
                (longitudinal.Small, longitudinal.Large), (spiral.Small, spiral.Large), (ring, null)
            });
        }

        /// <summary>The material strengths used for these defaults.</summary>
        public string Materials { get; }
        /// <summary>Multipliers below and from the threshold. A single multiplier applies to every diameter.</summary>
        public IReadOnlyList<(int Small, int? Large)> Lengths { get; }
    }

    /// <summary>Labels and live blank rules for a lap and bundle topic. The controls and values belong to its rows.</summary>
    public sealed class RecordLaps
    {
        private readonly Func<Func<string, CellValue>, NumberFormatInfo, RecordLapDefaults> defaults;

        /// <summary>Supplies the annotations in settings order and the rule that reads the current material cells.</summary>
        public RecordLaps(IEnumerable<string> headings, IEnumerable<string> hints, string scope, int threshold,
            string below, string from, IEnumerable<string> stagger, IEnumerable<string> labels, IEnumerable<string> captions,
            string mark, string lap, string offset, Func<Func<string, CellValue>, NumberFormatInfo, RecordLapDefaults> defaults)
        {
            Headings = Words(headings, 2);
            Hints = Words(hints, 5);
            Scope = Required(scope);
            if (threshold <= 0) throw new ArgumentOutOfRangeException(nameof(threshold));
            Threshold = threshold;
            Below = Required(below);
            From = Required(from);
            Stagger = Words(stagger, 2);
            Labels = Words(labels, 5);
            Captions = Words(captions, 5);
            Mark = Required(mark);
            Lap = Required(lap);
            Offset = Required(offset);
            this.defaults = defaults ?? throw new ArgumentNullException(nameof(defaults));
        }

        internal static string Required(string text) => string.IsNullOrWhiteSpace(text)
            ? throw new ArgumentException("A lap annotation cannot be blank.", nameof(text)) : text;

        private static IReadOnlyList<string> Words(IEnumerable<string> words, int count)
        {
            var list = words?.Select(Required).ToList();
            if (list == null || list.Count != count)
                throw new ArgumentException("Expected " + count + " lap annotations.", nameof(words));
            return list.AsReadOnly();
        }

        /// <summary>Reads all three defaults, or null if the values cannot be represented by this guide.</summary>
        public RecordLapDefaults DefaultsOf(Func<string, CellValue> values, NumberFormatInfo numbers) => defaults(values, numbers);

        /// <summary>Titles of the two groups.</summary>
        public IReadOnlyList<string> Headings { get; }
        /// <summary>One definition per setting.</summary>
        public IReadOnlyList<string> Hints { get; }
        /// <summary>Explanation of the unit.</summary>
        public string Scope { get; }
        /// <summary>First diameter in the larger group, in millimetres.</summary>
        public int Threshold { get; }
        /// <summary>Label for bars below the threshold.</summary>
        public string Below { get; }
        /// <summary>Label for bars at or above the threshold.</summary>
        public string From { get; }
        /// <summary>Stagger choices in the product's order.</summary>
        public IReadOnlyList<string> Stagger { get; }
        /// <summary>Overview titles in settings order.</summary>
        public IReadOnlyList<string> Labels { get; }
        /// <summary>Drawing captions in settings order.</summary>
        public IReadOnlyList<string> Captions { get; }
        /// <summary>Identifier for the enlarged detail.</summary>
        public string Mark { get; }
        /// <summary>Label on the lap dimension.</summary>
        public string Lap { get; }
        /// <summary>Label on the stagger dimension.</summary>
        public string Offset { get; }
    }
}

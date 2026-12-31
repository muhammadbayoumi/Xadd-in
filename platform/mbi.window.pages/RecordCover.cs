using System;
using System.Collections.Generic;
using System.Linq;

namespace mbi.window.pages
{
    /// <summary>One projected stroke of a reinforcement example, in drawing units.</summary>
    public sealed class RecordCoverPath
    {
        /// <summary>Supplies path data and a line weight, optionally with a dash pattern.</summary>
        public RecordCoverPath(string data, string width, string dash = null)
        {
            Data = RecordCover.Required(data);
            Width = RecordCover.Required(width);
            Dash = dash == null ? null : RecordCover.Required(dash);
        }

        /// <summary>SVG path coordinates, without markup.</summary>
        public string Data { get; }
        /// <summary>Stroke width in the drawing.</summary>
        public string Width { get; }
        /// <summary>Alternating dash and space lengths, or null for a solid line.</summary>
        public string Dash { get; }
    }

    /// <summary>Dimensions in millimetres and annotations for the example cross-section.</summary>
    public sealed class RecordCoverSide
    {
        /// <summary>Describes the reinforcement example independently of the project values being edited.</summary>
        public RecordCoverSide(int diameter, int count, int longitudinal, int spiral, int ring, int ringInset,
            string mark, string title, string face, string outer, IEnumerable<string> steel,
            string variable, string contact, string outside)
        {
            if (diameter <= 0 || count <= 0 || longitudinal <= 0 || spiral <= 0 || ring <= 0 || ringInset < 0)
                throw new ArgumentException("The section needs positive bar counts and diameters and a nonnegative inset.");
            Diameter = diameter;
            Count = count;
            Longitudinal = longitudinal;
            Spiral = spiral;
            Ring = ring;
            RingInset = ringInset;
            Mark = RecordCover.Required(mark);
            Title = RecordCover.Required(title);
            Face = RecordCover.Required(face);
            Outer = RecordCover.Required(outer);
            Steel = RecordCover.Words(steel, 3);
            Variable = RecordCover.Required(variable);
            Contact = RecordCover.Required(contact);
            Outside = RecordCover.Required(outside);
        }

        /// <summary>Concrete section diameter.</summary>
        public int Diameter { get; }
        /// <summary>Number of longitudinal bars.</summary>
        public int Count { get; }
        /// <summary>Longitudinal bar diameter.</summary>
        public int Longitudinal { get; }
        /// <summary>Spiral bar diameter.</summary>
        public int Spiral { get; }
        /// <summary>Ring bar diameter.</summary>
        public int Ring { get; }
        /// <summary>Radial inset of the example ring.</summary>
        public int RingInset { get; }
        /// <summary>Detail identifier.</summary>
        public string Mark { get; }
        /// <summary>Heading of the enlarged detail.</summary>
        public string Title { get; }
        /// <summary>Label for the concrete face.</summary>
        public string Face { get; }
        /// <summary>Label for the outermost reinforcement.</summary>
        public string Outer { get; }
        /// <summary>Legend for the bars, spiral and ring.</summary>
        public IReadOnlyList<string> Steel { get; }
        /// <summary>Caption for an unspecified cover.</summary>
        public string Variable { get; }
        /// <summary>Caption for zero cover.</summary>
        public string Contact { get; }
        /// <summary>Message when the value cannot be drawn.</summary>
        public string Outside { get; }
    }

    /// <summary>Annotations for the example elevation.</summary>
    public sealed class RecordCoverBottom
    {
        /// <summary>Names the detail and the two ends of the dimension.</summary>
        public RecordCoverBottom(string title, string end, string face, string outside)
        {
            Title = RecordCover.Required(title);
            End = RecordCover.Required(end);
            Face = RecordCover.Required(face);
            Outside = RecordCover.Required(outside);
        }

        /// <summary>Heading of the enlarged detail.</summary>
        public string Title { get; }
        /// <summary>Label at the end of the reinforcement.</summary>
        public string End { get; }
        /// <summary>Label at the concrete face.</summary>
        public string Face { get; }
        /// <summary>Message when the value cannot be drawn.</summary>
        public string Outside { get; }
    }

    /// <summary>Words and drawing data for a cover and spacing topic. Values and units still come from its rows.</summary>
    public sealed class RecordCover
    {
        /// <summary>Pairs the two groups of settings with the corresponding reference drawings.</summary>
        public RecordCover(IEnumerable<string> headings, IEnumerable<string> definitions, IEnumerable<string> hints,
            string individual, string scope, int bottomDefault, RecordCoverBottom bottom, RecordCoverSide side,
            IEnumerable<string> captions, IEnumerable<string> labels, IEnumerable<RecordCoverPath> toe)
        {
            Headings = Words(headings, 2);
            Definitions = Words(definitions, 2);
            Hints = Words(hints, 4);
            Individual = Required(individual);
            Scope = Required(scope);
            if (bottomDefault < 0) throw new ArgumentOutOfRangeException(nameof(bottomDefault));
            BottomDefault = bottomDefault;
            Bottom = bottom ?? throw new ArgumentNullException(nameof(bottom));
            Side = side ?? throw new ArgumentNullException(nameof(side));
            Captions = Words(captions, 5);
            Labels = Words(labels, 6);
            var paths = toe?.ToList();
            if (paths == null || paths.Count == 0 || paths.Contains(null))
                throw new ArgumentException("Supply the elevation strokes.", nameof(toe));
            Toe = paths.AsReadOnly();
        }

        internal static string Required(string text) => string.IsNullOrWhiteSpace(text)
            ? throw new ArgumentException("A cover annotation cannot be blank.", nameof(text)) : text;

        internal static IReadOnlyList<string> Words(IEnumerable<string> words, int count)
        {
            var list = words?.Select(Required).ToList();
            if (list == null || list.Count != count)
                throw new ArgumentException("Expected " + count + " cover annotations.", nameof(words));
            return list.AsReadOnly();
        }

        /// <summary>Group titles in display order.</summary>
        public IReadOnlyList<string> Headings { get; }
        /// <summary>Descriptions of the two cover dimensions.</summary>
        public IReadOnlyList<string> Definitions { get; }
        /// <summary>One hint per setting.</summary>
        public IReadOnlyList<string> Hints { get; }
        /// <summary>Explanation when there is no shared cover.</summary>
        public string Individual { get; }
        /// <summary>Where the values can be overridden.</summary>
        public string Scope { get; }
        /// <summary>Bottom cover in millimetres when its setting is blank.</summary>
        public int BottomDefault { get; }
        /// <summary>Bottom dimension annotations.</summary>
        public RecordCoverBottom Bottom { get; }
        /// <summary>Side dimension example and annotations.</summary>
        public RecordCoverSide Side { get; }
        /// <summary>Setting captions, including one per lap rule.</summary>
        public IReadOnlyList<string> Captions { get; }
        /// <summary>Paired view labels for cover, clear gap and lap rule.</summary>
        public IReadOnlyList<string> Labels { get; }
        /// <summary>Reinforcement strokes in drawing order.</summary>
        public IReadOnlyList<RecordCoverPath> Toe { get; }
    }
}

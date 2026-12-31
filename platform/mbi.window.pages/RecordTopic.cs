using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.window;

namespace mbi.window.pages
{
    /// <summary>What a blank record cell takes and how to describe it.</summary>
    public sealed class RecordBlank
    {
        /// <summary>Gives a blank cell its value and optional display words.</summary>
        public RecordBlank(CellValue value, string words = null)
        {
            if (words != null && string.IsNullOrWhiteSpace(words))
                throw new ArgumentException("Words cannot be blank.", nameof(words));
            Value = value;
            Words = words;
        }

        /// <summary>The single value, or empty for no value or several possible values.</summary>
        public CellValue Value { get; }

        /// <summary>Words to show in place of the value, or null to show the value itself.</summary>
        public string Words { get; }

        /// <summary>A blank with no value and no words.</summary>
        public static RecordBlank Nothing { get; } = new RecordBlank(CellValue.Empty);
    }

    /// <summary>One row of a settings topic.</summary>
    public sealed class RecordSetting
    {
        private readonly Func<Func<string, CellValue>, RecordBlank> _blank;

        /// <summary>Pairs a row with an optional rule for a blank column cell.</summary>
        public RecordSetting(RecordRow row, Func<Func<string, CellValue>, RecordBlank> blank = null)
            : this(row, blank, null) { }

        /// <summary>Use a display name without renaming the table column or its edit address.</summary>
        public RecordSetting(RecordRow row, Func<Func<string, CellValue>, RecordBlank> blank, string name)
        {
            if (row == null) throw new ArgumentNullException(nameof(row));
            if (row.IsFixed && blank != null)
                throw new ArgumentException("A fixed row cannot take a blank rule.", nameof(blank));
            Row = row;
            Name = string.IsNullOrWhiteSpace(name) ? Id : name;
            _blank = blank;
        }

        /// <summary>The column or fixed row.</summary>
        public RecordRow Row { get; }

        /// <summary>The column header or the fixed row's label.</summary>
        public string Id => Row.Header ?? Row.Label;

        /// <summary>The label used by the settings editor and search.</summary>
        public string Name { get; }

        /// <summary>Works out what a blank takes from the record's current values by header.</summary>
        public RecordBlank BlankOf(Func<string, CellValue> values) => _blank?.Invoke(values) ?? RecordBlank.Nothing;
    }

    /// <summary>
    /// One topic in the settings index. Each icon shape in the 24 by 24 box is written as
    /// <c>path</c> followed by SVG path data (M, L, H, V, C, S, Q, A, Z in either case),
    /// <c>line x1 y1 x2 y2</c>, <c>circle cx cy r</c>, <c>rect x y width height radius</c>,
    /// or <c>polyline</c> followed by coordinate pairs.
    /// </summary>
    public sealed class RecordTopic
    {
        /// <summary>Creates a topic of rows, in display order.</summary>
        public RecordTopic(string id, string group, string title, IEnumerable<string> icon, IEnumerable<RecordSetting> settings)
            : this(id, group, title, icon, settings, null) { }

        /// <summary>Creates a topic with an optional illustrated guide for its four cover and spacing settings.</summary>
        public RecordTopic(string id, string group, string title, IEnumerable<string> icon, IEnumerable<RecordSetting> settings,
            RecordCover cover)
            : this(id, group, title, icon, settings, cover, null) { }

        /// <summary>Creates a topic of rows with the illustrated guide for those rows, if any.</summary>
        public RecordTopic(string id, string group, string title, IEnumerable<string> icon, IEnumerable<RecordSetting> settings,
            RecordCover cover, RecordLaps laps)
            : this(id, group, title, icon, settings, cover, laps, null) { }

        /// <summary>Creates a topic of rows with a guide matching the supplied settings.</summary>
        public RecordTopic(string id, string group, string title, IEnumerable<string> icon, IEnumerable<RecordSetting> settings,
            RecordCover cover, RecordLaps laps, RecordHead head)
            : this(id, group, title, icon)
        {
            var rows = settings?.ToList();
            if (rows == null || rows.Count == 0 || rows.Any(row => row == null))
                throw new ArgumentException("A topic needs at least one setting and none can be null.", nameof(settings));
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in rows)
                if (!ids.Add(row.Id)) throw new ArgumentException("Setting ids must be unique within a topic.", nameof(settings));
            if (cover != null && (rows.Count != 4 || rows.Any(s => s.Row.IsFixed || s.Row.UnitHeader != null)))
                throw new ArgumentException("The cover guide needs four value columns with fixed units.", nameof(settings));
            if (laps != null && (rows.Count != 5 || !rows[4].Row.IsFixed
                || rows.Take(4).Any(s => s.Row.IsFixed || s.Row.UnitHeader != null)))
                throw new ArgumentException("The lap guide needs four columns and a fixed minimum.", nameof(settings));
            if (head != null && (rows.Count != 5 || rows.Any(s => s.Row.IsFixed) || rows[0].Row.UnitHeader == null
                || rows.Skip(1).Any(s => s.Row.UnitHeader != null)))
                throw new ArgumentException("The head guide needs five settings with a selectable unit on the first.", nameof(settings));
            Settings = rows.AsReadOnly();
            Cover = cover;
            Laps = laps;
            Head = head;
        }

        /// <summary>Creates a topic of choices that one cell keeps together.</summary>
        public RecordTopic(string id, string group, string title, IEnumerable<string> icon, RecordChoices choices)
            : this(id, group, title, icon)
        {
            Choices = choices ?? throw new ArgumentException("A topic of choices needs its choices.", nameof(choices));
            Settings = Array.Empty<RecordSetting>();
        }

        private RecordTopic(string id, string group, string title, IEnumerable<string> icon)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A topic needs an id.", nameof(id));
            if (string.IsNullOrWhiteSpace(group)) throw new ArgumentException("A topic needs a group.", nameof(group));
            if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("A topic needs a title.", nameof(title));

            var shapes = icon?.ToList();
            if (shapes == null || shapes.Count == 0 || shapes.Any(string.IsNullOrWhiteSpace))
                throw new ArgumentException("A topic needs an icon with nonblank shapes.", nameof(icon));

            Id = id;
            Group = group;
            Title = title;
            Icon = shapes.AsReadOnly();
        }

        /// <summary>The topic's identifier.</summary>
        public string Id { get; }

        /// <summary>The group that holds the topic in the index.</summary>
        public string Group { get; }

        /// <summary>The topic's heading.</summary>
        public string Title { get; }

        /// <summary>The icon's shapes in drawing order.</summary>
        public IReadOnlyList<string> Icon { get; }

        /// <summary>The topic's rows in display order, empty for a topic of choices.</summary>
        public IReadOnlyList<RecordSetting> Settings { get; }

        /// <summary>The choices, or null for a topic of rows.</summary>
        public RecordChoices Choices { get; }

        /// <summary>The guide to the side cover, bottom cover, minimum gap and lap rule in that order, if supplied.</summary>
        public RecordCover Cover { get; }

        /// <summary>The guide to the three lap lengths, bundle stagger and fixed minimum, if supplied.</summary>
        public RecordLaps Laps { get; }

        /// <summary>The elevation guide for the pile head settings, if supplied.</summary>
        public RecordHead Head { get; }
    }
}

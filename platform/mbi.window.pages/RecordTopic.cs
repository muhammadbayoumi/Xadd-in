using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.window;

namespace mbi.window.pages
{
    /// <summary>What a blank cell stands for, without writing anything to the record.</summary>
    public sealed class RecordBlank
    {
        /// <summary>Gives the value and, optionally, the words to show in its place.</summary>
        public RecordBlank(CellValue value, string words = null)
        {
            if (words != null && string.IsNullOrWhiteSpace(words))
                throw new ArgumentException("The words for a blank cannot be empty.", nameof(words));
            Value = value;
            Words = words;
        }

        /// <summary>A blank with neither a value nor words.</summary>
        public static RecordBlank Nothing { get; } = new RecordBlank(CellValue.Empty);

        /// <summary>The single value a blank takes, or an empty cell if there is no single value.</summary>
        public CellValue Value { get; }

        /// <summary>The words to show, or null to show the value itself.</summary>
        public string Words { get; }
    }

    /// <summary>One setting in a topic, with the rule for a blank column if it has one.</summary>
    public sealed class RecordSetting
    {
        private readonly Func<Func<string, CellValue>, RecordBlank> _blank;

        /// <summary>Pairs a column with its optional rule. A fixed row has no cell to leave blank.</summary>
        public RecordSetting(RecordRow row, Func<Func<string, CellValue>, RecordBlank> blank = null)
        {
            Row = row ?? throw new ArgumentNullException(nameof(row));
            if (row.IsFixed && blank != null)
                throw new ArgumentException("A fixed row cannot have a rule for a blank.", nameof(blank));
            _blank = blank;
        }

        /// <summary>The column or fixed row the product supplies.</summary>
        public RecordRow Row { get; }

        /// <summary>The column header or, for a fixed row, its label.</summary>
        public string Id => Row.Header ?? Row.Label;

        /// <summary>Asks the rule with the current record's values by header, or gives nothing if there is no answer.</summary>
        public RecordBlank BlankOf(Func<string, CellValue> values) => _blank?.Invoke(values) ?? RecordBlank.Nothing;
    }

    /// <summary>A topic in a record's index, with its settings in display order.</summary>
    public sealed class RecordTopic
    {
        /// <summary>Makes a topic with at least one icon shape and one setting. Setting ids are unique ignoring case.</summary>
        public RecordTopic(string id, string group, string title, IEnumerable<string> icon, IEnumerable<RecordSetting> settings)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A topic needs an id.", nameof(id));
            if (string.IsNullOrWhiteSpace(group)) throw new ArgumentException("A topic needs a group.", nameof(group));
            if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("A topic needs a title.", nameof(title));
            var shapes = icon?.ToList();
            if (shapes == null || shapes.Count == 0 || shapes.Any(string.IsNullOrWhiteSpace))
                throw new ArgumentException("A topic needs icon shapes, none blank.", nameof(icon));

            var rows = settings?.ToList();
            if (rows == null || rows.Count == 0)
                throw new ArgumentException("A topic needs at least one setting.", nameof(settings));
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var setting in rows)
            {
                if (setting == null) throw new ArgumentException("A setting cannot be null.", nameof(settings));
                if (!ids.Add(setting.Id)) throw new ArgumentException("Setting ids must be unique in a topic.", nameof(settings));
            }

            Id = id;
            Group = group;
            Title = title;
            Icon = shapes.AsReadOnly();
            Settings = rows.AsReadOnly();
        }

        /// <summary>The product's key for the topic.</summary>
        public string Id { get; }

        /// <summary>The heading above this group of topics.</summary>
        public string Group { get; }

        /// <summary>The topic's name in the index.</summary>
        public string Title { get; }

        /// <summary>The product's icon shapes in a 24 by 24 box.</summary>
        public IReadOnlyList<string> Icon { get; }

        /// <summary>The topic's settings in order.</summary>
        public IReadOnlyList<RecordSetting> Settings { get; }
    }
}

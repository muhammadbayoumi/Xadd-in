using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;

namespace mbi.window.pages
{
    /// <summary>One editable or fixed line in a list of choices.</summary>
    public sealed class RecordChoice
    {
        private RecordChoice(string id, string group, string title, string words, string note)
        {
            Id = Required(id, nameof(id));
            Group = Required(group, nameof(group));
            Title = Required(title, nameof(title));
            Words = Required(words, nameof(words));
            Note = note;
        }

        /// <summary>Gives an editable line its options and recommended index.</summary>
        public RecordChoice(string id, string group, string title, string words, IEnumerable<string> options,
            int usual, string note = null) : this(id, group, title, words, note)
        {
            var list = options?.ToList();
            if (list == null || list.Count < 2 || list.Any(string.IsNullOrWhiteSpace)
                || list.Distinct(StringComparer.Ordinal).Count() != list.Count)
                throw new ArgumentException("Give at least two distinct, nonblank options.", nameof(options));
            if (usual < 0 || usual >= list.Count)
                throw new ArgumentException("Recommend an option in the list.", nameof(usual));
            Options = list.AsReadOnly();
            Usual = usual;
        }

        private RecordChoice(string id, string group, string title, string words, string always, string note)
            : this(id, group, title, words, note)
        {
            AlwaysText = Required(always, nameof(always));
            Options = Array.Empty<string>();
            Usual = -1;
        }

        /// <summary>Gives a fixed line text in place of a control.</summary>
        public static RecordChoice Always(string id, string group, string title, string words, string always, string note = null)
            => new RecordChoice(id, group, title, words, always, note);

        internal static string Required(string text, string parameter) => string.IsNullOrWhiteSpace(text)
            ? throw new ArgumentException("A choice needs nonblank text.", parameter) : text;

        internal bool IsFixed => AlwaysText != null;

        /// <summary>The line identifier.</summary>
        public string Id { get; }
        /// <summary>The heading this line stands under.</summary>
        public string Group { get; }
        /// <summary>The line title.</summary>
        public string Title { get; }
        /// <summary>The sentence describing the line.</summary>
        public string Words { get; }
        /// <summary>Optional words beside the identifier.</summary>
        public string Note { get; }
        /// <summary>What a fixed line shows in place of a control, or null for an editable one.</summary>
        public string AlwaysText { get; }
        /// <summary>The options in display order, empty for a fixed line.</summary>
        public IReadOnlyList<string> Options { get; }
        /// <summary>The recommended index, or -1 for a fixed line.</summary>
        public int Usual { get; }
    }

    /// <summary>The product's labels for a list of choices.</summary>
    public sealed class RecordChoiceWords
    {
        /// <summary>Supplies the column heads, item and group labels, and introduction.</summary>
        public RecordChoiceWords(string name, string value, string usual, string one, string all, string note)
        {
            Name = RecordChoice.Required(name, nameof(name));
            Value = RecordChoice.Required(value, nameof(value));
            Usual = RecordChoice.Required(usual, nameof(usual));
            One = RecordChoice.Required(one, nameof(one));
            All = RecordChoice.Required(all, nameof(all));
            Note = RecordChoice.Required(note, nameof(note));
        }

        /// <summary>The name column heading.</summary>
        public string Name { get; }
        /// <summary>The value column heading.</summary>
        public string Value { get; }
        /// <summary>The recommendation column heading.</summary>
        public string Usual { get; }
        /// <summary>The word for one line.</summary>
        public string One { get; }
        /// <summary>The label for all groups.</summary>
        public string All { get; }
        /// <summary>The sentence under the heading.</summary>
        public string Note { get; }
    }

    /// <summary>Choices kept together in a single cell whose format the product defines.</summary>
    public sealed class RecordChoices
    {
        private readonly Dictionary<string, RecordChoice> _byId = new Dictionary<string, RecordChoice>(StringComparer.Ordinal);
        private readonly Func<CellValue, string, int> _chosen;
        private readonly Func<CellValue, string, int, string> _with;
        private readonly Func<CellValue, string> _line;

        /// <summary>Pairs an ordered list with the product's rules for reading, editing and describing the cell.</summary>
        public RecordChoices(string header, RecordChoiceWords words, IEnumerable<RecordChoice> items,
            Func<CellValue, string, int> chosen, Func<CellValue, string, int, string> with, Func<CellValue, string> line)
        {
            Header = RecordChoice.Required(header, nameof(header));
            Words = words ?? throw new ArgumentNullException(nameof(words));
            _chosen = chosen ?? throw new ArgumentNullException(nameof(chosen));
            _with = with ?? throw new ArgumentNullException(nameof(with));
            _line = line ?? throw new ArgumentNullException(nameof(line));

            var list = items?.ToList();
            if (list == null || list.Count == 0 || list.Any(item => item == null))
                throw new ArgumentException("Give at least one choice and no nulls.", nameof(items));
            var groups = new HashSet<string>(StringComparer.Ordinal);
            string previous = null;
            foreach (var item in list)
            {
                if (_byId.ContainsKey(item.Id))
                    throw new ArgumentException("Choice ids must be unique.", nameof(items));
                _byId.Add(item.Id, item);
                if (!StringComparer.Ordinal.Equals(previous, item.Group) && !groups.Add(item.Group))
                    throw new ArgumentException("Keep the choices of each group together.", nameof(items));
                previous = item.Group;
            }
            Items = list.AsReadOnly();
        }

        /// <summary>The column holding the choices.</summary>
        public string Header { get; }
        /// <summary>The labels for this list.</summary>
        public RecordChoiceWords Words { get; }
        /// <summary>The lines in display order.</summary>
        public IReadOnlyList<RecordChoice> Items { get; }

        private RecordChoice Find(string id)
        {
            if (id == null || !_byId.TryGetValue(id, out var item))
                throw new ArgumentException("Unknown choice.", nameof(id));
            return item;
        }

        /// <summary>Returns the selected index, or -1 for a fixed line.</summary>
        public int Chosen(CellValue cell, string id)
        {
            var item = Find(id);
            if (item.IsFixed) return -1;
            int option = _chosen(cell, id);
            if (option < 0 || option >= item.Options.Count)
                throw new InvalidOperationException("The selected option is outside the list.");
            return option;
        }

        /// <summary>Returns the cell text after changing one editable choice.</summary>
        public string With(CellValue cell, string id, int option)
        {
            var item = Find(id);
            if (option < 0 || option >= item.Options.Count)
                throw new ArgumentException("The choice does not offer this option.", nameof(option));
            return _with(cell, id, option) ?? string.Empty;
        }

        /// <summary>Describes all the choices in the product's words.</summary>
        public string Line(CellValue cell) => _line(cell) ?? string.Empty;
    }
}

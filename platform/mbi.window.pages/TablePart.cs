using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.window;

namespace mbi.window.pages
{
    /// <summary>
    /// Adds related cell sets to a window edit. The answer is null, or why the whole step is refused and what to do about it. An unread
    /// table gives null.
    /// </summary>
    public delegate string RelatedEdits(EditBatch batch, Func<string, TableSnapshot> read);

    /// <summary>
    /// One table of a page: which one it is, and all that the product adds to its cells and its words. The rows are not here: a
    /// window reads them from the project (<see cref="mbi.platform.modules.IProject.Edits"/>), and every change goes there too.
    /// </summary>
    public sealed class TablePart
    {
        /// <summary>Creates a table's part of a page.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="schema"/> is null.</exception>
        public TablePart(TableSchema schema) => Schema = schema ?? throw new ArgumentNullException(nameof(schema));

        private TablePart(TablePart from)
        {
            Schema = from.Schema;
            Caption = from.Caption;
            Kinds = from.Kinds;
            About = from.About;
            WhyNoRows = from.WhyNoRows;
            Words = from.Words;
            Derived = from.Derived;
            Fallbacks = from.Fallbacks;
            Lists = from.Lists;
            Shows = from.Shows;
            DraftChoice = from.DraftChoice;
            ChoiceTable = from.ChoiceTable;
            CanShow = from.CanShow;
            ForChoice = from.ForChoice;
            NewRow = from.NewRow;
            Filled = from.Filled;
            AfterDelete = from.AfterDelete;
            RowsBeside = from.RowsBeside;
            Related = from.Related;
            RefusalWords = from.RefusalWords;
            FaultsInFindings = from.FaultsInFindings;
            AddCopiesLast = from.AddCopiesLast;
            WriteCopy = from.WriteCopy;
            KeepsRow = from.KeepsRow;
        }

        /// <summary>The table's columns.</summary>
        public TableSchema Schema { get; }

        /// <summary>The words over the table where a page has several, or null.</summary>
        public string Caption { get; private set; }

        /// <summary>Whether the Add line explains typed, inherited and derived values.</summary>
        public bool Kinds { get; private set; }

        /// <summary>The id of the tab that explains the columns, or null.</summary>
        public string About { get; private set; }

        /// <summary>Why the project has no such table to show, in the user's words, or null where it has one.</summary>
        public string WhyNoRows { get; private set; }

        /// <summary>The words of adding a row and of having none, or null for a table that takes no row.</summary>
        public TablePartWords Words { get; private set; }

        /// <summary>The columns the product works out, each after the column it names.</summary>
        public IReadOnlyList<DerivedColumn> Derived { get; private set; } = new DerivedColumn[0];

        /// <summary>What a blank cell shows until a value is typed over it.</summary>
        public IReadOnlyList<BlankFallback> Fallbacks { get; private set; } = new BlankFallback[0];

        /// <summary>The columns that offer a list.</summary>
        public IReadOnlyList<PickList> Lists { get; private set; } = new PickList[0];

        /// <summary>Whether a row is shown, from its values by header; null shows every row.</summary>
        public Func<IReadOnlyDictionary<string, CellValue>, bool> Shows { get; private set; }

        internal string DraftChoice { get; private set; }
        // Follow a key once per comparison. The final read distinguishes a deletion from a rename.
        internal static string FollowChoice(string name, ModelChange change, TableSnapshot choices)
        {
            foreach (var group in change.Rekeyed.Where(c => c.TableId == choices.TableId).GroupBy(c => c.Comparison))
                name = group.FirstOrDefault(c => TableReading.KeyComparer.Equals(c.OldKey, name))?.NewKey ?? name;
            // A change of case alone has no KeyChange. Use the final spelling for the draft's fill too.
            return change.IsLast ? choices.Rows.FirstOrDefault(r => TableReading.KeyComparer.Equals(r.Key, name))?.Key : name;
        }

        internal string ChoiceTable { get; private set; }
        internal Func<IReadOnlyDictionary<string, CellValue>, bool> CanShow { get; private set; }
        internal Func<string, TablePart> ForChoice { get; private set; }

        /// <summary>Follows a draft's choice and asks whether any current choice can show a saved row.</summary>
        public TablePart FollowingChoices(string table, Func<string, TablePart> forChoice,
            Func<IReadOnlyDictionary<string, CellValue>, bool> canShow) => With(p =>
        {
            p.ChoiceTable = table;
            p.ForChoice = forChoice;
            p.CanShow = canShow;
        });

        /// <summary>The values and the place a row the user adds is given, or null: it goes to the end with what was typed.
        /// Capture the choice when making the part. A row begun under it can be sent after another choice.</summary>
        public Func<NewRowRead, NewRowFill> NewRow { get; private set; }

        /// <summary>
        /// The columns the page fills itself, such as the type and the number of a chosen type's zones: the user types and pastes
        /// nothing there, and their values look worked out. Named as the table names them.
        /// </summary>
        public IReadOnlyList<string> Filled { get; private set; } = new string[0];

        /// <summary>The cells set on the rows left as the user deletes rows, in the same step, or null.</summary>
        public Func<RowsDeleted, IReadOnlyList<RowSet>> AfterDelete { get; private set; }

        /// <summary>The words of a refused edit, from its ticket and the table as read; null, or a null it gives, says the service's.</summary>
        public Func<EditTicket, TableSnapshot, string> RefusalWords { get; private set; }

        /// <summary>Whether a row's own faults come with the project's findings, so that a cell carries one note and not two.</summary>
        public bool FaultsInFindings { get; private set; }

        /// <summary>Whether the Add button starts a row with the last one's values (<see cref="AddedRow"/>). The empty last line never does.</summary>
        public bool AddCopiesLast { get; private set; }

        /// <summary>Whether Add sends a copied row immediately. An empty row still waits for input.</summary>
        public bool WriteCopy { get; private set; }

        /// <summary>
        /// The values a row added by the Add button starts with, by header: all that the last one holds but its key, which the
        /// user types, and an error, which is no value to copy. None where the part does not copy, or there is no last row.
        /// </summary>
        /// <param name="last">The last row shown that holds a value, or null for none.</param>
        public IReadOnlyDictionary<string, CellValue> AddedRow(IReadOnlyDictionary<string, CellValue> last)
        {
            var values = new Dictionary<string, CellValue>(TableHeaders.Comparer);
            if (!AddCopiesLast || last == null) return values;
            foreach (ColumnSpec column in Schema.Columns.Where(c => !Schema.KeyHeaders.Contains(c.Header, TableHeaders.Comparer)))
                if (last.TryGetValue(column.Header, out CellValue value) && !value.IsBlank && value.Kind != CellKind.Error) values[column.Header] = value;
            return values;
        }

        /// <summary>The same part with words over the table.</summary>
        public TablePart WithCaption(string caption) => With(p => p.Caption = caption);

        /// <summary>The same part with a key to the kinds of values.</summary>
        public TablePart WithKinds() => With(p => p.Kinds = true);

        /// <summary>The same part with a tab that explains its columns.</summary>
        /// <exception cref="ArgumentException">The tab id is blank.</exception>
        public TablePart WithAbout(string tabId) => With(p => p.About = string.IsNullOrWhiteSpace(tabId)
            ? throw new ArgumentException("The tab id is missing.", nameof(tabId)) : tabId);

        /// <summary>The same part, saying why the project has no such table to show.</summary>
        public TablePart WithNoRows(string why) => With(p => p.WhyNoRows = why);

        /// <summary>The same part, taking rows, with the words of adding one and of having none.</summary>
        public TablePart WithWords(TablePartWords words) => With(p => p.Words = words);

        /// <summary>The same part with columns the product works out.</summary>
        /// <exception cref="ArgumentException">The table has no such column for one to follow, or a column has the header already: a window finds a column by it.</exception>
        public TablePart WithDerived(IEnumerable<DerivedColumn> derived) => With(p =>
        {
            p.Derived = PageData.Copy(derived, nameof(derived));
            var headers = new HashSet<string>(p.Schema.Columns.Select(c => c.Header), TableHeaders.Comparer);
            foreach (DerivedColumn column in p.Derived)
            {
                p.Need(column.After, nameof(derived));
                if (!headers.Add(TableHeaders.Normalize(column.Header))) throw new ArgumentException(p.Schema.DefaultName + " already has a column " + column.Header + ".", nameof(derived));
            }
        });

        /// <summary>The same part with what its blank cells show.</summary>
        /// <exception cref="ArgumentException">The table has no such column.</exception>
        public TablePart WithFallbacks(IEnumerable<BlankFallback> fallbacks) => With(p =>
        {
            p.Fallbacks = PageData.Copy(fallbacks, nameof(fallbacks));
            foreach (BlankFallback fallback in p.Fallbacks) p.Need(fallback.Header, nameof(fallbacks));
        });

        /// <summary>The same part with columns that offer a list.</summary>
        /// <exception cref="ArgumentException">The table has no such column, or a column has two lists.</exception>
        public TablePart WithLists(params PickList[] lists) => With(p =>
        {
            p.Lists = PageData.Copy(lists, nameof(lists));
            foreach (PickList list in p.Lists) p.Need(list.Header, nameof(lists));
            if (p.Lists.Select(l => TableHeaders.Normalize(l.Header)).Distinct(TableHeaders.Comparer).Count() != p.Lists.Count)
                throw new ArgumentException("A column has one list.", nameof(lists));
        });

        /// <summary>Shows saved rows the filter accepts and unwritten rows begun under the same choice.
        /// Omitting draftChoice shares unwritten rows across filters that omit it.</summary>
        public TablePart Showing(Func<IReadOnlyDictionary<string, CellValue>, bool> shows, string draftChoice = null) => With(p =>
        {
            p.Shows = shows;
            p.DraftChoice = draftChoice;
        });

        /// <summary>
        /// The same part, giving an added row its values and its place. Every column it fills itself is named in
        /// <paramref name="filled"/>, so that nothing typed there is lost.
        /// </summary>
        /// <exception cref="ArgumentException">The table has no such column.</exception>
        public TablePart WithNewRow(Func<NewRowRead, NewRowFill> newRow, params string[] filled) => With(p =>
        {
            p.NewRow = newRow;
            p.Filled = PageData.Copy(PageData.Copy(filled, nameof(filled)).Select(header => p.Need(header, nameof(filled))), nameof(filled));
        });

        /// <summary>Rows to insert with the first name of a row copied by Add, or null.</summary>
        public Func<RowCopied, IReadOnlyList<RowBeside>> RowsBeside { get; private set; }

        /// <summary>The same part, inserting other tables' rows when a copy gets its name.</summary>
        public TablePart WithRowsBeside(Func<RowCopied, IReadOnlyList<RowBeside>> rowsBeside) => With(p => p.RowsBeside = rowsBeside);

        /// <summary>Other tables' cell changes that go with the user's edit.</summary>
        public RelatedEdits Related { get; private set; }

        /// <summary>Includes the product's related cells in the same undo step.</summary>
        public TablePart WithRelatedEdits(RelatedEdits related) => With(p => p.Related = related);

        /// <summary>The same part, setting cells on the rows a delete leaves.</summary>
        public TablePart WithAfterDelete(Func<RowsDeleted, IReadOnlyList<RowSet>> afterDelete) => With(p => p.AfterDelete = afterDelete);

        /// <summary>The same part, saying a refused edit in the product's words.</summary>
        public TablePart WithRefusalWords(Func<EditTicket, TableSnapshot, string> words) => With(p => p.RefusalWords = words);

        /// <summary>The same part, leaving a row's own faults to the project's findings.</summary>
        public TablePart WithFaultsInFindings() => With(p => p.FaultsInFindings = true);

        /// <summary>Whether its one row is shown with nothing filled in too, when the project reads none.</summary>
        public bool KeepsRow { get; private set; }

        /// <summary>The same part, as the one row of a record.</summary>
        public TablePart KeepingRow() => With(p => p.KeepsRow = true);

        /// <summary>The same part, whose Add button starts a row with the last one's values but its key.</summary>
        public TablePart WithAddCopyingLast(bool writeCopy = false) => With(p =>
        {
            p.AddCopiesLast = true;
            p.WriteCopy = writeCopy;
        });

        // Refused as the part is made, not once a window draws it; the header as the table names it.
        internal string Need(string header, string name)
        {
            ColumnSpec column = Schema.Columns.FirstOrDefault(c => TableHeaders.Comparer.Equals(c.Header, TableHeaders.Normalize(header)));
            return column?.Header ?? throw new ArgumentException(Schema.DefaultName + " has no column " + header + ".", name);
        }

        private TablePart With(Action<TablePart> set)
        {
            var copy = new TablePart(this);
            set(copy);
            return copy;
        }
    }

    /// <summary>The words of a table that takes rows.</summary>
    public sealed class TablePartWords
    {
        /// <summary>Creates the words.</summary>
        /// <param name="add">The button that adds a row, such as "Add pile type".</param>
        /// <param name="newRow">What the empty last row says, such as "New pile type".</param>
        /// <param name="empty">What the table says while it has no row, or none that is shown.</param>
        /// <param name="rowMarks">Whether a narrow column stands at the left of the rows, with the new row's star. It holds no number (#1887).</param>
        /// <exception cref="ArgumentException">A word is blank.</exception>
        public TablePartWords(string add, string newRow, string empty, bool rowMarks = false)
        {
            Add = Need(add, nameof(add));
            NewRow = Need(newRow, nameof(newRow));
            Empty = Need(empty, nameof(empty));
            RowMarks = rowMarks;
        }

        /// <summary>The button that adds a row.</summary>
        public string Add { get; }

        /// <summary>What the empty last row says.</summary>
        public string NewRow { get; }

        /// <summary>What the table says while it shows no row.</summary>
        public string Empty { get; }

        /// <summary>Whether a narrow column stands at the left of the rows, with the new row's star. It holds no number (#1887).</summary>
        public bool RowMarks { get; }

        private static string Need(string text, string name)
            => string.IsNullOrWhiteSpace(text) ? throw new ArgumentException("The words are missing.", name) : text;
    }

    /// <summary>A column's list: the user picks from it, and may still type a value that is not in it.</summary>
    public sealed class PickList
    {
        /// <summary>Creates a column's list.</summary>
        /// <param name="header">The column.</param>
        /// <param name="items">What the list offers, in order. None offers no list and marks nothing.</param>
        /// <param name="offList">What the cell's note says of a value that is not in the list, or null for no note.</param>
        /// <exception cref="ArgumentNullException"><paramref name="header"/> or <paramref name="items"/> is null.</exception>
        public PickList(string header, IEnumerable<string> items, Func<string, string> offList = null)
        {
            Header = header ?? throw new ArgumentNullException(nameof(header));
            Items = PageData.Copy(items ?? throw new ArgumentNullException(nameof(items)), nameof(items));
            OffList = offList;
        }

        /// <summary>The column.</summary>
        public string Header { get; }

        /// <summary>What the list offers, in order.</summary>
        public IReadOnlyList<string> Items { get; }

        /// <summary>What the cell's note says of a value that is not in the list, or null.</summary>
        public Func<string, string> OffList { get; }
    }
}

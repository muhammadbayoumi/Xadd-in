using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;

namespace mbi.platform.projects
{
    /// <summary>
    /// A column that names a row of another table by its key, such as the pile type a pile is of. The product says which columns do: a
    /// column's name alone never tells (#1956, section 4.1).
    /// </summary>
    public sealed class KeyLink
    {
        /// <summary>Links a column to a table.</summary>
        /// <param name="tableId">The table the column stands in.</param>
        /// <param name="header">The column's header.</param>
        /// <param name="targetTableId">The table whose rows it names. That table's key is one column, and no link.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public KeyLink(string tableId, string header, string targetTableId)
        {
            TableId = tableId ?? throw new ArgumentNullException(nameof(tableId));
            Header = header ?? throw new ArgumentNullException(nameof(header));
            TargetTableId = targetTableId ?? throw new ArgumentNullException(nameof(targetTableId));
        }

        /// <summary>The table the column stands in.</summary>
        public string TableId { get; }

        /// <summary>The column's header.</summary>
        public string Header { get; }

        /// <summary>The table whose rows it names.</summary>
        public string TargetTableId { get; }
    }

    /// <summary>What a join has to tell the user.</summary>
    public enum JoinNoteKind
    {
        /// <summary>A cell was changed here and there: the other program's value stands. The cells hold both.</summary>
        CellsTaken,

        /// <summary>A row was changed here and there in different cells, a row counting with every row that names it. Both changes stand, and the other program may have given its name to another row.</summary>
        ChangedTwice,

        /// <summary>A row is gone there and was changed here, so it stays. The rows are those that are new there.</summary>
        KeptGoneThere,

        /// <summary>A row is gone here and was changed there, so it stays.</summary>
        KeptGoneHere,

        /// <summary>The parts of a row, such as a type's zones, were taken whole from one side. The cells are the other side's changes, which went.</summary>
        PartsTaken,

        /// <summary>The names changed there too, so the renames made here were taken back. The rows are the names that went, and the cells give each its old name.</summary>
        NamesTakenBack,

        /// <summary>
        /// Rows that share the name, or have none, were changed on both sides: the other program's stand, and beside them those this window changed.
        /// Or two rows ended with one name that neither side gave to two, such as a rename taken back onto a new row of the old name.
        /// </summary>
        NameTwice,

        /// <summary>The table is gone there, so this window's stays.</summary>
        TableGone,

        /// <summary>A column is gone there, and a value typed here stood in it.</summary>
        ColumnGone,

        /// <summary>A formula stands in the cell in the open workbook, so its value stands here too, and what was typed here is gone. The cells hold both.</summary>
        FormulaStands,

        /// <summary>Both copies changed the product document and the other copy took precedence.</summary>
        DataTaken,
    }

    /// <summary>One cell of what a join tells.</summary>
    public sealed class JoinCell
    {
        internal JoinCell(string tableId, string key, string header, CellValue here, CellValue there, bool changedHere, bool changedThere, int row, int column)
        {
            TableId = tableId;
            Key = key;
            Header = header;
            Here = here;
            There = there;
            ChangedHere = changedHere;
            ChangedThere = changedThere;
            _row = row;
            _column = column;
        }

        // The join's own numbers of its row and its column, which their names do not tell: a row can have another on each side, and two columns one.
        private readonly int _row, _column;

        /// <summary>Whether the two are one cell, whatever each side calls its row.</summary>
        internal bool IsOf(JoinCell other) => TableId == other.TableId && _row == other._row && _column == other._column;

        /// <summary>Its table.</summary>
        public string TableId { get; }

        /// <summary>The key of its row, as its side has it.</summary>
        public string Key { get; }

        /// <summary>Its column's header.</summary>
        public string Header { get; }

        /// <summary>What this window has in it.</summary>
        public CellValue Here { get; }

        /// <summary>What the other program has in it.</summary>
        public CellValue There { get; }

        /// <summary>Whether this window changed it.</summary>
        public bool ChangedHere { get; }

        /// <summary>Whether the other program changed it.</summary>
        public bool ChangedThere { get; }
    }

    /// <summary>One thing a join has to tell the user. The words are the window's.</summary>
    public sealed class JoinNote
    {
        private static readonly IReadOnlyList<JoinCell> NoCells = new JoinCell[0];
        private static readonly IReadOnlyList<string> NoRows = new string[0];

        internal JoinNote(JoinNoteKind kind, string tableId, string key, IReadOnlyList<JoinCell> cells = null, IReadOnlyList<string> rows = null)
        {
            Kind = kind;
            TableId = tableId;
            Key = key;
            Cells = cells ?? NoCells;
            Rows = rows ?? NoRows;
        }

        /// <summary>What happened.</summary>
        public JoinNoteKind Kind { get; }

        /// <summary>The table it happened in.</summary>
        public string TableId { get; }

        /// <summary>The key of the row it is about, as the joined project has it, or null where it is about the table.</summary>
        public string Key { get; }

        /// <summary>The cells it is about.</summary>
        public IReadOnlyList<JoinCell> Cells { get; }

        /// <summary>The keys of the other rows it is about.</summary>
        public IReadOnlyList<string> Rows { get; }
    }

    /// <summary>What came from the other program, in one table: "2 rows added and 1 deleted in Piles, 5 values changed in Pile types".</summary>
    public sealed class JoinArrival
    {
        internal JoinArrival(string tableId, int added, int deleted, int changed)
        {
            TableId = tableId;
            Added = added;
            Deleted = deleted;
            Changed = changed;
        }

        /// <summary>The table.</summary>
        public string TableId { get; }

        /// <summary>The rows that came.</summary>
        public int Added { get; }

        /// <summary>The rows that went.</summary>
        public int Deleted { get; }

        /// <summary>The values that changed in rows that stayed.</summary>
        public int Changed { get; }
    }

    /// <summary>A row of a joined table, by its names: here and there, null where that side had none, and in the result.</summary>
    internal sealed class JoinedRow
    {
        internal JoinedRow(string here, string there, string now)
        {
            Here = here;
            There = there;
            Now = now;
        }

        internal string Here { get; }

        internal string There { get; }

        internal string Now { get; }
    }

    /// <summary>A project joined with what another program made of its file.</summary>
    public sealed class Joined
    {
        internal Joined(IReadOnlyList<TableContent> tables, IReadOnlyDictionary<string, IReadOnlyList<JoinedRow>> rows, IReadOnlyList<JoinNote> notes, IReadOnlyList<JoinArrival> arrivals)
        {
            Rows = rows;
            Tables = tables;
            Notes = notes;
            Arrivals = arrivals;
        }

        /// <summary>Every table, in the format's order.</summary>
        public IReadOnlyList<TableContent> Tables { get; }

        /// <summary>For each table, which row of either side became which row of it. What follows names from one version to the next begins here.</summary>
        internal IReadOnlyDictionary<string, IReadOnlyList<JoinedRow>> Rows { get; }

        /// <summary>The rows of a table by one of their names: those that have it alone. A name of several rows, or none, tells no row.</summary>
        internal IReadOnlyDictionary<string, JoinedRow> By(string tableId, Func<JoinedRow, string> name) => Rows[tableId].Where(r => !string.IsNullOrEmpty(name(r)))
            .GroupBy(name, TableReading.KeyComparer).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.Single(), TableReading.KeyComparer);

        /// <summary>
        /// The names in a table that do not tell the row they told in this window before: a name counts only where one row had it, one row has it
        /// now, and they are one. Of a table that holds what it held, a blank name and one that several rows have still count.
        /// </summary>
        /// <param name="tableId">The table.</param>
        /// <param name="had">The names its rows had in this window.</param>
        /// <param name="isSame">Whether the table holds what it held.</param>
        /// <param name="renamed">Where a workbook's formulas gave rows new names before the join: each name before, and the one the join knew. Null where they gave none.</param>
        internal HashSet<string> Others(string tableId, IReadOnlyList<string> had, bool isSame, IReadOnlyDictionary<string, string> renamed)
        {
            bool Stood(JoinedRow row) => TableReading.KeyComparer.Equals(row.Now, row.Here) && (renamed == null || (renamed.TryGetValue(row.Now, out string given) && TableReading.KeyComparer.Equals(given, row.Now)));
            ILookup<string, string> then = had.ToLookup(n => n, TableReading.KeyComparer);
            return new HashSet<string>(Rows[tableId].GroupBy(r => r.Now, TableReading.KeyComparer).Where(g => !(isSame && (g.Key.Length == 0 || g.Count() > 1)) && !(g.Count() == 1 && then[g.Key].Count() == 1 && Stood(g.Single()))).Select(g => g.Key), TableReading.KeyComparer);
        }

        /// <summary>What the user is told, in the tables' order.</summary>
        public IReadOnlyList<JoinNote> Notes { get; }

        /// <summary>What came from the other program, for each table where something did.</summary>
        public IReadOnlyList<JoinArrival> Arrivals { get; }
    }
}

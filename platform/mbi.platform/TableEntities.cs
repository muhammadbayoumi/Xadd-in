using System;
using System.Collections.Generic;
using mbi.platform.editing;

namespace mbi.platform
{
    /// <summary>
    /// The one way a reference names a row or a cell of a table (#842; design-shell.md 7.6), so a finding, a row's tint and
    /// a drawn shape about the same row meet, and a reference follows its row when the row's key changes
    /// (<see cref="ModelChange.Rekeyed"/>). A row is <c>row</c> / <c>tableId/key</c>, as design 7.6's "supports/A1"
    /// writes it. A cell is <c>cell</c> / <c>tableId/key/header</c>, where the key's <c>\</c> and <c>/</c> are escaped
    /// as <c>\\</c> and <c>\/</c>, so a key that holds a <c>/</c> never meets a header that holds one. Keys are the
    /// <see cref="RowSnapshot.Key"/> a read gives, never a cell's text as typed; they compare as row keys do
    /// (<see cref="EntityRef"/>). The key "" names the row of a table of one row; in a keyed table every row without a key
    /// has it too, so there a reference with the key "" names no single row. A whole table is <c>table</c> / <c>tableId</c>
    /// and a column <c>column</c> / <c>tableId/header</c> (#853); a rekey moves neither.
    /// </summary>
    public static class TableEntities
    {
        /// <summary>The kind of a reference to a row.</summary>
        public const string RowKind = "row";

        /// <summary>The kind of a reference to a cell.</summary>
        public const string CellKind = "cell";

        /// <summary>The kind of a reference to a whole table.</summary>
        public const string TableKind = "table";

        /// <summary>The kind of a reference to a table's column.</summary>
        public const string ColumnKind = "column";

        /// <summary>A reference to a whole table: <c>table</c> / <c>tableId</c>. A rekey never moves it.</summary>
        /// <param name="tableId">The schema's table id; it holds no <c>/</c>.</param>
        /// <exception cref="ArgumentException">The table id is blank or holds a <c>/</c>.</exception>
        public static EntityRef Table(string tableId)
        {
            CheckTable(tableId);
            return new EntityRef(TableKind, tableId);
        }

        /// <summary>
        /// A reference to a table's column: <c>column</c> / <c>tableId/header</c>, the header trimmed as headers are matched
        /// and compared ignoring case. A rekey never moves it.
        /// </summary>
        /// <param name="tableId">The schema's table id; it holds no <c>/</c>.</param>
        /// <param name="header">The column's header.</param>
        /// <exception cref="ArgumentException">The table id is blank or holds a <c>/</c>, or the header is blank.</exception>
        public static EntityRef Column(string tableId, string header)
        {
            CheckTable(tableId);
            if (string.IsNullOrWhiteSpace(header)) throw new ArgumentException("A column names its header.", nameof(header));
            return new EntityRef(ColumnKind, tableId + "/" + TableHeaders.Normalize(header));
        }

        /// <summary>A reference to a table's row.</summary>
        /// <param name="tableId">The schema's table id; it holds no <c>/</c>.</param>
        /// <param name="key">The row's <see cref="RowSnapshot.Key"/>; "" for the row of a table of one row.</param>
        /// <exception cref="ArgumentException">The table id is blank or holds a <c>/</c>.</exception>
        /// <exception cref="ArgumentNullException">The key is null.</exception>
        public static EntityRef Row(string tableId, string key)
        {
            CheckTable(tableId);
            CheckKey(key);
            return new EntityRef(RowKind, tableId + "/" + key);
        }

        /// <summary>A reference to one cell of a table's row.</summary>
        /// <param name="tableId">The schema's table id; it holds no <c>/</c>.</param>
        /// <param name="key">The row's <see cref="RowSnapshot.Key"/>; "" for the row of a table of one row.</param>
        /// <param name="header">The column's header, trimmed as headers are matched; compared ignoring case.</param>
        /// <exception cref="ArgumentException">The table id is blank or holds a <c>/</c>, or the header is blank.</exception>
        /// <exception cref="ArgumentNullException">The key is null.</exception>
        public static EntityRef Cell(string tableId, string key, string header)
        {
            CheckTable(tableId);
            CheckKey(key);
            if (string.IsNullOrWhiteSpace(header)) throw new ArgumentException("A cell names its column's header.", nameof(header));
            return new EntityRef(CellKind, CellPrefix(tableId, key) + TableHeaders.Normalize(header));
        }

        /// <summary>
        /// A reference after one change: a row, or a cell of a row, under the key its row has now; any other reference,
        /// the empty one included, as it is. <see cref="Rekeys"/> says how the change's rekeys are followed.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="change"/> is null.</exception>
        public static EntityRef Repoint(EntityRef subject, ModelChange change)
        {
            if (change == null) throw new ArgumentNullException(nameof(change));
            return new Rekeys(change.Rekeyed).Follow(subject);
        }

        /// <summary>The text a cell reference starts with: up to and with the '/' after its row's escaped key.</summary>
        private static string CellPrefix(string tableId, string key)
            => tableId + "/" + key.Replace("\\", "\\\\").Replace("/", "\\/") + "/";

        /// <summary>
        /// The part of a cell reference's key that names its row (<see cref="CellPrefix"/>), or null when the text is not
        /// in a cell's form. It reads this class's own form only: the table id holds no '/', and in the escaped key every
        /// '/' follows a '\'. A row's key itself is never parsed.
        /// </summary>
        private static string CellRowPrefix(string cellKey)
        {
            int slash = cellKey.IndexOf('/');
            if (slash < 0) return null;
            for (int i = slash + 1; i < cellKey.Length; i++)
            {
                if (cellKey[i] == '\\') i++;
                else if (cellKey[i] == '/') return cellKey.Substring(0, i + 1);
            }
            return null;
        }

        /// <summary>
        /// What a reference of this class's own form names (#870 part 4): its table, and for a row its key, for a column its
        /// header, for a cell both; the others null. False for a reference of any other form, which names no table.
        /// </summary>
        internal static bool TryRead(EntityRef subject, out string tableId, out string key, out string header)
        {
            tableId = key = header = null;
            if (subject.IsEmpty || subject.Key == null) return false;
            string id = subject.Key;
            int slash = id.IndexOf('/');
            switch (subject.Kind)
            {
                case TableKind:
                    if (slash >= 0 || id.Length == 0) return false;
                    tableId = id;
                    return true;
                case RowKind:
                case ColumnKind:
                    if (slash <= 0) return false;
                    tableId = id.Substring(0, slash);
                    if (subject.Kind == RowKind) key = id.Substring(slash + 1);
                    else header = id.Substring(slash + 1);
                    return subject.Kind == RowKind || header.Length > 0;
                case CellKind:
                    string prefix = slash <= 0 ? null : CellRowPrefix(id);
                    if (prefix == null || prefix.Length == id.Length) return false;
                    tableId = id.Substring(0, slash);
                    key = Unescape(id.Substring(slash + 1, prefix.Length - slash - 2));
                    header = id.Substring(prefix.Length);
                    return true;
                default:
                    return false;
            }
        }

        // A cell's key as CellPrefix escaped it: each '\' and '/' follows a '\'.
        private static string Unescape(string escaped)
        {
            if (escaped.IndexOf('\\') < 0) return escaped;
            var text = new System.Text.StringBuilder(escaped.Length);
            for (int i = 0; i < escaped.Length; i++)
            {
                if (escaped[i] == '\\' && i + 1 < escaped.Length) i++;
                text.Append(escaped[i]);
            }
            return text.ToString();
        }

        private static void CheckTable(string tableId)
        {
            if (!TableSchema.IsTableId(tableId))
                throw new ArgumentException("A reference names its table, whose id holds no '/'.", nameof(tableId));
        }

        private static void CheckKey(string key)
        {
            if (key == null) throw new ArgumentNullException(nameof(key), "A reference names its row's key: \"\" for a table of one row.");
        }

        /// <summary>
        /// The rekeys of one <see cref="ModelChange"/>, followed comparison by comparison (<see cref="KeyChange.Comparison"/>):
        /// the window's write, then the user's rekeys by hand found when the table is read (EditService.ReadAgain), so a row
        /// renumbered 2 to 9 by the window and 9 to 7 by hand ends at 7. The rekeys of one comparison happen together, so a
        /// swap of two keys swaps them; if one comparison names an old key twice, the first rekey moves it. Each comparison
        /// is indexed by the reference each old key names, so following a subject costs a lookup per comparison, not a scan
        /// (#843). A rekey that gains or loses a key, or whose table id no reference can name, moves nothing. Never throws.
        /// </summary>
        internal sealed class Rekeys
        {
            private readonly List<Step> _steps = new List<Step>();

            internal Rekeys(IReadOnlyList<KeyChange> changes)
            {
                Step step = null;
                foreach (KeyChange change in changes)
                {
                    if (!TableSchema.IsTableId(change.TableId) || string.IsNullOrEmpty(change.OldKey) || string.IsNullOrEmpty(change.NewKey))
                        continue;
                    if (step == null || step.Comparison != change.Comparison) _steps.Add(step = new Step(change.Comparison));
                    step.Add(change);
                }
            }

            /// <summary>The reference under the key its row has after every rekey of the change.</summary>
            internal EntityRef Follow(EntityRef subject)
            {
                if (_steps.Count == 0 || subject.IsEmpty) return subject;
                bool isRow = string.Equals(subject.Kind, RowKind, StringComparison.Ordinal);
                if (!isRow && !string.Equals(subject.Kind, CellKind, StringComparison.Ordinal)) return subject;

                EntityRef current = subject;
                foreach (Step step in _steps)
                {
                    if (isRow)
                    {
                        if (step.Rows.TryGetValue(current, out KeyChange change)) current = Row(change.TableId, change.NewKey);
                        continue;
                    }
                    string prefix = CellRowPrefix(current.Key);
                    if (prefix != null && step.Cells.TryGetValue(prefix, out KeyChange moved))
                        current = new EntityRef(CellKind, CellPrefix(moved.TableId, moved.NewKey) + current.Key.Substring(prefix.Length));
                }
                return current;
            }

            /// <summary>One comparison's rekeys, by the row reference and the cell prefix each old key names; the first wins.</summary>
            private sealed class Step
            {
                internal Step(int comparison) => Comparison = comparison;

                internal int Comparison { get; }

                internal Dictionary<EntityRef, KeyChange> Rows { get; } = new Dictionary<EntityRef, KeyChange>();

                internal Dictionary<string, KeyChange> Cells { get; } = new Dictionary<string, KeyChange>(TableReading.KeyComparer);

                internal void Add(KeyChange change)
                {
                    EntityRef row = Row(change.TableId, change.OldKey);
                    if (!Rows.ContainsKey(row)) Rows.Add(row, change);
                    string prefix = CellPrefix(change.TableId, change.OldKey);
                    if (!Cells.ContainsKey(prefix)) Cells.Add(prefix, change);
                }
            }
        }
    }
}

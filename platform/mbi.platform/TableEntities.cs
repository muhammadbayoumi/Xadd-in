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
    /// has it too, so there a reference with the key "" names no single row.
    /// </summary>
    public static class TableEntities
    {
        /// <summary>The kind of a reference to a row.</summary>
        public const string RowKind = "row";

        /// <summary>The kind of a reference to a cell.</summary>
        public const string CellKind = "cell";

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
        /// The rekeys of one <see cref="ModelChange"/>, indexed by the reference each old key names, so following a subject
        /// costs a lookup, not a scan (#843 performance). The list is a sequence: the window's rekeys, then the user's by
        /// hand after them (EditService.ReadAgain), so a row renumbered 2 to 9 by the window and 9 to 7 by hand ends at 7.
        /// Rekeys found in one comparison happen together instead, such as a swap of two keys; those name different sheet
        /// rows, so a reference that already moved follows only a later rekey at the sheet row it moved with. A rekey that
        /// gains or loses a key, or whose table id no reference can name, moves nothing. Never throws.
        /// </summary>
        internal sealed class Rekeys
        {
            private readonly IReadOnlyList<KeyChange> _changes;
            private readonly Dictionary<EntityRef, List<int>> _rows = new Dictionary<EntityRef, List<int>>();
            private readonly Dictionary<string, List<int>> _cells = new Dictionary<string, List<int>>(TableReading.KeyComparer);

            internal Rekeys(IReadOnlyList<KeyChange> changes)
            {
                _changes = changes;
                for (int i = 0; i < changes.Count; i++)
                {
                    KeyChange change = changes[i];
                    if (!TableSchema.IsTableId(change.TableId) || string.IsNullOrEmpty(change.OldKey) || string.IsNullOrEmpty(change.NewKey))
                        continue;
                    Add(_rows, Row(change.TableId, change.OldKey), i);
                    Add(_cells, CellPrefix(change.TableId, change.OldKey), i);
                }
            }

            /// <summary>The reference under the key its row has after every rekey of the change.</summary>
            internal EntityRef Follow(EntityRef subject)
            {
                if (_changes.Count == 0 || subject.IsEmpty) return subject;
                bool isRow = string.Equals(subject.Kind, RowKind, StringComparison.Ordinal);
                if (!isRow && !string.Equals(subject.Kind, CellKind, StringComparison.Ordinal)) return subject;

                EntityRef current = subject;
                int last = -1, at = 0;
                while (true)
                {
                    string prefix = isRow ? null : CellRowPrefix(current.Key);
                    List<int> found = null;
                    bool any = isRow ? _rows.TryGetValue(current, out found) : prefix != null && _cells.TryGetValue(prefix, out found);
                    if (!any) return current;

                    int next = -1;
                    foreach (int i in found)
                    {
                        if (i > last && (last < 0 || _changes[i].SheetRow == at)) { next = i; break; }
                    }
                    if (next < 0) return current;

                    KeyChange change = _changes[next];
                    current = isRow
                        ? Row(change.TableId, change.NewKey)
                        : new EntityRef(CellKind, CellPrefix(change.TableId, change.NewKey) + current.Key.Substring(prefix.Length));
                    last = next;
                    at = change.SheetRow;
                }
            }

            private static void Add<TKey>(Dictionary<TKey, List<int>> index, TKey key, int at)
            {
                if (!index.TryGetValue(key, out List<int> list)) index.Add(key, list = new List<int>());
                list.Add(at);
            }
        }
    }
}

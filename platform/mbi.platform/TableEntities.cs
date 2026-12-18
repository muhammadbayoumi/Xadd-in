using System;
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
    /// (<see cref="EntityRef"/>).
    /// </summary>
    public static class TableEntities
    {
        /// <summary>The kind of a reference to a row.</summary>
        public const string RowKind = "row";

        /// <summary>The kind of a reference to a cell.</summary>
        public const string CellKind = "cell";

        /// <summary>A reference to a table's row.</summary>
        /// <param name="tableId">The schema's table id; it holds no <c>/</c>.</param>
        /// <param name="key">The row's <see cref="RowSnapshot.Key"/>; a row without a key has no reference.</param>
        /// <exception cref="ArgumentException">The table id is blank or holds a <c>/</c>, or the key is null or empty.</exception>
        public static EntityRef Row(string tableId, string key)
            => new EntityRef(RowKind, RowText(tableId, key));

        /// <summary>A reference to one cell of a table's row.</summary>
        /// <param name="tableId">The schema's table id; it holds no <c>/</c>.</param>
        /// <param name="key">The row's <see cref="RowSnapshot.Key"/>; a row without a key has no reference.</param>
        /// <param name="header">The column's header, trimmed as headers are matched; compared ignoring case.</param>
        /// <exception cref="ArgumentException">
        /// The table id is blank or holds a <c>/</c>, the key is null or empty, or the header is blank.
        /// </exception>
        public static EntityRef Cell(string tableId, string key, string header)
        {
            if (string.IsNullOrWhiteSpace(header)) throw new ArgumentException("A cell names its column's header.", nameof(header));
            return new EntityRef(CellKind, CellPrefix(tableId, key) + TableHeaders.Normalize(header));
        }

        /// <summary>
        /// A reference after one row's key changed: a row or a cell of the row the change names, now under its new key;
        /// any other reference, the empty one included, as it is. The old reference is built and compared, never parsed.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="change"/> is null.</exception>
        public static EntityRef Repoint(EntityRef subject, KeyChange change)
        {
            if (change == null) throw new ArgumentNullException(nameof(change));
            return TryRepoint(subject, change, out EntityRef moved) ? moved : subject;
        }

        /// <summary>
        /// Whether the change names the row a reference is about, and if so the reference under the new key. Never throws:
        /// a change no reference can name (a key gained or lost, a table id with a <c>/</c>) moves nothing.
        /// </summary>
        internal static bool TryRepoint(EntityRef subject, KeyChange change, out EntityRef moved)
        {
            moved = subject;
            if (subject.IsEmpty || !CanName(change.TableId, change.OldKey) || !CanName(change.TableId, change.NewKey)) return false;

            if (string.Equals(subject.Kind, RowKind, StringComparison.Ordinal))
            {
                if (subject != Row(change.TableId, change.OldKey)) return false;
                moved = Row(change.TableId, change.NewKey);
                return true;
            }

            if (string.Equals(subject.Kind, CellKind, StringComparison.Ordinal))
            {
                // The escaped key holds no bare '/', so the old prefix ends exactly where the cell's key ends, or not at all.
                string oldPrefix = CellPrefix(change.TableId, change.OldKey);
                if (!subject.Key.StartsWith(oldPrefix, StringComparison.OrdinalIgnoreCase)) return false;
                moved = new EntityRef(CellKind, CellPrefix(change.TableId, change.NewKey) + subject.Key.Substring(oldPrefix.Length));
                return true;
            }
            return false;
        }

        private static string RowText(string tableId, string key)
        {
            CheckTable(tableId);
            CheckKey(key);
            return tableId + "/" + key;
        }

        private static string CellPrefix(string tableId, string key)
        {
            CheckTable(tableId);
            CheckKey(key);
            return tableId + "/" + key.Replace("\\", "\\\\").Replace("/", "\\/") + "/";
        }

        private static bool CanName(string tableId, string key)
            => !string.IsNullOrWhiteSpace(tableId) && tableId.IndexOf('/') < 0 && !string.IsNullOrEmpty(key);

        private static void CheckTable(string tableId)
        {
            if (string.IsNullOrWhiteSpace(tableId)) throw new ArgumentException("A reference names its table.", nameof(tableId));
            if (tableId.IndexOf('/') >= 0) throw new ArgumentException("A table id holds no '/'.", nameof(tableId));
        }

        private static void CheckKey(string key)
        {
            if (string.IsNullOrEmpty(key)) throw new ArgumentException("A row without a key has no reference.", nameof(key));
        }
    }
}

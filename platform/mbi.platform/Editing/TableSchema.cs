using System;
using System.Collections.Generic;
using System.Linq;

namespace mbi.platform.editing
{
    /// <summary>Where a module's table sits when it is created: its own sheet, under a title and a description (design 3.6.1; D-X1 A).</summary>
    public sealed class TableSheetLayout
    {
        private static readonly char[] ForbiddenInSheetName = { ':', '\\', '/', '?', '*', '[', ']' };

        /// <summary>Creates a layout. The sheet name keeps Excel's rules: 1 to 31 characters, none of : \ / ? * [ ], no apostrophe at either end, not "History".</summary>
        public TableSheetLayout(string sheetName, string title = null, string description = null)
        {
            if (string.IsNullOrWhiteSpace(sheetName)) throw new ArgumentException("A sheet name is required.", nameof(sheetName));
            if (sheetName.Length > 31) throw new ArgumentException("A sheet name has at most 31 characters.", nameof(sheetName));
            if (sheetName.IndexOfAny(ForbiddenInSheetName) >= 0)
                throw new ArgumentException("A sheet name cannot hold : \\ / ? * [ or ].", nameof(sheetName));
            if (sheetName[0] == '\'' || sheetName[sheetName.Length - 1] == '\'')
                throw new ArgumentException("A sheet name cannot start or end with an apostrophe.", nameof(sheetName));
            if (string.Equals(sheetName, "History", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Excel keeps the sheet name History for itself.", nameof(sheetName));

            SheetName = sheetName;
            Title = title;
            Description = description;
        }

        /// <summary>The sheet's name.</summary>
        public string SheetName { get; }

        /// <summary>The title line above the table, or <c>null</c>.</summary>
        public string Title { get; }

        /// <summary>The description line under the title, or <c>null</c>.</summary>
        public string Description { get; }
    }

    /// <summary>A module's table: its id, its Excel name, the columns that identify a row, its columns and its layout (design 3.6.1).</summary>
    public sealed class TableSchema
    {
        private readonly Dictionary<string, ColumnSpec> _byHeader;

        /// <summary>
        /// Creates a schema. Every key header names one of the columns. No key header at all means the table holds exactly
        /// one row, such as a table of settings (plan #303, accepted by the owner on 2026-12-09).
        /// </summary>
        public TableSchema(string tableId, string defaultName, IReadOnlyList<string> keyHeaders,
                           IReadOnlyList<ColumnSpec> columns, TableSheetLayout layout)
        {
            if (string.IsNullOrWhiteSpace(tableId)) throw new ArgumentException("A table id is required.", nameof(tableId));
            if (string.IsNullOrWhiteSpace(defaultName) || defaultName.Any(char.IsWhiteSpace))
                throw new ArgumentException("An Excel table name is required, without spaces.", nameof(defaultName));
            if (columns == null || columns.Count == 0) throw new ArgumentException("A table needs at least one column.", nameof(columns));
            if (columns.Any(c => c == null)) throw new ArgumentException("A column is missing.", nameof(columns));
            if (keyHeaders == null) throw new ArgumentNullException(nameof(keyHeaders));

            _byHeader = new Dictionary<string, ColumnSpec>(TableHeaders.Comparer);
            foreach (ColumnSpec column in columns)
            {
                if (_byHeader.ContainsKey(column.Header))
                    throw new ArgumentException("Two columns are named '" + column.Header + "'.", nameof(columns));
                _byHeader.Add(column.Header, column);
            }

            var keys = new List<string>();
            foreach (string key in keyHeaders)
            {
                ColumnSpec column;
                if (key == null || !_byHeader.TryGetValue(TableHeaders.Normalize(key), out column))
                    throw new ArgumentException("The key header '" + key + "' is not one of the columns.", nameof(keyHeaders));
                if (keys.Contains(column.Header)) throw new ArgumentException("A key header repeats.", nameof(keyHeaders));
                keys.Add(column.Header);
            }

            TableId = tableId;
            DefaultName = defaultName;
            KeyHeaders = keys.AsReadOnly();
            Columns = columns.ToList().AsReadOnly();
            Layout = layout ?? throw new ArgumentNullException(nameof(layout));
        }

        /// <summary>The table's id, stable inside the module, such as "piles".</summary>
        public string TableId { get; }

        /// <summary>The Excel table's name, such as "Piles".</summary>
        public string DefaultName { get; }

        /// <summary>The headers whose values identify a row, in order; empty for a table of one row.</summary>
        public IReadOnlyList<string> KeyHeaders { get; }

        /// <summary>The columns, in the module's order.</summary>
        public IReadOnlyList<ColumnSpec> Columns { get; }

        /// <summary>Where the table sits when it is created.</summary>
        public TableSheetLayout Layout { get; }

        /// <summary>The column with this header, matched trimmed and ignoring case, or <c>null</c>.</summary>
        public ColumnSpec FindColumn(string header)
        {
            ColumnSpec column;
            return header != null && _byHeader.TryGetValue(TableHeaders.Normalize(header), out column) ? column : null;
        }
    }
}

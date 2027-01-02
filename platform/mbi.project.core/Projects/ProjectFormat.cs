using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;

namespace mbi.platform.projects
{
    /// <summary>What a product says of its projects: its name, the version of the file it writes, the tables that are its own, and the rows they start with.</summary>
    public sealed class ProjectFormat
    {
        private readonly IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyDictionary<string, CellValue>>> _startingRows;

        /// <summary>Describes a product's file.</summary>
        /// <param name="product">The product, as its marks in the file name it: <c>RebarX</c> in <c>RebarX.FileFormat</c>.</param>
        /// <param name="version">The format version this build writes, from 1. It goes up whenever a table or a column is added or changes its meaning.</param>
        /// <param name="tables">The product's tables.</param>
        /// <param name="startingRows">The rows a table missing from a file starts with, by its id, such as the one row of a settings table; null for none.</param>
        /// <param name="dataName">Name of the optional document for conflict notices.</param>
        /// <param name="links">The columns that name a row of another table, such as the pile type a pile is of; null for none.</param>
        /// <exception cref="ArgumentException">
        /// There is no product, no table, or two tables of one name or on one sheet; or a link names a table or a column that is not there, or
        /// rows that have no name of one column of their own.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="version"/> is below 1.</exception>
        public ProjectFormat(string product, int version, IReadOnlyList<TableSchema> tables,
                                 IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyDictionary<string, CellValue>>> startingRows = null, IReadOnlyList<KeyLink> links = null, string dataName = "project data")
        {
            if (string.IsNullOrWhiteSpace(product)) throw new ArgumentException("A product needs a name.", nameof(product));
            if (version < 1) throw new ArgumentOutOfRangeException(nameof(version));
            if (tables == null || tables.Count == 0 || tables.Any(t => t == null)) throw new ArgumentException("A product needs its tables.", nameof(tables));
            if (tables.Select(t => t.DefaultName).Distinct(StringComparer.OrdinalIgnoreCase).Count() != tables.Count)
                throw new ArgumentException("Two tables have one name.", nameof(tables));
            if (tables.Select(t => t.Layout.SheetName).Distinct(StringComparer.OrdinalIgnoreCase).Count() != tables.Count)
                throw new ArgumentException("Two tables stand on one sheet.", nameof(tables));
            Product = product;
            DataName = dataName;
            Version = version;
            Tables = tables.ToList().AsReadOnly();
            _startingRows = startingRows;
            Links = (links ?? new KeyLink[0]).ToList().AsReadOnly();
            foreach (KeyLink link in Links)
            {
                TableSchema from = Tables.FirstOrDefault(t => t.TableId == link.TableId), to = Tables.FirstOrDefault(t => t.TableId == link.TargetTableId);
                if (from?.FindColumn(link.Header) == null) throw new ArgumentException("There is no column '" + link.Header + "' in '" + link.TableId + "'.", nameof(links));
                if (to == null || to.KeyHeaders.Count != 1 || Links.Any(l => l.TableId == to.TableId && TableHeaders.Comparer.Equals(l.Header, to.KeyHeaders[0])))
                    throw new ArgumentException("'" + link.TargetTableId + "' has no name of one column for '" + link.Header + "' to give.", nameof(links));
            }
        }

        /// <summary>The product.</summary>
        public string Product { get; }

        /// <summary>Name of the optional document for conflict notices.</summary>
        public string DataName { get; }

        /// <summary>The format version this build writes.</summary>
        public int Version { get; }

        /// <summary>The product's tables.</summary>
        public IReadOnlyList<TableSchema> Tables { get; }

        /// <summary>The columns that name a row of another table by its key. A column's name alone never tells.</summary>
        public IReadOnlyList<KeyLink> Links { get; }

        /// <summary>Whether a link's rows are parts of the row they name, as a type's zones are: it stands in their key, beside their number.</summary>
        internal bool IsPart(KeyLink link)
        {
            IReadOnlyList<string> key = Tables.First(t => t.TableId == link.TableId).KeyHeaders;
            return key.Count > 1 && key.Contains(link.Header, TableHeaders.Comparer);
        }

        /// <summary>One of its tables as it starts: its columns, and its starting rows where it has any.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="schema"/> is null.</exception>
        public TableContent Starting(TableSchema schema)
        {
            if (schema == null) throw new ArgumentNullException(nameof(schema));
            IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows = null;
            _startingRows?.TryGetValue(schema.TableId, out rows);
            string[] headers = schema.Columns.Select(c => c.Header).ToArray();
            return new TableContent(schema.TableId, schema.DefaultName, TableSheetLayout.HeaderRow, headers,
                (rows ?? new IReadOnlyDictionary<string, CellValue>[0]).Select(row => headers.Select(h =>
                {
                    CellValue value;
                    return row.TryGetValue(h, out value) ? value : CellValue.Empty;
                }).ToArray()));
        }
    }
}

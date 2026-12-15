using System;
using System.Collections.Generic;
using System.Linq;

namespace mbi.platform.editing
{
    /// <summary>
    /// Which of a module's tables are created, and what stops it (design 4.2.7, step 1). A table already in the workbook
    /// under its name is present and never touched, so a second press creates only what is still missing.
    /// </summary>
    public sealed class TableCreationPlan
    {
        internal TableCreationPlan(IEnumerable<TableSchema> toCreate, IEnumerable<TableSchema> present,
                                   IEnumerable<string> sheetsTaken, IEnumerable<string> namesTaken)
        {
            ToCreate = toCreate.ToList().AsReadOnly();
            Present = present.ToList().AsReadOnly();
            SheetsTaken = sheetsTaken.ToList().AsReadOnly();
            NamesTaken = namesTaken.ToList().AsReadOnly();
            CanCreate = SheetsTaken.Count == 0 && NamesTaken.Count == 0;
        }

        /// <summary>The tables not in the workbook, in the order of the schemas given, which is the order they are created in.</summary>
        public IReadOnlyList<TableSchema> ToCreate { get; }

        /// <summary>The tables already in the workbook under their names, on any sheet, in the order of the schemas given.</summary>
        public IReadOnlyList<TableSchema> Present { get; }

        /// <summary>The workbook's sheets, as the workbook spells them, whose names a table to create would give its sheet, in the order of the schemas given.</summary>
        public IReadOnlyList<string> SheetsTaken { get; }

        /// <summary>The workbook's defined names, as the workbook spells them, that a table to create would take, in the order of the schemas given.</summary>
        public IReadOnlyList<string> NamesTaken { get; }

        /// <summary>Whether the tables to create can be created: no sheet and no defined name is in the way.</summary>
        public bool CanCreate { get; }
    }

    /// <summary>Plans the creation of a module's tables (design 4.2.7).</summary>
    public static class TableCreationPlanner
    {
        /// <summary>
        /// Plans which of a module's tables a press creates (design 4.2.7, step 1). A table the workbook already holds
        /// under the module's name for it, on any sheet, is present and never touched; every other one is created, in the
        /// order of <paramref name="schemas"/>. A sheet named like the sheet a table to create would be given, and a
        /// defined name equal to the name it would take, both compared ignoring case, are in the way:
        /// <see cref="TableCreationPlan.SheetsTaken"/> and <see cref="TableCreationPlan.NamesTaken"/> hold them as the
        /// workbook spells them, in the order of the schemas. A present table's sheet and name are not looked at, and
        /// nothing else is in the way. The plan says what it found; it neither reads a cell nor writes one.
        /// </summary>
        /// <param name="schemas">
        /// The module's tables, in the order they are created in: at least one, and no two with the same id, with names
        /// equal ignoring case, or with sheets equal ignoring case.
        /// </param>
        /// <param name="workbook">The workbook's sheets, tables and defined names.</param>
        /// <exception cref="ArgumentNullException"><paramref name="schemas"/> or <paramref name="workbook"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="schemas"/> is empty, holds a missing table, or holds two tables with the same id, with names
        /// equal ignoring case, or with sheets equal ignoring case (design 4.2.2, D-X1: each table has a sheet of its own).
        /// </exception>
        public static TableCreationPlan Plan(IReadOnlyList<TableSchema> schemas, WorkbookNames workbook)
        {
            if (schemas == null) throw new ArgumentNullException(nameof(schemas));
            if (workbook == null) throw new ArgumentNullException(nameof(workbook));
            if (schemas.Count == 0) throw new ArgumentException("At least one table is required.", nameof(schemas));
            if (schemas.Any(s => s == null)) throw new ArgumentException("A table is missing.", nameof(schemas));

            // An id is compared as written, so two can differ in case; a name and a sheet are compared as Excel compares
            // them, ignoring case. Each message names the second of the two tables.
            string id = Repeated(schemas.Select(s => s.TableId), StringComparer.Ordinal);
            if (id != null) throw new ArgumentException("Two tables have the id '" + id + "'.", nameof(schemas));
            string name = Repeated(schemas.Select(s => s.DefaultName), ExcelNames.Comparer);
            if (name != null) throw new ArgumentException("Two tables are named '" + name + "'.", nameof(schemas));
            string sheet = Repeated(schemas.Select(s => s.Layout.SheetName), ExcelNames.Comparer);
            if (sheet != null)
                throw new ArgumentException("Two tables share the sheet '" + sheet + "'; each table has a sheet of its own.",
                                            nameof(schemas));

            var held = new HashSet<string>(workbook.Tables.Select(t => t.Name), ExcelNames.Comparer);
            Dictionary<string, string> sheetSpellings = Spellings(workbook.SheetNames);
            Dictionary<string, string> nameSpellings = Spellings(workbook.DefinedNames);

            var toCreate = new List<TableSchema>();
            var present = new List<TableSchema>();
            var sheetsTaken = new List<string>();
            var namesTaken = new List<string>();
            foreach (TableSchema schema in schemas)
            {
                // A table the workbook already holds, on any sheet, is left alone: its sheet and its name are not looked at.
                if (held.Contains(schema.DefaultName))
                {
                    present.Add(schema);
                    continue;
                }

                toCreate.Add(schema);
                string taken;
                if (sheetSpellings.TryGetValue(schema.Layout.SheetName, out taken)) sheetsTaken.Add(taken);
                if (nameSpellings.TryGetValue(schema.DefaultName, out taken)) namesTaken.Add(taken);
            }

            return new TableCreationPlan(toCreate, present, sheetsTaken, namesTaken);
        }

        // The first part that equals an earlier one under the comparer, as the second spells it; null when none does.
        private static string Repeated(IEnumerable<string> parts, IEqualityComparer<string> comparer)
        {
            var seen = new HashSet<string>(comparer);
            foreach (string part in parts)
            {
                if (!seen.Add(part)) return part;
            }
            return null;
        }

        // Each of the names under any spelling of it that ignores case, as the workbook spells it. A name listed twice
        // under spellings that compare equal keeps the spelling listed first.
        private static Dictionary<string, string> Spellings(IReadOnlyList<string> names)
        {
            var spellings = new Dictionary<string, string>(ExcelNames.Comparer);
            foreach (string name in names)
            {
                if (!spellings.ContainsKey(name)) spellings.Add(name, name);
            }
            return spellings;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.window.pages;

namespace mbi.rebarx.pages
{
    /// <summary>The choice and zone rows of one Cage page, using the latest read of each table.</summary>
    internal sealed class CageZones
    {
        private readonly Func<TableSchema, ReadResult> _read;
        // The pile type Cage shows the zones of (#1299 part b): Pile types' first mark by the open's rule (KeepCageType), or the
        // one chosen since (ChooseCageType). Null where there is no type to choose.
        private string _cageType;
        // The last type chosen, kept while there is none to choose: Excel refuses Pile types while a cell in it is being edited,
        // and once it is read again Cage is back on the type the user was on, not on the first (KeepCageType, #1299 part c).
        private string _lastCageType;

        internal CageZones(Func<TableSchema, ReadResult> read) => _read = read;

        /// <summary>
        /// The pile type whose zones Cage shows: Pile types' first type by the open's rule, the one chosen since
        /// (<see cref="ChooseCageType"/>), or null where there is no type to choose.
        /// </summary>
        internal string CageType => _cageType;

        // The pile types Cage chooses among: Pile types' Type marks as read last, in table order, a blank one left out and one
        // repeated kept once at its first row, each as the reading gives the core a mark (PileInput.MarkOf). None where the table
        // was not read.
        internal IReadOnlyList<string> CageTypes()
        {
            ReadResult read = _read(RebarXTables.PileTypes);
            return PileInput.Marks(read.Found ? read.Snapshot : null, PileTables.Type);
        }

        // Whether Cage has no pile type to show the bars of: Pile types is read and holds none. The page then shows its own empty
        // state (#1885), and its zone tables wait behind it.
        internal bool CageHasNoType() => _read(RebarXTables.PileTypes).Found && CageTypes().Count == 0;

        internal bool CanChoose(string type) => type != null && CageTypes().Contains(type, PileMarks.Comparer);

        // A zone row of a type Cage does not show: Cage shows that type, as a choice of it does (ChooseCageType), so its zones
        // hold the row. The row's type is the last read's; a type Pile types no longer holds leaves the choice as it is.
        internal string TypeToShow(TableSchema zones, string key, string header, RowRef at)
        {
            ReadResult read = _read(zones);
            if (!read.Found) return null;
            RowSnapshot row = at == null ? read.Snapshot.RowNamed(key, header) : read.Snapshot.Rows.FirstOrDefault(r => r.SheetRow == at.SheetRow);
            if (row == null) return null;
            CellValue type = row[RebarXTables.HeaderOf(zones.TableId, PileTables.Type)];
            if (IsChosenType(type)) return null;
            string mark = PileInput.MarkOf(type);
            return mark.Length > 0 && CanChoose(mark) ? mark : null;
        }

        internal bool HasChosenRows(TableSchema zones)
        {
            ReadResult read = _read(zones);
            string column = RebarXTables.HeaderOf(zones.TableId, PileTables.Type);
            return read.Found && read.Snapshot.Rows.Any(r => IsChosenType(r[column]));
        }

        internal void ChooseCageType(string type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            string mark = PileMarks.Normalize(type);
            _cageType = CageTypes().FirstOrDefault(t => PileMarks.Comparer.Equals(t, mark))
                        ?? throw new ArgumentException("Pile types holds no type '" + type + "'.", nameof(type));
            _lastCageType = _cageType;
        }

        // The open's rule for the chosen type: it stays while Pile types still holds it, matched as the reading matches marks,
        // and is kept as the table spells it now, as ChooseCageType keeps it: Cage's row shows the table's spellings and takes
        // the chosen one among them, so an old spelling kept would throw there at each change (#1299 stage 5 round 2, must fix
        // 1); one the table no longer holds, or none, takes the table's first; with no type there is none, and the last
        // one is remembered for when there are types again. Whether it changed.
        internal bool KeepCageType(IReadOnlyList<KeyChange> renamed = null)
        {
            IReadOnlyList<string> types = CageTypes();
            string was = _cageType ?? _lastCageType;
            // A type renamed while it is chosen stays the one chosen: Cage went to the table's first, and the next zone with it (#1754).
            was = renamed?.FirstOrDefault(r => r.TableId == RebarXTables.PileTypes.TableId && PileMarks.Comparer.Equals(r.OldKey, was))?.NewKey ?? was;
            string kept = (was == null ? null : types.FirstOrDefault(t => PileMarks.Comparer.Equals(t, was))) ?? types.FirstOrDefault();
            bool changed = !string.Equals(kept, _cageType, StringComparison.Ordinal);
            _cageType = kept;
            if (kept != null) _lastCageType = kept;
            return changed;
        }

        // The first type that has every value Pile types requires, while no zone table holds a row: what is typed next is its
        // cage (#1885). Null otherwise, and where one of the tables was not read.
        internal string TypeForItsCage()
        {
            ReadResult types = _read(RebarXTables.PileTypes);
            if (!types.Found || RebarXPages.Of(RebarXPages.CagePage).Tables.Any(t => !_read(t.Schema).Found || _read(t.Schema).Snapshot.Rows.Count > 0)) return null;
            string type = RebarXTables.HeaderOf(PileTables.Types, PileTables.Type);
            RowSnapshot row = types.Snapshot.Rows.FirstOrDefault(r => PileInput.MarkOf(r[type]).Length > 0
                                                                      && RebarXTables.PileTypes.Columns.Where(c => c.Required).All(c => !r[c.Header].IsBlank));
            return row == null ? null : PileInput.MarkOf(row[type]);
        }

        internal PagePlace FirstZone()
        {
            var schema = RebarXTables.LongitudinalZones;
            string type = RebarXTables.HeaderOf(schema.TableId, PileTables.Type);
            var row = _read(schema).Snapshot?.Rows.FirstOrDefault(r => IsChosenType(r[type]));
            return row?.Key == null ? PagePlace.NewRow(RebarXPages.CagePage, schema.TableId)
                : PagePlace.Of(RebarXPages.CagePage, TableEntities.Cell(schema.TableId, row.Key, schema.Columns[0].Header));
        }

        internal static bool IsZoneTable(TableSchema schema) => RebarXPages.Of(RebarXPages.CagePage).Tables.Any(t => t.Schema == schema);

        // What a found table says while it shows no row: a zone table that shows the chosen type's zones alone names the type,
        // as the table may hold other types' zones (#1299 stage 5); any other table, or with no type chosen, its own words.
        internal string EmptyWords(TableSchema schema, TablePartWords words) =>
            (_cageType != null && IsZoneTable(schema) ? RebarXWords.ZonesEmpty(schema.TableId, _cageType) : null) ?? words.Empty;

        // Which rows of a zone table its view shows: those of the chosen type, their Type matched as the reading matches marks;
        // with no type to choose, every row, as before #1299. The chosen type is read as each read is bound, so a change of it
        // is one more ShowOnly with this same filter (ChooseCageType, OnModelChanged).
        internal Func<IReadOnlyDictionary<string, CellValue>, bool> ZonesOf(TableSchema zones)
        {
            string column = RebarXTables.HeaderOf(zones.TableId, PileTables.Type);
            return values => _cageType == null || IsChosenType(values[column]);
        }

        // Whether a Type cell holds the chosen pile type, each as the reading matches marks. False with no type chosen.
        internal bool IsChosenType(CellValue mark) => Matches(mark, _cageType);

        internal static bool Matches(CellValue mark, string chosen) =>
            chosen != null && PileMarks.Comparer.Equals(PileInput.MarkOf(mark), chosen);

        // A zone's Bar offers the project's bar sizes from Settings, a blank Bar sizes giving the default list.
        // A source not read gives an empty list, which marks nothing (#1301 part c).
        internal PickList BarSizes(TableSchema schema, NumberFormatInfo numbers)
        {
            ReadResult settings = _read(RebarXTables.Settings);
            return BarSizes(schema, numbers, settings.Found ? PileInput.BarSizes(settings.Snapshot) : new double[0]);
        }

        internal static PickList BarSizes(TableSchema schema, NumberFormatInfo numbers, IReadOnlyList<double> sizes) =>
            new PickList(RebarXTables.HeaderOf(schema.TableId, PileTables.Bar),
                         sizes.Select(size => size.ToString(TableNumbers.General, numbers)), v => v + " is not one of Settings' Bar sizes.");

        // Read all three tables at naming. A single orphan under the new name owns the whole cage.
        internal static IReadOnlyList<RowBeside> CopyZones(Func<TableSchema, ReadResult> read, string from, string to)
        {
            var rows = new List<RowBeside>();
            if (string.IsNullOrEmpty(from) || string.IsNullOrEmpty(to)) return rows;
            foreach (var schema in RebarXTables.All.Where(IsZoneTable))
            {
                var found = read(schema);
                if (!found.Found) return Array.Empty<RowBeside>();
                var table = found.Snapshot;
                string type = RebarXTables.HeaderOf(schema.TableId, PileTables.Type);
                if (table.Rows.Any(row => Matches(row[type], to))) return Array.Empty<RowBeside>();
                var keys = new HashSet<string>(TableReading.KeyComparer);
                string number = RebarXTables.HeaderOf(schema.TableId, RebarXTables.Zone);
                foreach (var row in table.Rows.Where(r => Matches(r[type], from)))
                {
                    var values = new Dictionary<string, CellValue>(StringComparer.OrdinalIgnoreCase);
                    foreach (var column in schema.Columns)
                    {
                        string header = column.Header;
                        var value = row[header];
                        if (!value.IsBlank && TableReading.CheckCell(schema, header, value, row.Key, row.SheetRow) == null)
                            values[header] = value;
                    }
                    values[type] = CellValue.FromText(to);
                    string key = TableReading.KeyOf(schema, values);
                    if (key.Length > 0 && !keys.Add(key)) values.Remove(number);
                    rows.Add(new RowBeside(schema.TableId, table.BodyRowCount, values));
                }
            }
            return rows;
        }

        internal bool Fills(TableSchema schema) => _cageType != null && IsZoneTable(schema);

        // A TablePart captures its choice when made. A persistent view passes the current choice when it sends the row.
        // What a row the window adds to a zone table takes (NewRowFill): the chosen type in Type; in No., one after the type's
        // largest in the sheet table as the service last read it and in the rows already sent that the read does not hold yet
        // (NewRowRead), a paste's earlier rows and a row still waiting for Excel, so the second of a paste is numbered after the
        // first; and its place right after the type's last row in the sheet table. Only a cell that holds a number counts, and the
        // first zone of a type is No. 1. The rows already sent are not counted in the place: one at or above it is written first
        // and goes above, as NewRowFill.Position says, so the rows of one type follow one another.
        internal static NewRowFill ZoneFill(TableSchema zones, string chosen, NewRowRead read)
        {
            string type = RebarXTables.HeaderOf(zones.TableId, PileTables.Type);
            string number = RebarXTables.HeaderOf(zones.TableId, RebarXTables.Zone);
            double? largest = null;
            int position = 0;
            if (read.Table != null)
            {
                // The body position after the type's last row: its sheet row less the header row's, which is its place in the
                // body plus one, counted as the sheet holds the rows, a fully blank one the read leaves out included. The table's
                // end where the type has no row.
                position = read.Table.BodyRowCount;
                foreach (RowSnapshot row in read.Table.Rows)
                {
                    if (!Matches(row[type], chosen)) continue;
                    largest = Largest(largest, row[number]);
                    position = row.SheetRow - read.Table.HeaderRow;
                }
            }
            foreach (NewRowPlaced placed in read.Placed)
            {
                CellValue mark, zone;
                if (placed.Values.TryGetValue(type, out mark) && Matches(mark, chosen) && placed.Values.TryGetValue(number, out zone))
                    largest = Largest(largest, zone);
            }
            // By header as a row's values are matched, trimmed and ignoring case (the headers are the schema's, already trimmed).
            var values = new Dictionary<string, CellValue>(StringComparer.OrdinalIgnoreCase)
            {
                [type] = CellValue.FromText(chosen),
                [number] = CellValue.FromNumber((largest ?? 0) + 1),
            };
            return new NewRowFill(values, position);
        }

        // A zone table's numbers as a zone is deleted (#1769), where the page fills No. (ZoneFillOf): null anywhere else.
        internal Func<RowsDeleted, IReadOnlyList<RowSet>> ZoneNumbersOf(TableSchema schema) =>
            !Fills(schema) ? null : (Func<RowsDeleted, IReadOnlyList<RowSet>>)(deleted => ZoneNumbers(schema, deleted));

        // A zone's No. is its place down the cage, as concept v26 numbers it (v26.html:319): the zones left of each type that lost
        // one count from 1 again, in the order their numbers give. A type whose numbers give no order, one missing or repeated, is
        // left as it is, as a number given there would choose one; and so is a table that holds a formula, which a number set
        // over it would lose.
        private static IReadOnlyList<RowSet> ZoneNumbers(TableSchema zones, RowsDeleted deleted)
        {
            var sets = new List<RowSet>();
            if (deleted.Table.HasFormulas) return sets;
            string type = RebarXTables.HeaderOf(zones.TableId, PileTables.Type);
            string number = RebarXTables.HeaderOf(zones.TableId, RebarXTables.Zone);
            foreach (string mark in deleted.Deleted.Select(row => PileInput.MarkOf(row[type])).Distinct(PileMarks.Comparer))
            {
                List<RowSnapshot> left = deleted.Left.Where(row => PileMarks.Comparer.Equals(PileInput.MarkOf(row[type]), mark)).ToList();
                if (left.Any(row => row[number].Kind != CellKind.Number) || left.Select(row => row[number].Number).Distinct().Count() < left.Count) continue;
                int no = 0;
                foreach (RowSnapshot row in left.OrderBy(row => row[number].Number)) sets.Add(new RowSet(row, number, CellValue.FromNumber(++no)));
            }
            return sets;
        }

        // The larger of a No. so far and a cell's, where the cell holds a number: only a number counts.
        private static double? Largest(double? largest, CellValue cell) =>
            cell.Kind != CellKind.Number ? largest : largest == null || cell.Number > largest ? cell.Number : largest;
    }
}

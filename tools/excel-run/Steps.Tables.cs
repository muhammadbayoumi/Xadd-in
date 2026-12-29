using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using mbi.platform.editing;

namespace mbi.excelrun
{
    internal sealed partial class Steps
    {
        private const int XlFilterValues = 7;

        // ---- 0: what only Excel can make in the copies that the steps on the screen use

        private void Variants()
        {
            void Change(string name, string what, Action<dynamic> act, Func<dynamic, string> wrong)
            {
                Settle();
                string file = Path.Combine(_copies, name + ".xlsx");
                _hashes.Remove(file);
                _own.Add(file);
                dynamic book = Open(file);
                act(book);
                book.Save();
                book.Close(false);
                book = Open(file);
                string seen = wrong(book);
                book.Close(false);
                _hashes[file] = Report.HashOf(file);
                MustBeUntouched();
                Home.Write(_copies, file);
                Check(name + ": " + what, "it is so in the saved file", seen ?? "it is", seen == null);
            }
            TableSchema settings = With("Stock length"), piles = Schema(Piles);
            Change("D", "the structure is protected", b => b.Protect(Type.Missing, true), b => (bool)b.ProtectStructure ? null : "it is not");
            Change("E", "a last column Warning choices in Settings, with nothing under it", b =>
            {
                dynamic table = Table((object)b, settings);
                if (!Cells((object)table)[0].Contains("Warning choices")) table.ListColumns.Add().Name = "Warning choices";
            }, b =>
            {
                List<string[]> cells = Cells(Table((object)b, settings));
                return cells[0].Last() == "Warning choices" && cells.Skip(1).All(r => r.Last().Length == 0) ? null : "the last column is " + cells[0].Last();
            });
            Change("F", "six piles, and a filter that hides the rows 2 and 4", b => Filter(Table((object)b, piles)), b => FilterIsWrong(Table((object)b, piles)));
        }

        private static void ShowAll(object of)
        {
            dynamic table = of;
            if ((bool)table.ShowAutoFilter && (bool)table.AutoFilter.FilterMode) table.AutoFilter.ShowAllData();
        }

        // Every pile but the second and the fourth.
        private static void Filter(object of)
        {
            dynamic table = of;
            object[] keep = Cells((object)table).Skip(1).Select(r => r[0]).Where((_, i) => i != 1 && i != 3).Cast<object>().ToArray();
            table.Range.AutoFilter(1, keep, XlFilterValues);
        }

        // What the filter has to be for the step to say anything: six rows, of which two are hidden.
        private static string FilterIsWrong(object of)
        {
            dynamic table = of;
            int rows = (int)table.ListRows.Count;
            string hidden = string.Join(", ", Enumerable.Range(1, rows).Where(r => (bool)table.DataBodyRange.Rows[r].EntireRow.Hidden));
            return rows == 6 && hidden == "2, 4" ? null : rows + " rows, and the filter hides: " + (hidden.Length == 0 ? "none" : hidden);
        }

        // ---- 1: a table with hidden rows (#2697)

        // What the add-in says where it refuses for hidden rows: in the user's words, with what to do.
        private static string HiddenWords(object of, bool byHand)
        {
            var sheet = (string)((dynamic)of).Parent.Name;
            return byHand ? "Some of these rows are hidden in Excel, on the sheet '" + sheet + "', so this could go into the wrong rows. Show them in Excel, then try again."
                          : "The table on the sheet '" + sheet + "' is filtered in Excel, so this could go into the wrong rows. Clear its filter in Excel, then try again.";
        }

        // Excel gives an array over hidden rows to other rows, and shows no row that a filter hides (seen on 2026-12-29, #1956). So what can reach a hidden row is refused
        // whole, and goes in once the rows show; the cells of one row, and rows at the end, go in as they are.
        private void Filtered()
        {
            TableSchema schema = Schema(Piles);
            void Hide(object of, bool byHand)
            {
                ShowAll(of);
                if (!byHand) { Filter(of); return; }
                foreach (int row in new[] { 2, 4 }) ((dynamic)of).DataBodyRange.Rows[row].EntireRow.Hidden = true;
            }
            void Show(object of, bool byHand)
            {
                ShowAll(of);
                if (byHand) ((dynamic)of).DataBodyRange.EntireRow.Hidden = false;
            }
            void Case(string name, bool goesIn, Action<dynamic> before, Func<ITableStore, TableSnapshot, WriteResult> write, Action<List<string[]>> expected, bool byHand = false)
            {
                name += byHand ? "; two rows hidden by hand" : "; a filter";
                dynamic book = Open(Copy("F", "1"));
                dynamic table = Table((object)book, schema);
                ShowAll((object)table);
                before(table);
                Hide((object)table, byHand);
                List<string[]> was = Cells((object)table), want = Cells((object)table);
                expected(want);
                TableSnapshot read = Read(schema);
                string not = FilterIsWrong((object)table) ?? (read.Rows.Count == 6 && read.BodyRowCount == 6 ? null : "the add-in reads " + read.Rows.Count + " rows of " + read.BodyRowCount);
                if (not != null) Check(name, "six rows, of which 2 and 4 are hidden", not, false);
                else
                {
                    WriteResult result = write(_addin.CellsOfActive(), read);
                    if (goesIn)
                    {
                        Show((object)table, byHand);
                        string differ = Differ(want, Cells((object)table));
                        Check(name, "written with the rows 2 and 4 hidden: every value in its own row, no other row changed", Of(result) + (differ == null ? "; every row as it should be" : "; " + differ),
                              result.Outcome == WriteOutcome.Written && differ == null);
                    }
                    else
                    {
                        string hidden = FilterIsWrong((object)table), sentence = HiddenWords((object)table, byHand);
                        Show((object)table, byHand);
                        string changed = Differ(was, Cells((object)table));
                        WriteResult again = write(_addin.CellsOfActive(), Read(schema));
                        string differ = Differ(want, Cells((object)table));
                        Check(name, "refused: \"" + sentence + "\", with nothing changed and the same rows hidden; and once they show, the same goes in right",
                              Of(result) + "; " + (changed ?? "nothing changed") + "; " + (hidden ?? "the same rows hidden") + "; once they show: " + Of(again) + (differ == null ? "; every row as it should be" : "; " + differ),
                              result.Outcome == WriteOutcome.RowsHidden && result.Detail == sentence && changed == null && hidden == null && again.Outcome == WriteOutcome.Written && differ == null);
                    }
                }
                book.Close(false);
            }
            int At(List<string[]> rows, string header) => Array.IndexOf(rows[0], header);
            CellWrite Cell(TableSnapshot read, int row, string header, double value) => new CellWrite(Ref(read.Rows[row]), header, read.Rows[row][header], CellValue.FromNumber(value));
            List<IReadOnlyDictionary<string, CellValue>> Two() => new[] { "N1", "N2" }.Select(k => NewRow(new Dictionary<string, CellValue>
                { ["Pile"] = CellValue.FromText(k), ["Type"] = CellValue.FromText("P1"), ["Easting"] = CellValue.FromNumber(5) })).ToList();
            void WithTwo(List<string[]> want, int at)
            {
                foreach (string key in new[] { "N2", "N1" })
                {
                    var row = Enumerable.Repeat("", want[0].Length).ToArray();
                    row[At(want, "Pile")] = key;
                    row[At(want, "Type")] = "P1";
                    row[At(want, "Easting")] = "5";
                    want.Insert(at, row);
                }
            }
            WriteResult Block(ITableStore store, TableSnapshot read) =>
                store.Write(schema, Enumerable.Range(0, 3).SelectMany(r => new[] { Cell(read, r, "Easting", 101 + r), Cell(read, r, "Northing", 201 + r) }).ToList());
            void WithBlock(List<string[]> want) { for (int r = 0; r < 3; r++) { want[r + 1][At(want, "Easting")] = Plain(101d + r); want[r + 1][At(want, "Northing")] = Plain(201d + r); } }

            const string block = "a block of 3 rows and 2 columns over rows 1 to 3, by the write that a paste comes to; no clipboard was used";
            Case(block, false, _ => { }, Block, WithBlock);
            Case("two blocks: a cell of row 1, which could go in, and then rows 3 to 5 of another column", false, _ => { },
                 (store, read) => store.Write(schema, new[] { Cell(read, 0, "Easting", 301) }.Concat(new[] { 2, 3, 4 }.Select(r => Cell(read, r, "Northing", 400 + r))).ToList()),
                 want => { want[1][At(want, "Easting")] = "301"; foreach (int r in new[] { 2, 3, 4 }) want[r + 1][At(want, "Northing")] = Plain(400d + r); });
            Case("one hidden row, two cells", true, _ => { }, (store, read) => store.Write(schema, new[] { Cell(read, 1, "Easting", 777), Cell(read, 1, "Northing", 778) }),
                 want => { want[2][At(want, "Easting")] = "777"; want[2][At(want, "Northing")] = "778"; });
            Case("two rows added at the end", true, _ => { }, (store, read) => store.InsertRows(schema, 6, Two()), want => WithTwo(want, 7));
            Case("two rows added in the middle", false, _ => { }, (store, read) => store.InsertRows(schema, 3, Two()), want => WithTwo(want, 4));
            Case("rows 2 and 3 deleted", false, _ => { }, (store, read) => store.DeleteRows(schema, new[] { Ref(read.Rows[1]), Ref(read.Rows[2]) }), want => want.RemoveRange(2, 2));
            Case("a column added: Cap, taken out before", true, table => table.ListColumns["Cap"].Delete(),
                 (store, read) => store.Write(schema, new[] { new CellWrite(Ref(read.Rows[2]), "Cap", CellValue.Empty, CellValue.FromText("PC9")) }), want =>
            {
                for (int r = 0; r < want.Count; r++) want[r] = want[r].Concat(new[] { r == 0 ? "Cap" : r == 3 ? "PC9" : "" }).ToArray();
            });
            Case("three rows of a column that is not there: Cap, taken out before", false, table => table.ListColumns["Cap"].Delete(),
                 (store, read) => store.Write(schema, Enumerable.Range(0, 3).Select(r => new CellWrite(Ref(read.Rows[r]), "Cap", CellValue.Empty, CellValue.FromText("PC" + r))).ToList()), want =>
            {
                for (int r = 0; r < want.Count; r++) want[r] = want[r].Concat(new[] { r == 0 ? "Cap" : r <= 3 ? "PC" + (r - 1) : "" }).ToArray();
            });
            Case(block, false, _ => { }, Block, WithBlock, byHand: true);
            Case("two rows added in the middle", true, _ => { }, (store, read) => store.InsertRows(schema, 3, Two()), want => WithTwo(want, 4), byHand: true);
            Asked(schema);
        }

        // What the add-in is asked before an edit that changes cells and rows too: it goes in whole or not at all.
        private void Asked(TableSchema schema)
        {
            dynamic book = Open(Copy("F", "1g"));
            dynamic table = Table((object)book, schema);
            ShowAll((object)table);
            Filter((object)table);
            string words = WriteOutcome.RowsHidden + ": " + HiddenWords((object)table, false), taken = WriteOutcome.Written.ToString();
            string Answers() => _addin.CellsOfActive() is IRowGate gate ? "anywhere " + Of(gate.CanChangeRows(schema, false)) + " | at the end " + Of(gate.CanChangeRows(schema, true)) : "it cannot be asked";
            string filtered = Answers();
            ShowAll((object)table);
            string cleared = Answers(), due = "anywhere " + words + " | at the end " + taken, free = "anywhere " + taken + " | at the end " + taken;
            Check("whether the table takes rows now", "with a filter: " + due + "; without: " + free, "with a filter: " + filtered + "; without: " + cleared, filtered == due && cleared == free);
            book.Close(false);
        }

        // ---- 2: many rows (#2617)

        private void ManyRows()
        {
            TableSchema schema = Schema(Piles);
            dynamic book = Open(Copy("G", "2"));
            dynamic table = Table((object)book, schema);
            dynamic column = table.ListColumns.Add();
            column.Name = "Twice";
            // Excel gives a new column the format of the one beside it. In a column of texts a formula would stay a text.
            column.DataBodyRange.NumberFormat = "General";
            column.DataBodyRange.Formula = "=[@Easting]*2";
            var times = new List<string>();
            for (int turn = 0; turn < 5; turn++)
            {
                int have = Read(schema).BodyRowCount;
                var rows = Enumerable.Range(0, 300).Select(i => NewRow(new Dictionary<string, CellValue>
                {
                    ["Pile"] = CellValue.FromText("R" + turn + "-" + i), ["Type"] = CellValue.FromText("P1"), ["Easting"] = CellValue.FromNumber(i + 0.5), ["Northing"] = CellValue.FromNumber(turn),
                })).ToList();
                var clock = Stopwatch.StartNew();
                WriteResult result = _addin.CellsOfActive().InsertRows(schema, have, rows);
                clock.Stop();
                times.Add(clock.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s");
                int now = (int)table.ListRows.Count;
                if (!Check("300 rows, turn " + (turn + 1), "written; " + (have + 300) + " rows", Of(result) + "; " + now + " rows", result.Outcome == WriteOutcome.Written && now == have + 300)) return;
            }
            Seen("the time", "how long each 300 rows took, on #2617", string.Join(", ", times) + ". Timed from outside Excel, where every call goes between two processes: inside the add-in it is shorter");
            object formulas = table.ListColumns["Twice"].DataBodyRange.HasFormula;
            Check("the calculated column", "a formula in every row", formulas is bool all && all ? "in every row" : "not in every row", formulas is bool yes && yes);
            List<string[]> cells = Cells((object)table);
            int easting = Array.IndexOf(cells[0], "Easting"), twice = Array.IndexOf(cells[0], "Twice"), pile = Array.IndexOf(cells[0], "Pile");
            int wrong = cells.Skip(1).Count(r => !double.TryParse(r[easting], NumberStyles.Any, CultureInfo.InvariantCulture, out double e) || r[twice] != Plain(e * 2));
            Check("its values", "twice the Easting in every row, and an Easting in every row", wrong == 0 ? "in every row" : wrong + " rows are wrong", wrong == 0);
            var added = cells.Skip(3001).Select(r => r[pile] + "=" + r[easting]).ToList();
            var asked = Enumerable.Range(0, 5).SelectMany(t => Enumerable.Range(0, 300).Select(i => "R" + t + "-" + i + "=" + Plain(i + 0.5))).ToList();
            FilledUnderAFilter(schema, (object)table);
            Check("the new rows", "the 1,500 after the 3,000, each with its own name and Easting, in order", added.SequenceEqual(asked) ? "they are" : added.Count + " rows, or in another order", added.SequenceEqual(asked));
        }

        // A fill of one column over 3,000 rows, of which a filter hides half: refused with nothing changed, and how long that takes (#2697). Run on its own copy.
        private void FilledUnderAFilter(TableSchema schema, object like)
        {
            dynamic book = Open(Copy("G", "2f"));
            dynamic table = Table((object)book, schema);
            object[] keep = Cells((object)table).Skip(1).Select(r => r[0]).Where((_, i) => i % 2 == 0).Cast<object>().ToArray();
            table.Range.AutoFilter(1, keep, XlFilterValues);
            TableSnapshot read = Read(schema);
            List<string[]> want = Cells((object)table);
            string sentence = HiddenWords((object)table, false), due = "3000 rows, of which 1500 show";
            // Twelve is Excel's number for the cells that show.
            string Showing() => (int)table.ListRows.Count + " rows, of which " + (int)table.ListColumns[1].DataBodyRange.SpecialCells(12).Count + " show";
            string before = Showing();
            if (!Check("the filter for that", due, before, before == due)) { book.Close(false); return; }
            var clock = Stopwatch.StartNew();
            WriteResult result = _addin.CellsOfActive().Write(schema, read.Rows.Select((row, i) => new CellWrite(Ref(row), "Northing", row["Northing"], CellValue.FromNumber(i + 1.25))).ToList());
            clock.Stop();
            string after = Showing();
            ShowAll((object)table);
            string differ = Differ(want, Cells((object)table));
            Check("one column filled over 3,000 rows, every second one hidden by a filter", "refused: \"" + sentence + "\", with nothing changed and the same rows hidden", Of(result) + (differ == null ? "; nothing changed" : "; " + differ) + "; " + after + "; "
                + clock.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s from outside Excel", result.Outcome == WriteOutcome.RowsHidden && result.Detail == sentence && differ == null && after == due);
            book.Close(false);
        }

        // ---- hidden: what Excel answers about hidden rows, and where an array over them goes (#2697)

        private static string Answer(Func<object> ask)
        {
            try
            {
                object answer = ask();
                return answer == null ? "nothing" : answer is DBNull ? "DBNull" : answer.GetType().Name + " " + Plain(answer);
            }
            catch (Exception e) when (!(e is StopException)) { return "REFUSED, " + e.GetType().Name + " 0x" + e.HResult.ToString("X8"); }
        }

        // The block is the rows 1 to 3 of six, one column. For each way of hiding rows and each set of hidden ones: every way to ask for them, and then an array over the block.
        // Questions to Excel: none of it is judged. The mend of #2697 rests on the answers, and its made-up table answers as Excel does here.
        private void HiddenRows()
        {
            TableSchema schema = Schema(Piles);
            var sets = new (string Name, int[] Rows)[]
            {
                ("none", new int[0]), ("row 5, outside the block", new[] { 5 }), ("the first", new[] { 1 }), ("the middle one", new[] { 2 }), ("the last", new[] { 3 }), ("all three", new[] { 1, 2, 3 }),
            };
            void Kind(string kind, Func<dynamic, dynamic, Action<int[]>> with)
            {
                dynamic book = Open(Copy("F", "hidden"));
                dynamic table = Table((object)book, schema), sheet = table.Parent;
                ShowAll((object)table);
                dynamic body = table.DataBodyRange, column = table.ListColumns["Easting"].DataBodyRange;
                Action<int[]> hide = null;
                string cannot = Answer(() => { hide = with(sheet, table); return "ready"; });
                if (hide == null)
                {
                    Seen(kind, "whether rows can be hidden so", cannot);
                    book.Close(false);
                    return;
                }
                foreach (var set in sets)
                {
                    var told = new List<string>();
                    void Tell(string what, Func<object> ask) => told.Add(what + ": " + Answer(ask));
                    Tell("all shown", () => { hide(new int[0]); return "done"; });
                    // A cell alone goes into its own row always.
                    for (int r = 1; r <= 6; r++) column.Cells[r, 1].Value2 = 1000.0 + r;
                    if (set.Rows.Length > 0) Tell("then hidden", () => { hide(set.Rows); return "done"; });
                    Tell("hidden, asked row by row", () => string.Join(",", Enumerable.Range(1, 6).Where(r => (bool)body.Rows[r].EntireRow.Hidden)));
                    dynamic block = sheet.Range[column.Cells[1, 1], column.Cells[3, 1]];
                    Tell("the block's EntireRow.Hidden", () => block.EntireRow.Hidden);
                    Tell("its RowHeight", () => block.RowHeight);
                    Tell("its Height", () => block.Height);
                    Tell("its cells that show", () => block.SpecialCells(12).Count);
                    Tell("where", () => block.SpecialCells(12).Address);
                    Tell("the table's FilterMode", () => table.AutoFilter.FilterMode);
                    Tell("the sheet's FilterMode", () => sheet.FilterMode);
                    Tell("an array 81, 82, 83 over it", () => { block.Value2 = new object[,] { { 81.0 }, { 82.0 }, { 83.0 } }; return "taken"; });
                    Tell("then the six rows hold", () =>
                    {
                        string has = string.Join(",", Enumerable.Range(1, 6).Select(r => Plain((object)column.Cells[r, 1].Value2)));
                        return (has == "81,82,83,1004,1005,1006" ? "each its own: " : "OTHERS: ") + has;
                    });
                    Seen(kind + "; hidden: " + set.Name, "what Excel answers, and where the array goes", string.Join("; ", told));
                }
                book.Close(false);
            }
            object[] But(object[] names, int[] rows) => names.Where((_, i) => !rows.Contains(i + 1)).ToArray();
            void ByHand(dynamic table, int[] rows) { foreach (int row in rows) table.DataBodyRange.Rows[row].EntireRow.Hidden = true; }
            // Six cells under a header, one column off the table's right side, in its own rows.
            dynamic Beside(dynamic sheet, dynamic table)
            {
                int row = (int)table.Range.Row, column = (int)table.Range.Column + (int)table.ListColumns.Count + 1;
                sheet.Cells[row, column].Value2 = "Side";
                for (int r = 1; r <= 6; r++) sheet.Cells[row + r, column].Value2 = "s" + r;
                return sheet.Range[sheet.Cells[row, column], sheet.Cells[row + 6, column]];
            }
            object[] sides = Enumerable.Range(1, 6).Select(r => (object)("s" + r)).ToArray();

            Kind("a filter of the table", (sheet, table) =>
            {
                object[] names = Cells((object)table).Skip(1).Select(r => (object)r[0]).ToArray();
                return rows => { ShowAll((object)table); if (rows.Length > 0) table.Range.AutoFilter(1, But(names, rows), XlFilterValues); };
            });
            Kind("by hand", (sheet, table) => rows => { table.DataBodyRange.EntireRow.Hidden = false; ByHand(table, rows); });
            Kind("in folded groups", (sheet, table) => rows =>
            {
                sheet.Cells.ClearOutline();
                table.DataBodyRange.EntireRow.Hidden = false;
                foreach (int row in rows) table.DataBodyRange.Rows[row].EntireRow.Group();
                if (rows.Length > 0) sheet.Outline.ShowLevels(1);
            });
            Kind("a filter of another table beside it", (sheet, table) =>
            {
                dynamic other = sheet.ListObjects.Add(1, Beside(sheet, table), Type.Missing, 1);
                return rows => { ShowAll((object)other); if (rows.Length > 0) other.Range.AutoFilter(1, But(sides, rows), XlFilterValues); };
            });
            Kind("a filter of plain cells beside it", (sheet, table) =>
            {
                dynamic cells = Beside(sheet, table);
                return rows => { if (rows.Length > 0) cells.AutoFilter(1, But(sides, rows), XlFilterValues); else cells.AutoFilter(1); };
            });
            Kind("by hand, while the table's filter hides row 5", (sheet, table) =>
            {
                object[] names = Cells((object)table).Skip(1).Select(r => (object)r[0]).ToArray();
                return rows =>
                {
                    ShowAll((object)table);
                    table.DataBodyRange.EntireRow.Hidden = false;
                    table.Range.AutoFilter(1, But(names, new[] { 5 }), XlFilterValues);
                    ByHand(table, rows);
                };
            });

            dynamic locked = Open(Copy("F", "hidden"));
            dynamic safe = Table((object)locked, schema);
            ShowAll((object)safe);
            safe.Parent.Protect();
            dynamic three = safe.Parent.Range[safe.DataBodyRange.Cells[1, 1], safe.DataBodyRange.Cells[3, 1]];
            Seen("a protected sheet, with all rows shown", "whether it answers there", "EntireRow.Hidden: " + Answer(() => three.EntireRow.Hidden) + "; the cells that show: " + Answer(() => three.SpecialCells(12).Count));
            locked.Close(false);

            // How long each way takes over many rows: from outside Excel, where every call goes between two processes.
            dynamic large = Open(Copy("G", "hidden"));
            dynamic many = Table((object)large, schema);
            object[] every = Cells((object)many).Skip(1).Select(r => (object)r[0]).Where((_, i) => i % 2 == 0).ToArray();
            many.Range.AutoFilter(1, every, XlFilterValues);
            dynamic all = many.ListColumns["Easting"].DataBodyRange;
            string Timed(Func<object> ask)
            {
                var clock = Stopwatch.StartNew();
                string answer = Answer(ask);
                return answer + " in " + clock.Elapsed.TotalMilliseconds.ToString("0", CultureInfo.InvariantCulture) + " ms";
            }
            Seen("3,000 rows, every second one hidden by a filter", "each way, and how long it takes from outside Excel", "EntireRow.Hidden of all: " + Timed(() => all.EntireRow.Hidden) + "; the cells that show: "
                + Timed(() => all.SpecialCells(12).Count) + "; the first 300 rows, one by one: " + Timed(() => Enumerable.Range(1, 300).Count(r => (bool)all.Cells[r, 1].EntireRow.Hidden)));
            large.Close(false);
        }

        // ---- rows: the first row of an empty table (#2956)

        // An empty table shows one blank row, and in case C5 the add-in's own came below it. This asks Excel which call makes a row of the blank one: none of it is judged.
        private void FirstRowOfAll()
        {
            TableSchema own = With(LegalOwner);
            void Ask(string name, params (string What, Action<dynamic> Do)[] calls)
            {
                dynamic book = Open(Copy("C", "rows"));
                dynamic table = Table((object)book, own);
                if (Cells((object)table)[0].Contains(LegalOwner)) table.ListColumns[LegalOwner].Delete();
                while ((int)table.ListRows.Count > 0) table.ListRows[1].Delete();
                // The number of rows first and alone; an error in reading one of the three is told as one, apart from the others and from the answer of the call itself.
                string Told(Func<string> ask) { try { return ask(); } catch (Exception e) when (!(e is StopException)) { return "NOT READ, " + e.GetType().Name + " 0x" + e.HResult.ToString("X8"); } }
                string Place(string of, object range) => range == null ? "no " + of : of + " " + (string)((dynamic)range).Address;
                string Now() => Told(() => ((int)table.ListRows.Count).ToString(CultureInfo.InvariantCulture)) + " row(s), " + Told(() => Place("body", (object)table.DataBodyRange)) + ", "
                                + Told(() => Place("blank row", (object)table.InsertRowRange));
                var told = new List<string> { "at first " + Now() };
                foreach (var call in calls)
                {
                    string answer = "";
                    try { call.Do(table); }
                    catch (Exception e) when (!(e is StopException)) { answer = " REFUSED, " + (e is InvalidOperationException ? e.Message : e.GetType().Name + " 0x" + e.HResult.ToString("X8")); }
                    told.Add(call.What + answer + ": " + Now());
                }
                Seen(name, "how many rows Excel counts after each call", string.Join("; ", told));
                book.Close(false);
            }
            // The cell under the last header, as the add-in takes it: from the table's own range, whatever Excel calls that row.
            dynamic Cell(dynamic table) => table.Range.Cells[2, (int)table.ListColumns.Count];
            (string, Action<dynamic>) add = ("the column added", t => t.ListColumns.Add()), row = ("a row added at the end", t => t.ListRows.Add());
            ColumnDraft look = TableSheetDraft.For(own).Columns.First(c => c.Header == LegalOwner);
            // The add-in itself first, as in case C5: what the calls below have to explain.
            Ask("the add-in's own row, with a column that is not there", ("written", t =>
            {
                WriteResult result = _addin.CellsOfActive().InsertRows(own, 0, new[] { NewRow(new Dictionary<string, CellValue> { [LegalOwner] = CellValue.FromText(own.Columns.First(c => c.Header == LegalOwner).Choices.First()) }) });
                if (result.Outcome != WriteOutcome.Written) throw new InvalidOperationException(Of(result));
            }));
            // Its calls to Excel, in its own order (ExcelTableSheet.Look), and each looked at alone.
            Ask("a column and then a row, call by call", add, ("named", t => t.ListColumns[(int)t.ListColumns.Count].Name = LegalOwner),
                ("the old list taken away", t => Cell(t).Validation.Delete()), ("its format", t => Cell(t).NumberFormat = look.NumberFormat ?? "General"),
                ("the list taken away once more", t => Cell(t).Validation.Delete()), ("the new list set", t => Cell(t).Validation.Add(3, 2, Type.Missing, look.ChoiceList, Type.Missing)),
                ("blanks allowed", t => Cell(t).Validation.IgnoreBlank = true), ("the list shown in the cell", t => Cell(t).Validation.InCellDropdown = true),
                ("its width", t => { if (look.Width.HasValue) Cell(t).EntireColumn.ColumnWidth = look.Width.Value; else t.Range.Cells[1, (int)t.ListColumns.Count].Columns.AutoFit(); }), row);
            Ask("a column and a row, and nothing between", add, row);
            Ask("a row alone", row);
            Ask("a row and then a column", row, add);
        }

        // ---- 3: a new column (#2678)

        private enum Comes { Last, NoRoom, Locked }

        private void NewColumn()
        {
            TableSchema schema = With(LegalOwner);
            string Choice(string header, bool isLast) { var words = With(header).Columns.First(c => c.Header == header).Choices; return isLast ? words.Last() : words.First(); }
            void Case(string name, string header, CellValue value, Comes comes, Action<dynamic, dynamic> before, bool isInsert = false)
            {
                TableSchema own = With(header);
                ColumnDraft look = TableSheetDraft.For(own).Columns.First(c => c.Header == header);
                dynamic book = Open(Copy("C", "3"));
                dynamic table = Table((object)book, own), sheet = table.Parent;
                if (Cells((object)table)[0].Contains(header)) table.ListColumns[header].Delete();
                int columns = (int)table.ListColumns.Count;
                string area = table.Range.Address;
                before(sheet, table);
                // Excel may take what is written beside a table into it. It goes out again, with its cells where they are: it is the user's own.
                if ((int)table.ListColumns.Count != columns) table.Resize(sheet.Range[area]);
                List<string[]> was = Cells((object)table);
                string beside = Beside((object)sheet, (int)table.Range.Column + columns), totals = Totals((object)table, columns);
                TableSnapshot read = Read(own);
                ITableStore store = _addin.CellsOfActive();
                WriteResult result = isInsert ? store.InsertRows(own, 0, new[] { NewRow(new Dictionary<string, CellValue> { [header] = value }) })
                                              : store.Write(own, new[] { new CellWrite(Ref(read.Rows[0]), header, CellValue.Empty, value) });
                List<string[]> now = Cells((object)table);
                string seen = Of(result), wrong = null;
                void Wrong(string what) => wrong = wrong == null ? what : wrong + "; " + what;

                if (comes == Comes.Last)
                {
                    if (result.Outcome != WriteOutcome.Written || now[0].Length != columns + 1) Wrong("it did not come");
                    else
                    {
                        string looks = Looks((object)table, look, out string seenLooks);
                        seen += "; last column \"" + now[0].Last() + "\", value \"" + now[1].Last() + "\", " + seenLooks;
                        if (now[0].Last() != header) Wrong("it is not the last column");
                        if (now[1].Last() != value.Text) Wrong("the value is not in its row");
                        if (looks != null) Wrong(looks);
                        string other = isInsert ? (now.Count != 2 ? now.Count - 1 + " rows" : now[1].Take(columns).All(c => c.Length == 0) ? null
                                                              : "the new row holds too: " + string.Join(", ", Enumerable.Range(0, columns).Where(c => now[1][c].Length > 0).Select(c => now[0][c] + " = " + now[1][c])))
                                                : Differ(was, now.Select(r => r.Take(columns).ToArray()).ToList());
                        if (other != null) Wrong("other cells changed: " + other);
                    }
                }
                else
                {
                    if (result.Outcome != (comes == Comes.Locked ? WriteOutcome.Locked : WriteOutcome.NoColumn)) Wrong("another answer was due");
                    string sentence = comes == Comes.Locked ? "The sheet '" + (string)sheet.Name + "' is protected."
                        : "The column '" + header + "' has no room on the sheet '" + (string)sheet.Name + "': something stands to the right of the table, or the sheet ends there. Make room, then try again.";
                    if (result.Detail != sentence) Wrong("the sentence is not: " + sentence);
                    string changed = Differ(was, now);
                    if (changed != null) Wrong("refused, and changed: " + changed);
                }
                if (Beside((object)sheet, (int)table.Range.Column + columns + (now[0].Length - columns)) != beside) Wrong("what stood beside the table is not the same");
                if (Totals((object)table, columns) != totals) Wrong("the row of totals is not the same");

                // The next edit goes on, whatever came of this one: on a protected sheet once it is free.
                if (comes == Comes.Locked) sheet.Unprotect();
                TableSnapshot again = Read(own);
                if (again.Rows.Count == 0)
                {
                    Check(name, "a row to go on with", seen + (wrong == null ? "" : ". WRONG: " + wrong) + "; the table has no row, so there is no next edit", false);
                    book.Close(false);
                    return;
                }
                string plain = PlainColumn(own, again, header);
                WriteResult then = _addin.CellsOfActive().Write(own, new[] { new CellWrite(Ref(again.Rows[0]), plain, again.Rows[0][plain], CellValue.FromText("next")) });
                List<string[]> last = Cells((object)table);
                if (then.Outcome != WriteOutcome.Written || last[1][Array.IndexOf(last[0], plain)] != "next") Wrong("the next edit did not go on");
                Check(name, (comes == Comes.Last ? "it comes last, with its name, format, list and width, and the value in its row; nothing else changed"
                                                 : comes == Comes.NoRoom ? "refused: \"… has no room on the sheet …\", with nothing changed" : "refused: \"The sheet … is protected.\", with nothing changed") + ". The next edit goes on",
                      seen + "; next edit: " + Of(then) + (wrong == null ? "" : ". WRONG: " + wrong), wrong == null);
                book.Close(false);
            }
            CellValue owner = CellValue.FromText(Choice(LegalOwner, false));
            Case("C1 as it is", LegalOwner, owner, Comes.Last, (_, __) => { });
            Case("C2 a list to the right", LegalOwner, owner, Comes.NoRoom, (sheet, table) =>
            {
                int row = (int)table.Range.Row, column = (int)table.Range.Column + (int)table.ListColumns.Count;
                for (int r = 0; r < 3; r++) sheet.Cells[row + r, column].Value2 = "mine " + r;
            });
            Case("C3 a taller table to the right, one column off", LegalOwner, owner, Comes.NoRoom, (sheet, table) =>
            {
                int row = (int)table.Range.Row, column = (int)table.Range.Column + (int)table.ListColumns.Count + 1;
                sheet.Cells[row, column].Value2 = "Mine";
                for (int r = 1; r < 9; r++) sheet.Cells[row + r, column].Value2 = r;
                sheet.ListObjects.Add(1, sheet.Range[sheet.Cells[row, column], sheet.Cells[row + 8, column]], Type.Missing, 1).Name = "MyOwnTable";
            });
            Case("C4 a row of totals", LegalOwner, owner, Comes.Last, (_, table) => table.ShowTotals = true);
            Case("C5 no row in the table", LegalOwner, owner, Comes.Last, (_, table) => { while ((int)table.ListRows.Count > 0) table.ListRows[1].Delete(); }, isInsert: true);
            Case("C6 merged cells to the right", LegalOwner, owner, Comes.NoRoom, (sheet, table) =>
            {
                int row = (int)table.Range.Row, column = (int)table.Range.Column + (int)table.ListColumns.Count;
                dynamic merged = sheet.Range[sheet.Cells[row, column], sheet.Cells[row + 1, column + 1]];
                merged.Merge();
                merged.Cells[1, 1].Value2 = "merged";
            });
            Case("C7 filtered, with its row hidden", LegalOwner, owner, Comes.Last, (_, table) =>
            {
                table.Range.AutoFilter(1, "nothing is called this");
                if (!(bool)table.DataBodyRange.Rows[1].EntireRow.Hidden) throw new InvalidOperationException("C7's filter hides nothing, so the case would say nothing.");
            });
            Case("C8 protected sheet", LegalOwner, owner, Comes.Locked, (sheet, _) => sheet.Protect());
            Case("C9 a unit chosen where its column lacks", UnitColumn, CellValue.FromText(Choice(UnitColumn, true)), Comes.Last, (_, __) => { });
        }

        // The new column's look in Excel, against what the product says of it. Null where it is right.
        private static string Looks(object of, ColumnDraft look, out string seen)
        {
            dynamic table = of, column = table.ListColumns[(int)table.ListColumns.Count], cell = column.DataBodyRange.Cells[1, 1];
            string format = cell.NumberFormat, list = null;
            int kind = 0, style = 0;
            bool isDropped = false;
            // A cell with no rule has no Formula1: Excel answers that with an error.
            try { kind = (int)cell.Validation.Type; style = (int)cell.Validation.AlertStyle; list = ((string)cell.Validation.Formula1).Replace(';', ','); isDropped = (bool)cell.Validation.InCellDropdown; }
            catch (COMException) { }
            double width = (double)column.Range.ColumnWidth, wide = look.Width ?? 0;
            if (look.Width == null)
            {
                // The product fits it to its header: Excel is asked for the same again.
                column.Range.Cells[1, 1].Columns.AutoFit();
                wide = (double)column.Range.ColumnWidth;
            }
            seen = "format " + format + ", list " + (list ?? "none") + ", width " + Plain(width);
            var wrong = new List<string>();
            if (format != (look.NumberFormat ?? "General")) wrong.Add("the format is not " + (look.NumberFormat ?? "General"));
            if (list != look.ChoiceList?.Replace(';', ',')) wrong.Add("the list is not " + (look.ChoiceList ?? "none"));
            else if (list != null && (kind != 3 || style != 2 || !isDropped)) wrong.Add("the list is not one that warns and drops down");
            // A header of more than one word folds, and Excel fits such a one to the width that it has at the time: a second fit gives another width.
            double off = look.Width == null && (bool)column.Range.Cells[1, 1].WrapText ? 1.5 : 0.3;
            if (Math.Abs(width - wide) > off) wrong.Add("the width is not " + Plain(wide));
            return wrong.Count == 0 ? null : string.Join("; ", wrong);
        }

        // A column for the next edit: any text goes into it.
        internal static string PlainColumn(TableSchema table, TableSnapshot has, string not) =>
            table.Columns.First(c => c.Header != not && !table.KeyHeaders.Contains(c.Header) && (c.Choices == null || c.Choices.Count == 0) && c.Type == ColumnType.Text && has.Headers.Contains(c.Header)).Header;

        // What the user has from this column on: every value and merge, each with its own place.
        private static string Beside(object on, int left)
        {
            dynamic sheet = on;
            var found = new List<string>();
            for (int r = 1; r < 18; r++)
                for (int c = left; c < left + 6; c++)
                {
                    dynamic cell = sheet.Cells[r, c];
                    string text = Plain((object)cell.Value2);
                    if (text.Length > 0 || (bool)cell.MergeCells) found.Add(r + "/" + c + " " + (string)cell.MergeArea.Address + " " + text);
                }
            return string.Join("|", found);
        }

        private static string Totals(object of, int columns)
        {
            dynamic table = of;
            if (!(bool)table.ShowTotals) return null;
            return string.Join("|", Enumerable.Range(1, columns).Select(c => Plain((object)table.TotalsRowRange.Cells[1, c].Formula)));
        }

        // ---- 4: a calculated column

        private void Calculated()
        {
            TableSchema schema = Schema(Piles);
            dynamic book = Open(Copy("B", "4"));
            dynamic table = Table((object)book, schema);
            int have = Read(schema).BodyRowCount;
            if (!Check("the table", "at least three piles, so that one can be typed over", have + " piles", have >= 3)) return;
            dynamic column = table.ListColumns.Add();
            column.Name = "Sum";
            column.DataBodyRange.Formula = "=[@Easting]+[@Northing]";
            column.DataBodyRange.Cells[2, 1].Value2 = 12345;
            string Column(string name) => string.Join(", ", Enumerable.Range(1, (int)table.ListRows.Count).Select(r => { dynamic c = table.ListColumns[name].DataBodyRange.Cells[r, 1]; return (bool)c.HasFormula ? (string)c.Formula : "\"" + Plain((object)c.Value2) + "\""; }));
            string was = Column("Sum");
            WriteResult result = _addin.CellsOfActive().InsertRows(schema, have, new[] { NewRow(new Dictionary<string, CellValue>
                { ["Pile"] = CellValue.FromText("N1"), ["Type"] = CellValue.FromText("P1"), ["Easting"] = CellValue.FromNumber(2), ["Northing"] = CellValue.FromNumber(3) }) });
            string now = Column("Sum");
            Check("a row added after one cell was typed over", "written, and the rows that were there keep what they had", Of(result) + "; before: " + was + "; now: " + now,
                  result.Outcome == WriteOutcome.Written && now.StartsWith(was + ", ", StringComparison.Ordinal));
            Seen("the new row then", "whether Excel fills it", now.Substring(now.LastIndexOf(", ", StringComparison.Ordinal) + 2));
            table.ListColumns["Sum"].DataBodyRange.Cells[2, 1].Formula = "=[@Easting]*3";
            Seen("another formula entered in the typed cell of that column", "whether Excel fills the rest of the column", Column("Sum"));
            dynamic second = table.ListColumns.Add();
            second.Name = "Later";
            second.DataBodyRange.Cells[1, 1].Formula = "=[@Easting]*3";
            Seen("one formula entered in an empty column", "whether Excel fills the rest of it", Column("Later"));
        }
    }
}

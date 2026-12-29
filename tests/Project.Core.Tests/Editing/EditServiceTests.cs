using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using Xunit;

namespace Platform.Tests.Editing
{
    /// <summary>SH-2 t4 (#550): EditBatch and EditService.Submit over the in-memory store (design 3.6.4, 3.6.5).</summary>
    public partial class EditServiceTests
    {
        private const int HeaderRow = 3;

        private static readonly string[] Headers = { "No", "Name", "Length" };

        private static TableSchema Items() => new TableSchema("items", "Demo_Items", new[] { "No" }, new[]
        {
            new ColumnSpec("No", ColumnType.Integer, required: true),
            new ColumnSpec("Name", ColumnType.Text, required: true),
            new ColumnSpec("Length", ColumnType.Number, required: false),
        }, new TableSheetLayout("Items"));

        private static TableSchema Parts() => new TableSchema("parts", "Demo_Parts", new[] { "Part" }, new[]
        {
            new ColumnSpec("Part", ColumnType.Text, required: true),
        }, new TableSheetLayout("Parts"));

        private static CellValue N(double value) => CellValue.FromNumber(value);

        private static CellValue T(string value) => CellValue.FromText(value);

        private static CellValue[] Row(double no, string name, double length) => new[] { N(no), T(name), N(length) };

        /// <summary>The in-memory store, with refused reads and a throwing call on request (gate #555, R1).</summary>
        private sealed class Script : ITableStore, IRowGate
        {
            private readonly InMemoryTableStore _inner;

            public Script(InMemoryTableStore inner)
            {
                _inner = inner;
            }

            /// <summary>The next reads are refused with this outcome, as many as <see cref="ReadsRefused"/>.</summary>
            public WriteOutcome ReadOutcome = WriteOutcome.Busy;
            public int ReadsRefused;

            /// <summary>After the next write that is written, the reads are refused this many times.</summary>
            public int ReadsRefusedAfterWrite;

            /// <summary>Whether the tables take a row at their end only, as Excel's under a filter; and each question for it.</summary>
            public bool IsFiltered;
            public readonly List<bool> AskedAtEnd = new List<bool>();
            public int Writes;

            public WriteResult CanChangeRows(TableSchema schema, bool isAtEnd)
            {
                AskedAtEnd.Add(isAtEnd);
                return IsFiltered && !isAtEnd ? WriteResult.Fail(WriteOutcome.RowsHidden, "Filtered as asked.") : WriteResult.Written;
            }

            /// <summary>The next write, insert or delete throws.</summary>
            public bool ThrowNext;

            /// <summary>How many reads reached the store, refused ones included.</summary>
            public int Reads;

            /// <summary>Runs inside the next write, as Excel raises <c>SheetChange</c> inside a <c>Value2</c> write (SP-E2, #130).</summary>
            public Action DuringWrite;

            /// <summary>Reads report a formula in the body, as Excel's <c>HasFormula</c> does; the tables hold no blank row.</summary>
            public bool Formulas;

            /// <summary>As <see cref="Formulas"/>, for this one table only.</summary>
            public string FormulasIn;

            public ReadResult Read(TableSchema schema)
            {
                Reads++;
                if (ReadsRefused == 0) return Formulas || FormulasIn == schema.TableId ? WithFormulas(schema, _inner.Read(schema)) : _inner.Read(schema);
                ReadsRefused--;
                return ReadResult.Fail(ReadOutcome, "Read refused as asked.");
            }

            private static ReadResult WithFormulas(TableSchema schema, ReadResult read)
            {
                if (!read.Found) return read;
                TableSnapshot table = read.Snapshot;
                int columns = table.Headers.Count, rows = table.Rows.Count;
                var header = (object[,])Array.CreateInstance(typeof(object), new[] { 1, columns }, new[] { 1, 1 });
                for (int c = 0; c < columns; c++) header[1, c + 1] = table.Headers[c];
                var body = rows == 0 ? null : (object[,])Array.CreateInstance(typeof(object), new[] { rows, columns }, new[] { 1, 1 });
                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < columns; c++) body[r + 1, c + 1] = ExcelValues.ToValue2(table.Rows[r][table.Headers[c]]);
                }
                var raw = new RawTable(table.ExcelName, table.HeaderRow, columns, header, rows, body, rows == 0 ? null : (object)true);
                return ReadResult.Of(TableReading.Read(schema, raw, TextHasher.Instance));
            }

            public WriteResult Write(TableSchema schema, IReadOnlyList<CellWrite> writes) => After(() =>
            {
                Writes++;
                WriteResult result = _inner.Write(schema, writes);
                Action during = DuringWrite;
                DuringWrite = null;
                during?.Invoke();
                return result;
            });

            public WriteResult InsertRows(TableSchema schema, int position, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows) =>
                After(() => _inner.InsertRows(schema, position, rows));

            /// <summary>The next deletes wait as if Excel were busy, as many as this.</summary>
            public int DeletesBusy;

            /// <summary>Runs once just before the next delete, as a user acting between two of the window's calls.</summary>
            public Action BeforeDelete;

            public WriteResult DeleteRows(TableSchema schema, IReadOnlyList<RowRef> rows)
            {
                Action before = BeforeDelete;
                BeforeDelete = null;
                before?.Invoke();
                if (DeletesBusy == 0) return After(() => _inner.DeleteRows(schema, rows));
                DeletesBusy--;
                return WriteResult.Fail(WriteOutcome.Busy, "Busy as asked.");
            }

            private WriteResult After(Func<WriteResult> call)
            {
                if (ThrowNext)
                {
                    ThrowNext = false;
                    throw new InvalidOperationException("The store failed as asked.");
                }
                WriteResult result = call();
                if (result.Outcome == WriteOutcome.Written && ReadsRefusedAfterWrite > 0)
                {
                    ReadsRefused = ReadsRefusedAfterWrite;
                    ReadsRefusedAfterWrite = 0;
                }
                return result;
            }
        }

        private sealed class Rig
        {
            public readonly InMemoryTableStore Store = new InMemoryTableStore(TextHasher.Instance);
            public readonly Script Script;
            public readonly EditService Service;
            public readonly List<ModelChange> Changes = new List<ModelChange>();
            public readonly List<EditTicket> Ended = new List<EditTicket>();

            public Rig(params CellValue[][] rows) : this(Headers, rows)
            {
            }

            public Rig(string[] headers, params CellValue[][] rows)
            {
                Store.Add("items", "Demo_Items", HeaderRow, headers, rows);
                Store.Add("parts", "Demo_Parts", 1, new[] { "Part" }, new[] { new[] { T("P1") } });
                Script = new Script(Store);
                Service = new EditService(new[] { Items(), Parts() }, Script, TextHasher.Instance);
                Service.Reload();
                Service.ModelChanged += (s, e) => Changes.Add(e);
                Service.PendingEnded += (s, e) => Ended.Add(e);
            }

            public TableSnapshot Table => Service.Current.Tables["items"];

            public RowRef At(int sheetRow)
            {
                RowSnapshot row = Table.Rows.Single(r => r.SheetRow == sheetRow);
                return new RowRef(row.Key, row.SheetRow);
            }

            public CellValue Cell(int sheetRow, string header) => Store.Read(Items()).Snapshot.Rows.Single(r => r.SheetRow == sheetRow)[header];
        }

        private static Rig Three() => new Rig(Row(1, "a", 10), Row(2, "b", 20), Row(3, "c", 30));

        [Theory]
        [InlineData("edit")]
        [InlineData("undo")]
        [InlineData("redo")]
        public void A_locked_primary_table_leaves_related_keys_unchanged_until_retry(string when)
        {
            var rig = Three();
            var service = rig.Service;
            EditTicket Edit() => service.SubmitWithRelated(new EditBatch("Change").Set("items", rig.At(4), "Name", T("d")),
                "items", (batch, read) =>
                {
                    batch.Set("parts", new RowRef("P1", 2), "Part", T("P9"));
                    return null;
                });
            void Check(bool changed)
            {
                Assert.Equal(changed ? "P9" : "P1", rig.Store.Read(Parts()).Snapshot.Rows.Single().Key);
                Assert.Equal(changed ? T("d") : T("a"), rig.Cell(4, "Name"));
            }
            if (when != "edit") Assert.Equal(EditStatus.Written, Edit().Status);
            if (when == "redo") Assert.Equal(EditStatus.Written, service.Undo().Status);
            rig.Changes.Clear();
            rig.Script.DuringWrite = () => rig.Store.FailNext(WriteOutcome.Locked);
            var ticket = when == "edit" ? Edit() : when == "undo" ? service.Undo() : service.Redo();
            Assert.Equal(EditStatus.Waiting, ticket.Status);
            Assert.False(ticket.PartlyWritten);
            Assert.Empty(rig.Changes.SelectMany(c => c.Rekeyed));
            Check(when == "undo");
            Assert.Equal(0, service.RetryPending());
            Check(when != "undo");
        }

        private static EditTicket Together(Rig rig, string name, string part) =>
            rig.Service.SubmitWithRelated(new EditBatch("Change").Set("items", rig.At(4), "Name", T(name)), "items", (batch, read) =>
            {
                var row = read("parts").Rows.Single();
                batch.Set("parts", new RowRef(row.Key, row.SheetRow), "Part", T(part));
                return null;
            });

        private static string PartOf(Rig rig) => rig.Store.Read(Parts()).Snapshot.Rows.Single().Key;

        // Excel that turns busy stays so for a while: the user's own cell and the cells to put back both meet it.
        [Fact]
        public void Related_cells_that_could_not_go_back_go_on_with_the_edit()
        {
            var rig = Three();
            rig.Script.DuringWrite = () => rig.Store.FailNext(WriteOutcome.Busy, 2);
            Assert.Equal(EditStatus.Waiting, Together(rig, "d", "P9").Status);
            Assert.Equal(0, rig.Service.RetryPending());
            Assert.Equal((T("d"), "P9"), (rig.Cell(4, "Name"), PartOf(rig)));
            Assert.Equal(EditStatus.Written, rig.Ended.Single().Status);
            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);
            Assert.Equal((T("a"), "P1"), (rig.Cell(4, "Name"), PartOf(rig)));
        }

        [Fact]
        public void A_store_that_throws_leaves_no_related_cell_changed()
        {
            var rig = Three();
            rig.Script.DuringWrite = () => rig.Script.ThrowNext = true;
            Assert.Throws<InvalidOperationException>(() => Together(rig, "d", "P9"));
            Assert.Equal((T("a"), "P1"), (rig.Cell(4, "Name"), PartOf(rig)));
        }

        [Fact]
        public void A_newer_edit_takes_over_related_cells_that_could_not_go_back()
        {
            var rig = Three();
            rig.Script.DuringWrite = () => rig.Store.FailNext(WriteOutcome.Busy, 3);
            Assert.Equal(EditStatus.Waiting, Together(rig, "d", "P9").Status);
            Together(rig, "e", "P7");
            rig.Service.RetryPending();
            Assert.Equal((T("e"), "P7"), (rig.Cell(4, "Name"), PartOf(rig)));
        }

        // The user's own cell is refused for good, and Excel is busy as the related ones go back.
        [Fact]
        public void A_refused_edit_puts_its_related_cells_back_once_Excel_lets_it()
        {
            var rig = Three();
            rig.Script.DuringWrite = () =>
            {
                rig.Store.SetCell("items", 4, "Name", T("by hand"));
                rig.Script.DuringWrite = () => rig.Store.FailNext(WriteOutcome.Busy);
            };
            Together(rig, "d", "P9");
            rig.Service.RetryPending();
            Assert.Equal((T("by hand"), "P1"), (rig.Cell(4, "Name"), PartOf(rig)));
        }

        // ---- Rows with no name, and rows that share one (#1001) ----
        // Such a row is known by its place alone. While an edit of it waits for Excel, a row the user inserts, deletes or sorts in
        // the sheet puts another row there, which the edit was written into, and answered as saved.

        private static readonly CellValue None = CellValue.Empty;

        private static CellValue[] Of(CellValue no, string name, CellValue length) => new[] { no, T(name), length };

        // Three rows with the key given, each with its own name and with the same length, so that the length proves nothing.
        private static Rig Alike(CellValue key) => new Rig(Row(9, "z", 90), Of(key, "a", None), Of(key, "b", None), Of(key, "c", None));

        private static string Lengths(Rig rig) => string.Join(" ", rig.Store.Read(Items()).Snapshot.Rows.Select(r => r["Name"] + ":" + r["Length"]));

        private static RowRef Named(Rig rig, string name) => rig.At(rig.Table.Rows.Single(r => r["Name"] == T(name)).SheetRow);

        private static void InsertAbove(Rig rig, CellValue key) => rig.Store.InsertRows(Items(), 1, new[]
        {
            (IReadOnlyDictionary<string, CellValue>)new Dictionary<string, CellValue>(TableHeaders.Comparer) { ["No"] = key, ["Name"] = T("new"), ["Length"] = None },
        });

        public static IEnumerable<object[]> Keys() => new[] { new object[] { false }, new object[] { true } };

        [Theory]
        [MemberData(nameof(Keys))]
        public void A_set_that_waits_goes_with_its_row_when_the_sheets_rows_move(bool repeated)
        {
            CellValue key = repeated ? N(5) : None;
            foreach (string move in new[] { "inserted", "deleted", "sorted" })
            {
                Rig rig = Alike(key);
                rig.Store.FailNext(WriteOutcome.Busy);
                Assert.Equal(EditStatus.Waiting, rig.Service.Submit(new EditBatch("Length").Set("items", Named(rig, "b"), "Length", N(25))).Status);
                if (move == "inserted") InsertAbove(rig, key);
                else if (move == "deleted") rig.Store.DeleteRows(Items(), new[] { Named(rig, "a") });
                else rig.Store.MoveRow("items", Named(rig, "b").SheetRow, Named(rig, "c").SheetRow);
                rig.Service.Reload();

                Assert.Equal(0, rig.Service.RetryPending());

                Assert.Equal(EditStatus.Written, Assert.Single(rig.Ended).Status);
                string[] left = Lengths(rig).Split(' ');
                Assert.Contains("b:25", left);
                Assert.Equal(1, left.Count(l => l.EndsWith(":25", StringComparison.Ordinal)));
            }
        }

        [Fact]
        public void A_set_that_waits_through_two_reads_goes_with_its_row_in_both()
        {
            Rig rig = Alike(None);
            rig.Store.FailNext(WriteOutcome.Busy);
            rig.Service.Submit(new EditBatch("Length").Set("items", Named(rig, "b"), "Length", N(25)));
            InsertAbove(rig, None);
            rig.Service.Reload();
            rig.Store.MoveRow("items", Named(rig, "b").SheetRow, Named(rig, "a").SheetRow);
            rig.Service.Reload();

            Assert.Equal(0, rig.Service.RetryPending());

            Assert.Equal("z:90 new: b:25 a: c:", Lengths(rig));
        }

        [Theory]
        [MemberData(nameof(Keys))]
        public void A_delete_that_waits_deletes_its_own_row_when_the_sheets_rows_move(bool repeated)
        {
            CellValue key = repeated ? N(5) : None;
            Rig rig = Alike(key);
            rig.Script.DeletesBusy = 1;
            Assert.Equal(EditStatus.Waiting, rig.Service.Submit(new EditBatch("Delete").DeleteRow("items", Named(rig, "b"))).Status);
            InsertAbove(rig, key);
            rig.Service.Reload();

            Assert.Equal(0, rig.Service.RetryPending());

            Assert.Equal(new[] { "z", "new", "a", "c" }, rig.Store.Read(Items()).Snapshot.Rows.Select(r => r["Name"].Text));
        }

        [Theory]
        [MemberData(nameof(Keys))]
        public void An_edit_sent_on_the_rows_as_they_were_goes_to_the_row_the_user_saw(bool repeated)
        {
            // The sheet changed and its signal is not read yet: the edit's own read finds the rows moved.
            CellValue key = repeated ? N(5) : None;
            Rig rig = Alike(key);
            RowRef seen = Named(rig, "b");
            InsertAbove(rig, key);
            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");

            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("Length").Set("items", seen, "Length", N(25))).Status);

            Assert.Contains("b:25", Lengths(rig).Split(' '));
        }

        [Theory]
        [MemberData(nameof(Keys))]
        public void Rows_moved_with_no_signal_are_found_before_a_write_or_a_delete(bool repeated)
        {
            CellValue key = repeated ? N(5) : None;
            Rig set = Alike(key), delete = Alike(key);
            RowRef b = Named(set, "b");
            InsertAbove(set, key);
            InsertAbove(delete, key);

            Assert.Equal(EditStatus.Written, set.Service.Submit(new EditBatch("Length").Set("items", b, "Length", N(25))).Status);
            Assert.Equal(EditStatus.Written, delete.Service.Submit(new EditBatch("Delete").DeleteRow("items", b)).Status);

            Assert.Equal("z:90 new: a: b:25 c:", Lengths(set));
            Assert.Equal("z:90 new: a: c:", Lengths(delete));
        }

        [Fact]
        public void A_waiting_edit_whose_row_is_gone_or_changed_as_rows_moved_is_refused_and_writes_nothing()
        {
            foreach (bool deleted in new[] { true, false })
            {
                Rig rig = Alike(None);
                rig.Store.FailNext(WriteOutcome.Busy);
                rig.Service.Submit(new EditBatch("Length").Set("items", Named(rig, "b"), "Length", N(25)));
                if (deleted) rig.Store.DeleteRows(Items(), new[] { Named(rig, "b") });
                else
                {
                    rig.Store.SetCell("items", Named(rig, "b").SheetRow, "Name", T("changed"));
                    InsertAbove(rig, None);
                }
                string before = Lengths(rig);
                rig.Service.Reload();

                rig.Service.RetryPending();

                EditTicket ended = Assert.Single(rig.Ended);
                Assert.Equal((EditStatus.Refused, EditRefusal.Conflict), (ended.Status, ended.Refusal));
                Assert.Equal(before, Lengths(rig));
            }
        }

        [Fact]
        public void A_waiting_edit_of_a_row_changed_in_Excel_is_refused_with_its_reason()
        {
            // The sheet cannot tell a cell changed in the row from another row typed in its place.
            Rig rig = Alike(None);
            rig.Store.FailNext(WriteOutcome.Busy);
            int sheetRow = Named(rig, "b").SheetRow;
            rig.Service.Submit(new EditBatch("Length").Set("items", Named(rig, "b"), "Length", N(25)));
            rig.Store.SetCell("items", sheetRow, "Name", T("changed"));
            string before = Lengths(rig);
            rig.Service.Reload();
            rig.Service.RetryPending();

            Assert.Equal(before, Lengths(rig));
            Assert.Equal("Row " + sheetRow + " moved or changed in the sheet, so this edit did not reach it. Look at the table and try again.", Assert.Single(rig.Ended).Detail);
            // The next try, on the rows as they are now, is written.
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(sheetRow), "Length", N(25))).Status);
        }

        [Theory]
        [InlineData("replaced", false)]
        [InlineData("replaced", true)]
        [InlineData("moved and changed", false)]
        [InlineData("moved and changed", true)]
        public void A_row_that_cannot_be_told_takes_no_edit_and_neither_does_the_one_in_its_place(string move, bool delete)
        {
            Rig rig = Alike(None);
            RowRef b = Named(rig, "b");
            if (delete) rig.Script.DeletesBusy = 1; else rig.Store.FailNext(WriteOutcome.Busy);
            var batch = delete ? new EditBatch("D").DeleteRow("items", b) : new EditBatch("L").Set("items", b, "Length", N(25));
            Assert.Equal(EditStatus.Waiting, rig.Service.Submit(batch).Status);
            if (move == "replaced") { rig.Store.DeleteRows(Items(), new[] { b }); InsertAbove(rig, None); rig.Store.MoveRow("items", 5, 7); }
            else { rig.Store.SetCell("items", b.SheetRow, "Name", T("b2")); rig.Store.MoveRow("items", b.SheetRow, Named(rig, "c").SheetRow); }
            string before = Lengths(rig);
            rig.Service.Reload();
            rig.Service.RetryPending();
            string after = Lengths(rig);
            Assert.True(before == after || after.Contains("b2:25") || (delete && after == before.Replace(" b2:", "")), before + " => " + after + " " + rig.Ended.Last().Status);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_row_with_no_name_is_followed_behind_another_edit_that_waits(bool signal)
        {
            Rig rig = Alike(None);
            rig.Store.FailNext(WriteOutcome.Busy);
            rig.Service.Submit(new EditBatch("z").Set("items", Named(rig, "z"), "Length", N(91)));
            rig.Store.FailNext(WriteOutcome.Busy);
            rig.Service.Submit(new EditBatch("b").Set("items", Named(rig, "b"), "Length", N(25)));
            Assert.Equal(2, rig.Service.Pending.Count);
            InsertAbove(rig, None);
            if (signal) rig.Service.MarkChanged(ChangeOrigin.Manual, "items");
            rig.Service.RetryPending();
            Assert.Equal("z:91 new: a: b:25 c:", Lengths(rig));
        }

        // The read before the write is refused.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void An_edit_waits_while_the_read_before_its_write_is_refused(bool delete)
        {
            Rig rig = Alike(None);
            RowRef b = Named(rig, "b");
            InsertAbove(rig, None);
            rig.Script.ReadsRefused = 1;
            EditTicket t = rig.Service.Submit(delete ? new EditBatch("D").DeleteRow("items", b) : new EditBatch("L").Set("items", b, "Length", N(25)));
            string first = t.Status + " " + Lengths(rig);
            rig.Service.RetryPending();
            Assert.Equal("Waiting z:90 new: a: b: c: | " + (delete ? "z:90 new: a: c:" : "z:90 new: a: b:25 c:"), first + " | " + Lengths(rig));
        }

        // The window's own write is not read back; the user inserts a row before the next read.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Rows_moved_while_the_windows_own_write_is_unread_take_no_waiting_edit(bool delete)
        {
            Rig rig = Alike(None);
            rig.Store.FailNext(WriteOutcome.Busy);
            rig.Service.Submit(new EditBatch("z").Set("items", Named(rig, "z"), "Length", N(91)));
            rig.Script.ReadsRefusedAfterWrite = 2;
            RowRef b = Named(rig, "b");
            EditTicket t = rig.Service.Submit(delete ? new EditBatch("D").DeleteRow("items", b) : new EditBatch("L").Set("items", b, "Length", N(25)));
            Assert.Equal(EditStatus.Waiting, t.Status);
            Assert.Equal("z:91 a: b: c:", Lengths(rig));
            InsertAbove(rig, None);
            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");
            rig.Service.RetryPending();
            string after = Lengths(rig);
            Assert.True(after == "z:91 new: a: b: c:" || after == (delete ? "z:91 new: a: c:" : "z:91 new: a: b:25 c:"), after + " " + rig.Ended.Last().Status);
        }

        // A delete sent on the rows as they were, with a signal not read yet.
        [Theory]
        [MemberData(nameof(Keys))]
        public void A_delete_sent_on_the_rows_as_they_were_deletes_the_row_the_user_saw(bool repeated)
        {
            CellValue key = repeated ? N(5) : None;
            Rig rig = Alike(key);
            RowRef b = Named(rig, "b");
            InsertAbove(rig, key);
            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");
            rig.Service.Submit(new EditBatch("D").DeleteRow("items", b));
            Assert.Equal("z:90 new: a: c:", Lengths(rig));
        }

        // Of two rows with one name, the edited one is deleted in the sheet; the other is the only one left.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void The_other_of_two_rows_with_one_name_takes_no_edit_of_the_one_deleted(bool delete)
        {
            var rig = new Rig(Row(9, "z", 90), Of(N(5), "b", None), Of(N(5), "c", None));
            RowRef b = Named(rig, "b");
            if (delete) rig.Script.DeletesBusy = 1; else rig.Store.FailNext(WriteOutcome.Busy);
            rig.Service.Submit(delete ? new EditBatch("D").DeleteRow("items", b) : new EditBatch("L").Set("items", b, "Length", N(25)));
            rig.Store.DeleteRows(Items(), new[] { b });
            rig.Service.Reload();
            rig.Service.RetryPending();
            Assert.Equal("z:90 c:", Lengths(rig));
            Assert.Equal(EditStatus.Refused, rig.Ended.Last().Status);
        }

        // An undo of a set on a row whose name another row has, once the rows moved.
        [Fact]
        public void An_undo_never_falls_back_to_another_row_with_the_same_name()
        {
            var rig = new Rig(Row(5, "c", 25), Row(1, "a", 10), Row(5, "b", 20));
            rig.Service.Submit(new EditBatch("L").Set("items", Named(rig, "b"), "Length", N(25)));
            rig.Store.MoveRow("items", 6, 5);
            rig.Service.Reload();
            rig.Service.Undo();
            Assert.Equal("c:25 b:25 a:10", Lengths(rig));
        }

        // Two rows with no name that differ in the last column alone, sorted.
        [Fact]
        public void Rows_that_differ_in_the_last_column_alone_are_told_apart()
        {
            var rig = new Rig(Row(9, "z", 90), Of(None, "a", N(10)), Of(None, "a", N(20)));
            rig.Store.FailNext(WriteOutcome.Busy);
            rig.Service.Submit(new EditBatch("N").Set("items", rig.At(6), "Name", T("b")));
            rig.Store.MoveRow("items", 6, 5);
            rig.Service.Reload();
            rig.Service.RetryPending();
            Assert.Equal("z:90 b:20 a:10", Lengths(rig));
        }

        // A row that differs from the edited one in its name alone, sorted.
        [Fact]
        public void Rows_that_differ_in_the_name_alone_are_told_apart()
        {
            var rig = new Rig(Of(N(7), "b", None), Of(N(5), "b", None), Of(N(5), "c", None));
            rig.Store.FailNext(WriteOutcome.Busy);
            rig.Service.Submit(new EditBatch("L").Set("items", rig.At(5), "Length", N(25)));
            rig.Store.MoveRow("items", 5, 4);
            rig.Service.Reload();
            rig.Service.RetryPending();
            Assert.Equal("5=25 7= 5=", string.Join(" ", rig.Store.Read(Items()).Snapshot.Rows.Select(r => r.Key + "=" + r["Length"])));
        }

        // Zones numbered again: every name is unique before and after, but it names another row (#2085's review).
        [Theory]
        [InlineData(false, true)]
        [InlineData(true, true)]
        [InlineData(false, false)]
        [InlineData(true, false)]
        public void Rows_numbered_again_take_no_edit_that_was_meant_for_another(bool delete, bool signal)
        {
            var rig = new Rig(Of(N(1), "a", None), Of(N(2), "b", None), Of(N(3), "c", None));
            RowRef b = Named(rig, "b");
            if (delete) rig.Script.DeletesBusy = 1; else rig.Store.FailNext(WriteOutcome.Busy);
            rig.Service.Submit(delete ? new EditBatch("D").DeleteRow("items", b) : new EditBatch("L").Set("items", b, "Length", N(25)));
            rig.Store.InsertRows(Items(), 0, new[] { (IReadOnlyDictionary<string, CellValue>)new Dictionary<string, CellValue>(TableHeaders.Comparer) { ["No"] = None, ["Name"] = T("new"), ["Length"] = None } });
            for (int n = 1; n <= 4; n++) rig.Store.SetCell("items", HeaderRow + n, "No", N(n));
            if (signal) rig.Service.Reload();

            Assert.Equal(0, rig.Service.RetryPending());

            Assert.Equal("new: a: b: c:", Lengths(rig));
            EditTicket ended = Assert.Single(rig.Ended);
            Assert.Equal((EditStatus.Refused, EditRefusal.Conflict), (ended.Status, ended.Refusal));
            Assert.Contains("moved or changed in the sheet", ended.Detail);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_named_row_changed_in_another_cell_still_takes_its_edit(bool twin)
        {
            // With twin, another row holds the same but its name, before as after: it is no row that moved.
            var rig = new Rig(Of(N(1), "a", None), Of(N(2), "b", None), Of(N(3), twin ? "b" : "c", None));
            int two = HeaderRow + 2;
            rig.Store.FailNext(WriteOutcome.Busy);
            rig.Service.Submit(new EditBatch("L").Set("items", rig.At(two), "Length", N(25)));
            rig.Store.SetCell("items", two, "Name", T("changed"));
            rig.Service.Reload();
            rig.Service.RetryPending();

            Assert.Equal("a: changed:25 " + (twin ? "b:" : "c:"), Lengths(rig));
        }

        // Of two rows with one name the window deletes one, and that write is not read back: the name is the other's own now.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_name_that_became_unique_by_a_write_not_read_back_takes_no_edit_of_the_row_deleted(bool delete)
        {
            var rig = new Rig(Row(9, "z", 90), Of(N(5), "b", None), Of(N(5), "c", None));
            RowRef b = Named(rig, "b"), c = Named(rig, "c");
            rig.Script.ReadsRefusedAfterWrite = 1;
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("D").DeleteRow("items", b)).Status);

            Assert.Equal(EditStatus.Refused, rig.Service.Submit(delete ? new EditBatch("D").DeleteRow("items", b) : new EditBatch("L").Set("items", b, "Length", N(25))).Status);
            Assert.Equal("z:90 c:", Lengths(rig));
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("L").Set("items", new RowRef(c.Key, c.SheetRow - 1), "Length", N(7))).Status);
            Assert.Equal("z:90 c:7", Lengths(rig));
        }

        [Fact]
        public void The_first_of_two_rows_with_one_name_takes_no_edit_of_the_second_deleted_by_a_write_not_read_back()
        {
            var rig = new Rig(Row(9, "z", 90), Of(N(5), "b", None), Of(N(5), "c", None));
            RowRef c = Named(rig, "c");
            rig.Script.ReadsRefusedAfterWrite = 1;
            rig.Service.Submit(new EditBatch("D").DeleteRow("items", c));

            Assert.Equal(EditStatus.Refused, rig.Service.Submit(new EditBatch("L").Set("items", c, "Length", N(25))).Status);
            Assert.Equal("z:90 b:", Lengths(rig));
        }

        // The window gives a row's name to another that holds the same, and that write is not read back.
        [Fact]
        public void An_edit_of_a_row_whose_name_the_write_gave_away_goes_with_the_row()
        {
            var rig = new Rig(Of(N(5), "a", None), Of(N(3), "a", None));
            int first = HeaderRow + 1;
            RowRef a = rig.At(first);
            rig.Script.ReadsRefusedAfterWrite = 1;
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("N").Set("items", a, "No", N(7)).Set("items", rig.At(first + 1), "No", N(5))).Status);

            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("L").Set("items", a, "Length", N(25))).Status);

            Assert.Equal(new[] { "7:25", "5:" }, rig.Store.Read(Items()).Snapshot.Rows.Select(r => r["No"] + ":" + r["Length"]));
        }

        // The window's own write was not read back, and nobody touched the sheet: the next edit of the row it named is written.
        [Fact]
        public void An_edit_after_a_write_that_was_not_read_back_is_written_where_nothing_moved()
        {
            Rig rig = Alike(None);
            RowRef b = Named(rig, "b");
            rig.Script.ReadsRefusedAfterWrite = 1;
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("N").Set("items", b, "Name", T("b2"))).Status);

            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("L").Set("items", b, "Length", N(25))).Status);

            Assert.Equal("z:90 a: b2:25 c:", Lengths(rig));
        }

        // As above, and that write brought the table a column of the product's (#2643): the read after it has one more. A column that the user put beside it
        // with something in it is another thing: the row is not as the window left it.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void An_edit_after_a_write_that_brought_a_column_and_was_not_read_back_is_written(bool isUsersToo)
        {
            var rig = new Rig(new[] { "No", "Name" }, new[] { None, T("a") }, new[] { None, T("b") });
            RowRef b = Named(rig, "b");
            rig.Script.ReadsRefusedAfterWrite = 1;
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("L").Set("items", b, "Length", N(25))).Status);
            if (isUsersToo)
            {
                rig.Store.Remove("items");
                rig.Store.Add("items", "Demo_Items", HeaderRow, new[] { "No", "Name", "Length", "Mine" }, new[] { new[] { None, T("a"), None, T("x") }, new[] { None, T("b"), N(25), T("y") } });
            }

            EditTicket ticket = rig.Service.Submit(new EditBatch("N").Set("items", b, "Name", T("b2")));
            Assert.Equal(isUsersToo ? EditStatus.Refused : EditStatus.Written, ticket.Status);
            Assert.Equal(isUsersToo ? "a: b:25" : "a: b2:25", string.Join(" ", rig.Store.Read(Items()).Snapshot.Rows.Select(r => r["Name"] + ":" + r["Length"])));
        }

        // Excel took the new column, and refused its value: the edit waits, and goes into its row once Excel is free. Nobody touched that row.
        [Theory]
        [InlineData(null)]
        [InlineData(2)]
        public void An_edit_that_waits_with_its_column_there_already_is_written(int? number)
        {
            CellValue no = number == null ? None : N(number.Value);
            var rig = new Rig(new[] { "No", "Name" }, new[] { None, T("a") }, new[] { no, T("b") });
            rig.Store.FailNext(WriteOutcome.Busy);
            Assert.Equal(EditStatus.Waiting, rig.Service.Submit(new EditBatch("L").Set("items", Named(rig, "b"), "Length", N(25))).Status);
            rig.Store.Remove("items");
            rig.Store.Add("items", "Demo_Items", HeaderRow, new[] { "No", "Name", "Length" }, new[] { new[] { None, T("a"), None }, new[] { None, T("z"), None }, new[] { no, T("b"), None } });

            rig.Service.RetryPending();
            Assert.Equal(EditStatus.Written, rig.Ended.Single().Status);
            Assert.Equal("a: z: b:25", string.Join(" ", rig.Store.Read(Items()).Snapshot.Rows.Select(r => r["Name"] + ":" + r["Length"])));
        }

        // Two rows that hold the same but for what stands under a column that came behind: that alone tells them apart, so it counts.
        [Theory]
        [InlineData("Length")]
        [InlineData("Mine")]
        public void An_edit_that_waits_goes_to_no_other_row_that_only_a_later_column_tells_apart(string header)
        {
            CellValue Of(double first, string second) => header == "Mine" ? T(second) : N(first);
            var rig = new Rig(new[] { "No", "Name" }, new[] { None, T("x") }, new[] { None, T("x") });
            rig.Store.FailNext(WriteOutcome.Busy);
            RowRef first = rig.At(HeaderRow + 1);
            Assert.Equal(EditStatus.Waiting, rig.Service.Submit(new EditBatch("N").Set("items", first, "Name", T("y"))).Status);
            rig.Store.Remove("items");
            rig.Store.Add("items", "Demo_Items", HeaderRow, new[] { "No", "Name", header }, new[] { new[] { None, T("x"), Of(2, "second") }, new[] { None, T("x"), Of(1, "first") } });

            rig.Service.RetryPending();
            Assert.Equal(EditStatus.Refused, rig.Ended.Single().Status);
            Assert.Equal("x x", string.Join(" ", rig.Store.Read(Items()).Snapshot.Rows.Select(r => r["Name"])));
        }

        // Rows of one name, and the value that the window wrote is all that tells which is which once they are numbered again.
        [Fact]
        public void Rows_of_one_name_that_were_numbered_again_are_told_by_the_new_columns_value()
        {
            var rig = new Rig(new[] { "No", "Name" }, new[] { N(1), T("x") }, new[] { N(2), T("x") }, new[] { N(3), T("x") });
            RowRef one = rig.At(HeaderRow + 1), two = rig.At(HeaderRow + 2);
            rig.Script.ReadsRefusedAfterWrite = 1;
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("L").Set("items", one, "Length", N(10))).Status);
            rig.Store.Remove("items");
            rig.Store.Add("items", "Demo_Items", HeaderRow, new[] { "No", "Name", "Length" }, new[] { new[] { N(1), T("x"), None }, new[] { N(2), T("x"), N(10) }, new[] { N(3), T("x"), None }, new[] { N(4), T("x"), None } });

            Assert.Equal(EditStatus.Refused, rig.Service.Submit(new EditBatch("L").Set("items", two, "Length", N(25))).Status);
            Assert.Equal(new[] { None, N(10), None, None }, rig.Store.Read(Items()).Snapshot.Rows.Select(r => r["Length"]));
        }

        // The user also put a column of notes behind it. No row holds in all its columns what one held before, and the columns from before tell all the same.
        [Fact]
        public void Rows_that_were_numbered_again_are_noticed_beside_the_users_notes_too()
        {
            var rig = new Rig(new[] { "No", "Name" }, new[] { N(1), T("a") }, new[] { N(2), T("b") });
            RowRef one = rig.At(HeaderRow + 1), two = rig.At(HeaderRow + 2);
            rig.Script.ReadsRefusedAfterWrite = 1;
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("L").Set("items", one, "Length", N(10))).Status);
            rig.Store.Remove("items");
            rig.Store.Add("items", "Demo_Items", HeaderRow, new[] { "No", "Name", "Length", "Mine" }, new[] { new[] { N(1), T("new"), None, T("n") }, new[] { N(2), T("a"), N(10), T("m") }, new[] { N(3), T("b"), None, T("o") } });
            Assert.Equal(EditStatus.Refused, rig.Service.Submit(new EditBatch("N").Set("items", two, "Name", T("b2"))).Status);
        }

        // The row was deleted in Excel while its edit waited, and its number and name stand on another row, with a note that it never had: that is another one.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void An_edit_that_waits_goes_to_no_other_row_of_its_number_with_something_in_a_later_column(bool hasNote)
        {
            var rig = new Rig(new[] { "No", "Name" }, new[] { N(1), T("a") }, new[] { N(2), T("b") });
            rig.Store.FailNext(WriteOutcome.Busy);
            Assert.Equal(EditStatus.Waiting, rig.Service.Submit(new EditBatch("L").Set("items", rig.At(HeaderRow + 2), "Length", N(25))).Status);
            rig.Store.Remove("items");
            rig.Store.Add("items", "Demo_Items", HeaderRow, new[] { "No", "Name", "Length", "Mine" }, new[] { new[] { N(2), T("b"), None, hasNote ? T("o") : None }, new[] { N(1), T("a"), None, None } });
            rig.Service.RetryPending();
            Assert.Equal(hasNote ? EditStatus.Refused : EditStatus.Written, rig.Ended.Single().Status);
        }

        // Twins, swapped and numbered again with no row more or less (#2688): what the window wrote is on the other number by now, and that alone tells it. The
        // column can have been there before, or have come with the write, or stand before a column of the user's own that came as well.
        [Theory]
        [InlineData(true, false)]
        [InlineData(false, false)]
        [InlineData(false, true)]
        public void Twins_that_were_swapped_after_a_write_are_told_apart_by_it(bool hadColumn, bool hasNotes)
        {
            var rig = hadColumn ? new Rig(Row(1, "x", 5), Row(2, "x", 5)) : new Rig(new[] { "No", "Name" }, new[] { N(1), T("x") }, new[] { N(2), T("x") });
            CellValue was = hadColumn ? N(5) : None;
            RowRef one = rig.At(HeaderRow + 1), two = rig.At(HeaderRow + 2);
            rig.Script.ReadsRefusedAfterWrite = 1;
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("L").Set("items", one, "Length", N(10))).Status);
            rig.Store.Remove("items");
            rig.Store.Add("items", "Demo_Items", HeaderRow, new[] { "No", "Name", "Length" }.Concat(hasNotes ? new[] { "Mine" } : new string[0]).ToArray(), new[]
            {
                new[] { N(1), T("x"), was }.Concat(hasNotes ? new[] { T("a") } : new CellValue[0]).ToArray(), new[] { N(2), T("x"), N(10) }.Concat(hasNotes ? new[] { T("b") } : new CellValue[0]).ToArray(),
            });

            Assert.Equal(EditStatus.Refused, rig.Service.Submit(new EditBatch("L").Set("items", two, "Length", N(25))).Status);
            Assert.Equal(new[] { was, N(10) }, rig.Store.Read(Items()).Snapshot.Rows.Select(r => r["Length"]));
        }

        // The write also deleted the row above them, so each stands one row higher than the window shows. And once it was read, all of it can happen again.
        [Fact]
        public void Twins_are_told_apart_after_a_write_that_deleted_a_row_and_after_the_next_one_too()
        {
            var rig = new Rig(Row(1, "a", 1), Row(2, "x", 5), Row(3, "x", 5));
            void Sheet(params CellValue[][] rows)
            {
                rig.Store.Remove("items");
                rig.Store.Add("items", "Demo_Items", HeaderRow, Headers, rows);
            }
            rig.Script.ReadsRefusedAfterWrite = 1;
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("One").Set("items", rig.At(HeaderRow + 2), "Length", N(10)).DeleteRow("items", rig.At(HeaderRow + 1))).Status);
            Sheet(Row(2, "x", 5), Row(3, "x", 10));
            Assert.Equal(EditStatus.Refused, rig.Service.Submit(new EditBatch("L").Set("items", new RowRef(rig.At(HeaderRow + 3).Key, HeaderRow + 3), "Length", N(25))).Status);

            // The window shows it by now: 2 has 5, and 3 has 10. The same again, with the other value.
            Assert.Equal(new[] { N(5), N(10) }, rig.Table.Rows.Select(r => r["Length"]));
            Sheet(Row(2, "x", 7), Row(3, "x", 7));
            rig.Service.Reload();
            RowRef three = rig.At(HeaderRow + 2);
            rig.Script.ReadsRefusedAfterWrite = 1;
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("Two").Set("items", rig.At(HeaderRow + 1), "Length", N(20))).Status);
            Sheet(Row(2, "x", 7), Row(3, "x", 20));
            Assert.Equal(EditStatus.Refused, rig.Service.Submit(new EditBatch("L").Set("items", three, "Length", N(25))).Status);
        }

        // The write also put a row in, which is one of those that can stand under another number by now.
        [Fact]
        public void A_row_that_the_write_put_in_is_told_from_the_others_too()
        {
            var rig = new Rig(Row(1, "x", 5), Row(2, "x", 10), Row(3, "z", 30));
            RowRef two = rig.At(HeaderRow + 2);
            rig.Script.ReadsRefusedAfterWrite = 1;
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("One").Set("items", rig.At(HeaderRow + 1), "Length", N(10)).DeleteRow("items", rig.At(HeaderRow + 3))
                .InsertRow("items", 3, new Dictionary<string, CellValue> { ["No"] = N(4), ["Name"] = T("x"), ["Length"] = N(15) })).Status);
            Assert.Equal(new[] { "1 x 10", "2 x 10", "4 x 15" }, rig.Store.Read(Items()).Snapshot.Rows.Select(r => r["No"] + " " + r["Name"] + " " + r["Length"]));
            rig.Store.Remove("items");
            rig.Store.Add("items", "Demo_Items", HeaderRow, Headers, new[] { Row(1, "x", 10), Row(2, "x", 15) });

            Assert.Equal(EditStatus.Refused, rig.Service.Submit(new EditBatch("L").Set("items", two, "Length", N(25))).Status);
            Assert.Equal(new[] { N(10), N(15) }, rig.Store.Read(Items()).Snapshot.Rows.Select(r => r["Length"]));
        }

        // One out and one in, so that as many rows are alike as before: counting them tells nothing.
        [Fact]
        public void Rows_that_were_numbered_again_are_noticed_though_as_many_are_alike()
        {
            var rig = new Rig(Row(1, "x", 10), Row(2, "x", 15));
            RowRef one = rig.At(HeaderRow + 1);
            rig.Script.ReadsRefusedAfterWrite = 1;
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("In").InsertRow("items", 2, new Dictionary<string, CellValue> { ["No"] = N(3), ["Name"] = T("x"), ["Length"] = N(10) })).Status);
            rig.Store.Remove("items");
            rig.Store.Add("items", "Demo_Items", HeaderRow, Headers, new[] { Row(1, "x", 15), Row(2, "x", 10), Row(3, "x", 15) });
            Assert.Equal(EditStatus.Refused, rig.Service.Submit(new EditBatch("L").Set("items", one, "Length", N(25))).Status);
            Assert.Equal(new[] { N(15), N(10), N(15) }, rig.Store.Read(Items()).Snapshot.Rows.Select(r => r["Length"]));
        }

        // The user changed the other twin in Excel, and swapped nothing: each number is its own row's still.
        [Fact]
        public void Twins_of_which_the_user_changed_one_stay_themselves()
        {
            var rig = new Rig(Row(1, "x", 5), Row(2, "x", 5));
            RowRef one = rig.At(HeaderRow + 1), two = rig.At(HeaderRow + 2);
            rig.Script.ReadsRefusedAfterWrite = 1;
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("L").Set("items", one, "Length", N(10))).Status);
            rig.Store.SetCell("items", two.SheetRow, "Length", N(30));
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("N").Set("items", two, "Name", T("y"))).Status);
            Assert.Equal(new[] { "1 x 10", "2 y 30" }, rig.Store.Read(Items()).Snapshot.Rows.Select(r => r["No"] + " " + r["Name"] + " " + r["Length"]));
        }

        // The user gave the second row the first one's name, and moved nothing. With what the window wrote beside it, each is known still.
        [Fact]
        public void A_name_that_two_rows_have_now_is_no_new_number_where_the_windows_value_tells_them()
        {
            var rig = new Rig(new[] { "No", "Name" }, new[] { N(1), T("x") }, new[] { N(2), T("y") });
            RowRef one = rig.At(HeaderRow + 1), two = rig.At(HeaderRow + 2);
            rig.Script.ReadsRefusedAfterWrite = 1;
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("L").Set("items", one, "Length", N(10))).Status);
            rig.Store.SetCell("items", two.SheetRow, "Name", T("x"));
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("L").Set("items", two, "Length", N(25))).Status);
            Assert.Equal(new[] { N(10), N(25) }, rig.Store.Read(Items()).Snapshot.Rows.Select(r => r["Length"]));
        }

        // The window gave a blank value under a column that the table lacks, which brings none. The user added that column, filled it, and swapped two rows.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_blank_value_is_no_column_that_the_window_brought(bool isInNewRow)
        {
            var rig = new Rig(new[] { "No", "Name" }, new[] { N(1), T("x") }, new[] { N(2), T("y") }, new[] { N(3), T("z") });
            RowRef one = rig.At(HeaderRow + 1), three = rig.At(HeaderRow + 3);
            rig.Script.ReadsRefusedAfterWrite = 1;
            EditBatch batch = isInNewRow ? new EditBatch("In").InsertRow("items", 3, new Dictionary<string, CellValue> { ["No"] = N(4), ["Name"] = T("w"), ["Length"] = None })
                : new EditBatch("Set").Set("items", three, "Name", T("w")).Set("items", three, "Length", None);
            Assert.Equal(EditStatus.Written, rig.Service.Submit(batch).Status);
            List<RowSnapshot> rows = rig.Store.Read(Items()).Snapshot.Rows.ToList();
            rig.Store.Remove("items");
            rig.Store.Add("items", "Demo_Items", HeaderRow, new[] { "No", "Name", "Length" }, new[] { new[] { N(1), T("y"), N(22) }, new[] { N(2), T("x"), N(21) } }
                .Concat(rows.Skip(2).Select((r, i) => new[] { r["No"], r["Name"], N(23 + i) })).ToArray());
            Assert.Equal(EditStatus.Refused, rig.Service.Submit(new EditBatch("L").Set("items", one, "Length", N(99))).Status);
        }

        // The window brought the column with a value of the third row, or with a new row. The user filled it for the first two, and swapped them: their names tell.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Rows_with_names_of_their_own_are_told_by_them_whatever_the_new_column_holds(bool isInNewRow)
        {
            var rows = new[] { new[] { N(1), T("x") }, new[] { N(2), T("y") }, new[] { N(3), T("z") } };
            var rig = new Rig(new[] { "No", "Name" }, rows.Take(isInNewRow ? 2 : 3).ToArray());
            RowRef one = rig.At(HeaderRow + 1);
            rig.Script.ReadsRefusedAfterWrite = 1;
            EditBatch batch = isInNewRow ? new EditBatch("In").InsertRow("items", 2, new Dictionary<string, CellValue> { ["No"] = N(3), ["Name"] = T("z"), ["Length"] = N(30) })
                : new EditBatch("Set").Set("items", rig.At(HeaderRow + 3), "Length", N(30));
            Assert.Equal(EditStatus.Written, rig.Service.Submit(batch).Status);
            rig.Store.Remove("items");
            rig.Store.Add("items", "Demo_Items", HeaderRow, new[] { "No", "Name", "Length" }, new[] { new[] { N(1), T("y"), N(22) }, new[] { N(2), T("x"), N(21) }, new[] { N(3), T("z"), N(30) } });
            Assert.Equal(EditStatus.Refused, rig.Service.Submit(new EditBatch("L").Set("items", one, "Length", N(99))).Status);
        }

        // The window numbered a row itself, and that one stands as it left it: the name that the user then gave another row is no sign of a move.
        [Fact]
        public void A_row_that_the_window_numbered_is_no_sign_of_a_move()
        {
            var rig = new Rig(new[] { "No", "Name" }, new[] { N(1), T("x") }, new[] { N(2), T("y") });
            RowRef one = rig.At(HeaderRow + 1), two = rig.At(HeaderRow + 2);
            rig.Script.ReadsRefusedAfterWrite = 1;
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("First").Set("items", one, "No", N(3)).Set("items", one, "Length", N(10))).Status);
            rig.Store.SetCell("items", two.SheetRow, "Name", T("x"));
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("L").Set("items", two, "Length", N(25))).Status);
            Assert.Equal(new[] { N(10), N(25) }, rig.Store.Read(Items()).Snapshot.Rows.Select(r => r["Length"]));
        }

        // The user put a column of notes before the one that the window brought, and swapped the two rows: only the window's value tells them, wherever it stands.
        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        public void The_windows_new_column_tells_rows_apart_where_another_stands_before_it(int asked)
        {
            var rig = new Rig(new[] { "No", "Name" }, new[] { N(1), T("x") }, new[] { N(2), T("x") });
            RowRef[] rows = { rig.At(HeaderRow + 1), rig.At(HeaderRow + 2) };
            rig.Script.ReadsRefusedAfterWrite = 1;
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("First").Set("items", rows[0], "Length", N(10))).Status);
            rig.Store.Remove("items");
            rig.Store.Add("items", "Demo_Items", HeaderRow, new[] { "No", "Name", "Notes", "Length" }, new[] { new[] { N(1), T("x"), T("B"), None }, new[] { N(2), T("x"), T("A"), N(10) } });
            Assert.Equal(EditStatus.Refused, rig.Service.Submit(new EditBatch("L").Set("items", rows[asked], "Length", N(99))).Status);
        }

        // In a table with formulas, the lengths happen to run with the rows once the window has written one. It typed there, so they are no running number of a formula's.
        [Fact]
        public void A_column_that_the_window_wrote_in_is_no_running_number()
        {
            var rig = new Rig(new[] { "No", "Name", "Length", "Sequence" }, new[] { N(2), T("x"), N(10), N(HeaderRow + 1) }, new[] { N(1), T("x"), N(12), N(HeaderRow + 2) });
            RowRef two = rig.At(HeaderRow + 1), one = rig.At(HeaderRow + 2);
            rig.Script.Formulas = true;
            rig.Script.ReadsRefusedAfterWrite = 1;
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("First").Set("items", one, "Length", N(11))).Status);
            rig.Store.SetCell("items", two.SheetRow, "No", N(1));
            rig.Store.SetCell("items", one.SheetRow, "No", N(2));
            Assert.Equal(EditStatus.Refused, rig.Service.Submit(new EditBatch("L").Set("items", two, "Length", N(25))).Status);
            Assert.Equal(new[] { N(10), N(11) }, rig.Store.Read(Items()).Snapshot.Rows.Select(r => r["Length"]));
        }

        // The lengths are a running formula of the user's, such as =ROW(). The window clears one, or puts in a row with none, and that makes no typed column of it. Its
        // numbers change as the rows move down for the new one, which is no sign that anybody numbered them again.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_blank_that_the_window_wrote_makes_no_typed_column_of_a_running_number(bool isInNewRow)
        {
            var rig = new Rig(new[] { "No", "Name", "Length" }, new[] { N(1), T("x"), N(HeaderRow + 1) }, new[] { N(2), T("x"), N(HeaderRow + 2) }, new[] { N(3), T("x"), N(HeaderRow + 3) });
            RowRef one = rig.At(HeaderRow + 1), three = rig.At(HeaderRow + 3);
            rig.Script.Formulas = true;
            rig.Script.ReadsRefusedAfterWrite = 1;
            var values = new Dictionary<string, CellValue> { ["No"] = N(4), ["Name"] = T("x") };
            if (isInNewRow) values["Length"] = None;
            EditBatch batch = new EditBatch("First").InsertRow("items", 0, values);
            if (!isInNewRow) batch.Set("items", three, "Length", None);
            Assert.Equal(EditStatus.Written, rig.Service.Submit(batch).Status);
            foreach (RowSnapshot row in rig.Store.Read(Items()).Snapshot.Rows.Where(r => isInNewRow || r["No"] != N(3)).ToList()) rig.Store.SetCell("items", row.SheetRow, "Length", N(row.SheetRow));
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("Name").Set("items", one, "Name", T("mine"))).Status);
            Assert.Equal(new[] { N(1) }, rig.Store.Read(Items()).Snapshot.Rows.Where(r => r["Name"] == T("mine")).Select(r => r["No"]));
        }

        // Nobody numbered anything again: a note beside each row is no sign of it, and the edit is written.
        [Fact]
        public void Notes_that_came_beside_the_rows_are_no_new_numbers()
        {
            var rig = new Rig(new[] { "No", "Name" }, new[] { N(1), T("x") }, new[] { N(2), T("x") });
            RowRef one = rig.At(HeaderRow + 1), two = rig.At(HeaderRow + 2);
            rig.Script.ReadsRefusedAfterWrite = 1;
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("L").Set("items", one, "Length", N(10))).Status);
            rig.Store.Remove("items");
            rig.Store.Add("items", "Demo_Items", HeaderRow, new[] { "No", "Name", "Length", "Mine" }, new[] { new[] { N(1), T("x"), N(10), T("a") }, new[] { N(2), T("x"), None, T("b") } });
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("L").Set("items", two, "Length", N(25))).Status);
        }

        /// <summary>
        /// A table that is filtered in Excel takes no row in its middle and none out. An edit that would change a cell first and then find that out goes in not at all
        /// (#2697), and what could be undone before it can be undone after it. A row at the end goes in, with its cells.
        /// </summary>
        [Theory]
        [InlineData("a row above the end", false)]
        [InlineData("a row out", false)]
        [InlineData("a row at the end", true)]
        public void An_edit_with_rows_that_a_filtered_table_does_not_take_changes_nothing(string what, bool goesIn)
        {
            var rig = new Rig(Row(1, "a", 5), Row(2, "b", 6), Row(3, "c", 7));
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("Before").Set("items", Named(rig, "a"), "Length", N(9))).Status);
            rig.Script.IsFiltered = true;
            rig.Script.Writes = 0;
            EditBatch edit = new EditBatch("Both").Set("items", Named(rig, "b"), "Length", N(8));
            if (what == "a row out") edit.DeleteRow("items", Named(rig, "c"));
            else edit.InsertRow("items", goesIn ? 3 : 1, new Dictionary<string, CellValue> { ["No"] = N(4), ["Name"] = T("d"), ["Length"] = N(1) });

            EditTicket ticket = rig.Service.Submit(edit);

            Assert.Equal(goesIn, rig.Script.AskedAtEnd.Last());
            Assert.Equal(goesIn ? EditStatus.Written : EditStatus.Refused, ticket.Status);
            string lengths = string.Join(" ", rig.Store.Read(Items()).Snapshot.Rows.Select(r => r["Name"] + "=" + r["Length"]));
            Assert.Equal(goesIn ? "a=9 b=8 c=7 d=1" : "a=9 b=6 c=7", lengths);
            if (goesIn) return;
            Assert.Equal((0, "Filtered as asked.", false), (rig.Script.Writes, ticket.Detail, ticket.PartlyWritten));
            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);
            Assert.Equal("a=5 b=6 c=7", string.Join(" ", rig.Store.Read(Items()).Snapshot.Rows.Select(r => r["Name"] + "=" + r["Length"])));
        }

        /// <summary>An edit of one call is refused whole by the store itself, so nothing is asked before it: a no there could stop what Excel would take.</summary>
        [Theory]
        [InlineData("a row out", 0)]
        [InlineData("a row above the end", 0)]
        [InlineData("rows in two places", 1)]
        [InlineData("a row out and one in", 1)]
        public void Only_an_edit_of_several_calls_is_asked_about_before(string what, int asked)
        {
            var rig = new Rig(Row(1, "a", 5), Row(2, "b", 6), Row(3, "c", 7));
            rig.Script.IsFiltered = true;
            Dictionary<string, CellValue> Of(int no) => new Dictionary<string, CellValue> { ["No"] = N(no), ["Name"] = T("n" + no), ["Length"] = N(1) };
            var edit = new EditBatch("Rows");
            if (what.StartsWith("a row out", StringComparison.Ordinal)) edit.DeleteRow("items", Named(rig, "b"));
            if (what != "a row out") edit.InsertRow("items", 1, Of(4));
            if (what == "rows in two places") edit.InsertRow("items", 3, Of(5));

            EditTicket ticket = rig.Service.Submit(edit);

            Assert.Equal((asked, asked == 0 ? EditStatus.Written : EditStatus.Refused, false), (rig.Script.AskedAtEnd.Count, ticket.Status, ticket.PartlyWritten));
        }

        /// <summary>
        /// A redo puts its row in before its cells. Were the cells refused then, a filtered table would not let the row out again. So under a filter none of it begins,
        /// and the redo is there still once the filter is gone (#2697).
        /// </summary>
        [Fact]
        public void A_redo_with_a_row_at_the_end_of_a_filtered_table_begins_nothing_and_is_there_later()
        {
            var rig = new Rig(Row(1, "a", 5), Row(2, "b", 6));
            string Lengths() => string.Join(" ", rig.Store.Read(Items()).Snapshot.Rows.Select(r => r["Name"] + "=" + r["Length"]));
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("Paste").Set("items", Named(rig, "b"), "Length", N(8))
                .InsertRow("items", 2, new Dictionary<string, CellValue> { ["No"] = N(3), ["Name"] = T("c"), ["Length"] = N(1) })).Status);
            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);
            rig.Script.IsFiltered = true;

            EditTicket refused = rig.Service.StepAtOnce(undo: false);

            Assert.Equal((EditStatus.Refused, false, "a=5 b=6"), (refused.Status, refused.PartlyWritten, Lengths()));
            rig.Script.IsFiltered = false;
            Assert.Equal((EditStatus.Written, "a=5 b=8 c=1"), (rig.Service.StepAtOnce(undo: false).Status, Lengths()));
        }

        [Theory]
        [InlineData(WriteOutcome.NoColumn)]
        [InlineData(WriteOutcome.RowsHidden)]
        public void A_column_that_could_not_be_added_and_rows_that_are_hidden_refuse_the_edit_with_its_reason_and_hold_nothing_back(WriteOutcome outcome)
        {
            var rig = new Rig(new[] { "No", "Name" }, new[] { N(1), T("a") });
            rig.Store.FailNext(outcome);
            EditTicket ticket = rig.Service.Submit(new EditBatch("L").Set("items", Named(rig, "a"), "Length", N(25)));
            Assert.Equal((EditStatus.Refused, EditRefusal.Missing), (ticket.Status, ticket.Refusal));
            Assert.NotNull(ticket.Detail);
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("N").Set("items", Named(rig, "a"), "Name", T("a2"))).Status);
        }

        // As above, and before the next read the user put a row above it in Excel and numbered them all again: 2 is another row's number by now, whether or not
        // the write brought a column.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void An_edit_after_a_write_that_brought_a_column_does_not_reach_the_row_that_has_its_number_now(bool hadColumn)
        {
            var rig = hadColumn ? new Rig(Row(1, "a", 5), Row(2, "b", 6), Row(3, "c", 7)) : new Rig(new[] { "No", "Name" }, new[] { N(1), T("a") }, new[] { N(2), T("b") }, new[] { N(3), T("c") });
            RowRef a = Named(rig, "a"), b = Named(rig, "b");
            rig.Script.ReadsRefusedAfterWrite = 1;
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("L").Set("items", a, "Length", N(25))).Status);
            CellValue Was(double length) => hadColumn ? N(length) : None;
            rig.Store.Remove("items");
            rig.Store.Add("items", "Demo_Items", HeaderRow, new[] { "No", "Name", "Length" }, new[] { new[] { N(1), T("new"), None }, new[] { N(2), T("a"), N(25) }, new[] { N(3), T("b"), Was(6) }, new[] { N(4), T("c"), Was(7) } });

            Assert.Equal(EditStatus.Refused, rig.Service.Submit(new EditBatch("N").Set("items", b, "Name", T("b2"))).Status);
            Assert.Equal("new a b c", string.Join(" ", rig.Store.Read(Items()).Snapshot.Rows.Select(r => r["Name"])));
        }

        [Fact]
        public void Of_two_rows_that_hold_the_same_the_one_edited_is_followed()
        {
            var rig = new Rig(Row(9, "z", 90), Of(None, "a", None), Of(None, "a", None));
            int second = rig.Table.Rows.Last().SheetRow;
            rig.Store.FailNext(WriteOutcome.Busy);
            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(second), "Length", N(25)));
            InsertAbove(rig, None);
            rig.Service.Reload();
            rig.Service.RetryPending();

            Assert.Equal(new[] { N(90), None, None, N(25) }, rig.Store.Read(Items()).Snapshot.Rows.Select(r => r["Length"]));
        }

        [Theory]
        [InlineData(true, false)]
        [InlineData(false, false)]
        [InlineData(true, true)]
        [InlineData(false, true)]
        public void A_waiting_edit_of_a_row_whose_name_another_row_took_meanwhile_follows_its_own_contents(bool signal, bool delete)
        {
            var rig = new Rig(Row(9, "z", 90), Of(N(5), "b", None), Of(N(6), "c", None));
            RowRef b = Named(rig, "b");
            if (delete) rig.Script.DeletesBusy = 1; else rig.Store.FailNext(WriteOutcome.Busy);
            Assert.Equal(EditStatus.Waiting, rig.Service.Submit(delete ? new EditBatch("D").DeleteRow("items", b) : new EditBatch("L").Set("items", b, "Length", N(25))).Status);
            InsertAbove(rig, N(5));
            if (signal) rig.Service.MarkChanged(ChangeOrigin.Manual, "items");
            rig.Service.RetryPending();
            string after = Lengths(rig);
            Assert.Equal(delete ? "z:90 new: c:" : "z:90 new: b:25 c:", after);
        }

        [Fact]
        public void A_set_is_written_at_once_and_shown()
        {
            Rig rig = Three();
            long before = rig.Service.Current.Version;

            EditTicket ticket = rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "length", N(25)));

            Assert.Equal(EditStatus.Written, ticket.Status);
            Assert.Equal(N(25), rig.Cell(5, "Length"));
            Assert.Equal(N(25), rig.Table.Rows.Single(r => r.SheetRow == 5)["Length"]);
            Assert.True(rig.Service.Current.Version > before);
            ModelChange change = Assert.Single(rig.Changes);
            Assert.Equal(ChangeOrigin.Window, change.Origin);
            Assert.Equal(new[] { "items" }, change.Tables);
            Assert.Empty(change.Rekeyed);
        }

        [Fact]
        public void A_read_only_workbook_refuses_every_batch_and_writes_nothing()
        {
            Rig rig = Three();
            rig.Service.ReadOnly = true;

            EditTicket ticket = rig.Service.Submit(new EditBatch("x").Set("items", rig.At(4), "Length", N(1)));

            Assert.Equal(EditStatus.Refused, ticket.Status);
            Assert.Equal(EditRefusal.ReadOnly, ticket.Refusal);
            Assert.Equal(0, rig.Store.Calls);
            Assert.Empty(rig.Service.Pending);
        }

        [Fact]
        public void A_value_that_breaks_its_rule_is_refused_with_the_read_paths_problem()
        {
            Rig rig = Three();

            EditTicket ticket = rig.Service.Submit(new EditBatch("x").Set("items", rig.At(4), "Length", T("long")));

            Assert.Equal(EditRefusal.InvalidValue, ticket.Refusal);
            TableProblem problem = Assert.Single(ticket.Problems);
            Assert.Equal(TableRuleIds.WrongType, problem.RuleId);
            Assert.Equal(4, problem.SheetRow);
            Assert.Equal(0, rig.Store.Calls);
        }

        [Fact]
        public void Blanking_a_key_or_a_required_value_is_refused()
        {
            Rig rig = Three();

            Assert.Equal(EditRefusal.InvalidValue, rig.Service.Submit(new EditBatch("x").Set("items", rig.At(4), "No", CellValue.Empty)).Refusal);
            Assert.Equal(EditRefusal.InvalidValue, rig.Service.Submit(new EditBatch("x").Set("items", rig.At(4), "Name", T(" "))).Refusal);
            Assert.Equal(0, rig.Store.Calls);
        }

        [Fact]
        public void An_inserted_row_may_start_blank_but_not_wrong()
        {
            Rig rig = Three();

            EditTicket blank = rig.Service.Submit(new EditBatch("New").InsertRow("items", 3, new Dictionary<string, CellValue>()));
            EditTicket wrong = rig.Service.Submit(new EditBatch("New").InsertRow("items", 0,
                new Dictionary<string, CellValue> { { "No", T("seven") } }));

            Assert.Equal(EditStatus.Written, blank.Status);
            Assert.Equal(4, rig.Table.BodyRowCount);
            Assert.Equal(EditRefusal.InvalidValue, wrong.Refusal);
        }

        [Fact]
        public void One_batch_may_renumber_keys_and_names_every_rekey()
        {
            Rig rig = Three();

            // Insert a new 2 before the old 2, which becomes 3, and 3 becomes 4 (#137 lane call 1).
            EditTicket ticket = rig.Service.Submit(new EditBatch("Insert zone")
                .Set("items", rig.At(5), "No", N(3))
                .Set("items", rig.At(6), "No", N(4))
                .InsertRow("items", 1, new Dictionary<string, CellValue> { { "No", N(2) }, { "Name", T("new") } }));

            Assert.Equal(EditStatus.Written, ticket.Status);
            Assert.Equal(new[] { "1", "2", "3", "4" }, rig.Table.Rows.Select(r => r.Key));
            Assert.Equal("new", rig.Table.Rows[1]["Name"].Text);
            ModelChange change = Assert.Single(rig.Changes);
            Assert.Equal(new[] { ("2", "3", 6), ("3", "4", 7) },
                         change.Rekeyed.Select(k => (k.OldKey, k.NewKey, k.SheetRow)).OrderBy(k => k.Item1));
        }

        [Fact]
        public void A_key_another_row_would_hold_after_the_batch_is_refused()
        {
            Rig rig = Three();

            EditTicket set = rig.Service.Submit(new EditBatch("x").Set("items", rig.At(4), "No", N(2)));
            EditTicket insert = rig.Service.Submit(new EditBatch("x").InsertRow("items", 0,
                new Dictionary<string, CellValue> { { "No", N(3) } }));
            EditTicket freed = rig.Service.Submit(new EditBatch("x").DeleteRow("items", rig.At(5)).Set("items", rig.At(4), "No", N(2)));

            Assert.Equal(EditRefusal.DuplicateKey, set.Refusal);
            Assert.Equal(TableRuleIds.DuplicateKey, Assert.Single(set.Problems).RuleId);
            Assert.Equal(EditRefusal.DuplicateKey, insert.Refusal);
            Assert.Equal(EditStatus.Written, freed.Status);
            Assert.Equal(new[] { "2", "3" }, rig.Table.Rows.Select(r => r.Key));
        }

        [Fact]
        public void Rows_sharing_a_key_are_told_apart_by_sheet_row()
        {
            Rig rig = new Rig(Row(1, "a", 10), Row(1, "b", 20), Row(2, "c", 30));

            EditTicket ticket = rig.Service.Submit(new EditBatch("Fix").Set("items", new RowRef("1", 5), "No", N(9)));

            Assert.Equal(EditStatus.Written, ticket.Status);
            Assert.Equal(N(1), rig.Cell(4, "No"));
            Assert.Equal(N(9), rig.Cell(5, "No"));
        }

        [Fact]
        public void A_busy_Excel_makes_the_batch_wait_until_retried()
        {
            Rig rig = Three();
            rig.Store.FailNext(WriteOutcome.Busy);

            EditTicket ticket = rig.Service.Submit(new EditBatch("x").Set("items", rig.At(4), "Length", N(11)));

            Assert.Equal(EditStatus.Waiting, ticket.Status);
            Assert.Equal(WaitReason.Busy, ticket.WaitingFor);
            PendingEdit pending = Assert.Single(rig.Service.Pending);
            Assert.Equal(N(11), Assert.Single(pending.Sets).Value);
            Assert.Equal(N(10), rig.Cell(4, "Length"));
            Assert.Empty(rig.Changes);

            Assert.Equal(0, rig.Service.RetryPending());

            Assert.Equal(N(11), rig.Cell(4, "Length"));
            Assert.Equal(EditStatus.Written, Assert.Single(rig.Ended).Status);
            Assert.Empty(rig.Service.Pending);
        }

        [Fact]
        public void A_locked_cell_waits_as_locked()
        {
            Rig rig = Three();
            rig.Store.FailNext(WriteOutcome.Locked);

            EditTicket ticket = rig.Service.Submit(new EditBatch("x").Set("items", rig.At(4), "Length", N(11)));

            Assert.Equal(WaitReason.Locked, ticket.WaitingFor);
            Assert.Equal(WaitReason.Locked, Assert.Single(rig.Service.Pending).WaitingFor);
        }

        [Fact]
        public void A_later_batch_waits_behind_an_earlier_one_and_both_keep_their_order()
        {
            Rig rig = Three();
            rig.Store.FailNext(WriteOutcome.Busy, 2);

            EditTicket first = rig.Service.Submit(new EditBatch("1").Set("items", rig.At(4), "Length", N(11)));
            EditTicket second = rig.Service.Submit(new EditBatch("2").Set("items", rig.At(5), "Length", N(22)));

            Assert.Equal(WaitReason.Busy, first.WaitingFor);
            Assert.Equal(WaitReason.Queued, second.WaitingFor);
            Assert.Equal(new[] { WaitReason.Busy, WaitReason.Queued }, rig.Service.Pending.Select(p => p.WaitingFor));

            Assert.Equal(0, rig.Service.RetryPending());
            Assert.Equal(new[] { "1", "2" }, rig.Ended.Select(t => t.Batch.Description));
            Assert.Equal(N(22), rig.Cell(5, "Length"));
        }

        [Fact]
        public void The_next_submit_tries_the_waiting_batch_first()
        {
            Rig rig = Three();
            rig.Store.FailNext(WriteOutcome.Busy);
            rig.Service.Submit(new EditBatch("1").Set("items", rig.At(4), "Length", N(11)));

            EditTicket second = rig.Service.Submit(new EditBatch("2").Set("items", rig.At(5), "Length", N(22)));

            Assert.Equal(EditStatus.Written, second.Status);
            Assert.Equal("1", Assert.Single(rig.Ended).Batch.Description);
            Assert.Equal(N(11), rig.Cell(4, "Length"));
        }

        [Fact]
        public void A_newer_set_of_a_waiting_cell_replaces_it()
        {
            Rig rig = Three();
            rig.Store.FailNext(WriteOutcome.Busy, 2);
            rig.Service.Submit(new EditBatch("1").Set("items", rig.At(4), "Length", N(11)));

            EditTicket second = rig.Service.Submit(new EditBatch("2").Set("items", rig.At(4), "Length", N(12)));

            Assert.Equal(WaitReason.Busy, second.WaitingFor);
            Assert.Equal("2", Assert.Single(rig.Service.Pending).Batch.Description);
            rig.Service.RetryPending();
            Assert.Equal(N(12), rig.Cell(4, "Length"));
        }

        [Fact]
        public void A_waiting_batch_follows_a_key_an_earlier_batch_changed()
        {
            Rig rig = Three();
            rig.Store.FailNext(WriteOutcome.Busy, 2);
            RowRef two = rig.At(5);
            rig.Service.Submit(new EditBatch("Renumber").Set("items", rig.At(6), "No", N(4)).Set("items", two, "No", N(3)));

            rig.Service.Submit(new EditBatch("Length").Set("items", two, "Length", N(99)));
            Assert.Equal(0, rig.Service.RetryPending());

            Assert.Equal(N(3), rig.Cell(5, "No"));
            Assert.Equal(N(99), rig.Cell(5, "Length"));
            Assert.All(rig.Ended, t => Assert.Equal(EditStatus.Written, t.Status));
        }

        [Fact]
        public void A_cell_changed_by_hand_is_never_overwritten()
        {
            Rig rig = Three();
            RowRef row = rig.At(4);
            rig.Store.SetCell("items", 4, "Length", N(15));

            EditTicket ticket = rig.Service.Submit(new EditBatch("x").Set("items", row, "Length", N(11)));

            Assert.Equal(EditRefusal.Conflict, ticket.Refusal);
            Assert.False(ticket.PartlyWritten);
            Assert.Equal(N(15), rig.Cell(4, "Length"));
            Assert.Equal(N(15), rig.Table.Rows.Single(r => r.SheetRow == 4)["Length"]);
            Assert.Equal(ChangeOrigin.Reload, Assert.Single(rig.Changes).Origin);
        }

        [Fact]
        public void A_sorted_row_is_found_by_its_key_and_written_once_read_again()
        {
            Rig rig = Three();
            RowRef one = rig.At(4);
            rig.Store.MoveRow("items", 4, 6);

            EditTicket ticket = rig.Service.Submit(new EditBatch("x").Set("items", one, "Length", N(11)));

            Assert.Equal(EditStatus.Written, ticket.Status);
            Assert.Equal(N(11), rig.Cell(6, "Length"));
            Assert.Equal(N(20), rig.Cell(4, "Length"));
        }

        [Fact]
        public void A_table_gone_or_a_failure_refuses_the_batch()
        {
            Rig rig = Three();
            rig.Store.FailNext(WriteOutcome.Failed);
            EditTicket failed = rig.Service.Submit(new EditBatch("x").Set("items", rig.At(4), "Length", N(11)));
            rig.Store.Remove("items");
            EditTicket missing = rig.Service.Submit(new EditBatch("x").Set("items", rig.At(4), "Length", N(11)));

            Assert.Equal(EditRefusal.Failed, failed.Refusal);
            Assert.Equal(EditRefusal.Missing, missing.Refusal);
            Assert.False(rig.Service.Current.Tables.ContainsKey("items"));
            Assert.Empty(rig.Service.Pending);
        }

        [Fact]
        public void A_batch_refused_after_one_table_was_written_says_so()
        {
            Rig rig = Three();
            RowRef part = new RowRef("P1", 2);
            rig.Store.Remove("parts");

            EditTicket ticket = rig.Service.Submit(new EditBatch("x").Set("items", rig.At(4), "Length", N(11)).Set("parts", part, "Part", T("P2")));

            Assert.Equal(EditRefusal.Missing, ticket.Refusal);
            Assert.True(ticket.PartlyWritten);
            Assert.Equal(N(11), rig.Cell(4, "Length"));
        }

        [Fact]
        public void Inserts_count_positions_before_the_batchs_deletes()
        {
            Rig rig = Three();

            EditTicket ticket = rig.Service.Submit(new EditBatch("x")
                .DeleteRow("items", rig.At(4))
                .InsertRow("items", 2, new Dictionary<string, CellValue> { { "No", N(7) } })
                .InsertRow("items", 3, new Dictionary<string, CellValue> { { "No", N(8) } })
                .InsertRow("items", 0, new Dictionary<string, CellValue> { { "No", N(6) } }));

            Assert.Equal(EditStatus.Written, ticket.Status);
            Assert.Equal(new[] { "6", "2", "7", "3", "8" }, rig.Table.Rows.Select(r => r.Key));
        }

        [Fact]
        public void A_position_past_the_body_is_a_conflict()
        {
            Rig rig = Three();

            EditTicket ticket = rig.Service.Submit(new EditBatch("x").InsertRow("items", 4, new Dictionary<string, CellValue>()));

            Assert.Equal(EditRefusal.Conflict, ticket.Refusal);
            Assert.Equal(0, rig.Store.Calls);
        }

        [Fact]
        public void A_handler_may_submit_again()
        {
            Rig rig = Three();
            EditTicket inner = null;
            bool entered = false;
            rig.Service.ModelChanged += (s, e) =>
            {
                if (entered) return;
                entered = true;
                inner = rig.Service.Submit(new EditBatch("inner").Set("items", rig.At(5), "Length", N(21)));
            };

            rig.Service.Submit(new EditBatch("outer").Set("items", rig.At(4), "Length", N(11)));

            Assert.Equal(EditStatus.Written, inner.Status);
            Assert.Equal(N(21), rig.Cell(5, "Length"));
        }

        [Fact]
        public void Unknown_names_are_the_modules_mistake()
        {
            Rig rig = Three();

            Assert.Throws<ArgumentException>(() => rig.Service.Submit(new EditBatch("x").Set("nope", rig.At(4), "Length", N(1))));
            Assert.Throws<ArgumentException>(() => rig.Service.Submit(new EditBatch("x").Set("items", rig.At(4), "Width", N(1))));
            Assert.Throws<ArgumentException>(() => rig.Service.Submit(new EditBatch("x").InsertRow("items", 0,
                new Dictionary<string, CellValue> { { "Width", N(1) } })));
        }

        [Fact]
        public void Discarded_and_read_only_waiting_batches_end()
        {
            Rig rig = Three();
            rig.Store.FailNext(WriteOutcome.Busy, 3);
            rig.Service.Submit(new EditBatch("1").Set("items", rig.At(4), "Length", N(11)));
            rig.Service.DiscardPending();
            Assert.Empty(rig.Service.Pending);

            rig.Service.Submit(new EditBatch("2").Set("items", rig.At(4), "Length", N(12)));
            rig.Service.ReadOnly = true;
            Assert.Equal(0, rig.Service.RetryPending());
            Assert.Equal(EditRefusal.ReadOnly, Assert.Single(rig.Ended).Refusal);
            Assert.Equal(N(10), rig.Cell(4, "Length"));
        }

        [Fact]
        public void A_batch_merges_two_sets_of_one_cell_and_refuses_a_set_on_a_deleted_row()
        {
            var row = new RowRef("1", 4);
            EditBatch batch = new EditBatch("x").Set("items", row, "Length", N(1)).Set("items", row, " length ", N(2));

            Assert.Equal(N(2), Assert.Single(batch.Sets).Value);
            Assert.Throws<InvalidOperationException>(() => batch.DeleteRow("items", row));
            Assert.Throws<InvalidOperationException>(() => new EditBatch("y").DeleteRow("items", row).Set("items", row, "Length", N(1)));
        }

        // Gate #555: a waiting batch follows the rows an earlier batch deleted or inserted (R2 must fix M1, should fix S1).

        private static CellValue[] Keyless(string name, double length) => new[] { CellValue.Empty, T(name), N(length) };

        private static CellValue Stored(Rig rig, string name, string header) =>
            rig.Store.Read(Items()).Snapshot.Rows.Single(r => r["Name"] == T(name))[header];

        private static IReadOnlyDictionary<string, CellValue> Values(double no, string name) =>
            new Dictionary<string, CellValue> { { "No", N(no) }, { "Name", T(name) } };

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_waiting_set_follows_its_row_after_an_earlier_delete_above_it(bool repeatedKey)
        {
            Rig rig = repeatedKey ? new Rig(Row(1, "a", 10), Row(2, "b", 20), Row(2, "c", 20))
                                  : new Rig(Row(1, "a", 10), Keyless("b", 20), Keyless("c", 20));
            rig.Store.FailNext(WriteOutcome.Busy);
            rig.Service.Submit(new EditBatch("delete a").DeleteRow("items", rig.At(4)));
            rig.Service.Submit(new EditBatch("b").Set("items", rig.At(5), "Length", N(25)));

            rig.Service.RetryPending();

            Assert.Equal(N(25), Stored(rig, "b", "Length"));
            Assert.Equal(N(20), Stored(rig, "c", "Length"));
            Assert.All(rig.Ended, t => Assert.Equal(EditStatus.Written, t.Status));
        }

        [Fact]
        public void A_waiting_set_follows_its_row_after_an_earlier_insert_above_it()
        {
            Rig rig = new Rig(Row(1, "a", 10), Keyless("b", 20), Keyless("c", 20));
            rig.Store.FailNext(WriteOutcome.Busy);
            rig.Service.Submit(new EditBatch("new").InsertRow("items", 0, Values(9, "z")));
            rig.Service.Submit(new EditBatch("b").Set("items", rig.At(5), "Length", N(25)));

            rig.Service.RetryPending();

            Assert.Equal(N(25), Stored(rig, "b", "Length"));
            Assert.Equal(N(20), Stored(rig, "c", "Length"));
        }

        [Fact]
        public void A_waiting_set_on_a_row_an_earlier_batch_deleted_is_a_conflict()
        {
            Rig rig = new Rig(Row(1, "a", 10), Keyless("b", 20), Keyless("c", 20));
            rig.Store.FailNext(WriteOutcome.Busy);
            rig.Service.Submit(new EditBatch("delete b").DeleteRow("items", rig.At(5)));
            EditTicket ticket = rig.Service.Submit(new EditBatch("b").Set("items", rig.At(5), "Length", N(25)));

            Assert.Equal(EditRefusal.Conflict, ticket.Refusal);
            Assert.Equal(N(20), Stored(rig, "c", "Length"));
        }

        [Fact]
        public void A_waiting_insert_follows_an_earlier_delete_and_insert()
        {
            Rig rig = Three();
            rig.Store.FailNext(WriteOutcome.Busy, 2);
            rig.Service.Submit(new EditBatch("delete a").DeleteRow("items", rig.At(4)));
            rig.Service.Submit(new EditBatch("before c").InsertRow("items", 2, Values(7, "y")));

            // Planned on 1, 2, 3 while the delete waits: an append at 3, which the delete would leave past the end.
            EditTicket append = rig.Service.Submit(new EditBatch("append").InsertRow("items", 3, Values(9, "z")));

            Assert.Equal(EditStatus.Written, append.Status);
            Assert.All(rig.Ended, t => Assert.Equal(EditStatus.Written, t.Status));
            Assert.Equal(new[] { "2", "7", "3", "9" }, rig.Table.Rows.Select(r => r.Key));
        }

        [Fact]
        public void A_waiting_append_after_an_earlier_append_goes_below_it()
        {
            Rig rig = Three();
            rig.Store.FailNext(WriteOutcome.Busy);
            rig.Service.Submit(new EditBatch("first").InsertRow("items", 3, Values(8, "y")));
            rig.Service.Submit(new EditBatch("second").InsertRow("items", 3, Values(9, "z")));

            rig.Service.RetryPending();

            Assert.Equal(new[] { "1", "2", "3", "8", "9" }, rig.Table.Rows.Select(r => r.Key));
        }

        [Fact]
        public void A_sort_keeps_an_inserts_slot_as_the_batch_saw_it()
        {
            Rig rig = Three();
            RowRef one = rig.At(4);
            rig.Store.MoveRow("items", 4, 6);

            // The batch saw 1, 2, 3, deleted 1 and put 7 in slot 2: the second of what it left, wherever a sort put 1.
            EditTicket ticket = rig.Service.Submit(new EditBatch("x").DeleteRow("items", one).InsertRow("items", 2, Values(7, "y")));

            Assert.Equal(EditStatus.Written, ticket.Status);
            Assert.Equal(new[] { "2", "7", "3" }, rig.Table.Rows.Select(r => r.Key));
        }

        // Gate #555, R1.

        [Fact]
        public void A_written_key_whose_read_back_is_refused_is_published_as_the_windows_change_once_read()
        {
            Rig rig = Three();
            rig.Script.ReadsRefusedAfterWrite = 1;

            EditTicket ticket = rig.Service.Submit(new EditBatch("renumber").Set("items", rig.At(5), "No", N(9)));

            Assert.Equal(EditStatus.Written, ticket.Status);
            Assert.Empty(rig.Changes);
            rig.Service.RetryPending();
            ModelChange change = Assert.Single(rig.Changes);
            Assert.Equal(ChangeOrigin.Window, change.Origin);
            Assert.Equal(("2", "9", 5), change.Rekeyed.Select(k => (k.OldKey, k.NewKey, k.SheetRow)).Single());
            Assert.Equal("9", rig.At(5).Key);
        }

        [Fact]
        public void A_waiting_batch_waits_while_an_earlier_write_cannot_be_read_back()
        {
            Rig rig = new Rig(Row(1, "a", 10), Keyless("b", 20), Keyless("c", 20));
            rig.Store.FailNext(WriteOutcome.Busy);
            rig.Service.Submit(new EditBatch("delete a").DeleteRow("items", rig.At(4)));
            rig.Script.ReadsRefusedAfterWrite = 2;

            // The delete is written, its read back is refused, and so is the read before the set.
            EditTicket ticket = rig.Service.Submit(new EditBatch("b").Set("items", rig.At(5), "Length", N(25)));

            Assert.Equal(WaitReason.Busy, ticket.WaitingFor);
            Assert.Equal(0, rig.Service.RetryPending());
            Assert.Equal(N(25), Stored(rig, "b", "Length"));
            Assert.Equal(N(20), Stored(rig, "c", "Length"));
        }

        [Fact]
        public void A_sorted_row_whose_read_again_is_busy_waits()
        {
            Rig rig = Three();
            rig.Store.FailNext(WriteOutcome.Moved);
            rig.Script.ReadsRefused = 1;

            EditTicket ticket = rig.Service.Submit(new EditBatch("x").Set("items", rig.At(4), "Length", N(11)));

            Assert.Equal(EditStatus.Waiting, ticket.Status);
            Assert.Equal(WaitReason.Busy, ticket.WaitingFor);
            Assert.True(rig.Service.Current.Tables.ContainsKey("items"));
            Assert.Equal(0, rig.Service.RetryPending());
            Assert.Equal(N(11), rig.Cell(4, "Length"));
        }

        [Fact]
        public void A_batch_whose_store_threw_is_dropped_and_never_written_later()
        {
            Rig rig = Three();
            rig.Script.ThrowNext = true;

            Assert.Throws<InvalidOperationException>(() =>
                rig.Service.Submit(new EditBatch("thrown").Set("items", rig.At(4), "Length", N(11))));
            Assert.Empty(rig.Service.Pending);
            Assert.Empty(rig.Ended);
            rig.Service.Submit(new EditBatch("other").Set("items", rig.At(6), "Length", N(33)));

            Assert.Equal(N(10), rig.Cell(4, "Length"));
            Assert.Equal(N(33), rig.Cell(6, "Length"));
        }

        [Fact]
        public void An_edits_duplicate_key_reads_as_the_read_paths_finding()
        {
            Rig rig = Three();

            EditTicket set = rig.Service.Submit(new EditBatch("dup").Set("items", rig.At(5), "No", N(1)));
            EditTicket insert = rig.Service.Submit(new EditBatch("dup").InsertRow("items", 0, Values(3, "z")));
            rig.Store.SetCell("items", 5, "No", N(1));
            TableProblem read = rig.Store.Read(Items()).Snapshot.Problems.Single(p => p.Kind == TableProblemKind.DuplicateKey && p.SheetRow == 5);

            Assert.Equal(read.Message, Assert.Single(set.Problems).Message);
            Assert.Equal("The key '3' is also on row 6.", Assert.Single(insert.Problems).Message);
        }

        // Gate #555, R2 S2: a paste of many cells stays linear.

        [Fact]
        public void A_paste_of_twenty_thousand_cells_is_built_and_submitted_quickly()
        {
            string[] headers = Enumerable.Range(0, 21).Select(i => i == 0 ? "No" : "C" + i).ToArray();
            var schema = new TableSchema("big", "Demo_Big", new[] { "No" },
                headers.Select(h => new ColumnSpec(h, ColumnType.Number, required: false)).ToArray(), new TableSheetLayout("Big"));
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add("big", "Demo_Big", 1, headers, Enumerable.Range(1, 1000).Select(r => headers.Select((h, c) => N(c == 0 ? r : c)).ToArray()).ToArray());
            var service = new EditService(new[] { schema }, store, TextHasher.Instance);
            service.Reload();

            var watch = System.Diagnostics.Stopwatch.StartNew();
            var batch = new EditBatch("paste");
            foreach (RowSnapshot row in service.Current.Tables["big"].Rows)
            {
                for (int c = 1; c < headers.Length; c++) batch.Set("big", new RowRef(row.Key, row.SheetRow), headers[c], N(-c));
            }
            EditTicket ticket = service.Submit(batch);
            watch.Stop();

            Assert.Equal(EditStatus.Written, ticket.Status);
            Assert.Equal(20000, batch.Sets.Count);
            Assert.True(watch.ElapsedMilliseconds < 3000, "20,000 cells took " + watch.ElapsedMilliseconds + " ms.");
        }

        // Gate #555, R3: assertions the mutants showed missing.

        [Fact]
        public void A_read_only_workbook_answers_read_only_before_the_value_rules_and_for_an_empty_batch()
        {
            Rig rig = Three();
            rig.Service.ReadOnly = true;

            Assert.Equal(EditRefusal.ReadOnly, rig.Service.Submit(new EditBatch("x").Set("items", rig.At(4), "Length", T("long"))).Refusal);
            Assert.Equal(EditRefusal.ReadOnly, rig.Service.Submit(new EditBatch("empty")).Refusal);
        }

        [Fact]
        public void An_inserted_rows_blank_values_pass_and_new_rows_without_a_key_are_no_duplicates()
        {
            Rig rig = Three();
            var blanks = new Dictionary<string, CellValue> { { "No", CellValue.Empty }, { "Name", CellValue.Empty } };

            EditTicket ticket = rig.Service.Submit(new EditBatch("two new").InsertRow("items", 3, blanks).InsertRow("items", 3, blanks));
            EditTicket third = rig.Service.Submit(new EditBatch("third").InsertRow("items", 0, blanks));

            Assert.Equal(EditStatus.Written, ticket.Status);
            Assert.Equal(EditStatus.Written, third.Status);
            Assert.Equal(6, rig.Table.BodyRowCount);
        }

        [Fact]
        public void A_duplicate_key_is_refused_at_once_while_another_batch_waits()
        {
            Rig rig = Three();
            rig.Store.FailNext(WriteOutcome.Busy, 5);
            rig.Service.Submit(new EditBatch("1").Set("items", rig.At(6), "Length", N(31)));
            int calls = rig.Store.Calls;

            EditTicket ticket = rig.Service.Submit(new EditBatch("dup").Set("items", rig.At(4), "No", N(2)));

            Assert.Equal(EditRefusal.DuplicateKey, ticket.Refusal);
            Assert.Equal(calls, rig.Store.Calls);
            Assert.Single(rig.Service.Pending);
        }

        [Fact]
        public void A_row_moved_twice_is_tried_once_more_only()
        {
            Rig rig = Three();
            rig.Store.FailNext(WriteOutcome.Moved, 2);

            EditTicket ticket = rig.Service.Submit(new EditBatch("x").Set("items", rig.At(4), "Length", N(11)));

            Assert.Equal(EditRefusal.Conflict, ticket.Refusal);
            Assert.Equal(2, rig.Store.Calls);
            Assert.Equal(N(10), rig.Cell(4, "Length"));
        }

        [Fact]
        public void A_batch_refused_after_its_deletes_were_written_says_so()
        {
            Rig rig = Three();
            rig.Store.Remove("parts");

            // The deletes in items run before the insert into parts.
            EditTicket ticket = rig.Service.Submit(new EditBatch("x").DeleteRow("items", rig.At(4))
                .InsertRow("parts", 0, new Dictionary<string, CellValue> { { "Part", T("P2") } }));

            Assert.Equal(EditRefusal.Missing, ticket.Refusal);
            Assert.True(ticket.PartlyWritten);
            Assert.Equal(2, rig.Store.Read(Items()).Snapshot.Rows.Count);
        }

        [Fact]
        public void A_handler_sees_the_new_tables()
        {
            Rig rig = Three();
            long before = rig.Service.Current.Version;
            long seenVersion = 0;
            CellValue seen = CellValue.Empty;
            rig.Service.ModelChanged += (s, e) =>
            {
                seenVersion = rig.Service.Current.Version;
                seen = rig.Table.Rows.Single(r => r.SheetRow == 4)["Length"];
            };

            rig.Service.Submit(new EditBatch("x").Set("items", rig.At(4), "Length", N(11)));

            Assert.True(seenVersion > before);
            Assert.Equal(N(11), seen);
        }

        [Fact]
        public void A_key_changed_by_hand_is_named_by_the_next_read()
        {
            Rig rig = Three();
            rig.Store.SetCell("items", 5, "No", N(9));

            rig.Service.Reload();

            ModelChange change = Assert.Single(rig.Changes);
            Assert.Equal(ChangeOrigin.Reload, change.Origin);
            Assert.Equal(("2", "9", 5), change.Rekeyed.Select(k => (k.OldKey, k.NewKey, k.SheetRow)).Single());
        }

        [Fact]
        public void A_moved_row_without_a_unique_key_takes_its_own_edit_never_another_row()
        {
            Rig keyless = new Rig(Row(1, "a", 10), Keyless("b", 20), Keyless("c", 30));
            RowRef b = keyless.At(5);
            keyless.Store.MoveRow("items", 5, 6);
            Rig repeated = new Rig(Row(1, "a", 10), Row(2, "b", 20), Row(2, "c", 20));
            RowRef b2 = repeated.At(5);
            repeated.Store.MoveRow("items", 5, 4);

            EditTicket one = keyless.Service.Submit(new EditBatch("x").Set("items", b, "Length", N(25)));
            EditTicket two = repeated.Service.Submit(new EditBatch("x").Set("items", b2, "Length", N(25)));

            // Refused before #1001; found by its contents since.
            Assert.Equal((EditStatus.Written, EditStatus.Written), (one.Status, two.Status));
            Assert.Equal(N(25), Stored(keyless, "b", "Length"));
            Assert.Equal(N(25), Stored(repeated, "b", "Length"));
            Assert.Equal(N(30), Stored(keyless, "c", "Length"));
            Assert.Equal(N(10), Stored(repeated, "a", "Length"));
            Assert.Equal(N(20), Stored(repeated, "c", "Length"));
        }

        // Gate #555, re-review (R1 S1, R1 S2, R2 N1, R3).

        [Fact]
        public void A_key_changed_by_hand_while_the_windows_write_is_unread_is_still_named()
        {
            Rig rig = Three();
            rig.Script.ReadsRefusedAfterWrite = 1;
            EditTicket ticket = rig.Service.Submit(new EditBatch("renumber").Set("items", rig.At(5), "No", N(9)));
            Assert.Equal(EditStatus.Written, ticket.Status);

            // While Excel was busy, the user renumbers row 6 by hand.
            rig.Store.SetCell("items", 6, "No", N(7));
            rig.Service.RetryPending();

            ModelChange change = Assert.Single(rig.Changes);
            Assert.Equal(ChangeOrigin.Window, change.Origin);
            Assert.Equal(new[] { ("2", "9", 5), ("3", "7", 6) },
                         change.Rekeyed.Select(k => (k.OldKey, k.NewKey, k.SheetRow)).OrderBy(k => k.Item3));
        }

        [Fact]
        public void The_windows_own_delete_and_insert_at_one_row_are_no_rekey_once_read()
        {
            Rig rig = Three();
            rig.Script.ReadsRefusedAfterWrite = 1;

            // Row 5 (key 2) goes and 9 comes in its place: the same sheet row holds a new key, but no one renumbered it.
            EditTicket ticket = rig.Service.Submit(new EditBatch("swap").DeleteRow("items", rig.At(5)).InsertRow("items", 1, Values(9, "z")));
            Assert.Equal(EditStatus.Written, ticket.Status);
            rig.Service.RetryPending();

            ModelChange change = Assert.Single(rig.Changes);
            Assert.Empty(change.Rekeyed);
            Assert.Equal(new[] { "1", "9", "3" }, rig.Table.Rows.Select(r => r.Key));
        }

        [Fact]
        public void A_key_the_window_deleted_is_never_named_as_renumbered_once_read()
        {
            Rig rig = Three();
            rig.Script.ReadsRefusedAfterWrite = 1;
            rig.Service.Submit(new EditBatch("delete 2").DeleteRow("items", rig.At(5)));

            // Row 3 moved up into row 5; the user renumbers it by hand before Excel lets the window read.
            rig.Store.SetCell("items", 5, "No", N(7));
            rig.Service.RetryPending();

            Assert.Equal(new[] { "3>7@5" }, Keys(Assert.Single(rig.Changes)));
        }

        [Fact]
        public void A_key_the_window_inserted_is_never_named_as_renumbered_once_read()
        {
            Rig rig = Three();
            rig.Script.ReadsRefusedAfterWrite = 1;
            rig.Service.Submit(new EditBatch("insert 9").InsertRow("items", 1, Values(9, "z")));

            // Row 2 moved down to row 6; the user renumbers it by hand before Excel lets the window read.
            rig.Store.SetCell("items", 6, "No", N(8));
            rig.Service.RetryPending();

            Assert.Equal(new[] { "2>8@6" }, Keys(Assert.Single(rig.Changes)));
        }

        [Fact]
        public void A_waiting_batch_whose_store_throws_on_retry_ends_with_a_ticket()
        {
            Rig rig = Three();
            rig.Store.FailNext(WriteOutcome.Busy);
            EditTicket first = rig.Service.Submit(new EditBatch("waits").Set("items", rig.At(4), "Length", N(11)));
            Assert.Equal(EditStatus.Waiting, first.Status);

            rig.Script.ThrowNext = true;
            Assert.Throws<InvalidOperationException>(() => rig.Service.RetryPending());

            Assert.Empty(rig.Service.Pending);
            EditTicket ended = Assert.Single(rig.Ended);
            Assert.Same(first.Batch, ended.Batch);
            Assert.Equal(EditRefusal.Failed, ended.Refusal);
        }

        [Fact]
        public void A_waiting_batch_whose_store_throws_at_the_next_submit_ends_with_a_ticket_and_the_new_one_does_not()
        {
            Rig rig = Three();
            rig.Store.FailNext(WriteOutcome.Busy);
            EditTicket first = rig.Service.Submit(new EditBatch("waits").Set("items", rig.At(4), "Length", N(11)));

            rig.Script.ThrowNext = true;
            Assert.Throws<InvalidOperationException>(() =>
                rig.Service.Submit(new EditBatch("next").Set("items", rig.At(6), "Length", N(33))));

            Assert.Empty(rig.Service.Pending);
            EditTicket ended = Assert.Single(rig.Ended);
            Assert.Same(first.Batch, ended.Batch);
            Assert.Equal(EditRefusal.Failed, ended.Refusal);
            Assert.Equal(N(30), rig.Cell(6, "Length"));
        }

        private static Rig Five() => new Rig(Row(1, "a", 10), Row(2, "b", 20), Row(3, "c", 30), Row(4, "d", 40), Row(5, "e", 50));

        // R2 N1: rows 1-5, Excel busy; batch A waits, then B deletes row 1 and inserts 9 between 4 and 5 (or appends).

        [Fact]
        public void A_waiting_insert_after_its_own_delete_follows_an_earlier_delete_below_that()
        {
            Rig rig = Five();
            rig.Store.FailNext(WriteOutcome.Busy);
            rig.Service.Submit(new EditBatch("A").DeleteRow("items", rig.At(7)));
            rig.Service.Submit(new EditBatch("B").DeleteRow("items", rig.At(4)).InsertRow("items", 4, Values(9, "z")));

            rig.Service.RetryPending();

            Assert.All(rig.Ended, t => Assert.Equal(EditStatus.Written, t.Status));
            Assert.Equal(new[] { "2", "3", "9", "5" }, rig.Table.Rows.Select(r => r.Key));
        }

        [Fact]
        public void A_waiting_insert_after_its_own_delete_goes_below_an_earlier_insert_at_its_place()
        {
            Rig rig = Five();
            rig.Store.FailNext(WriteOutcome.Busy);
            rig.Service.Submit(new EditBatch("A").InsertRow("items", 4, Values(8, "y")));
            rig.Service.Submit(new EditBatch("B").DeleteRow("items", rig.At(4)).InsertRow("items", 4, Values(9, "z")));

            rig.Service.RetryPending();

            Assert.All(rig.Ended, t => Assert.Equal(EditStatus.Written, t.Status));
            Assert.Equal(new[] { "2", "3", "4", "8", "9", "5" }, rig.Table.Rows.Select(r => r.Key));
        }

        [Fact]
        public void A_waiting_append_after_its_own_delete_follows_an_earlier_delete_of_the_last_row()
        {
            Rig rig = Five();
            rig.Store.FailNext(WriteOutcome.Busy);
            rig.Service.Submit(new EditBatch("A").DeleteRow("items", rig.At(8)));

            // B is planned on rows 1-5 while A waits; its submit writes A first, then B.
            EditTicket b = rig.Service.Submit(new EditBatch("B").DeleteRow("items", rig.At(4)).InsertRow("items", 5, Values(9, "z")));

            Assert.Equal(EditStatus.Written, b.Status);
            Assert.Equal(EditStatus.Written, Assert.Single(rig.Ended).Status);
            Assert.Equal(new[] { "2", "3", "4", "9" }, rig.Table.Rows.Select(r => r.Key));
        }

        [Fact]
        public void A_key_set_to_a_new_rows_key_names_the_new_row()
        {
            Rig rig = Three();

            EditTicket ticket = rig.Service.Submit(new EditBatch("dup").Set("items", rig.At(5), "No", N(9)).InsertRow("items", 3, Values(9, "z")));

            Assert.Equal(EditRefusal.DuplicateKey, ticket.Refusal);
            Assert.Equal(new[] { "The key '9' is also on a new row.", "The key '9' is also on row 5." }, ticket.Problems.Select(p => p.Message));
        }

        [Fact]
        public void Three_new_rows_with_one_key_name_the_other_two()
        {
            Rig rig = Three();

            EditTicket ticket = rig.Service.Submit(new EditBatch("dup").InsertRow("items", 3, Values(9, "x"))
                                                                       .InsertRow("items", 3, Values(9, "y"))
                                                                       .InsertRow("items", 3, Values(9, "z")));

            Assert.Equal(EditRefusal.DuplicateKey, ticket.Refusal);
            Assert.Equal(3, ticket.Problems.Count);
            Assert.All(ticket.Problems, p => Assert.Equal("The key '9' is also on 2 new rows.", p.Message));
        }

        // #555 re-review 2 (R1 S1): the first read after an unread write is diffed against the table the window expects.

        private static IEnumerable<string> Keys(ModelChange change) =>
            change.Rekeyed.Select(k => k.OldKey + ">" + k.NewKey + "@" + k.SheetRow.ToString(System.Globalization.CultureInfo.InvariantCulture));

        [Fact]
        public void A_hand_rekey_of_the_row_the_window_renumbered_follows_the_windows_rekey_once_read()
        {
            Rig rig = Three();
            rig.Script.ReadsRefusedAfterWrite = 1;
            rig.Service.Submit(new EditBatch("renumber").Set("items", rig.At(5), "No", N(9)));

            // The user renumbers the row again before Excel lets the window read.
            rig.Store.SetCell("items", 5, "No", N(7));
            rig.Service.RetryPending();

            Assert.Equal(new[] { "2>9@5", "9>7@5" }, Keys(Assert.Single(rig.Changes)));
            // Two comparisons, one after the other: a ref to row 2 follows both (#843).
            Assert.Equal(mbi.platform.TableEntities.Row("items", "7"), mbi.platform.TableEntities.Repoint(mbi.platform.TableEntities.Row("items", "2"), rig.Changes[0]));
            Assert.Equal("7", rig.At(5).Key);
        }

        [Fact]
        public void A_window_rekey_after_a_hand_rekey_in_one_retry_is_its_own_comparison()
        {
            Rig rig = Three();
            rig.Script.ReadsRefusedAfterWrite = 1;
            rig.Service.Submit(new EditBatch("renumber").Set("items", rig.At(5), "No", N(9)));
            rig.Store.SetCell("items", 5, "No", N(7));
            rig.Service.Submit(new EditBatch("again").Set("items", new RowRef("7", 5), "No", N(4)));

            rig.Service.RetryPending();

            // 2 to 9 by the window, 9 to 7 by hand, 7 to 4 by the window: three comparisons, so row 2 ends at 4 (#843).
            Assert.Equal("items/4", rig.Changes.Aggregate(mbi.platform.TableEntities.Row("items", "2"),
                                                          (subject, c) => mbi.platform.TableEntities.Repoint(subject, c)).Key);
            Assert.Equal("4", rig.At(5).Key);
        }

        [Fact]
        public void A_hand_rekey_of_a_row_the_window_inserted_is_named_once_read()
        {
            Rig rig = Three();
            rig.Script.ReadsRefusedAfterWrite = 1;
            rig.Service.Submit(new EditBatch("insert 9").InsertRow("items", 1, Values(9, "z")));

            // The user renumbers the new row before Excel lets the window read.
            rig.Store.SetCell("items", 5, "No", N(7));
            rig.Service.RetryPending();

            Assert.Equal(new[] { "9>7@5" }, Keys(Assert.Single(rig.Changes)));
        }

        [Fact]
        public void The_windows_delete_among_repeated_keys_is_no_rekey_once_read()
        {
            var rig = new Rig(Row(1, "a", 10), Row(4, "d", 20), Row(5, "e", 30), Row(4, "f", 40), Row(5, "g", 50));
            rig.Script.ReadsRefusedAfterWrite = 1;
            EditTicket ticket = rig.Service.Submit(new EditBatch("delete 1").DeleteRow("items", rig.At(4)));
            Assert.Equal(EditStatus.Written, ticket.Status);

            rig.Service.RetryPending();

            Assert.Empty(Assert.Single(rig.Changes).Rekeyed);
            Assert.Equal(new[] { "4", "5", "4", "5" }, rig.Table.Rows.Select(r => r.Key));
        }

        [Fact]
        public void The_windows_set_delete_and_insert_unread_name_only_its_own_rekey_and_the_users()
        {
            Rig rig = Five();
            rig.Script.ReadsRefusedAfterWrite = 1;

            // Key 1 becomes 8, key 3 goes, 9 comes in above key 5: 8,2,4,9,5 at rows 4 to 8.
            EditTicket ticket = rig.Service.Submit(new EditBatch("mixed").Set("items", rig.At(4), "No", N(8))
                .DeleteRow("items", rig.At(6)).InsertRow("items", 4, Values(9, "z")));
            Assert.Equal(EditStatus.Written, ticket.Status);

            // The user renumbers key 4, which the delete moved up to row 6, and key 5, which the insert moved to row 8.
            rig.Store.SetCell("items", 6, "No", N(6));
            rig.Store.SetCell("items", 8, "No", N(7));
            rig.Service.RetryPending();

            ModelChange change = Assert.Single(rig.Changes);
            Assert.Equal(ChangeOrigin.Window, change.Origin);
            Assert.Equal(new[] { "1>8@4", "4>6@6", "5>7@8" }, Keys(change));
            Assert.Equal(new[] { "8", "2", "6", "9", "7" }, rig.Table.Rows.Select(r => r.Key));
        }

        [Fact]
        public void A_batch_written_over_two_runs_unread_names_only_the_users_rekey()
        {
            Rig rig = Five();
            rig.Script.ReadsRefusedAfterWrite = 1;
            rig.Script.DeletesBusy = 1;

            // The set is written and its read back is refused; Excel is busy for the delete, which waits.
            EditTicket ticket = rig.Service.Submit(new EditBatch("two runs").Set("items", rig.At(4), "No", N(8))
                .DeleteRow("items", rig.At(6)));
            Assert.Equal(EditStatus.Waiting, ticket.Status);

            // The user renumbers key 4 by hand meanwhile; the read before the delete names both.
            rig.Store.SetCell("items", 7, "No", N(6));
            rig.Service.RetryPending();

            Assert.Equal(new[] { "1>8", "4>6" }, rig.Changes.SelectMany(c => c.Rekeyed).Select(k => k.OldKey + ">" + k.NewKey));
            Assert.Equal(new[] { "8", "2", "6", "5" }, rig.Table.Rows.Select(r => r.Key));
        }

        [Fact]
        public void A_batch_whose_deletes_go_first_sets_its_cells_on_the_rows_as_the_delete_moved_them()
        {
            // Two rows of one key: only the sheet row tells them apart, and the delete above moves both.
            var rig = new Rig(Row(7, "a", 10), Row(5, "b", 20), Row(6, "c", 30), Row(5, "d", 40));
            var batch = new EditBatch("x") { DeletesFirst = true };
            batch.DeleteRow("items", rig.At(4)).Set("items", rig.At(7), "Length", N(44));

            Assert.Equal(EditStatus.Written, rig.Service.Submit(batch).Status);

            Assert.Equal(new[] { N(20), N(30), N(44) }, new[] { 4, 5, 6 }.Select(row => rig.Cell(row, "Length")));
        }

        // #555 re-review 3 (R1 SHOULD-1): a sort between two of the window's steps, then the read back refused.

        [Fact]
        public void A_sort_between_the_windows_set_and_delete_names_no_rekey_once_read()
        {
            var rig = new Rig(Row(7, "a", 10), Row(5, "b", 20), Row(6, "c", 30), Row(5, "d", 40));
            rig.Script.BeforeDelete = () =>
            {
                rig.Store.MoveRow("items", 4, 7);
                rig.Script.ReadsRefusedAfterWrite = 1;
            };
            EditTicket ticket = rig.Service.Submit(new EditBatch("x").Set("items", rig.At(4), "Length", N(11)).DeleteRow("items", rig.At(6)));
            Assert.Equal(EditStatus.Written, ticket.Status);

            rig.Service.RetryPending();

            Assert.Equal(new[] { "5", "5", "7" }, rig.Table.Rows.Select(r => r.Key));
            Assert.Empty(rig.Changes.SelectMany(Keys));
        }

        [Fact]
        public void A_hand_rekey_after_a_sort_between_the_windows_set_and_delete_is_named_once_read()
        {
            Rig rig = Five();
            rig.Script.BeforeDelete = () =>
            {
                rig.Store.MoveRow("items", 8, 4);
                rig.Script.ReadsRefusedAfterWrite = 1;
            };
            EditTicket ticket = rig.Service.Submit(new EditBatch("x").Set("items", rig.At(4), "Length", N(11)).DeleteRow("items", rig.At(6)));
            Assert.Equal(EditStatus.Written, ticket.Status);

            // The table is 5,1,2,4 at rows 4 to 7; the user renumbers key 1 before Excel lets the window read.
            rig.Store.SetCell("items", 5, "No", N(8));
            rig.Service.RetryPending();

            Assert.Equal(new[] { "5", "8", "2", "4" }, rig.Table.Rows.Select(r => r.Key));
            Assert.Equal(new[] { "1>8@5" }, rig.Changes.SelectMany(Keys));
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using Xunit;
using static Platform.Tests.Editing.Sheet;

namespace Platform.Tests.Editing
{
    /// <summary>Design 3.6.1 and 3.6.4 step 3: the store's edit contract, kept in memory (#521).</summary>
    public class InMemoryTableStoreTests
    {
        private static readonly string[] Headers = { "Mark", "Length", "Count", "Active", "Support" };

        private static CellValue N(double value) => CellValue.FromNumber(value);

        private static CellValue T(string value) => CellValue.FromText(value);

        private static IReadOnlyList<CellValue> Pile(string mark, double length) =>
            new[] { T(mark), N(length), CellValue.Empty, CellValue.Empty, CellValue.Empty };

        /// <summary>P1, P2, P3 on sheet rows 5, 6, 7 under a header on row 4.</summary>
        private static InMemoryTableStore Store()
        {
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add("piles", "Piles", 4, Headers, new[] { Pile("P1", 1.0), Pile("P2", 2.0), Pile("P3", 3.0) });
            return store;
        }

        private static TableSnapshot ReadPiles(InMemoryTableStore store) => store.Read(Piles.Schema()).Snapshot;

        private static string[] Marks(InMemoryTableStore store) => ReadPiles(store).Rows.Select(r => r.Key).ToArray();

        private static CellValue Length(InMemoryTableStore store, string key) =>
            ReadPiles(store).Rows.Single(r => r.Key == key)["Length"];

        private static CellWrite SetLength(string key, int row, double was, double now) =>
            new CellWrite(new RowRef(key, row), "Length", N(was), N(now));

        [Fact]
        public void ToValue2_round_trips_every_kind()
        {
            // FromNumber flushes a subnormal to 0, so N(subnormal) is N(0); 0.1 and 1/3 are not exact in a float (#527 R3 S1).
            double subnormal = BitConverter.Int64BitsToDouble(1);
            CellValue[] cells =
            {
                CellValue.Empty, N(12.5), N(-0.0), N(subnormal), N(0.1), N(1.0 / 3), T("P-001"), T("عمود"),
                CellValue.FromBoolean(true), CellValue.FromBoolean(false), CellValue.FromError(2042),
            };

            foreach (CellValue cell in cells)
            {
                CellValue back;
                Assert.True(ExcelValues.TryRead(ExcelValues.ToValue2(cell), out back));
                Assert.Equal(cell, back);
            }
            Assert.Equal(Error(2042), ExcelValues.ToValue2(CellValue.FromError(2042)));
            Assert.Null(ExcelValues.ToValue2(CellValue.Empty));
            Assert.Equal(0.1, ExcelValues.ToValue2(N(0.1)));
        }

        [Fact]
        public void Read_gives_the_read_paths_snapshot()
        {
            TableSnapshot fromStore = ReadPiles(Store());
            TableSnapshot byHand = TableReading.Read(Piles.Schema(),
                TableAt(4, Headers, Row("P1", 1.0), Row("P2", 2.0), Row("P3", 3.0)), TextHasher.Instance);

            Assert.Equal(byHand.Rows.Select(r => (r.Key, r.SheetRow, r["Length"])), fromStore.Rows.Select(r => (r.Key, r.SheetRow, r["Length"])));
            Assert.Equal(byHand.Problems.Select(p => p.Message), fromStore.Problems.Select(p => p.Message));
            Assert.Equal(byHand.Fingerprint, fromStore.Fingerprint);
            Assert.Equal("Piles", fromStore.ExcelName);
            Assert.False(fromStore.HasFormulas);
            Assert.Equal(byHand.HasFormulas, fromStore.HasFormulas);
            Assert.Equal(WriteOutcome.Written, Store().Read(Piles.Schema()).Outcome);
        }

        [Fact]
        public void Read_of_an_empty_table_has_no_rows()
        {
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add("piles", "Piles", 1, Headers, new IReadOnlyList<CellValue>[0]);

            Assert.Empty(ReadPiles(store).Rows);
        }

        [Fact]
        public void Read_of_an_unknown_table_is_missing()
        {
            ReadResult read = new InMemoryTableStore(TextHasher.Instance).Read(Piles.Schema());

            Assert.False(read.Found);
            Assert.Null(read.Snapshot);
            Assert.Equal(WriteOutcome.Missing, read.Outcome);
        }

        [Fact]
        public void Read_after_Remove_is_missing()
        {
            InMemoryTableStore store = Store();
            store.Remove("piles");

            Assert.Equal(WriteOutcome.Missing, store.Read(Piles.Schema()).Outcome);
            Assert.Equal(WriteOutcome.Missing, store.Write(Piles.Schema(), new[] { SetLength("P1", 5, 1.0, 9.0) }).Outcome);
        }

        [Fact]
        public void Write_writes_proved_cells()
        {
            InMemoryTableStore store = Store();

            WriteResult result = store.Write(Piles.Schema(), new[] { SetLength("P2", 6, 2.0, 9.0), SetLength("P3", 7, 3.0, 8.0) });

            Assert.Equal(WriteOutcome.Written, result.Outcome);
            Assert.Null(result.Detail);
            Assert.Equal(N(9.0), Length(store, "P2"));
            Assert.Equal(N(8.0), Length(store, "P3"));
        }

        [Fact]
        public void Write_matches_the_header_trimmed_and_ignoring_case()
        {
            InMemoryTableStore store = Store();

            store.Write(Piles.Schema(), new[] { new CellWrite(new RowRef("P1", 5), " length ", N(1.0), N(4.0)) });

            Assert.Equal(N(4.0), Length(store, "P1"));
        }

        [Fact]
        public void Write_of_several_cells_is_all_or_nothing()
        {
            InMemoryTableStore store = Store();

            WriteResult result = store.Write(Piles.Schema(), new[] { SetLength("P1", 5, 1.0, 9.0), SetLength("P2", 6, 7.0, 9.0) });

            Assert.Equal(WriteOutcome.Conflict, result.Outcome);
            Assert.Equal(N(1.0), Length(store, "P1"));
        }

        [Fact]
        public void Write_after_a_move_is_Moved()
        {
            InMemoryTableStore store = Store();
            store.MoveRow("piles", 7, 5);

            WriteResult result = store.Write(Piles.Schema(), new[] { SetLength("P1", 5, 1.0, 9.0) });

            Assert.Equal(WriteOutcome.Moved, result.Outcome);
            Assert.Contains("P1", result.Detail);
            Assert.Equal(N(1.0), Length(store, "P1"));
        }

        [Fact]
        public void Write_to_a_header_the_table_lacks_is_Missing()
        {
            WriteResult result = Store().Write(Piles.Schema(), new[] { new CellWrite(new RowRef("P1", 5), "Notes", CellValue.Empty, T("x")) });

            Assert.Equal(WriteOutcome.Missing, result.Outcome);
        }

        [Fact]
        public void Write_after_a_manual_edit_is_Conflict()
        {
            InMemoryTableStore store = Store();
            store.SetCell("piles", 6, "Length", N(5.0));

            WriteResult result = store.Write(Piles.Schema(), new[] { SetLength("P2", 6, 2.0, 9.0) });

            Assert.Equal(WriteOutcome.Conflict, result.Outcome);
            Assert.Equal(N(5.0), Length(store, "P2"));
        }

        [Fact]
        public void Write_to_a_row_past_the_table_is_Moved()
        {
            Assert.Equal(WriteOutcome.Moved, Store().Write(Piles.Schema(), new[] { SetLength("P4", 8, 1.0, 9.0) }).Outcome);
            Assert.Equal(WriteOutcome.Moved, Store().Write(Piles.Schema(), new[] { SetLength("P1", 4, 1.0, 9.0) }).Outcome);
        }

        private static IReadOnlyDictionary<string, CellValue> NewPile(string mark, double length) =>
            new Dictionary<string, CellValue> { { "Mark", T(mark) }, { "Length", N(length) } };

        [Theory]
        [InlineData(0, new[] { "N1", "N2", "P1", "P2", "P3" }, 5, 9)]
        [InlineData(1, new[] { "P1", "N1", "N2", "P2", "P3" }, 6, 9)]
        [InlineData(3, new[] { "P1", "P2", "P3", "N1", "N2" }, 8, 7)]
        public void InsertRows_at_the_top_middle_and_end(int position, string[] marks, int firstRow, int p3Row)
        {
            InMemoryTableStore store = Store();

            WriteResult result = store.InsertRows(Piles.Schema(), position, new[] { NewPile("N1", 4.0), NewPile("N2", 5.0) });

            Assert.Equal(WriteOutcome.Written, result.Outcome);
            Assert.Equal(new[] { ("N1", firstRow), ("N2", firstRow + 1) }, result.Inserted.Select(r => (r.Key, r.SheetRow)));
            Assert.Equal(marks, Marks(store));
            Assert.Equal(p3Row, ReadPiles(store).Rows.Single(r => r.Key == "P3").SheetRow);
        }

        [Fact]
        public void Write_proves_a_key_the_way_a_read_matches_headers_ignoring_case()
        {
            // #527 gate (R1, R2): the read takes the first of "MARK" and "Mark"; the proof must find the same key.
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add("piles", "Piles", 4, new[] { "MARK", "Length", "Mark" },
                new[] { new[] { T("P1"), N(1.0), T("other") } });
            RowSnapshot row = ReadPiles(store).Rows.Single();
            Assert.Equal("P1", row.Key);

            WriteResult result = store.Write(Piles.Schema(), new[] { SetLength(row.Key, row.SheetRow, 1.0, 9.0) });

            Assert.Equal(WriteOutcome.Written, result.Outcome);
            Assert.Equal(N(9.0), Length(store, "P1"));
        }

        [Fact]
        public void Write_proves_a_key_from_the_first_of_two_headers_that_trim_alike()
        {
            // #527 gate (R3 S3): "Mark " and "Mark" trim to the same header; the read keys from the first, so must the proof.
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add("piles", "Piles", 4, new[] { "Mark ", "Length", "Mark" },
                new[] { new[] { T("P1"), N(1.0), T("other") } });
            RowSnapshot row = ReadPiles(store).Rows.Single();
            Assert.Equal("P1", row.Key);

            Assert.Equal(WriteOutcome.Moved, store.Write(Piles.Schema(), new[] { SetLength("other", row.SheetRow, 1.0, 9.0) }).Outcome);
            Assert.Equal(WriteOutcome.Written, store.Write(Piles.Schema(), new[] { SetLength(row.Key, row.SheetRow, 1.0, 9.0) }).Outcome);
            Assert.Equal(N(9.0), Length(store, "P1"));
        }

        [Fact]
        public void A_null_element_is_an_ArgumentException()
        {
            // #527 gate (R3 S4): a missing write or row is refused by name, not by a NullReferenceException.
            Assert.Throws<ArgumentException>(() => Store().Write(Piles.Schema(), new CellWrite[] { null }));
            Assert.Throws<ArgumentException>(() => Store().InsertRows(Piles.Schema(), 0, new IReadOnlyDictionary<string, CellValue>[] { null }));
            Assert.Throws<ArgumentException>(() => Store().DeleteRows(Piles.Schema(), new RowRef[] { null }));
            Assert.Throws<ArgumentException>(() => new InMemoryTableStore(TextHasher.Instance).Add("t", "T", 1, Headers, new IReadOnlyList<CellValue>[] { null }));
        }

        [Fact]
        public void SetCell_and_Remove_refuse_what_is_not_there()
        {
            // #527 gate (R3 S6).
            Assert.Throws<ArgumentException>(() => Store().SetCell("piles", 5, "Notes", T("x")));
            Assert.Throws<ArgumentException>(() => Store().Remove("nope"));
        }

        [Fact]
        public void InsertRows_returns_the_key_a_read_gives_when_the_key_column_is_missing()
        {
            // #527 gate (R2): with no Mark column the store keeps no mark, so the inserted row's key is blank, as a read says.
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add("piles", "Piles", 4, new[] { "Length" }, new[] { new[] { N(1.0) } });

            WriteResult result = store.InsertRows(Piles.Schema(), 1, new[] { NewPile("P9", 4.0) });

            Assert.Equal(WriteOutcome.Written, result.Outcome);
            RowRef inserted = result.Inserted.Single();
            Assert.Equal(ReadPiles(store).Rows.Single(r => r.SheetRow == inserted.SheetRow).Key, inserted.Key);
            Assert.Equal(WriteOutcome.Written, store.DeleteRows(Piles.Schema(), new[] { inserted }).Outcome);
        }

        [Fact]
        public void InsertRows_drops_unknown_headers_and_leaves_other_columns_empty()
        {
            InMemoryTableStore store = Store();
            var values = new Dictionary<string, CellValue> { { "Mark", T("N1") }, { "Length", N(4.0) }, { "Notes", T("x") } };

            store.InsertRows(Piles.Schema(), 3, new[] { values });

            RowSnapshot row = ReadPiles(store).Rows.Single(r => r.Key == "N1");
            Assert.Equal(CellKind.Empty, row["Count"].Kind);
            Assert.Equal(Headers, ReadPiles(store).Headers);
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(4)]
        public void InsertRows_position_out_of_range_is_Missing(int position)
        {
            InMemoryTableStore store = Store();

            Assert.Equal(WriteOutcome.Missing, store.InsertRows(Piles.Schema(), position, new[] { NewPile("N1", 4.0) }).Outcome);
            Assert.Equal(3, Marks(store).Length);
        }

        [Fact]
        public void DeleteRows_deletes_and_shifts()
        {
            InMemoryTableStore store = Store();

            WriteResult result = store.DeleteRows(Piles.Schema(), new[] { new RowRef("P3", 7), new RowRef("P1", 5) });

            Assert.Equal(WriteOutcome.Written, result.Outcome);
            Assert.Empty(result.Inserted);
            RowSnapshot left = Assert.Single(ReadPiles(store).Rows);
            Assert.Equal(("P2", 5), (left.Key, left.SheetRow));
        }

        [Fact]
        public void DeleteRows_of_a_moved_row_is_Moved_and_deletes_nothing()
        {
            InMemoryTableStore store = Store();
            store.MoveRow("piles", 5, 7);

            WriteResult result = store.DeleteRows(Piles.Schema(), new[] { new RowRef("P3", 6), new RowRef("P1", 5) });

            Assert.Equal(WriteOutcome.Moved, result.Outcome);
            Assert.Equal(new[] { "P2", "P3", "P1" }, Marks(store));
        }

        [Theory]
        [InlineData(WriteOutcome.Busy)]
        [InlineData(WriteOutcome.Locked)]
        [InlineData(WriteOutcome.Failed)]
        public void FailNext_refuses_that_many_calls_and_changes_nothing(WriteOutcome outcome)
        {
            InMemoryTableStore store = Store();
            store.FailNext(outcome, 3);

            Assert.Equal(outcome, store.Write(Piles.Schema(), new[] { SetLength("P1", 5, 1.0, 9.0) }).Outcome);
            Assert.Equal(outcome, store.InsertRows(Piles.Schema(), 0, new[] { NewPile("N1", 4.0) }).Outcome);
            Assert.Equal(outcome, store.DeleteRows(Piles.Schema(), new[] { new RowRef("P1", 5) }).Outcome);
            Assert.Equal(new[] { "P1", "P2", "P3" }, Marks(store));
            Assert.Equal(N(1.0), Length(store, "P1"));

            Assert.Equal(WriteOutcome.Written, store.Write(Piles.Schema(), new[] { SetLength("P1", 5, 1.0, 9.0) }).Outcome);
        }

        [Fact]
        public void FailNext_refuses_Written_and_a_count_below_one()
        {
            Assert.Throws<ArgumentException>(() => Store().FailNext(WriteOutcome.Written));
            Assert.Throws<ArgumentOutOfRangeException>(() => Store().FailNext(WriteOutcome.Busy, 0));
        }

        [Fact]
        public void Calls_counts_refused_calls_too()
        {
            InMemoryTableStore store = Store();
            store.FailNext(WriteOutcome.Busy);

            store.Write(Piles.Schema(), new[] { SetLength("P1", 5, 1.0, 9.0) });
            store.Write(Piles.Schema(), new[] { SetLength("P1", 5, 7.0, 9.0) });
            store.InsertRows(Piles.Schema(), 0, new[] { NewPile("N1", 4.0) });
            store.DeleteRows(Piles.Schema(), new[] { new RowRef("N1", 5) });
            store.Read(Piles.Schema());

            Assert.Equal(4, store.Calls);
        }

        [Fact]
        public void MoveRow_shifts_the_rows_between()
        {
            InMemoryTableStore store = Store();
            store.MoveRow("piles", 7, 5);

            Assert.Equal(new[] { "P3", "P1", "P2" }, Marks(store));
            Assert.Equal(new[] { 5, 6, 7 }, ReadPiles(store).Rows.Select(r => r.SheetRow));
        }

        [Fact]
        public void SetCell_changes_one_cell()
        {
            InMemoryTableStore store = Store();
            store.SetCell("piles", 6, "length", N(6.5));

            Assert.Equal(new[] { 1.0, 6.5, 3.0 }, ReadPiles(store).Rows.Select(r => r["Length"].Number));
        }

        [Fact]
        public void Constructors_refuse_null_and_out_of_range()
        {
            Assert.Throws<ArgumentNullException>(() => new RowRef(null, 5));
            Assert.Throws<ArgumentOutOfRangeException>(() => new RowRef("P1", 0));
            Assert.Throws<ArgumentNullException>(() => new CellWrite(null, "Length", N(1), N(2)));
            Assert.Throws<ArgumentNullException>(() => new CellWrite(new RowRef("P1", 5), null, N(1), N(2)));
            Assert.Throws<ArgumentException>(() => WriteResult.Fail(WriteOutcome.Written, "x"));
            Assert.Throws<ArgumentException>(() => ReadResult.Fail(WriteOutcome.Written, "x"));
            Assert.Throws<ArgumentNullException>(() => new InMemoryTableStore(null));
            Assert.Throws<ArgumentException>(() => Store().Add("piles", "Piles", 1, Headers, new IReadOnlyList<CellValue>[0]));
            Assert.Throws<ArgumentException>(() => new InMemoryTableStore(TextHasher.Instance).Add("t", "T", 1, Headers, new[] { new[] { T("x") } }));
            Assert.Throws<ArgumentOutOfRangeException>(() => new InMemoryTableStore(TextHasher.Instance).Add("t", "T", 0, Headers, new IReadOnlyList<CellValue>[0]));
            // #527 gate (R3 S5): the upper bounds, no columns, and a read with no snapshot.
            Assert.Throws<ArgumentException>(() => new InMemoryTableStore(TextHasher.Instance).Add("t", "T", 1, new string[0], new IReadOnlyList<CellValue>[0]));
            Assert.Throws<ArgumentOutOfRangeException>(() => new InMemoryTableStore(TextHasher.Instance).Add("t", "T", RawTable.LastSheetRow, Headers, new IReadOnlyList<CellValue>[0]));
            Assert.Throws<ArgumentOutOfRangeException>(() => new RowRef("P1", RawTable.LastSheetRow + 1));
            Assert.Equal(RawTable.LastSheetRow, new RowRef("P1", RawTable.LastSheetRow).SheetRow);
            Assert.Throws<ArgumentNullException>(() => ReadResult.Of(null));
        }
    }
}

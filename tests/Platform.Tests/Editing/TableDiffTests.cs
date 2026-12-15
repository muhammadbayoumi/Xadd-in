using System;
using System.Linq;
using mbi.platform.editing;
using Xunit;
using static Platform.Tests.Editing.Sheet;

namespace Platform.Tests.Editing
{
    /// <summary>Design 3.6.5 and 3.6.6 step 2: a re-read compared with the snapshot by key, never by position (#517).</summary>
    public class TableDiffTests
    {
        private static readonly object[] WithNotes = { "Mark", "Length", "Count", "Active", "Support", "Notes" };

        private static TableSnapshot Read(params object[][] rows) => Piles.Read(rows);

        private static TableDiff Diff(TableSnapshot before, TableSnapshot after) => TableDiff.Compare(Piles.Schema(), before, after);

        /// <summary>Zones keyed by type and number, the shape the window's grid renumbers (#137 -7748971714).</summary>
        private static TableSchema Zones() => new TableSchema("zones", "Zones", new[] { "Type", "No" }, new[]
        {
            new ColumnSpec("Type", ColumnType.Text, required: true),
            new ColumnSpec("No", ColumnType.Integer, required: true),
            new ColumnSpec("Length", ColumnType.Number, required: true),
        }, new TableSheetLayout("Zones"));

        private static TableSnapshot ReadZones(params object[][] rows) =>
            TableReading.Read(Zones(), Table(new object[] { "Type", "No", "Length" }, rows), TextHasher.Instance);

        [Fact]
        public void Same_table_is_empty()
        {
            TableDiff diff = Diff(Read(Row("P1", 1.0), Row("P2", 2.0)), Read(Row("P1", 1.0), Row("P2", 2.0)));

            Assert.True(diff.IsEmpty);
        }

        [Fact]
        public void A_sort_is_empty()
        {
            TableDiff diff = Diff(Read(Row("P1", 1.0), Row("P2", 2.0), Row("P3", 3.0)), Read(Row("P3", 3.0), Row("P1", 1.0), Row("P2", 2.0)));

            Assert.True(diff.IsEmpty);
        }

        [Fact]
        public void A_users_own_column_change_is_empty()
        {
            TableSnapshot before = Piles.Read(Piles.Schema(), WithNotes, Row("P1", 1.0, null, null, null, "old"));
            TableSnapshot after = Piles.Read(Piles.Schema(), WithNotes, Row("P1", 1.0, null, null, null, "new"));

            Assert.True(Diff(before, after).IsEmpty);
        }

        [Fact]
        public void A_cell_change_is_listed()
        {
            TableDiff diff = Diff(Read(Row("P1", 1.0), Row("P2", 2.0)), Read(Row("P1", 1.0), Row("P2", 2.5)));

            CellChange change = Assert.Single(diff.Changed);
            Assert.Equal("P2", change.Key);
            Assert.Equal(3, change.SheetRow);
            Assert.Equal("Length", change.Header);
            Assert.Equal(CellValue.FromNumber(2.0), change.Before);
            Assert.Equal(CellValue.FromNumber(2.5), change.After);
            Assert.Empty(diff.Inserted);
            Assert.Empty(diff.Deleted);
            Assert.Empty(diff.Rekeyed);
            Assert.False(diff.IsEmpty);
        }

        [Theory]
        [InlineData("Length", 1.0, 2.0)]
        [InlineData("Count", 3.0, 4.0)]
        [InlineData("Active", true, false)]
        [InlineData("Support", "Pier", "Abutment")]
        public void Each_column_type_change_is_listed(string header, object was, object now)
        {
            object[] Row(object value)
            {
                object[] row = { "P1", 1.0, null, null, null };
                row[Array.IndexOf(Piles.Headers, header)] = value;
                return row;
            }

            TableDiff diff = Diff(Read(Row(was)), Read(Row(now)));

            Assert.Equal(header, Assert.Single(diff.Changed).Header);
        }

        [Fact]
        public void A_text_column_change_is_listed()
        {
            var schema = new TableSchema("notes", "Notes", new[] { "Mark" }, new[]
            {
                new ColumnSpec("Mark", ColumnType.Text, required: true),
                new ColumnSpec("Note", ColumnType.Text, required: false),
            }, new TableSheetLayout("Notes"));
            object[] headers = { "Mark", "Note" };
            TableSnapshot before = TableReading.Read(schema, Table(headers, Row("P1", "a")), TextHasher.Instance);
            TableSnapshot after = TableReading.Read(schema, Table(headers, Row("P1", "b")), TextHasher.Instance);

            Assert.Equal("Note", Assert.Single(TableDiff.Compare(schema, before, after).Changed).Header);
        }

        [Fact]
        public void A_number_changed_by_one_unit_in_the_last_place_is_listed()
        {
            double next = BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(12.5) + 1);

            Assert.Single(Diff(Read(Row("P1", 12.5)), Read(Row("P1", next))).Changed);
        }

        [Fact]
        public void An_inserted_row_is_listed()
        {
            TableDiff diff = Diff(Read(Row("P1", 1.0)), Read(Row("P1", 1.0), Row("P2", 2.0)));

            Assert.Equal("P2", Assert.Single(diff.Inserted).Key);
            Assert.Empty(diff.Deleted);
            Assert.Empty(diff.Changed);
        }

        [Fact]
        public void A_deleted_row_is_listed()
        {
            TableDiff diff = Diff(Read(Row("P1", 1.0), Row("P2", 2.0)), Read(Row("P2", 2.0)));

            Assert.Equal("P1", Assert.Single(diff.Deleted).Key);
            Assert.Empty(diff.Inserted);
            Assert.Empty(diff.Changed);
        }

        [Fact]
        public void A_key_edit_by_hand_is_a_rekey()
        {
            TableDiff diff = Diff(Read(Row("P1", 1.0), Row("P2", 2.0)), Read(Row("P1", 1.0), Row("P9", 2.0)));

            Rekey rekey = Assert.Single(diff.Rekeyed);
            Assert.Equal("P2", rekey.OldKey);
            Assert.Equal("P9", rekey.NewKey);
            Assert.Equal(3, rekey.SheetRow);
            Assert.Empty(diff.Inserted);
            Assert.Empty(diff.Deleted);
            CellChange change = Assert.Single(diff.Changed);
            Assert.Equal("Mark", change.Header);
            Assert.Equal("P9", change.Key);
            Assert.Equal(CellValue.FromText("P2"), change.Before);
        }

        [Fact]
        public void Two_key_edits_at_once_are_two_rekeys()
        {
            TableSnapshot before = ReadZones(Row("A", 1.0, 2.0), Row("A", 2.0, 3.0), Row("A", 3.0, 4.0));
            TableSnapshot after = ReadZones(Row("A", 1.0, 2.0), Row("B", 2.0, 3.0), Row("B", 3.0, 4.0));

            TableDiff diff = TableDiff.Compare(Zones(), before, after);

            Assert.Equal(new[] { ("A\u001F2", "B\u001F2", 3), ("A\u001F3", "B\u001F3", 4) },
                         diff.Rekeyed.Select(r => (r.OldKey, r.NewKey, r.SheetRow)));
            Assert.Empty(diff.Inserted);
            Assert.Empty(diff.Deleted);
            Assert.Equal(new[] { "Type", "Type" }, diff.Changed.Select(c => c.Header));
        }

        [Fact]
        public void Renumbering_by_hand_matches_keys_first()
        {
            // Step A matches a key found once on each side wherever it sits, so zones 2 and 3 renumbered 3 and 4 by hand
            // read as zone 3 changed, zone 2 deleted and zone 4 inserted. The values stay right (design 3.6.5).
            TableSnapshot before = ReadZones(Row("A", 1.0, 2.0), Row("A", 2.0, 3.0), Row("A", 3.0, 4.0));
            TableSnapshot after = ReadZones(Row("A", 1.0, 2.0), Row("A", 3.0, 3.0), Row("A", 4.0, 4.0));

            TableDiff diff = TableDiff.Compare(Zones(), before, after);

            Assert.Empty(diff.Rekeyed);
            Assert.Equal("A\u001F2", Assert.Single(diff.Deleted).Key);
            Assert.Equal("A\u001F4", Assert.Single(diff.Inserted).Key);
            CellChange change = Assert.Single(diff.Changed);
            Assert.Equal(("A\u001F3", "Length", 3.0, 4.0), (change.Key, change.Header, change.After.Number, change.Before.Number));
        }

        [Fact]
        public void A_sort_and_a_key_edit_together_are_a_delete_and_an_insert()
        {
            // The accepted residue of design 3.6.5: P2 sorted from row 3 to row 2 and renamed P9 between two reads.
            TableDiff diff = Diff(Read(Row("P1", 1.0), Row("P2", 2.0)), Read(Row("P9", 2.0), Row("P1", 1.0)));

            Assert.Equal("P2", Assert.Single(diff.Deleted).Key);
            Assert.Equal("P9", Assert.Single(diff.Inserted).Key);
            Assert.Empty(diff.Rekeyed);
            Assert.Empty(diff.Changed);
        }

        [Fact]
        public void A_manual_duplicate_is_an_insert()
        {
            TableDiff diff = Diff(Read(Row("P1", 1.0)), Read(Row("P1", 1.0), Row("P1", 7.0)));

            RowSnapshot inserted = Assert.Single(diff.Inserted);
            Assert.Equal(3, inserted.SheetRow);
            Assert.Empty(diff.Deleted);
            Assert.Empty(diff.Changed);
        }

        [Fact]
        public void Duplicate_keys_match_by_sheet_row()
        {
            TableDiff diff = Diff(Read(Row("P1", 1.0), Row("P1", 2.0)), Read(Row("P1", 1.0), Row("P1", 5.0)));

            CellChange change = Assert.Single(diff.Changed);
            Assert.Equal(3, change.SheetRow);
            Assert.Equal(CellValue.FromNumber(2.0), change.Before);
            Assert.Empty(diff.Inserted);
            Assert.Empty(diff.Deleted);
        }

        [Fact]
        public void A_repeated_key_is_matched_by_sheet_row_not_by_its_first_row()
        {
            // P1 repeated on rows 2 and 3; the user renames row 2's to P2. Row 3 keeps its match, row 2 is a re-key.
            TableDiff diff = Diff(Read(Row("P1", 1.0), Row("P1", 2.0)), Read(Row("P2", 1.0), Row("P1", 2.0)));

            Rekey rekey = Assert.Single(diff.Rekeyed);
            Assert.Equal(("P1", "P2", 2), (rekey.OldKey, rekey.NewKey, rekey.SheetRow));
            Assert.Empty(diff.Inserted);
            Assert.Empty(diff.Deleted);
        }

        [Fact]
        public void A_key_typed_over_another_to_make_a_duplicate_is_matched_by_sheet_row()
        {
            // The user types P1 over X on row 2, so P1 now repeats; row 3 keeps its match, row 2 is a re-key.
            TableDiff diff = Diff(Read(Row("X", 1.0), Row("P1", 2.0)), Read(Row("P1", 1.0), Row("P1", 2.0)));

            Rekey rekey = Assert.Single(diff.Rekeyed);
            Assert.Equal(("X", "P1", 2), (rekey.OldKey, rekey.NewKey, rekey.SheetRow));
            Assert.Empty(diff.Inserted);
            Assert.Empty(diff.Deleted);
        }

        [Fact]
        public void Blank_keys_match_by_sheet_row()
        {
            TableDiff diff = Diff(Read(Row("P1", 1.0), Row(null, 2.0)), Read(Row("P1", 1.0), Row(null, 3.0)));

            CellChange change = Assert.Single(diff.Changed);
            Assert.Equal("", change.Key);
            Assert.Equal(3, change.SheetRow);
            Assert.Empty(diff.Inserted);
            Assert.Empty(diff.Deleted);
        }

        [Fact]
        public void A_blank_key_row_that_moved_is_a_delete_and_an_insert()
        {
            TableDiff diff = Diff(Read(Row("P1", 1.0), Row(null, 2.0)), Read(Row(null, 2.0), Row("P1", 1.0)));

            Assert.Equal(3, Assert.Single(diff.Deleted).SheetRow);
            Assert.Equal(2, Assert.Single(diff.Inserted).SheetRow);
            Assert.Empty(diff.Rekeyed);
        }

        [Fact]
        public void A_rekey_needs_both_keys()
        {
            TableDiff cleared = Diff(Read(Row("P1", 1.0)), Read(Row(null, 1.0)));
            Assert.Single(cleared.Deleted);
            Assert.Single(cleared.Inserted);
            Assert.Empty(cleared.Rekeyed);

            TableDiff filled = Diff(Read(Row(null, 1.0)), Read(Row("P1", 1.0)));
            Assert.Single(filled.Deleted);
            Assert.Single(filled.Inserted);
            Assert.Empty(filled.Rekeyed);
        }

        [Fact]
        public void A_renamed_header_shows_as_changed_cells()
        {
            TableSnapshot before = Piles.Read(Piles.Schema(), Piles.Headers, Row("P1", 1.0, 3.0), Row("P2", 2.0, null), Row("P3", 3.0, 5.0));
            TableSnapshot after = Piles.Read(Piles.Schema(), new object[] { "Mark", "Length", "Qty", "Active", "Support" },
                                             Row("P1", 1.0, 3.0), Row("P2", 2.0, null), Row("P3", 3.0, 5.0));

            TableDiff diff = Diff(before, after);

            Assert.Equal(new[] { "P1", "P3" }, diff.Changed.Select(c => c.Key));
            Assert.All(diff.Changed, c => Assert.Equal("Count", c.Header));
            Assert.All(diff.Changed, c => Assert.Equal(CellKind.Empty, c.After.Kind));
        }

        [Fact]
        public void Rows_are_ordered_as_the_task_says()
        {
            TableSnapshot before = Read(Row("D1", 1.0), Row("K1", 1.0), Row("D2", 1.0), Row("K2", 1.0));
            TableSnapshot after = Read(Row("K2", 2.0), Row("I3", 1.0), Row("K1", 2.0), Row("I1", 1.0), Row("I2", 1.0));

            TableDiff diff = Diff(before, after);

            Assert.Equal(new[] { "I3", "I1", "I2" }, diff.Inserted.Select(r => r.Key));
            Assert.Equal(new[] { "D1", "D2" }, diff.Deleted.Select(r => r.Key));
            Assert.Equal(new[] { "K2", "K1" }, diff.Changed.Select(c => c.Key));
        }

        [Fact]
        public void Changes_in_one_row_follow_the_schemas_column_order()
        {
            TableSnapshot before = Piles.Read(Piles.Schema(), new object[] { "Support", "Count", "Mark", "Length" }, Row("Pier", 1.0, "P1", 1.0));
            TableSnapshot after = Piles.Read(Piles.Schema(), new object[] { "Support", "Count", "Mark", "Length" }, Row("Abutment", 2.0, "P1", 2.0));

            Assert.Equal(new[] { "Length", "Count", "Support" }, Diff(before, after).Changed.Select(c => c.Header));
        }

        [Fact]
        public void Null_and_wrong_table_arguments_throw()
        {
            TableSnapshot piles = Read(Row("P1", 1.0));
            TableSnapshot zones = ReadZones(Row("A", 1.0, 1.0));

            Assert.Throws<ArgumentNullException>(() => TableDiff.Compare(null, piles, piles));
            Assert.Throws<ArgumentNullException>(() => TableDiff.Compare(Piles.Schema(), null, piles));
            Assert.Throws<ArgumentNullException>(() => TableDiff.Compare(Piles.Schema(), piles, null));
            Assert.Throws<ArgumentException>(() => TableDiff.Compare(Piles.Schema(), zones, piles));
            Assert.Throws<ArgumentException>(() => TableDiff.Compare(Piles.Schema(), piles, zones));
        }
    }
}

using System;
using mbi.platform;
using mbi.platform.editing;
using Xunit;

namespace Platform.Tests
{
    /// <summary>
    /// TableEntities (#842, SH-3 s2): the one way a ref names a row or a cell of a table, so a finding, a row tint and a
    /// drawn shape about one row meet, and a ref follows its row when the row's key changes.
    /// </summary>
    public class TableEntitiesTests
    {
        internal static KeyChange Rekey(string tableId, string oldKey, string newKey, int sheetRow = 5, int comparison = 1)
            => new KeyChange(tableId, oldKey, newKey, sheetRow, comparison);

        internal static ModelChange Change(params KeyChange[] rekeyed)
            => new ModelChange(ChangeOrigin.Manual, new[] { "piles" }, rekeyed);

        private static EntityRef Repoint(EntityRef subject, params KeyChange[] rekeyed) => TableEntities.Repoint(subject, Change(rekeyed));

        [Fact]
        public void A_row_is_named_by_its_table_and_key_as_design_76_writes_it()
        {
            EntityRef row = TableEntities.Row("supports", "A1");

            Assert.Equal(TableEntities.RowKind, row.Kind);
            Assert.Equal("row", row.Kind);
            Assert.Equal("supports/A1", row.Key);
        }

        [Fact]
        public void A_row_ref_compares_its_key_as_row_keys_do()
        {
            Assert.Equal(TableEntities.Row("supports", "a1"), TableEntities.Row("supports", "A1"));
            Assert.NotEqual(TableEntities.Row("supports", "A1"), TableEntities.Row("piles", "A1"));
        }

        [Fact]
        public void A_cell_is_named_by_its_table_key_and_trimmed_header()
        {
            EntityRef cell = TableEntities.Cell("piles", "P-01", "  Length ");

            Assert.Equal(TableEntities.CellKind, cell.Kind);
            Assert.Equal("cell", cell.Kind);
            Assert.Equal("piles/P-01/Length", cell.Key);
            Assert.Equal(cell, TableEntities.Cell("piles", "p-01", "LENGTH"));
            Assert.NotEqual(cell, TableEntities.Cell("piles", "P-01", "Diameter"));
            Assert.NotEqual(cell, TableEntities.Row("piles", "P-01"));
        }

        [Fact]
        public void A_slash_in_a_key_never_meets_a_slash_in_a_header()
        {
            // key "a/b" with header "c" against key "a" with header "b/c": the same text if neither were escaped.
            Assert.NotEqual(TableEntities.Cell("t", "a/b", "c"), TableEntities.Cell("t", "a", "b/c"));
            Assert.NotEqual(TableEntities.Cell("t", "a\\", "b"), TableEntities.Cell("t", "a", "\\/b"));
            Assert.Equal("t/a\\/b/c", TableEntities.Cell("t", "a/b", "c").Key);
            Assert.Equal("t/a\\\\/c", TableEntities.Cell("t", "a\\", "c").Key);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData("a/b")]
        public void A_table_id_is_named_and_holds_no_slash(string tableId)
        {
            Assert.Throws<ArgumentException>(() => TableEntities.Row(tableId, "A1"));
            Assert.Throws<ArgumentException>(() => TableEntities.Cell(tableId, "A1", "Side"));
        }

        [Fact]
        public void A_tables_one_row_is_named_by_the_empty_key()
        {
            // RowSnapshot.Key is "" always in a table of one row (Snapshots.cs), such as a table of settings.
            Assert.Equal("settings/", TableEntities.Row("settings", "").Key);
            Assert.Equal("settings//Unit", TableEntities.Cell("settings", "", "Unit").Key);
            Assert.NotEqual(TableEntities.Row("settings", ""), TableEntities.Row("settings", "x"));
        }

        [Fact]
        public void A_ref_names_its_rows_key()
        {
            Assert.Throws<ArgumentNullException>(() => TableEntities.Row("t", null));
            Assert.Throws<ArgumentNullException>(() => TableEntities.Cell("t", null, "Side"));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("  ")]
        public void A_cell_names_its_header(string header)
        {
            Assert.Throws<ArgumentException>(() => TableEntities.Cell("t", "A1", header));
        }

        [Fact]
        public void A_row_ref_follows_its_rows_new_key()
        {
            EntityRef moved = Repoint(TableEntities.Row("piles", "p-01"), Rekey("piles", "P-01", "P-10"));

            Assert.Equal(TableEntities.Row("piles", "P-10"), moved);
        }

        [Fact]
        public void A_cell_ref_follows_its_rows_new_key_and_keeps_its_header()
        {
            EntityRef moved = Repoint(TableEntities.Cell("piles", "P-01", "Length"), Rekey("piles", "p-01", "P/10"));

            Assert.Equal(TableEntities.Cell("piles", "P/10", "Length"), moved);
            Assert.Equal("piles/P\\/10/Length", moved.Key);
        }

        [Fact]
        public void A_ref_to_another_row_table_or_kind_is_left_as_it_is()
        {
            KeyChange change = Rekey("piles", "P-01", "P-10");

            EntityRef[] untouched =
            {
                TableEntities.Row("piles", "P-011"),
                TableEntities.Row("piles", "P-0"),
                TableEntities.Row("caps", "P-01"),
                TableEntities.Cell("piles", "P-011", "Length"),
                TableEntities.Cell("caps", "P-01", "Length"),
                TableEntities.Row("xpiles", "P-01"),
                TableEntities.Cell("xpiles", "P-01", "Length"),
                new EntityRef("pile", "piles/P-01"),
                new EntityRef("shape", "piles/P-01/Length"),
                new EntityRef("Cell", "piles/P-01/Length"),
                new EntityRef("Row", "piles/P-01"),
                new EntityRef("cell", "no slash at all"),
                new EntityRef("cell", "piles/unclosed\\/"),
                new EntityRef("zone", "z-1"),
                default(EntityRef),
            };
            foreach (EntityRef subject in untouched)
            {
                EntityRef after = Repoint(subject, change);
                Assert.Equal(subject.Kind, after.Kind);
                Assert.Equal(subject.Key, after.Key);
            }
        }

        [Fact]
        public void A_cell_whose_key_only_starts_like_the_old_key_is_left_as_it_is()
        {
            // The key "a/b" escapes to "a\/b", so the cell (a/b, c) never starts with the old key "a"'s prefix "t/a/".
            EntityRef cell = TableEntities.Cell("t", "a/b", "c");

            Assert.Equal(cell, Repoint(cell, Rekey("t", "a", "z")));
            Assert.Equal(TableEntities.Cell("t", "z", "b/c"), Repoint(TableEntities.Cell("t", "a", "b/c"), Rekey("t", "a", "z")));
        }

        [Theory]
        [InlineData("piles", "", "P-10")]
        [InlineData("piles", "P-01", "")]
        [InlineData("pi/les", "P-01", "P-10")]
        [InlineData(" ", "P-01", "P-10")]
        public void A_change_no_ref_can_name_moves_nothing_and_never_throws(string tableId, string oldKey, string newKey)
        {
            EntityRef row = TableEntities.Row("piles", "P-01"), cell = TableEntities.Cell("piles", "P-01", "Length");
            KeyChange change = Rekey(tableId, oldKey, newKey);

            Assert.Equal(row.Key, Repoint(row, change).Key);
            Assert.Equal(cell.Key, Repoint(cell, change).Key);
        }

        [Fact]
        public void A_header_is_trimmed_as_headers_are_matched()
        {
            Assert.Equal(TableHeaders.Normalize(" \tLength \t"), TableEntities.Cell("t", "a", " \tLength \t").Key.Substring("t/a/".Length));
        }

        [Fact]
        public void Repointing_needs_a_change()
        {
            Assert.Throws<ArgumentNullException>(() => TableEntities.Repoint(TableEntities.Row("t", "a"), null));
        }

        [Fact]
        public void A_change_without_rekeys_moves_nothing()
        {
            EntityRef row = TableEntities.Row("piles", "P-01");

            Assert.Equal(row.Key, Repoint(row).Key);
        }

        [Fact]
        public void A_cell_whose_key_holds_a_slash_follows_its_rekey()
        {
            Assert.Equal(TableEntities.Cell("t", "z", "c"), Repoint(TableEntities.Cell("t", "a/b", "c"), Rekey("t", "a/b", "z")));
            Assert.Equal(TableEntities.Cell("t", "z", "c"), Repoint(TableEntities.Cell("t", "a\\", "c"), Rekey("t", "a\\", "z")));
        }

        [Fact]
        public void A_row_that_gains_a_key_never_moves_the_empty_keys_refs()
        {
            // The one row of a table of one row, or the rows without a key, are named by "": a key gained moves none.
            EntityRef row = TableEntities.Row("piles", ""), cell = TableEntities.Cell("piles", "", "Length");
            KeyChange gained = Rekey("piles", "", "P-10");

            Assert.Equal(row.Key, Repoint(row, gained).Key);
            Assert.Equal(cell.Key, Repoint(cell, gained).Key);
        }

        [Fact]
        public void Rekeys_of_one_row_one_after_another_end_at_the_last_key()
        {
            // EditService.ReadAgain: the window's 2 to 9, then the user's 9 to 7 by hand, at the same sheet row
            // (EditServiceTests: "2>9@5", "9>7@5").
            KeyChange[] chain = { Rekey("piles", "2", "9", 5, comparison: 1), Rekey("piles", "9", "7", 5, comparison: 2) };

            Assert.Equal("piles/7", Repoint(TableEntities.Row("piles", "2"), chain).Key);
            Assert.Equal("piles/7/No", Repoint(TableEntities.Cell("piles", "2", "No"), chain).Key);
        }

        [Fact]
        public void A_swap_of_two_keys_in_one_comparison_swaps_them()
        {
            KeyChange[] swap = { Rekey("piles", "A", "B", 5), Rekey("piles", "B", "A", 6) };

            Assert.Equal("piles/B", Repoint(TableEntities.Row("piles", "A"), swap).Key);
            Assert.Equal("piles/A", Repoint(TableEntities.Row("piles", "B"), swap).Key);
            Assert.Equal("piles/B/Length", Repoint(TableEntities.Cell("piles", "A", "Length"), swap).Key);
            Assert.Equal("piles/A/Length", Repoint(TableEntities.Cell("piles", "B", "Length"), swap).Key);
        }

        [Fact]
        public void A_rekey_earlier_in_the_list_never_moves_a_ref_back()
        {
            // 9 to 7 comes first, so a row that reaches 9 later stays at 9.
            KeyChange[] list = { Rekey("piles", "9", "7", 5, comparison: 1), Rekey("piles", "2", "9", 6, comparison: 2) };

            Assert.Equal("piles/9", Repoint(TableEntities.Row("piles", "2"), list).Key);
            Assert.Equal("piles/7", Repoint(TableEntities.Row("piles", "9"), list).Key);
        }

        [Fact]
        public void A_long_chain_of_comparisons_is_followed_to_its_end()
        {
            // The sheet rows differ: a row inserted above between two writes moves the row, never its chain (#843 r2).
            KeyChange[] chain = { Rekey("piles", "a", "b", 3, 1), Rekey("piles", "b", "c", 4, 2), Rekey("piles", "c", "d", 2, 3), Rekey("piles", "d", "e", 9, 4) };

            Assert.Equal("piles/e", Repoint(TableEntities.Row("piles", "a"), chain).Key);
            Assert.Equal("piles/e/Length", Repoint(TableEntities.Cell("piles", "a", "Length"), chain).Key);
        }

        [Fact]
        public void Rekeys_of_one_comparison_happen_together_never_one_after_another()
        {
            KeyChange[] together = { Rekey("piles", "2", "9", 5), Rekey("piles", "9", "7", 6) };

            Assert.Equal("piles/9", Repoint(TableEntities.Row("piles", "2"), together).Key);
            Assert.Equal("piles/9/No", Repoint(TableEntities.Cell("piles", "2", "No"), together).Key);
        }

        [Fact]
        public void A_hand_rekey_after_a_window_swap_moves_only_the_swapped_row_it_names()
        {
            // #843 tests r2: the window swaps A and B, then the user renames A (once B) to C by hand.
            KeyChange[] list = { Rekey("piles", "A", "B", 5, 1), Rekey("piles", "B", "A", 6, 1), Rekey("piles", "A", "C", 6, 2) };

            Assert.Equal("piles/B", Repoint(TableEntities.Row("piles", "A"), list).Key);
            Assert.Equal("piles/C", Repoint(TableEntities.Row("piles", "B"), list).Key);
            Assert.Equal("piles/B/L", Repoint(TableEntities.Cell("piles", "A", "L"), list).Key);
            Assert.Equal("piles/C/L", Repoint(TableEntities.Cell("piles", "B", "L"), list).Key);
        }

        [Fact]
        public void When_one_comparison_names_an_old_key_twice_the_first_rekey_moves_it()
        {
            KeyChange[] twice = { Rekey("piles", "A", "B", 5), Rekey("piles", "a", "C", 6) };

            Assert.Equal("piles/B", Repoint(TableEntities.Row("piles", "A"), twice).Key);
            Assert.Equal("piles/B/L", Repoint(TableEntities.Cell("piles", "A", "L"), twice).Key);
        }

        // Table and Column (#853): what a table's own problem and a header's problem name.

        [Fact]
        public void A_table_is_its_id_and_a_column_its_table_and_trimmed_header_compared_ignoring_case()
        {
            Assert.Equal(new EntityRef("table", "piles"), TableEntities.Table("piles"));
            Assert.Equal(new EntityRef("column", "piles/Length"), TableEntities.Column("piles", "  Length "));
            Assert.Equal(TableEntities.Column("piles", "length"), TableEntities.Column("piles", "LENGTH"));
            Assert.NotEqual(TableEntities.Column("piles", "Length"), TableEntities.Cell("piles", "", "Length"));
            Assert.NotEqual(TableEntities.Table("piles"), TableEntities.Row("piles", ""));
        }

        [Fact]
        public void A_table_or_column_reference_refuses_what_a_row_reference_refuses()
        {
            Assert.Throws<ArgumentException>(() => TableEntities.Table("a/b"));
            Assert.Throws<ArgumentException>(() => TableEntities.Table(" "));
            Assert.Throws<ArgumentException>(() => TableEntities.Column("a/b", "Length"));
            Assert.Throws<ArgumentException>(() => TableEntities.Column("piles", " "));
            Assert.Throws<ArgumentException>(() => TableEntities.Column("piles", null));
        }

        [Fact]
        public void A_rekey_never_moves_a_table_or_a_column()
        {
            KeyChange rekey = Rekey("piles", "piles", "other");

            Assert.Equal(TableEntities.Table("piles"), Repoint(TableEntities.Table("piles"), rekey));
            Assert.Equal(TableEntities.Column("piles", "A"), Repoint(TableEntities.Column("piles", "A"), Rekey("piles", "A", "B")));
        }

        [Theory]
        [InlineData("A-01")]
        [InlineData("")]
        [InlineData("a/b\\c/")]
        public void TryRead_ReadsBackEachKindOfReference(string key)
        {
            Assert.True(TableEntities.TryRead(TableEntities.Cell("piles", key, " Bar "), out string table, out string read, out string header));
            Assert.Equal(("piles", key, "Bar"), (table, read, header));
            Assert.True(TableEntities.TryRead(TableEntities.Row("piles", key), out table, out read, out header));
            Assert.Equal(("piles", key, (string)null), (table, read, header));
            Assert.True(TableEntities.TryRead(TableEntities.Column("piles", "Bar"), out table, out read, out header));
            Assert.Equal(("piles", (string)null, "Bar"), (table, read, header));
            Assert.True(TableEntities.TryRead(TableEntities.Table("piles"), out table, out read, out header));
            Assert.Equal(("piles", (string)null, (string)null), (table, read, header));
        }

        [Fact]
        public void TryRead_RefusesAReferenceOfAnotherForm()
        {
            foreach (EntityRef other in new[]
            {
                default(EntityRef), new EntityRef("point", "piles/A-01"), new EntityRef("cell", "piles/A-01"),
                new EntityRef("cell", "piles/A-01/"), new EntityRef("row", "piles"), new EntityRef("column", "piles/"),
                new EntityRef("table", "a/b"),
            })
            {
                Assert.False(TableEntities.TryRead(other, out string table, out string key, out string header));
            }
        }
    }
}

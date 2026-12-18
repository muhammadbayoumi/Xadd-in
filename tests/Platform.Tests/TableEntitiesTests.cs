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
        internal static KeyChange Rekey(string tableId, string oldKey, string newKey, int sheetRow = 5)
            => new KeyChange(tableId, oldKey, newKey, sheetRow);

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

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void A_row_without_a_key_has_no_ref(string key)
        {
            Assert.Throws<ArgumentException>(() => TableEntities.Row("t", key));
            Assert.Throws<ArgumentException>(() => TableEntities.Cell("t", key, "Side"));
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
            EntityRef moved = TableEntities.Repoint(TableEntities.Row("piles", "p-01"), Rekey("piles", "P-01", "P-10"));

            Assert.Equal(TableEntities.Row("piles", "P-10"), moved);
        }

        [Fact]
        public void A_cell_ref_follows_its_rows_new_key_and_keeps_its_header()
        {
            EntityRef moved = TableEntities.Repoint(TableEntities.Cell("piles", "P-01", "Length"), Rekey("piles", "p-01", "P/10"));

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
                new EntityRef("pile", "piles/P-01"),
                new EntityRef("zone", "z-1"),
                default(EntityRef),
            };
            foreach (EntityRef subject in untouched) Assert.Equal(subject, TableEntities.Repoint(subject, change));
        }

        [Fact]
        public void A_cell_whose_key_only_starts_like_the_old_key_is_left_as_it_is()
        {
            // The key "a/b" escapes to "a\/b", so the cell (a/b, c) never starts with the old key "a"'s prefix "t/a/".
            EntityRef cell = TableEntities.Cell("t", "a/b", "c");

            Assert.Equal(cell, TableEntities.Repoint(cell, Rekey("t", "a", "z")));
            Assert.Equal(TableEntities.Cell("t", "z", "b/c"), TableEntities.Repoint(TableEntities.Cell("t", "a", "b/c"), Rekey("t", "a", "z")));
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

            Assert.Equal(row.Key, TableEntities.Repoint(row, change).Key);
            Assert.Equal(cell.Key, TableEntities.Repoint(cell, change).Key);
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
    }
}

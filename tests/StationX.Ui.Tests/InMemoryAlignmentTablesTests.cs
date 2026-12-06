using System;
using System.Collections.Generic;
using System.Linq;
using mbi.stationx.ui;
using Xunit;

namespace StationX.Ui.Tests
{
    /// <summary>
    /// The tables the page reads and writes, held in memory: copies on every read, rows found by their No. and place,
    /// writes that prove the row, the next No. for an added row, and one Changed per accepted write.
    /// </summary>
    public class InMemoryAlignmentTablesTests
    {
        private static TableGrid Settings(params object[][] rows)
        {
            return new TableGrid(AlignmentLayout.SettingsHeaders, rows);
        }

        private static TableGrid Elements(params object[][] rows)
        {
            return new TableGrid(AlignmentLayout.ElementHeaders, rows);
        }

        private static object[] Element(object no, string type, double length)
        {
            return new[] { no, type, length, null, null, null };
        }

        private static InMemoryAlignmentTables ThreeElements()
        {
            return new InMemoryAlignmentTables(Settings(), Elements(Element(1.0, "Straight", 100.0),
                                                                    Element(2.0, "Arc", 50.0),
                                                                    Element(3.0, "Straight", 20.0)));
        }

        private static int CountChanges(IAlignmentTables tables, Action act)
        {
            int changes = 0;
            EventHandler count = (s, e) => changes++;
            tables.Changed += count;
            act();
            tables.Changed -= count;
            return changes;
        }

        [Fact]
        public void A_new_store_holds_two_empty_tables_with_the_layouts_headers()
        {
            var tables = new InMemoryAlignmentTables();

            Assert.Equal(AlignmentLayout.SettingsHeaders, tables.ReadSettings().Headers);
            Assert.Empty(tables.ReadSettings().Rows);
            Assert.Equal(AlignmentLayout.ElementHeaders, tables.ReadElements().Headers);
            Assert.Empty(tables.ReadElements().Rows);
        }

        [Fact]
        public void Writing_a_setting_adds_its_row_with_its_unit_and_then_changes_only_its_value()
        {
            var tables = new InMemoryAlignmentTables();

            int changes = CountChanges(tables, () =>
            {
                Assert.Equal(TableWriteResult.Written, tables.WriteSetting(AlignmentLayout.StartE, 666918.7164));
                Assert.Equal(TableWriteResult.Written, tables.WriteSetting(AlignmentLayout.StartAzimuth, 100.5));
                Assert.Equal(TableWriteResult.Written, tables.WriteSetting(AlignmentLayout.StartE, 1.5));
            });

            TableGrid settings = tables.ReadSettings();
            Assert.Equal(2, settings.Rows.Count);
            Assert.Equal(new object[] { "Alignment start E", 1.5, "m" }, settings.Rows[0]);
            Assert.Equal(new object[] { "Alignment start azimuth", 100.5, "° clockwise from north" }, settings.Rows[1]);
            Assert.Equal(3, changes);
        }

        [Fact]
        public void A_setting_is_found_trimmed_and_ignoring_case()
        {
            var tables = new InMemoryAlignmentTables(Settings(new object[] { "  alignment START e ", 1.0, "m" }), Elements());

            Assert.Equal(TableWriteResult.Written, tables.WriteSetting(AlignmentLayout.StartE, 2.0));

            TableGrid settings = tables.ReadSettings();
            Assert.Single(settings.Rows);
            Assert.Equal(new object[] { "  alignment START e ", 2.0, "m" }, settings.Rows[0]);
        }

        [Fact]
        public void A_setting_in_two_rows_is_not_guessed()
        {
            var tables = new InMemoryAlignmentTables(Settings(new object[] { "Alignment start E", 1.0, "m" },
                                                              new object[] { "alignment start e", 2.0, "m" }), Elements());

            int changes = CountChanges(tables, () =>
                Assert.Equal(TableWriteResult.SettingRepeated, tables.WriteSetting(AlignmentLayout.StartE, 3.0)));

            TableGrid settings = tables.ReadSettings();
            Assert.Equal(new object[] { 1.0, 2.0 }, settings.Rows.Select(r => r[1]));
            Assert.Equal(0, changes);
        }

        [Fact]
        public void An_element_cell_is_written_in_the_row_the_page_read()
        {
            InMemoryAlignmentTables tables = ThreeElements();

            int changes = CountChanges(tables, () =>
                Assert.Equal(TableWriteResult.Written, tables.WriteElement(new ElementRow(1, 2.0), "Length", 80.0)));

            TableGrid elements = tables.ReadElements();
            Assert.Equal(new object[] { 100.0, 80.0, 20.0 }, elements.Rows.Select(r => r[2]));
            Assert.Equal(1, changes);
        }

        public static IEnumerable<object[]> StaleRows()
        {
            yield return new object[] { 1, 5.0 };
            yield return new object[] { 3, 3.0 };
            yield return new object[] { -1, 1.0 };
            yield return new object[] { 0, "1" };
            yield return new object[] { 0, null };
        }

        [Theory]
        [MemberData(nameof(StaleRows))]
        public void A_write_to_a_row_that_moved_or_holds_another_No_writes_nothing(int index, object no)
        {
            InMemoryAlignmentTables tables = ThreeElements();

            int changes = CountChanges(tables, () =>
                Assert.Equal(TableWriteResult.RowChanged, tables.WriteElement(new ElementRow(index, no), "Length", 1.0)));

            Assert.Equal(new object[] { 100.0, 50.0, 20.0 }, tables.ReadElements().Rows.Select(r => r[2]));
            Assert.Equal(0, changes);
        }

        [Fact]
        public void A_row_whose_No_is_blank_or_text_is_found_by_that_same_cell()
        {
            var tables = new InMemoryAlignmentTables(Settings(), Elements(Element(null, "Arc", 10.0), Element("x", "Arc", 20.0)));

            Assert.Equal(TableWriteResult.Written, tables.WriteElement(new ElementRow(0, null), "Length", 11.0));
            Assert.Equal(TableWriteResult.Written, tables.WriteElement(new ElementRow(1, "x"), "Length", 21.0));

            Assert.Equal(new object[] { 11.0, 21.0 }, tables.ReadElements().Rows.Select(r => r[2]));
        }

        [Fact]
        public void An_element_is_added_with_the_next_No_and_its_other_cells_blank()
        {
            var empty = new InMemoryAlignmentTables();
            var mixed = new InMemoryAlignmentTables(Settings(), Elements(Element(1.0, "Arc", 1.0), Element(2.5, "Arc", 1.0),
                                                                         Element("x", "Arc", 1.0), Element(null, "Arc", 1.0)));
            var unnumbered = new InMemoryAlignmentTables(Settings(), Elements(Element("x", "Arc", 1.0)));

            ElementRow first = default(ElementRow);
            int changes = CountChanges(empty, () => first = empty.AddElement());
            ElementRow next = mixed.AddElement();
            ElementRow one = unnumbered.AddElement();

            Assert.Equal(1, changes);
            Assert.Equal(0, first.Index);
            Assert.Equal(1.0, first.No);
            Assert.Equal(new object[] { 1.0, null, null, null, null, null }, empty.ReadElements().Rows[0]);
            Assert.Equal(4, next.Index);
            Assert.Equal(3.0, next.No);
            Assert.Equal(3.0, mixed.ReadElements().Cell(4, "No."));
            Assert.Equal(1.0, one.No);
        }

        [Fact]
        public void Deleting_elements_removes_exactly_their_rows()
        {
            InMemoryAlignmentTables tables = ThreeElements();

            int changes = CountChanges(tables, () =>
                Assert.Equal(TableWriteResult.Written,
                             tables.DeleteElements(new[] { new ElementRow(2, 3.0), new ElementRow(0, 1.0), new ElementRow(0, 1.0) })));

            Assert.Equal(new object[] { 2.0 }, tables.ReadElements().Rows.Select(r => r[0]));
            Assert.Equal(1, changes);
        }

        [Fact]
        public void Deleting_with_one_row_that_moved_deletes_nothing()
        {
            InMemoryAlignmentTables tables = ThreeElements();

            int changes = CountChanges(tables, () =>
                Assert.Equal(TableWriteResult.RowChanged,
                             tables.DeleteElements(new[] { new ElementRow(0, 1.0), new ElementRow(2, 9.0) })));

            Assert.Equal(new object[] { 1.0, 2.0, 3.0 }, tables.ReadElements().Rows.Select(r => r[0]));
            Assert.Equal(0, changes);
        }

        [Fact]
        public void A_grid_read_before_a_write_keeps_what_it_read()
        {
            InMemoryAlignmentTables tables = ThreeElements();
            TableGrid before = tables.ReadElements();

            tables.WriteElement(new ElementRow(0, 1.0), "Length", 999.0);
            tables.AddElement();
            tables.WriteSetting(AlignmentLayout.StartN, 5.0);

            Assert.Equal(3, before.Rows.Count);
            Assert.Equal(100.0, before.Cell(0, "Length"));
        }

        [Fact]
        public void Columns_the_layout_does_not_know_are_kept()
        {
            var headers = AlignmentLayout.ElementHeaders.Concat(new[] { "Notes" }).ToList();
            var tables = new InMemoryAlignmentTables(Settings(),
                new TableGrid(headers, new[] { new object[] { 1.0, "Straight", 10.0, null, null, null, "keep me" } }));

            tables.WriteElement(new ElementRow(0, 1.0), "Length", 12.0);
            tables.AddElement();

            TableGrid elements = tables.ReadElements();
            Assert.Equal(headers, elements.Headers);
            Assert.Equal("keep me", elements.Cell(0, "Notes"));
            Assert.Equal(12.0, elements.Cell(0, "Length"));
            Assert.Null(elements.Cell(1, "Notes"));
        }

        [Fact]
        public void A_scenario_starts_from_tables_that_have_the_layouts_columns()
        {
            var noLength = new TableGrid(new[] { "No.", "Type", "Start radius", "End radius", "Turn" }, new object[0][]);
            var noValue = new TableGrid(new[] { "Setting", "Unit" }, new object[0][]);

            Assert.Throws<ArgumentException>(() => new InMemoryAlignmentTables(Settings(), noLength));
            Assert.Throws<ArgumentException>(() => new InMemoryAlignmentTables(noValue, Elements()));
            Assert.Throws<ArgumentNullException>(() => new InMemoryAlignmentTables(null, Elements()));
            Assert.Throws<ArgumentNullException>(() => new InMemoryAlignmentTables(Settings(), null));
        }

        [Fact]
        public void A_write_takes_only_what_a_cell_can_hold_and_a_column_the_table_has()
        {
            InMemoryAlignmentTables tables = ThreeElements();

            int changes = CountChanges(tables, () =>
            {
                Assert.Throws<ArgumentException>(() => tables.WriteElement(new ElementRow(0, 1.0), "Length", 12));
                Assert.Throws<ArgumentException>(() => tables.WriteElement(new ElementRow(0, 1.0), "Notes", 1.0));
                Assert.Throws<ArgumentException>(() => tables.WriteSetting(AlignmentLayout.StartE, double.NaN));
                Assert.Throws<ArgumentException>(() => tables.WriteSetting("  ", 1.0));
                Assert.Throws<ArgumentNullException>(() => tables.DeleteElements(null));
            });

            Assert.Equal(0, changes);
            Assert.Equal(100.0, tables.ReadElements().Cell(0, "Length"));
            Assert.Empty(tables.ReadSettings().Rows);
        }
    }
}

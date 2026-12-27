using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.platform.window;
using Oxygen.Tokens;
using Platform.Tests.Editing;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// What each cell, row and header is called to a screen reader, and what it says besides its value (W-S7 part 4, #147
    /// items 3 and 24, N11 and N13; SHEET.md, "UI Automation read"). Read from the accessible objects UI Automation reads.
    /// </summary>
    public partial class TableEditorAnswersTests
    {
        // Distinct words for each sentence a cell may say, so a test tells which one it said.
        private const string AddedRow = "The row waits to be added.";
        private const string DeletedRow = "The row waits to be deleted in Excel.";
        private const string UnnamedRow = "A row with no key";
        private const string FromType = "Taken from the pile's type.";

        private static void Named(TableEditor editor) => editor.Words = new TableEditorWords
        {
            AddedRow = AddedRow,
            DeletedRow = DeletedRow,
            UnnamedRow = UnnamedRow,
            DeletingRowLocked = DeletingRowLocked,
            AlreadyDeleting = AlreadyDeleting,
        };

        [Fact]
        public void A_cell_is_named_by_its_column_and_its_row_s_key_and_a_row_and_its_header_by_the_key()
        {
            With(editor =>
            {
                Assert.Equal("Easting, A-01", editor.Cell("A-01", "Easting").AccessibilityObject.Name);
                Assert.Equal("Type, A-02", editor.Cell("A-02", "Type").AccessibilityObject.Name);
                DataGridViewRow row = editor.Cell("A-02", "Pile").OwningRow;
                Assert.Equal("A-02", row.AccessibilityObject.Name);
                Assert.Equal("A-02", row.HeaderCell.AccessibilityObject.Name);
                Assert.Equal("Easting", editor.Columns["Easting"].HeaderCell.AccessibilityObject.Name);
                Assert.Equal("Delete", editor.DeleteColumn.HeaderCell.AccessibilityObject.Name);

                AccessibleObject delete = editor.Cell("A-01", editor.DeleteColumn.Name).AccessibilityObject;
                Assert.Equal("Delete row A-01", delete.Name);
                Assert.Equal(0, (int)(delete.State & AccessibleStates.Unavailable));
                Assert.NotEqual(string.Empty, delete.DefaultAction);

                // A cell that says nothing besides its value says what Windows says, and a blank one reads "", not "(null)".
                Assert.Null(editor.Cell("A-01", "Easting").AccessibilityObject.Help);
                Assert.Equal(string.Empty, editor.Cell("A-02", "Length").AccessibilityObject.Value);
                Assert.Equal("1.00", editor.Cell("A-01", "Easting").AccessibilityObject.Value);
            });
        }

        [Fact]
        public void A_cell_says_its_finding_and_its_wait_and_the_first_cell_says_the_row_s_own()
        {
            With(editor =>
            {
                TableEditorRow b01 = editor.FindRow("B-01");
                Assert.True(editor.SetFinding(b01, "Type", Severity.Error, "'Type' is empty."));
                AccessibleObject type = editor.Cell("B-01", "Type").AccessibilityObject;
                Assert.Equal(editor.Cell("B-01", "Type").ErrorText, type.Help);
                Assert.Equal(type.Help, type.Description);
                AccessibleObject first = editor.Cell("B-01", "Pile").AccessibilityObject;
                Assert.Null(first.Help);
                Assert.True(editor.SetFinding(b01, null, Severity.Error, "The row is locked."));
                Assert.Equal("Row error: The row is locked.", first.Help);
                Assert.Equal(first.Help, first.Description);

                Assert.True(editor.SetPending(b01, "Easting", true));
                AccessibleObject easting = editor.Cell("B-01", "Easting").AccessibilityObject;
                Assert.Equal("Waiting for Excel", easting.Help);
                Assert.Equal(easting.Help, easting.Description);
                Assert.True(editor.SetPending(b01, "Type", true));
                Assert.Equal(editor.Cell("B-01", "Type").ErrorText + " Waiting for Excel", type.Help);
            });
        }

        [Fact]
        public void A_column_header_says_its_glyph_s_words()
        {
            TableSnapshot read = Read(new[] { "Pile", "Type", "Easting" }, new[] { T("A-01"), T("P1"), N(1) });
            With(editor =>
            {
                AccessibleObject length = editor.Columns["Length"].HeaderCell.AccessibilityObject;
                Assert.Equal("Length", length.Name);
                Assert.Equal(editor.Columns["Length"].HeaderCell.ErrorText, length.Help);
                Assert.Equal(length.Help, length.Description);
                Assert.StartsWith("Warning: ", length.Help);
                Assert.NotEqual(length.Help, editor.Columns["Easting"].HeaderCell.AccessibilityObject.Help);
            }, read);
        }

        [Fact]
        public void The_choice_column_s_header_says_its_glyph_s_words()
        {
            TableSnapshot read = Read(new[] { "Pile", "Easting", "Length" }, new[] { T("A-01"), N(1), N(12) });
            With(editor =>
            {
                DataGridViewColumnHeaderCell cell = editor.Columns["Type"].HeaderCell;
                Assert.False(string.IsNullOrEmpty(cell.ErrorText));
                AccessibleObject type = cell.AccessibilityObject;
                Assert.Equal("Type", type.Name);
                Assert.Equal(cell.ErrorText, type.Help);
                Assert.Equal(type.Help, type.Description);
            }, read);
        }

        [Fact]
        public void A_blank_choice_cell_reads_empty_not_null()
        {
            With(editor =>
            {
                editor.InsertRow(new Dictionary<string, CellValue> { { "Pile", T("Z-09") } }, 0);
                Assert.Equal(string.Empty, editor.Rows[0].Cells["Type"].AccessibilityObject.Value);
            });
        }

        [Theory]
        [InlineData("Easting", "abc")]
        [InlineData("Type", "P1")]
        public void A_value_set_through_UI_Automation_changes_nothing(string column, string value)
        {
            // Windows' own setter writes the cell past the editor's checks, and Excel never gets it (#1030's gate).
            With(editor =>
            {
                int committed = 0;
                editor.EditsCommitted += (s, e) => committed++;
                DataGridViewCell cell = editor.Cell("A-02", column);
                object before = cell.Value;
                string shown = cell.AccessibilityObject.Value;
                cell.AccessibilityObject.Value = value;
                Assert.Equal(before, cell.Value);
                Assert.Equal(shown, cell.AccessibilityObject.Value);
                Assert.Equal(0, committed);
            });
        }

        [Fact]
        public void An_added_row_with_no_key_yet_is_named_by_the_window_s_words_and_says_it_waits_to_be_added()
        {
            With(editor =>
            {
                Named(editor);
                TableEditorRow added = editor.InsertRow(new Dictionary<string, CellValue> { { "Type", T("P1") } }, 0);
                Assert.True(editor.SetRowPending(added, RowPending.Added));
                DataGridViewRow row = editor.Rows[0];
                Assert.Equal(UnnamedRow, row.AccessibilityObject.Name);
                Assert.Equal(UnnamedRow, row.HeaderCell.AccessibilityObject.Name);
                Assert.Equal("Type, " + UnnamedRow, row.Cells["Type"].AccessibilityObject.Name);
                Assert.Equal(AddedRow, row.Cells["Type"].AccessibilityObject.Help);
                // The × of a row with no key names no key.
                Assert.Equal("Delete row", row.Cells[editor.DeleteColumn.Name].AccessibilityObject.Name);
            });
        }

        [Fact]
        public void A_row_waiting_to_be_deleted_says_so_and_why_it_takes_no_change_and_its_x_is_unavailable()
        {
            With(editor =>
            {
                IntPtr own = editor.Handle;
                Named(editor);
                Assert.True(editor.SetRowPending(editor.FindRow("A-01"), RowPending.Deleted));
                Assert.Equal(DeletedRow + " " + DeletingRowLocked, editor.Cell("A-01", "Easting").AccessibilityObject.Help);

                AccessibleObject delete = editor.Cell("A-01", editor.DeleteColumn.Name).AccessibilityObject;
                Assert.Equal(AccessibleStates.Unavailable, delete.State & AccessibleStates.Unavailable);
                Assert.Equal(string.Empty, delete.DefaultAction);
                Assert.Equal(AlreadyDeleting, delete.Help);
                Assert.Equal(AlreadyDeleting, delete.Description);

                // Invoked anyway, as a screen reader may: nothing is deleted, and the reason is said.
                delete.DoDefaultAction();
                Assert.Empty(editor.Deletes);
                Assert.Equal(AlreadyDeleting, editor.LastAnnouncement);

                // Another row's × is on.
                AccessibleObject other = editor.Cell("A-02", editor.DeleteColumn.Name).AccessibilityObject;
                Assert.Equal(0, (int)(other.State & AccessibleStates.Unavailable));
                Assert.Null(other.Help);
            });
        }

        [Fact]
        public void An_italic_cell_says_where_its_value_comes_from()
        {
            With(editor =>
            {
                editor.SetFallback(new BlankFallback("Length", r => N(10), FromType));
                Assert.Equal(FromType, editor.Cell("A-02", "Length").AccessibilityObject.Help);
                Assert.Null(editor.Cell("A-01", "Length").AccessibilityObject.Help);
            });
        }

        [Fact]
        public void A_table_without_keys_keeps_Windows_row_name_and_names_a_cell_by_its_column()
        {
            var schema = new TableSchema("settings", "Settings", new string[0], new[]
            {
                new ColumnSpec("Cover", ColumnType.Number, false),
            }, new TableSheetLayout("Settings"));
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add(schema.TableId, schema.DefaultName, TableSheetLayout.HeaderRow, new[] { "Cover" }, new[] { new[] { N(75) } });
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(900, 400) })
            using (var editor = new TableEditor(schema, TableEditorColours.From(PackRegistry.ClayLight)))
            {
                var errors = new List<Exception>();
                editor.DataError += (s, e) =>
                {
                    errors.Add(e.Exception);
                    e.ThrowException = false;
                };
                form.Controls.Add(editor);
                IntPtr unused = form.Handle;
                editor.Bind(store.Read(schema).Snapshot);

                Assert.Equal("Cover", editor.Rows[0].Cells["Cover"].AccessibilityObject.Name);
                Assert.Equal("75", editor.Rows[0].Cells["Cover"].AccessibilityObject.Value);
                Assert.StartsWith("Row", editor.Rows[0].AccessibilityObject.Name);
                AccessibleObject delete = editor.Rows[0].Cells[editor.DeleteColumn.Name].AccessibilityObject;
                Assert.Equal("Delete row", delete.Name);
                Assert.Equal(AccessibleStates.Unavailable, delete.State & AccessibleStates.Unavailable);
                Assert.Equal(new TableEditorWords().OneRowRule, delete.Help);
                Assert.Empty(errors);
            }
        }
    }
}

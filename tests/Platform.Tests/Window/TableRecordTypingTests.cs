using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.window;
using Oxygen.Tokens;
using Platform.Tests.Editing;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// A value typed into a table's record (#1319, the owner's «Settings editable», #1277 -7902987302): it leaves through the
    /// grid's commit as one Set, as a typed cell does. The view is never shown: handles are made, nothing is drawn on screen,
    /// and the store is in memory, as in <see cref="TableViewAddTests"/>.
    /// </summary>
    public partial class TableRecordTypingTests
    {
        private static readonly WindowTheme Light = WindowTheme.From(PackRegistry.ClayLight);

        private static readonly TableSchema Settings = new TableSchema("settings", "Settings", new string[0], new[]
        {
            new ColumnSpec("Stock length", ColumnType.Number, true, unit: "mm"),
            new ColumnSpec("Cover", ColumnType.Number, false, unit: "mm"),
            new ColumnSpec("Ring distribution", ColumnType.Choice, false, choices: new[] { "Even", "Ends first", "Middle first" }),
        }, new TableSheetLayout("Settings"));

        private static readonly RecordSection[] Sections =
        {
            new RecordSection("From the code", null, new[]
            {
                RecordRow.Fixed("Minimum lap", "300", "mm", "ACI 318-19"),
                RecordRow.Column("Ring distribution", null),
            }),
            new RecordSection("Bars", null, new[]
            {
                RecordRow.Column("Stock length", "the supplier"),
                RecordRow.Column("Cover", null),
            }),
        };

        // Section 1's rows: Stock length, Cover.
        private const int Bars = 1;
        private const int Stock = 0;
        private const int Cover = 1;

        [Theory]
        [InlineData(".")]
        [InlineData(" ")]
        public void Empty_record_copies_nothing(string group)
        {
            With((store, edits, view) =>
            {
                view.NumberFormat = new NumberFormatInfo { NumberDecimalSeparator = ",", NumberGroupSeparator = group };
                Assert.True(Type(view, Bars, Stock, "9000"));
                Application.DoEvents();
                var cell = view.Record.Grids[Bars].Rows[Stock].Cells[TableRecord.ValueName];
                object Copy() => cell.GetEditedFormattedValue(Stock, DataGridViewDataErrorContexts.Formatting | DataGridViewDataErrorContexts.ClipboardContent);
                Assert.Equal("9" + group + "000", cell.Value);
                Assert.Equal("9000", Copy());
                view.BeginLoading();
                Assert.Equal(string.Empty, cell.Value);
                Assert.Equal(string.Empty, Copy());
            });
        }

        [Fact]
        public void Typing_a_value_and_leaving_the_cell_sends_one_Set_that_the_store_holds()
        {
            With((store, edits, view) =>
            {
                Assert.True(Type(view, Bars, Cover, "75"));

                Assert.Equal(1, store.Calls);
                Assert.Equal(CellValue.FromNumber(75), store.Read(Settings).Snapshot.Rows[0]["Cover"]);
                // The read that follows shows it, in the grid's format.
                Application.DoEvents();
                Assert.Equal(Shown(view, "Cover"), Value(view, Bars, Cover));
                Assert.Equal(CellValue.FromNumber(75), view.Editor.EditorRows[0]["Cover"]);
            });
        }

        [Fact]
        public void A_value_typed_back_sends_nothing()
        {
            With((store, edits, view) =>
            {
                Assert.True(Type(view, Bars, Stock, "12000"));
                Assert.Equal(0, store.Calls);
            });
        }

        [Fact]
        public void A_value_the_check_refuses_keeps_the_editor_open_says_why_and_sends_nothing()
        {
            With((store, edits, view) =>
            {
                // A required number left blank: the platform's check refuses it, as the table's cell would, and moving on
                // (Enter, Tab, an arrow) is held.
                DataGridView grid = view.Record.Grids[Bars];
                Open(grid, Stock, "");
                Assert.False(MoveTo(grid, Cover));
                Assert.True(grid.IsCurrentCellInEditMode);
                Assert.False(string.IsNullOrEmpty(grid.Rows[Stock].Cells[TableRecord.ValueName].ToolTipText));
                Assert.NotNull(grid.Rows[Stock].Tag);
                Assert.Equal(0, store.Calls);

                // Escape takes the value and the words back.
                grid.CancelEdit();
                Assert.True(grid.EndEdit());
                Assert.Null(grid.Rows[Stock].Tag);
                Assert.Equal(Shown(view, "Stock length"), Value(view, Bars, Stock));
                Assert.Equal(0, store.Calls);
            });
        }

        [Fact]
        public void Only_a_value_takes_typing_labels_units_sources_and_fixed_rows_stay_read_only()
        {
            With((store, edits, view) =>
            {
                DataGridView code = view.Record.Grids[0];
                // The fixed row's value is the record's own, never typed into. The record was read before its TableEdits
                // attached, as RebarX does: the value the user enters asks again whether it takes typing.
                code.CurrentCell = code.Rows[1].Cells[TableRecord.ValueName];
                Assert.True(code.Rows[0].Cells[TableRecord.ValueName].ReadOnly);
                Assert.False(code.Rows[1].Cells[TableRecord.ValueName].ReadOnly);
                foreach (DataGridView grid in view.Record.Grids)
                    foreach (string name in new[] { TableRecord.ColumnName, TableRecord.UnitName, TableRecord.SourceName })
                        Assert.All(grid.Rows.Cast<DataGridViewRow>(), r => Assert.True(r.Cells[name].ReadOnly));
                Assert.False(Type(view, 0, 0, "400"));
                Assert.Equal(0, store.Calls);
            });
        }

        [Fact]
        public void A_choice_typed_in_its_own_words_is_sent()
        {
            With((store, edits, view) =>
            {
                Assert.True(Type(view, 0, 1, "Middle first"));
                Assert.Equal(1, store.Calls);
                Assert.Equal(CellValue.FromText("Middle first"), store.Read(Settings).Snapshot.Rows[0]["Ring distribution"]);
            });
        }

        [Fact]
        public void A_table_that_cannot_be_changed_takes_no_typing()
        {
            With((store, edits, view) =>
            {
                view.Editor.SetReadOnly("The workbook is read-only.");
                view.Bind(edits.Current.Tables[Settings.TableId]);
                Assert.True(view.Record.Grids[Bars].Rows[Cover].Cells[TableRecord.ValueName].ReadOnly);
                Assert.False(Type(view, Bars, Cover, "75"));
                Assert.Equal(0, store.Calls);
            });
        }

        [Fact]
        public void A_column_the_page_fills_takes_no_typing_in_the_record()
        {
            // The grid closes a filled column as it closes a derived one (SetFilled, #1333); the record follows.
            With((store, edits, view) =>
            {
                view.SetFilled("Cover");
                // The read that follows fills the record again, as a page's SetFilled comes before its next read.
                view.Bind(edits.Current.Tables[Settings.TableId]);
                DataGridView grid = view.Record.Grids[Bars];
                Assert.True(grid.Rows[Cover].Cells[TableRecord.ValueName].ReadOnly);
                grid.Focus();
                grid.CurrentCell = grid.Rows[Cover].Cells[TableRecord.ValueName];
                Assert.False(grid.BeginEdit(true));
                Assert.False(grid.IsCurrentCellInEditMode);
                Assert.False(Type(view, Bars, Cover, "75"));
                Assert.Equal(0, store.Calls);

                // The other values take typing as before.
                Assert.True(Type(view, Bars, Stock, "12001"));
                Assert.Equal(1, store.Calls);
                Assert.Equal(CellValue.FromNumber(12001), store.Read(Settings).Snapshot.Rows[0]["Stock length"]);
                Assert.Equal(CellValue.FromNumber(50), store.Read(Settings).Snapshot.Rows[0]["Cover"]);
            });
        }

        [Fact]
        public void A_refused_value_closed_without_validating_never_leaves_and_the_row_says_why()
        {
            With((store, edits, view) =>
            {
                DataGridView grid = view.Record.Grids[Bars];
                Open(grid, Stock, "");
                // As when the window closes the editor itself: EndEdit does not validate.
                Assert.True(grid.EndEdit());
                Assert.Equal(0, store.Calls);
                Assert.Equal(Shown(view, "Stock length"), Value(view, Bars, Stock));
                Assert.NotNull(grid.Rows[Stock].Tag);
                Assert.False(string.IsNullOrEmpty(grid.Rows[Stock].Cells[TableRecord.ValueName].ToolTipText));
            });
        }

        [Fact]
        public void A_table_made_read_only_without_a_read_takes_no_typing_in_the_value_the_user_is_on()
        {
            With((store, edits, view) =>
            {
                // As TableEdits follows a read-only workbook: the grid is set read-only and the record is not filled again,
                // so the value keeps the ReadOnly the last read gave it, and only the editor opening says no.
                DataGridView grid = view.Record.Grids[Bars];
                grid.Focus();
                grid.CurrentCell = grid.Rows[Cover].Cells[TableRecord.ValueName];
                Assert.False(grid.CurrentCell.ReadOnly);
                view.Editor.SetReadOnly("The workbook is read-only.");
                Assert.False(grid.BeginEdit(true));
                Assert.False(grid.IsCurrentCellInEditMode);
                Assert.Equal(0, store.Calls);
            });
        }

        [Fact]
        public void A_record_with_no_TableEdits_attached_takes_no_typing()
        {
            // A table with no store stays read-only (#1319): nothing would send what is typed.
            With((store, edits, view) =>
            {
                foreach (DataGridView grid in view.Record.Grids)
                    Assert.All(grid.Rows.Cast<DataGridViewRow>(), r => Assert.True(r.Cells[TableRecord.ValueName].ReadOnly));
                Assert.False(Type(view, Bars, Cover, "75"));
                Assert.False(Type(view, 0, 1, "Middle first"));
                Assert.Equal(0, store.Calls);
            }, attach: false);
        }

        [Fact]
        public void The_same_value_typed_in_other_words_sends_nothing()
        {
            With((store, edits, view) =>
            {
                // Not the text the cell showed, so the grid's commit sees it: the row holds 12000 already (#979).
                Assert.NotEqual("12000.0", Value(view, Bars, Stock));
                Assert.True(Type(view, Bars, Stock, "12000.0"));
                Assert.Equal(0, store.Calls);
                Assert.Equal(CellValue.FromNumber(12000), store.Read(Settings).Snapshot.Rows[0]["Stock length"]);
            });
        }

        [Fact]
        public void A_blank_value_with_a_fallback_opens_empty_and_Enter_keeps_the_blank()
        {
            With((store, edits, view) =>
            {
                DataGridView grid = view.Record.Grids[0];
                // The fallback's choice shows, in italics; the editor opens empty, as the table's does.
                Assert.Equal("Even", Value(view, 0, 1));
                grid.Focus();
                grid.CurrentCell = grid.Rows[1].Cells[TableRecord.ValueName];
                Assert.True(grid.BeginEdit(true));
                Assert.Equal(string.Empty, grid.EditingControl.Text);
                grid.NotifyCurrentCellDirty(true);
                Assert.True(grid.EndEdit());
                Assert.Equal(0, store.Calls);
                Assert.True(store.Read(Settings).Snapshot.Rows[0]["Ring distribution"].IsBlank);
                Assert.Equal("Even", Value(view, 0, 1));
            }, blankRing: true);
        }

        [Fact]
        public void Escape_on_a_blank_value_with_a_fallback_sends_nothing()
        {
            With((store, edits, view) =>
            {
                DataGridView grid = view.Record.Grids[0];
                Open(grid, 1, "Middle first");
                // Escape puts the cell's shown text back: the fallback's word, never typed by the user.
                grid.CancelEdit();
                Assert.True(grid.EndEdit());
                Assert.Equal(0, store.Calls);
                Assert.True(store.Read(Settings).Snapshot.Rows[0]["Ring distribution"].IsBlank);
                Assert.Equal("Even", Value(view, 0, 1));
            }, blankRing: true);
        }

        [Fact]
        public void A_read_while_a_value_is_typed_keeps_what_the_user_typed()
        {
            With((store, edits, view) =>
            {
                DataGridView grid = view.Record.Grids[Bars];
                string before = Value(view, Bars, Cover);
                Open(grid, Cover, "7");
                // Excel changes the cell by hand meanwhile, and the read comes in while the editor is open.
                store.SetCell(Settings.TableId, view.Editor.EditorRows[0].SheetRow, "Cover", CellValue.FromNumber(60));
                edits.Reload();
                view.Bind(edits.Current.Tables[Settings.TableId]);
                Assert.True(grid.IsCurrentCellInEditMode);
                Assert.Equal("7", grid.EditingControl.Text);
                // The read shows once the editor closes.
                Assert.Equal(before, Value(view, Bars, Cover));
                Assert.Equal(0, store.Calls);

                Assert.True(grid.EndEdit());
                Assert.Equal(1, store.Calls);
                Assert.Equal(CellValue.FromNumber(7), store.Read(Settings).Snapshot.Rows[0]["Cover"]);
            });
        }

        [Fact]
        public void A_read_with_no_row_while_a_value_is_typed_drops_the_edit_and_sends_nothing()
        {
            With((store, edits, view) =>
            {
                DataGridView grid = view.Record.Grids[Bars];
                Open(grid, Cover, "75");
                // The Settings row deleted by hand in Excel while the user types in the window.
                TableEditorRow row = view.Editor.EditorRows[0];
                store.DeleteRows(Settings, new[] { new RowRef(row.Key, row.SheetRow) });
                int calls = store.Calls;
                edits.Reload();
                view.Bind(edits.Current.Tables[Settings.TableId]);
                Assert.False(grid.IsCurrentCellInEditMode);
                grid.CancelEdit();
                Assert.True(grid.EndEdit());
                Assert.Equal(calls, store.Calls);
                Assert.Equal(string.Empty, Value(view, Bars, Cover));
                Assert.True(grid.Rows[Cover].Cells[TableRecord.ValueName].ReadOnly);
            });
        }

        [Fact]
        public void A_read_starting_while_a_value_is_typed_drops_the_edit_and_sends_nothing()
        {
            With((store, edits, view) =>
            {
                DataGridView grid = view.Record.Grids[Bars];
                Open(grid, Cover, "75");
                view.BeginLoading();
                Assert.False(grid.IsCurrentCellInEditMode);
                grid.CancelEdit();
                Assert.True(grid.EndEdit());
                Assert.Equal(0, store.Calls);
                Assert.Equal(string.Empty, Value(view, Bars, Cover));
                // The read that ends the load shows the row again, unchanged.
                view.Bind(edits.Current.Tables[Settings.TableId]);
                Assert.Equal(Shown(view, "Cover"), Value(view, Bars, Cover));
                Assert.Equal(0, store.Calls);
            });
        }

        private static readonly NumberFormatInfo English = CultureInfo.InvariantCulture.NumberFormat;
        private static readonly NumberFormatInfo German = CultureInfo.GetCultureInfo("de-DE").NumberFormat;

        [Fact]
        public void Excel_signs_at_paste_apply_to_an_open_record_value()
        {
            With((store, edits, view) =>
            {
                view.NumberFormat = English;
                DataGridView grid = view.Record.Grids[Bars];
                Open(grid, Cover, "9.87");
                view.NumberFormat = German;
                view.Record.ReadClipboard = () => "1,234";
                var box = Assert.IsAssignableFrom<TextBox>(grid.EditingControl);
                box.SelectAll();
                Paste(box);
                Assert.True(MoveTo(grid, Stock));
                Assert.Equal(CellValue.FromNumber(1.234), store.Read(Settings).Snapshot.Rows[0]["Cover"]);
            });
        }

        [Fact]
        public void A_number_the_new_signs_refuse_in_an_open_record_value_says_why()
        {
            With((store, edits, view) =>
            {
                view.NumberFormat = English;
                DataGridView grid = view.Record.Grids[Bars];
                Open(grid, Cover, "9.87");
                view.NumberFormat = German;
                view.Record.ReadClipboard = () => "1.23";
                var box = Assert.IsAssignableFrom<TextBox>(grid.EditingControl);
                DataGridViewCell value = grid.CurrentCell;
                string tip = value.ToolTipText;
                Paste(box);
                Assert.Equal("9.87", box.Text);
                Assert.Equal("Error: 'Cover' needs a number, not the text '1.23'.", value.ToolTipText);
                view.Record.ReadClipboard = () => "1,5";
                box.SelectAll();
                Paste(box);
                Assert.Equal("1.5", box.Text);
                Assert.Equal(tip, value.ToolTipText);
            });
        }

        // Excel's signs change while the window is behind it, and the window takes them as the user comes back (#2076).
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_value_being_typed_when_Excel_s_signs_change_is_read_with_the_signs_it_was_typed_in(bool read)
        {
            With((store, edits, view) =>
            {
                view.NumberFormat = English;
                Assert.True(Type(view, Bars, Stock, "12000.5"));
                Application.DoEvents();
                DataGridView grid = view.Record.Grids[Bars];
                Open(grid, Cover, "1.234");

                view.NumberFormat = German;
                // A read that comes meanwhile leaves the value being typed as it is.
                if (read) view.Bind(edits.Current.Tables[Settings.TableId]);
                Application.DoEvents();
                Assert.Equal("1.234", grid.EditingControl.Text);
                Assert.True(MoveTo(grid, Stock));
                Assert.Equal(CellValue.FromNumber(1.234), store.Read(Settings).Snapshot.Rows[0]["Cover"]);

                // The value is closed: the record takes Excel's new signs, and shows every number with them.
                Application.DoEvents();
                Assert.Same(German, view.NumberFormat);
                Assert.Equal("1,234", Value(view, Bars, Cover));
                Assert.Equal("12.000,5", Value(view, Bars, Stock));
            });
        }

        /// <summary>The separator between the thousands is shown alone: the box opens with the plain number and a copy gives it (#1395).</summary>
        [Fact]
        public void A_number_opens_and_copies_without_its_separator()
        {
            With((store, edits, view) =>
            {
                view.NumberFormat = English;
                foreach (string typed in new[] { "9000", "9,000" })
                {
                    Assert.True(Type(view, Bars, Stock, "12000"));
                    Assert.True(Type(view, Bars, Stock, typed));
                    Assert.Equal(CellValue.FromNumber(9000), store.Read(Settings).Snapshot.Rows[0]["Stock length"]);
                }
                Application.DoEvents();
                DataGridView grid = view.Record.Grids[Bars];
                Assert.Equal("9,000", Value(view, Bars, Stock));
                DataGridViewCell cell = grid.Rows[Stock].Cells[TableRecord.ValueName];
                Assert.Equal("9000", cell.GetEditedFormattedValue(Stock, DataGridViewDataErrorContexts.Formatting | DataGridViewDataErrorContexts.ClipboardContent));
                grid.CurrentCell = cell;
                Assert.True(grid.BeginEdit(true));
                Assert.Equal("9000", grid.EditingControl.Text);
                Assert.True(grid.EndEdit());
                Assert.Equal("9,000", Value(view, Bars, Stock));
            });
        }

        [Fact]
        public void A_value_opened_after_Excel_s_signs_changed_opens_with_the_new_signs()
        {
            With((store, edits, view) =>
            {
                view.NumberFormat = English;
                Assert.True(Type(view, Bars, Cover, "1.234"));
                Application.DoEvents();
                Assert.Equal("1.234", Value(view, Bars, Cover));

                view.NumberFormat = German;
                // The user changes the last digit of what the field shows.
                DataGridView grid = view.Record.Grids[Bars];
                string shown = Value(view, Bars, Cover);
                Open(grid, Cover, shown.Substring(0, shown.Length - 1) + "5");
                Assert.True(grid.EndEdit());
                Assert.Equal(CellValue.FromNumber(1.235), store.Read(Settings).Snapshot.Rows[0]["Cover"]);
                Assert.Equal("1,234", shown);
            });
        }

        [Fact]
        public void A_value_the_check_refused_is_still_refused_after_Excel_s_signs_change()
        {
            With((store, edits, view) =>
            {
                view.NumberFormat = English;
                DataGridView grid = view.Record.Grids[Bars];
                Open(grid, Cover, "1,23");
                Assert.False(MoveTo(grid, Stock));

                view.NumberFormat = German;
                Assert.False(MoveTo(grid, Stock));
                Assert.Equal(0, store.Calls);

                // Focus leaves: the value goes back, and taking the new signs leaves the words that say why.
                Assert.True(grid.EndEdit());
                string why = grid.Rows[Cover].Cells[TableRecord.ValueName].ToolTipText;
                Assert.NotEqual(string.Empty, why);
                Application.DoEvents();
                Assert.Same(German, view.NumberFormat);
                Assert.Equal(why, grid.Rows[Cover].Cells[TableRecord.ValueName].ToolTipText);
                Assert.NotNull(grid.Rows[Cover].Tag);
                Assert.Equal(0, store.Calls);
            });
        }

        // ---------------------------------------------------------------------------------------------------------------

        private static void Open(DataGridView grid, int row, string text)
        {
            grid.Focus();
            grid.CurrentCell = grid.Rows[row].Cells[TableRecord.ValueName];
            Assert.True(grid.BeginEdit(true));
            grid.EditingControl.Text = text;
            grid.NotifyCurrentCellDirty(true);
        }

        // Moves to another value, as Enter or an arrow does: false when the grid held the cell.
        private static bool MoveTo(DataGridView grid, int row)
        {
            try
            {
                grid.CurrentCell = grid.Rows[row].Cells[TableRecord.ValueName];
            }
            catch (InvalidOperationException)
            {
                return false;
            }
            return grid.CurrentCell.RowIndex == row;
        }

        /// <summary>
        /// Types into a record value and commits it, as Enter does: false when the editor did not open, or the value was
        /// refused and the editor stays open.
        /// </summary>
        private static bool Type(TableView view, int section, int row, string text)
        {
            DataGridView grid = view.Record.Grids[section];
            grid.Focus();
            grid.CurrentCell = grid.Rows[row].Cells[TableRecord.ValueName];
            if (!grid.BeginEdit(true)) return false;
            grid.EditingControl.Text = text;
            grid.NotifyCurrentCellDirty(true);
            return grid.EndEdit();
        }

        private static string Value(TableView view, int section, int row) =>
            view.Record.Grids[section].Rows[row].Cells[TableRecord.ValueName].Value as string;

        // What the table's grid shows for its first row's column.
        private static string Shown(TableView view, string header)
        {
            int column = view.Editor.Columns[header].Index;
            return view.Editor.FormatCell(column, 0, view.Editor.Rows[0].Cells[column].Value, new DataGridViewCellStyle()).Value as string;
        }

        // isOld: the table was made before the unit's column.
        private static void WithProjection(Action<InMemoryTableStore, TableView, TableSchema, CellValue[]> act, bool show = false, bool isOld = false) => Sta.Run(() =>
        {
            var schema = new TableSchema("settings", "Settings", new string[0], new[]
            {
                new ColumnSpec("Projection", ColumnType.Number, false, unit: "d", nonNumericWarning: "Type a number."),
                new ColumnSpec("Cover", ColumnType.Number, false, unit: "mm"),
                new ColumnSpec("Projection unit", ColumnType.Choice, false, choices: new[] { "d", "mm" }),
            }, new TableSheetLayout("Settings"));
            var grouped = new[] { new RecordSection("Units", null, new[]
            {
                RecordRow.Column("Projection", null, unitHeader: "Projection unit"),
                RecordRow.Column("Cover", null),
            }) };
            var values = new[] { CellValue.FromNumber(40), CellValue.FromNumber(50), CellValue.FromText("d") };
            WithTable(schema, grouped, values, (store, edits, view) =>
            {
                if (isOld)
                {
                    store.Remove(schema.TableId);
                    store.Add(schema.TableId, schema.DefaultName, TableSheetLayout.HeaderRow, new[] { "Projection", "Cover" }, new[] { values.Take(2).ToArray() });
                    edits.Reload();
                    view.Bind(edits.Current.Tables[schema.TableId]);
                }
                act(store, view, schema, values);
            }, show: show);
        });

        private static void BindLegacyProjection(TableView view, TableSchema schema, CellValue[] values)
        {
            var legacy = new InMemoryTableStore(TextHasher.Instance);
            legacy.Add(schema.TableId, schema.DefaultName, TableSheetLayout.HeaderRow, new[] { "Projection", "Cover" },
                       new[] { values.Take(2).ToArray() });
            view.Bind(legacy.Read(schema).Snapshot);
        }

        [Fact]
        public void Picking_a_unit_updates_only_the_choice_and_survives_a_read()
        {
            WithProjection((store, view, schema, values) =>
            {
                Application.DoEvents();
                DataGridView grid = view.Record.Grids.Single();
                grid.DataError += (s, e) => e.ThrowException = true;
                var unit = Assert.IsAssignableFrom<DataGridViewComboBoxCell>(grid.Rows[0].Cells["Unit"]);
                Assert.Equal(DataGridViewComboBoxDisplayStyle.DropDownButton, unit.DisplayStyle);
                Assert.True(grid.Rows[1].Cells["Unit"].ReadOnly);
                Assert.Equal(TableGoTo.Shown, view.GoTo(mbi.platform.TableEntities.Column(schema.TableId, "Projection unit")));
                Assert.Same(unit, grid.CurrentCell);
                Assert.False(unit.ReadOnly);
                Assert.True(grid.BeginEdit(false));
                var list = Assert.IsAssignableFrom<ComboBox>(grid.EditingControl);
                list.SelectedIndex = 1;
                grid.NotifyCurrentCellDirty(true);
                grid.EndEdit();
                Assert.Equal(1, store.Calls);
                var read = store.Read(schema).Snapshot;
                Assert.Equal(CellValue.FromText("mm"), read.Rows[0]["Projection unit"]);
                Assert.Equal(CellValue.FromNumber(40), read.Rows[0]["Projection"]);
                view.Bind(read);
                Assert.Equal("mm", unit.Value);
                BindLegacyProjection(view, schema, values);
                Assert.Equal("d", unit.Value);
                Assert.False(unit.ReadOnly);
                Assert.Equal("Projection unit", unit.ToolTipText);
                Assert.Equal(1, store.Calls);
            });
        }

        // The user was sent to Excel to add the column by hand (#2643).
        [Fact]
        public void Picking_a_unit_in_a_table_made_before_it_brings_its_column()
        {
            WithProjection((store, view, schema, values) =>
            {
                Application.DoEvents();
                DataGridView grid = view.Record.Grids.Single();
                var unit = Assert.IsAssignableFrom<DataGridViewComboBoxCell>(grid.Rows[0].Cells["Unit"]);
                Assert.Equal("d", unit.Value);
                Assert.Equal(TableGoTo.Shown, view.GoTo(mbi.platform.TableEntities.Column(schema.TableId, "Projection unit")));
                Assert.Same(unit, grid.CurrentCell);
                Assert.True(grid.BeginEdit(false));
                Assert.IsAssignableFrom<ComboBox>(grid.EditingControl).SelectedIndex = 1;
                grid.NotifyCurrentCellDirty(true);
                grid.EndEdit();

                TableSnapshot read = store.Read(schema).Snapshot;
                Assert.Equal(new[] { "Projection", "Cover", "Projection unit" }, read.Headers);
                Assert.Equal(new[] { CellValue.FromNumber(40), CellValue.FromNumber(50), CellValue.FromText("mm") }, read.Headers.Select(h => read.Rows[0][h]));
                view.Bind(read);
                Assert.Equal(("mm", false), (unit.Value, unit.ReadOnly));
            }, isOld: true);
        }

        /// <summary>
        /// One Settings row in an in-memory store, read by a service, shown as its record in a window table that is never
        /// shown, attached to the service after the first read, as RebarX attaches it (<paramref name="attach"/> false: never
        /// attached). The handles are made, so a post runs at the next DoEvents. <paramref name="blankRing"/> stores the ring
        /// distribution blank, with "Even" as its fallback; <paramref name="show"/> shows the form.
        /// </summary>
        private static void With(Action<InMemoryTableStore, EditService, TableView> act, bool attach = true, bool blankRing = false, bool show = false) =>
            // A choice's list box takes text only on Windows' own kind of UI thread.
            Sta.Run(() => Open(act, attach, blankRing, show));

        private static void Open(Action<InMemoryTableStore, EditService, TableView> act, bool attach, bool blankRing, bool show)
        {
            CellValue ring = blankRing ? CellValue.Empty : CellValue.FromText("Even");
            WithTable(Settings, Sections, new[] { CellValue.FromNumber(12000), CellValue.FromNumber(50), ring }, act, attach, blankRing, show);
        }

        private static void WithTable(TableSchema schema, RecordSection[] sections, CellValue[] values,
                                      Action<InMemoryTableStore, EditService, TableView> act, bool attach = true, bool blankRing = false, bool show = false)
        {
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add(schema.TableId, schema.DefaultName, TableSheetLayout.HeaderRow, schema.Columns.Select(c => c.Header).ToArray(), new[] { values });
            var edits = new EditService(new[] { schema }, store, TextHasher.Instance);
            edits.Reload();
            using (var window = new TestWindow())
            using (var view = new WindowView(window, Light, new DrawnFrameTests.FakeApi(), new FakeControlThemeApi()))
            {
                IntPtr unused = window.Handle;
                window.SetContent(view.Root);
                TableView table = view.CreateTable(schema);
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(900, 600) })
                {
                    table.Dock = DockStyle.Fill;
                    form.Controls.Add(table);
                    if (blankRing) table.SetFallback(new BlankFallback("Ring distribution", r => CellValue.FromText("Even"), "From Preferences"));
                    table.ShowAsRecord(sections);
                    IntPtr made = form.Handle;
                    IntPtr own = table.Handle;
                    IntPtr record = table.Record.Handle;
                    foreach (DataGridView grid in table.Record.Grids) { IntPtr g = grid.Handle; }
                    table.Bind(edits.Current.Tables[schema.TableId]);
                    // Shown, so that the focus moves as it does for the user (TableRecordTypingTests.Keys.cs).
                    if (show)
                    {
                        form.Show();
                        Application.DoEvents();
                    }
                    if (!attach)
                    {
                        act(store, edits, table);
                        return;
                    }
                    using (TableEdits.Attach(table, edits, schema.TableId))
                    {
                        act(store, edits, table);
                    }
                }
            }
        }

        private sealed class FakeControlThemeApi : IControlThemeApi
        {
            public void SetDarkParts(IntPtr hwnd, bool dark)
            {
            }

            public void SetDarkField(IntPtr hwnd, bool dark)
            {
            }
        }

        // A real hidden owner, never shown, as TableEditsTests' window.
        private sealed class TestWindow : ShellWindow
        {
            private readonly Form _owner;

            public TestWindow() : this(new Form { ShowInTaskbar = false })
            {
            }

            private TestWindow(Form owner) : base(new Platform.Tests.Hosting.FakeShellWindowApi(), owner.Handle, 600, 400)
            {
                _owner = owner;
            }

            protected override void Dispose(bool disposing)
            {
                base.Dispose(disposing);
                if (disposing) _owner.Dispose();
            }

            protected override void ShowCore(IWin32Window owner)
            {
            }
        }
    }
}

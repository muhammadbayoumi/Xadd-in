using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.window;
using Oxygen.Tokens;
using Platform.Tests.Editing;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// <see cref="TableEditor.RecomputeDerived"/> (#1378 part 2, the study's row 18): a derived column whose values follow
    /// something outside its table takes them again, and is fitted to them, while the table itself did not change. No window
    /// is shown: a form's handle is made, and nothing is drawn on screen.
    /// </summary>
    public class TableEditorRecomputeTests
    {
        private static readonly TableSchema Piles = new TableSchema("piles", "Piles", new[] { "Pile" }, new[]
        {
            new ColumnSpec("Pile", ColumnType.Text, true),
            new ColumnSpec("Length", ColumnType.Number, false),
        }, new TableSheetLayout("Piles"));

        // Something outside the table, such as another table the window reads.
        private string _outside = "1";

        [Fact]
        public void A_derived_column_takes_a_value_that_changed_outside_its_table_and_is_fitted_to_it()
        {
            With(editor =>
            {
                editor.AddDerived(Outside());
                editor.Bind(PilesRead());
                int narrow = editor.Columns["Outside"].Width;
                _outside = "a value far wider than its header";

                Assert.Equal(CellValue.FromText("1"), Value(editor, 0));   // nothing computes it again on its own
                editor.RecomputeDerived();

                Assert.Equal(new[] { CellValue.FromText(_outside), CellValue.FromText(_outside) }, new[] { Value(editor, 0), Value(editor, 1) });
                Assert.True(editor.Columns["Outside"].Width > narrow, "Fitted to the new value: " + editor.Columns["Outside"].Width + " > " + narrow);
            });
        }

        [Fact]
        public void A_recompute_fits_the_derived_columns_alone_and_leaves_a_width_the_user_gave()
        {
            // #1607's gate, performance SHOULD-1: only the derived columns took new values, so only they are fitted again,
            // and a column the user widened by hand keeps its width. The key column keeps the width it was given. The columns
            // the grid scrolls fill its width (#1377 task 3, record row 13), so the width given to one of them is its share of
            // the grid's: Windows takes it from the filling columns after it, and keeps it as the column's fill weight.
            With(editor =>
            {
                editor.AddDerived(Outside());
                editor.Bind(PilesRead());
                editor.Columns["Pile"].Width = 300;
                editor.Columns["Length"].Width = 300;
                Assert.Equal(300, editor.Columns["Length"].Width);
                float share = editor.Columns["Length"].FillWeight;
                int narrow = editor.Columns["Outside"].Width;
                _outside = "a value far wider than its header";

                editor.RecomputeDerived();

                Assert.Equal(300, editor.Columns["Pile"].Width);
                Assert.Equal(share, editor.Columns["Length"].FillWeight);
                Assert.True(editor.Columns["Outside"].Width > narrow, "Fitted to the new value: " + editor.Columns["Outside"].Width + " > " + narrow);
            });
        }

        [Fact]
        public void Before_a_bind_and_under_the_skeleton_nothing_is_computed_or_fitted()
        {
            With(editor =>
            {
                int calls = 0;
                editor.AddDerived(new DerivedColumn("Outside", "Length", rows =>
                {
                    calls++;
                    return rows.Select(r => CellValue.FromText(_outside)).ToList();
                }));
                int unbound = editor.Columns["Outside"].Width;
                editor.RecomputeDerived();
                Assert.Equal(0, calls);
                Assert.Equal(unbound, editor.Columns["Outside"].Width);

                _outside = "a value far wider than its header";
                editor.Bind(PilesRead());
                int bound = calls;
                int wide = editor.Columns["Outside"].Width;
                editor.BeginLoading();
                editor.RecomputeDerived();

                // The skeleton keeps the columns as they were: fitted to no row, each would shrink to its header.
                Assert.Equal(bound, calls);
                Assert.Equal(wide, editor.Columns["Outside"].Width);
            });
        }

        [Fact]
        public void An_editor_with_no_derived_column_is_left_as_it_is()
        {
            // The key column keeps a width it was given; Length, the one column the grid scrolls, fills the rest of the grid's
            // width (#1377 task 3), so no width given to it would stay.
            With(editor =>
            {
                editor.Bind(PilesRead());
                editor.Columns["Pile"].Width = 300;
                editor.RecomputeDerived();
                Assert.Equal(300, editor.Columns["Pile"].Width);
            });
        }

        private DerivedColumn Outside() =>
            new DerivedColumn("Outside", "Length", rows => rows.Select(r => CellValue.FromText(_outside)).ToList());

        private static CellValue Value(TableEditor editor, int row) => (CellValue)editor.Rows[row].Cells["Outside"].Value;

        private static TableSnapshot PilesRead()
        {
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add(Piles.TableId, Piles.DefaultName, TableSheetLayout.HeaderRow, Piles.Columns.Select(c => c.Header).ToArray(), new[]
            {
                new[] { CellValue.FromText("A-01"), CellValue.FromNumber(12) },
                new[] { CellValue.FromText("A-02"), CellValue.FromNumber(14) },
            });
            return store.Read(Piles).Snapshot;
        }

        // An editor in a form whose handle is made, never shown; a cell's data error fails the test (#898).
        private static void With(Action<TableEditor> act)
        {
            var errors = new List<Exception>();
            // Leave room for the manual 300 px width within the key's 30% limit (#1850).
            using (var form = new Form { ShowInTaskbar = false, ClientSize = new Size(1050, 400) })
            using (var editor = new TableEditor(Piles, TableEditorColours.From(PackRegistry.ClayLight)) { Dock = DockStyle.Fill })
            {
                editor.DataError += (s, e) =>
                {
                    errors.Add(e.Exception);
                    e.ThrowException = false;
                };
                form.Controls.Add(editor);
                IntPtr unused = form.Handle;
                unused = editor.Handle;
                act(editor);
            }
            Assert.Empty(errors);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.window;
using Oxygen.Tokens;

namespace Platform.Tests
{
    internal sealed class Hasher : IContentHasher
    {
        public string Sha256Hex(string text) => text;
    }

    internal static class Program
    {
        private static int _handles;

        private static CellValue T(string s) => CellValue.FromText(s);
        private static CellValue N(double d) => CellValue.FromNumber(d);

        private static void Main()
        {
            // 1. Pile types, keyed by Type: P2's row is current; P2 is renamed P4 in the sheet, and live follow reads it.
            var types = new TableSchema("pileTypes", "PileTypes", new[] { "Type" }, new[]
            {
                new ColumnSpec("Type", ColumnType.Text, true),
                new ColumnSpec("Diameter", ColumnType.Number, true),
            }, new TableSheetLayout("Pile types"));
            Run("rename P2 to P4 in the sheet (live follow)", types, new[] { "Type", "Diameter" },
                new[] { new[] { T("P1"), N(800) }, new[] { T("P2"), N(1000) }, new[] { T("P3"), N(1200) } },
                "P2", "Type", store => store.SetCell(types.TableId, TableSheetLayout.HeaderRow + 2, "Type", T("P4")));

            // 2. The same, P2's mark cleared.
            Run("clear P2's mark in the sheet (live follow)", types, new[] { "Type", "Diameter" },
                new[] { new[] { T("P1"), N(800) }, new[] { T("P2"), N(1000) }, new[] { T("P3"), N(1200) } },
                "P2", "Type", store => store.SetCell(types.TableId, TableSheetLayout.HeaderRow + 2, "Type", CellValue.Empty));

            // 3. Piles, keyed by Pile: B-02 (type P3) is current; another pile's Easting changes in the sheet. This is the
            //    view of a page not in front, read again by live follow.
            var piles = new TableSchema("piles", "Piles", new[] { "Pile" }, new[]
            {
                new ColumnSpec("Pile", ColumnType.Text, true),
                new ColumnSpec("Type", ColumnType.Text, true),
                new ColumnSpec("Easting", ColumnType.Number, true),
            }, new TableSheetLayout("Piles"));
            Run("another pile's Easting changed in the sheet (live follow)", piles, new[] { "Pile", "Type", "Easting" },
                new[] { new[] { T("A-01"), T("P1"), N(1) }, new[] { T("B-01"), T("P2"), N(2) }, new[] { T("B-02"), T("P3"), N(3) } },
                "B-02", "Pile", store => store.SetCell(piles.TableId, TableSheetLayout.HeaderRow + 1, "Easting", N(5)));

            Console.WriteLine("window handles made: " + _handles);
        }

        private static void Run(string name, TableSchema schema, string[] headers, CellValue[][] rows, string currentKey,
                                string column, Action<InMemoryTableStore> handEdit)
        {
            Console.WriteLine("== " + name);
            var store = new InMemoryTableStore(new Hasher());
            store.Add(schema.TableId, schema.DefaultName, TableSheetLayout.HeaderRow, headers, rows);
            var edits = new EditService(new[] { schema }, store, new Hasher());
            edits.Reload();
            using (var view = new TableView(schema, WindowTheme.From(PackRegistry.ClayLight), 144, null))
            {
                view.HandleCreated += (s, e) => _handles++;
                view.Editor.HandleCreated += (s, e) => _handles++;
                view.Bind(edits.Current.Tables[schema.TableId]);
                DataGridView grid = view.Editor;
                DataGridViewRow at = grid.Rows.Cast<DataGridViewRow>().First(r => (r.Tag as TableEditorRow)?.Key == currentKey);
                DataGridViewColumn col = grid.Columns.Cast<DataGridViewColumn>().FirstOrDefault(c => c.Visible && c.Name == column)
                                         ?? grid.Columns.Cast<DataGridViewColumn>().First(c => c.Visible);
                grid.CurrentCell = at.Cells[col.Index];
                Console.WriteLine("   current before: " + Show(view.CurrentRow));

                var raised = new List<string>();
                view.CurrentRowChanged += (s, e) => raised.Add(Show(view.CurrentRow));
                // As TableEdits.OnModelChanged does: the rekeys now, then the read bound (posted there; here at once).
                edits.ModelChanged += (s, change) =>
                {
                    Console.WriteLine("   ModelChanged: tables " + string.Join(",", change.Tables) + "; rekeyed "
                                      + (change.Rekeyed.Count == 0 ? "none" : string.Join(",", change.Rekeyed.Select(k => k.OldKey + "->" + k.NewKey))));
                    if (change.Rekeyed.Count > 0) view.Editor.Rekey(change.Rekeyed);
                    view.Bind(edits.Current.Tables[schema.TableId]);
                };
                handEdit(store);
                edits.MarkChanged(ChangeOrigin.Manual, schema.TableId);
                edits.ReadChanged();
                Console.WriteLine("   CurrentRowChanged raised " + raised.Count + "x: " + string.Join(" , ", raised));
                Console.WriteLine("   current after: " + Show(view.CurrentRow));
            }
        }

        private static string Show(TableEditorRow row) =>
            row == null ? "null" : "key '" + row.Key + "' at sheet row " + row.SheetRow;
    }
}

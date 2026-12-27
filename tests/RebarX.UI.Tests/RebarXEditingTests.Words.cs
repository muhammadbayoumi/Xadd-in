using System.Linq;
using System.Windows.Forms;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using Xunit;

namespace RebarX.UI.Tests
{
    public partial class RebarXEditingTests
    {
        [Fact]
        public void No_page_shows_a_placeholder()
        {
            var rows = TwoTypesRows();
            rows[PileTables.Types][0] = Sheet.Row("P1", 1200, null, 18000, null);
            var missing = ColumnWordsTests.Columns().ToList();
            void Check(Rig rig, string page)
            {
                foreach (var view in rig.Open(page))
                {
                    var grid = Grid(view);
                    foreach (var table in Descendants(view).OfType<DataGridView>())
                    foreach (DataGridViewRow row in table.Rows)
                    foreach (DataGridViewCell cell in row.Cells)
                    {
                        if (cell.OwningColumn == grid.DeleteColumn) continue;
                        Assert.DoesNotContain("words pending", cell.ToolTipText);
                        if (table == grid)
                            missing.Remove((grid.Schema.TableId, cell.OwningColumn.Name, cell.ToolTipText));
                    }
                }
                foreach (var choice in Descendants(rig.Form).OfType<ChoiceRow>())
                    Assert.DoesNotContain("words pending", choice.AccessibilityObject.Description ?? "");
            }

            // First give P1 a Settings Cover to inherit, then leave only Stock length typed.
            With(new Store(rows), rig => Check(rig, RebarXContent.PileTypesPage));
            rows[PileTables.Settings] = new[] { Sheet.Row(12000) };
            With(new Store(rows), rig =>
            {
                Check(rig, RebarXContent.PileTypesPage);
                Check(rig, RebarXContent.CagePage);
                Check(rig, RebarXContent.PilesPage);
                Check(rig, RebarXContent.PileCapsPage);
                Check(rig, RebarXContent.SettingsPage);
            });
            Assert.Empty(missing);
        }
    }
}

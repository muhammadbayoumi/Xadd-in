using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.gallery;
using mbi.platform.drawing;
using mbi.platform.window;
using Xunit;

namespace Gallery.Tests
{
    /// <summary>
    /// RebarX's "data" states (#1357 part 2) are the window as Excel's user has it: every input page's tables take data
    /// (their «*» row is on, which RebarX turns on only for a table it can write), and the Drawing tab's states open the
    /// pane, on its drawings or on Sheet 2. The read-only states, given no store, keep no «*» row, so neither kind turns
    /// into the other unseen.
    /// </summary>
    public class RebarXScenarioTests
    {
        private static readonly Point OffScreen = new Point(-20000, -20000);

        [Theory]
        [InlineData("clay-light-data-pile-types")]
        [InlineData("clay-light-data-cage")]
        [InlineData("clay-light-data-piles")]
        [InlineData("clay-light-data-pile-caps")]
        [InlineData("clay-light-data-new-pile-types")]
        [InlineData("clay-light-data-new-cage")]
        [InlineData("clay-dark-data-cage")]
        public void A_data_state_takes_data_in_every_table(string state)
        {
            With(state, form =>
            {
                TableView[] tables = Descendants(form).OfType<TableView>().ToArray();
                Assert.NotEmpty(tables);
                Assert.All(tables, table => Assert.True(table.ShowNewRowLine, state));
            });
        }

        [Theory]
        [InlineData("clay-light-pile-types")]
        [InlineData("clay-light-cage")]
        public void A_read_only_state_takes_none(string state)
        {
            With(state, form =>
            {
                TableView[] tables = Descendants(form).OfType<TableView>().ToArray();
                Assert.NotEmpty(tables);
                Assert.All(tables, table => Assert.False(table.ShowNewRowLine, state));
            });
        }

        [Fact]
        public void The_drawing_states_open_the_pane_on_the_drawings_and_on_Sheet_2()
        {
            With("clay-light-data-drawing", form =>
            {
                Assert.Contains(Descendants(form).OfType<DrawingCanvas>(), canvas => canvas.Visible);
                Assert.Contains(Descendants(form).OfType<RadioButton>(), view => view.Text == "Elevation and sections" && view.Checked);
            });
            With("clay-light-data-sheet-2", form =>
            {
                Assert.Contains(Descendants(form).OfType<DrawingCanvas>(), canvas => canvas.Visible);
                Assert.Contains(Descendants(form).OfType<RadioButton>(), view => view.Text == "Sheet 2" && view.Checked);
            });
        }

        // The state built, shown off the screen and settled, as the catalogue's own tests do (ScenarioTests).
        private static void With(string state, Action<Form> check)
        {
            Scenario scenario = ScenarioCatalog.All.Single(s => s.Id == RebarXScenarios.Surface + " / " + state);
            Sta.Run(() =>
            {
                Form form = ScenarioHost.Build(scenario, scenario.Sizes[0]);
                try
                {
                    ScenarioHost.ShowAt(form, OffScreen, null);
                    ScenarioHost.Settle(scenario, form, ScenarioHost.SettleBound);
                    check(form);
                }
                finally
                {
                    ScenarioHost.Close(form);
                }
            });
        }

        private static IEnumerable<Control> Descendants(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                yield return child;
                foreach (Control grandchild in Descendants(child)) yield return grandchild;
            }
        }
    }
}

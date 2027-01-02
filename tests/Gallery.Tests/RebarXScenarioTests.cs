using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.gallery;
using mbi.platform.drawing;
using mbi.platform.hosting;
using mbi.platform.window;
using Oxygen.Tokens;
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
        [InlineData("clay-light-data-title-block")]
        [InlineData("clay-light-data-new-pile-types")]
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
        [InlineData("clay-light-title-block")]
        public void A_read_only_state_takes_none(string state)
        {
            With(state, form =>
            {
                TableView[] tables = Descendants(form).OfType<TableView>().ToArray();
                Assert.NotEmpty(tables);
                Assert.All(tables, table => Assert.False(table.ShowNewRowLine, state));
                // With no host's result sheets, Calculate cannot run.
                Assert.False(Calculate(form).Enabled, state);
            });
        }

        [Theory]
        [InlineData("clay-light-data-schedule")]
        public void A_result_page_takes_no_data(string state)
        {
            // Bar schedule shows Calculate's output (#1097): its table shows the samples' schedule and, even in a data state,
            // has no «*» row, as its view is never joined to the edits.
            With(state, form =>
            {
                TableView schedule = Assert.Single(Descendants(form).OfType<TableView>(),
                                                   table => table.Controls.OfType<TableEditor>().Single().Schema.TableId == "RebarX_BBS");
                Assert.False(schedule.ShowsEmpty, state);
                Assert.False(schedule.ShowNewRowLine, state);
            });
        }

        [Theory]
        [InlineData("clay-light-data-pile-types")]
        [InlineData("clay-light-data-new-cage")]
        public void A_data_state_can_Calculate_as_in_Excel(string state)
        {
            // #1375's gate: Excel's host gives RebarX its result sheets, so Calculate is active while the tables read are usable.
            With(state, form => Assert.True(Calculate(form).Enabled, state));
        }

        [Theory]
        [InlineData("clay-light-data-new-pile-types", true)]
        [InlineData("clay-light-data-new-title-block", true)]
        [InlineData("clay-light-data-pile-types", false)]
        [InlineData("clay-light-data-cage", false)]
        public void A_new_workbook_shows_every_table_empty_and_the_samples_none(string state, bool empty)
        {
            With(state, form =>
            {
                TableView[] tables = Descendants(form).OfType<TableView>().ToArray();
                Assert.NotEmpty(tables);
                Assert.All(tables, table => Assert.Equal(empty, table.ShowsEmpty));
            });
        }

        [Fact]
        public void A_new_workbooks_Cage_shows_its_own_page_with_one_button()
        {
            // #1885: Cage never shows Pile types' table; with no type its page offers the first one, once.
            With("clay-light-data-new-cage", form =>
            {
                Assert.DoesNotContain(Descendants(form).OfType<TableView>(), table => table.Visible);
                Assert.Single(Descendants(form).OfType<Button>(), button => button.Visible && button.Text == "Add pile type");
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
                Assert.Contains(Descendants(form).OfType<RadioButton>(), view => view.Text == "Sheet 1" && view.Checked);
            });
        }

        [Fact]
        public void The_drawing_canvases_are_the_windows_in_its_pack_and_at_its_DPI()
        {
            // #1375's gate: the gallery's context made bare canvases, which drew Clay dark on Clay light's paper at 96 DPI;
            // the window's own (WindowView.CreateCanvas) take its theme's palette and its DPI, as in Excel.
            With("clay-dark-data-drawing", form =>
            {
                DrawingCanvas[] canvases = Descendants(form).OfType<DrawingCanvas>().Where(canvas => canvas.Visible).ToArray();
                Assert.NotEmpty(canvases);
                Color paper = DrawingPalettes.From(PackRegistry.ClayDark).Background;
                Assert.All(canvases, canvas =>
                {
                    Assert.Equal(paper.ToArgb(), canvas.Palette.Background.ToArgb());
                    Assert.Equal(((ShellWindow)form).Dpi, canvas.Dpi);
                });
            });
        }

        // Calculate's item in the status line (RebarXCalculate.InputsChangedText at an open).
        private static ToolStripItem Calculate(Form form) =>
            Descendants(form).OfType<ToolStrip>().SelectMany(strip => strip.Items.Cast<ToolStripItem>())
                             .Single(item => item.Text == "Calculate · inputs changed");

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

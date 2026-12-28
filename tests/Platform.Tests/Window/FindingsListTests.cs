using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using mbi.platform;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.window.core;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// The list of findings the Issues tab shows (#1438): what a run must change before the list fills again (round 2 of its
    /// review, cost).
    /// </summary>
    public class FindingsListTests
    {
        private static Finding Found(string title, Severity severity = Severity.Warning, string key = "A-01", string detail = null) =>
            new Finding("Z-02", severity, title, detail, "piles", new[] { TableEntities.Row("piles", key) }, null, null);

        private static Finding Blocking(string title, params string[] blocks) =>
            new Finding("V-01", Severity.Error, title, null, "piles", new[] { TableEntities.Row("piles", "A-01") }, null, blocks);

        private static FindingSet Set(bool failed = false, params Finding[] findings) => new FindingSet(findings, 0, "run", failed);

        private sealed class Findings : IFindingsView
        {
            public FindingSet Current { get; private set; } = FindingSet.Empty;

            public event EventHandler<FindingsChanged> Changed;

            public void Raise(FindingSet next)
            {
                FindingsChanged change = FindingsDiff.Compare(Current, next, null);
                Current = next;
                Changed?.Invoke(this, change);
            }
        }

        // Pumps the thread's messages until the list says what the test waits for, or ten seconds pass: 40 timer ticks took over two on a loaded machine.
        private static bool Until(Func<bool> done)
        {
            var clock = Stopwatch.StartNew();
            while (!done() && clock.ElapsedMilliseconds < 10000)
            {
                Application.DoEvents();
                Thread.Sleep(5);
            }
            return done();
        }

        // Hides the focus cues on the form and every control in it, as Windows does until a key is pressed (WM_UPDATEUISTATE,
        // UIS_SET, UISF_HIDEFOCUS).
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private static void HideCues(Form form) => SendMessage(form.Handle, 0x0128, (IntPtr)((1 << 16) | 1), IntPtr.Zero);

        private static FindingsList ListOn(Form form, Findings findings, FindingsListOptions options = null, Func<Finding, string> place = null)
        {
            var list = new FindingsList(findings, place, options, WindowTheme.From(PackRegistry.ClayLight), 96) { Dock = DockStyle.Fill };
            form.Controls.Add(list);
            // Shown, on the test's own desktop: a list no one sees waits to fill until it is shown.
            form.Show();
            return list;
        }

        [Fact]
        public void MoveTo_makes_the_first_row_taken_current_in_view_and_focused_and_chooses_nothing()
        {
            var findings = new Findings();
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(400, 200) })
            {
                FindingsList list = ListOn(form, findings);
                Assert.False(list.MoveTo(f => true));
                findings.Raise(Set(false, Enumerable.Range(0, 60).Select(i => Found("Row " + i.ToString("00"), key: "A-" + i)).ToArray()));
                int chosen = 0;
                list.Chosen += (sender, e) => chosen++;

                Assert.True(list.MoveTo(f => f.Title == "Row 50" || f.Title == "Row 55"));

                Assert.Equal("Row 50", list.Grid.Items[list.Grid.CurrentCellAddress.Y].Finding.Title);
                Assert.True(list.Grid.Rows[list.Grid.CurrentCellAddress.Y].Displayed);
                Assert.True(list.Grid.Focused);
                Assert.Equal(0, chosen);

                // None taken: the list stays where it was.
                Assert.False(list.MoveTo(f => false));
                Assert.Equal("Row 50", list.Grid.Items[list.Grid.CurrentCellAddress.Y].Finding.Title);
            }
        }

        [Fact]
        public void The_last_row_draws_no_line_under_it_and_a_set_that_moves_the_last_row_paints_both_rows_again()
        {
            var findings = new Findings();
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            {
                FindingsList list = ListOn(form, findings);
                findings.Raise(Set(false, Found("A one", key: "A-01"), Found("B two", key: "A-02")));
                Assert.True(Until(() => list.Grid.Rows.Count == 2));
                WindowTheme theme = WindowTheme.From(PackRegistry.ClayLight);
                using (var bitmap = new Bitmap(list.Grid.Width, list.Grid.Height))
                {
                    list.Grid.DrawToBitmap(bitmap, new Rectangle(Point.Empty, list.Grid.Size));
                    Rectangle first = list.Grid.GetRowDisplayRectangle(0, false), last = list.Grid.GetRowDisplayRectangle(1, false);
                    // Concept v26 draws a line under each row but the last (.ct td, v26.html:140; FR-B19). The rows' middles,
                    // clear of the focus ring's sides.
                    Assert.Equal(theme.Border.ToArgb(), bitmap.GetPixel(first.Left + first.Width / 2, first.Bottom - 1).ToArgb());
                    Assert.Equal(theme.Background.ToArgb(), bitmap.GetPixel(last.Left + last.Width / 2, last.Bottom - 1).ToArgb());
                }
                // A row added at the end: the row that was last paints again to gain its line, and the new last row too. The
                // grid is asked to paint each of them again; today its own ask, for its whole area, covers both, and RepaintLast
                // asks for the two rows as well (round 8, review A optional 1).
                var painted = new List<Rectangle>();
                list.Grid.Invalidated += (s, e) => painted.Add(e.InvalidRect);
                Rectangle second = list.Grid.GetRowDisplayRectangle(1, false);
                findings.Raise(Set(false, Found("A one", key: "A-01"), Found("B two", key: "A-02"), Found("C three", key: "A-03")));
                Assert.True(Until(() => list.Grid.Rows.Count == 3));
                Assert.Equal(new[] { 1, 2 }, list.Grid.LastRepainted);
                Assert.Contains(painted, r => r.Contains(new Point(second.Left + second.Width / 2, second.Bottom - 1)));
                // The last row taken away: the row that is last now paints again to lose its line.
                painted.Clear();
                findings.Raise(Set(false, Found("A one", key: "A-01"), Found("B two", key: "A-02")));
                Assert.True(Until(() => list.Grid.Rows.Count == 2));
                Assert.Equal(new[] { 1 }, list.Grid.LastRepainted);
                second = list.Grid.GetRowDisplayRectangle(1, false);
                Assert.Contains(painted, r => r.Contains(new Point(second.Left + second.Width / 2, second.Bottom - 1)));
            }
        }

        [Fact]
        public void The_lines_under_a_title_take_concept_v26_s_fg3_role_and_keep_a_second_level_at_4_5_to_1_on_a_hovered_row()
        {
            var findings = new Findings();
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            {
                FindingsList list = ListOn(form, findings);
                // v26's --fg3 role is the window's InactiveForeground, the pack's tertiary: 4.58:1 on Clay light's background.
                // On the hover fill it is 4.16:1, under 4.5:1, so a hovered row's lines take the muted colour, 9.39:1, and stay
                // a level under the title, as v26's keep theirs (round 8, review A should 2).
                WindowTheme light = WindowTheme.From(PackRegistry.ClayLight);
                Assert.Equal(light.InactiveForeground.ToArgb(), list.LinesInk(false).ToArgb());
                Assert.Equal(light.MutedForeground.ToArgb(), list.LinesInk(true).ToArgb());
                Assert.NotEqual(light.HoverForeground.ToArgb(), list.LinesInk(true).ToArgb());
                Assert.True(mbi.platform.designsystem.PackColours.ContrastRatio(list.LinesInk(true), light.Hover) >= 4.5);
                // The chevron keeps the tertiary: 3:1 is what a sign needs.
                Assert.Equal(light.InactiveForeground.ToArgb(), list.ChevronInk(false).ToArgb());
                Assert.Equal(light.InactiveForeground.ToArgb(), list.ChevronInk(true).ToArgb());
                // Clay dark's keeps 4.56:1 on its hover fill.
                WindowTheme dark = WindowTheme.From(PackRegistry.ClayDark);
                list.ApplyTheme(dark);
                Assert.Equal(dark.InactiveForeground.ToArgb(), list.LinesInk(false).ToArgb());
                Assert.Equal(dark.InactiveForeground.ToArgb(), list.LinesInk(true).ToArgb());
                // In a contrast theme the lines and the chevron keep WindowText: Windows keeps GrayText for disabled text
                // (round 8, review A optional 3).
                WindowTheme contrast = WindowTheme.Contrast();
                list.ApplyTheme(contrast);
                Assert.Equal(contrast.Foreground.ToArgb(), list.LinesInk(false).ToArgb());
                Assert.Equal(contrast.HoverForeground.ToArgb(), list.LinesInk(true).ToArgb());
                Assert.Equal(contrast.Foreground.ToArgb(), list.ChevronInk(false).ToArgb());
                Assert.Equal(contrast.HoverForeground.ToArgb(), list.ChevronInk(true).ToArgb());
            }
        }

        [Fact]
        public void A_row_draws_its_detail_in_the_lines_ink_and_hovered_in_their_hovered_ink()
        {
            // The ink PaintRow draws a row's Detail with, read from the row's own pixels: its darkest, at a stem's full coverage
            // (round 8, review A optional 1).
            var findings = new Findings();
            var options = new FindingsListOptions(f => true, "Failed, rows under it.", "Failed, no rows.", () => { });
            // Off the screen, so that a pointer resting there hovers no row.
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400), StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000) })
            using (FindingsList list = ListOn(form, findings, options))
            {
                findings.Raise(Set(false, Found("Z-02 title", detail: "lllll IIIII dllb")));
                Assert.True(Until(() => list.Grid.Settled && list.Grid.Rows.Count == 1));
                List<Color> inks = InksOfRow(list, 0);
                Assert.Equal(2, inks.Count);
                Assert.True(Near(list.LinesInk(false), inks[1]), "unhovered: " + inks[1]);
                typeof(DataGridView).GetMethod("OnCellMouseEnter", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    .Invoke(list.Grid, new object[] { new DataGridViewCellEventArgs(0, 0) });
                Assert.Equal(0, list.Grid.HotRow);
                inks = InksOfRow(list, 0);
                Assert.Equal(2, inks.Count);
                Assert.True(Near(list.LinesInk(true), inks[1]), "hovered: " + inks[1]);
                Assert.False(Near(list.LinesInk(false), inks[1]), "hovered, still the unhovered ink: " + inks[1]);
            }
        }

        [Fact]
        public void A_row_s_last_line_is_drawn_in_the_title_s_ink_and_heard_after_the_place()
        {
            var findings = new Findings();
            var options = new FindingsListOptions(f => true, "Failed, rows under it.", "Failed, no rows.", null, lastLines: f => new[] { "lllll IIIII last" });
            // Off the screen, so that a pointer resting there hovers no row.
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400), StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000) })
            using (FindingsList list = ListOn(form, findings, options, f => "lllll IIIII place"))
            {
                findings.Raise(Set(false, Found("lllll IIIII title")));
                Assert.True(Until(() => list.Grid.Settled && list.Grid.Rows.Count == 1));
                List<Color> inks = InksOfRow(list, 0);
                Assert.Equal(3, inks.Count);
                Assert.True(Near(list.LinesInk(false), inks[1]), "the place: " + inks[1]);
                Assert.True(Near(inks[0], inks[2]), "the last line: " + inks[2] + ", the title: " + inks[0]);
                Assert.False(Near(list.LinesInk(false), inks[2]), "the last line, in the place's ink: " + inks[2]);
                Assert.Equal("lllll IIIII place. lllll IIIII last", list.Grid.Rows[0].Cells[0].AccessibilityObject.Description);
            }
        }

        [Fact]
        public void A_set_that_changes_only_what_a_finding_blocks_words_and_sizes_its_row_again()
        {
            // The row's title, detail and place stay, so its height must follow the last line alone.
            string wraps = string.Join(" ", Enumerable.Repeat("stops the outputs it feeds", 12));
            var findings = new Findings();
            var options = new FindingsListOptions(f => true, "Failed, rows under it.", "Failed, no rows.", null,
                                                  lastLines: f => new[] { f.Blocks.Count == 0 ? "short" : wraps });
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(400, 400) })
            using (FindingsList list = ListOn(form, findings, options))
            {
                findings.Raise(Set(false, Blocking("V-01 Error")));
                Assert.True(Until(() => list.Grid.Settled && list.Grid.Rows.Count == 1));
                int one = list.Grid.GetRowDisplayRectangle(0, false).Height;
                findings.Raise(Set(false, Blocking("V-01 Error", "bars/P1")));
                Assert.True(Until(() => list.Grid.Settled));
                Assert.Equal(wraps, list.Grid.Rows[0].Cells[0].AccessibilityObject.Description);
                int many = list.Grid.GetRowDisplayRectangle(0, false).Height;
                Assert.True(many > one + 20, one + " px, then " + many);
            }
        }

        // The darkest pixel of each line of words in a row, top to bottom: the title's, then each line's under it. The words'
        // column alone is read, clear of the sign, the chevron and the focus ring.
        private static List<Color> InksOfRow(FindingsList list, int row)
        {
            var inks = new List<Color>();
            using (var bitmap = new Bitmap(list.Grid.Width, list.Grid.Height))
            {
                list.Grid.DrawToBitmap(bitmap, new Rectangle(Point.Empty, list.Grid.Size));
                Rectangle bounds = list.Grid.GetRowDisplayRectangle(row, false);
                int left = bounds.Left + FindingsList.PadX + FindingsList.Sign + FindingsList.Gap;
                int right = bounds.Right - FindingsList.PadX - FindingsList.Sign - FindingsList.ChevronGap;
                Color fill = bitmap.GetPixel(left, bounds.Top + 3);
                Color darkest = Color.Empty;
                for (int y = bounds.Top + 3; y < bounds.Bottom - 3; y++)
                {
                    Color line = Color.Empty;
                    for (int x = left; x < right; x++)
                    {
                        Color c = bitmap.GetPixel(x, y);
                        if (c.ToArgb() == fill.ToArgb()) continue;
                        if (line.IsEmpty || Luma(c) < Luma(line)) line = c;
                    }
                    if (!line.IsEmpty) darkest = darkest.IsEmpty || Luma(line) < Luma(darkest) ? line : darkest;
                    else if (!darkest.IsEmpty)
                    {
                        inks.Add(darkest);
                        darkest = Color.Empty;
                    }
                }
                if (!darkest.IsEmpty) inks.Add(darkest);
            }
            return inks;
        }

        private static double Luma(Color c) => 0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B;

        // Within 6 of each channel: a stem at full coverage draws the ink itself.
        private static bool Near(Color a, Color b) => Math.Abs(a.R - b.R) <= 6 && Math.Abs(a.G - b.G) <= 6 && Math.Abs(a.B - b.B) <= 6;

        [Fact]
        public void Checks_that_take_long_are_said_over_the_skeleton_with_nothing_to_press_and_the_answer_replaces_the_note()
        {
            var findings = new Findings();
            var options = new FindingsListOptions(null, "Failed, rows under it.", "Failed, no rows.", () => { });
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (FindingsList list = ListOn(form, findings, options))
            {
                list.WaitMs = 50;
                Assert.True(list.ShowsSkeleton);

                // No set within the wait: a note says the checks are taking long, over the skeleton, which stays as the list
                // still waits. It names no failure and offers nothing to press (#1438 round 3).
                Assert.True(Until(() => list.ShowsNoAnswer));
                Assert.True(list.ShowsSkeleton);
                Assert.Equal(FindingsListWords.Default.NoAnswer, list.ChecksFailedWords);
                Assert.False(list.BannerOffersCheckAgain);

                // A theme's remake keeps the note while the checks still have not answered.
                list.ApplyTheme(WindowTheme.From(PackRegistry.ClayDark));
                Assert.True(list.ShowsNoAnswer);
                Assert.True(list.ShowsSkeleton);

                // The answer that comes later replaces the note: here, no issues.
                findings.Raise(Set(false));
                Assert.False(list.ShowsNoAnswer);
                Assert.False(list.ShowsChecksFailed);
                Assert.True(list.ShowsEmpty);
            }
        }

        [Fact]
        public void Check_again_waits_for_its_answer_however_long_and_keeps_the_failed_words_meanwhile()
        {
            var findings = new Findings();
            int pressed = 0;
            var options = new FindingsListOptions(null, "Failed, rows under it.", "Failed, no rows.", () => pressed++);
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (FindingsList list = ListOn(form, findings, options))
            {
                list.WaitMs = 50;
                findings.Raise(Set(true, Found("'Pile' is empty, so the row has no key.", Severity.Error)));
                Assert.Equal("Failed, rows under it.", list.ChecksFailedWords);
                Assert.True(list.BannerOffersCheckAgain);

                // Pressed, and no answer for longer than the wait: the failed words stay and the press still waits (round 3).
                list.CheckAgain();
                Assert.Equal(1, pressed);
                Thread.Sleep(150);
                Application.DoEvents();
                Assert.False(list.ShowsNoAnswer);
                Assert.Equal("Failed, rows under it.", list.ChecksFailedWords);
                Assert.True(list.CheckingAgain);

                // The answer comes while no tab shows the list: nothing is said of a wait, and the list, shown again, fills and
                // answers the press.
                form.Hide();
                findings.Raise(Set(true, Found("'Pile' is empty, so the row has no key.", Severity.Error)));
                Thread.Sleep(150);
                Application.DoEvents();
                Assert.False(list.ShowsNoAnswer);
                form.Show();
                Assert.False(list.CheckingAgain);
                Assert.Equal("Failed, rows under it.", list.ChecksFailedWords);
            }
        }

        [Fact]
        public void A_fill_that_throws_is_said_and_the_next_set_fills_again_even_one_that_changes_nothing()
        {
            var findings = new Findings();
            bool fail = false;
            Func<Finding, string> place = f =>
            {
                if (fail) throw new InvalidOperationException("The place could not be read.");
                return "Piles · A-01";
            };
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (FindingsList list = ListOn(form, findings, null, place))
            {
                fail = true;
                findings.Raise(Set(false, Found("Z-02 Warning (type P4)")));
                Assert.Equal(FindingsList.NotUpdatedText, list.Note);

                // The same set again changes nothing the rows show, yet the list fills, as its words promise (round 3).
                fail = false;
                findings.Raise(Set(false, Found("Z-02 Warning (type P4)")));
                Assert.Null(list.Note);
                Assert.Single(list.Shown);
            }
        }

        [Fact]
        public void A_run_that_changes_nothing_while_the_empty_words_cannot_be_read_is_said_as_a_fill_that_throws()
        {
            // The empty state stands, and its words are compared with what they would be now (#1823). Words that cannot be read
            // throw there, before any fill: the list fills all the same, and the fill says it (#1438 round 3).
            var findings = new Findings();
            bool fail = false;
            var options = new FindingsListOptions(null, "Failed, rows under it.", "Failed, no rows.", null, emptyText: () =>
            {
                if (fail) throw new InvalidOperationException("The words could not be read.");
                return "Nothing here.";
            });
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (FindingsList list = ListOn(form, findings, options))
            {
                findings.Raise(Set(false));
                Assert.True(list.ShowsEmpty);

                fail = true;
                findings.Raise(Set(false));
                Assert.Equal(FindingsList.NotUpdatedText, list.Note);
            }
        }

        [Fact]
        public void A_run_that_changes_nothing_asks_for_no_rows_place_again()
        {
            // Every change to a table runs the checks: rows that stay are not worked out again (#1438 round 2, cost).
            var findings = new Findings();
            int asked = 0;
            Func<Finding, string> place = f =>
            {
                asked++;
                return "Piles · A-01";
            };
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (FindingsList list = ListOn(form, findings, null, place))
            {
                findings.Raise(Set(false, Found("Z-02 Warning (type P4)")));
                Assert.Equal(1, asked);

                findings.Raise(Set(false, Found("Z-02 Warning (type P4)")));
                Assert.Equal(1, asked);
            }
        }

        [Fact]
        public void The_skeleton_takes_no_focus()
        {
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (FindingsList list = ListOn(form, new Findings()))
            {
                Assert.True(list.ShowsSkeleton);
                // Before the first set nothing in the list takes Tab or F6: the skeleton is a picture, as the page's is
                // (PageArea's SkeletonRows; #1438 round 3).
                Assert.False(list.SelectNextControl(null, true, true, true, false));
                Assert.False(list.ContainsFocus);
            }
        }

        [Fact]
        public void The_current_row_shows_its_ring_whenever_the_list_has_the_focus_cues_or_none()
        {
            var findings = new Findings();
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (FindingsList list = ListOn(form, findings))
            {
                findings.Raise(Set(false, Found("Z-02 Warning (type P4)"), Found("K-01 Error", Severity.Error, "A-02")));
                HideCues(form);
                Assert.True(list.Grid.Focus());
                // No key was pressed, so Windows shows no focus cues; the ring shows all the same, as the window's rule asks of
                // every part with the focus (#149 -7800403240; #1438 round 3).
                Assert.False(list.Grid.Cues);
                Assert.True(list.Grid.RingOn(list.Grid.CurrentCellAddress.Y));
            }
        }

        [Fact]
        public void The_failed_words_say_what_reading_the_tables_found_and_claim_nothing_of_the_values()
        {
            // They list no checks, so none that ran is left out of them: a column's own check run as it is read, such as Bar
            // sizes' V-01, is in what reading found (#1438 round 4).
            foreach (string words in new[] { FindingsListOptions.Default.ChecksFailedText, FindingsListOptions.Default.ChecksFailedNoneText })
            {
                Assert.Contains("reading the tables", words, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("headers, keys", words);
                Assert.DoesNotContain("values have no problems", words);
                Assert.DoesNotContain("problems with the tables' values", words);
            }
        }

        [Fact]
        public void A_column_s_own_check_found_as_the_table_is_read_is_listed_under_the_failed_words()
        {
            // Bar sizes' V-01 is run as the table is read, so a failed run's set still holds it: the words claim nothing it
            // contradicts, as they say only that the rows are what reading the tables found (#1438 round 4, B optional 1).
            var findings = new Findings();
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (FindingsList list = ListOn(form, findings))
            {
                var v01 = new Finding("V-01", Severity.Error, "V-01 Error (a bar size of 0)", null, "bars", new[] { TableEntities.Row("bars", "B0") }, null, null);
                findings.Raise(Set(true, v01));
                Assert.True(list.ShowsChecksFailed);
                Assert.Equal(FindingsListOptions.Default.ChecksFailedText, list.ChecksFailedWords);
                Assert.Equal("V-01", Assert.Single(list.Shown).RuleId);
            }
        }

        [Fact]
        public void A_run_that_changes_nothing_the_rows_show_is_the_same_and_any_change_is_not()
        {
            FindingSet before = Set(false, Found("Z-02 Warning (type P4)"));
            Assert.True(FindingRows.Same(FindingsDiff.Compare(before, Set(false, Found("Z-02 Warning (type P4)")), null)));

            // A finding that comes, or goes.
            Assert.False(FindingRows.Same(FindingsDiff.Compare(before, Set(false, Found("Z-02 Warning (type P4)"), Found("K-01 Error", Severity.Error, "A-02")), null)));
            Assert.False(FindingRows.Same(FindingsDiff.Compare(before, Set(false), null)));
            // A kept finding with other words, another kind, or another detail.
            Assert.False(FindingRows.Same(FindingsDiff.Compare(before, Set(false, Found("Z-02 Warning (type P5)")), null)));
            Assert.False(FindingRows.Same(FindingsDiff.Compare(before, Set(false, Found("Z-02 Warning (type P4)", Severity.Error)), null)));
            Assert.False(FindingRows.Same(FindingsDiff.Compare(before, Set(false, Found("Z-02 Warning (type P4)", detail: "More")), null)));
            // What it blocks, by which a module may word a row's last lines.
            Assert.False(FindingRows.Same(FindingsDiff.Compare(Set(false, Blocking("V-01 Error")), Set(false, Blocking("V-01 Error", "bars/P1")), null)));
            Assert.True(FindingRows.Same(FindingsDiff.Compare(Set(false, Blocking("V-01 Error", "bars/P1")), Set(false, Blocking("V-01 Error", "bars/P1")), null)));
            // The checks failing, and the first run after none.
            Assert.False(FindingRows.Same(FindingsDiff.Compare(before, Set(true, Found("Z-02 Warning (type P4)")), null)));
            Assert.False(FindingRows.Same(FindingsDiff.Compare(FindingSet.Empty, Set(false), null)));
        }

        [Fact]
        public void When_the_last_row_goes_from_under_the_focus_the_window_is_asked_to_take_it_and_the_empty_list_is_said()
        {
            var findings = new Findings();
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (FindingsList list = ListOn(form, findings))
            {
                int left = 0;
                list.FocusLeft += (s, e) => left++;
                findings.Raise(Set(false, Found("Z-02 Warning (type P4)")));
                Assert.True(list.Grid.Focus());

                // The row goes: the window is asked to give the focus to the list's tab (WindowView.FocusOpenTab), whatever
                // the order Tab takes through the pane, and the empty state is said (#1438 round 3).
                findings.Raise(Set(false));
                Assert.True(list.ShowsEmpty);
                Assert.Equal(1, left);
                Assert.Equal(FindingsListWords.Default.Empty, list.LastAnnouncement);
            }
        }

        // The failed banner's Check again, as the window draws it (ActionButton).
        private static Button CheckAgainButton(FindingsList list)
        {
            var all = new List<Control>();
            var open = new Stack<Control>(new Control[] { list });
            while (open.Count > 0)
                foreach (Control c in open.Pop().Controls)
                {
                    all.Add(c);
                    open.Push(c);
                }
            return all.OfType<Button>().Single(b => b.Name == FindingsList.CheckAgainId);
        }

        [Fact]
        public void Check_again_pressed_from_the_keyboard_leaves_the_focus_on_the_rows_and_says_the_checks_run_again()
        {
            var findings = new Findings();
            var options = new FindingsListOptions(null, "Failed, rows under it.", "Failed, no rows.", () => { });
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (FindingsList list = ListOn(form, findings, options))
            {
                int left = 0;
                list.FocusLeft += (s, e) => left++;
                findings.Raise(Set(true, Found("'Pile' is empty, so the row has no key.", Severity.Error)));
                Button again = CheckAgainButton(list);
                Assert.True(again.Focus());

                // The press turns its own button unpressable, which can't keep the focus: it goes to the rows the failed set
                // still lists, not to whatever follows the list in the window (round 4's keys walk).
                again.PerformClick();
                Assert.False(again.Enabled);
                Assert.True(list.Grid.Focused);
                Assert.Equal(0, left);
                Assert.Equal(FindingsListWords.Default.CheckingAgain, list.LastAnnouncement);
            }
        }

        [Fact]
        public void Check_again_pressed_with_no_rows_listed_asks_the_window_to_give_the_focus_to_the_list_s_tab()
        {
            var findings = new Findings();
            var options = new FindingsListOptions(null, "Failed, rows under it.", "Failed, no rows.", () => { });
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (FindingsList list = ListOn(form, findings, options))
            {
                int left = 0;
                list.FocusLeft += (s, e) => left++;
                findings.Raise(Set(true));
                Button again = CheckAgainButton(list);
                Assert.True(again.Focus());

                again.PerformClick();
                Assert.False(again.Enabled);
                Assert.Equal(1, left);
                Assert.Equal(FindingsListWords.Default.CheckingAgain, list.LastAnnouncement);
            }
        }

        private static IEnumerable<Control> Descendants(Control root)
        {
            var open = new Stack<Control>(new[] { root });
            while (open.Count > 0)
                foreach (Control c in open.Pop().Controls)
                {
                    yield return c;
                    open.Push(c);
                }
        }

        // The × of the list's top banner, pressed as a click presses it: the bar posts its close to the window's thread.
        private static void PressClose(FindingsList list)
        {
            BannerClose close = Descendants(list).OfType<BannerClose>().Single();
            typeof(Control).GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                           .Invoke(close, new object[] { EventArgs.Empty });
        }

        [Fact]
        public void The_note_that_the_checks_take_long_closes_with_its_x_keeps_the_skeleton_and_hands_the_focus_on()
        {
            var findings = new Findings();
            var options = new FindingsListOptions(null, "Failed, rows under it.", "Failed, no rows.", () => { });
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (FindingsList list = ListOn(form, findings, options))
            {
                int left = 0;
                list.FocusLeft += (s, e) => left++;
                list.WaitMs = 50;
                Assert.True(Until(() => list.ShowsNoAnswer));
                Assert.True(Descendants(list).OfType<BannerClose>().Single().Focus());

                // The × closes the note: the skeleton stays, as the list still waits, and the focus the × held goes on, to the
                // list's tab, as no row is listed (#1438 round 4).
                PressClose(list);
                Assert.True(Until(() => !list.ShowsChecksFailed));
                Assert.True(list.ShowsSkeleton);
                Assert.Equal(1, left);

                // A remake keeps it closed while the list waits as it did.
                list.ApplyTheme(WindowTheme.From(PackRegistry.ClayDark));
                Assert.False(list.ShowsChecksFailed);
                Assert.True(list.ShowsSkeleton);

                // The answer fills the list as it would have.
                findings.Raise(Set(false, Found("Z-02 Warning (type P4)")));
                Assert.Single(list.Shown);
                Assert.False(list.ShowsSkeleton);
            }
        }

        [Fact]
        public void When_the_failed_banner_goes_from_under_the_focus_the_focus_goes_to_the_rows_listed()
        {
            var findings = new Findings();
            var options = new FindingsListOptions(null, "Failed, rows under it.", "Failed, no rows.", () => { });
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (FindingsList list = ListOn(form, findings, options))
            {
                int left = 0;
                list.FocusLeft += (s, e) => left++;
                findings.Raise(Set(true, Found("Z-02 Warning (type P4)")));
                Assert.True(CheckAgainButton(list).Focus());

                // The checks answer, and the banner goes with the button that held the focus: the focus goes to the rows the
                // set lists, not up to the list's tab (#1438 round 4).
                findings.Raise(Set(false, Found("Z-02 Warning (type P4)")));
                Assert.False(list.ShowsChecksFailed);
                Assert.True(list.Grid.Focused);
                Assert.Equal(0, left);
            }
        }

        [Fact]
        public void A_set_that_adds_one_finding_to_many_adds_one_row_and_keeps_every_other_row()
        {
            var findings = new Findings();
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (FindingsList list = ListOn(form, findings))
            {
                Finding[] many = Enumerable.Range(0, 300)
                    .Select(i => Found("Z-02 Warning (type P" + i + ")", key: "A-" + i.ToString("000", System.Globalization.CultureInfo.InvariantCulture)))
                    .ToArray();
                findings.Raise(Set(false, many));
                Assert.True(Until(() => list.Grid.Settled));
                DataGridViewRow[] before = list.Grid.Rows.Cast<DataGridViewRow>().ToArray();

                // One finding more: one row comes, and every row there was is the same row as before, its height kept, where
                // the whole list was made again (#1438 round 4, cost).
                findings.Raise(Set(false, many.Concat(new[] { Found("K-01 Error", Severity.Error, "B-01") }).ToArray()));
                DataGridViewRow[] after = list.Grid.Rows.Cast<DataGridViewRow>().ToArray();
                Assert.Equal(301, after.Length);
                var kept = new HashSet<DataGridViewRow>(before);
                Assert.Equal(300, after.Count(kept.Contains));
            }
        }

        [Fact]
        public void While_the_tables_were_never_read_the_list_says_so_at_once_and_waits_for_the_checks_once_they_are()
        {
            var findings = new Findings();
            bool read = false;
            var options = new FindingsListOptions(null, "Failed, rows under it.", "Failed, no rows.", () => { }, tablesRead: () => read);
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (FindingsList list = ListOn(form, findings, options))
            {
                list.WaitMs = 50;
                // Excel refused every read at the open: no check has started, and the list says so at once, where it would have
                // said after the wait that the checks are taking long (#1438 round 4). Nothing loads, so no skeleton stands
                // under the note (#1599's shell read, -7976526504, part 2c).
                Assert.True(list.WaitsForTables);
                Assert.Equal(FindingsListWords.Default.Unread, list.StateWords);
                Assert.False(list.ShowsSkeleton);
                Assert.False(list.ShowsEmpty);
                Thread.Sleep(150);
                Application.DoEvents();
                Assert.Equal(FindingsListWords.Default.Unread, list.StateWords);
                Assert.False(list.ShowsNoAnswer);

                // The words are the list's only part, so nothing closes them: no banner stands, and so no × that would leave the
                // tab blank until the tables are read (#1599's shell read at round 9, new finding 1).
                Assert.False(list.ShowsChecksFailed);
                Assert.Empty(Descendants(list).OfType<BannerBar>());
                // A screen reader hears them, as it heard the note they took the place of.
                Assert.Equal(FindingsListWords.Default.Unread, list.LastAnnouncement);

                // The tables are read at last: the list waits for the checks, as at a first showing, and says it once the wait
                // is over.
                read = true;
                list.TablesWereRead();
                Assert.False(list.WaitsForTables);
                Assert.Null(list.StateWords);
                Assert.Null(list.ChecksFailedWords);
                Assert.True(Until(() => list.ShowsNoAnswer));
                Assert.Equal(FindingsListWords.Default.NoAnswer, list.ChecksFailedWords);
                Assert.True(list.ShowsSkeleton);
            }
        }

        [Fact]
        public void A_long_list_is_measured_a_slice_at_a_time_and_each_row_once_at_each_width()
        {
            // 40 rows: with no time for a slice, each slice measures one row and waits for a tick of the grid's timer, 10 to 16
            // ms on Windows' clock.
            var findings = new Findings();
            Finding[] many = Enumerable.Range(0, 40)
                .Select(i => Found("Z-02 Warning (type P" + i + ")", key: "A-" + i.ToString("000", System.Globalization.CultureInfo.InvariantCulture)))
                .ToArray();
            findings.Raise(Set(false, many));
            using (var list = new FindingsList(findings, null, null, WindowTheme.From(PackRegistry.ClayLight), 96) { Dock = DockStyle.Fill })
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            {
                // A slice measures one row at least, and stops once its time is spent: none here. No slice holds the window's
                // thread for the whole list (#1438 round 5, the freeze rule).
                list.Grid.SliceBudgetMs = 0;
                form.Controls.Add(list);
                form.Show();
                Assert.True(Until(() => list.Grid.Settled));
                Assert.Equal(40, list.Grid.Measures);
                Assert.Equal(1, list.Grid.LongestSlice);
                Assert.All(list.Grid.Rows.Cast<DataGridViewRow>(), r => Assert.True(r.Height > list.Grid.RowTemplate.Height));

                // A new width measures each row again, a slice at a time.
                form.Width = 800;
                Assert.True(Until(() => list.Grid.Settled));
                Assert.Equal(80, list.Grid.Measures);
                Assert.Equal(1, list.Grid.LongestSlice);
            }
        }

        private static Finding[] Many(int count) => Enumerable.Range(0, count)
            .Select(i => Found("Z-02 Warning (type P" + i + ")", key: "A-" + i.ToString("000", System.Globalization.CultureInfo.InvariantCulture)))
            .ToArray();

        [Fact]
        public void The_window_takes_its_other_messages_between_the_slices_of_a_long_list()
        {
            var findings = new Findings();
            findings.Raise(Set(false, Many(300)));
            using (var list = new FindingsList(findings, null, null, WindowTheme.From(PackRegistry.ClayLight), 96) { Dock = DockStyle.Fill })
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            {
                // Each slice measures one row. A call posted to the form once the measuring has begun runs before it ends: the
                // slices let the window's thread go between them. Slices posted with BeginInvoke from the slice before would
                // all run in one dispatch, ahead of it (#1438 round 5, review A must 1).
                list.Grid.SliceBudgetMs = 0;
                form.Controls.Add(list);
                form.Show();
                int seen = -1;
                form.BeginInvoke((Action)(() => seen = list.Grid.Measures));
                Assert.True(Until(() => seen >= 0));
                Assert.InRange(seen, 0, 299);

                // The slice's own time back: the rest is measured, and the list settles.
                list.Grid.SliceBudgetMs = 30;
                Assert.True(Until(() => list.Grid.Settled));
                Assert.Equal(300, list.Grid.Rows.Count);
            }
        }

        [Fact]
        public void A_set_s_own_task_measures_the_rows_on_screen_and_leaves_the_rest_to_the_timer()
        {
            var findings = new Findings();
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (FindingsList list = ListOn(form, findings))
            {
                findings.Raise(Set(false, Found("Z-02 Warning (type P4)"), Found("K-01 Error", Severity.Error, "B-01")));
                Assert.True(Until(() => list.Grid.Settled));

                // The slice's time is no limit here: the set's own task measures the rows on screen, FewRows at most, and
                // the timer's ticks the rest (#1438 round 5, review B should 2). The 300 rows bring the scroll bar, which
                // narrows the rows: the set's task measures the rows on screen again at that width, FewRows at most
                // (round 6, review B optional 4), and each row is measured once at it.
                list.Grid.SliceBudgetMs = 10000;
                int was = list.Grid.Measures;
                findings.Raise(Set(false, Many(300)));
                int first = list.Grid.Measures - was;
                Assert.InRange(first, 1, 2 * FindingsList.FindingsGrid.FewRows);
                Assert.False(list.Grid.Settled);
                Assert.True(Until(() => list.Grid.Settled));
                Assert.InRange(list.Grid.Measures - was, 300, 300 + first);
            }
        }

        [Fact]
        public void A_set_that_brings_the_scroll_bar_gives_the_rows_on_screen_their_heights_at_the_narrower_width()
        {
            // The set's rows were measured before the scroll bar came: the rows on screen are measured again at the width they
            // have now, so none paints at a height measured for the wider column (#1438 round 6, review B optional 4).
            var findings = new Findings();
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (FindingsList list = ListOn(form, findings))
            {
                findings.Raise(Set(false, Found("Z-02 Warning (type P4)")));
                Assert.True(Until(() => list.Grid.Settled));
                int wide = list.Grid.RowsWidthNow;
                list.Grid.HeightOf = (item, width) => 20 + width / 10;
                list.Grid.SliceBudgetMs = 10000;
                findings.Raise(Set(false, Many(300)));
                int narrow = list.Grid.RowsWidthNow;
                Assert.True(narrow < wide);
                int top = list.Grid.FirstDisplayedScrollingRowIndex;
                Assert.Equal(20 + narrow / 10, list.Grid.GivenHeight(top));
                Assert.Equal(20 + narrow / 10, list.Grid.GivenHeight(top + 1));
            }
        }

        [Fact]
        public void A_set_s_own_task_measures_from_the_row_the_grid_will_show_first()
        {
            // New rows above the first row shown push it down: the set's own task measures from where that row goes, so the
            // new rows on screen are measured in it, not only rows above them (#1438 round 6, review B optional 4).
            Finding[] Rows(IEnumerable<string> titles) => titles.Select(title => Found(title, key: "A-" + title)).ToArray();
            List<string> old = Enumerable.Range(0, 100).Select(i => "B " + i.ToString("000", System.Globalization.CultureInfo.InvariantCulture)).ToList();
            var findings = new Findings();
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (FindingsList list = ListOn(form, findings))
            {
                findings.Raise(Set(false, Rows(old)));
                Assert.True(Until(() => list.Grid.Settled));
                list.Grid.FirstDisplayedScrollingRowIndex = 40;
                Application.DoEvents();
                var measured = new List<string>();
                list.Grid.HeightOf = (item, width) =>
                {
                    measured.Add(item.Finding.Title);
                    return 40;
                };
                list.Grid.SliceBudgetMs = 10000;
                IEnumerable<string> added = Enumerable.Range(0, 20)
                    .Select(j => "B 039 x" + j.ToString("00", System.Globalization.CultureInfo.InvariantCulture))
                    .Concat(new[] { "B 040 y0", "B 040 y1" });
                findings.Raise(Set(false, Rows(old.Concat(added))));
                Assert.Equal(60, list.Grid.FirstDisplayedScrollingRowIndex);
                Assert.Contains("B 040 y0", measured);
                Assert.Contains("B 040 y1", measured);
            }
        }

        [Fact]
        public void A_set_that_takes_away_the_first_row_shown_shows_the_row_after_the_last_one_above_it_that_stays_and_measures_the_rows_there()
        {
            // The finding at the top goes, and new rows come above where it was: the grid shows the row after the last finding
            // above it that stays, as the current row is kept, and the set's own task measures the rows there (#1438 round 7,
            // review B optional 3; round 8, review B should 1).
            Finding[] Rows(IEnumerable<string> titles) => titles.Select(title => Found(title, key: "A-" + title)).ToArray();
            List<string> old = Enumerable.Range(0, 100).Select(i => "B " + i.ToString("000", System.Globalization.CultureInfo.InvariantCulture)).ToList();
            var findings = new Findings();
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (FindingsList list = ListOn(form, findings))
            {
                findings.Raise(Set(false, Rows(old)));
                Assert.True(Until(() => list.Grid.Settled));
                list.Grid.FirstDisplayedScrollingRowIndex = 40;
                Application.DoEvents();
                var measured = new List<string>();
                list.Grid.HeightOf = (item, width) =>
                {
                    measured.Add(item.Finding.Title);
                    return 40;
                };
                list.Grid.SliceBudgetMs = 10000;
                IEnumerable<string> added = Enumerable.Range(0, 20)
                    .Select(j => "B 039 x" + j.ToString("00", System.Globalization.CultureInfo.InvariantCulture));
                findings.Raise(Set(false, Rows(old.Where(title => title != "B 040").Concat(added))));
                Assert.Equal(40, list.Grid.FirstDisplayedScrollingRowIndex);
                Assert.Equal("B 039 x00", list.Grid.Items[40].Finding.Title);
                Assert.Contains("B 039 x00", measured);
                Assert.Contains("B 039 x05", measured);
            }
        }

        [Fact]
        public void A_set_that_takes_away_rows_above_the_first_row_shown_and_that_row_shows_the_row_that_followed_it()
        {
            // An index marks the reader's place only while the rows above it keep their count: ten rows go above the first row
            // shown, and that row goes too, so the grid shows the row that followed it, not the row now at its index (#1438
            // round 8, review B should 1).
            List<string> old = Enumerable.Range(0, 100).Select(Name).ToList();
            var gone = new HashSet<string>(Enumerable.Range(0, 10).Select(Name).Concat(new[] { "B 040" }));
            var findings = new Findings();
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (FindingsList list = ListOn(form, findings))
            {
                findings.Raise(Set(false, Titled(old)));
                Assert.True(Until(() => list.Grid.Settled));
                list.Grid.FirstDisplayedScrollingRowIndex = 40;
                Application.DoEvents();
                findings.Raise(Set(false, Titled(old.Where(title => !gone.Contains(title)))));
                Assert.Equal(89, list.Grid.Rows.Count);
                Assert.Equal(30, list.Grid.FirstDisplayedScrollingRowIndex);
                Assert.Equal("B 041", list.Grid.Items[30].Finding.Title);
            }
        }

        [Fact]
        public void A_set_that_takes_away_rows_above_the_focused_row_and_that_row_puts_the_focus_on_the_row_that_followed_it()
        {
            // The focused row the same way: the ring stays where the reader was, not ten rows down (#1438 round 8, review B
            // should 1).
            List<string> old = Enumerable.Range(0, 100).Select(Name).ToList();
            var gone = new HashSet<string>(Enumerable.Range(0, 10).Select(Name).Concat(new[] { "B 040" }));
            var findings = new Findings();
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (FindingsList list = ListOn(form, findings))
            {
                findings.Raise(Set(false, Titled(old)));
                Assert.True(Until(() => list.Grid.Settled));
                list.Grid.CurrentCell = list.Grid.Rows[40].Cells[0];
                Application.DoEvents();
                findings.Raise(Set(false, Titled(old.Where(title => !gone.Contains(title)))));
                Assert.Equal("B 041", list.Grid.Items[list.Grid.CurrentCellAddress.Y].Finding.Title);
                // Nothing above it stays: the first row.
                findings.Raise(Set(false, Titled(old.Where(title => !gone.Contains(title) && string.CompareOrdinal(title, "B 041") > 0))));
                Assert.Equal(0, list.Grid.CurrentCellAddress.Y);
            }
        }

        // Whether the whole of the focused row is on screen, as its ring is drawn inside it.
        private static bool RingInView(FindingsList list)
        {
            int row = list.Grid.CurrentCellAddress.Y;
            Rectangle shown = list.Grid.GetRowDisplayRectangle(row, true);
            return shown.Height > 0 && shown.Height >= list.Grid.GivenHeight(row);
        }

        [Fact]
        public void A_set_that_clears_rows_while_the_list_stands_at_its_end_takes_every_row_away_with_nothing_thrown()
        {
            // Thirteen rows of ordinary heights, scrolled to the last, three of which go: the grid moved its scroll by heights
            // read one row off, past what its scroll bar allows, and threw (#1438 round 9, the user's review).
            int[] heights = { 129, 60, 60, 129, 110, 85, 85, 60, 129, 85, 110, 85, 110 };
            foreach (int height in new[] { 200, 240, 300, 340 })
                SetsAtTheEnd(height, Enumerable.Range(0, 13).ToDictionary(i => Name(i), i => heights[i]), Enumerable.Range(0, 13), current: 4,
                             after: new[] { Enumerable.Range(0, 13).Except(new[] { 1, 2, 7 }) });
        }

        [Fact]
        public void Sets_of_any_rows_while_the_list_stands_at_its_end_leave_it_whole_with_nothing_thrown()
        {
            // Few rows come and go at each set, at random from a fixed seed, so a failure is met again.
            var random = new Random(1438);
            int[] ordinary = { 41, 60, 85, 110, 129 };
            Dictionary<string, int> heights = Enumerable.Range(0, 100).ToDictionary(i => Name(i), i => ordinary[random.Next(ordinary.Length)]);
            foreach (int height in new[] { 200, 300 })
            {
                var sets = new List<IEnumerable<int>>();
                List<int> rows = Enumerable.Range(0, 100).Where(i => random.Next(3) == 0).ToList();
                List<int> first = rows;
                for (int n = 0; n < 60; n++)
                {
                    rows = rows.Where(i => random.Next(6) > 0).Union(Enumerable.Range(0, 5).Select(i => random.Next(100))).OrderBy(i => i).ToList();
                    sets.Add(rows);
                }
                SetsAtTheEnd(height, heights, first, current: 4, after: sets);
            }
        }

        // Raises each set with the list scrolled to its last row, and says of each that every row stands and nothing threw.
        private static void SetsAtTheEnd(int height, IReadOnlyDictionary<string, int> heights, IEnumerable<int> first, int current,
                                         IEnumerable<IEnumerable<int>> after)
        {
            var log = new Errors();
            var thrown = new List<Exception>();
            ThreadExceptionEventHandler onThrown = (s, e) => thrown.Add(e.Exception);
            Application.ThreadException += onThrown;
            var findings = new Findings();
            try
            {
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(355, height) })
                using (FindingsList list = ListOn(form, findings, new FindingsListOptions(null, "Failed.", "Failed.", null, log)))
                {
                    list.Grid.HeightOf = (item, width) => heights[item.Finding.Title];
                    // A slow slice leaves unmeasured rows at the template height until a later timer tick.
                    void WaitForHeights()
                    {
                        var clock = Stopwatch.StartNew();
                        do
                        {
                            Application.DoEvents();
                        } while (!list.Grid.Settled && clock.ElapsedMilliseconds < 10000);
                        Assert.True(list.Grid.Settled, "The grid did not finish measuring the rows.");
                    }

                    findings.Raise(Set(false, Titled(first.Select(Name))));
                    WaitForHeights();
                    list.Grid.CurrentCell = list.Grid.Rows[current].Cells[0];
                    foreach (IEnumerable<int> set in after)
                    {
                        list.Grid.FirstDisplayedScrollingRowIndex = list.Grid.Rows.Count - 1;
                        string[] titles = set.Select(Name).ToArray();
                        findings.Raise(Set(false, Titled(titles)));
                        WaitForHeights();
                        Assert.Empty(log.Thrown);
                        Assert.Empty(thrown);
                        Assert.Null(list.Note);
                        Assert.Equal(titles, list.Shown.Select(f => f.Title));
                        Assert.Equal(titles.Length, list.Grid.Rows.Count);
                        Assert.Equal(titles.Select(t => heights[t]), Enumerable.Range(0, titles.Length).Select(i => list.Grid.Rows[i].Height));
                    }
                }
            }
            finally
            {
                Application.ThreadException -= onThrown;
            }
        }

        private sealed class Errors : mbi.platform.modules.IModuleLog
        {
            public List<Exception> Thrown { get; } = new List<Exception>();

            public void Info(string message) { }

            public void Warning(string message) { }

            public void Error(string message, Exception exception = null) => Thrown.Add(exception);
        }

        [Fact]
        public void The_rows_stand_Errors_first_then_Warnings_then_Info_each_by_its_title()
        {
            var findings = new Findings();
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (FindingsList list = ListOn(form, findings))
            {
                findings.Raise(Set(false, Found("A info", Severity.Info, "1"), Found("D warning", Severity.Warning, "2"),
                                   Found("Z error", Severity.Error, "3"), Found("C warning", Severity.Warning, "4"),
                                   Found("Y error", Severity.Error, "5")));
                Assert.Equal(new[] { "Y error", "Z error", "C warning", "D warning", "A info" }, list.Shown.Select(f => f.Title));
            }
        }

        [Fact]
        public void A_click_on_a_row_chooses_its_finding_and_one_on_a_row_that_goes_nowhere_chooses_none()
        {
            var findings = new Findings();
            var options = new FindingsListOptions(f => f.Title != "C", "Failed, rows under it.", "Failed, no rows.", null);
            // Off the screen, so that what covers the form is the same on every machine: Windows Forms clicks a control only
            // where no other window lies over it, and on the build machine one did.
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400), StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000) })
            using (FindingsList list = ListOn(form, findings, options))
            {
                var chosen = new List<string>();
                list.Chosen += (s, e) => chosen.Add(e.Finding.Title);
                findings.Raise(Set(false, Found("A", key: "1"), Found("B", key: "2"), Found("C", key: "3")));
                Assert.True(Until(() => list.Grid.Settled));
                foreach (int row in new[] { 1, 2, 0 })
                {
                    // Windows' own press on the row, at its middle, then the click and the release Windows Forms makes of it.
                    Rectangle cell = list.Grid.GetRowDisplayRectangle(row, true);
                    var at = new Point(cell.Left + cell.Width / 2, cell.Top + cell.Height / 2);
                    SendMessage(list.Grid.Handle, 0x0201, (IntPtr)1, (IntPtr)((at.Y << 16) | at.X));
                    foreach (string raise in new[] { "OnMouseClick", "OnMouseUp" })
                        typeof(Control).GetMethod(raise, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                            .Invoke(list.Grid, new object[] { new MouseEventArgs(MouseButtons.Left, 1, at.X, at.Y, 0) });
                    list.Grid.Capture = false;
                }
                Assert.Equal(new[] { "B", "A" }, chosen);
            }
        }

        [Fact]
        public void A_set_moves_the_view_for_no_ring_the_reader_does_not_see()
        {
            // The list is not focused, or its focused row was scrolled away: the first row shown keeps its place, as before.
            List<string> old = Enumerable.Range(0, 100).Select(Name).ToList();
            var findings = new Findings();
            foreach (bool focused in new[] { false, true })
            {
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
                using (var other = new TextBox { Dock = DockStyle.Top })
                using (FindingsList list = ListOn(form, findings))
                {
                    form.Controls.Add(other);
                    findings.Raise(Set(false, Titled(old)));
                    Assert.True(Until(() => list.Grid.Settled));
                    Assert.True(focused ? list.Grid.Focus() : other.Focus());
                    list.Grid.CurrentCell = list.Grid.Rows[focused ? 80 : 45].Cells[0];
                    list.Grid.FirstDisplayedScrollingRowIndex = 40;
                    Application.DoEvents();
                    findings.Raise(Set(false, Titled(old.Concat(Enumerable.Range(0, 20).Select(j => "B 041 n" + j.ToString("00", System.Globalization.CultureInfo.InvariantCulture))))));
                    Assert.True(Until(() => list.Grid.Settled));
                    Assert.Equal(40, list.Grid.FirstDisplayedScrollingRowIndex);
                }
            }
        }

        [Fact]
        public void A_set_whose_first_row_shown_falls_at_the_end_measures_the_rows_the_grid_shows_there()
        {
            // The first row shown lands on the last row, so the grid shows its last rows above it: the set's own task measures
            // them first, and doesn't wrap to the list's start, where new rows off the screen would take its measures (#1438
            // round 8, review B optional 1).
            List<string> old = Enumerable.Range(0, 100).Select(Name).ToList();
            IEnumerable<string> early = Enumerable.Range(0, 20).Select(j => "B 005 n" + j.ToString("00", System.Globalization.CultureInfo.InvariantCulture));
            IEnumerable<string> late = Enumerable.Range(0, 8).Select(j => "B 088 n" + j.ToString("00", System.Globalization.CultureInfo.InvariantCulture));
            var findings = new Findings();
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (FindingsList list = ListOn(form, findings))
            {
                findings.Raise(Set(false, Titled(old)));
                Assert.True(Until(() => list.Grid.Settled));
                list.Grid.FirstDisplayedScrollingRowIndex = 95;
                Application.DoEvents();
                var measured = new List<string>();
                list.Grid.HeightOf = (item, width) =>
                {
                    measured.Add(item.Finding.Title);
                    return 40;
                };
                list.Grid.SliceBudgetMs = 10000;
                findings.Raise(Set(false, Titled(old.Take(90).Concat(early).Concat(late).Concat(new[] { "B 089 z" }))));
                Assert.Equal(119, list.Grid.Rows.Count);
                int first = list.Grid.FirstDisplayedScrollingRowIndex, shown = list.Grid.DisplayedRowCount(true);
                Assert.True(first + shown == 119, "the grid shows its last rows: " + first + " + " + shown);
                for (int i = first; i < 119; i++)
                {
                    string title = list.Grid.Items[i].Finding.Title;
                    if (title.Contains(" n") || title.EndsWith(" z")) Assert.Contains(title, measured);
                }
            }
        }

        private static string Name(int i) => "B " + i.ToString("000", System.Globalization.CultureInfo.InvariantCulture);

        private static Finding[] Titled(IEnumerable<string> titles) => titles.Select(title => Found(title, key: "A-" + title)).ToArray();

        [Fact]
        public void A_grid_window_made_again_before_its_first_slice_posts_that_slice_once()
        {
            // WinForms keeps a call posted to a window it makes again, and posts it to the new one: the first slice stays counted,
            // and runs once (#1438 round 6, review B optional 4).
            var findings = new Findings();
            findings.Raise(Set(false, Many(40)));
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (var list = new FindingsList(findings, null, null, WindowTheme.From(PackRegistry.ClayLight), 96) { Dock = DockStyle.Fill })
            {
                form.Controls.Add(list);
                form.Show();
                int posted = list.Grid.FirstSlicesPosted;
                Assert.Equal(1, posted);
                typeof(Control).GetMethod("RecreateHandle", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    .Invoke(list.Grid, null);
                Assert.Equal(posted, list.Grid.FirstSlicesPosted);
                Assert.True(Until(() => list.Grid.Settled));
            }
        }

        [Fact]
        public void An_emptied_list_settles_after_a_new_width_and_its_timer_stops()
        {
            // A slice that measures nothing says so: an emptied list once ticked on after a new width, as the count of the last
            // slice that measured stood (#1438 round 6, review B optional 3).
            var findings = new Findings();
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (FindingsList list = ListOn(form, findings))
            {
                findings.Raise(Set(false, Found("Z-02 Warning (type P4)"), Found("K-01 Error", Severity.Error, "B-01")));
                Assert.True(Until(() => list.Grid.Settled));
                findings.Raise(Set(false, Found("Z-02 Warning (type P5)"), Found("K-01 Error", Severity.Error, "B-01")));
                Assert.True(Until(() => list.Grid.Settled));
                findings.Raise(Set(false));
                form.Width = 800;
                Assert.True(Until(() => !list.Grid.Measuring));
            }
        }

        [Fact]
        public void A_tick_of_the_measuring_that_throws_says_only_the_rows_heights_and_keeps_the_rows()
        {
            var findings = new Findings();
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (FindingsList list = ListOn(form, findings))
            {
                findings.Raise(Set(false, Found("Z-02 Warning (type P4)"), Found("K-01 Error", Severity.Error, "B-01")));
                Assert.True(Until(() => list.Grid.Settled));

                // A new width measures on a tick, and that throws: the rows stand, updated, and the note says only their
                // heights (#1438 round 5, review B optional 4).
                list.Grid.HeightOf = (item, width) => throw new InvalidOperationException("The words could not be measured.");
                form.Width = 800;
                Assert.True(Until(() => list.Note == FindingsList.NotSizedText));
                Assert.Equal(2, list.Shown.Count);
                Assert.Equal(2, list.Grid.Rows.Count);
            }
        }

        [Fact]
        public void No_tick_both_measures_rows_and_gives_every_row_its_height()
        {
            var findings = new Findings();
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (FindingsList list = ListOn(form, findings))
            {
                // The heights' pass takes a tick of its own, after the last slice: a tick that held both took 51.2 ms at
                // 1,005 rows (#1438 round 6). The same at a new width.
                findings.Raise(Set(false, Many(300)));
                Assert.True(Until(() => list.Grid.Settled));
                form.Width = 800;
                Assert.True(Until(() => list.Grid.Settled));
                Assert.Equal(0, list.Grid.RowsMeasuredInTheHeightsTick);
            }
        }

        [Fact]
        public void A_long_list_keeps_its_rows_shared_however_its_heights_change()
        {
            var findings = new Findings();
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (FindingsList list = ListOn(form, findings))
            {
                // The grid holds no row of its own for each finding: a row given its own height would no longer be shared, and
                // the rows' heights come from the grid's question for them (virtual mode; #1438 round 5, review B should 2).
                findings.Raise(Set(false, Many(300)));
                Assert.True(Until(() => list.Grid.Settled));
                int shared = Enumerable.Range(0, list.Grid.Rows.Count).Count(i => list.Grid.Rows.SharedRow(i).Index == -1);
                Assert.True(shared >= 290, shared + " of 300 rows are shared");

                // A set that adds many rows, and a new width, keep them shared.
                findings.Raise(Set(false, Many(600)));
                Assert.True(Until(() => list.Grid.Settled));
                form.Width = 800;
                Assert.True(Until(() => list.Grid.Settled));
                shared = Enumerable.Range(0, list.Grid.Rows.Count).Count(i => list.Grid.Rows.SharedRow(i).Index == -1);
                Assert.True(shared >= 590, shared + " of 600 rows are shared");
            }
        }

        [Fact]
        public void A_set_or_a_new_width_while_the_rows_are_measured_ends_with_every_row_at_its_height_at_the_width_shown()
        {
            var findings = new Findings();
            findings.Raise(Set(false, Many(60)));
            using (var list = new FindingsList(findings, null, null, WindowTheme.From(PackRegistry.ClayLight), 96) { Dock = DockStyle.Fill })
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            {
                list.Grid.SliceBudgetMs = 0;
                form.Controls.Add(list);
                form.Show();
                Assert.True(Until(() => list.Grid.Measures >= 5));
                Assert.False(list.Grid.Settled);

                // A set comes while the open still measures: its new rows join, and no row kept is measured twice at a width.
                findings.Raise(Set(false, Many(70)));
                Assert.True(Until(() => list.Grid.Measures >= 20));
                Assert.False(list.Grid.Settled);

                // The width changes while it still measures: it ends at the new width. The slice's own time back, so the
                // rest is measured at once.
                form.Width = 800;
                list.Grid.SliceBudgetMs = 30;
                Assert.True(Until(() => list.Grid.Settled));
                Assert.Equal(70, list.Grid.Rows.Count);
                int wide = list.Grid.Columns[0].Width;
                Assert.All(list.Grid.Rows.Cast<DataGridViewRow>(), r => Assert.True(r.Height > list.Grid.RowTemplate.Height));
                Assert.InRange(list.Grid.Measures, 70, 140);

                // The heights stand at the width shown: measured there again, each row is the height it stands at.
                using (var check = new FindingsList(findings, null, null, WindowTheme.From(PackRegistry.ClayLight), 96) { Dock = DockStyle.Fill })
                using (var other = new Form { ShowInTaskbar = false, Size = form.Size })
                {
                    other.Controls.Add(check);
                    other.Show();
                    Assert.True(Until(() => check.Grid.Settled));
                    Assert.Equal(wide, check.Grid.Columns[0].Width);
                    for (int i = 0; i < 70; i++) Assert.Equal(check.Grid.Rows[i].Height, list.Grid.Rows[i].Height);
                }
            }
        }

        [Fact]
        public void A_list_closed_while_its_rows_are_measured_stops_measuring_with_nothing_thrown()
        {
            var findings = new Findings();
            findings.Raise(Set(false, Many(200)));
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            {
                var list = new FindingsList(findings, null, null, WindowTheme.From(PackRegistry.ClayLight), 96) { Dock = DockStyle.Fill };
                list.Grid.SliceBudgetMs = 0;
                form.Controls.Add(list);
                form.Show();
                Assert.True(Until(() => list.Grid.Measures >= 3));
                int at = list.Grid.Measures;
                form.Controls.Remove(list);
                list.Dispose();

                // The timer's ticks stop with the grid: the thread's messages run on, and nothing more is measured.
                var clock = Stopwatch.StartNew();
                while (clock.ElapsedMilliseconds < 200)
                {
                    Application.DoEvents();
                    Thread.Sleep(5);
                }
                Assert.InRange(list.Grid.Measures, at, at + 1);
                Assert.True(list.Grid.IsDisposed);
            }
        }

        [Fact]
        public void The_skeleton_pulses_as_the_pages_does_where_Windows_animates_and_stands_still_where_it_does_not()
        {
            // One loading look with the page's skeleton: the same pulse where Windows' «Animation effects» is on, still where
            // it is off (#1438 round 5, review A should 1).
            foreach (bool animates in new[] { true, false })
            {
                var findings = new Findings();
                using (var list = new FindingsList(findings, null, null, WindowTheme.From(PackRegistry.ClayLight), 96, null, () => animates) { Dock = DockStyle.Fill })
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
                {
                    form.Controls.Add(list);
                    form.Show();
                    Application.DoEvents();
                    Assert.True(list.ShowsSkeleton);
                    Assert.Equal(animates, list.SkeletonPulses);
                }
            }
        }

        [Fact]
        public void The_list_s_loading_look_is_the_page_s_own_skeleton_its_first_bar_16_under_a_note()
        {
            // One loading look in the window: while a run is under way the list shows the page's skeleton, as a page shows while
            // it reads its data (the coordinator's ruling 6, #1644 -7973764542; #1599's shell read, -7976526504, part 2a),
            // named for the run. Its first bar starts at the page's padding, and 16 under a note, as a page's under its banners.
            var findings = new Findings();
            var options = new FindingsListOptions(null, "Failed, rows under it.", "Failed, no rows.", () => { });
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (FindingsList list = ListOn(form, findings, options))
            {
                Skeleton bars = list.Controls.OfType<Skeleton>().Single();
                Assert.Equal(FindingsShown.CheckingName, bars.Title);
                Assert.Equal(PageArea.Gap, bars.BarsTop);

                list.WaitMs = 50;
                Assert.True(Until(() => list.ShowsNoAnswer));
                bars = list.Controls.OfType<Skeleton>().Single();
                Assert.Equal(16, bars.BarsTop);
                Control note = list.Controls.Cast<Control>().Single(c => c.Name == FindingsList.FailedId);
                Assert.Equal(note.Bottom, bars.Top);
            }
        }

        [Fact]
        public void The_bars_ask_Windows_each_time_they_are_made_so_a_change_of_its_setting_holds_from_the_next_bars()
        {
            // A page asks for its skeleton each time it makes one, and the list's bars do the same: «Animation effects» turned
            // off while the window is open stills the next bars (#1438 round 6, review A should 1).
            bool animates = true;
            WindowTheme theme = WindowTheme.From(PackRegistry.ClayLight);
            var findings = new Findings();
            using (var list = new FindingsList(findings, null, null, theme, 96, null, () => animates) { Dock = DockStyle.Fill })
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            {
                form.Controls.Add(list);
                form.Show();
                Application.DoEvents();
                Assert.True(list.SkeletonPulses);
                animates = false;
                list.ApplyTheme(theme);
                Application.DoEvents();
                Assert.True(list.ShowsSkeleton);
                Assert.False(list.SkeletonPulses);
            }
        }

        [Fact]
        public void While_the_tables_were_never_read_no_bars_stand_and_once_they_are_read_the_skeleton_pulses()
        {
            // No check runs until the tables are read, and nothing loads, so the list shows its note and no bars, whatever
            // Windows' setting: a skeleton is a placeholder while content loads (skeleton.mdx@86c813ec:3; #1599's shell read,
            // -7976526504, part 2c). Once the tables are read the checks run: the skeleton comes, and pulses where Windows
            // animates (#1438 round 6, review A should 2; WCAG 2.2.2).
            bool read = false;
            var options = new FindingsListOptions(null, "Failed, rows under it.", "Failed, no rows.", () => { }, null, () => read);
            var findings = new Findings();
            using (var list = new FindingsList(findings, null, options, WindowTheme.From(PackRegistry.ClayLight), 96, null, () => true) { Dock = DockStyle.Fill })
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            {
                form.Controls.Add(list);
                form.Show();
                Application.DoEvents();
                Assert.False(list.ShowsSkeleton);
                Assert.Null(list.SkeletonName);
                Assert.Equal(FindingsListWords.Default.Unread, list.StateWords);
                read = true;
                list.TablesWereRead();
                Application.DoEvents();
                Assert.True(list.ShowsSkeleton);
                Assert.True(list.SkeletonPulses);
                Assert.Equal(FindingsShown.CheckingName, list.SkeletonName);
            }
        }

        [Fact]
        public void The_banners_take_C_s_words_and_stand_8_apart()
        {
            // C gives its banners 14 px Segoe UI (PageArea.NewFont) and stands them 8 apart (BannerStack); the list's do the
            // same (#1599's shell read, -7976526504, part 2e): here the note that the checks are taking long, and a press's
            // note under it.
            var findings = new Findings();
            var options = new FindingsListOptions(null, "Failed, rows under it.", "Failed, no rows.", () => { });
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (FindingsList list = ListOn(form, findings, options))
            {
                list.WaitMs = 50;
                Assert.True(Until(() => list.ShowsNoAnswer));
                list.Say("A press's note.");
                Control wait = list.Controls.Cast<Control>().Single(c => c.Name == FindingsList.FailedId);
                Control note = list.Controls.Cast<Control>().Single(c => c.Name == FindingsList.NoteId);
                foreach (Control banner in new[] { wait, note })
                {
                    Assert.Equal(mbi.platform.drawing.SceneRenderer.LabelTypeface, banner.Font.FontFamily.Name);
                    Assert.Equal(14f, banner.Font.Size);
                    Assert.Equal(GraphicsUnit.Pixel, banner.Font.Unit);
                }
                Assert.Equal(wait.Bottom + 8, note.Top);
                Skeleton bars = list.Controls.OfType<Skeleton>().Single();
                Assert.Equal(note.Bottom, bars.Top);
                Assert.Equal(16, bars.BarsTop);
            }
        }

        [Fact]
        public void The_list_says_the_words_its_module_gives_in_each_state()
        {
            // The states' words are the module's (FindingsListOptions.Words; ruling 6): the empty state, the note while the
            // tables were never read, the note while the checks take long, and Check again with its reason.
            var words = new FindingsListWords("Nothing here.", "Run again", "Running again.", "Still running.", "Not read yet.");
            bool read = false;
            var findings = new Findings();
            var options = new FindingsListOptions(null, "Failed, rows under it.", "Failed, no rows.", () => { }, null, () => read, words);
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (FindingsList list = ListOn(form, findings, options))
            {
                Assert.Equal("Not read yet.", list.StateWords);
                read = true;
                list.TablesWereRead();
                list.WaitMs = 50;
                Assert.True(Until(() => list.ShowsNoAnswer));
                Assert.Equal("Still running.", list.ChecksFailedWords);
                findings.Raise(Set(false));
                Assert.True(list.ShowsEmpty);
                EmptyState empty = list.Controls.OfType<EmptyState>().Single();
                Assert.Equal("Nothing here.", empty.Controls.Cast<Control>().Single(c => c.Name == "C1.words").Text);

                findings.Raise(Set(true));
                Button again = Descendants(list).OfType<Button>().Single(b => b.Name == FindingsList.CheckAgainId);
                Assert.Equal("Run again", again.Text);
                list.CheckAgain();
                Assert.Equal("Running again.", list.LastAnnouncement);
            }
        }

        [Fact]
        public void A_note_that_rows_could_not_be_sized_fits_one_row_and_goes_once_every_row_is_sized()
        {
            // One row is "the row"; and once a later measuring sizes every row, the note no longer holds (#1438 round 6, review
            // B optional 5).
            var findings = new Findings();
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (FindingsList list = ListOn(form, findings))
            {
                findings.Raise(Set(false, Found("Z-02 Warning (type P4)")));
                Assert.True(Until(() => list.Grid.Settled));
                bool fail = true;
                list.Grid.HeightOf = (item, width) =>
                {
                    if (fail) throw new InvalidOperationException("A measure that fails.");
                    return 40;
                };
                form.Width = 800;
                Assert.True(Until(() => list.Note != null));
                Assert.Equal(FindingsList.NotSizedOneText, list.Note);
                fail = false;
                form.Width = 700;
                Assert.True(Until(() => list.Grid.Settled));
                Assert.Null(list.Note);
            }
        }

        [Fact]
        public void The_rows_are_measured_once_the_list_has_its_window_at_its_width_and_not_before()
        {
            var findings = new Findings();
            findings.Raise(Set(false, Found("Z-02 Warning (type P4)"), Found("K-01 Error", Severity.Error, "B-01")));
            using (var list = new FindingsList(findings, null, null, WindowTheme.From(PackRegistry.ClayLight), 96) { Dock = DockStyle.Fill })
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            {
                // Made with no window: its rows are listed, and none is measured at a width no one sees (#1438 round 4, cost).
                Assert.Equal(2, list.Shown.Count);
                Assert.Equal(0, list.Grid.Measures);

                // Placed and shown: each row is measured once, at the width the window gives it.
                form.Controls.Add(list);
                form.Show();
                Assert.True(Until(() => list.Grid.Settled));
                Assert.Equal(2, list.Grid.Measures);
                Assert.All(list.Grid.Rows.Cast<DataGridViewRow>(), r => Assert.True(r.Height > list.Grid.RowTemplate.Height));
            }
        }

        /// <summary>
        /// The tests that need the list to keep the focus while messages are pumped. They run alone
        /// (<see cref="ActiveWindowTests"/>): without the focus the list rightly follows no ring (RingShows), and another
        /// test's window can take it. One failed on main so, as far as is known (run 51273484444): each failure says whether
        /// the list had the focus.
        /// </summary>
        [Collection(ActiveWindowTests.Name)]
        public class Ring
        {
            private static string Focus(FindingsList list) => list.Grid.Focused ? "; the list has the focus" : "; the list has lost the focus";

            [Theory]
            [InlineData(20)]   // more than FewRows: the rows are made again
            [InlineData(12)]   // few: they are put in one by one
            public void A_set_that_adds_rows_above_the_focused_row_keeps_its_ring_on_screen(int added)
            {
                // The view at B 040 and the focus on B 045: B 040 goes, and rows come after B 039. The first row shown kept its place
                // and left the ring rows below the screen (#1599's shell read at round 9, new finding 2).
                List<string> old = Enumerable.Range(0, 100).Select(Name).ToList();
                IEnumerable<string> come = Enumerable.Range(0, added).Select(j => "B 039 n" + j.ToString("00", System.Globalization.CultureInfo.InvariantCulture));
                var findings = new Findings();
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
                using (FindingsList list = ListOn(form, findings))
                {
                    findings.Raise(Set(false, Titled(old)));
                    Assert.True(Until(() => list.Grid.Settled));
                    Assert.True(list.Grid.Focus());
                    list.Grid.CurrentCell = list.Grid.Rows[45].Cells[0];
                    list.Grid.FirstDisplayedScrollingRowIndex = 40;
                    Application.DoEvents();
                    Assert.True(RingInView(list), "the ring is on screen before the set" + Focus(list));
                    findings.Raise(Set(false, Titled(old.Where(title => title != "B 040").Concat(come))));
                    Assert.Equal("B 045", list.Grid.Items[list.Grid.CurrentCellAddress.Y].Finding.Title);
                    Assert.True(RingInView(list), "the ring is on screen after the set" + Focus(list));
                    Assert.True(Until(() => list.Grid.Settled));
                    Assert.True(RingInView(list), "the ring is on screen once every row is measured" + Focus(list));
                }
            }

            [Fact]
            public void Rows_that_grow_above_the_focused_row_as_they_are_measured_keep_its_ring_on_screen()
            {
                // A new width measures the rows again, on ticks: the rows above the focused row grow, and would push it off the
                // screen with the first row shown kept.
                var findings = new Findings();
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
                using (FindingsList list = ListOn(form, findings))
                {
                    findings.Raise(Set(false, Titled(Enumerable.Range(0, 100).Select(Name))));
                    Assert.True(Until(() => list.Grid.Settled));
                    Assert.True(list.Grid.Focus());
                    list.Grid.FirstDisplayedScrollingRowIndex = 40;
                    int last = 40 + list.Grid.DisplayedRowCount(false) - 1;
                    list.Grid.CurrentCell = list.Grid.Rows[last].Cells[0];
                    Application.DoEvents();
                    Assert.True(RingInView(list), "the ring is on screen before" + Focus(list));
                    list.Grid.HeightOf = (item, width) => 90;
                    form.Width -= 40;
                    Assert.True(Until(() => list.Grid.Settled));
                    Assert.Equal(last, list.Grid.CurrentCellAddress.Y);
                    Assert.True(RingInView(list), "the ring is on screen after" + Focus(list));
                }
            }

            [Theory]
            [InlineData(false, 600)]
            [InlineData(true, 600)]
            [InlineData(false, 340)]
            [InlineData(true, 340)]
            public void A_banner_that_comes_over_the_rows_keeps_the_focused_row_s_ring_on_screen(bool failed, int width)
            {
                // The focus on the last row shown whole, then a banner: a press that couldn't go, or checks that failed. The banner
                // takes the grid's height from its foot, where the ring is (#1438 round 9, the tests' review, blocker 1).
                const string long_ = "The value being typed in Longitudinal isn't accepted. Correct it or press Esc, then choose the issue again.";
                Finding[] rows = Titled(Enumerable.Range(0, 100).Select(Name));
                var findings = new Findings();
                var options = new FindingsListOptions(null, long_, long_, () => { });
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(width, 400) })
                using (FindingsList list = ListOn(form, findings, options))
                {
                    findings.Raise(Set(false, rows));
                    Assert.True(Until(() => list.Grid.Settled));
                    Assert.True(list.Grid.Focus());
                    list.Grid.FirstDisplayedScrollingRowIndex = 40;
                    int last = 40 + list.Grid.DisplayedRowCount(false) - 1;
                    list.Grid.CurrentCell = list.Grid.Rows[last].Cells[0];
                    Application.DoEvents();
                    Assert.True(RingInView(list), "the ring is on screen before" + Focus(list));
                    if (failed) findings.Raise(Set(true, rows));
                    else list.Say(long_);
                    Assert.True(Until(() => list.Grid.Settled));
                    Assert.Equal(last, list.Grid.CurrentCellAddress.Y);
                    Assert.True(RingInView(list), "the ring is on screen under the banner" + Focus(list));
                    // Just far enough: one row more above would not fit.
                    int top = list.Grid.FirstDisplayedScrollingRowIndex;
                    Assert.True(top > 40);
                    Assert.True(Enumerable.Range(top - 1, last - top + 2).Sum(i => list.Grid.GivenHeight(i)) > list.Grid.ClientSize.Height);

                    // No room for a row at all, and room again: nothing throws, and the row keeps the focus.
                    form.Height = 60;
                    form.Height = 400;
                    Application.DoEvents();
                    Assert.Equal(last, list.Grid.CurrentCellAddress.Y);
                }
            }
        }
    }
}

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

        // Pumps the thread's messages until the list says what the test waits for, or two seconds pass.
        private static bool Until(Func<bool> done)
        {
            var clock = Stopwatch.StartNew();
            while (!done() && clock.ElapsedMilliseconds < 2000)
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
                // A row added at the end: the row that was last paints again to gain its line, and the new last row too.
                findings.Raise(Set(false, Found("A one", key: "A-01"), Found("B two", key: "A-02"), Found("C three", key: "A-03")));
                Assert.True(Until(() => list.Grid.Rows.Count == 3));
                Assert.Equal(new[] { 1, 2 }, list.Grid.LastRepainted);
                // The last row taken away: the row that is last now paints again to lose its line.
                findings.Raise(Set(false, Found("A one", key: "A-01"), Found("B two", key: "A-02")));
                Assert.True(Until(() => list.Grid.Rows.Count == 2));
                Assert.Equal(new[] { 1 }, list.Grid.LastRepainted);
            }
        }

        [Fact]
        public void The_lines_under_a_title_take_concept_v26_s_fg3_and_keep_4_5_to_1_on_a_hovered_row()
        {
            var findings = new Findings();
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            {
                FindingsList list = ListOn(form, findings);
                // v26's --fg3 is the window's InactiveForeground: 4.58:1 on Clay light's background. On the hover fill it is
                // 4.16:1, under 4.5:1, so a hovered row's lines take the hover foreground.
                WindowTheme light = WindowTheme.From(PackRegistry.ClayLight);
                Assert.Equal(light.InactiveForeground.ToArgb(), list.LinesInk(false).ToArgb());
                Assert.Equal(light.HoverForeground.ToArgb(), list.LinesInk(true).ToArgb());
                // Clay dark's keeps 4.56:1 on its hover fill.
                WindowTheme dark = WindowTheme.From(PackRegistry.ClayDark);
                list.ApplyTheme(dark);
                Assert.Equal(dark.InactiveForeground.ToArgb(), list.LinesInk(false).ToArgb());
                Assert.Equal(dark.InactiveForeground.ToArgb(), list.LinesInk(true).ToArgb());
                // In a contrast theme the lines keep WindowText: Windows keeps GrayText for disabled text.
                WindowTheme contrast = WindowTheme.Contrast();
                list.ApplyTheme(contrast);
                Assert.Equal(contrast.Foreground.ToArgb(), list.LinesInk(false).ToArgb());
                Assert.Equal(contrast.HoverForeground.ToArgb(), list.LinesInk(true).ToArgb());
            }
        }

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
                Assert.Equal(FindingsList.NoAnswerText, list.ChecksFailedWords);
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
            Assert.True(FindingsList.Same(FindingsDiff.Compare(before, Set(false, Found("Z-02 Warning (type P4)")), null)));

            // A finding that comes, or goes.
            Assert.False(FindingsList.Same(FindingsDiff.Compare(before, Set(false, Found("Z-02 Warning (type P4)"), Found("K-01 Error", Severity.Error, "A-02")), null)));
            Assert.False(FindingsList.Same(FindingsDiff.Compare(before, Set(false), null)));
            // A kept finding with other words, another kind, or another detail.
            Assert.False(FindingsList.Same(FindingsDiff.Compare(before, Set(false, Found("Z-02 Warning (type P5)")), null)));
            Assert.False(FindingsList.Same(FindingsDiff.Compare(before, Set(false, Found("Z-02 Warning (type P4)", Severity.Error)), null)));
            Assert.False(FindingsList.Same(FindingsDiff.Compare(before, Set(false, Found("Z-02 Warning (type P4)", detail: "More")), null)));
            // The checks failing, and the first run after none.
            Assert.False(FindingsList.Same(FindingsDiff.Compare(before, Set(true, Found("Z-02 Warning (type P4)")), null)));
            Assert.False(FindingsList.Same(FindingsDiff.Compare(FindingSet.Empty, Set(false), null)));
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
                Assert.Equal(FindingsList.EmptyText, list.LastAnnouncement);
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
                Assert.Equal(FindingsList.CheckingAgainText, list.LastAnnouncement);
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
                Assert.Equal(FindingsList.CheckingAgainText, list.LastAnnouncement);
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
                // Excel refused every read at the open: no check has started, and the list says so at once, over the skeleton,
                // where it would have said after the wait that the checks are taking long (#1438 round 4).
                Assert.True(list.WaitsForTables);
                Assert.Equal(FindingsList.UnreadText, list.ChecksFailedWords);
                Assert.True(list.ShowsSkeleton);
                Thread.Sleep(150);
                Application.DoEvents();
                Assert.Equal(FindingsList.UnreadText, list.ChecksFailedWords);
                Assert.False(list.ShowsNoAnswer);

                // Its × closes it, as the wait's note.
                PressClose(list);
                Assert.True(Until(() => !list.ShowsChecksFailed));
                Assert.True(list.ShowsSkeleton);

                // The tables are read at last: the list waits for the checks, as at a first showing, and says it once the wait
                // is over.
                read = true;
                list.TablesWereRead();
                Assert.False(list.WaitsForTables);
                Assert.Null(list.ChecksFailedWords);
                Assert.True(Until(() => list.ShowsNoAnswer));
                Assert.Equal(FindingsList.NoAnswerText, list.ChecksFailedWords);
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
        public void A_set_that_takes_away_the_first_row_shown_keeps_its_index_and_measures_the_rows_there()
        {
            // The finding at the top goes, and new rows come above where it was: the grid keeps the first row shown at its
            // index, as the current row is kept, and the set's own task measures the rows there (#1438 round 7, review B
            // optional 3).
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
        public void The_bars_take_the_page_skeleton_s_shade_at_each_moment_of_the_pulse()
        {
            // One pulse in the window: 1,000 ms into its round, halfway, the bars are the page skeleton's shade of that moment,
            // half the skeleton colour over the background (#1438 round 6, review A should 1).
            WindowTheme theme = WindowTheme.From(PackRegistry.ClayLight);
            var findings = new Findings();
            using (var list = new FindingsList(findings, null, null, theme, 96, null, () => true) { Dock = DockStyle.Fill, PulseClock = () => 1000 })
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            {
                form.Controls.Add(list);
                form.Show();
                Application.DoEvents();
                Control bars = list.Controls.Cast<Control>().Single(c => c.Name == "Issues.skeleton");
                using (var bitmap = new Bitmap(bars.Width, bars.Height))
                {
                    bars.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bars.Size));
                    // The first bar's middle: 16 in and 24 high, at 96 DPI (GenericSkeletonLoader's p-4 and py-3).
                    Color drawn = bitmap.GetPixel(bars.Width / 2, 16 + 12);
                    Assert.Equal(Skeleton.Shade(theme.Page.Skeleton, theme.Background, 1000).ToArgb(), drawn.ToArgb());
                    Assert.NotEqual(theme.Page.Skeleton.ToArgb(), drawn.ToArgb());
                }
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
        public void While_the_tables_were_never_read_the_bars_stand_still_and_say_they_wait()
        {
            // No check runs until the tables are read, so the bars don't pulse, whatever Windows' setting, and their name is
            // the status item's words. Once the tables are read the checks run: the bars pulse, under their own name (#1438
            // round 6, review A should 2; WCAG 2.2.2).
            bool read = false;
            var options = new FindingsListOptions(null, "Failed, rows under it.", "Failed, no rows.", () => { }, null, () => read);
            var findings = new Findings();
            using (var list = new FindingsList(findings, null, options, WindowTheme.From(PackRegistry.ClayLight), 96, null, () => true) { Dock = DockStyle.Fill })
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            {
                form.Controls.Add(list);
                form.Show();
                Application.DoEvents();
                Assert.True(list.ShowsSkeleton);
                Assert.False(list.SkeletonPulses);
                Assert.Equal(FindingsList.WaitingName, list.SkeletonName);
                read = true;
                list.TablesWereRead();
                Application.DoEvents();
                Assert.True(list.SkeletonPulses);
                Assert.Equal(FindingsList.CheckingName, list.SkeletonName);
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
    }
}

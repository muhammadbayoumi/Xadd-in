using System;
using System.Diagnostics;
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

        [Fact]
        public void Checks_that_do_not_answer_in_time_are_said_and_a_late_answer_replaces_the_words()
        {
            var findings = new Findings();
            int checkedAgain = 0;
            var options = new FindingsListOptions(null, "Failed, rows under it.", "Failed, no rows.", () => checkedAgain++);
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
            using (var list = new FindingsList(findings, null, options, WindowTheme.From(PackRegistry.ClayLight), 96) { Dock = DockStyle.Fill })
            {
                int said = 0;
                list.NoAnswer += (s, e) => said++;
                list.WaitMs = 50;
                form.Controls.Add(list);
                // Shown, on the test's own desktop: a list no one sees waits to fill until it is shown.
                form.Show();
                Assert.True(list.ShowsSkeleton);

                // No set within the wait: the skeleton goes and the banner says so, once.
                Assert.True(Until(() => list.ShowsNoAnswer));
                Assert.False(list.ShowsSkeleton);
                Assert.Equal(FindingsList.NoAnswerText, list.ChecksFailedWords);
                Assert.Equal(1, said);

                // The answer that comes later replaces the words: here, no issues.
                findings.Raise(Set(false));
                Assert.False(list.ShowsNoAnswer);
                Assert.False(list.ShowsChecksFailed);
                Assert.True(list.ShowsEmpty);
                Thread.Sleep(80);
                Application.DoEvents();
                Assert.Equal(1, said);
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
    }
}

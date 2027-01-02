using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.window.core;
using Xunit;

namespace RebarX.UI.Tests
{
    // RebarX's validator (#870 part 3): made beside the service where the context gives a scheduler, started once after the
    // open's read, run again after the debounce of each change, and disposed with the content.
    public partial class RebarXEditingTests
    {
        private static string SpiralZonesId => RebarXTables.SpiralZones.TableId;

        [Fact]
        public void Validator_AfterTheFirstRead_HoldsRebarXFindings()
        {
            var clock = new FakeScheduler();
            var store = new Store(SpiralZonesId);
            With(store, rig =>
            {
                IFindingsView findings = rig.Content.Findings;
                Assert.NotNull(findings);
                // Started at the open with no debounce: stage 2 is under way, its result still to be posted.
                Assert.Equal(1, clock.Started);
                Assert.Empty(clock.Live);
                Assert.Same(FindingSet.Empty, findings.Current);
                int raised = 0;
                findings.Changed += (sender, change) => raised++;

                rig.Context.RunPosted();

                Assert.Equal(1, raised);
                // A type with no spiral zones: Z-02, from RebarXFindings (stage 2).
                Assert.Contains(findings.Current.Findings, f => f.RuleId == PileRules.NoZones);
                Assert.Empty(rig.Context.Errors);
            }, make: WithScheduler(store, clock));
        }

        [Fact]
        public void Validator_AChange_RunsAgainAfterTheDebounce_NotBefore()
        {
            var clock = new FakeScheduler();
            var store = new Store();
            With(store, rig =>
            {
                rig.Context.RunPosted();
                IFindingsView findings = rig.Content.Findings;
                Assert.DoesNotContain(findings.Current.Findings, f => f.SectionId == RebarXContent.PilesPage);

                // A number column typed as text in the sheet: a read problem, stage 1's, counted on the Piles page.
                store.Tables.SetCell(PileTables.Piles, Sheet.HeaderRow + 1, RebarXTables.Piles.Columns[2].Header, CellValue.FromText("abc"));
                store.Changed(PileTables.Piles);
                rig.Context.RunPosted();

                // The change waits out the host's debounce; nothing ran yet.
                Assert.Equal(1, clock.Started);
                Assert.Equal(ShellContextValidationDebounce, Assert.Single(clock.Live).Delay);
                Assert.DoesNotContain(findings.Current.Findings, f => f.SectionId == RebarXContent.PilesPage);

                clock.Elapse();
                rig.Context.RunPosted();

                Assert.Equal(2, clock.Started);
                Assert.Contains(findings.Current.Findings, f => f.SectionId == RebarXContent.PilesPage);
            }, make: WithScheduler(store, clock));
        }

        [Fact]
        public void Validator_NoScheduler_NoneIsMade_AndTheContentWorks()
        {
            var store = new Store();
            With(store, rig =>
            {
                Assert.Null(rig.Content.Findings);
                Assert.Single(rig.Open(RebarXContent.PilesPage));
                Assert.Equal(0, rig.Context.Posted);
            });
        }

        [Theory]
        [InlineData(true, false)]
        [InlineData(false, true)]
        public void Validator_NoDispatcherOrNoLog_NoneIsMade_AndTheContentWorks(bool withoutDispatcher, bool withoutLog)
        {
            var clock = new FakeScheduler();
            var store = new Store();
            With(store, rig =>
            {
                // The validator publishes through the dispatcher and records a failed run in the log: without either, none.
                Assert.Null(rig.Content.Findings);
                Assert.Equal(0, clock.Started);
                Assert.Single(rig.Open(RebarXContent.PilesPage));
            }, make: context =>
            {
                var editing = (EditingContext)context;
                editing.Scheduler = clock;
                editing.WithoutDispatcher = withoutDispatcher;
                editing.WithoutLog = withoutLog;
                return new RebarXContent(context, store.Counted, hasher: TextHasher.Instance, workbook: Workbook, store: store);
            });
        }

        [Fact]
        public void Validator_NoService_NoneIsMade()
        {
            var clock = new FakeScheduler();
            var store = new Store();
            With(store, rig =>
            {
                Assert.Null(rig.Content.Findings);
                Assert.Equal(0, clock.Started);
            }, withStore: false, make: context =>
            {
                ((EditingContext)context).Scheduler = clock;
                return new RebarXContent(context, store.Counted, hasher: TextHasher.Instance, workbook: Workbook, store: null);
            });
        }

        [Fact]
        public void Validator_DisposedWithTheContent_DropsTheRunInFlight()
        {
            var clock = new FakeScheduler();
            var store = new Store(SpiralZonesId);
            IFindingsView findings = null;
            EditingContext context = null;
            int raised = 0;
            With(store, rig =>
            {
                // The first run's stage 2 is done, its result posted and not yet published, as the content goes.
                findings = rig.Content.Findings;
                findings.Changed += (sender, change) => raised++;
                context = rig.Context;
                Assert.Equal(1, clock.Started);
            }, make: WithScheduler(store, clock));

            context.RunPosted();
            Assert.Equal(0, raised);
            Assert.Same(FindingSet.Empty, findings.Current);
        }

        /// <summary>RebarX's own checks see that the content is gone, and stop (#1476).</summary>
        [Fact]
        public void Validator_DisposedWithTheContent_CancelsTheChecksItHolds()
        {
            var clock = new FakeScheduler { Holds = true };
            var store = new Store(SpiralZonesId);
            With(store, rig => Assert.Equal(1, clock.Started), make: WithScheduler(store, clock));

            Assert.ThrowsAny<OperationCanceledException>(clock.Held);
        }

        /// <summary>A newer change stops the checks of the one before it, and its own run to the end (#1476).</summary>
        [Fact]
        public void A_newer_change_cancels_the_checks_before_it()
        {
            var clock = new FakeScheduler { Holds = true };
            var store = new Store(SpiralZonesId);
            With(store, rig =>
            {
                rig.Context.RunPosted();
                Action first = clock.Held;
                store.Tables.SetCell(PileTables.Piles, Sheet.HeaderRow + 1, RebarXTables.Piles.Columns[2].Header, CellValue.FromNumber(4321));
                store.Changed(PileTables.Piles);
                rig.Context.RunPosted();
                clock.Elapse();
                Assert.Equal(2, clock.Started);

                Assert.ThrowsAny<OperationCanceledException>(first);
                rig.Context.RunPosted();
                Assert.DoesNotContain(rig.Content.Findings.Current.Findings, f => f.RuleId == PileRules.NoZones);

                clock.Held();
                rig.Context.RunPosted();
                Assert.Contains(rig.Content.Findings.Current.Findings, f => f.RuleId == PileRules.NoZones);
            }, make: WithScheduler(store, clock));
        }

        [Fact]
        public void Validator_DisposedWithTheContent_CancelsTheWait()
        {
            var clock = new FakeScheduler();
            var store = new Store();
            With(store, rig =>
            {
                rig.Context.RunPosted();
                store.Tables.SetCell(PileTables.Piles, Sheet.HeaderRow + 1, RebarXTables.Piles.Columns[2].Header, CellValue.FromNumber(4321));
                store.Changed(PileTables.Piles);
                rig.Context.RunPosted();
                Assert.Single(clock.Live);
            }, make: WithScheduler(store, clock));

            // The change's wait went with the content: no run after it.
            Assert.Empty(clock.Live);
            clock.Elapse();
            Assert.Equal(1, clock.Started);
        }

        [Fact]
        public void Findings_AreMarkedOnTheGrid_AndFollowTheNextRun()
        {
            var clock = new FakeScheduler();
            var store = new Store(SpiralZonesId);
            With(store, rig =>
            {
                TableView types = rig.Open(RebarXContent.PileTypesPage).Single();
                TableEditor grid = Grid(types);
                Assert.DoesNotContain(grid.Rows.Cast<System.Windows.Forms.DataGridViewRow>(), r => r.Cells[0].ErrorText.Length > 0);

                rig.Context.RunPosted();

                // Z-02 (part 2) names the pile type with no spiral zones: its row in Pile types shows it.
                Finding z02 = rig.Content.Findings.Current.Findings.First(f => f.RuleId == PileRules.NoZones);
                Assert.Contains(grid.Rows.Cast<System.Windows.Forms.DataGridViewRow>(), r => r.Cells[0].ErrorText == "Warning: " + z02.Title);

                // A disposed view follows nothing: the next run raises no mark on it, and throws nothing.
                types.Dispose();
                store.Tables.SetCell(PileTables.Piles, Sheet.HeaderRow + 1, RebarXTables.Piles.Columns[2].Header, CellValue.FromNumber(4321));
                store.Changed(PileTables.Piles);
                rig.Context.RunPosted();
                clock.Elapse();
                rig.Context.RunPosted();
                Assert.Equal(2, clock.Started);
                Assert.Empty(rig.Context.Errors);
            }, make: WithScheduler(store, clock));
        }

        // The real presses: each ends the row being typed before it reads the tables (#1916).
        [Theory]
        [InlineData("calculate")]
        [InlineData("export")]
        [InlineData("folder")]
        public void A_press_that_needs_the_tables_judges_the_row_being_typed(string press)
        {
            var clock = new FakeScheduler();
            var store = new Store();
            With(store, rig =>
            {
                TableView view = rig.Open(RebarXContent.PileTypesPage).Single();
                rig.Context.RunPosted();
                Func<int> errors = () => rig.Content.Findings.Current.Findings.Count(f => f.Severity == Severity.Error);
                int before = errors();
                Type(Grid(view), 1, RebarXTables.PileTypes.Columns[0].Header, "P9");
                for (int i = 0; i < 3; i++) { System.Windows.Forms.Application.DoEvents(); rig.Context.RunPosted(); clock.Elapse(); rig.Context.RunPosted(); }
                Assert.NotEqual(0, view.TypedRow);
                Assert.Equal(before, errors());

                if (press == "calculate") Assert.True(rig.Content.Content.StatusItems.Single(i => i.Id == RebarXContent.CalculateAction).Place.Press());
                else
                {
                    string folder = System.IO.Directory.CreateDirectory(System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
                    try
                    {
                        rig.Context.Dialogs = new SavingDialogs { Folder = folder };
                        PageAction export = rig.Content.Content.Page(RebarXContent.PilesPage).Export;
                        // The folder's dialog is closed with no folder chosen: the row is judged before it opens.
                        if (press == "folder") Press(export);
                        else
                        {
                            Press(export.Alternatives.Single(a => a.Id == "rebarx.export-pdf"));
                            Assert.Contains("2 errors", rig.Content.Content.StatusItems.Single(i => i.Text.StartsWith("Saved", StringComparison.Ordinal)).Text);
                        }
                    }
                    finally { System.IO.Directory.Delete(folder, true); }
                }

                rig.Context.RunPosted();
                Assert.Equal(before + 2, errors());
            }, make: context =>
            {
                ((EditingContext)context).Scheduler = clock;
                return new RebarXContent(context, store.Counted, new RefusingSheets(), TextHasher.Instance, Workbook, store: store,
                                         results: new mbi.project.file.ResultWorkbook());
            });
        }

        private sealed class SavingDialogs : IDialogs
        {
            public string Folder;
            public string ChooseFolder(string title) => null;
            public string SaveFile(string title, string fileName, string filter) => System.IO.Path.Combine(Folder, fileName);
            public void Inform(string title, string message) { }
            public void Warn(string title, string message) { }
            public void Success(string title, string message) { }
            public bool Confirm(string title, string message, string confirmLabel, ButtonEmphasis emphasis) => false;
            public void Error(string title, string message) => throw new InvalidOperationException(message);
            public bool Confirm(string title, string message, string confirmLabel) => false;
        }

        private sealed class RefusingSheets : IResultSheets
        {
            public ResultSheetsWrite Write(WorkbookRef workbook, ResultSheetSet set, string inputFingerprint, ResultSheetAgreements agreed) => throw new InvalidOperationException();
        }

        // #1897: the mark on a name typed twice is the Issues tab's line, not the table's own about "the key" beside it.
        [Fact]
        public void A_repeated_pile_s_mark_reads_as_the_Issues_tab_does()
        {
            var clock = new FakeScheduler();
            var store = new Store();
            With(store, rig =>
            {
                TableEditor grid = Grid(rig.Open(RebarXContent.PilesPage).Single());
                store.Tables.SetCell(PileTables.Piles, Sheet.HeaderRow + 2, RebarXTables.Piles.Columns[0].Header, CellValue.FromText("P1"));
                store.Changed(PileTables.Piles);
                rig.Context.RunPosted();
                System.Windows.Forms.Application.DoEvents();
                clock.Elapse();
                rig.Context.RunPosted();

                string[] marks = grid.Rows.Cast<System.Windows.Forms.DataGridViewRow>().SelectMany(r => r.Cells.Cast<System.Windows.Forms.DataGridViewCell>())
                                     .Select(c => c.ErrorText).Where(t => t.Length > 0).ToArray();
                Assert.Contains(marks, m => m.Contains("Pile P1 is on rows 5, 6 of Piles."));
                Assert.DoesNotContain(marks, m => m.Contains("key"));
            }, make: WithScheduler(store, clock));
        }

        [Fact]
        public void SectionOf_ATable_IsThePageThatShowsIt()
        {
            Assert.Equal(RebarXContent.PilesPage, RebarXContent.SectionOf(RebarXTables.Piles.TableId));
            Assert.Equal(RebarXContent.CagePage, RebarXContent.SectionOf(SpiralZonesId));
            Assert.Equal(RebarXContent.SettingsPage, RebarXContent.SectionOf(RebarXTables.Settings.TableId));
            Assert.Null(RebarXContent.SectionOf("NoSuchTable"));
        }

        private static readonly TimeSpan ShellContextValidationDebounce = mbi.platform.hosting.ShellContextValidation.Debounce;

        private static Func<mbi.platform.hosting.IShellContext, RebarXContent> WithScheduler(Store store, FakeScheduler clock) => context =>
        {
            ((EditingContext)context).Scheduler = clock;
            return new RebarXContent(context, store.Counted, hasher: TextHasher.Instance, workbook: Workbook, store: store);
        };

        /// <summary>The host's scheduler with no clock and no thread: a wait runs on <see cref="Elapse"/>, stage 2 at once.</summary>
        private sealed class FakeScheduler : IValidationScheduler
        {
            private readonly List<Wait> _waits = new List<Wait>();

            public int Started { get; private set; }

            /// <summary>Stage 2 fails, as when RebarX's checks throw.</summary>
            public bool Fails { get; set; }

            /// <summary>The waits neither run nor disposed.</summary>
            public IReadOnlyList<Wait> Live => _waits.Where(w => !w.Done).ToList();

            public IDisposable After(TimeSpan delay, Action action)
            {
                var wait = new Wait(delay, action);
                _waits.Add(wait);
                return wait;
            }

            /// <summary>Stage 2 waits for <see cref="Held"/>, as on a pool thread the host has not run yet.</summary>
            public bool Holds { get; set; }

            /// <summary>Runs the last stage 2 held.</summary>
            public Action Held { get; private set; }

            public Task<T> Background<T>(Func<Task<T>> work)
            {
                Started++;
                if (Holds)
                {
                    var done = new TaskCompletionSource<T>();
                    Held = () =>
                    {
                        try
                        {
                            done.SetResult(work().GetAwaiter().GetResult());
                        }
                        catch (OperationCanceledException)
                        {
                            done.SetCanceled();
                            throw;
                        }
                    };
                    return done.Task;
                }
                return Fails ? Task.FromException<T>(new InvalidOperationException("The checks threw.")) : work();
            }

            /// <summary>Runs every live wait, as the timer would once its delay ends.</summary>
            public void Elapse()
            {
                foreach (Wait wait in Live)
                {
                    wait.Done = true;
                    wait.Action();
                }
            }

            internal sealed class Wait : IDisposable
            {
                public Wait(TimeSpan delay, Action action)
                {
                    Delay = delay;
                    Action = action;
                }

                public TimeSpan Delay { get; }
                public Action Action { get; }
                public bool Done { get; set; }
                public void Dispose() => Done = true;
            }
        }
    }
}

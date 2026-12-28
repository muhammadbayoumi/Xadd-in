using System;
using System.Collections.Generic;
using System.IO;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.stationx.core;
using mbi.stationx.ui;
using mbi.window.core;
using mbi.window.pages;
using Xunit;

namespace StationX.Pages.Tests
{
    public sealed partial class AlignmentPageTests
    {
        private sealed class ExportTimer : IDisposable
        {
            private readonly Action _tick;
            internal bool Disposed { get; private set; }
            internal ExportTimer(Action tick) => _tick = tick;
            public void Dispose() => Disposed = true;
            internal void Fire()
            {
                if (Disposed) return;
                Dispose();
                _tick();
            }
        }

        private sealed class FakeExport : IStationExport
        {
            internal readonly List<(bool Cad, ProjectRead Read, Sheet Sheet, string Name)> Calls =
                new List<(bool, ProjectRead, Sheet, string)>();
            internal Action<Func<bool>> DuringDialog;
            internal string Result;
            internal ExportTimer Timer;

            public string Run(bool cad, ProjectRead read, Sheet sheet, string projectName, Func<bool> alive)
            {
                Assert.True(alive());
                Calls.Add((cad, read, sheet, projectName));
                DuringDialog?.Invoke(alive);
                return Result;
            }

            public IDisposable After(int milliseconds, Action action)
            {
                Assert.True(milliseconds > 0);
                return Timer = new ExportTimer(action);
            }
        }

        private StationPages WithDrawing(FakeExport host)
        {
            var font = File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));
            return new StationPages(_project, Work, font, host);
        }

        private static DrawingView PrintedPlan(StationPages pages) =>
            Assert.IsType<DrawingBody>(pages.Body("drawing")).Shown;

        [Fact]
        public void Drawing_blocks_both_export_buttons_without_geometry_or_during_row_entry()
        {
            var host = new FakeExport();
            using (var pages = WithDrawing(host))
            {
                var pdf = pages.Content.Page("drawing").Export;
                var cad = Assert.Single(pdf.Alternatives);
                Assert.Equal("Export PDF", pdf.Label);
                Assert.Equal("Export CAD (DWG + DXF)", cad.Label);
                Assert.Null(PrintedPlan(pages).Sheet);
                Assert.NotEmpty(PrintedPlan(pages).WhyNone);
                Assert.False(Press(pdf));
                Assert.False(Press(cad));

                Start();
                Add(1, "Straight", 100);
                pages.Typing(new TypedRow(T2, 0));
                Assert.False(Press(pdf));
                Assert.False(Press(cad));
                Assert.Empty(host.Calls);
                pages.Typing(null);
                Assert.True(Press(pdf));
                Assert.Single(host.Calls);
            }
        }

        [Fact]
        public void Exports_share_the_printed_sheet_and_follow_edits_and_undo()
        {
            Start();
            Add(1, "Straight", 100);
            var host = new FakeExport();
            using (var pages = WithDrawing(host))
            {
                var pdf = pages.Content.Page("drawing").Export;
                var cad = Assert.Single(pdf.Alternatives);
                var original = PrintedPlan(pages).Sheet;
                Assert.Same(SheetSize.A3, original.Size);
                Assert.Same(original, PrintedPlan(pages).Sheet);
                var snapshot = _project.Edits.Current;
                Assert.True(Press(pdf));
                Assert.True(Press(cad));
                Assert.False(host.Calls[0].Cad);
                Assert.True(host.Calls[1].Cad);
                Assert.All(host.Calls, call =>
                {
                    Assert.Same(original, call.Sheet);
                    Assert.Same(Work.Read, call.Read);
                    Assert.Equal(_project.Name, call.Name);
                });
                Assert.Same(snapshot, _project.Edits.Current);

                var changed = new List<string>();
                pages.BodyChanged += changed.Add;
                Add(2, "Straight", 25);
                Assert.Contains("drawing", changed);
                var extended = PrintedPlan(pages).Sheet;
                Assert.NotSame(original, extended);
                Assert.True(Press(cad));
                Assert.Same(extended, host.Calls[2].Sheet);
                Assert.Equal(2, host.Calls[2].Read.ElementRows.Count);
                changed.Clear();
                Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
                Drain();
                Assert.Contains("drawing", changed);
                Assert.True(Press(pdf));
                Assert.NotSame(extended, host.Calls[3].Sheet);
                Assert.Same(PrintedPlan(pages).Sheet, host.Calls[3].Sheet);
                Assert.Single(host.Calls[3].Read.ElementRows);
            }
        }

        [Fact]
        public void Cancel_is_silent_and_export_status_expires_without_disturbing_issues()
        {
            Start();
            Add(1, "Straight", 100);
            var host = new FakeExport();
            var messages = new List<string>();
            using (var pages = WithDrawing(host))
            {
                var pdf = pages.Content.Page("drawing").Export;
                var issues = pages.Content.Status("stationx.issues");
                pages.ContentChanged += () =>
                {
                    Assert.Same(issues, pages.Content.Status("stationx.issues"));
                    messages.Add(pages.Content.Status("stationx.exported")?.Text);
                };
                Assert.True(Press(pdf));
                Assert.Null(host.Timer);
                Assert.Empty(messages);

                host.Result = "Saved A.pdf.";
                Assert.True(Press(pdf));
                var first = host.Timer;
                Assert.Equal(StatusTone.Success, pages.Content.Status("stationx.exported").Tone);
                host.Result = "Saved B.dwg and B.dxf.";
                Assert.True(Press(Assert.Single(pdf.Alternatives)));
                Assert.True(first.Disposed);
                Assert.Equal(host.Result, pages.Content.Status("stationx.exported").Text);
                host.Timer.Fire();
                Assert.Equal(new[] { "Saved A.pdf.", "Saved B.dwg and B.dxf.", null }, messages);
                Assert.Same(issues, Assert.Single(pages.Content.StatusItems));
                host.Result = "Saved C.pdf.";
                Assert.True(Press(pdf));
                Assert.False(host.Timer.Disposed);
            }
            Assert.True(host.Timer.Disposed);
        }

        [Fact]
        public void A_changed_snapshot_during_the_export_dialog_cannot_report_a_stale_success()
        {
            Start();
            Add(1, "Straight", 100);
            var host = new FakeExport { Result = "Saved stale.pdf." };
            using (var pages = WithDrawing(host))
            {
                var pdf = pages.Content.Page("drawing").Export;
                host.DuringDialog = alive =>
                {
                    Assert.False(Press(Assert.Single(pdf.Alternatives)));
                    Add(2, "Straight", 25);
                    Assert.False(alive());
                };
                Assert.True(Press(pdf));
                Assert.Single(host.Calls);
                Assert.Null(host.Timer);
                Assert.Null(pages.Content.Status("stationx.exported"));
            }
        }
    }
}

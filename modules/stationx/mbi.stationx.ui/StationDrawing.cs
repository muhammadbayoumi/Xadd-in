using System;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.stationx.core;
using mbi.window.core;
using mbi.window.pages;

namespace mbi.stationx.ui
{
    /// <summary>Host operations for a printed alignment. The page never chooses a path or touches a file.</summary>
    public interface IStationExport
    {
        /// <summary>Offer the current sheet as PDF or the CAD pair. Return the saved names, or null on cancel.</summary>
        string Run(bool cad, ProjectRead read, Sheet sheet, string projectName, Func<bool> alive);

        /// <summary>Schedule a one-shot status update on the window thread. Disposing cancels it.</summary>
        IDisposable After(int milliseconds, Action action);
    }

    // The host supplies the font once. Build at most one printable sheet for a visible input snapshot.
    internal sealed class StationDrawing : IDisposable
    {
        internal const string Id = "drawing";
        private const string Plan = "alignment-plan";
        private const string Title = "Alignment plan · A3";
        private readonly IProject _project;
        private readonly StationProject _work;
        private readonly byte[] _font;
        private readonly IStationExport _export;
        private readonly Action<string> _saved;
        private WorkbookSnapshot _at;
        private Sheet _sheet;
        private string _problem;
        private IDisposable _timer;
        private bool _disposed, _busy;

        internal StationDrawing(IProject project, StationProject work, byte[] font, IStationExport export, Action<string> saved)
        {
            _project = project;
            _work = work;
            _font = font;
            _export = export;
            _saved = saved;
            PageAction button = null;
            if (export != null)
            {
                var cad = new PageAction("stationx.export-cad", "Export CAD (DWG + DXF)", null, Job(true));
                button = new PageAction("stationx.export-pdf", "Export PDF", null, Job(false), new[] { cad });
            }
            Page = new WindowPage(Id, "Drawing", opensWithTab: "details", export: button);
        }

        internal WindowPage Page { get; }

        private Sheet Current(ProjectRead read)
        {
            var current = _project.Edits.Current;
            if (current != _at)
            {
                _problem = null;
                _sheet = null;
                if (read.Alignment != null && read.CanCalculate)
                {
                    try { _sheet = StationSheet.Build(read, _font); }
                    catch (ArgumentException) { _problem = "The alignment is outside the printable range. Check lengths and radii in Inputs."; }
                }
                _at = current;
            }
            return _sheet;
        }

        internal DrawingBody Body(ProjectRead read)
        {
            var sheet = Current(read);
            var view = sheet == null ? DrawingView.None(Plan, Title, _problem ?? "Complete the alignment in Inputs. See Issues for the fields to check.")
                : DrawingView.Of(Plan, Title, sheet);
            return new DrawingBody(new[] { view }, Plan);
        }

        private string WhyNot() => _disposed || _busy ? "Another export is in progress."
            : _work.Typing != null ? "Finish the row before exporting."
            : _work.Read.Alignment == null || !_work.Read.CanCalculate ? "Complete the alignment to export a drawing."
            : _at == _project.Edits.Current ? _problem : null;

        private ButtonAction Job(bool cad) => new ButtonAction(() =>
        {
            if (WhyNot() != null) return;
            _busy = true;
            try
            {
                var read = _work.Read;
                var snapshot = _project.Edits.Current;
                bool CurrentProject() => !_disposed && _project.Edits.Current == snapshot;
                var sheet = Current(read);
                if (sheet == null) return;
                var message = _export.Run(cad, read, sheet, _project.Name, CurrentProject);
                if (!CurrentProject() || string.IsNullOrEmpty(message)) return;
                _timer?.Dispose();
                _saved(message);
                _timer = _export.After(4000, () => { if (!_disposed) _saved(null); });
            }
            finally { _busy = false; }
        }, () => WhyNot() == null, WhyNot);

        public void Dispose()
        {
            _disposed = true;
            _timer?.Dispose();
        }
    }
}

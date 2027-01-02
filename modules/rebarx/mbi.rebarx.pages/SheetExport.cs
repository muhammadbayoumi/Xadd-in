using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using mbi.window.core;
using mbi.rebarx.ui;

namespace mbi.rebarx.pages
{
    /// <summary>
    /// What a page may ask of the export of a pile type's sheets (#1969 phase 3, task 3.2c): whether it can act on the type a page
    /// shows, why it cannot, and to run. A window owns the export and answers: today's window and the web window ask where to save
    /// through the host's dialogs, write the files and show what went wrong, each in its own way. A page offers the export through
    /// this and never sees a file, a dialog or the CAD, so both windows write the same files.
    /// </summary>
    internal interface ISheetExport
    {
        /// <summary>
        /// Whether the export would write the type of <paramref name="mark"/>: all of its sheets together, sheet 2, the schedule
        /// and any sections and lists sheets. False where <paramref name="sheets"/> is null, as then no read is usable and the
        /// button is off with the window's own words (<see cref="WhyNot"/> gives none).
        /// </summary>
        /// <param name="sheets">What one read of the tables gives, the read the page shows; null where no read is usable.</param>
        /// <param name="mark">The pile type's mark; null where none is drawn.</param>
        bool Can(RebarXSheets sheets, string mark);

        /// <summary>
        /// Why the export is off for the type of <paramref name="mark"/>: that no pile type is drawn, or the reason of the first of
        /// its sheets that does not compose, as it writes them together or not at all. Null where <paramref name="sheets"/> is
        /// null, so it does not answer <see cref="Can"/>.
        /// </summary>
        /// <param name="sheets">What one read of the tables gives, the read the page shows; null where no read is usable.</param>
        /// <param name="mark">The pile type's mark; null where none is drawn.</param>
        string WhyNot(RebarXSheets sheets, string mark);

        /// <summary>
        /// Asks where to save, then writes the sheets in the background. A PDF export writes a file for each sheet and
        /// a bar schedule where there are bars. A CAD export writes one DWG with a layout for each sheet, its DXF and the
        /// frame's DWG unless the frame is inside the drawing. Both include the project's warnings page where needed.
        /// All files are written or none, and an earlier file is never lost.
        /// </summary>
        /// <param name="cad">True for a DWG with a DXF beside it; false for a PDF.</param>
        /// <param name="sheets">What one read of the tables gives, the read the page shows: its sheets are written and its warnings told.</param>
        /// <param name="mark">The pile type's mark.</param>
        /// <param name="projectName">
        /// The project's name where Settings gives none: the name of what the window opened, a workbook's without its ending. It is
        /// written as it is given, since a dot in it, as in "Pier 1.1", ends no name. Null for none.
        /// </param>
        /// <param name="progress">Receives progress on the window's thread.</param>
        /// <param name="stop">Cancelled by Stop or when the project or window closes.</param>
        /// <returns>
        /// The words of what was saved, for the window to show as it will, such as «Saved Bridge - P1 - Sheet 2.pdf and Bridge -
        /// Warnings.pdf (1 warning).»; null where nothing was written: a type with no sheet, a cancel, or a write that failed,
        /// whose error the export has shown itself.
        /// </returns>
        Task<string> Run(bool cad, RebarXSheets sheets, string mark, string projectName,
            Action<string> progress, CancellationToken stop);

        /// <summary>
        /// Runs <paramref name="action"/> once, <paramref name="milliseconds"/> from now, on the window's thread that asks: for
        /// what a window shows for a while after an export. What it returns stops it, and so the action where it has not run.
        /// </summary>
        /// <param name="milliseconds">How long before the action runs.</param>
        /// <param name="action">What runs once.</param>
        IDisposable After(int milliseconds, Action action);

        /// <summary>Runs completion on the owning window without waiting for a closed window.</summary>
        void OnWindow(Action action);

        /// <summary>Exports the read, all types for a null mark. Cancel when the project or window closes.</summary>
        Task<FolderResult> Folder(RebarXSheets sheets, string mark, string projectName, bool apart,
            Action<string> progress, System.Threading.CancellationToken stop);
    }

    /// <summary>Results of a completed folder export, including one with no drawable types.</summary>
    internal sealed class FolderResult
    {
        internal FolderResult(int saved, string folder, string skipped, string kept)
        {
            Saved = saved;
            Folder = folder;
            Skipped = skipped;
            Kept = kept;
        }

        internal int Saved { get; }
        /// <summary>The folder's own name, or its path where it has none, as a drive.</summary>
        internal string Folder { get; }
        internal string Skipped { get; }
        internal string Kept { get; }
    }

    /// <summary>One project's split button and the export job shared by all its Drawing views.</summary>
    internal sealed class SheetExport
    {
        internal enum Kind { Current, All, Pdf, Cad }

        private CancellationTokenSource _job;
        internal const string DetailsId = "rebarx.export-details";
        /// <summary>The last export's notice, until the user closes it or another export ends.</summary>
        internal PageBanner Details { get; private set; }
        /// <summary>Runs when the user closes the notice, where several pages show it.</summary>
        internal Action DetailsClosed { get; set; }
        internal StatusItem Progress { get; private set; }
        internal StatusItem Stop { get; private set; }

        internal static string Saved(int count, string folder) => "Saved " + mbi.platform.validation.Counts.Of(count, "file") + " to " + folder + ".";

        private string Report(FolderResult result)
        {
            if (result == null) return null;
            if (result.Saved == 0 && result.Folder != null && string.IsNullOrEmpty(result.Skipped))
                return "Nothing was exported. The files in " + result.Folder + " are unchanged.";
            string details = string.Join(Environment.NewLine, new[] { result.Skipped, result.Kept }.Where(s => !string.IsNullOrEmpty(s)));
            Details = null;
            if (details.Length > 0)
            {
                var notice = new PageBanner(DetailsId, details, string.IsNullOrEmpty(result.Skipped) ? BannerKind.Info : BannerKind.Warning);
                notice.Closed = () =>
                {
                    if (Details != notice) return;
                    Details = null;
                    DetailsClosed?.Invoke();
                };
                Details = notice;
            }
            return result.Saved == 0 ? null : Saved(result.Saved, result.Folder);
        }

        internal void Cancel() => _job?.Cancel();

        internal PageAction Menu(string mark, bool multiple, Func<bool> ready, Func<bool> can,
            Func<bool> any, Func<string> why, Func<Kind, CancellationToken, Task> run)
        {
            bool Idle() => _job == null && ready();
            bool One() => Idle() && can();
            bool All() => Idle() && any();
            string Why() => _job != null ? "An export is running. Wait until it finishes, or select Stop." :
                ready() ? why() : null;
            string label = string.IsNullOrEmpty(mark) ? "Export" : "Export " + mark;
            string shortLabel = label;
            var letters = System.Globalization.StringInfo.ParseCombiningCharacters(label);
            if (letters.Length > 20) shortLabel = label.Substring(0, letters[19]) + "…";
            ButtonAction Single(Kind kind) => new ButtonAction((token, _) => run(kind, token), One, Why);
            var current = Single(Kind.Current);
            var items = new List<PageAction> { new PageAction("rebarx.export-current", label, null, current) };
            if (multiple)
                items.Add(new PageAction("rebarx.export-all", "Export all pile types", null,
                    new ButtonAction((token, _) => run(Kind.All, token), All, Why)));
            items.Add(new PageAction("rebarx.export-pdf", "Export PDF", null, Single(Kind.Pdf)));
            items.Add(new PageAction("rebarx.export-cad", "Export CAD (DWG + DXF)", null, Single(Kind.Cad)));
            return new PageAction("rebarx.export-folder", shortLabel, null, current, items);
        }

        // RebarXSheets holds only one type at a time. Don't evict it on each button query.
        private RebarXSheets _checked;
        private bool _any;

        internal bool Any(RebarXSheets sheets, Func<RebarXSheets, string, bool> can)
        {
            if (sheets == null) return false;
            if (sheets != _checked)
            {
                _any = sheets.Drawings.Types.Any(type => can(sheets, type.Mark));
                _checked = sheets;
            }
            return _any;
        }

        internal async Task Write(Kind kind, ISheetExport writer, RebarXSheets sheets, string mark, string name,
            CancellationToken token, Action<string> status, Action refresh)
        {
            if (_job != null || sheets == null || token.IsCancellationRequested) return;
            bool all = kind == Kind.All;
            if (all ? !Any(sheets, writer.Can) : mark == null || !writer.Can(sheets, mark)) return;
            var job = CancellationTokenSource.CreateLinkedTokenSource(token);
            _job = job;
            Progress = new StatusItem("rebarx.progress", "Preparing files…");
            Stop = new StatusItem("rebarx.stop", "Stop", action: new ButtonAction(Cancel,
                () => _job == job && !job.IsCancellationRequested, () => "The export is stopping."));
            FolderResult result = null;
            string saved = null;
            void ReportProgress(string text)
            {
                if (_job != job || job.IsCancellationRequested) return;
                Progress.Text = text;
                refresh();
            }
            try
            {
                status(null);
                if (kind == Kind.Cad || kind == Kind.Pdf)
                    saved = await writer.Run(kind == Kind.Cad, sheets, mark, name, ReportProgress, job.Token).ConfigureAwait(false);
                else
                    result = await writer.Folder(sheets, all ? null : mark, name, RebarXTables.SeparatePdfs(sheets.Read.Input),
                        ReportProgress, job.Token).ConfigureAwait(false);
            }
            finally
            {
                writer.OnWindow(() =>
                {
                    _job = null;
                    Progress = Stop = null;
                    job.Dispose();
                    // A Stop during replacement may still leave the whole set written.
                    status(saved ?? Report(result));
                });
            }
        }
    }
}

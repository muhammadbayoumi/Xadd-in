using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbi.cad;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.modules;
using mbi.platform.validation;
using mbi.rebarx.core;
using mbi.rebarx.pages;
using mbi.rebarx.ui.drawing;
using mbi.rebarx.ui.results;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// RebarX's export of a pile type's sheets (#1315, #1106 T6d): its elevation sheet as a PDF, or as a DWG with a DXF beside it, the
    /// type's other sheets each in a file of its own beside it, with a PDF the type's A4 bar schedule too (#2635), and the
    /// project's warnings page beside them where there is anything to warn of (#1839). The class has no window and no control: a window gives it the host's dialogs and the module's
    /// log, and asks it through <see cref="ISheetExport"/> for the type its page shows. Today's Drawing tab
    /// (<see cref="RebarXDrawingTab"/>) does, and the web window after it (#1969 phase 3), so both write the same files. It stays
    /// in this assembly, since <c>mbi.cad</c> writes the DWG, and neither the pages nor the project half may see it.
    /// <para>
    /// An export asks where to save, then writes the chosen type's sheets there. Cancel writes nothing. A write that fails is
    /// shown by the host's error dialog and leaves no file: all the files are written or none, and an earlier file is never lost
    /// (<see cref="WriteAll"/>). What was saved is said in the words it returns, never in a dialog: the window that asked shows
    /// them as it will (<see cref="RebarXDrawingTab.Saved"/>).
    /// </para>
    /// </summary>
    internal sealed class RebarXExport : ISheetExport
    {
        // The titles of the save dialog and of an error: the export's words without the formats' list.
        internal const string ExportPdfTitle = "Export PDF";
        internal const string ExportCadTitle = "Export CAD";
        private const string PdfFilter = "PDF files (*.pdf)|*.pdf";
        private const string CadFilter = "DWG files (*.dwg)|*.dwg";

        /// <summary>Why the export is off where the tables are read and no pile type is drawn (#1615's last case; #296 may reword it).</summary>
        internal const string NothingDrawnText = "No pile type is drawn, so there's no sheet to export.";

        private const string FontName = "Segoe UI";

        // Leave room below Windows' MAX_PATH for the temporary and backup names (Beside).
        private const int MaxPdfPath = 260 - 20;

        private readonly IDialogs _dialogs;
        private readonly IModuleLog _log;
        private readonly Func<IValidationScheduler> _background;
        private static readonly CadWarmup SharedWarmup = new CadWarmup(WarmCad);
        private readonly CadWarmup _warmup;

        /// <summary>
        /// Loads the CAD library before the first export needs it (#2583): one attempt in a process, on the host's background, since a module queues no work of
        /// its own (guard G13). Where the host gives none, and where the attempt fails, the export loads the library itself, as it did before.
        /// Nobody waits for it: a press that comes while it runs uses the library beside it. What ACadSharp 3.8.67 shares between threads is made by .NET's own
        /// locks, or is a concurrent map; the one flag that is neither belongs to the writer of R2007 files, which is not used here.
        /// </summary>
        internal sealed class CadWarmup
        {
            private readonly Action _warm;
            private readonly object _gate = new object();
            private Task _attempt;

            internal CadWarmup(Action warm) => _warm = warm;

            internal Task Start(IValidationScheduler background)
            {
                lock (_gate)
                {
                    if (_attempt != null || background == null) return _attempt ?? Task.CompletedTask;
                    try
                    {
                        _attempt = background.Background(() =>
                        {
                            // The method that names mbi.cad is compiled at this call, so inside the try too.
                            try { _warm(); }
                            catch (Exception) { } // The real write still tries and reports its own errors.
                            return Task.FromResult(true);
                        });
                    }
                    catch (Exception)
                    {
                        // It could not be started.
                        _attempt = Task.CompletedTask;
                    }
                    return _attempt;
                }
            }
        }

        /// <summary>The native window shows Drawing: the CAD library can be loaded meanwhile.</summary>
        /// <param name="background">The host's background; null for none.</param>
        internal static void DrawingShown(IValidationScheduler background) => SharedWarmup.Start(background);

        private static void WarmCad()
        {
            var blank = RebarXPrint.Sheet(SheetSize.A4, Array.Empty<Viewport>());
            using (var dwg = new MemoryStream())
            using (var dxf = new MemoryStream())
                SheetCad.WriteDwgWithDxf(dwg, blank)(dxf);
        }

        /// <param name="dialogs">The host dialogs, or null when there is no one to ask where to save.</param>
        /// <param name="log">Where a failure is written, with the exception's type and never its message, which may hold a path; null leaves it unwritten.</param>
        /// <param name="background">Gives the host's background, asked for as Drawing is shown; null, or a null one, where the host has none.</param>
        /// <param name="warmup">The shared CAD warmup unless a test supplies its own.</param>
        internal RebarXExport(IDialogs dialogs, IModuleLog log, Func<IValidationScheduler> background = null, CadWarmup warmup = null)
        {
            _background = background;
            _dialogs = dialogs;
            _log = log;
            _warmup = warmup ?? SharedWarmup;
        }

        /// <summary>The export writes all of a type's sheets together: this is the split's condition.</summary>
        public bool Can(RebarXSheets sheets, string mark)
        {
            // The web page calls Can only when showing Drawing. Native button queries also run at startup, and call CanExport.
            _warmup.Start(_background?.Invoke());
            return CanExport(sheets, mark);
        }

        internal static bool CanExport(RebarXSheets sheets, string mark)
        {
            return sheets?.SheetOf(mark, out _) != null
                && (!sheets.NeedsSectionsSheet(mark) || sheets.SectionsSheetOf(mark, out _) != null)
                && sheets.ScheduleSheetOf(mark, out _) != null
                && (!sheets.NeedsListsSheet(mark) || sheets.ListsSheetOf(mark, out _) != null);
        }

        /// <summary>
        /// Why the export is off for the type: the reason of the first of its sheets that does not compose, as it writes them
        /// together or not at all. Null, the window's own words, where the reads are not usable.
        /// </summary>
        public string WhyNot(RebarXSheets sheets, string mark)
        {
            if (sheets == null) return null;
            if (mark == null) return NothingDrawnText;
            string noSheet;
            if (sheets.SheetOf(mark, out noSheet) == null) return noSheet;
            if (sheets.NeedsSectionsSheet(mark) && sheets.SectionsSheetOf(mark, out noSheet) == null) return noSheet;
            if (sheets.ScheduleSheetOf(mark, out noSheet) == null) return noSheet;
            return sheets.NeedsListsSheet(mark) && sheets.ListsSheetOf(mark, out noSheet) == null ? noSheet : null;
        }

        /// <summary>
        /// An export: asks where to save, then writes the chosen type's sheet there, and beside it the project's warnings page
        /// while there is anything to warn of (#1839). The sheets, the types its drawings leave out and the warnings are all of the
        /// read given, taken before the dialog opens. Gives the words of what was saved, or null where nothing was.
        /// </summary>
        public string Run(bool cad, RebarXSheets sheets, string mark, string projectName, Func<bool> alive)
        {
            string title = cad ? ExportCadTitle : ExportPdfTitle;
            Sheet sheet = sheets?.SheetOf(mark, out _);
            if (sheet == null) return null;
            // A type with a sections sheet writes it too, its own file beside the chosen one (#1521, the coordinator's ruling on
            // its Q5), as the DXF beside the DWG.
            bool needs = sheets.NeedsSectionsSheet(mark);
            Sheet sections = needs ? sheets.SectionsSheetOf(mark, out _) : null;
            if (needs && sections == null) return null;
            Sheet schedule = sheets.ScheduleSheetOf(mark, out _);
            if (schedule == null) return null;
            string listsView = sheets.ListsSheetView(mark);
            Sheet lists = listsView == null ? null : sheets.ListsSheetOf(mark, out _);
            if (listsView != null && lists == null) return null;
            ProjectWarnings warnings = ProjectWarnings.Of(sheets.Read, sheets.Drawings.LeftOut, sheets.NoSheets(),
                                                           sheets.ScaleWarnings, sheets.DetailsWarnings, sheets.ListWarnings);
            // Without the host's dialogs there is no one to ask where, so nothing is written.
            IDialogs dialogs = _dialogs;
            if (dialogs == null) return null;
            string path = dialogs.SaveFile(title, FileBaseName(sheets, mark, projectName) + (cad ? ".dwg" : ".pdf"), cad ? CadFilter : PdfFilter);
            // Cancel writes nothing.
            if (string.IsNullOrEmpty(path)) return null;
            // The window that asked may be gone by the time the dialog closes: where it says so, nothing is written.
            if (alive != null && !alive()) return null;

            var files = new List<KeyValuePair<string, Sheet>> { new KeyValuePair<string, Sheet>(path, sheet) };
            string SheetPath(string file, string view) => Sibling(file, sheets.ElevationView(mark), view);
            if (sections != null) files.Add(new KeyValuePair<string, Sheet>(SheetPath(path, sheets.SectionsView(mark)), sections));
            files.Add(new KeyValuePair<string, Sheet>(SheetPath(path, sheets.ScheduleSheetView(mark)), schedule));
            if (lists != null) files.Add(new KeyValuePair<string, Sheet>(SheetPath(path, listsView), lists));
            // Like the warnings page, the project detail has the same destination from every type.
            int number = sheets.Read.Numbers.TypeSheets;
            foreach (Sheet detail in sheets.SpiralDetails())
            {
                string project = ProjectName(sheets, projectName);
                string folder = Path.GetDirectoryName(path) ?? "";
                string name = "Sheet " + (++number).ToString(System.Globalization.CultureInfo.InvariantCulture);
                string file = Path.Combine(folder, FileName((project == null ? "" : project + " - ") + name + " - Spiral detail") + Path.GetExtension(path));
                if (file.Length > MaxPdfPath) file = Path.Combine(folder, name + Path.GetExtension(path));
                if (files.Any(f => string.Equals(f.Key, file, StringComparison.OrdinalIgnoreCase)))
                    file = Path.Combine(folder, name + " SP" + Path.GetExtension(path));
                files.Add(new KeyValuePair<string, Sheet>(file, detail));
            }
            var targets = new List<KeyValuePair<string, Action<Stream>>>();
            // Segoe UI, which the host gives as it makes RebarX (#2486): read for the PDFs, and for the CAD's warnings page.
            TrueTypeFont font = null;
            if (!cad || !warnings.IsEmpty)
            {
                font = SheetFont.Read(out Exception ex);
                if (font == null)
                {
                    _log?.Warning("RebarX could not read the font " + FontName + " (" + ex.GetType().Name + ").");
                    dialogs.Error(title, "RebarX could not read the font " + FontName + " (" + SheetFontFile.Path + "). Nothing was written.");
                    return null;
                }
            }
            if (cad)
            {
                foreach (KeyValuePair<string, Sheet> one in files)
                {
                    Sheet drawn = one.Value;
                    // WriteAll opens these in order. Release each document before starting the next sheet.
                    Action<Stream> dxf = null;
                    targets.Add(new KeyValuePair<string, Action<Stream>>(one.Key, stream => dxf = SheetCad.WriteDwgWithDxf(stream, drawn)));
                    targets.Add(new KeyValuePair<string, Action<Stream>>(Path.ChangeExtension(one.Key, ".dxf"), stream =>
                    {
                        dxf(stream);
                        dxf = null;
                    }));
                }
            }
            else
            {
                foreach (KeyValuePair<string, Sheet> one in files)
                {
                    Sheet drawn = one.Value;
                    targets.Add(new KeyValuePair<string, Action<Stream>>(one.Key, stream =>
                    {
                        byte[] bytes = SheetPdf.Write(drawn, font);
                        stream.Write(bytes, 0, bytes.Length);
                    }));
                }

                PileTypeSchedule type = sheets.Schedule.Types.First(t => PileMarks.Comparer.Equals(t.Mark, mark));
                if (type.Bars.Count > 0)
                {
                    string bars = SheetPath(path, "Bar schedule");
                    if (bars.Length > MaxPdfPath) bars = SheetPath(path, "BBS");
                    targets.Add(new KeyValuePair<string, Action<Stream>>(bars, stream =>
                    {
                        byte[] bytes = BarSchedulePdf.Write(type, sheets.Schedule.Preferences, sheets.Title, sheets.Revisions, font, sheets.Read.Input.Issues, sheets.Read.Numbers[mark].Schedule);
                        stream.Write(bytes, 0, bytes.Length);
                    }));
                }
            }
            string page = WarningsPath(path, ProjectName(sheets, projectName), targets.Select(t => t.Key).ToList());
            if (!warnings.IsEmpty)
            {
                targets.Add(new KeyValuePair<string, Action<Stream>>(page, stream =>
                {
                    byte[] bytes = WarningsPdf.Write(warnings, ProjectName(sheets, projectName), RebarXIssues.Place, font);
                    stream.Write(bytes, 0, bytes.Length);
                }));
            }

            // Runs on the window's thread, by the owner's word on #1327 (architecture SHOULD-2, 2026-12-21: «Name the bound,
            // merge»). Up to four sheets per type, plus the project's spiral detail and any continuation pages. For each a PDF,
            // or a DWG and a DXF, of a few MB, written to the folder the user has just picked in the save dialog; one A4 bar
            // schedule PDF for a PDF export with bars; the warnings page, a few pages of text (#1839); and for the PDFs
            // the font read above once (Segoe UI, about 1 MB). The slowest measured, the CAD of a
            // type with 18 zones and all four sheets, took 2.9 to 4.2 s the first time in a process and 0.6 to 1.0 s after it, of
            // which the schedule's sheet is 0.1 to 0.2 s (#2577's review); the first is about halved once Drawing has been shown for a second (#2583). The platform has no background runner
            // yet (design-shell §12); this write moves onto it with Calculate's when it comes.
            try
            {
                WriteAll(targets);
            }
            catch (Exception ex)
            {
                _log?.Warning("RebarX could not write the sheets for " + sheets.LocationOf(mark) + " (" + ex.GetType().Name + ").");
                dialogs.Error(title, ex.Message);
                return null;
            }
            string saved = "Saved " + Path.GetFileName(path);
            if (!warnings.IsEmpty) return saved + " and " + Path.GetFileName(page) + " (" + warnings.Count + ").";
            // The page of an earlier export is the user's file, so it is never deleted: the line says it is out of date.
            return File.Exists(page) ? saved + ". No warnings now: " + Path.GetFileName(page) + " is from an earlier export." : saved + ".";
        }

        /// <summary>
        /// Runs <paramref name="action"/> once, <paramref name="milliseconds"/> from now, on the window's thread that asks. It is
        /// a WinForms timer, so the action comes from that thread's own message loop, never from a thread of the module's own
        /// (guard G13). What it returns stops the timer, and so the action where it has not run; disposed again, it does nothing.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="action"/> is null.</exception>
        public IDisposable After(int milliseconds, Action action)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            var timer = new Timer { Interval = milliseconds };
            timer.Tick += (sender, e) =>
            {
                // Once: the timer goes on until it is stopped.
                timer.Stop();
                timer.Dispose();
                action();
            };
            timer.Start();
            return timer;
        }

        // Writes each file to a temporary name in its folder, then moves them all to their names, so a write that fails
        // leaves the folder as it was (#1315 rule 4): what was written is deleted, and a file a move would replace is first
        // kept under a backup name in its folder (File.Replace's backup), put back if a later move fails, and deleted only
        // once every file is in place. So no part of a file is left, and no earlier file is lost: a DXF that cannot be
        // replaced, as when it is open in a CAD program, leaves the earlier DWG beside it.
        internal static void WriteAll(IReadOnlyList<KeyValuePair<string, Action<Stream>>> targets)
        {
            var temps = new List<string>();
            // Each target a move began, with the backup of the file it replaced, or null where there was none.
            var moved = new List<KeyValuePair<string, string>>();
            try
            {
                foreach (KeyValuePair<string, Action<Stream>> target in targets)
                {
                    string temp = Beside(target.Key, ".tmp");
                    using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        temps.Add(temp);
                        target.Value(stream);
                    }
                }
                for (int i = 0; i < targets.Count; i++)
                {
                    string name = targets[i].Key;
                    if (File.Exists(name))
                    {
                        string backup = Beside(name, ".bak");
                        // Listed before the call: a Replace that fails after it moved the old file to its backup puts it back.
                        moved.Add(new KeyValuePair<string, string>(name, backup));
                        try
                        {
                            File.Replace(temps[i], name, backup);
                        }
                        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                        {
                            // Windows' own words name no file, and the user chose only one of them.
                            throw new IOException("RebarX could not replace " + Path.GetFileName(name)
                                                  + ". If it is open in another program, close it there, then export again. Nothing was written.", ex);
                        }
                    }
                    else
                    {
                        File.Move(temps[i], name);
                        moved.Add(new KeyValuePair<string, string>(name, null));
                    }
                }
            }
            catch
            {
                // The last move first: each new file goes, and the file it replaced comes back under its name.
                for (int i = moved.Count - 1; i >= 0; i--) Restore(moved[i].Key, moved[i].Value);
                foreach (string temp in temps) TryDelete(temp);
                throw;
            }
            foreach (KeyValuePair<string, string> done in moved)
                if (done.Value != null) TryDelete(done.Value);
        }

        // A name in the file's folder that no one chose: "~<file>.<8 hex>" and the extension.
        private static string Beside(string file, string extension) =>
            Path.Combine(Path.GetDirectoryName(file), "~" + Path.GetFileName(file) + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + extension);

        // Undoes one move: without a backup the new file is deleted; with one, the backup takes its name again, over the new
        // file where the move put it there. A backup that cannot be put back stays in the folder under its own name, so the
        // earlier file is never deleted.
        private static void Restore(string name, string backup)
        {
            if (backup == null)
            {
                TryDelete(name);
                return;
            }
            if (!File.Exists(backup)) return;
            try
            {
                if (File.Exists(name)) File.Replace(backup, name, null);
                else File.Move(backup, name);
            }
            catch (IOException)
            {
                // The earlier file stays as the backup: the error the export shows is the write's, which comes first.
                return;
            }
            catch (UnauthorizedAccessException)
            {
                // As above: the backup is kept, never deleted.
                return;
            }
        }

        // Deletes a file the export made, where it can; one it cannot is left, and the export's own error, if any, is shown.
        private static bool TryDelete(string file)
        {
            try
            {
                if (File.Exists(file)) File.Delete(file);
                return true;
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }

        // Replace the elevation suffix with the sibling view, or append the view to a custom name.
        internal static string Sibling(string path, string elevation, string view)
        {
            string two = " - " + elevation, suffix = " - " + view;
            string name = Path.GetFileNameWithoutExtension(path);
            name = name.EndsWith(two, StringComparison.OrdinalIgnoreCase) ? name.Substring(0, name.Length - two.Length) + suffix : name + suffix;
            return Path.Combine(Path.GetDirectoryName(path) ?? "", name + Path.GetExtension(path));
        }

        // The warnings page's file: one for the project, in the folder of the exported sheet, "Bridge - Warnings.pdf", so each
        // export brings it up to date. A name the export writes a sheet to is never taken.
        private static string WarningsPath(string path, string project, IEnumerable<string> taken)
        {
            string name = FileName((project == null ? "" : project + " - ") + WarningsPdf.Title), folder = Path.GetDirectoryName(path) ?? "";
            // The user cannot shorten this name in the dialog, so a path near Windows' limit (MAX_PATH, 260) goes without the
            // project's name.
            if (folder.Length + 1 + name.Length + ".pdf".Length > MaxPdfPath) name = WarningsPdf.Title;
            string file = Path.Combine(folder, name + ".pdf");
            return taken.Contains(file, StringComparer.OrdinalIgnoreCase) ? Path.Combine(folder, name + " (2).pdf") : file;
        }

        // The file's name without its extension: the project's name typed in Settings, or else the workbook's, then the type
        // and the numbered sheet; a character a file name cannot hold is written as "_".
        private static string FileBaseName(RebarXSheets sheets, string mark, string projectName)
        {
            string name = ProjectName(sheets, projectName);
            return FileName((name == null ? "" : name + " - ") + mark + " - " + sheets.ElevationView(mark));
        }

        // The project's name typed in Settings, or else the one the window gives for what it opened; null for neither.
        private static string ProjectName(RebarXSheets sheets, string projectName)
        {
            string name = sheets?.Name;
            if (string.IsNullOrWhiteSpace(name))
                name = projectName;
            return string.IsNullOrWhiteSpace(name) ? null : name.Trim();
        }

        private static string FileName(string name)
        {
            char[] invalid = Path.GetInvalidFileNameChars();
            return new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        }
    }
}

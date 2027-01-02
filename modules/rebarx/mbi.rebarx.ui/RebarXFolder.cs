using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.projects;
using mbi.platform.files;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using mbi.rebarx.ui.results;
using Target = System.Collections.Generic.KeyValuePair<string, System.Action<System.IO.Stream>>;

namespace mbi.rebarx.ui
{
    /// <summary>One read's destinations and page order. Planning and file lookups run off the window thread.</summary>
    internal sealed class RebarXFolder
    {
        internal static string NameOf(string folder)
        {
            string name = Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            return name.Length == 0 ? folder : name;
        }

        internal static string Failure(string folder, Exception error)
        {
            const string general = "RebarX could not export the files. Open Log Viewer for details.";
            if (string.IsNullOrEmpty(folder)) return general;
            if (error is IOException)
            {
                string message = error.Message;
                if (message == FontProblem || message == LongPath ||
                    message.EndsWith(" appeared during export. Nothing changed. Export again.", StringComparison.Ordinal) ||
                    message.StartsWith("Another export is writing to ", StringComparison.Ordinal)) return message;

                // FileSet can wrap a system message and append recovery paths. Keep the recovery advice.
                if (error.InnerException != null && message.StartsWith(error.InnerException.Message + Environment.NewLine, StringComparison.Ordinal))
                {
                    string recovery = message.Substring(error.InnerException.Message.Length);
                    if (recovery.Contains(" was not put back. Your earlier copy is here: ") ||
                        recovery.Contains(" was written and could not be removed."))
                        return Failure(folder, error.InnerException) + recovery;
                }
            }
            string denied = "RebarX cannot write to " + folder + ". Check your permissions or choose another folder.";
            for (var cause = error; cause != null; cause = cause.InnerException)
            {
                if (cause is UnauthorizedAccessException || cause is IOException && (cause.HResult & 65535) == 5)
                    return denied;
                if (cause is OutOfMemoryException)
                    return "There is not enough memory to export to " + folder + ". Close other programs and export again.";
                if (cause is DirectoryNotFoundException || cause is DriveNotFoundException)
                    return "RebarX cannot find " + folder + ". Choose an existing folder.";
                if (cause is IOException && ((cause.HResult & 65535) == 112 || (cause.HResult & 65535) == 39))
                    return "There is not enough disk space to export to " + folder + ". Free up space or choose another drive.";
            }
            if (error is IOException && error.Message.StartsWith("RebarX could not replace ", StringComparison.Ordinal) &&
                error.Message.EndsWith(" Nothing was written.", StringComparison.Ordinal)) return error.Message;
            if (error is IOException) return denied;
            return general;
        }

        private const string LongPath = "The folder path is too long. Choose a folder with a shorter path.";
        private const string FontProblem = "RebarX could not read Segoe UI. Check the font installation and export again.";

        internal sealed class Names
        {
            private readonly string _folder;
            private readonly HashSet<string> _taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            internal Names(string folder) => _folder = Path.GetFullPath(folder);

            internal IEnumerable<(PileTypeSchedule Type, string Path)> Schedules(IEnumerable<PileTypeSchedule> types,
                CancellationToken stop, string project = null)
            {
                foreach (var type in types)
                {
                    stop.ThrowIfCancellationRequested();
                    yield return (type, Take((project == null ? "" : project + " - ") + type.Mark, " - Bar schedule.pdf"));
                }
            }

            private static string Cut(string text, int room)
            {
                int length = Math.Min(room, text.Length);
                if (length > 0 && char.IsHighSurrogate(text[length - 1])) length--;
                string name = text.Substring(0, length).TrimEnd(' ', '.');
                return name.Length == 0 ? "_" : name;
            }

            /// <summary>Keeps a path the user chose from being given to another file.</summary>
            internal void Hold(string path) => _taken.Add(path);

            // Keep the view, collision number and extension intact even at the path limit.
            internal string Take(string stem, string ending, int first = 1) => Take(stem, ending, out _, first);

            internal string Take(string stem, string ending, out int number, int first = 1)
            {
                string clean = RebarXExport.FileName(stem);
                string extension = Path.GetExtension("x" + ending);
                string view = ending.Substring(0, ending.Length - extension.Length);
                for (int i = first; ; i++)
                {
                    string suffix = view + (i == 1 ? "" : " (" + i.ToString(CultureInfo.InvariantCulture) + ")") + extension;
                    int room = RebarXExport.MaxPdfPath - Path.Combine(_folder, suffix).Length;
                    if (room < 1) throw new PathTooLongException(LongPath);
                    string name = Cut(clean, room);
                    if (Regex.IsMatch(name + suffix, @"^(CON|PRN|AUX|NUL|(?:COM|LPT)[1-9\u00B9\u00B2\u00B3]) *(\.|$)",
                        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                        name = Cut("_" + name, room);
                    string path = Path.Combine(_folder, name + suffix);
                    if (_taken.Add(path)) { number = i; return path; }
                }
            }
        }

        internal enum Kind { Joined, JoinedSchedules, Drawing, Cad, Schedule, Workbook, Warnings }

        internal sealed class Item
        {
            internal readonly Kind Format;
            internal readonly PileTypeSchedule Type;
            internal readonly Func<Sheet> Draw;
            internal readonly Action<Stream, CancellationToken> Write;

            internal Item(Action<Stream, CancellationToken> write)
            {
                Format = Kind.Cad;
                Write = write;
            }

            internal Item(Kind format, PileTypeSchedule type = null, Func<Sheet> draw = null)
            {
                Format = format;
                Type = type;
                Draw = draw;
            }
        }

        internal byte[] Pdf(Item item, CancellationToken stop)
        {
            var font = SheetFont.Read(out var error);
            if (font == null) throw new IOException(FontProblem, error);
            if (item.Format == Kind.Warnings)
                return WarningsPdf.Write(Warnings, _project, RebarXIssues.Place, font);
            IEnumerable<PdfPage> Compose(Item part)
            {
                stop.ThrowIfCancellationRequested();
                var type = part.Type;
                if (part.Format == Kind.Schedule)
                    return BarSchedulePdf.PagesOf(Sheets.Size, type, Sheets.Schedule.Preferences, Sheets.Title,
                        Sheets.Revisions, font, Sheets.Read.Input.Issues, Sheets.Numbers[type.Mark]?.Schedule, stop);
                // Keep only the text between the subset and rendering passes.
                var sheet = part.Draw();
                stop.ThrowIfCancellationRequested();
                return new[] { new PdfPage(sheet.Size.Width, sheet.Size.Height, SheetPdf.TextOf(sheet), subset =>
                {
                    stop.ThrowIfCancellationRequested();
                    return SheetPdf.Content(part.Draw(), font, subset);
                }) };
            }
            if (item.Format == Kind.Joined || item.Format == Kind.JoinedSchedules)
            {
                var format = item.Format == Kind.Joined ? Kind.Drawing : Kind.Schedule;
                return PdfPages.Write(Pages.Where(p => p.Format == format).SelectMany(Compose), font);
            }
            return PdfPages.Write(Compose(item), font);
        }

        internal IEnumerable<Target> Targets(IResultWorkbook writer, IContentHasher hasher, CancellationToken stop, Action<int, int> progress = null)
        {
            // FileSet consumes the files in order: a drawing's DXF follows its DWG, and the frame follows the drawings.
            int done = 0;
            foreach (var file in Files)
            {
                var item = file.Value;
                yield return new Target(file.Key, stream =>
                {
                    stop.ThrowIfCancellationRequested();
                    if (item.Write != null) item.Write(stream, stop);
                    else
                    {
                        byte[] bytes = item.Format == Kind.Workbook ? Excel(item, writer, hasher, stop) : Pdf(item, stop);
                        stream.Write(bytes, 0, bytes.Length);
                    }
                    progress?.Invoke(++done, Files.Count);
                });
            }
        }

        // Finish generation before asking. Delete-on-close also releases the current partial file on error.
        internal static async Task<bool> Write(IEnumerable<Target> files, Func<Task<IReadOnlyList<string>>> approve, CancellationToken stop)
        {
            var staged = new List<FileStream>();
            var buffer = new byte[81920];
            var targets = new List<Target>();
            try
            {
                foreach (var file in files)
                {
                    stop.ThrowIfCancellationRequested();
                    string temp = Path.Combine(Path.GetDirectoryName(file.Key), "~" + Path.GetRandomFileName() + ".tmp");
                    var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 4096, FileOptions.DeleteOnClose);
                    staged.Add(stream);
                    file.Value(stream);
                    stream.Position = 0;
                    targets.Add(new Target(file.Key, output =>
                    {
                        int count;
                        while ((count = stream.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            stop.ThrowIfCancellationRequested();
                            output.Write(buffer, 0, count);
                        }
                    }));
                }
                stop.ThrowIfCancellationRequested();
                var approved = await approve().ConfigureAwait(false);
                stop.ThrowIfCancellationRequested();
                if (approved == null) return false;
                FileSet.Write("RebarX", targets, approved, stop);
                return true;
            }
            finally
            {
                foreach (var stream in staged) stream.Dispose();
            }
        }

        internal static string Reason(string mark, string why, bool retained = false)
        {
            if (!retained && why.StartsWith(mark + " ", StringComparison.Ordinal)) return why;
            why = Because(mark, why);
            if (retained) return "RebarX left out the drawings for " + mark + " (" + why + ") but kept its bars in the PDF and Excel bar schedules.";
            return "RebarX skipped " + mark + " (" + why + "). Check the pile type and export again.";
        }

        /// <summary>The words for a type that the project's drawing leaves out while another type is exported.</summary>
        internal static string LeftOut(string mark, string why) => "The project's drawing leaves out " + mark + " (" + Because(mark, why) + ").";

        // A refusal as a few words to stand in brackets.
        private static string Because(string mark, string why)
        {
            if (why.StartsWith(mark + " ", StringComparison.Ordinal))
            {
                int colon = why.IndexOf(": ", mark.Length, StringComparison.Ordinal);
                if (colon >= 0) why = why.Substring(colon + 2);
                int end = why.IndexOf(". ", StringComparison.Ordinal);
                if (end >= 0) why = why.Substring(0, end);
            }
            if (why == nameof(PileLeftOutReason.Error)) why = "an error in the cage prevents drawing";
            if (why == nameof(PileLeftOutReason.Proportion)) why = "the cage is too long or too short to draw";
            return why.TrimEnd(' ', '.');
        }

        private string _project;

        internal byte[] Excel(Item item, IResultWorkbook writer, IContentHasher hasher, CancellationToken stop)
        {
            var read = Sheets.Read;
            var types = item.Type == null ? read.Schedule.Types : new[] { item.Type };
            var forms = RebarXInputs.Forms(Sheets.Size, read, types.Select(t => { stop.ThrowIfCancellationRequested(); return t; }));
            stop.ThrowIfCancellationRequested();
            string name = _project ?? "RebarX";
            const string note = "Exported by RebarX.";
            var results = item.Type == null
                ? RebarXBbs.Of(BbsSchedule.Of(read.Input), DateTimeOffset.Now, name, forms, note)
                : new ResultSheetSet(RebarXBbs.Stamp(DateTimeOffset.Now, name, note), Array.Empty<ResultSheet>(), forms);
            stop.ThrowIfCancellationRequested();
            var piles = RebarXInputs.SnapshotOf(RebarXInputs.BbsReads(read.Reads), 0, hasher);
            stop.ThrowIfCancellationRequested();
            return writer.Write(new ProjectFileResults(results, piles.Fingerprint, hasher));
        }

        private readonly string _folder;
        private readonly List<KeyValuePair<string, Item>> _files = new List<KeyValuePair<string, Item>>();
        private readonly HashSet<string> _earlier = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private Regex _former, _missing;
        private string[] _joined = Array.Empty<string>();
        private string _mark;
        private readonly List<Item> _pages = new List<Item>();
        private readonly List<string> _skipped = new List<string>();
        private readonly List<PileTypeSchedule> _types = new List<PileTypeSchedule>();
        private readonly RebarXCad _cad;

        internal RebarXSheets Sheets { get; }
        internal ProjectWarnings Warnings { get; private set; }
        internal IReadOnlyList<KeyValuePair<string, Item>> Files => _files;
        internal IReadOnlyList<Item> Pages => _pages;
        internal string Skipped => string.Join(Environment.NewLine, _skipped.Concat(_cad.FrameNote == null ? new string[0] : new[] { _cad.FrameNote }));
        private IEnumerable<Target> Destinations => _files.Select(f => new Target(f.Key, null));

        private RebarXFolder(RebarXRead read, SheetSize size, string folder, int layouts)
        {
            Sheets = RebarXSheets.Of(read, size: size);
            _cad = new RebarXCad(Sheets, layouts);
            _folder = folder;
        }

        internal static RebarXFolder Of(RebarXSheets page, string folder, string projectName, string mark,
            bool apart, CancellationToken stop, Action<int, int> progress = null) =>
            Of(page.Read.ForExport(), page.Size, folder, projectName, mark, apart, stop, progress);

        internal static RebarXFolder Of(RebarXRead read, SheetSize size, string folder, string projectName, string mark,
            bool apart, CancellationToken stop, Action<int, int> progress, int layouts = RebarXCad.MostLayouts)
        {
            stop.ThrowIfCancellationRequested();
            var plan = new RebarXFolder(read, size, folder, layouts);
            var sheets = plan.Sheets;
            stop.ThrowIfCancellationRequested();
            // The first sheet can number the entire project. A cancelled calculation never enters the read's cache.
            read.NumberSheets(size, RebarXListsSheet.ForProject, stop);
            int done = 0;
            // Warnings and the CAD frame describe the entire project, including when just one type is selected.
            var missing = plan._cad.AddTypes(stop, (type, why) =>
            {
                if (why == null && (mark == null || PileMarks.Comparer.Equals(type.Mark, mark))) plan._types.Add(type);
                progress?.Invoke(++done, sheets.Schedule.Types.Count);
            });
            stop.ThrowIfCancellationRequested();
            foreach (var type in sheets.Schedule.Types)
                if ((mark == null || PileMarks.Comparer.Equals(type.Mark, mark)) && missing.TryGetValue(type.Mark, out string why))
                    plan._skipped.Add(Reason(type.Mark, why, mark == null && plan._types.Count > 0 &&
                        type.Bars.Count > 0));
            if (plan._types.Count == 0)
            {
                if (plan._skipped.Count == 0) plan._skipped.Add(RebarXExport.NothingDrawnText);
                return plan;
            }
            string tooMany = plan._types.Select(type => plan._cad.Refusal(type.Mark)).FirstOrDefault(why => why != null);
            if (tooMany != null)
            {
                plan._skipped.Clear();
                plan._skipped.Add(tooMany);
                return plan;
            }
            // The project's drawing holds the other types too, so it says which of them it cannot.
            if (mark != null && plan._cad.OneDrawing) plan._skipped.AddRange(missing.Select(m => LeftOut(m.Key, m.Value)));
            plan.Warnings = RebarXExport.Warnings(sheets, missing);
            string project = RebarXExport.ProjectName(sheets, projectName);
            plan._project = project;
            plan.List(project, mark == null, apart, stop);
            stop.ThrowIfCancellationRequested();
            return plan;
        }

        private void List(string project, bool all, bool apart, CancellationToken stop)
        {
            var names = new Names(_folder);
            string Prefix(string mark) => project == null ? mark : project + " - " + mark;
            var selected = new HashSet<PileTypeSchedule>(_types);
            var types = Sheets.Schedule.Types;
            void Add(string path, Item item) => _files.Add(new KeyValuePair<string, Item>(path, item));

            // Reserve project files first, then every mark in schedule order, even when refused.
            string joined = names.Take(project ?? "RebarX", " - Drawings.pdf");
            string schedules = names.Take(project ?? "RebarX", " - Bar schedule.pdf");
            string workbook = names.Take(project ?? "RebarX", " - Bar schedule.xlsx");
            string warnings = project == null ? names.Take(WarningsPdf.Title, ".pdf") : names.Take(project, " - " + WarningsPdf.Title + ".pdf");
            string frame = names.Take(RebarXCad.FrameStem(project), RebarXCad.FrameEnding(Sheets.Size.Name));
            // No type's DXF takes the frame's name either, so a type's DWG and DXF always share theirs.
            names.Take(Path.GetFileNameWithoutExtension(frame), ".dxf");
            string drawing = names.Take(project ?? "RebarX", ".dwg"), drawingDxf = names.Take(project ?? "RebarX", ".dxf");
            // The project's own files hold an older copy of the one type exported.
            if (!all)
            {
                _joined = new[] { joined, schedules, workbook }.Select(Path.GetFileName).ToArray();
                if (types.Count > 1) _mark = _types[0].Mark;
            }
            foreach (var type in types)
            {
                stop.ThrowIfCancellationRequested();
                string pdf = names.Take(Prefix(type.Mark), " - Drawings.pdf");
                string excel = names.Take(Prefix(type.Mark), " - Bar schedule.xlsx");
                if (!all && selected.Contains(type)) { joined = pdf; workbook = excel; }
            }
            if (apart) _earlier.Add(Path.GetFileName(joined));
            else Add(joined, new Item(Kind.Joined));

            // Reserve every mark for each sheet-number width, even when a type has no sheets.
            // All three extensions leave the same room for the mark at the path limit.
            var ranks = new Dictionary<int, Dictionary<PileTypeSchedule, int>>();
            int Rank(PileTypeSchedule type, string ending)
            {
                if (!ranks.TryGetValue(ending.Length, out var order))
                {
                    var reserved = new Names(_folder);
                    ranks[ending.Length] = order = new Dictionary<PileTypeSchedule, int>();
                    foreach (var pile in types)
                    {
                        stop.ThrowIfCancellationRequested();
                        reserved.Take(Prefix(pile.Mark), ending + ".dwg", out int number);
                        order.Add(pile, number);
                    }
                }
                return order[type];
            }

            // Sheets are numbered through the project, so an earlier export can hold a type under other numbers, or a type that is
            // now renamed, removed or refused. One type's export looks for that type, the project's for any of its types.
            const string views = " - (Sheet [0-9]+|Drawings|Bar schedule)";
            string Former(PileTypeSchedule type)
            {
                int rank = Rank(type, " - Sheet 1");
                return Regex.Escape(RebarXExport.FileName(Prefix(type.Mark)).TrimEnd(' ', '.')) + views
                    + (rank == 1 ? "" : @" \(" + rank.ToString(CultureInfo.InvariantCulture) + @"\)");
            }
            const RegexOptions options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
            var former = (all ? types : _types).Select(Former);
            // A frame that no drawing of this export reads. Another type's drawing can still read it, so one type's export leaves it out.
            string frames = all || _cad.OneDrawing
                ? "|" + Regex.Escape(RebarXExport.FileName(RebarXCad.FrameStem(project))) + @" - Frame A[0-9]\.dwg" : "";
            _former = new Regex("^((" + string.Join("|", former) + @")\.(dwg|dxf|pdf|xlsx)" + frames + ")$", options);
            // An unknown prefix may belong to another project. Only a single mark before a numbered sheet is identifiable.
            if (all && project != null)
                _missing = new Regex("^" + Regex.Escape(RebarXExport.FileName(project)) +
                    @" - (?:(?! - ).)+ - Sheet [0-9]+( \([0-9]+\))?\.(dwg|dxf|pdf)$", options);

            void Page(string path, Item item)
            {
                _pages.Add(item);
                if (apart) Add(path, item);
                else _earlier.Add(Path.GetFileName(path));
            }

            foreach (var type in types)
            {
                stop.ThrowIfCancellationRequested();
                if (Sheets.Numbers[type.Mark] == null) continue;
                string mark = type.Mark, prefix = Prefix(mark);
                void Drawing(string view, Func<Sheet> draw)
                {
                    var item = new Item(Kind.Drawing, type, draw);
                    string ending = " - " + view;
                    int rank = Rank(type, ending);
                    string pdf = names.Take(prefix, ending + ".pdf", rank);
                    if (!selected.Contains(type)) return;
                    Page(pdf, item);
                }
                Drawing(Sheets.ElevationView(mark), () => Sheets.SheetOf(mark, out _));
                for (int i = 0; i < Sheets.SectionPages(mark); i++)
                {
                    int index = i;
                    Drawing(Sheets.SectionsView(mark, index), () => Sheets.SectionsSheetOf(mark, out _, index));
                }
                Drawing(Sheets.ScheduleSheetView(mark), () => Sheets.ScheduleSheetOf(mark, out _));
                if (Sheets.NeedsListsSheet(mark)) Drawing(Sheets.ListsSheetView(mark), () => Sheets.ListsSheetOf(mark, out _));
            }
            // A drawing for each type, or the project's with all of its types whichever is exported. The other setting's files
            // can be there from an earlier export.
            void Cad(string dwg, string dxf, string mark)
            {
                Add(dwg, new Item((stream, token) => _cad.WriteDwg(stream, mark, frame, token)));
                Add(dxf, new Item((stream, token) => _cad.WriteDxf(stream)));
            }
            string only = null;
            if (_cad.OneDrawing) Cad(drawing, drawingDxf, null);
            // After one type's export, the project's drawing may be the only one of the other types. RebarX writes it with its
            // DXF, so one of them alone is the user's own file.
            else if (all && File.Exists(drawing) && File.Exists(drawingDxf)) foreach (string whole in new[] { drawing, drawingDxf }) _earlier.Add(Path.GetFileName(whole));
            foreach (var type in types)
            {
                stop.ThrowIfCancellationRequested();
                int rank = Rank(type, "");
                string dwg = names.Take(Prefix(type.Mark), ".dwg", rank), dxf = names.Take(Prefix(type.Mark), ".dxf", rank);
                if (!_cad.OneDrawing && selected.Contains(type))
                {
                    Cad(dwg, dxf, type.Mark);
                    if (!all) only = dwg;
                }
                else if (all || _cad.OneDrawing) foreach (string other in new[] { dwg, dxf }) _earlier.Add(Path.GetFileName(other));
            }
            if (!_cad.Complete) Add(frame, new Item((stream, token) => _cad.WriteFrame(stream, frame, only)));
            foreach (var form in names.Schedules(types, stop, project))
            {
                if ((all || selected.Contains(form.Type)) && form.Type.Bars.Count > 0)
                {
                    if (all) Page(form.Path, new Item(Kind.Schedule, form.Type));
                    else
                    {
                        var item = new Item(Kind.Schedule, form.Type);
                        _pages.Add(item);
                        Add(form.Path, item);
                    }
                }
                else if (all || selected.Contains(form.Type)) _earlier.Add(Path.GetFileName(form.Path));
            }
            if (all)
            {
                if (!apart && _pages.Any(p => p.Format == Kind.Schedule)) Add(schedules, new Item(Kind.JoinedSchedules));
                else _earlier.Add(Path.GetFileName(schedules));
            }
            if (all || _types[0].Bars.Count > 0)
                Add(workbook, new Item(Kind.Workbook, all ? null : _types[0]));
            else _earlier.Add(Path.GetFileName(workbook));
            if (Warnings.IsEmpty) _earlier.Add(Path.GetFileName(warnings));
            else Add(warnings, new Item(Kind.Warnings));
        }

        private enum Earlier { Other, Certain, Joined, Missing }

        private Earlier Classify(string name)
        {
            if (_joined.Contains(name, StringComparer.OrdinalIgnoreCase))
                return _mark == null ? Earlier.Certain : Earlier.Joined;
            if (_earlier.Contains(name) || _former?.IsMatch(name) == true) return Earlier.Certain;
            return _missing?.IsMatch(name) == true ? Earlier.Missing : Earlier.Other;
        }

        private ILookup<Earlier, string> Groups() => FileSet.Left(_folder, "", new[] { "" }, Destinations).ToLookup(Classify);

        internal string[] Left() => FileSet.Left(_folder, "", new[] { "" }, Destinations)
            .Where(name => Classify(name) != Earlier.Other).ToArray();

        internal string EarlierFiles()
        {
            var groups = Groups();
            var notes = new List<string>();
            if (groups.Contains(Earlier.Certain)) notes.Add(Certain(groups[Earlier.Certain].ToArray()));
            var joined = groups[Earlier.Joined].OrderBy(name =>
                Array.FindIndex(_joined, item => string.Equals(name, item, StringComparison.OrdinalIgnoreCase))).ToArray();
            if (joined.Length > 0)
            {
                bool one = joined.Length == 1;
                string names = one ? joined[0] : string.Join(", ", joined.Take(joined.Length - 1)) + " and " + joined.Last();
                notes.Add(names + (one ? " holds" : " hold") + " an older " + _mark +
                    ". Export all pile types to update " + (one ? "it." : "them."));
            }
            var missing = groups[Earlier.Missing].ToArray();
            if (missing.Length > 0)
            {
                bool one = missing.Length == 1;
                notes.Add(missing[0] + (one ? " names" : " and " + (missing.Length - 1) + " more name") +
                    " a pile type that this project does not have. Check " + (one ? "it" : "them") + " before you send the folder.");
            }
            return string.Join(Environment.NewLine, notes);
        }

        private static string Certain(string[] left)
        {
            string more = left.Length > 3 ? " and " + (left.Length - 3).ToString(CultureInfo.InvariantCulture) + " more" : "";
            bool one = left.Length == 1;
            return mbi.platform.validation.Counts.Of(left.Length, "file") + " from an earlier export " + (one ? "is" : "are") +
                " still in the folder: " + string.Join(", ", left.Take(3)) + more + ". Delete " + (one ? "it" : "them") +
                " if you no longer need " + (one ? "it" : "them") + ".";
        }

        internal IReadOnlyList<string> Replaced() => FileSet.Replaced(Destinations);

        // Call after generation. Only the callback needs the window thread. Null means cancel.
        internal IReadOnlyList<string> Approved(Func<string, string, string, bool> confirm, IReadOnlyList<string> paths = null)
        {
            paths = paths ?? Replaced();
            if (paths.Count == 0) return paths;
            string question = paths.Count == 1 ? "Replace " + Path.GetFileName(paths[0]) + "?" :
                "Replace " + paths.Count + " files?" + Environment.NewLine +
                string.Join(Environment.NewLine, paths.OrderBy(path =>
                    path.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase) ? 0 :
                    path.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) ? 1 : 2).Take(10).Select(Path.GetFileName));
            if (paths.Count > 10) question += Environment.NewLine + "and " + (paths.Count - 10) + " more";
            return confirm("Export folder", question, "Replace") ? paths : null;
        }
    }
}

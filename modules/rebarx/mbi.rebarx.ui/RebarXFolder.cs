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
        internal static string Saved(int count) => "Saved " + mbi.platform.validation.Counts.Of(count, "file") + ".";

        internal static string Failure(string folder, Exception error)
        {
            const string general = "RebarX could not export the files. Open Log Viewer for details.";
            if (string.IsNullOrEmpty(folder)) return general;
            if (error is IOException)
            {
                string message = error.Message;
                if (message == FontProblem || message == LongPath ||
                    message.EndsWith(" appeared during export. Nothing changed. Export again.", StringComparison.Ordinal) ||
                    message.StartsWith("RebarX could not replace ", StringComparison.Ordinal) &&
                    message.EndsWith(" Nothing was written.", StringComparison.Ordinal)) return message;

                // FileSet can wrap a system message and append recovery paths. Keep the recovery advice.
                if (error.InnerException != null && message.StartsWith(error.InnerException.Message + Environment.NewLine, StringComparison.Ordinal))
                {
                    string recovery = message.Substring(error.InnerException.Message.Length);
                    if (recovery.Contains(" was not put back. Your earlier copy is here: ") ||
                        recovery.Contains(" was written and could not be removed."))
                        return Failure(folder, error.InnerException) + recovery;
                }
            }
            for (var cause = error; cause != null; cause = cause.InnerException)
            {
                if (cause is OutOfMemoryException)
                    return "There is not enough memory to export to " + folder + ". Close other programs and export again.";
                if (cause is DirectoryNotFoundException || cause is DriveNotFoundException)
                    return "RebarX cannot find " + folder + ". Choose an existing folder.";
                if (cause is IOException && ((cause.HResult & 65535) == 112 || (cause.HResult & 65535) == 39))
                    return "There is not enough disk space to export to " + folder + ". Free up space or choose another drive.";
            }
            if (error is IOException || error is UnauthorizedAccessException)
                return "RebarX cannot write to " + folder + ". Check your permissions or choose another folder.";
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

            // Keep the view, collision number and extension intact even at the path limit.
            internal string Take(string stem, string ending)
            {
                string clean = RebarXExport.FileName(stem);
                string extension = Path.GetExtension("x" + ending);
                string view = ending.Substring(0, ending.Length - extension.Length);
                for (int i = 1; ; i++)
                {
                    string suffix = view + (i == 1 ? "" : " (" + i.ToString(CultureInfo.InvariantCulture) + ")") + extension;
                    int room = RebarXExport.MaxPdfPath - Path.Combine(_folder, suffix).Length;
                    if (room < 1) throw new PathTooLongException(LongPath);
                    string name = Cut(clean, room);
                    if (Regex.IsMatch(name + suffix, @"^(CON|PRN|AUX|NUL|(?:COM|LPT)[1-9\u00B9\u00B2\u00B3]) *(\.|$)",
                        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                        name = Cut("_" + name, room);
                    string path = Path.Combine(_folder, name + suffix);
                    if (_taken.Add(path)) return path;
                }
            }
        }

        internal enum Kind { Joined, Drawing, Schedule, Workbook, Warnings }

        internal sealed class Item
        {
            internal readonly Kind Format;
            internal readonly PileTypeSchedule Type;
            internal readonly Func<Sheet> Draw;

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
                        Sheets.Revisions, font, Sheets.Read.Input.Issues, Sheets.Numbers[type.Mark].Schedule, stop);
                // Keep only the text between the subset and rendering passes.
                var sheet = part.Draw();
                stop.ThrowIfCancellationRequested();
                return new[] { new PdfPage(sheet.Size.Width, sheet.Size.Height, SheetPdf.TextOf(sheet), subset =>
                {
                    stop.ThrowIfCancellationRequested();
                    return SheetPdf.Content(part.Draw(), font, subset);
                }) };
            }
            return PdfPages.Write(item.Format == Kind.Joined ? Pages.SelectMany(Compose) : Compose(item), font);
        }

        internal IEnumerable<Target> Targets(IResultWorkbook writer, IContentHasher hasher, CancellationToken stop, Action<int, int> progress = null)
        {
            // FileSet consumes each pair in order. Release the CAD document before the next sheet.
            int done = 0;
            Action<Stream> dxf = null;
            foreach (var file in Files)
            {
                var item = file.Value;
                yield return new Target(file.Key, stream =>
                {
                    stop.ThrowIfCancellationRequested();
                    switch (Path.GetExtension(file.Key))
                    {
                        case ".dwg":
                        case ".dxf":
                            // The CAD writers can close their stream. Keep the staged file open for FileSet.
                            using (var cad = new MemoryStream())
                            {
                                if (dxf == null)
                                {
                                    var sheet = item.Draw();
                                    stop.ThrowIfCancellationRequested();
                                    dxf = mbi.cad.SheetCad.WriteDwgWithDxf(cad, sheet);
                                }
                                else { dxf(cad); dxf = null; }
                                cad.TryGetBuffer(out var data);
                                stream.Write(data.Array, data.Offset, data.Count);
                            }
                            break;
                        default:
                            byte[] bytes = item.Format == Kind.Workbook ? Excel(item, writer, hasher, stop) : Pdf(item, stop);
                            stream.Write(bytes, 0, bytes.Length);
                            break;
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

        internal static string Reason(string mark, string why)
        {
            if (why.StartsWith(mark + " ", StringComparison.Ordinal)) return why;
            if (why == nameof(PileLeftOutReason.Error)) why = "an error in the cage prevents drawing";
            if (why == nameof(PileLeftOutReason.Proportion)) why = "the cage is too long or too short to draw";
            return "RebarX skipped " + mark + " (" + why.TrimEnd(' ', '.') + "). Check the pile type and export again.";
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
        private readonly List<Item> _pages = new List<Item>();
        private readonly List<string> _skipped = new List<string>();
        private readonly List<PileTypeSchedule> _types = new List<PileTypeSchedule>();

        internal RebarXSheets Sheets { get; }
        internal ProjectWarnings Warnings { get; private set; }
        internal IReadOnlyList<KeyValuePair<string, Item>> Files => _files;
        internal IReadOnlyList<Item> Pages => _pages;
        internal string Skipped => string.Join(Environment.NewLine, _skipped);
        private IEnumerable<Target> Destinations => _files.Select(f => new Target(f.Key, null));

        private RebarXFolder(RebarXRead read, SheetSize size, string folder)
        {
            Sheets = RebarXSheets.Of(read, size: size);
            _folder = folder;
        }

        internal static RebarXFolder Of(RebarXSheets page, string folder, string projectName, string mark,
            bool apart, CancellationToken stop, Action<int, int> progress = null) =>
            Of(page.Read.ForExport(), page.Size, folder, projectName, mark, apart, stop, progress);

        internal static RebarXFolder Of(RebarXRead read, SheetSize size, string folder, string projectName, string mark,
            bool apart, CancellationToken stop, Action<int, int> progress)
        {
            stop.ThrowIfCancellationRequested();
            var plan = new RebarXFolder(read, size, folder);
            var sheets = plan.Sheets;
            stop.ThrowIfCancellationRequested();
            // The first sheet can number the entire project. A cancelled calculation never enters the read's cache.
            read.NumberSheets(size, RebarXListsSheet.ForProject, stop);
            var missing = new Dictionary<string, string>(PileMarks.Comparer);
            int done = 0;
            // Warnings describe the entire project, including when just one type is selected.
            foreach (var type in sheets.Schedule.Types)
            {
                stop.ThrowIfCancellationRequested();
                string why = RebarXExport.Refusal(sheets, type.Mark, stop);
                if (why != null) missing[type.Mark] = why;
                if (mark == null || PileMarks.Comparer.Equals(type.Mark, mark))
                {
                    if (why == null) plan._types.Add(type);
                    else plan._skipped.Add(Reason(type.Mark, why));
                }
                progress?.Invoke(++done, sheets.Schedule.Types.Count);
            }
            stop.ThrowIfCancellationRequested();
            if (plan._types.Count == 0)
            {
                if (plan._skipped.Count == 0) plan._skipped.Add(RebarXExport.NothingDrawnText);
                return plan;
            }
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
            string joined = names.Take(project ?? "RebarX", ".pdf");
            string workbook = names.Take(project ?? "RebarX", " - Bar schedule.xlsx");
            string warnings = project == null ? names.Take(WarningsPdf.Title, ".pdf") : names.Take(project, " - " + WarningsPdf.Title + ".pdf");
            foreach (var type in types)
            {
                stop.ThrowIfCancellationRequested();
                string pdf = names.Take(Prefix(type.Mark), ".pdf");
                string excel = names.Take(Prefix(type.Mark), " - Bar schedule.xlsx");
                if (!all && selected.Contains(type)) { joined = pdf; workbook = excel; }
            }
            if (apart) _earlier.Add(Path.GetFileName(joined));
            else Add(joined, new Item(Kind.Joined));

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
                    string dwg = names.Take(prefix, ending + ".dwg");
                    string dxf = names.Take(prefix, ending + ".dxf");
                    string pdf = names.Take(prefix, ending + ".pdf");
                    if (!selected.Contains(type)) return;
                    Add(dwg, item);
                    Add(dxf, item);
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
            foreach (var form in names.Schedules(types, stop, project))
                if (selected.Contains(form.Type) && form.Type.Bars.Count > 0)
                    Page(form.Path, new Item(Kind.Schedule, form.Type));
            if (all || _types[0].Bars.Count > 0)
                Add(workbook, new Item(Kind.Workbook, all ? null : _types[0]));
            if (Warnings.IsEmpty) _earlier.Add(Path.GetFileName(warnings));
            else Add(warnings, new Item(Kind.Warnings));
        }

        // Exact names only. A shared prefix and ending do not identify a project or a type.
        internal string[] Left() => FileSet.Left(_folder, "", _earlier, Destinations).Where(_earlier.Contains).ToArray();

        internal string EarlierFiles()
        {
            var left = Left();
            if (left.Length == 0) return "";
            string more = left.Length > 3 ? " and " + (left.Length - 3).ToString(CultureInfo.InvariantCulture) + " more" : "";
            return "RebarX kept " + string.Join(", ", left.Take(3)) + more + ".";
        }

        internal IReadOnlyList<string> Replaced() => FileSet.Replaced(Destinations);

        // Call after generation. Only the callback needs the window thread. Null means cancel.
        internal IReadOnlyList<string> Approved(Func<string, string, string, bool> confirm, IReadOnlyList<string> paths = null)
        {
            paths = paths ?? Replaced();
            if (paths.Count == 0) return paths;
            string question = paths.Count == 1 ? "Replace " + Path.GetFileName(paths[0]) + "?" :
                "Replace " + paths.Count + " files?" + Environment.NewLine +
                string.Join(Environment.NewLine, paths.Take(10).Select(Path.GetFileName));
            if (paths.Count > 10) question += Environment.NewLine + "and " + (paths.Count - 10) + " more";
            return confirm("Export folder", question, "Replace") ? paths : null;
        }
    }
}

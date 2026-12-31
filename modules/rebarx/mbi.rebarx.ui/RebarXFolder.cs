using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using mbi.platform.drawing;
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
        internal sealed class Names
        {
            private readonly string _folder;
            private readonly HashSet<string> _taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            internal Names(string folder) => _folder = Path.GetFullPath(folder);

            // Keep the view, collision number and extension intact even at the path limit.
            internal string Take(string stem, string ending)
            {
                string clean = RebarXExport.FileName(stem).TrimEnd(' ', '.');
                string extension = Path.GetExtension("x" + ending);
                string view = ending.Substring(0, ending.Length - extension.Length);
                for (int i = 1; ; i++)
                {
                    string suffix = view + (i == 1 ? "" : " (" + i.ToString(CultureInfo.InvariantCulture) + ")") + extension;
                    int room = RebarXExport.MaxPdfPath - Path.Combine(_folder, suffix).Length;
                    if (room < 1) throw new PathTooLongException("The folder path is too long. Choose a folder with a shorter path.");
                    string name = clean.Substring(0, Math.Min(room, clean.Length)).TrimEnd(' ', '.');
                    if (name.Length > 0 && char.IsHighSurrogate(name[name.Length - 1])) name = name.Substring(0, name.Length - 1);
                    if (name.Length == 0) name = "_";
                    if (Regex.IsMatch(name + suffix, @"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9]) *(\.|$)",
                        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                    {
                        name = "_" + name.Substring(0, Math.Min(room - 1, name.Length)).TrimEnd(' ', '.');
                        if (char.IsHighSurrogate(name[name.Length - 1])) name = name.Substring(0, name.Length - 1);
                    }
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

        private RebarXFolder(RebarXSheets page, string folder)
        {
            Sheets = RebarXSheets.Of(page.Read, size: page.Size);
            _folder = folder;
        }

        internal static RebarXFolder Of(RebarXSheets page, string folder, string projectName, string mark,
            bool apart, CancellationToken stop, Action<int, int> progress = null)
        {
            stop.ThrowIfCancellationRequested();
            var plan = new RebarXFolder(page, folder);
            var sheets = plan.Sheets;
            var missing = new Dictionary<string, string>(PileMarks.Comparer);
            int done = 0;
            // Warnings describe the entire project, including when just one type is selected.
            foreach (var type in sheets.Schedule.Types)
            {
                stop.ThrowIfCancellationRequested();
                string why = RebarXExport.Refusal(sheets, type.Mark);
                if (why != null) missing[type.Mark] = why;
                if (mark == null || PileMarks.Comparer.Equals(type.Mark, mark))
                {
                    if (why == null) plan._types.Add(type);
                    else plan._skipped.Add(why.StartsWith(type.Mark + " ", StringComparison.Ordinal) ? why :
                        "RebarX skipped " + type.Mark + " (" + why + "). Check the pile type and export again.");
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
            plan.List(project, mark == null, apart, stop);
            stop.ThrowIfCancellationRequested();
            return plan;
        }

        private void List(string project, bool all, bool apart, CancellationToken stop)
        {
            var names = new Names(_folder);
            string Prefix(string mark) => project == null ? mark : project + " - " + mark;
            string stem = all ? project ?? "RebarX" : Prefix(_types[0].Mark);
            void Add(string path, Item item) => _files.Add(new KeyValuePair<string, Item>(path, item));

            string joined = names.Take(stem, ".pdf");
            if (apart) _earlier.Add(Path.GetFileName(joined));
            else Add(joined, new Item(Kind.Joined));

            void Page(string path, Item item)
            {
                _pages.Add(item);
                if (apart) Add(path, item);
                else _earlier.Add(Path.GetFileName(path));
            }

            foreach (var type in _types)
            {
                stop.ThrowIfCancellationRequested();
                string mark = type.Mark, prefix = Prefix(mark);
                void Drawing(string view, Func<Sheet> draw)
                {
                    var item = new Item(Kind.Drawing, type, draw);
                    string ending = " - " + view;
                    Add(names.Take(prefix, ending + ".dwg"), item);
                    Add(names.Take(prefix, ending + ".dxf"), item);
                    Page(names.Take(prefix, ending + ".pdf"), item);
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
            foreach (var type in _types.Where(t => t.Bars.Count > 0))
                Page(names.Take(Prefix(type.Mark), " - Bar schedule.pdf"), new Item(Kind.Schedule, type));
            if (all || _types[0].Bars.Count > 0)
                Add(names.Take(stem, " - Bar schedule.xlsx"), new Item(Kind.Workbook, all ? null : _types[0]));
            string warnings = project == null ? names.Take(WarningsPdf.Title, ".pdf") : names.Take(project, " - " + WarningsPdf.Title + ".pdf");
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

        // Call after generation. Only the callback needs the window thread. Null means cancel.
        internal IReadOnlyList<string> Approved(Func<string, string, string, bool> confirm)
        {
            var paths = FileSet.Replaced(Destinations);
            if (paths.Count == 0) return paths;
            string question = "Replace these files?" + Environment.NewLine + string.Join(Environment.NewLine, paths.Select(Path.GetFileName));
            return confirm("Export folder", question, "Replace") ? paths : null;
        }
    }
}

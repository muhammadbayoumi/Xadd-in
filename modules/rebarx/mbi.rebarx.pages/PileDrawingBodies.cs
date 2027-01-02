using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.window;
using mbi.platform.validation;
using mbi.rebarx.ui.results;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using mbi.window.core;
using mbi.window.pages;

namespace mbi.rebarx.pages
{
    /// <summary>Drawing uses the scenes of the current sheets. Each project keeps its own last plan.</summary>
    internal sealed class PileDrawingBodies
    {
        private RebarXSheets _source;
        private readonly Dictionary<string, List<DrawingView>> _views = new Dictionary<string, List<DrawingView>>(PileMarks.Comparer);
        internal const int ElevationHeightDip = 480;
        internal const int SectionHeightDip = 240;
        internal const string PickerName = "Pile type";
        internal const string DrawingsView = "Elevation and sections";

        internal static string ElevationCaption(string mark) => "Elevation, " + mark;

        internal static DrawingPart Elevation(PileTypeDrawing type) =>
            new DrawingPart(ElevationCaption(type.Mark), type.Elevation, ElevationHeightDip, RebarXPrint.Palette, layout: ElevationScene.WindowLayout,
                group: "elevation", groupTitle: "Elevation");

        internal static string SectionCaption(PileSectionDrawing section, string mark) =>
            "Section " + section.Cut.Letter + ", " + mark + (section.Cut.AtLap ? ", at lap" : "");

        internal static string NotDrawnText(PileLeftOut type) => "Not drawn: " + type.Mark + " (" + type.Why + ")";

        internal static bool HasIssues(PileLeftOut type) => type.Reason != PileLeftOutReason.Proportion;

        internal static string PageReason(PileLeftOut type)
        {
            string why = type.Reason == PileLeftOutReason.BarsCollide ? "its " + type.Why : type.Why;
            return type.Mark + " isn't drawn: " + why + "." + (HasIssues(type) ? " Issues says what to change." : "");
        }

        internal static BodyNote NotDrawn(PileLeftOut type, Func<string, PagePlace> issues) =>
            new BodyNote(NotDrawnText(type), HasIssues(type) && issues != null ? new Func<PagePlace>(() => issues(type.Mark)) : null);

        internal DrawingBody Working(RebarXSheets sheets, string mark, Action<string> choose,
            Func<string, PagePlace> issues, string whyNone, PageSelection cage, bool onCage, bool onPiles, RebarXRead read = null) =>
            Drawing(sheets, mark, choose, issues, whyNone, cage, onCage, onPiles, null, null, false, sheets?.Read ?? read);

        internal DrawingBody Sheets(RebarXSheets sheets, string mark, string view, Action<string> choose,
                                    Action<string> show, string whyNone = null, PageSelection cage = null, bool onCage = false,
                                    bool canExport = true) =>
            Drawing(sheets, mark, choose, null, whyNone, cage, onCage, false, view, show, canExport);

        private DrawingBody Drawing(RebarXSheets sheets, string mark, Action<string> choose,
            Func<string, PagePlace> issues, string whyNone, PageSelection cage, bool onCage, bool onPiles,
            string view, Action<string> show, bool canExport, RebarXRead read = null)
        {
            bool pane = show == null;
            string first = pane ? DrawingsView : "Elevation";
            PileDrawings drawings = sheets?.Drawings;
            var notes = pane && drawings != null
                ? drawings.LeftOut.Select(t => NotDrawn(t, issues)).ToList() : new List<BodyNote>();
            if (!pane && drawings != null && drawings.Types.Count == 0 && drawings.LeftOut.Count == 0 && sheets.LayoutPages.Any())
            {
                var pages = sheets.LayoutPages.Select(n => DrawingView.Of("Layout" + n, sheets.LayoutView(n), sheets.LayoutSheet(n))).ToList();
                return new DrawingBody(pages, pages.Any(p => p.Id == view) ? view : pages[0].Id, show);
            }
            if (drawings == null || (drawings.Types.Count == 0 && drawings.LeftOut.Count == 0))
            {
                string words = whyNone ?? "Nothing to draw yet.";
                // The plan needs only the piles, also where the types cannot be drawn.
                if (pane && read != null && read.Input.Project.Piles.Count > 0)
                    return WorkingView(sheets, read, null, null, notes, choose, null, false, onPiles, words);
                var empty = DrawingView.None(first, first, words);
                return new DrawingBody(new[] { empty }, empty.Id, notes: notes);
            }

            var marks = PileInput.Marks(sheets.Read.Reads[RebarXTables.PileTypes].Snapshot, PileTables.Type);
            var omitted = drawings.LeftOut.ToDictionary(t => t.Mark, PileMarks.Comparer);
            var chosen = marks.FirstOrDefault(m => PileMarks.Comparer.Equals(m, mark)) ?? sheets.FirstDrawn ?? marks.First();
            var items = marks.Select(m => new ChoiceRowItem(m, omitted.TryGetValue(m, out var left) ? "Not drawn (" + left.Why + ")" : null));
            var choice = new RowChoice(PickerName, items, chosen, choose);
            if (omitted.TryGetValue(chosen, out var missing))
            {
                if (pane) return WorkingView(sheets, read, null, choice, notes, choose, null, false, onPiles, NotDrawnText(missing));
                string reason = PageReason(missing);
                notes.Add(new BodyNote(reason, () => PagePlace.Of(RebarXPages.PileTypesPage, TableEntities.Row(PileTables.Types, chosen))));
                AddWarnings(sheets, chosen, notes, false);
                var empty = DrawingView.None(first, first, reason);
                var pages = new[] { empty }.Concat(sheets.LayoutPages.Select(n =>
                    DrawingView.Of("Layout" + n, sheets.LayoutView(n), sheets.LayoutSheet(n)))).ToList();
                return new DrawingBody(pages, pages.Any(p => p.Id == view) ? view : empty.Id, show, choice, notes);
            }

            var type = drawings.Types.First(t => PileMarks.Comparer.Equals(t.Mark, chosen));
            if (pane) return WorkingView(sheets, read, type, choice, notes, choose, cage, onCage, onPiles, null);
            var views = Views(sheets, type.Mark);
            AddWarnings(sheets, type.Mark, notes, canExport && views.All(v => v.Sheet != null));
            if (!views.Any(v => v.Id == view)) view = first;
            var bars = ZoneBars(sheets.Read, type.Mark, cage, out _);
            return new DrawingBody(views, view, views.Count == 1 ? null : show, choice, notes, bars,
                onCage ? new Func<EntityRef, PagePlace>(entity => ZonePlace(sheets, choose, entity)) : null);
        }

        private readonly Dictionary<string, (Viewport Head, Viewport Toe)?> _ends =
            new Dictionary<string, (Viewport, Viewport)?>(PileMarks.Comparer);

        // The plan and the elevation stay where these two cannot be drawn, as the sheet's own maker holds the same failures.
        private static (Viewport Head, Viewport Toe)? Ends(SheetSize size, PileTypeSchedule type, string version)
        {
            try { return PileEnds.Of(size, type, version); }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException) { return null; }
        }

        private DrawingBody WorkingView(RebarXSheets sheets, RebarXRead read, PileTypeDrawing type, RowChoice choice, List<BodyNote> notes,
            Action<string> choose, PageSelection cage, bool onCage, bool onPiles, string reason)
        {
            Use(sheets);
            const string notDrawn = "Not drawn.";
            string missing = type == null ? (choice == null ? reason : notDrawn)
                : sheets.WaitsForItsCage(type.Mark) ? RebarXResults.NoCageYet : null;
            var plan = Plan(read.Input, read.Snapshot.Fingerprint, notes);
            var elevation = type == null ? new DrawingPart("Elevation", reason, "elevation", "Elevation") : Elevation(type);
            var parts = new List<DrawingPart> { plan, elevation };
            const string ends = "Head and toe";
            if (missing != null)
            {
                parts.Add(new DrawingPart("Sections", missing, "sections", "Sections", true));
                parts.Add(new DrawingPart(ends, missing, "ends", ends, true));
            }
            else
            {
                parts.AddRange(type.Sections.Select(s => new DrawingPart(SectionCaption(s, type.Mark), s.Scene, SectionHeightDip, RebarXPrint.Palette,
                    group: "sections", groupTitle: "Sections", secondColumn: true)));
                if (!_ends.TryGetValue(type.Mark, out var pair))
                {
                    var schedule = sheets.Schedule.Types.First(t => PileMarks.Comparer.Equals(t.Mark, type.Mark));
                    _ends[type.Mark] = pair = Ends(sheets.Size, schedule, sheets.Version);
                }
                if (pair == null) parts.Add(new DrawingPart(ends, notDrawn, "ends", ends, true));
                else
                {
                    parts.Add(new DrawingPart("Head, " + type.Mark, pair.Value.Head, RebarXPrint.Palette, "ends", ends, true));
                    parts.Add(new DrawingPart("Toe, " + type.Mark, pair.Value.Toe, RebarXPrint.Palette, "ends", ends, true));
                }
            }

            PagePlace Pick(EntityRef entity)
            {
                if (entity.Kind == TableEntities.RowKind && TableEntities.TryRead(entity, out var table, out var key, out _) && table == PileTables.Piles)
                {
                    var row = read.Snapshot.Tables[table].Rows.FirstOrDefault(r => r.Key == key);
                    if (row == null) return null;
                    // The type and the page change before the cursor lands: the mark goes to the pile pressed, not back to the last one.
                    Selected = entity;
                    choose(PileInput.MarkOf(row[RebarXTables.HeaderOf(table, PileTables.Type)]));
                    return PilePlace(entity);
                }
                return onCage ? ZonePlace(sheets, choose, entity) : null;
            }

            var bars = ZoneBars(read, type?.Mark, cage, out var range) ?? Enumerable.Empty<EntityRef>();
            var view = DrawingView.Of(DrawingsView, DrawingsView, parts);
            return new DrawingBody(new[] { view }, view.Id, choice: choice, notes: notes, marked: new[] { Selected }.Concat(bars), // A crowded plan names the first.
                picked: Pick, range: range, firstGroup: onPiles ? plan.Group : elevation.Group, mainPart: elevation);
        }

        private void Use(RebarXSheets sheets)
        {
            if (_source == sheets) return;
            _source = sheets;
            _views.Clear();
            _ends.Clear();
        }

        private List<DrawingView> Views(RebarXSheets sheets, string mark)
        {
            Use(sheets);
            if (_views.TryGetValue(mark, out var views)) return views;
            views = new List<DrawingView>();
            void Add(string id, string title, Sheet sheet, string reason) =>
                views.Add(sheet == null ? DrawingView.None(id, title, reason) : DrawingView.Of(id, title, sheet));

            foreach (int n in sheets.LayoutPages)
                Add("Layout" + n, sheets.LayoutView(n), sheets.LayoutSheet(n), null);
            Add("Elevation", sheets.ElevationTitle(mark), sheets.SheetOf(mark, out string why), why);
            for (int page = 0; page < sheets.SectionPages(mark); page++)
                Add(page == 0 ? "Sections" : "Sections" + (page + 1), sheets.SectionsView(mark, page), sheets.SectionsSheetOf(mark, out why, page), why);
            string schedule = sheets.ScheduleSheetView(mark);
            if (schedule != null) Add("Schedule", schedule, sheets.ScheduleSheetOf(mark, out why), why);
            string lists = sheets.ListsSheetView(mark);
            if (lists != null) Add("Lists", lists, sheets.ListsSheetOf(mark, out why), why);
            return _views[mark] = views;
        }

        private static void AddWarnings(RebarXSheets sheets, string mark, List<BodyNote> notes, bool canExport)
        {
            var project = ProjectWarnings.Of(sheets.Size, sheets.Read, sheets.Drawings.LeftOut, null,
                sheets.ScaleWarnings, sheets.DetailsWarnings, sheets.ListWarnings, sheets.ColumnWarnings, sheets.ZoneWarnings);
            var group = project.Types.FirstOrDefault(t => PileMarks.Comparer.Equals(t.Mark, mark));
            int errors = group?.Findings.Count(f => f.Severity == Severity.Error) ?? 0;
            int warnings = group?.Findings.Count(f => f.Severity == Severity.Warning) ?? 0;
            if (errors + warnings == 0)
            {
                if (canExport && project.Errors + project.Warnings > 0)
                    notes.Add(new BodyNote("The export adds a page with the project's warnings."));
                return;
            }
            sheets.Read.Findings(mark, out int checkedErrors, out int checkedWarnings, out _);
            Func<PagePlace> checks = () => PagePlace.Of(RebarXPages.PileTypesPage, TableEntities.Cell(PileTables.Types, mark, RebarXResults.Checks));
            string text = mark + " has " + Counts.ErrorsAndWarnings(errors, warnings, " and ") + ".";
            if (canExport) text += " The export adds a page that lists " + (errors + warnings == 1 ? "it." : "them.");
            notes.Add(new BodyNote(text, checkedErrors + checkedWarnings > 0 ? checks : null));
            foreach (var finding in group.Findings.Where(f => f.RuleId.StartsWith("Sheet ", StringComparison.Ordinal)))
                notes.Add(new BodyNote(finding.Title + (finding.Detail == null ? "" : " " + finding.Detail)));
        }

        private static IEnumerable<EntityRef> ZoneBars(RebarXRead read, string mark, PageSelection cell, out Bounds? range)
        {
            range = null;
            if (cell == null || !read.Snapshot.Tables.TryGetValue(cell.TableId, out var table)) return null;
            for (int index = 0; index < table.Rows.Count; index++)
            {
                var row = table.Rows[index];
                if (row.SheetRow != cell.SheetRow || row.Key != cell.Key) continue;
                if (!read.TryZone(cell.TableId, index, out var type, out var zone) || !PileMarks.Comparer.Equals(type.Mark, mark)) break;
                double from = Math.Max(0, zone.From), to = Math.Min(type.Row.CageLength, zone.To);
                double half = type.Row.Diameter / 2000;
                if (from < to) range = new Bounds(-half, -to / 1000, half, -from / 1000);
                return RebarXRead.ZoneMarks(type, zone).Select(bar => new EntityRef(PileEntities.Bar, bar));
            }
            return null;
        }

        private static PagePlace ZonePlace(RebarXSheets sheets, Action<string> choose, EntityRef entity)
        {
            if (entity.Kind != PileEntities.Bar) return null;
            var row = sheets.Read.FirstZoneOf(entity.Key, out string mark, out string table);
            if (string.IsNullOrWhiteSpace(row?.Key) || !sheets.Drawings.Types.Any(t => PileMarks.Comparer.Equals(t.Mark, mark))) return null;
            if (sheets.Read.RowsOf(sheets.Read.Snapshot.Tables[table], row.Key).Skip(1).Any()) return null;
            // The choice may have changed since the window drew this bar.
            choose(mark);
            return PagePlace.Of(RebarXPages.CagePage, TableEntities.Row(table, row.Key));
        }

        private IReadOnlyList<PileRow> _rows;
        private SitePlan _plan;
        internal EntityRef Selected { get; set; }

        // Compare the four inputs in table order. Nullable.Equals also treats two unreadable numbers (NaN) as equal.
        private static (string, string, double?, double?) Fields(PileRow row) => (row.Mark, row.Type, row.X, row.Y);

        internal DrawingPart Plan(PileInput input, string version, List<BodyNote> notes)
        {
            IReadOnlyList<PileRow> rows = input.Project.Piles;
            if (_plan == null || (_rows != rows && !_rows.Select(Fields).SequenceEqual(rows.Select(Fields))))
                _plan = SitePlan.Draw(input, version);
            _rows = rows;

            const string title = "Plan";
            notes.AddRange(_plan.LeftOut.GroupBy(p => p.Reason).OrderBy(g => g.Key).Select(group =>
            {
                // A pile with no name has no key to go to, so the link goes to the first that has one.
                EntityRef first = group.Select(p => p.Entity).FirstOrDefault(e => !e.IsEmpty);
                return new BodyNote(SitePlan.Note(group, input), first.IsEmpty ? null : new Func<PagePlace>(() => PilePlace(first)));
            }));
            return _plan.Scene.Layers.Count == 0
                ? new DrawingPart(title, _plan.EmptyText, "plan", title)
                : new DrawingPart(title, _plan.Scene, 320, RebarXPrint.Palette, SitePlan.Hidden, group: "plan", groupTitle: title);
        }

        private static PagePlace PilePlace(EntityRef entity) => entity.IsEmpty ? null : PagePlace.Of(RebarXPages.PilesPage, entity);
    }
}

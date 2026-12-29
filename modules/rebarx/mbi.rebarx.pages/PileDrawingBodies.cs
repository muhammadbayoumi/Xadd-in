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
            new DrawingPart(ElevationCaption(type.Mark), type.Elevation, ElevationHeightDip, RebarXPrint.Palette, layout: ElevationScene.WindowLayout);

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

        internal static DrawingBody Working(RebarXSheets sheets, string mark, Action<string> choose,
                                            Func<string, PagePlace> issues, string whyNone, PageSelection cage, bool onCage) =>
            Drawing(sheets, mark, choose, issues, whyNone, cage, onCage, null, null, null, false);

        internal DrawingBody Sheets(RebarXSheets sheets, string mark, string view, Action<string> choose,
                                    Action<string> show, string whyNone = null, PageSelection cage = null, bool onCage = false,
                                    bool canExport = true) =>
            Drawing(sheets, mark, choose, null, whyNone, cage, onCage, this, view, show, canExport);

        private static DrawingBody Drawing(RebarXSheets sheets, string mark, Action<string> choose,
            Func<string, PagePlace> issues, string whyNone, PageSelection cage, bool onCage, PileDrawingBodies page, string view, Action<string> show, bool canExport)
        {
            string first = page == null ? DrawingsView : RebarXSheets.SheetView;
            PileDrawings drawings = sheets?.Drawings;
            var notes = page == null && drawings != null
                ? drawings.LeftOut.Select(t => NotDrawn(t, issues)).ToList() : new List<BodyNote>();
            if (drawings == null || (drawings.Types.Count == 0 && drawings.LeftOut.Count == 0))
            {
                var empty = DrawingView.None(first, first, whyNone ?? "Nothing to draw yet.");
                return new DrawingBody(new[] { empty }, empty.Id, notes: notes);
            }

            var marks = PileInput.Marks(sheets.Read.Reads[RebarXTables.PileTypes].Snapshot, PileTables.Type);
            var omitted = drawings.LeftOut.ToDictionary(t => t.Mark, PileMarks.Comparer);
            var chosen = marks.FirstOrDefault(m => PileMarks.Comparer.Equals(m, mark)) ?? sheets.FirstDrawn ?? marks.First();
            var items = marks.Select(m => new ChoiceRowItem(m, omitted.TryGetValue(m, out var left) ? "Not drawn (" + left.Why + ")" : null));
            var choice = new RowChoice(PickerName, items, chosen, choose);
            if (omitted.TryGetValue(chosen, out var missing))
            {
                string reason = page == null ? NotDrawnText(missing) : PageReason(missing);
                if (page != null)
                {
                    notes.Add(new BodyNote(reason, () => PagePlace.Of(RebarXPages.PileTypesPage, TableEntities.Row(PileTables.Types, chosen))));
                    AddWarnings(sheets, chosen, notes, false);
                }
                var empty = DrawingView.None(first, first, reason);
                return new DrawingBody(new[] { empty }, empty.Id, choice: choice, notes: notes);
            }

            var type = drawings.Types.First(t => PileMarks.Comparer.Equals(t.Mark, chosen));
            List<DrawingView> views;
            if (page == null)
            {
                if (sheets.WaitsForItsCage(type.Mark)) notes.Add(new BodyNote(RebarXResults.NoCageYet));
                var parts = new List<DrawingPart> { Elevation(type) };
                parts.AddRange(type.Sections.Select(s => new DrawingPart(SectionCaption(s, type.Mark), s.Scene, SectionHeightDip, RebarXPrint.Palette)));
                views = new List<DrawingView> { DrawingView.Of(first, first, parts) };
            }
            else
            {
                views = page.Views(sheets, type.Mark);
                AddWarnings(sheets, type.Mark, notes, canExport && views.All(v => v.Sheet != null));
            }
            if (!views.Any(v => v.Id == view)) view = first;
            var bars = ZoneBars(sheets.Read, type.Mark, cage, out var range);
            return new DrawingBody(views, view, views.Count == 1 ? null : show, choice, notes, bars,
                onCage ? new Func<EntityRef, PagePlace>(entity => ZonePlace(sheets, choose, entity)) : null, page == null ? range : null);
        }

        private List<DrawingView> Views(RebarXSheets sheets, string mark)
        {
            if (_source != sheets)
            {
                _source = sheets;
                _views.Clear();
            }
            if (_views.TryGetValue(mark, out var views)) return views;
            views = new List<DrawingView>();
            void Add(string id, string title, Sheet sheet, string reason) =>
                views.Add(sheet == null ? DrawingView.None(id, title, reason) : DrawingView.Of(id, title, sheet));

            Add(RebarXSheets.SheetView, RebarXSheets.SheetView, sheets.SheetOf(mark, out string why), why);
            if (sheets.NeedsSectionsSheet(mark))
                Add(RebarXSheets.SectionsSheetView, RebarXSheets.SectionsSheetView, sheets.SectionsSheetOf(mark, out why), why);
            string schedule = sheets.ScheduleSheetView(mark);
            if (schedule != null) Add("Schedule", schedule, sheets.ScheduleSheetOf(mark, out why), why);
            string lists = sheets.ListsSheetView(mark);
            if (lists != null) Add("Lists", lists, sheets.ListsSheetOf(mark, out why), why);
            return _views[mark] = views;
        }

        private static void AddWarnings(RebarXSheets sheets, string mark, List<BodyNote> notes, bool canExport)
        {
            var project = ProjectWarnings.Of(sheets.Read, sheets.Drawings.LeftOut, null,
                sheets.ScaleWarnings, sheets.DetailsWarnings, sheets.ListWarnings);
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

        internal DrawingBody Plan(PileInput input, string version)
        {
            IReadOnlyList<PileRow> rows = input.Project.Piles;
            if (_plan == null || !_rows.Select(Fields).SequenceEqual(rows.Select(Fields)))
            {
                _plan = SitePlan.Draw(input, version);
                _rows = rows;
            }

            const string title = RebarXTabs.PlanTitle;
            DrawingView view = _plan.Scene.Layers.Count == 0
                ? DrawingView.None(title, title, _plan.EmptyText)
                : DrawingView.Of(title, title, new[] { new DrawingPart(title, _plan.Scene, 0, RebarXPrint.Palette, SitePlan.Hidden) });
            var notes = _plan.LeftOut.GroupBy(p => p.Reason).OrderBy(g => g.Key).Select(group =>
            {
                // A pile with no name has no key to go to, so the link goes to the first that has one.
                EntityRef first = group.Select(p => p.Entity).FirstOrDefault(e => !e.IsEmpty);
                return new BodyNote(SitePlan.Note(group, input), first.IsEmpty ? null : new Func<PagePlace>(() => PilePlace(first)));
            });
            return new DrawingBody(new[] { view }, view.Id, notes: notes, marked: new[] { Selected }, picked: PilePlace);
        }

        private static PagePlace PilePlace(EntityRef entity) => entity.IsEmpty ? null : PagePlace.Of(RebarXPages.PilesPage, entity);
    }
}

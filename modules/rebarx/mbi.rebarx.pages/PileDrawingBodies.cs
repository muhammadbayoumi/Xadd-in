using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.window;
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
        private const string ScheduleId = "Schedule";
        internal const int ElevationHeightDip = 480;
        internal const int SectionHeightDip = 240;
        internal const string PickerName = "Pile type";
        internal const string DrawingsView = "Elevation and sections";

        internal static string ElevationCaption(string mark) => "Elevation, " + mark;

        internal static DrawingPart Elevation(PileTypeDrawing type) =>
            new DrawingPart(ElevationCaption(type.Mark), type.Elevation, ElevationHeightDip, layout: ElevationScene.WindowLayout);

        internal static string SectionCaption(PileSectionDrawing section, string mark) =>
            "Section " + section.Cut.Letter + ", " + mark + (section.Cut.AtLap ? ", at lap" : "");

        internal static string NotDrawnText(PileLeftOut type) => "Not drawn: " + type.Mark + " (" + type.Why + ")";

        internal static bool HasIssues(PileLeftOut type) => type.Reason != PileLeftOutReason.Proportion;

        internal static BodyNote NotDrawn(PileLeftOut type, Func<string, PagePlace> issues) =>
            new BodyNote(NotDrawnText(type), HasIssues(type) && issues != null ? new Func<PagePlace>(() => issues(type.Mark)) : null);

        internal static DrawingBody Drawing(RebarXSheets sheets, string mark, string view, Action<string> choose,
                                            Action<string> show, Func<string, PagePlace> issues, string whyNone, PageSelection cage, bool onCage)
        {
            PileDrawings drawings = sheets?.Drawings;
            var notes = drawings?.LeftOut.Select(t => NotDrawn(t, issues)).ToList();
            if (drawings == null || (drawings.Types.Count == 0 && drawings.LeftOut.Count == 0))
            {
                var empty = DrawingView.None(DrawingsView, DrawingsView, whyNone ?? "Nothing to draw yet.");
                return new DrawingBody(new[] { empty }, empty.Id, notes: notes);
            }

            var marks = PileInput.Marks(sheets.Read.Reads[RebarXTables.PileTypes].Snapshot, PileTables.Type);
            var omitted = drawings.LeftOut.ToDictionary(t => t.Mark, PileMarks.Comparer);
            var chosen = marks.FirstOrDefault(m => PileMarks.Comparer.Equals(m, mark)) ?? sheets.FirstDrawn ?? marks.First();
            var items = marks.Select(m => new ChoiceRowItem(m, omitted.TryGetValue(m, out var left) ? "Not drawn (" + left.Why + ")" : null));
            var choice = new RowChoice(PickerName, items, chosen, choose);
            if (omitted.TryGetValue(chosen, out var missing))
            {
                var empty = DrawingView.None(DrawingsView, DrawingsView, NotDrawnText(missing));
                return new DrawingBody(new[] { empty }, empty.Id, choice: choice, notes: notes);
            }

            var type = drawings.Types.First(t => PileMarks.Comparer.Equals(t.Mark, chosen));
            if (sheets.WaitsForItsCage(type.Mark)) notes.Add(new BodyNote(RebarXResults.NoCageYet));

            const string listsId = "Lists";
            var ids = new List<string> { DrawingsView, RebarXSheets.SheetView };
            if (sheets.NeedsSectionsSheet(type.Mark)) ids.Add(RebarXSheets.SectionsSheetView);
            string schedule = sheets.ScheduleSheetView(type.Mark);
            if (schedule != null) ids.Add(ScheduleId);
            string lists = sheets.ListsSheetView(type.Mark);
            if (lists != null)
            {
                ids.Add(listsId);
                if (view == lists) view = listsId;
            }
            if (!ids.Contains(view))
                view = view == RebarXSheets.SectionsSheetView || view == ScheduleId || view == listsId ? RebarXSheets.SheetView : DrawingsView;
            return new DrawingBody(ids.Select(id =>
            {
                string title = id == listsId ? lists : id == ScheduleId ? schedule : id;
                return id == view ? Make(sheets, type, id, title) : DrawingView.NotMade(id, title);
            }), view, show, choice, notes, ZoneBars(sheets.Read, type.Mark, cage),
                onCage ? new Func<EntityRef, PagePlace>(entity => ZonePlace(sheets, choose, entity)) : null);
        }

        private static IEnumerable<EntityRef> ZoneBars(RebarXRead read, string mark, PageSelection cell)
        {
            if (cell == null || !read.Snapshot.Tables.TryGetValue(cell.TableId, out var table)) return null;
            for (int index = 0; index < table.Rows.Count; index++)
            {
                var row = table.Rows[index];
                if (row.SheetRow != cell.SheetRow || row.Key != cell.Key) continue;
                if (!read.TryZone(cell.TableId, index, out var type, out var zone) || !PileMarks.Comparer.Equals(type.Mark, mark)) break;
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

        private static DrawingView Make(RebarXSheets sheets, PileTypeDrawing type, string id, string title)
        {
            if (title == DrawingsView)
            {
                var parts = new List<DrawingPart> { Elevation(type) };
                parts.AddRange(type.Sections.Select(s => new DrawingPart(SectionCaption(s, type.Mark), s.Scene, SectionHeightDip)));
                return DrawingView.Of(title, title, parts);
            }

            string why;
            Sheet sheet = title == RebarXSheets.SheetView ? sheets.SheetOf(type.Mark, out why)
                : id == ScheduleId ? sheets.ScheduleSheetOf(type.Mark, out why)
                : title == RebarXSheets.SectionsSheetView ? sheets.SectionsSheetOf(type.Mark, out why)
                : sheets.ListsSheetOf(type.Mark, out why);
            return sheet == null ? DrawingView.None(id, title, why) : DrawingView.Of(id, title, sheet);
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
                : DrawingView.Of(title, title, new[] { new DrawingPart(title, _plan.Scene, 0, SitePlan.Hidden) });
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

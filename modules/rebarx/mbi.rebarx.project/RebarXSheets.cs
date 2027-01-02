using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.drawing;
using mbi.platform.modules;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// What one read of the tables gives RebarX's drawings and sheets: the drawings of the pile types, which a window shows, and
    /// what each elevation sheet uses, the schedule and the Settings it was built with (PileSchedule.Preferences,
    /// #1839), the title block, the notes, the parties, the revisions, the references and the version. It makes a type's elevation sheet
    /// and its sections sheet of it (<see cref="SheetOf"/>, <see cref="SectionsSheetOf"/>), keeps the last of each for its mark
    /// with the reason where there is none, and lists the drawn types with a sheet missing (<see cref="NoSheets"/>, #1983). It
    /// holds too the names of the sheets and the words that say why a type has no sheet (#1748). The class has no window: the
    /// Drawing tab (<c>RebarXDrawingTab</c>) reads it, and the window that comes after it reads the same (#1982).
    /// </summary>
    internal sealed class RebarXSheets
    {
        internal string ElevationView(string mark) => View(Numbers[mark]?.First) ?? "elevation sheet";
        /// <summary>The elevation sheet as its view is titled: a type with no number has a title too.</summary>
        internal string ElevationTitle(string mark) => View(Numbers[mark]?.First) ?? "Elevation sheet";
        internal string SectionsView(string mark, int page = 0) => View(Numbers[mark]?.Sections + page);
        internal int SectionPages(string mark) => Numbers[mark] is RebarXListsSheet fit ? fit.Schedule - fit.First - 1 : 0;
        private static string View(int? number) => number.HasValue ? "Sheet " + number.Value.ToString(CultureInfo.InvariantCulture) : null;

        /// <summary>
        /// The one path from the tables read to the drawings and the sheets, for the Drawing tab and for each window after it:
        /// given what the core makes of the reads, the content's one read of them (<see cref="RebarXRead"/>: the found tables as
        /// one snapshot, read as Calculate reads them, and the core's schedule of its project), and <see cref="PileDrawings.Draw"/>
        /// of it. Null where no read was given, as when there is no hasher to build the snapshot with, or when any table was
        /// refused (<see cref="RebarXRead.Complete"/>: the sheet's blocks print tables Calculate never reads, #1598). Each
        /// scene's version is the snapshot's fingerprint, the inputs' fingerprint that <see cref="mbi.platform.drawing.Scene.Version"/>
        /// and <see cref="PileDrawings.Draw"/> define it as (#1196's correction from #1248's gate).
        /// <paramref name="log"/> takes the warnings of the sheets the class makes; where none is given they are not written.
        /// </summary>
        internal static RebarXSheets Of(RebarXRead read, IModuleLog log = null, SheetSize size = null)
        {
            if (read == null || !read.Complete) return null;
            return new RebarXSheets(read, PileDrawings.Draw(read.Schedule, read.Snapshot.Fingerprint), log, size ?? DefaultSize);
        }

        // Where the warnings of the sheets' making go; null leaves them unwritten.
        private readonly IModuleLog _log;
        private bool _fontFailureLogged;

        private Func<string, double> ProjectWidth()
        {
            var font = SheetFont.Read(out Exception error);
            if (font != null) return SheetFont.Width(font);
            if (!_fontFailureLogged)
            {
                _log?.Warning("RebarX could not read the font Segoe UI (" + error.GetType().Name + "). The project name prints on one line, and long notes are not wrapped.");
                _fontFailureLogged = true;
            }
            return null;
        }

        // The elevation sheet of the mark last asked of (SheetOf), and why the mark has none, kept until another mark is asked of.
        internal int Made { get; private set; }
        private string _sheetMark;
        private Sheet _sheet;
        // Why that mark has no elevation sheet (NoSheetText), or null where it has one.
        private string _noSheet;
        // Preview and export share the result of each numbered sections page, including refusals.
        private readonly Dictionary<int, (Sheet Sheet, string Reason)> _sections = new Dictionary<int, (Sheet, string)>();
        private string _scheduleMark;
        private Sheet _scheduleSheet;
        private string _noScheduleSheet;
        private string _listsMark;
        private Sheet _listsSheet;
        private string _noListsSheet;
        internal Dictionary<string, (int Number, string Detail)> ListWarnings { get; }
            = new Dictionary<string, (int, string)>(PileMarks.Comparer);

        // Why each drawn type with no sheet has none, once an export asked (NoSheets); null until then.
        private IReadOnlyDictionary<string, string> _noSheets;

        private RebarXSheets(RebarXRead read, PileDrawings drawings, IModuleLog log, SheetSize size)
        {
            PileInput input = read.Input;
            Size = size;
            Read = read;
            Schedule = read.Schedule;
            Drawings = drawings;
            _log = log;
            Notes = input.ProjectNotes;
            Parties = input.Parties;
            Revisions = input.Revisions;
            References = input.References;
            Version = read.Snapshot.Fingerprint;
            Name = input.SettingText(RebarXTables.ProjectName);
            // Parties supplies the legal owner. The client and drawing number prefix remain blank.
            Title = TitleOf(input);
        }

        internal static TitleBlock TitleOf(PileInput input) =>
            TitleOf(input.LegalOwnerName, input.SettingText);

        internal static TitleBlock TitleOf(string owner, Func<string, string> text) =>
            new TitleBlock(owner, text(RebarXTables.ProjectName), "", text(RebarXTables.DrawnBy),
                           text(RebarXTables.CheckedBy), text(RebarXTables.ApprovedBy), TitleBlock.DefaultStatus,
                           text(RebarXTables.DrawingNumberPrefix), null, text(RebarXTables.DocumentType),
                           text(RebarXTables.DrawingTitle), text(RebarXTables.Scale));

        // What the core made of the tables, which the warnings page is made of (#1839).
        internal static SheetSize DefaultSize => SheetSize.A1;
        internal SheetSize Size { get; }
        internal IEnumerable<int> LayoutPages => Enumerable.Range(1, Numbers.Layout.Count);
        internal string LayoutView(int number) => View(number);
        private readonly Dictionary<int, Sheet> _layout = new Dictionary<int, Sheet>();
        internal int LayoutNumber(Sheet sheet) => _layout.FirstOrDefault(pair => ReferenceEquals(pair.Value, sheet)).Key;
        internal Sheet LayoutSheet(int number)
        {
            if (!_layout.TryGetValue(number, out var page))
            {
                page = Numbers.Layout.Draw(number, Numbers.Total, column => Columns[number] = column,
                    WarnOfColumn(null, number));
                _layout.Add(number, page);
            }
            return page;
        }

        internal ProjectSheets Numbers => Read.Numbers(Size);
        internal RebarXRead Read { get; }
        internal PileSchedule Schedule { get; }
        internal PileDrawings Drawings { get; }
        internal IReadOnlyList<string> Notes { get; }
        internal IReadOnlyList<Party> Parties { get; }
        internal IReadOnlyList<Revision> Revisions { get; }
        internal IReadOnlyList<Reference> References { get; }
        internal string Version { get; }
        internal string Name { get; }
        internal TitleBlock Title { get; }

        // Recorded by Compose for this read only, once per mark even after repeated previews.
        internal Dictionary<string, (string Title, string Detail)> ZoneWarnings { get; } = new Dictionary<string, (string Title, string Detail)>(PileMarks.Comparer);
        internal Dictionary<string, string> ScaleWarnings { get; } = new Dictionary<string, string>(PileMarks.Comparer);
        internal Dictionary<string, string> DetailsWarnings { get; } = new Dictionary<string, string>(PileMarks.Comparer);
        internal Dictionary<int, string> ColumnWarnings { get; } = new Dictionary<int, string>();

        internal Dictionary<int, SheetColumnLayout> Columns { get; } = new Dictionary<int, SheetColumnLayout>();

        private Action<IReadOnlyList<string>> WarnOfColumn(PileTypeSchedule type, int number)
        {
            return names =>
            {
                if (ColumnWarnings.ContainsKey(number)) return;
                string warning = "The boxes need more height than the " + Size.Name + " column has. RebarX left out "
                    + string.Join(", ", names) + " on Sheet " + number.ToString(CultureInfo.InvariantCulture) + ".";
                ColumnWarnings.Add(number, warning);
                _log?.Warning((type == null ? "Pile layout" : Location(type)) + ". " + warning);
            };
        }

        // The type to show first, the Drawing tab's choice: the first PileDrawings.Draw draws, by its own rule, that has a cage,
        // or else the first.
        internal string FirstDrawn => (Drawings.Types.FirstOrDefault(t => !WaitsForItsCage(t.Mark)) ?? Drawings.Types.FirstOrDefault())?.Mark;

        /// <summary>Whether a type has no zone in any table yet (#1886).</summary>
        internal bool WaitsForItsCage(string mark) => Schedule.Types.FirstOrDefault(t => PileMarks.Comparer.Equals(t.Mark, mark))?.Zones.Count == 0;

        // Whether the type of the mark has a sections sheet (RebarXSheet3.Needed): false for a null mark, and for a mark the
        // schedule does not have.
        internal bool NeedsSectionsSheet(string mark)
        {
            if (mark == null) return false;
            PileTypeSchedule type = Schedule.Types.FirstOrDefault(t => PileMarks.Comparer.Equals(t.Mark, mark));
            return type != null && Fit(type) != null && RebarXSheet3.Needed(Size, type);
        }

        // The type's elevation sheet, or null with the reason where the sheet does not compose (the type has no cage yet, or
        // RebarXSheet2.Of refuses it); null with no reason for a mark the schedule does not have. Kept for the mark it was
        // made of. For a mark in Drawings.LeftOut, return its drawing refusal (Why).
        internal Sheet SheetOf(string mark, out string noSheet)
        {
            noSheet = null;
            if (mark == null) return null;
            if (_sheetMark == mark)
            {
                noSheet = _noSheet;
                return _sheet;
            }
            _sheetMark = mark;
            _sheet = null;
            _noSheet = null;
            PileTypeSchedule type = Schedule.Types.FirstOrDefault(t => PileMarks.Comparer.Equals(t.Mark, mark));
            if (type == null) return null;
            _sheet = Compose(type, out _noSheet);
            noSheet = _noSheet;
            return _sheet;
        }

        // Only the table and one-based row go to the log. Export warnings can include names and dimensions.
        private static string Location(PileTypeSchedule type) =>
            "Pile types, row " + (type.Row.Row + 1).ToString(CultureInfo.InvariantCulture);

        // The same place by the type's mark, for the lines of the Drawing tab.
        internal string LocationOf(string mark)
        {
            PileTypeSchedule type = Schedule.Types.FirstOrDefault(t => PileMarks.Comparer.Equals(t.Mark, mark));
            return type == null ? "a pile type" : Location(type);
        }

        /// <summary>What the user is told where the elevation sheet has no room for its levels the way Settings asks (#1739).</summary>
        private const string LevelsWarning = " shows each level from highest to lowest, not the way Settings asks under Levels where cut-offs differ. "
                                              + "The sheet has no room for that way with this pile diameter and cage length.";

        private string MissingFit(PileTypeSchedule type)
        {
            var refused = Drawings.LeftOut.FirstOrDefault(t => PileMarks.Comparer.Equals(t.Mark, type.Mark));
            if (refused != null) return refused.Why;
            var error = Numbers.Failure(type.Mark);
            if (error == null) return NoCageText(type.Mark, ElevationView(type.Mark));
            _log?.Warning("RebarX has no elevation sheet for " + Location(type) + " (" + error.GetType().Name + ").");
            return NoSheetText(Size, type.Mark, ElevationView(type.Mark), type, error);
        }

        // A type's elevation sheet, or null with the reason where it does not compose.
        private Sheet Compose(PileTypeSchedule type, out string noSheet)
        {
            noSheet = null;
            if (Fit(type) == null)
            {
                noSheet = MissingFit(type);
                return null;
            }
            try
            {
                Made++;
                (string Title, string Detail)? zoneWarning = null;
                Sheet Of(PileTypeSchedule written)
                {
                    var fit = Fit(written);
                    return RebarXSheet2.Of(Size, written, Title, fit.Notes, Parties, Revisions, fit.References,
                                           Schedule.KeyPlan(type), Numbers.Total, Version, WarnOfColumn(type, fit.First), ProjectWidth(), fit.First, column => Columns[fit.First] = column, warning => zoneWarning = warning);
                }
                Sheet sheet;
                string levels = null;
                try
                {
                    sheet = Of(type);
                }
                catch (InvalidOperationException ex) when (RebarXSheet2.IsNoFit(ex) && (ElevationScene.Way(type) ?? VaryingLevels.HighestToLowest) != VaryingLevels.HighestToLowest)
                {
                    // Findings never stop the drawing (#1839): the levels go the default way, and the user is told why (#1739).
                    sheet = Of(type.WithLevels(VaryingLevels.HighestToLowest));
                    levels = ElevationView(type.Mark) + LevelsWarning;
                }
                if (!RebarXSheet3.Needed(Size, type)) WarnOfDetails(type);
                string smaller = RebarXSheet2.ScaleWarning(type, sheet, Fit(type).First);
                if (zoneWarning != null)
                {
                    ZoneWarnings[type.Mark] = zoneWarning.Value;
                    _log?.Warning(Location(type) + ". " + zoneWarning.Value.Detail);
                }
                if (levels != null) smaller = smaller == null ? levels : levels + " " + smaller;
                if (smaller != null)
                {
                    ScaleWarnings[type.Mark] = smaller;
                    _log?.Warning(Location(type) + ", Diameter. " + smaller);
                }
                return sheet;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException)
            {
                // The type alone: a message may hold a cell's text.
                _log?.Warning("RebarX has no sheet " + Fit(type).First + " for " + Location(type) + " (" + ex.GetType().Name + ").");
                noSheet = NoSheetText(Size, type.Mark, ElevationView(type.Mark), type, ex);
                return null;
            }
        }

        // Continuation pages share the same detail warning and the same log entry.
        private readonly HashSet<string> _checkedDetails = new HashSet<string>(PileMarks.Comparer);

        private void WarnOfDetails(PileTypeSchedule type)
        {
            if (!_checkedDetails.Add(type.Mark)) return;
            string warning = RebarXSheet2.DetailsWarning(Size, type, Fit(type).First);
            if (warning == null) return;
            DetailsWarnings[type.Mark] = warning;
            _log?.Warning("Sheet " + RebarXSheet3.FirstSection(Size, type, Fit(type).First).ToString(CultureInfo.InvariantCulture)
                + " for " + Location(type) + " omits details.");
        }

        // Why each type that is drawn has no sheet, by its mark, for the warnings page (#1858; the coordinator's ruling on
        // case 13, #1839). Every type's sheets are composed to know it, once for the read the class is made of.
        internal IReadOnlyDictionary<string, string> NoSheets()
        {
            if (_noSheets != null) return _noSheets;
            var none = new Dictionary<string, string>(PileMarks.Comparer);
            foreach (PileTypeSchedule type in Schedule.Types)
            {
                if (none.ContainsKey(type.Mark) || Drawings.LeftOut.Any(l => PileMarks.Comparer.Equals(l.Mark, type.Mark))) continue;
                // Reuse both successful previews and refusals. Check other types without evicting the previews.
                string why = _noSheet;
                if (!PileMarks.Comparer.Equals(_sheetMark, type.Mark)) Compose(type, out why);
                if (why == null)
                {
                    int pages = RebarXSheet3.Count(Size, type);
                    for (int page = 0; page < pages; page++)
                    {
                        SectionsSheetOf(type.Mark, out string reason, page);
                        if (why == null) why = reason;
                    }
                }
                if (why == null)
                {
                    why = _noScheduleSheet;
                    if (!PileMarks.Comparer.Equals(_scheduleMark, type.Mark)) ComposeSchedule(type, out why);
                }
                if (why == null && NeedsListsSheet(type.Mark))
                {
                    why = _noListsSheet;
                    if (!PileMarks.Comparer.Equals(_listsMark, type.Mark)) ComposeLists(type, out why);
                }
                if (why != null) none.Add(type.Mark, why);
            }
            return _noSheets = none;
        }

        internal Sheet SectionsSheetOf(string mark, out string noSheet, int page = 0)
        {
            noSheet = null;
            if (mark == null) return null;
            var type = Schedule.Types.FirstOrDefault(t => PileMarks.Comparer.Equals(t.Mark, mark));
            if (type == null || !RebarXSheet3.Needed(Size, type)) return null;
            var fit = Fit(type);
            if (fit == null)
            {
                noSheet = MissingFit(type);
                return null;
            }
            int number = fit.Sections + page;
            if (page < 0 || page >= RebarXSheet3.Count(Size, type)) throw new ArgumentOutOfRangeException(nameof(page));
            if (!_sections.TryGetValue(number, out var result))
            {
                var sheet = ComposeSections(type, out string reason, page);
                _sections.Add(number, result = (sheet, reason));
            }
            noSheet = result.Reason;
            return result.Sheet;
        }

        // A type's sections sheet, or null with the reason where it does not compose.
        private Sheet ComposeSections(PileTypeSchedule type, out string noSheet, int page)
        {
            var fit = Fit(type);
            noSheet = null;
            try
            {
                Made++;
                Sheet sheet = RebarXSheet3.Of(Size, type, Title, fit.Notes, Parties, Revisions, fit.References,
                                              Schedule.KeyPlan(type), Numbers.Total, Version, WarnOfColumn(type, fit.Sections + page), ProjectWidth(), fit.First, page, column => Columns[fit.Sections + page] = column);
                if (fit.Sections + page >= RebarXSheet3.FirstSection(Size, type, fit.First)) WarnOfDetails(type);
                return sheet;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException)
            {
                // The type alone: a message may hold a cell's text.
                _log?.Warning("RebarX has no sheet " + (fit.Sections + page) + " for " + Location(type) + " (" + ex.GetType().Name + ").");
                noSheet = NoSheetText(Size, type.Mark, SectionsView(type.Mark, page), type, ex);
                return null;
            }
        }

        /// <summary>
        /// Why a type has no sheet, in words for the user (#1748; #296 may reword them): the view of the sheet says it in the
        /// drawing's place, and the export gives it as the reason it is off. It names a cause only where the refusal is one of
        /// that kind. The refusal's own message stays out: it names boxes of the sheet, and may hold a cell's text.
        /// </summary>
        /// <param name="mark">The type's mark.</param>
        /// <param name="sheet">The sheet as its view names it: its project sheet number.</param>
        /// <param name="type">The type's schedule.</param>
        /// <param name="refusal">What the sheet's making threw.</param>
        /// <param name="size">The project drawing paper.</param>
        internal static string NoSheetText(SheetSize size, string mark, string sheet, PileTypeSchedule type, Exception refusal)
        {
            bool noFit = RebarXSheet2.IsNoFit(refusal), proportion = !Scene.TakesExaggeration(RebarXSheet2.ElevationExaggeration(size, type));
            // A cage shorter than the pile is wide is named, with the unit it was likely typed without (#1839).
            string why = (noFit || proportion) && PileScenes.ShortCage(type) != null ? PileScenes.ShortCage(type)
                : RebarXSheet2.IsDetailsTooWide(refusal) ? "the ring and spiral details of a " + type.Row.Diameter.ToString("#,0.###", CultureInfo.InvariantCulture) + " mm pile don't fit on the sheet"
                : noFit && refusal.Data[nameof(NarrowSections)] is string space ? space
                : noFit ? "its drawings don't fit on the sheet"
                : proportion ? "its Cage length is too long or too short to draw on the sheet"
                : "RebarX couldn't draw it";
            return mark + " has no " + sheet + ": " + why + ".";
        }

        /// <summary>
        /// Why a type with no zone in any table has no sheet: its outline is drawn, and a sheet of it would show no bar (#1886).
        /// </summary>
        internal static string NoCageText(string mark, string sheet) => mark + " has no " + sheet + ": its cage isn't entered yet. Type its zones in Cage first.";

        private RebarXListsSheet Fit(PileTypeSchedule type) => Numbers[type.Mark];

        private PileTypeSchedule DrawnWithCage(string mark)
        {
            if (mark == null || !Drawings.Types.Any(t => PileMarks.Comparer.Equals(t.Mark, mark))) return null;
            var type = Schedule.Types.First(t => PileMarks.Comparer.Equals(t.Mark, mark));
            return type.Zones.Count == 0 ? null : type;
        }

        internal string ScheduleSheetView(string mark)
        {
            var type = DrawnWithCage(mark);
            return type == null ? null : View(Fit(type)?.Schedule);
        }

        internal Sheet ScheduleSheetOf(string mark, out string why)
        {
            why = null;
            var type = DrawnWithCage(mark);
            if (type == null) return null;
            if (_scheduleMark != type.Mark)
            {
                _scheduleMark = type.Mark;
                _scheduleSheet = null;
                if (Fit(type) == null) _noScheduleSheet = MissingFit(type);
                else _scheduleSheet = ComposeSchedule(type, out _noScheduleSheet);
            }
            why = _noScheduleSheet;
            return _scheduleSheet;
        }

        private Sheet ComposeSchedule(PileTypeSchedule type, out string why)
        {
            why = null;
            try
            {
                var fit = Fit(type);
                Made++;
                return RebarXScheduleSheet.Of(Size, type, Title, fit.Notes, Parties, Revisions, fit.References,
                                              Schedule.KeyPlan(type), Numbers.Total, Version, WarnOfColumn(type, fit.Schedule), ProjectWidth(), fit.First, column => Columns[fit.Schedule] = column);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException)
            {
                string view = ScheduleSheetView(type.Mark);
                _log?.Warning("RebarX has no " + view + " for " + Location(type) + " (" + ex.GetType().Name + ").");
                why = NoSheetText(Size, type.Mark, view, type, ex);
                return null;
            }
        }

        internal bool NeedsListsSheet(string mark) => ListsSheetView(mark) != null;

        internal string ListsSheetView(string mark)
        {
            var type = DrawnWithCage(mark);
            if (type == null) return null;
            var fit = Fit(type);
            return fit == null || (fit.DocumentsLeft == 0 && fit.ProjectNotesLeft == 0) ? null : View(fit.Sheets);
        }

        internal Sheet ListsSheetOf(string mark, out string why)
        {
            why = null;
            if (!NeedsListsSheet(mark)) return null;
            if (_listsMark != mark)
            {
                _listsMark = mark;
                _listsSheet = ComposeLists(Schedule.Types.First(t => PileMarks.Comparer.Equals(t.Mark, mark)), out _noListsSheet);
            }
            why = _noListsSheet;
            return _listsSheet;
        }

        private Sheet ComposeLists(PileTypeSchedule type, out string why)
        {
            why = null;
            var fit = Fit(type);
            try
            {
                Made++;
                var extra = RebarXListsSheet.Of(Size, fit, Title, Parties, Version, WarnOfColumn(type, fit.Sheets), ProjectWidth(), Numbers.Total, column => Columns[fit.Sheets] = column);
                ListWarnings[type.Mark] = (fit.Sheets, results.ProjectWarnings.ListDetail(
                    fit.DocumentsLeft, References.Count, fit.ProjectNotesLeft, Notes.Count, fit.Sheets, extra.Unprinted, extra.UnprintedNotes));
                return extra.Sheet;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException)
            {
                string view = ListsSheetView(type.Mark);
                _log?.Warning("RebarX has no " + view + " for " + Location(type) + " (" + ex.GetType().Name + ").");
                why = NoSheetText(Size, type.Mark, view, type, ex);
                return null;
            }
        }
    }
}

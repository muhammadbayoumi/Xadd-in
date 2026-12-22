using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using mbi.window.core;
using Label = System.Windows.Forms.Label;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// MOCK ONLY (#1379 stage 4; branch claude/1379-drawing-pane-mock, which never merges): the Drawing pane in O1 A's
    /// layout (#1167 -7888806639; the coordinator's ruling, #1379 -7944715267).
    /// <list type="bullet">
    /// <item>No picker: the type follows the current row of the page in front (P2, #1432; map rows 4 to 4e).</item>
    /// <item>The view switch and Export are left out of O1 A's pages (the ruling -7944715267 item 1): #1415's PR moves them to
    /// Output › Drawing. <see cref="MockInterim"/> draws the build before #1415, which keeps both.</item>
    /// <item>The elevation takes the body's height less the sections' first row, down to a floor (row 9; measurement 9).</item>
    /// <item>The sections sit in square cells, three to a row from 280 to 320 DIP and more where the pane is wider (Expand),
    /// each with a native Label caption under it (rows 10, 10a, 11).</item>
    /// <item>The types left out come after them (row 6); the chosen type left out shows its words in their place (row 5).</item>
    /// <item>D2's heading names the type shown (P1, #1431; row 2).</item>
    /// </list>
    /// </summary>
    internal sealed partial class RebarXDrawingTab
    {
        /// <summary>MOCK: O1 A's layout; false draws today's, #1315's placement.</summary>
        internal static bool MockO1A = true;

        /// <summary>MOCK: the build between #1379's PR and #1415's: O1 A's body under today's view switch, with Export on the
        /// input pages writing the type shown (stage 5, C1, C2, D1).</summary>
        internal static bool MockInterim;

        /// <summary>
        /// MOCK (row 10a, stage 5, A-S2 and B-M3): "wide" lays the sections one to a row at the narrow pane, each as wide as
        /// the body and as high as today's (SectionHeightDip, 240), so their bars show at today's size, and more to a row only
        /// where each still gets the narrow pane's width; "three" is O1 A's picture, three or more to a row.
        /// </summary>
        internal static string MockCells = "wide";

        /// <summary>MOCK: what a row with no drawn mark does (row 4d): "keep" the type shown, the study's, or "blank" the pane.</summary>
        internal static string MockNoMark = "keep";

        /// <summary>MOCK (round 2, F-S1/N1): Export's reason where O1 A shows no type, in adversary 4's words.</summary>
        internal const string MockNoExportWords = "The Drawing pane draws no pile type to export";

        // The row the page in front last sent, as it came (round 2, M-E1); null before any.
        private string MockRow => _rowSet ? _row : null;

        /// <summary>
        /// MOCK: the floor of the elevation's height, DIP (row 9). Measurement 9 (the gallery's ink sweep, 2026-12-22) found
        /// 364, the least height above the last at which two of P1's labels' glyphs overlap at 144 DPI; stage 5 (D-S4)
        /// measured more shapes at 144 and 192 DPI, the most needed being 402 (a 600 mm × 30 m pile at 192 DPI, «1.50» over
        /// «A»). The floor is that, and one step of the sweep (2 DIP) for its resolution: the session's own margin. A 600 mm
        /// × 40 m pile's «A» over «0.00» overlaps at every height, which no floor fixes (filed for #1328).
        /// </summary>
        internal static int MockFloorDip = 404;

        // Row 8: the body's padding and the gap between its parts, Studio's preview pane (p-4) and card grid (gap-4), held by
        // the platform's side pane (stage 5, A-S3).
        private const int PadDip = PaneSpacing.PaddingDip, GapDip = PaneSpacing.GapDip;
        // Row 10a: the least cell, the cell three take at the pane's least width, (280 - 2 x 16 - 2 x 16) / 3 ("three"); with
        // "wide", the body's width inside its padding at the window's least size, 230 DIP (A-S2's 66-DIP cells: 3 x 66 + 2 x 16).
        private const int LeastCellDip = 72;
        // A caption's distance under its section (stage 5, A-S5): the card's p-4 between its picture and its words
        // (OverviewLearnMore.tsx@86c813ec:121-140), as the wide cells leave room for it.
        private const int CaptionGapDip = PaneSpacing.PaddingDip;

        /// <summary>
        /// D2's heading before the type's mark (row 2; stage 5, A-S7): the noun the pages and the log give a type («pile type
        /// P1», RebarXDrawingTab.Make's warning), as the heading holds at 0, 1 and many and names no drawing over a type left
        /// out. With no type shown there is none, and D2 shows the tab's own name, «Drawing».
        /// </summary>
        internal const string HeadingWords = "Pile type ";

        private Panel _sectionsRow;
        private readonly List<Label> _captions = new List<Label>();
        private bool _laying;
        private bool _bodyHooked;
        // The mark the page in front chose, or null before any; and whether a row with no drawn mark is current while
        // MockNoMark is "blank".
        private string _followed;
        private bool _followedBlank;
        // With "blank": the mark the current row holds that no type has, or null where it holds none (stage 5, A-S7).
        private string _followedRaw;
        // The words the body shows in place of drawings, or null while it draws a type.
        private string _words;

        /// <summary>MOCK (P1): D2's heading, «Elevation and sections · P1», or «Elevation and sections» with no type shown.</summary>
        internal string Heading { get; private set; }

        /// <summary>MOCK (P1): called when <see cref="Heading"/> changes; the content sets its tab's heading and redraws.</summary>
        internal Action HeadingChanged { get; set; }

        /// <summary>MOCK: the section captions last drawn, for the gallery's log (measurement 10a).</summary>
        internal IReadOnlyList<Label> MockCaptions => _captions;

        /// <summary>
        /// MOCK (#1379 stage 5, C-M3): where nothing can be drawn, the words Cage's row says (RebarXContent.NothingDrawn): the
        /// table that could not be read, and why, as its page says it; null leaves the canvas's own words.
        /// </summary>
        internal Func<string> MockNothingDrawn { get; set; }

        /// <summary>
        /// MOCK (P2): the page in front made a row current: its type's mark, or null for the «*» row or a blank Type; with
        /// <paramref name="fromPiles"/>, the row is a pile's, so that the words say what to do there (row 4d). The pane keeps
        /// the type shown, or with MockNoMark "blank" shows none.
        /// Stage 5 round 2 (M-E1): the row is kept as it came and judged only against a read, the one that fills the body: a
        /// row met before the pane has one (its first open, from the tab or from Calculate) is drawn when the body fills.
        /// </summary>
        internal void Follow(string mark, bool fromPiles = false)
        {
            if (!MockO1A) return;
            MockTrace.Add(mark ?? "-");
            // Under «keep», a row with no drawn type leaves the pane as it is: it never replaces a follow still to be drawn.
            if (MockNoMark != "blank" && _drawings != null && !Known(mark)) return;
            bool before = _elevation == null && MockInterim && HasSheet();
            _row = mark;
            _rowFromPiles = fromPiles;
            _rowSet = true;
            if (_body == null || _body.IsDisposed || !_body.IsHandleCreated)
            {
                // No body yet: nothing is drawn. The interim's Export writes the row's type meanwhile (round 2, N1), so its
                // split is drawn again where that changes, as today's picker does (Choose).
                if (_elevation == null && MockInterim && HasSheet() != before) _context?.Redraw();
                return;
            }
            // Stage 5 (D-S1; adversary 2, should 1): follows coalesce. A burst, such as a rebind's «null, null, P4», draws
            // once, its last, after the message that raised it, and never inside another control's handler.
            if (_followPosted) return;
            _followPosted = true;
            _body.BeginInvoke((Action)(() =>
            {
                _followPosted = false;
                Apply();
            }));
        }

        private string _row;
        private bool _rowFromPiles, _rowSet, _followedFromPiles;
        private bool _followPosted;
        private string _said;

        /// <summary>MOCK (#1379 stage 5, D-S1): canvases made since the gallery started, for its log.</summary>
        internal static int MockMade;

        /// <summary>MOCK (#1379 stage 5, C-S1): the section whose caption holds this text fails to paint, for the gallery.</summary>
        internal static string MockFailCaption { get; set; }

        private static DrawingCanvas MockFailing(DrawingCanvas made, string caption)
        {
            var failing = new MockFailingCanvas { AccessibleName = caption, Palette = made.Palette };
            failing.ApplyDpi(made.Dpi);
            made.Dispose();
            return failing;
        }

        private sealed class MockFailingCanvas : DrawingCanvas
        {
            protected override void PaintScene(Graphics graphics, Scene drawn, ViewTransform through) =>
                throw new InvalidOperationException("MOCK: the gallery's failing section.");
        }

        /// <summary>MOCK: the pane's follow state, for the gallery's log.</summary>
        // MOCK (round 2, S7): the sections' first row with the gap above it, px, for the log: where the height rule acts.
        private int _mockFirstRow;

        internal string MockState => "followed=" + _followed + " shown=" + _shownMark + " blank=" + _followedBlank + " posted=" + _followPosted
                                     + " row=" + (_rowSet ? _row ?? "-" : "") + (_rowFromPiles ? "@piles" : "")
                                     + " first=" + _mockFirstRow + " words=" + _words
                                     + " trace=" + string.Join(",", MockTrace);

        /// <summary>MOCK (round 2, N1): the type Export writes, and whether it has a sheet, for the gallery's log.</summary>
        internal string MockExport => "chosen=" + ChosenMark() + " sheet=" + HasSheet();

        /// <summary>MOCK: each follow asked, and each front re-send, in order, for the gallery's log.</summary>
        internal readonly List<string> MockTrace = new List<string>();

        private bool Known(string mark) =>
            mark != null && _drawings != null && (_drawings.Types.Any(t => Same(t.Mark, mark)) || _drawings.LeftOut.Any(t => Same(t.Mark, mark)));

        private void Apply()
        {
            if (_body == null || _body.IsDisposed) return;
            // Round 2 (S1): in the interim, the split is drawn again where the type shown takes or loses a sheet, as Choose does.
            bool before = MockInterim && HasSheet();
            FillO1A(_reads?.Invoke() ?? _readOf);
            if (MockInterim && HasSheet() != before) _context?.Redraw();
        }

        // Round 2 (M-E1): the row, judged against the read that fills the body. A drawn or left-out type is followed; another
        // row, with «blank», shows the words for it; with «keep», the type shown stays. No row yet leaves today's default.
        private void Judge(PileDrawings drawn)
        {
            if (!_rowSet) return;
            bool known = _row != null && drawn != null
                         && (drawn.Types.Any(t => Same(t.Mark, _row)) || drawn.LeftOut.Any(t => Same(t.Mark, _row)));
            if (known)
            {
                _followed = _row;
                _followedBlank = false;
                _followedRaw = null;
            }
            else if (MockNoMark == "blank" && drawn != null)
            {
                _followed = null;
                _followedBlank = true;
                _followedRaw = _row;
                _followedFromPiles = _rowFromPiles;
            }
        }

        // Round 2 (S11): what the pane says now, said once, whether a follow or a read changed it (WCAG 4.1.3).
        private void SayChange()
        {
            string said = Heading == null ? _words : _words == null ? Heading : Heading + ". " + _words;
            if (string.Equals(said, _said, StringComparison.Ordinal)) return;
            _said = said;
            Say(said);
        }

        // Stage 5, B-S1: what the pane took from the page in front is said, as a screen reader says a change it did not move
        // focus to: UI Automation's notification event (RaiseAutomationNotification, .NET Framework 4.8), the newest only.
        private void Say(string words)
        {
            // A shut pane says nothing (round 2, E-S4): Visible is false where the pane, or the window, is hidden.
            if (string.IsNullOrEmpty(words) || _body == null || _body.IsDisposed || !_body.IsHandleCreated || !_body.Visible) return;
            _body.AccessibilityObject.RaiseAutomationNotification(System.Windows.Forms.Automation.AutomationNotificationKind.ActionCompleted,
                System.Windows.Forms.Automation.AutomationNotificationProcessing.MostRecent, words);
        }

        private static bool Same(string a, string b) => a != null && b != null && PileMarks.Comparer.Equals(a, b);

        private void FillO1A(IReadOnlyDictionary<TableSchema, ReadResult> reads)
        {
            FillO1ABody(reads);
            SayChange();
        }

        private void FillO1ABody(IReadOnlyDictionary<TableSchema, ReadResult> reads)
        {
            // Stage 5 (D-S1): a follow to another drawn type of the same read keeps the body's controls and sets their scenes,
            // as today's picker does (Show); a new read, a failed canvas, or a state with no drawing makes them again.
            PileDrawings drawn = Current(reads)?.Drawings;
            Judge(drawn);
            if (drawn != null && ReferenceEquals(drawn, _drawings) && !_followedBlank && _failed.Count == 0
                && _elevation != null && !_elevation.IsDisposed && _sectionsRow != null && !_sectionsRow.IsDisposed)
            {
                string wanted = _followed ?? _shownMark;
                PileTypeDrawing same = wanted == null ? null : drawn.Types.FirstOrDefault(t => Same(t.Mark, wanted));
                if (same != null)
                {
                    // Nothing to do where the type asked is the one on show (a row of the same type, a repeat).
                    if (_words == null && Same(same.Mark, _shownMark)) return;
                    ShowO1A(same);
                    return;
                }
            }
            bool keepSheet = _sheetChoice != null && _sheetChoice.Checked;
            foreach (Control old in _body.Controls.Cast<Control>().ToArray()) old.Dispose();
            _picker = null;
            _drawingsChoice = null;
            _sheetChoice = null;
            _sheetCanvas = null;
            _elevation = null;
            _sectionsRow = null;
            _sections.Clear();
            _captions.Clear();
            _failed.Clear();
            _drawings = null;
            if (!_bodyHooked)
            {
                _bodyHooked = true;
                // ClientSizeChanged too: a scroll bar shown or hidden changes the width inside, not the body's size (A-S2).
                _body.Resize += (sender, e) => LayoutO1A();
                _body.ClientSizeChanged += (sender, e) => LayoutO1A();
            }
            _body.Padding = new Padding(Px(PadDip));

            PileDrawings drawings = Current(reads)?.Drawings;
            if (drawings == null || drawings.Types.Count == 0 || _followedBlank)
            {
                // As today: the types left out, then the canvas's own words (row 15); with "blank", the same words. Where the
                // read gave no drawings at all, Cage's words instead: a table refused says so, as its page does (C-M3).
                if (drawings != null && drawings.LeftOut.Count > 0) Stack(LeftOutLabel(drawings.LeftOut, 0));
                string words = drawings == null ? MockNothingDrawn?.Invoke() ?? DrawingCanvas.EmptyText
                             : drawings.Types.Count == 0 ? DrawingCanvas.EmptyText
                             : NoTypeWords(_followedRaw, _followedFromPiles);
                _words = words;
                Stack(Words(words));
                _drawings = drawings;
                SetHeading(null);
                return;
            }
            _drawings = drawings;
            _words = null;

            string mark = _followed ?? _shownMark;
            PileLeftOut chosenOut = mark == null ? null : drawings.LeftOut.FirstOrDefault(t => Same(t.Mark, mark));
            if (chosenOut != null)
            {
                // Row 5: the chosen type left out says so in place of its drawings, in today's words; the others follow.
                _shownMark = chosenOut.Mark;
                // Round 2 (S5): the other types left out first, above, as main lists them above the drawings.
                List<PileLeftOut> others = drawings.LeftOut.Where(t => !ReferenceEquals(t, chosenOut)).ToList();
                if (others.Count > 0) Stack(LeftOutLabel(others, 0));
                Label chosenWords = LeftOutLabel(new[] { chosenOut }, others.Count > 0 ? Px(GapDip) : 0);
                _words = chosenWords.Text;
                Stack(chosenWords);
                SetHeading(chosenOut.Mark);
                return;
            }

            PileTypeDrawing chosen = drawings.Types.FirstOrDefault(t => Same(t.Mark, mark));
            if (chosen == null && mark != null)
            {
                // Stage 5, C-S3: the type followed left Pile types in place, its mark cleared or changed to one no type has (a
                // rename to one a type has is followed, as the content sends the page's current row again after each change).
                // Never the first type in its place.
                if (drawings.LeftOut.Count > 0) Stack(LeftOutLabel(drawings.LeftOut, 0));
                _words = mark + " is no longer in Pile types. Add it back there to draw it again.";
                Stack(Words(_words));
                SetHeading(null);
                return;
            }
            chosen = chosen ?? drawings.Types[0];
            // Round 2 (S5): the types left out first, as main's Fill lists them above the drawings
            // (RebarXDrawingTab.cs@e87a8009:236-242); the keyboard then meets them at the top (M-E3).
            if (drawings.LeftOut.Count > 0) Stack(LeftOutLabel(drawings.LeftOut, 0));
            // The interim (the build before #1415): today's view switch above O1 A's body, the sheet's view kept as today.
            if (MockInterim) Stack(Views(keepSheet));
            _elevation = Canvas(ElevationCaption(chosen.Mark), 0);
            _sectionsRow = new Panel { Dock = DockStyle.Top, Height = 0, Margin = Padding.Empty };
            Stack(_sectionsRow);
            ShowO1A(chosen);
        }

        // Words in the body's middle, in place of the drawings, as the canvas says its own.
        private static Label Words(string words) =>
            new Label { Text = words, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, UseMnemonic = false, UseCompatibleTextRendering = false };

        // Row 4d with "blank" (copywriting.mdx@86c813ec:156-172: what is missing, then how to add it; round 2, F-S3, in
        // adversary 4's words): Pile types' «*» row needs the row's values and its zones on Cage (PileScheduleBuilder.cs:236-258,
        // 668-683); a pile with no Type needs one; a pile's Type that Pile types does not hold needs it there, or another Type.
        private static string NoTypeWords(string mark, bool fromPiles) => mark != null
            ? "Pile types has no type " + mark + ". Add it there, or enter another type in this pile's Type."
            : fromPiles ? "This pile has no type yet. Enter one in Type to draw it."
            : "No pile type in this row yet. Fill in the row and add its zones on Cage to draw it.";

        // Each type left out, with its reason, one to a line, in today's words (#310 -7736065657), under a gap.
        private static Label LeftOutLabel(IEnumerable<PileLeftOut> leftOut, int gapAbove) => new Label
        {
            Text = string.Join(Environment.NewLine, leftOut.Select(t => "Not drawn: " + t.Mark + " (" + t.Reason + ")")),
            Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, gapAbove, 0, 0), UseMnemonic = false, UseCompatibleTextRendering = false,
        };

        private void ShowO1A(PileTypeDrawing type)
        {
            _shownMark = type.Mark;
            _words = null;
            _elevation.AccessibleName = ElevationCaption(type.Mark);
            _elevation.Scene = type.Elevation;
            PileTypeSchedule schedule = _read?.Schedule.Types.FirstOrDefault(t => Same(t.Mark, type.Mark));
            if (_sections.Count != type.Sections.Count)
            {
                // Made again only where the count differs, as today's Show does (D-S1).
                foreach (Control old in _sectionsRow.Controls.Cast<Control>().ToArray()) old.Dispose();
                _sections.Clear();
                _captions.Clear();
                for (int i = 0; i < type.Sections.Count; i++)
                {
                    DrawingCanvas canvas = Made(SectionCaption(type.Sections[i], type.Mark), 0);
                    canvas.Dock = DockStyle.None;
                    // Stage 5 (adversary 1, should 1; profile D9): measured and painted through TextRenderer alike.
                    var caption = new Label { AutoSize = false, UseMnemonic = false, UseCompatibleTextRendering = false };
                    _sectionsRow.Controls.Add(canvas);
                    _sectionsRow.Controls.Add(caption);
                    _sections.Add(canvas);
                    _captions.Add(caption);
                }
            }
            for (int i = 0; i < type.Sections.Count; i++)
            {
                PileSectionDrawing section = type.Sections[i];
                _sections[i].AccessibleName = SectionCaption(section, type.Mark);
                _sections[i].Scene = section.Scene;
                _captions[i].Text = CaptionOf(section, schedule);
                // A-S6: the bars reach assistive technology too, as the canvas's description.
                _sections[i].AccessibleDescription = string.Join(", ", _captions[i].Text.Split(new[] { Environment.NewLine }, StringSplitOptions.None).Skip(1));
            }
            SetHeading(type.Mark);
            LayoutO1A();
            if (MockInterim) ShowView();
        }

        // Row 11 (stage 5, A-S6, C-S4, C-O4): the section's one name, «Section A», as the tab names its canvas for assistive
        // technology («Section A, P1», SectionCaption), then each bar the cell draws on a line of its own: the longitudinal
        // bars, the spiral, and the ring the section draws, as the ring zone gives it.
        // Round 2 (M1, F-M1 with E-Q1): the bars are counted from what the section draws, never from the zone row: the bar
        // lines that hold the cut, as SectionScene picks them (SectionScene.cs:80-81), then «lapped» and the bars where a line
        // holds two or three there; with sizes that differ, each size's bars.
        private static string CaptionOf(PileSectionDrawing section, PileTypeSchedule type)
        {
            string steel = type == null ? "" : BarShapes.SteelLetter(type.ShapeReference);
            var lines = new List<string> { "Section " + section.Cut.Letter };
            List<List<CageBar>> held = type == null ? new List<List<CageBar>>()
                : type.Lines.Select(line => line.Bars.Where(bar => bar.From <= section.Cut.At && section.Cut.At <= bar.To).ToList())
                            .Where(here => here.Count > 0).ToList();
            if (held.Count > 0)
            {
                int bars = held.Sum(here => here.Count);
                List<(double Size, int Bars)> bySize = held.SelectMany(here => here).GroupBy(bar => bar.Bar)
                    .Select(g => (g.Key, g.Count())).OrderByDescending(s => s.Key).ToList();
                string sizes = string.Join(" + ", bySize.Select(s => N(s.Bars) + steel + N(s.Size)));
                if (bars == held.Count)
                    lines.Add(sizes);
                else if (bySize.Count == 1)
                    lines.Add(N(held.Count) + steel + N(bySize[0].Size) + ", lapped: " + N(bars) + " bars");
                else
                    lines.Add(sizes + ", lapped: " + N(bars) + " bars");
            }
            if (section.Cut.Spiral != null)
                lines.Add(steel + N(section.Cut.Spiral.Bar) + "@" + N(section.Cut.Spiral.Pitch));
            if (section.Cut.Ring != null && section.Scene != null && section.Scene.Layers.Any(l => l.Id == "ring"))
                lines.Add("Ring " + steel + N(section.Cut.Ring.Bar) + "@" + N(section.Cut.Ring.Spacing));
            return string.Join(Environment.NewLine, lines);
        }

        private static string N(double value) => value.ToString(CultureInfo.InvariantCulture);

        // The cells, three or more to a row, then the elevation's height: the body's less the sections' first row, down to
        // the floor; below it the body scrolls.
        private void LayoutO1A()
        {
            if (!MockO1A || _laying || _body == null || _body.IsDisposed || _elevation == null || _elevation.IsDisposed || _sectionsRow == null) return;
            // A-S2 (adversary 1): a scroll bar the layout shows or hides changes the width inside while _laying drops the event
            // it raises; so the layout runs again, once, where the width it laid out at has changed. Round 2 (S9): the
            // platform's cells do both.
            PaneCells.Twice(_body, LayOnce);
        }

        private void LayOnce()
        {
            _laying = true;
            try
            {
                int pad = Px(PadDip), gap = Px(GapDip), under = Px(CaptionGapDip);
                _body.Padding = new Padding(pad);
                int width = Math.Max(1, _body.ClientSize.Width - 2 * pad);
                // "wide": as many to a row as fit at the platform's least cell, as high as wide up to today's section height
                // (SectionHeightDip); "three": three or more to a row, square (the page's option B).
                bool wide = MockCells == "wide";
                (int height, int sectionsFirst) = PaneCells.Lay(_sections, _captions, width, Px(wide ? PaneSpacing.WideCellDip : LeastCellDip),
                                                                gap, under, wide ? Px(SectionHeightDip) : int.MaxValue,
                                                                wide ? 1 : 3, wide);
                _sectionsRow.Height = height;
                _elevation.Height = Math.Max(Px(MockFloorDip), _body.ClientSize.Height - 2 * pad - sectionsFirst);
                _mockFirstRow = sectionsFirst;
            }
            finally
            {
                _laying = false;
            }
        }

        // D2's heading: the view's name, then the type shown after a middle dot (row 2).
        private void SetHeading(string mark)
        {
            string heading = mark == null ? null : HeadingWords + mark;
            if (heading == Heading) return;
            Heading = heading;
            HeadingChanged?.Invoke();
        }

        private int Px(int dip) => DpiScale.ToPixels(dip, _elevation != null && !_elevation.IsDisposed ? _elevation.Dpi : _body.DeviceDpi);
    }
}

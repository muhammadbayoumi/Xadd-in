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
        private const int LeastCellDip = 72, LeastWideCellDip = 230;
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
        /// MOCK (P2): the page in front made a row current: its type's mark, or null for a row with no drawn mark, the «*» row,
        /// a blank mark or one no type has (row 4d): the pane keeps the type shown, or with MockNoMark "blank" shows nothing.
        /// </summary>
        internal void Follow(string mark)
        {
            if (!MockO1A) return;
            MockTrace.Add(mark ?? "-");
            // Under «keep», a row with no drawn type leaves the pane as it is: it never replaces a follow still to be drawn.
            if (MockNoMark != "blank" && !Known(mark)) return;
            // Stage 5 (D-S1; adversary 2, should 1): follows coalesce. A burst, such as a rebind's «null, null, P4», draws
            // once, its last, after the message that raised it, and never inside another control's handler.
            _pendingFollow = mark;
            if (_followPosted) return;
            if (_body == null || _body.IsDisposed || !_body.IsHandleCreated)
            {
                Apply(mark);
                return;
            }
            _followPosted = true;
            _body.BeginInvoke((Action)(() =>
            {
                _followPosted = false;
                Apply(_pendingFollow);
            }));
        }

        private string _pendingFollow;
        private bool _followPosted;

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
        internal string MockState => "followed=" + _followed + " shown=" + _shownMark + " blank=" + _followedBlank + " posted=" + _followPosted
                                     + " pending=" + _pendingFollow + " words=" + _words + " trace=" + string.Join(",", MockTrace);

        /// <summary>MOCK: each follow asked, and each front re-send, in order, for the gallery's log.</summary>
        internal readonly List<string> MockTrace = new List<string>();

        private bool Known(string mark) =>
            mark != null && _drawings != null && (_drawings.Types.Any(t => Same(t.Mark, mark)) || _drawings.LeftOut.Any(t => Same(t.Mark, mark)));

        private void Apply(string mark)
        {
            bool known = Known(mark);
            if (!known)
            {
                if (MockNoMark != "blank") return;
                if (_followedBlank && string.Equals(mark, _followedRaw, StringComparison.Ordinal)) return;
                _followed = null;
                _followedBlank = true;
                _followedRaw = mark;
            }
            else
            {
                if (!_followedBlank && Same(mark, _followed) && Same(mark, _shownMark)) return;
                _followed = mark;
                _followedBlank = false;
                _followedRaw = null;
            }
            if (_body == null || _body.IsDisposed) return;
            FillO1A(_reads?.Invoke() ?? _readOf);
            Say(Heading == null ? _words : _words == null ? Heading : Heading + ". " + _words);
        }

        // Stage 5, B-S1: what the pane took from the page in front is said, as a screen reader says a change it did not move
        // focus to: UI Automation's notification event (RaiseAutomationNotification, .NET Framework 4.8), the newest only.
        private void Say(string words)
        {
            if (string.IsNullOrEmpty(words) || _body == null || _body.IsDisposed || !_body.IsHandleCreated) return;
            _body.AccessibilityObject.RaiseAutomationNotification(System.Windows.Forms.Automation.AutomationNotificationKind.ActionCompleted,
                System.Windows.Forms.Automation.AutomationNotificationProcessing.MostRecent, words);
        }

        private static bool Same(string a, string b) => a != null && b != null && PileMarks.Comparer.Equals(a, b);

        private void FillO1A(IReadOnlyDictionary<TableSchema, ReadResult> reads)
        {
            // Stage 5 (D-S1): a follow to another drawn type of the same read keeps the body's controls and sets their scenes,
            // as today's picker does (Show); a new read, a failed canvas, or a state with no drawing makes them again.
            PileDrawings drawn = Current(reads)?.Drawings;
            if (drawn != null && ReferenceEquals(drawn, _drawings) && !_followedBlank && _failed.Count == 0
                && _elevation != null && !_elevation.IsDisposed && _sectionsRow != null && !_sectionsRow.IsDisposed)
            {
                string wanted = _followed ?? _shownMark;
                PileTypeDrawing same = wanted == null ? null : drawn.Types.FirstOrDefault(t => Same(t.Mark, wanted));
                if (same != null)
                {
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
                             : NoTypeWords(_followedRaw);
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
                Label chosenWords = LeftOutLabel(new[] { chosenOut }, 0);
                _words = chosenWords.Text;
                Stack(chosenWords);
                List<PileLeftOut> others = drawings.LeftOut.Where(t => !ReferenceEquals(t, chosenOut)).ToList();
                if (others.Count > 0) Stack(LeftOutLabel(others, Px(GapDip)));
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
                _words = mark + " is no longer in Pile types.";
                Stack(Words(_words));
                SetHeading(null);
                return;
            }
            chosen = chosen ?? drawings.Types[0];
            // The interim (the build before #1415): today's view switch above O1 A's body, the sheet's view kept as today.
            if (MockInterim) Stack(Views(keepSheet));
            _elevation = Canvas(ElevationCaption(chosen.Mark), 0);
            _sectionsRow = new Panel { Dock = DockStyle.Top, Height = 0, Margin = Padding.Empty };
            Stack(_sectionsRow);
            if (drawings.LeftOut.Count > 0) Stack(LeftOutLabel(drawings.LeftOut, Px(GapDip)));
            ShowO1A(chosen);
        }

        // Words in the body's middle, in place of the drawings, as the canvas says its own.
        private static Label Words(string words) =>
            new Label { Text = words, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, UseMnemonic = false, UseCompatibleTextRendering = false };

        // Row 4d with "blank" (stage 5, A-S7; copywriting.mdx:156-172, what is missing, then how to add it): the current row
        // holds no type, or one Pile types does not hold.
        private static string NoTypeWords(string mark) => mark == null
            ? "This row has no pile type yet. Enter one in Type to draw it."
            : "Pile types has no type " + mark + ". Add it there to draw it.";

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
        // technology («Section A, P1», SectionCaption), then each bar the cell draws on a line of its own, in the elevation's
        // words for a zone (ElevationScene.cs:405-411): the longitudinal bars counted from the dots the section draws, with
        // «lapped» where a bar line holds two or three there (SectionScene.cs:31-33); the spiral; and the ring the section
        // draws, as the ring zone gives it.
        private static string CaptionOf(PileSectionDrawing section, PileTypeSchedule type)
        {
            string steel = type == null ? "" : BarShapes.SteelLetter(type.ShapeReference);
            var lines = new List<string> { "Section " + section.Cut.Letter };
            if (section.Cut.Longitudinal != null)
            {
                double count = section.Cut.Longitudinal.Count;
                var bySize = new List<(double Size, int Dots)>();
                if (type != null && section.Scene != null)
                {
                    IReadOnlyDictionary<double, string> roles = PileRoles.BarRolesBySize(type);
                    foreach (mbi.platform.drawing.Layer layer in section.Scene.Layers.Where(l => l.Id.StartsWith("bar.", StringComparison.Ordinal)))
                    {
                        double[] sizes = roles.Where(r => r.Value == layer.Role).Select(r => r.Key).ToArray();
                        if (sizes.Length > 0) bySize.Add((sizes.Max(), layer.Primitives.Count));
                    }
                }
                int dots = bySize.Sum(b => b.Dots);
                if (dots <= count)
                    lines.Add(N(count) + steel + N(section.Cut.Longitudinal.Bar));
                else if (bySize.Count == 1)
                    lines.Add(N(count) + steel + N(bySize[0].Size) + ", lapped: " + N(dots) + " bars");
                else
                    lines.Add(string.Join(" + ", bySize.OrderByDescending(b => b.Size).Select(b => N(b.Dots) + steel + N(b.Size)))
                              + ", lapped: " + N(dots) + " bars");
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
            // it raises; so the layout runs again, once, where the width it laid out at has changed.
            for (int pass = 0; pass < 2; pass++)
            {
                int laidAt = _body.ClientSize.Width;
                LayOnce();
                if (_body.ClientSize.Width == laidAt) break;
            }
        }

        private void LayOnce()
        {
            _laying = true;
            try
            {
                int pad = Px(PadDip), gap = Px(GapDip), least = Px(LeastCellDip), under = Px(CaptionGapDip);
                _body.Padding = new Padding(pad);
                int width = Math.Max(1, _body.ClientSize.Width - 2 * pad);
                bool wide = MockCells == "wide";
                int columns = wide ? Math.Max(1, Math.Min(Math.Max(1, _sections.Count), (width + gap) / (Px(LeastWideCellDip) + gap)))
                                   : Math.Max(3, (width + gap) / (least + gap));
                int cell = Math.Max(1, (width - (columns - 1) * gap) / columns);
                int high = wide ? Math.Min(cell, Px(SectionHeightDip)) : cell;
                int y = gap, rowHeight = 0, firstRow = 0;
                for (int i = 0; i < _sections.Count; i++)
                {
                    int column = i % columns;
                    if (column == 0 && i > 0)
                    {
                        if (firstRow == 0) firstRow = rowHeight;
                        y += rowHeight + gap;
                        rowHeight = 0;
                    }
                    Label caption = _captions[i];
                    int captionHeight = TextRenderer.MeasureText(caption.Text, caption.Font, new Size(cell, int.MaxValue),
                                                                 TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
                    _sections[i].Bounds = new Rectangle(column * (cell + gap), y, cell, high);
                    caption.Bounds = new Rectangle(column * (cell + gap), y + high + under, cell, captionHeight);
                    rowHeight = Math.Max(rowHeight, high + under + captionHeight);
                }
                if (firstRow == 0) firstRow = rowHeight;
                _sectionsRow.Height = _sections.Count == 0 ? 0 : y + rowHeight;
                int sectionsFirst = _sections.Count == 0 ? 0 : gap + firstRow;
                _elevation.Height = Math.Max(Px(MockFloorDip), _body.ClientSize.Height - 2 * pad - sectionsFirst);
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

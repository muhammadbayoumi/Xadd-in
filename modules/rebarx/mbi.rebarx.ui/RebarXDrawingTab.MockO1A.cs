using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.platform.hosting;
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
    /// <item>The view switch and Export are left out of O1 A's picture only: #1415's PR removes them.</item>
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

        /// <summary>MOCK: what a row with no drawn mark does (row 4d): "keep" the type shown, the study's, or "blank" the pane.</summary>
        internal static string MockNoMark = "keep";

        /// <summary>
        /// MOCK: the floor of the elevation's height, DIP (row 9), from measurement 9 (the gallery's ink sweep, 2026-12-22):
        /// the least height above the last at which two of the elevation's labels' glyphs overlap, 364 for both P1 and the
        /// five-cut P1. The cage's two title lines set it (they overlap up to 362); without them, 258 for P1 and 348 for the
        /// five-cut P1, whose lap letters «10.00 / D / 11.00» overlap up to 346.
        /// </summary>
        internal static int MockFloorDip = 364;

        // Row 8: the body's padding and the gap between its parts, Studio's preview pane (p-4) and card grid (gap-4).
        private const int PadDip = 16, GapDip = 16;
        // Row 10a: the least cell, the cell three take at the pane's least width, (280 - 2 x 16 - 2 x 16) / 3.
        private const int LeastCellDip = 72;
        // A caption's distance under its section: the session's own, Supabase's gap-1 between a card's title and its
        // description (OverviewLearnMore.tsx@86c813ec:137), as a 72-DIP cell has no room for the card's p-4.
        private const int CaptionGapDip = 4;

        /// <summary>D2's heading with no type shown: the view's own name (row 2).</summary>
        internal const string HeadingWords = DrawingsView;

        private Panel _sectionsRow;
        private readonly List<Label> _captions = new List<Label>();
        private bool _laying;
        private bool _bodyHooked;
        // The mark the page in front chose, or null before any; and whether a row with no drawn mark is current while
        // MockNoMark is "blank".
        private string _followed;
        private bool _followedBlank;

        /// <summary>MOCK (P1): D2's heading, «Elevation and sections · P1», or «Elevation and sections» with no type shown.</summary>
        internal string Heading { get; private set; } = HeadingWords;

        /// <summary>MOCK (P1): called when <see cref="Heading"/> changes; the content sets its tab's heading and redraws.</summary>
        internal Action HeadingChanged { get; set; }

        /// <summary>MOCK: the section captions last drawn, for the gallery's log (measurement 10a).</summary>
        internal IReadOnlyList<Label> MockCaptions => _captions;

        /// <summary>
        /// MOCK (P2): the page in front made a row current: its type's mark, or null for a row with no drawn mark, the «*» row,
        /// a blank mark or one no type has (row 4d): the pane keeps the type shown, or with MockNoMark "blank" shows nothing.
        /// </summary>
        internal void Follow(string mark)
        {
            if (!MockO1A) return;
            bool known = mark != null && _drawings != null
                         && (_drawings.Types.Any(t => Same(t.Mark, mark)) || _drawings.LeftOut.Any(t => Same(t.Mark, mark)));
            if (!known)
            {
                if (MockNoMark != "blank") return;
                if (_followedBlank) return;
                _followed = null;
                _followedBlank = true;
            }
            else
            {
                if (!_followedBlank && Same(mark, _followed) && Same(mark, _shownMark)) return;
                _followed = mark;
                _followedBlank = false;
            }
            if (_body == null || _body.IsDisposed) return;
            FillO1A(_reads?.Invoke() ?? _readOf);
        }

        private static bool Same(string a, string b) => a != null && b != null && PileMarks.Comparer.Equals(a, b);

        private void FillO1A(IReadOnlyDictionary<TableSchema, ReadResult> reads)
        {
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
                _body.Resize += (sender, e) => LayoutO1A();
            }
            _body.Padding = new Padding(Px(PadDip));

            PileDrawings drawings = Current(reads)?.Drawings;
            if (drawings == null || drawings.Types.Count == 0 || _followedBlank)
            {
                // As today: the types left out, then the canvas's own words (row 15); with "blank", the same words.
                if (drawings != null && drawings.LeftOut.Count > 0) Stack(LeftOutLabel(drawings.LeftOut, 0));
                Stack(new Label { Text = DrawingCanvas.EmptyText, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter });
                _drawings = drawings;
                SetHeading(null);
                return;
            }
            _drawings = drawings;

            string mark = _followed ?? _shownMark;
            PileLeftOut chosenOut = mark == null ? null : drawings.LeftOut.FirstOrDefault(t => Same(t.Mark, mark));
            if (chosenOut != null)
            {
                // Row 5: the chosen type left out says so in place of its drawings, in today's words; the others follow.
                _shownMark = chosenOut.Mark;
                Stack(LeftOutLabel(new[] { chosenOut }, 0));
                List<PileLeftOut> others = drawings.LeftOut.Where(t => !ReferenceEquals(t, chosenOut)).ToList();
                if (others.Count > 0) Stack(LeftOutLabel(others, Px(GapDip)));
                SetHeading(chosenOut.Mark);
                return;
            }

            PileTypeDrawing chosen = drawings.Types.FirstOrDefault(t => Same(t.Mark, mark)) ?? drawings.Types[0];
            _elevation = Canvas(ElevationCaption(chosen.Mark), 0);
            _sectionsRow = new Panel { Dock = DockStyle.Top, Height = 0, Margin = Padding.Empty };
            Stack(_sectionsRow);
            if (drawings.LeftOut.Count > 0) Stack(LeftOutLabel(drawings.LeftOut, Px(GapDip)));
            ShowO1A(chosen);
        }

        // Each type left out, with its reason, one to a line, in today's words (#310 -7736065657), under a gap.
        private static Label LeftOutLabel(IEnumerable<PileLeftOut> leftOut, int gapAbove) => new Label
        {
            Text = string.Join(Environment.NewLine, leftOut.Select(t => "Not drawn: " + t.Mark + " (" + t.Reason + ")")),
            Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, gapAbove, 0, 0), UseMnemonic = false,
        };

        private void ShowO1A(PileTypeDrawing type)
        {
            _shownMark = type.Mark;
            _elevation.AccessibleName = ElevationCaption(type.Mark);
            _elevation.Scene = type.Elevation;
            PileTypeSchedule schedule = _read?.Schedule.Types.FirstOrDefault(t => Same(t.Mark, type.Mark));
            foreach (PileSectionDrawing section in type.Sections)
            {
                DrawingCanvas canvas = Made(SectionCaption(section, type.Mark), 0);
                canvas.Dock = DockStyle.None;
                canvas.Scene = section.Scene;
                var caption = new Label { AutoSize = false, Text = CaptionOf(section, schedule), UseMnemonic = false };
                _sectionsRow.Controls.Add(canvas);
                _sectionsRow.Controls.Add(caption);
                _sections.Add(canvas);
                _captions.Add(caption);
            }
            SetHeading(type.Mark);
            LayoutO1A();
        }

        // Row 11: «Section A-A», then the bars at the cut in the elevation's own words for the zone (ElevationScene.cs:407-411):
        // «20H25 · H12@100».
        private static string CaptionOf(PileSectionDrawing section, PileTypeSchedule type)
        {
            string steel = type == null ? "" : BarShapes.SteelLetter(type.ShapeReference);
            var bars = new List<string>();
            if (section.Cut.Longitudinal != null)
                bars.Add(N(section.Cut.Longitudinal.Count) + steel + N(section.Cut.Longitudinal.Bar));
            if (section.Cut.Spiral != null)
                bars.Add(steel + N(section.Cut.Spiral.Bar) + "@" + N(section.Cut.Spiral.Pitch));
            string name = "Section " + section.Cut.Letter + "-" + section.Cut.Letter;
            return bars.Count == 0 ? name : name + Environment.NewLine + string.Join(" \u00B7 ", bars);
        }

        private static string N(double value) => value.ToString(CultureInfo.InvariantCulture);

        // The cells, three or more to a row, then the elevation's height: the body's less the sections' first row, down to
        // the floor; below it the body scrolls.
        private void LayoutO1A()
        {
            if (!MockO1A || _laying || _body == null || _body.IsDisposed || _elevation == null || _elevation.IsDisposed || _sectionsRow == null) return;
            _laying = true;
            try
            {
                int pad = Px(PadDip), gap = Px(GapDip), least = Px(LeastCellDip), under = Px(CaptionGapDip);
                _body.Padding = new Padding(pad);
                int width = Math.Max(1, _body.ClientSize.Width - 2 * pad);
                int columns = Math.Max(3, (width + gap) / (least + gap));
                int cell = Math.Max(1, (width - (columns - 1) * gap) / columns);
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
                    _sections[i].Bounds = new Rectangle(column * (cell + gap), y, cell, cell);
                    caption.Bounds = new Rectangle(column * (cell + gap), y + cell + under, cell, captionHeight);
                    rowHeight = Math.Max(rowHeight, cell + under + captionHeight);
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
            string heading = mark == null ? HeadingWords : HeadingWords + " \u00B7 " + mark;
            if (heading == Heading) return;
            Heading = heading;
            HeadingChanged?.Invoke();
        }

        private int Px(int dip) => DpiScale.ToPixels(dip, _elevation != null && !_elevation.IsDisposed ? _elevation.Dpi : _body.DeviceDpi);
    }
}

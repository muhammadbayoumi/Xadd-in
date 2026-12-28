using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// SheetBlock, SheetBlocks and SheetBlockContent (#1263, #1106 T5a): the sheet's right-hand column as a stack of
    /// framed blocks, each drawn in paper millimetres, x right and y up. The numbers are the agreed example's
    /// (docs/rebarx/pages/2026-12-21-a1-sheet-blocks/build.py).
    /// </summary>
    public class SheetBlocksTests
    {
        private static double HalfEm(string text) => text.Length * 0.5;
        private static IReadOnlyList<string> Wrap(string text, int characters) =>
            SheetBlockContent.NoteLines(text, 9 + 1.5 + characters * 1.25 / Label.CapHeightPerEm + 1e-9, HalfEm);

        /// <summary>An exact fit keeps all spaces. Only a longer note is split into words.</summary>
        [Fact]
        public void NoteLinesAtTheLimit()
        {
            Assert.Equal(new[] { "AA  BB" }, Wrap("AA  BB", 6));
            Assert.Equal(new[] { "AA BBB" }, Wrap("AA BBB", 6));
            Assert.Equal(new[] { "AA", "BBBB" }, Wrap("AA BBBB", 6));
            Assert.Equal(new[] { "A 600", "mmX" }, Wrap("A 600 mmX", 5));
            Assert.Equal(new[] { "AA BB", "CC DD", "EE" }, Wrap("AA   BB CC DD EE", 5));
            Assert.Equal(new[] { "A", "LONGWORD", "B" }, Wrap("A LONGWORD B", 5));
        }

        /// <summary>Keep each measurement together even if it exceeds the line width.</summary>
        [Theory]
        [InlineData("50d", "=600")]
        [InlineData("50d =", "600")]
        [InlineData("600", "(H12)")]
        [InlineData("600", "mm")]
        [InlineData("600", "mm.")]
        [InlineData("600", "mm,")]
        [InlineData("50d", "= 600 mm (H12)")]
        public void NoteLinesKeepUnits(string left, string right)
        {
            string group = left + " " + right;
            Assert.Equal(new[] { "A", group }, Wrap("A " + group, left.Length + 2));
        }

        /// <summary>Both the note and the measure are required.</summary>
        [Fact]
        public void NoteLinesRequireTextAndWidth()
        {
            Assert.Throws<ArgumentNullException>(() => SheetBlockContent.NoteLines(null, 150, HalfEm));
            Assert.Throws<ArgumentNullException>(() => SheetBlockContent.NoteLines("A", 150, null));
        }

        private const int Digits = 9;

        // The A1 sheet's right-hand column, inside the 10 mm frame (#610 step 11, #1118).
        private static readonly Bounds Column = new Bounds(570, 10, 831, 584);

        private static readonly Bounds Box = new Bounds(570, 100, 831, 200);

        private static IReadOnlyList<Label> Labels(IEnumerable<Primitive> primitives) => primitives.OfType<Label>().ToList();

        private static IReadOnlyList<Polyline> Lines(IEnumerable<Primitive> primitives) => primitives.OfType<Polyline>().ToList();

        private static Label Text(IEnumerable<Primitive> primitives, string text) => Labels(primitives).Single(l => l.Text == text);

        private static Bounds Bottom(Bounds box, double height) => new Bounds(box.MinX, box.MinY, box.MaxX, box.MinY + height);

        private static List<SheetBlock> ExampleBlocks()
        {
            double party = SheetBlockContent.PartyHeightMm();
            return new List<SheetBlock>
            {
                new SheetBlock("title", null, SheetBlockContent.TitleBlockHeightMm()),
                new SheetBlock("code", "Drawing number code", SheetBlockContent.CodeHeightMm()),
                new SheetBlock("contractor", "Contractor", party),
                new SheetBlock("contractor-designer", "Contractor's designer", party),
                new SheetBlock("owner-consultant", "Owner's consultant", party),
                new SheetBlock("owner-designer", "Owner's designer", party),
                new SheetBlock("pmo", "Project management (PMO)", party),
                new SheetBlock("project", "Project", SheetBlockContent.ProjectHeightMm()),
                new SheetBlock("owner", "Owner", party),
                new SheetBlock("revisions", "Revisions", SheetBlockContent.RevisionsHeightMm(5, 1)),
                new SheetBlock("references", "Reference drawings and documents", SheetBlockContent.ReferencesHeightMm(4)),
                new SheetBlock("notes", "Notes", SheetBlockContent.NotesHeightMm(13)),
                SheetBlock.Filling("keyplan", "Key plan (NTS)"),
            };
        }

        private static IReadOnlyList<SheetRevision> Revisions(int count)
            => Enumerable.Range(0, count)
                         .Select(i => new SheetRevision(i.ToString(), "2026-12-2" + i, "ISSUE " + i, "AB", "CD", "EF"))
                         .ToList();

        // ---- the stack ------------------------------------------------------------------------------------------

        [Fact]
        public void Stack_PutsTheFirstBlockOnTheBottom()
        {
            var boxes = SheetBlocks.Stack(Column, new[] { new SheetBlock("a", "A", 40), new SheetBlock("b", "B", 20) }, 2);

            Assert.Equal("a", boxes[0].Block.Id);
            Assert.Equal(new Bounds(570, 10, 831, 50), boxes[0].Box);
            Assert.Equal("b", boxes[1].Block.Id);
        }

        [Fact]
        public void Stack_KeepsTheGapBetweenBlocks()
        {
            var boxes = SheetBlocks.Stack(Column, new[] { new SheetBlock("a", "A", 40), new SheetBlock("b", "B", 20), new SheetBlock("c", "C", 5) }, 3);

            Assert.Equal(new Bounds(570, 53, 831, 73), boxes[1].Box);
            Assert.Equal(new Bounds(570, 76, 831, 81), boxes[2].Box);
            Assert.Equal(2, SheetBlocks.GapMm);
        }

        [Fact]
        public void Stack_FillingBlockTakesWhatIsLeft()
        {
            List<SheetBlock> blocks = ExampleBlocks();
            var boxes = SheetBlocks.Stack(Column, blocks, SheetBlocks.GapMm);

            Assert.Equal(blocks.Select(b => b.Id), boxes.Select(b => b.Block.Id));
            Assert.Equal(10, boxes[0].Box.MinY, Digits);
            Assert.Equal(584, boxes[12].Box.MaxY, Digits);
            for (int i = 1; i < boxes.Count; i++)
                Assert.Equal(SheetBlocks.GapMm, boxes[i].Box.MinY - boxes[i - 1].Box.MaxY, Digits);
            foreach (var b in boxes)
            {
                Assert.Equal(570, b.Box.MinX);
                Assert.Equal(831, b.Box.MaxX);
            }

            // 574 less the twelve fixed blocks (371.5) and twelve gaps (24): the example's 178.5, at least 100.
            Assert.Equal(178.5, boxes[12].Box.Height, Digits);
            Assert.True(boxes[12].Box.Height >= 100);
            Assert.True(blocks[12].Fills);
            Assert.True(double.IsNaN(blocks[12].Height));
        }

        [Fact]
        public void Stack_RefusesTwoFillingBlocks()
        {
            Assert.Throws<ArgumentException>(() => SheetBlocks.Stack(Column, new[] { SheetBlock.Filling("a", "A"), SheetBlock.Filling("b", "B") }, 2));
        }

        [Fact]
        public void Stack_RefusesRepeatedIds()
        {
            Assert.Throws<ArgumentException>(() => SheetBlocks.Stack(Column, new[] { new SheetBlock("a", "A", 10), new SheetBlock("a", "B", 10) }, 2));
        }

        [Fact]
        public void Stack_RefusesAnEmptyColumnAndABadGap()
        {
            Assert.Throws<ArgumentException>(() => SheetBlocks.Stack(Bounds.Empty, new[] { new SheetBlock("a", "A", 10) }, 2));
            Assert.Throws<ArgumentException>(() => SheetBlocks.Stack(new Bounds(570, 10, 570, 584), new[] { new SheetBlock("a", "A", 10) }, 2));
            Assert.ThrowsAny<ArgumentException>(() => SheetBlocks.Stack(Column, new[] { new SheetBlock("a", "A", 10) }, -1));
            Assert.ThrowsAny<ArgumentException>(() => SheetBlocks.Stack(Column, new[] { new SheetBlock("a", "A", 10) }, double.NaN));
            Assert.ThrowsAny<ArgumentException>(() => new SheetBlock(" ", "A", 10));
            Assert.ThrowsAny<ArgumentException>(() => new SheetBlock("a", "A", 0));
        }

        [Fact]
        public void Stack_RefusesWhatDoesNotFit_WithTheMessage()
        {
            var small = new Bounds(570, 10, 831, 60);

            var fixedOnly = Assert.Throws<ArgumentException>(() => SheetBlocks.Stack(small, new[] { new SheetBlock("a", "A", 30), new SheetBlock("b", "B", 20.25) }, 2));
            Assert.StartsWith("The blocks need 52.25 mm and the column has 50 mm.", fixedOnly.Message);

            // A filling block needs at least its label's band: 30 + 2 + 4 = 36 in a 35 mm column.
            var filling = Assert.Throws<ArgumentException>(() => SheetBlocks.Stack(new Bounds(570, 10, 831, 45), new[] { new SheetBlock("a", "A", 30), SheetBlock.Filling("k", "K") }, 2));
            Assert.StartsWith("The blocks need 36 mm and the column has 35 mm.", filling.Message);
        }

        [Fact]
        public void Stack_WithoutFilling_LeavesTheTopFree()
        {
            var boxes = SheetBlocks.Stack(Column, new[] { new SheetBlock("a", "A", 40), new SheetBlock("b", "B", 20) }, 2);

            Assert.Equal(new Bounds(570, 52, 831, 72), boxes[1].Box);
            Assert.True(boxes[1].Box.MaxY < Column.MaxY);
        }

        [Fact]
        public void OwnerOrder_BottomToTop()
        {
            Assert.Equal(new[] { "title", "code", "contractor", "contractor-designer", "owner-consultant", "owner-designer", "pmo",
                                 "project", "owner", "revisions", "references", "notes", "legend", "keyplan" },
                         SheetBlocks.OwnerOrder);
        }

        // ---- the frames -----------------------------------------------------------------------------------------

        [Fact]
        public void Frames_DrawEachBoxAndItsLabel()
        {
            var boxes = SheetBlocks.Stack(Column, new[] { new SheetBlock("a", "Owner's consultant", 30), new SheetBlock("b", "Notes", 20) }, 2);
            Layer layer = SheetBlocks.Frames("blocks", boxes);

            Assert.Equal("blocks", layer.Id);
            Assert.Equal(SheetRoles.TableBorder, layer.Role);
            IReadOnlyList<Polyline> frames = Lines(layer.Primitives);
            Assert.Equal(2, frames.Count);
            Assert.True(frames[0].Closed);
            Assert.Equal(new Bounds(570, 10, 831, 40), frames[0].Bounds);
            Assert.Equal(SheetRoles.TableBorder, frames[0].Stroke.Role);
            Assert.Equal(LineKind.Solid, frames[0].Stroke.Kind);
            Assert.Equal(0.5, frames[0].Stroke.Width);
            Assert.Equal(SizeUnit.Paper, frames[0].Stroke.Unit);

            Label label = Text(layer.Primitives, "OWNER'S CONSULTANT");
            Assert.Equal(570 + SheetBlocks.LabelInsetMm, label.Anchor.X, Digits);
            Assert.Equal(39.5, label.Anchor.Y, Digits);
            var page = SheetSize.A1.Paper;
            var measured = FontMeasure.OnPaper(label, new PaperTransform(page, 1, 1, page.Centre), SegoeUi());
            double top = frames[0].Bounds.MaxY;
            Assert.Equal(0.25, top - frames[0].Stroke.Width / 2 - measured.MaxY, Digits);
            Assert.True(measured.MinY > top - SheetBlocks.LabelBandMm);
            Assert.Equal(LabelAlignment.TopLeft, label.Alignment);
            Assert.Equal(SheetBlocks.LabelCapMm, label.Size, 9);
            Assert.Equal(SizeUnit.Paper, label.Unit);
            Assert.Equal(SheetRoles.BlockLabel, label.Role);
            Assert.Equal(0, label.Angle);
            Assert.False(label.Halo);
            Assert.Equal("NOTES", Text(layer.Primitives, "NOTES").Text);

            Assert.Equal(4, SheetBlocks.LabelBandMm);
            Assert.Equal(1.8, SheetBlocks.LabelCapMm);
            Assert.Equal(1.5, SheetBlocks.LabelInsetMm);
            Assert.Equal("drawing.sheet.label", SheetRoles.BlockLabel);
        }

        [Fact]
        public void Frames_BlockWithoutLabel_HasNoText()
        {
            var boxes = SheetBlocks.Stack(Column, new[] { new SheetBlock("title", null, 40), new SheetBlock("b", "  ", 20) }, 2);
            Layer layer = SheetBlocks.Frames("blocks", boxes);

            Assert.Empty(Labels(layer.Primitives));
            Assert.Equal(2, Lines(layer.Primitives).Count);
        }

        /// <summary>Each single-line field keeps its anchor, even when the smallest size cannot fit.</summary>
        [Theory]
        [InlineData("name", 144)]
        [InlineData("address", 144)]
        [InlineData("date", 18.5)]
        [InlineData("description", 71.5)]
        [InlineData("by", 13.5)]
        [InlineData("type", 91.5)]
        [InlineData("number", 55.5)]
        public void SingleLine(string field, double room)
        {
            var box = new Bounds(0, 0, 150, 40);
            Label Draw(string value, Func<string, double> width)
            {
                string At(string key) => field == key ? value : null;
                var row = new SheetRevision(null, At("date"), At("description"), At("by"), null, null);
                var labels = SheetBlockContent.Party(box, At("name"), null, At("address"), 0, width)
                    .Concat(SheetBlockContent.Revisions(box, new[] { row }, RevisionColumns.All, 1, width))
                    .Concat(SheetBlockContent.References(box, new[] { (At("type"), At("number")) }, width));
                return Assert.Single(labels.OfType<Label>(), l => l.Text.StartsWith("x"));
            }

            var normal = Draw("x", null);
            Assert.Equivalent(normal, Draw("x", HalfEm), strict: true);
            foreach (string br in new[] { "\r\n", "\r", "\n" })
                Assert.Equal("x y", Draw("x" + br + "y", HalfEm).Text);
            double width = 1.2 * room / normal.Em;
            var fit = Draw("x  x", s => s == "x  x" ? width : HalfEm(s));
            Assert.Equal("x  x", fit.Text);
            Assert.Equal(normal.Anchor, fit.Anchor);
            Assert.True(fit.Size >= 1.8);
            // Addresses already start at the floor.
            if (field != "address") Assert.True(fit.Size < normal.Size && width * fit.Em <= room);
            string longText = new string('x', 200);
            var overflow = Draw(longText, HalfEm);
            Assert.Equal(longText, overflow.Text);
            Assert.Equal(1.8, overflow.Size, 9);
            Assert.Equal(normal.Anchor, overflow.Anchor);
        }

        /// <summary>The standard revision description fits at full height with all three signatories.</summary>
        [Fact]
        public void RevisionDescription()
        {
            var font = SegoeUi();
            const string text = "REVISED AS PER CONSULTANT COMMENTS";
            var row = new SheetRevision("A", "2026-12-22", text, "AB", "CD", "EF");
            var table = SheetBlockContent.Revisions(new Bounds(0, 0, 150, 16), new[] { row }, RevisionColumns.All, 1,
                s => s.Sum(c => font.Advance(font.GlyphOf(c))) / (double)font.UnitsPerEm);
            var label = Text(table, text);
            Assert.Equal(2.5, label.Size, 9);
            var ink = Ink(label, font);
            Assert.True(ink.Left >= 32.75 && ink.Right <= 104.25);
        }

        [Fact]
        public void References_BodyMatchingHeaderKeepsBodySize()
        {
            var table = SheetBlockContent.References(Box, new[] { ("TYPE", "DOCUMENT NO.") });
            var types = Labels(table).Where(l => l.Text == "TYPE").OrderByDescending(l => l.Anchor.Y).ToList();
            Assert.Equal(2, types.Count);
            Assert.Equal(1.8, types[0].Size, Digits);
            Assert.Equal(2.5, types[1].Size, Digits);
        }

        // ---- revisions ------------------------------------------------------------------------------------------

        [Fact]
        public void Revisions_HeaderAtTheBottom_OldestAboveIt()
        {
            // 5 rows: the table is 36 mm tall, its bottom on the box's bottom; the header is the lowest row.
            Bounds box = Bottom(Box, SheetBlockContent.RevisionsHeightMm(5, 2));
            IReadOnlyList<Primitive> drawn = SheetBlockContent.Revisions(box, Revisions(2), RevisionColumns.All, 5);

            Assert.Equal(40, box.Height, Digits);
            Label rev = Text(drawn, "REV");
            Assert.Equal(103, rev.Anchor.Y, Digits);
            Assert.Equal(1.8, rev.Size, 9);
            Assert.Equal(576, rev.Anchor.X, Digits);

            // Revision 0 sits right above the header and later revisions stack upward, as the owner agreed.
            Label first = Text(drawn, "ISSUE 0"), newest = Text(drawn, "ISSUE 1");
            Assert.Equal(109, first.Anchor.Y, Digits);
            Assert.Equal(115, newest.Anchor.Y, Digits);
            Assert.Equal(2.5, first.Size, 9);
            Assert.Equal(SheetRoles.Text, first.Role);
        }

        [Fact]
        public void Revisions_ColumnsFollowTheChoice()
        {
            Bounds box = Bottom(Box, SheetBlockContent.RevisionsHeightMm(3, 1));

            var all = Labels(SheetBlockContent.Revisions(box, Revisions(1), RevisionColumns.All, 3)).Where(l => Math.Abs(l.Anchor.Y - 103) < 1e-9);
            Assert.Equal(new[] { "REV", "DATE", "DESCRIPTION", "BY", "CHK", "APP" }, all.Select(l => l.Text));

            var some = Labels(SheetBlockContent.Revisions(box, Revisions(1), RevisionColumns.Checked | RevisionColumns.Approved, 3))
                       .Where(l => Math.Abs(l.Anchor.Y - 103) < 1e-9).ToList();
            Assert.Equal(new[] { "REV", "DATE", "DESCRIPTION", "CHK", "APP" }, some.Select(l => l.Text));
            // REV 12, DATE 20, then DESCRIPTION takes 261 - 32 - 2 x 15 = 199.
            Assert.Equal(570 + 32 + 199 / 2.0, some[2].Anchor.X, Digits);
            Assert.Equal(570 + 231 + 7.5, some[3].Anchor.X, Digits);

            var none = Labels(SheetBlockContent.Revisions(box, Revisions(1), RevisionColumns.None, 3)).Where(l => Math.Abs(l.Anchor.Y - 103) < 1e-9);
            Assert.Equal(new[] { "REV", "DATE", "DESCRIPTION" }, none.Select(l => l.Text));
            Assert.DoesNotContain(Labels(SheetBlockContent.Revisions(box, Revisions(1), RevisionColumns.None, 3)), l => l.Text == "AB");
        }

        [Fact]
        public void Revisions_BlankRowsFillTheTop()
        {
            Bounds box = Bottom(Box, SheetBlockContent.RevisionsHeightMm(5, 1));
            IReadOnlyList<Primitive> drawn = SheetBlockContent.Revisions(box, Revisions(1), RevisionColumns.All, 5);

            // Nothing is written above the lowest body row, but every row is ruled.
            Assert.All(Labels(drawn), l => Assert.True(l.Anchor.Y <= 109 + 1e-9, l.Text));
            var horizontal = Lines(drawn).Where(p => !p.Closed && Math.Abs(p.Points[0].Y - p.Points[1].Y) < 1e-9).Select(p => p.Points[0].Y).OrderBy(y => y);
            Assert.Equal(new[] { 106.0, 112, 118, 124, 130 }, horizontal);
            Assert.Equal(new Bounds(570, 100, 831, 136), Lines(drawn).Single(p => p.Closed).Bounds);
        }

        [Fact]
        public void Revisions_MoreRevisionsThanRows_GrowsTheTable()
        {
            Assert.Equal(4 + 8 * 6, SheetBlockContent.RevisionsHeightMm(3, 7), Digits);
            Bounds box = Bottom(Box, SheetBlockContent.RevisionsHeightMm(3, 7));
            IReadOnlyList<Primitive> drawn = SheetBlockContent.Revisions(box, Revisions(7), RevisionColumns.All, 3);

            Assert.Equal(new Bounds(570, 100, 831, 148), Lines(drawn).Single(p => p.Closed).Bounds);
            Assert.Equal(145, Text(drawn, "ISSUE 6").Anchor.Y, Digits);
            Assert.Throws<ArgumentException>(() => SheetBlockContent.Revisions(Bottom(Box, 30), Revisions(7), RevisionColumns.All, 3));
        }

        /// <summary>Both columns require visible text.</summary>
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void LegendText(string blank)
        {
            Assert.ThrowsAny<ArgumentException>(() => new SheetLegendEntry(blank, "NUMBER"));
            Assert.ThrowsAny<ArgumentException>(() => new SheetLegendEntry("NO.", blank));
        }

        /// <summary>The legend shares the notes' baselines and type size.</summary>
        [Fact]
        public void Legend()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => SheetBlockContent.LegendHeightMm(0));
            foreach (var (count, height) in new[] { (1, 11.4), (2, 15.8), (12, 59.8), (13, 64.2) })
                Assert.Equal(height, SheetBlockContent.LegendHeightMm(count), 8);
            var entries = Enumerable.Range(1, 5).Select(i => new SheetLegendEntry("S" + i, "M" + i, i == 3)).ToArray();
            var box = Bottom(Box, SheetBlockContent.LegendHeightMm(entries.Length));
            Assert.Throws<ArgumentException>(() => SheetBlockContent.Legend(Bottom(Box, box.Height - 0.1), entries));
            var drawn = SheetBlockContent.Legend(box, entries);
            var notes = SheetBlockContent.Notes(box, entries.Select(e => e.Meaning).ToArray());
            Assert.Equal(10, Labels(drawn).Count());
            foreach (var entry in entries)
            {
                var note = Text(notes, entry.Meaning);
                foreach (var label in new[] { Text(drawn, entry.Symbol), Text(drawn, entry.Meaning) })
                {
                    double inset = label.Text == entry.Meaning ? 26 : entry.Level ? 7 : 3;
                    Assert.Equal(new Point2(box.MinX + inset, note.Anchor.Y), label.Anchor);
                    Assert.Equal(note.Em, label.Em);
                    Assert.Equal(LabelAlignment.BottomLeft, label.Alignment);
                    Assert.Equal(SheetRoles.Text, label.Role);
                }
            }
            var triangle = Assert.Single(Lines(drawn));
            Assert.True(triangle.Closed);
            Assert.Equal(SheetRoles.TableRule, triangle.Stroke.Role);
            Label level = Text(drawn, "S3");
            double x = box.MinX, y = level.Anchor.Y + Label.DescentPerEm * level.Em;
            Assert.Equal(new[] { new Point2(x + 4.1, y), new Point2(x + 3, y + 2), new Point2(x + 5.2, y + 2) }, triangle.Points);
        }

        // ---- references, notes, party, title block, code --------------------------------------------------------

        [Fact]
        public void References_HeaderAtTheTop_TwoColumns()
        {
            var refs = new List<(string Type, string Number)> { ("GENERAL ARRANGEMENT", "GA-000"), ("GEOTECHNICAL REPORT", "GI-000") };
            Assert.Equal(4 + 3 * 5.5, SheetBlockContent.ReferencesHeightMm(2), Digits);
            Bounds box = Bottom(Box, SheetBlockContent.ReferencesHeightMm(2));
            IReadOnlyList<Primitive> drawn = SheetBlockContent.References(box, refs);

            double top = box.MaxY - 4;
            Label type = Text(drawn, "TYPE"), number = Text(drawn, "DOCUMENT NO.");
            Assert.Equal(top - 2.75, type.Anchor.Y, Digits);
            Assert.Equal(570 + 261 * 0.62 / 2, type.Anchor.X, Digits);
            Assert.Equal(570 + 261 * 0.62 + 261 * 0.38 / 2, number.Anchor.X, Digits);
            Assert.Equal(top - 5.5 - 2.75, Text(drawn, "GENERAL ARRANGEMENT").Anchor.Y, Digits);
            Assert.Equal(top - 11 - 2.75, Text(drawn, "GI-000").Anchor.Y, Digits);
            Assert.Equal(new Bounds(570, box.MinY, 831, top), Lines(drawn).Single(p => p.Closed).Bounds);
        }

        [Fact]
        public void Notes_NumberedAndContinuationLinesUnnumbered()
        {
            var notes = new[] { "ALL DIMENSIONS ARE IN mm.", "LAPS: LONGITUDINAL 40d,", "   RINGS 40d.", "", "CUT LENGTHS ARE ROUNDED UP." };
            Assert.Equal(4 + 3 + 5 * 4.4, SheetBlockContent.NotesHeightMm(5), Digits);
            Bounds box = Bottom(Box, SheetBlockContent.NotesHeightMm(5));
            IReadOnlyList<Primitive> drawn = SheetBlockContent.Notes(box, notes);

            double y0 = box.MaxY - 8;
            Assert.Equal(new[] { "1.", "ALL DIMENSIONS ARE IN mm.", "2.", "LAPS: LONGITUDINAL 40d,", "RINGS 40d.", "3.", "CUT LENGTHS ARE ROUNDED UP." },
                         Labels(drawn).Select(l => l.Text));
            Label one = Text(drawn, "1."), first = Text(drawn, "ALL DIMENSIONS ARE IN mm.");
            Assert.Equal(573, one.Anchor.X, Digits);
            Assert.Equal(579, first.Anchor.X, Digits);
            Assert.Equal(y0, first.Anchor.Y, Digits);
            Assert.Equal(2.5, first.Size, 9);
            Assert.Equal(LabelAlignment.BottomLeft, first.Alignment);
            Assert.Equal(y0 - 2 * 4.4, Text(drawn, "RINGS 40d.").Anchor.Y, Digits);
            Assert.Equal(579, Text(drawn, "RINGS 40d.").Anchor.X, Digits);
            Assert.Equal(y0 - 4 * 4.4, Text(drawn, "3.").Anchor.Y, Digits);
        }

        [Fact]
        public void Party_ReservesTheLogoBand_AndCentresItsLines()
        {
            Assert.Equal(4 + 10 + 3 * 3.6 + 1.5, SheetBlockContent.PartyHeightMm(), Digits);
            Bounds box = Bottom(Box, SheetBlockContent.PartyHeightMm());
            IReadOnlyList<Primitive> drawn = SheetBlockContent.Party(box, "CONTRACTOR A JV", "مقاول", "ADDRESS · CITY", 2);

            double top = box.MaxY - 4, cx = 570 + 261 / 2.0;
            Assert.Equal(3, drawn.Count);
            Assert.All(drawn, p => Assert.True(p.Bounds.MaxY <= top - SheetBlockContent.LogoHeightMm));
            Label en = Text(drawn, "CONTRACTOR A JV"), ar = Text(drawn, "مقاول"), address = Text(drawn, "ADDRESS · CITY");
            Assert.Equal(cx, en.Anchor.X, Digits);
            Assert.Equal(top - 13, en.Anchor.Y, Digits);
            Assert.Equal(2.5, en.Size, 9);
            Assert.Equal(top - 16.6, ar.Anchor.Y, Digits);
            Assert.Equal(2.5, ar.Size, 9);
            Assert.Equal(top - 20.2, address.Anchor.Y, Digits);
            Assert.Equal(1.8, address.Size, 9);
            Assert.All(Labels(drawn), l => Assert.Equal(LabelAlignment.BottomCentre, l.Alignment));

            // Two logos, 34 mm wide and 5 apart, centred in the band.
            IReadOnlyList<Bounds> slots = SheetBlockContent.PartyLogoSlots(box, 2);
            Assert.Equal(new Bounds(cx - 36.5, top - 9, cx - 2.5, top), slots[0]);
            Assert.Equal(new Bounds(cx + 2.5, top - 9, cx + 36.5, top), slots[1]);
            Assert.Equal(new[] { 9.0, 34, 5 }, new[] { SheetBlockContent.LogoHeightMm, SheetBlockContent.LogoWidthMm, SheetBlockContent.LogoGapMm });
        }

        [Fact]
        public void Party_BlankLine_IsLeftOut()
        {
            Bounds box = Bottom(Box, SheetBlockContent.PartyHeightMm());
            IReadOnlyList<Primitive> drawn = SheetBlockContent.Party(box, "OWNER", " ", null, 1);

            Assert.Equal("OWNER", Assert.IsType<Label>(Assert.Single(drawn)).Text);
            Assert.Empty(SheetBlockContent.Party(box, null, "", "  ", 0));
        }

        /// <summary>Check the original short label and every fitted line on paper.</summary>
        [Theory]
        [InlineData("PILE WORKS", 1)]
        [InlineData(NameFitTests.Case, 2)]
        [InlineData(NameFitTests.Long, 3)]
        public void Project_Fits(string name, int count)
        {
            var box = new Bounds(681, 100, 831, 122);
            var font = SegoeUi();
            double Width(string s) => s.Sum(c => font.Advance(font.GlyphOf(c))) / (double)font.UnitsPerEm;
            var drawn = SheetBlockContent.Project(box, name, null, null, Width);
            Assert.Equal(count, drawn.Count);
            if (count == 1) Assert.Equivalent(SheetBlockContent.Project(box, name, null, null), drawn, strict: true);
            for (int i = 0; i < count; i++)
            {
                var label = Assert.IsType<Label>(drawn[i]);
                Assert.Equal(LabelAlignment.BottomCentre, label.Alignment);
                Assert.Equal(756, label.Anchor.X);
                Assert.Equal(SizeUnit.Paper, label.Unit);
                Assert.InRange(label.Size, 1.8, 5);
                if (count == 1) Assert.Equal(5, label.Size, Digits);
                Assert.Equal(110 + (count - 2 - 2 * i) * .665 * label.Em, label.Anchor.Y, Digits);
                var ink = Ink(label, font);
                Assert.True(ink.Left >= 684 && ink.Right <= 828 && ink.CapTop <= 118 && ink.BoxFoot >= 100);
            }
        }

        /// <summary>A name that has to shrink stays 3 mm clear of the block's sides, and inside its height.</summary>
        [Theory]
        [InlineData(1.2)]
        [InlineData(1.4)]
        [InlineData(2)]
        public void Project_Shrinks_InsideItsBlock(double times)
        {
            var box = new Bounds(681, 100, 831, 122);
            var font = SegoeUi();
            double Width(string s) => s.Sum(c => font.Advance(font.GlyphOf(c))) / (double)font.UnitsPerEm;
            string[] words = (NameFitTests.Long + " " + NameFitTests.Long).Split(' ');
            string name = string.Join(" ", words.Take((int)(words.Length / 2 * times)));
            var drawn = SheetBlockContent.Project(box, name, null, null, Width).Cast<Label>().ToArray();
            Assert.Equal(name, string.Join(" ", drawn.Select(l => l.Text)));
            Assert.All(drawn, label =>
            {
                Assert.True(label.Size < 5);
                var ink = Ink(label, font);
                Assert.True(ink.Left >= 684 && ink.Right <= 828 && ink.CapTop <= 118 && ink.BoxFoot >= 100, label.Text);
            });
        }

        /// <summary>With a name in Arabic, or a third line, the English name keeps its one line and place.</summary>
        [Theory]
        [InlineData("\u0645\u0634\u0631\u0648\u0639", null)]
        [InlineData(null, "Phase 2")]
        public void Project_WithOtherLines_PrintsAsBefore(string arabic, string line)
        {
            var box = new Bounds(681, 100, 831, 122);
            Assert.Equivalent(SheetBlockContent.Project(box, NameFitTests.Long, arabic, line),
                              SheetBlockContent.Project(box, NameFitTests.Long, arabic, line, s => s.Length * .5), strict: true);
        }

        [Fact]
        public void Project_CentresItsLines()
        {
            Assert.Equal(22, SheetBlockContent.ProjectHeightMm());
            Bounds box = Bottom(Box, 22);
            IReadOnlyList<Primitive> drawn = SheetBlockContent.Project(box, "PROJECT", "مشروع", "PROJECT NO. 1");

            double top = box.MaxY - 4;
            Assert.Equal(new[] { top - 5.5, top - 11, top - 15.8 }, Labels(drawn).Select(l => Math.Round(l.Anchor.Y, 9)));
            Assert.Equal(new[] { 3.5, 2.5, 1.8 }, Labels(drawn).Select(l => Math.Round(l.Size, 9)));
        }

        [Fact]
        public void TitleBlock_ThreeRows_AsTheExample()
        {
            Assert.Equal(40, SheetBlockContent.TitleBlockHeightMm());
            Bounds box = Bottom(Box, 40);
            IReadOnlyList<Primitive> drawn = SheetBlockContent.TitleBlock(box, "PILE TYPE P1", "24 PILES", "AB", "CD", "EF", "2026-12-20",
                                                                          "PRJ-ORG-Z1-ST-DR-P1-0002", "AS SHOWN", "2 OF 3");
            double top = box.MaxY, cx = 570 + 130.5, q = 261 / 4.0;

            Label drawing = Text(drawn, "DRAWING");
            Assert.Equal(SheetRoles.BlockLabel, drawing.Role);
            Assert.Equal(LabelAlignment.TopLeft, drawing.Alignment);
            Assert.Equal(1.7, drawing.Em, 9);
            Assert.Equal(571.5, drawing.Anchor.X, Digits);
            Assert.Equal(top - 1, drawing.Anchor.Y, Digits);

            Label title = Text(drawn, "PILE TYPE P1"), subtitle = Text(drawn, "24 PILES");
            Assert.Equal(cx, title.Anchor.X, Digits);
            Assert.Equal(top - 8.6, title.Anchor.Y, Digits);
            Assert.Equal(3.6, title.Em, 9);
            Assert.Equal(top - 13.4, subtitle.Anchor.Y, Digits);
            Assert.Equal(2.1, subtitle.Em, 9);

            // Row 2: four quarters, 10 mm tall.
            Assert.Equal(new[] { "DRAWN", "REVIEWED", "APPROVED", "DATE" },
                         Labels(drawn).Where(l => Math.Abs(l.Anchor.Y - (top - 17)) < 1e-9).Select(l => l.Text));
            Label date = Text(drawn, "2026-12-20");
            Assert.Equal(570 + 3.5 * q, date.Anchor.X, Digits);
            Assert.Equal(top - 26 + 2.4, date.Anchor.Y, Digits);

            // Row 3: the number on half, scale and sheet a quarter each, 14 mm tall.
            Label number = Text(drawn, "PRJ-ORG-Z1-ST-DR-P1-0002"), scale = Text(drawn, "AS SHOWN"), sheet = Text(drawn, "2 OF 3");
            Assert.Equal(570 + q, number.Anchor.X, Digits);
            Assert.Equal(4.2, number.Em, 9);
            Assert.Equal(top - 40 + 2.4, number.Anchor.Y, Digits);
            Assert.Equal(570 + 2.5 * q, scale.Anchor.X, Digits);
            Assert.Equal(3, scale.Em, 9);
            Assert.Equal(570 + 3.5 * q, sheet.Anchor.X, Digits);
            Assert.Equal(new[] { "DRAWING NUMBER", "SCALE", "SHEET" },
                         Labels(drawn).Where(l => Math.Abs(l.Anchor.Y - (top - 27)) < 1e-9).Select(l => l.Text));

            var horizontal = Lines(drawn).Where(p => Math.Abs(p.Points[0].Y - p.Points[1].Y) < 1e-9).Select(p => p.Points[0].Y).OrderBy(y => y);
            Assert.Equal(new[] { top - 26, top - 16 }, horizontal);
            Assert.All(Lines(drawn), p => Assert.Equal(SheetRoles.TableRule, p.Stroke.Role));
        }

        [Fact]
        public void Code_EqualColumns()
        {
            Assert.Equal(16, SheetBlockContent.CodeHeightMm());
            Bounds box = Bottom(Box, 16);
            var fields = new List<(string Label, string Value)> { ("PROJECT", "PRJ"), ("ZONE", "Z1"), ("DISCIPLINE", "ST") };
            IReadOnlyList<Primitive> drawn = SheetBlockContent.Code(box, fields);

            Label zone = Text(drawn, "ZONE"), z1 = Text(drawn, "Z1");
            Assert.Equal(570 + 1.5 * 87, zone.Anchor.X, Digits);
            Assert.Equal(1.8, zone.Size, 9);
            Assert.Equal(SheetRoles.BlockLabel, zone.Role);
            Assert.Equal(570 + 1.5 * 87, z1.Anchor.X, Digits);
            Assert.Equal(2.5, z1.Size, 9);
            Assert.Equal(SheetRoles.Text, z1.Role);
            Assert.True(z1.Anchor.Y < zone.Anchor.Y);

            var vertical = Lines(drawn).Where(p => Math.Abs(p.Points[0].X - p.Points[1].X) < 1e-9).Select(p => p.Points[0].X).OrderBy(x => x);
            Assert.Equal(new[] { 657.0, 744 }, vertical);
        }

        [Fact]
        public void DefaultHeights_AsTheExample()
        {
            Assert.Equal(40, SheetBlockContent.TitleBlockHeightMm(), Digits);
            Assert.Equal(16, SheetBlockContent.CodeHeightMm(), Digits);
            Assert.Equal(26.3, SheetBlockContent.PartyHeightMm(), Digits);
            Assert.Equal(22, SheetBlockContent.ProjectHeightMm(), Digits);
            Assert.Equal(40, SheetBlockContent.RevisionsHeightMm(5, 1), Digits);
            Assert.Equal(31.5, SheetBlockContent.ReferencesHeightMm(4), Digits);
            Assert.Equal(64.2, SheetBlockContent.NotesHeightMm(13), Digits);
        }

        [Fact]
        public void EveryPrimitive_InsideItsBox()
        {
            List<SheetBlock> blocks = ExampleBlocks();
            var boxes = SheetBlocks.Stack(Column, blocks, SheetBlocks.GapMm).ToDictionary(b => b.Block.Id, b => b.Box);
            var notes = Enumerable.Range(1, 13).Select(i => (i % 4 == 0 ? "   " : "") + "NOTE " + i).ToList();

            var drawn = new Dictionary<string, IReadOnlyList<Primitive>>
            {
                ["title"] = SheetBlockContent.TitleBlock(boxes["title"], "T", "S", "AB", "CD", "EF", "2026-12-20", "N", "AS SHOWN", "1 OF 1"),
                ["code"] = SheetBlockContent.Code(boxes["code"], new List<(string, string)> { ("PROJECT", "PRJ"), ("ZONE", "Z1"), ("NUMBER", "0002") }),
                ["contractor"] = SheetBlockContent.Party(boxes["contractor"], "EN", "AR", "ADDRESS", 2),
                ["project"] = SheetBlockContent.Project(boxes["project"], "EN", "AR", "LINE"),
                ["revisions"] = SheetBlockContent.Revisions(boxes["revisions"], Revisions(1), RevisionColumns.All, 5),
                ["references"] = SheetBlockContent.References(boxes["references"], Enumerable.Range(1, 4).Select(i => ("TYPE " + i, "NO " + i)).ToList()),
                ["notes"] = SheetBlockContent.Notes(boxes["notes"], notes),
            };

            foreach (var block in drawn)
            {
                Assert.NotEmpty(block.Value);
                // A hair's tolerance: a box's edges and its content's are sums of the same numbers in another order.
                Bounds box = boxes[block.Key].Inflate(1e-9, 1e-9);
                foreach (Primitive p in block.Value)
                    Assert.True(box.Contains(p.Bounds), block.Key + ": " + p.Bounds + " outside " + box);
            }

            foreach (Bounds slot in SheetBlockContent.PartyLogoSlots(boxes["contractor"], 2))
                Assert.True(boxes["contractor"].Contains(slot));

            Layer frames = SheetBlocks.Frames("blocks", SheetBlocks.Stack(Column, blocks, SheetBlocks.GapMm));
            Assert.True(Column.Inflate(1e-9, 1e-9).Contains(frames.Bounds));

            var font = SegoeUi();
            var page = SheetSize.A1.Paper;
            var paper = new PaperTransform(page, 1, 1, page.Centre);
            foreach (var block in drawn.Where(b => b.Key != "title"))
            {
                var box = boxes[block.Key].Inflate(1e-9, 1e-9);
                var heading = Labels(frames.Primitives).Single(l => box.Contains(l.Anchor));
                var seen = new List<Bounds>();
                foreach (var label in Labels(block.Value).Prepend(heading))
                {
                    Assert.Equal(SizeUnit.Paper, label.Unit);
                    var ink = FontMeasure.OnPaper(label, paper, font, fromCapitals: true);
                    Assert.True(box.Contains(ink), label.Text);
                    if (label != heading) Assert.True(ink.MaxY < seen[0].MinY, label.Text);
                    Assert.DoesNotContain(seen, b => b.MinX < ink.MaxX && ink.MinX < b.MaxX && b.MinY < ink.MaxY && ink.MinY < b.MaxY);
                    seen.Add(ink);
                }
            }
        }

        [Fact]
        public void PrintPalette_PrintsTheBlockLabelGray()
        {
            DrawingPalette print = PrintPalette.Colours();

            Assert.True(print.Names(SheetRoles.BlockLabel));
            Assert.Equal(Color.FromArgb(255, 0x77, 0x77, 0x77).ToArgb(), print.Of(SheetRoles.BlockLabel).ToArgb());
            Assert.Equal(Color.Black.ToArgb(), print.Of(SheetRoles.Text).ToArgb());
            Assert.Equal(PrintPalette.ThinMm, PrintPalette.WeightMm(SheetRoles.BlockLabel));
        }

        // ---- the gate's gaps (#1269 tests verdict) --------------------------------------------------------------

        [Fact]
        public void Stack_FillingBlockInTheMiddle_TakesWhatIsLeft()
        {
            // 574 less 40, 30 and two gaps: 500, and the block above it ends on its own height.
            var boxes = SheetBlocks.Stack(Column, new[] { new SheetBlock("a", "A", 40), SheetBlock.Filling("k", "K"), new SheetBlock("c", "C", 30) }, 2);

            Assert.Equal(new Bounds(570, 52, 831, 552), boxes[1].Box);
            Assert.Equal(new Bounds(570, 554, 831, 584), boxes[2].Box);
        }

        [Fact]
        public void Stack_LastFillingBlock_EndsExactlyOnTheColumnTop()
        {
            // 10.1 + 0.1 + 0.1 + (573.9 - 0.2) falls a rounding short of 584: the filling block still ends on 584.
            var column = new Bounds(570, 10.1, 831, 584);
            var boxes = SheetBlocks.Stack(column, new[] { new SheetBlock("a", "A", 0.1), SheetBlock.Filling("k", "K") }, 0.1);

            Assert.Equal(584, boxes[1].Box.MaxY);
        }

        [Fact]
        public void Stack_ExactFit_IsTakenAndStaysInTheColumn()
        {
            // 40 + 2 + 20 fill a 62 mm column to the millimetre.
            var exact = SheetBlocks.Stack(new Bounds(570, 10, 831, 72), new[] { new SheetBlock("a", "A", 40), new SheetBlock("b", "B", 20) }, 2);
            Assert.Equal(72, exact[1].Box.MaxY);

            // 0.1 + 0.2 is a rounding over 0.3: taken, and the top block is held to the column's top.
            var rounded = SheetBlocks.Stack(new Bounds(0, 0, 1, 0.3), new[] { new SheetBlock("a", "A", 0.1), new SheetBlock("b", "B", 0.2) }, 0);
            Assert.Equal(0.3, rounded[1].Box.MaxY);
        }

        [Fact]
        public void Stack_RefusesAColumnWithNoHeight()
        {
            var flat = Assert.Throws<ArgumentException>(() => SheetBlocks.Stack(new Bounds(570, 10, 831, 10), new[] { new SheetBlock("a", "A", 10) }, 2));
            Assert.StartsWith("The column has a width and a height.", flat.Message);
            Assert.Throws<ArgumentException>(() => SheetBlocks.Stack(new Bounds(570, 10, 831, 10), new SheetBlock[0], 2));
        }

        [Fact]
        public void Frames_CornersInOrder_AndRefusals()
        {
            var boxes = SheetBlocks.Stack(Column, new[] { new SheetBlock("a", "A", 30) }, 2);
            Polyline frame = Lines(SheetBlocks.Frames("blocks", boxes).Primitives).Single();

            Assert.Equal(new[] { new Point2(570, 10), new Point2(831, 10), new Point2(831, 40), new Point2(570, 40) }, frame.Points);

            Assert.Throws<ArgumentException>(() => SheetBlocks.Frames("blocks", new[] { ((SheetBlock)null, Box) }));
            Assert.Throws<ArgumentException>(() => SheetBlocks.Frames("blocks", new[] { (new SheetBlock("a", "A", 10), Bounds.Empty) }));
        }

        [Fact]
        public void Revisions_EachValueInItsColumn()
        {
            Bounds box = Bottom(Box, SheetBlockContent.RevisionsHeightMm(1, 1));
            IReadOnlyList<Primitive> drawn = SheetBlockContent.Revisions(box, Revisions(1), RevisionColumns.All, 1);

            // REV 12, DATE 20, DESCRIPTION 261 - 77 = 184, then BY, CHK and APP 15 each; revision 0's row is 106 to 112.
            var expected = new[] { ("0", 576.0), ("2026-12-20", 592), ("ISSUE 0", 694), ("AB", 793.5), ("CD", 808.5), ("EF", 823.5) };
            foreach ((string text, double x) in expected)
            {
                Label value = Text(drawn, text);
                Assert.Equal(x, value.Anchor.X, Digits);
                Assert.Equal(109, value.Anchor.Y, Digits);
                Assert.Equal(SheetRoles.Text, value.Role);
            }
        }

        [Fact]
        public void Revisions_Refusals()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => SheetBlockContent.RevisionsHeightMm(-1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => SheetBlockContent.RevisionsHeightMm(0, -1));
            Bounds box = Bottom(Box, SheetBlockContent.RevisionsHeightMm(3, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => SheetBlockContent.Revisions(box, Revisions(1), RevisionColumns.All, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => SheetBlockContent.Revisions(box, Revisions(1), (RevisionColumns)8, 3));

            // REV, DATE and three person columns take all of a 77 mm box.
            var narrow = Assert.Throws<ArgumentException>(() => SheetBlockContent.Revisions(new Bounds(570, 100, 647, 200), Revisions(1), RevisionColumns.All, 3));
            Assert.StartsWith("The revision table needs more than 77 mm and the block is 77 mm wide.", narrow.Message);
        }

        [Fact]
        public void References_HeaderAt19_BodyAt21_AndRefusals()
        {
            var refs = new List<(string Type, string Number)> { ("GENERAL ARRANGEMENT", "GA-000") };
            Bounds box = Bottom(Box, SheetBlockContent.ReferencesHeightMm(1));
            IReadOnlyList<Primitive> drawn = SheetBlockContent.References(box, refs);

            Assert.Equal(1.8, Text(drawn, "TYPE").Size, 9);
            Assert.Equal(1.8, Text(drawn, "DOCUMENT NO.").Size, 9);
            Assert.Equal(2.5, Text(drawn, "GA-000").Size, 9);

            Assert.Throws<ArgumentOutOfRangeException>(() => SheetBlockContent.ReferencesHeightMm(-1));
            Assert.Throws<ArgumentException>(() => SheetBlockContent.References(Bottom(Box, SheetBlockContent.ReferencesHeightMm(1) - 0.1), refs));
        }

        [Fact]
        public void Notes_NumbersAndText_InkAt22_AndRefusals()
        {
            var notes = new[] { "ONE", "TWO" };
            Bounds box = Bottom(Box, SheetBlockContent.NotesHeightMm(2));
            IReadOnlyList<Primitive> drawn = SheetBlockContent.Notes(box, notes);

            Assert.All(Labels(drawn), l =>
            {
                Assert.Equal(2.5, l.Size, 9);
                Assert.Equal(SheetRoles.Text, l.Role);
            });

            Assert.Throws<ArgumentOutOfRangeException>(() => SheetBlockContent.NotesHeightMm(-1));
            Assert.Throws<ArgumentException>(() => SheetBlockContent.Notes(Bottom(Box, SheetBlockContent.NotesHeightMm(2) - 0.1), notes));
        }

        [Fact]
        public void Party_InkAndCentre_AndRefusals()
        {
            Bounds box = Bottom(Box, SheetBlockContent.PartyHeightMm());
            IReadOnlyList<Primitive> drawn = SheetBlockContent.Party(box, "CONTRACTOR A JV", "مقاول", "ADDRESS · CITY", 2);

            Assert.All(Labels(drawn), l =>
            {
                Assert.Equal(SheetRoles.Text, l.Role);
                Assert.Equal(570 + 261 / 2.0, l.Anchor.X, Digits);
            });

            // Too low, two logos (73 mm) in a 70 mm box, and a negative count: Party refuses them as its slots do.
            Bounds low = Bottom(Box, SheetBlockContent.PartyHeightMm() - 0.1), narrow = new Bounds(570, 100, 640, 100 + SheetBlockContent.PartyHeightMm());
            Assert.Throws<ArgumentException>(() => SheetBlockContent.Party(low, "A", "B", "C", 0));
            Assert.Throws<ArgumentException>(() => SheetBlockContent.Party(narrow, "A", "B", "C", 2));
            Assert.Throws<ArgumentOutOfRangeException>(() => SheetBlockContent.Party(box, "A", "B", "C", -1));
            Assert.Throws<ArgumentException>(() => SheetBlockContent.PartyLogoSlots(low, 0));
            var wide = Assert.Throws<ArgumentException>(() => SheetBlockContent.PartyLogoSlots(narrow, 2));
            Assert.StartsWith("2 logos need 73 mm and the block is 70 mm wide.", wide.Message);
            // The count is refused by name, not by a list's capacity further on.
            Assert.Equal("logoCount", Assert.Throws<ArgumentOutOfRangeException>(() => SheetBlockContent.PartyLogoSlots(box, -1)).ParamName);
        }

        [Fact]
        public void Project_EveryLineCentredInInk_AndRefusals()
        {
            Bounds box = Bottom(Box, 22);
            IReadOnlyList<Primitive> drawn = SheetBlockContent.Project(box, "PROJECT", "مشروع", "PROJECT NO. 1");

            Assert.Equal(3, Labels(drawn).Count);
            Assert.All(Labels(drawn), l =>
            {
                Assert.Equal(570 + 261 / 2.0, l.Anchor.X, Digits);
                Assert.Equal(LabelAlignment.BottomCentre, l.Alignment);
                Assert.Equal(SheetRoles.Text, l.Role);
            });

            Assert.Throws<ArgumentException>(() => SheetBlockContent.Project(Bottom(Box, 21.9), "A", "B", "C"));
            // A box with no width is refused before its height is read.
            var flat = Assert.Throws<ArgumentException>(() => SheetBlockContent.Project(new Bounds(570, 100, 570, 200), "A", "B", "C"));
            Assert.StartsWith("The block's box has a width and a height.", flat.Message);
        }

        [Fact]
        public void Code_RulesAndTextWhereTheExamplePutsThem()
        {
            Bounds box = Bottom(Box, 16);
            var fields = new List<(string Label, string Value)> { ("PROJECT", "PRJ"), ("ZONE", "Z1"), ("DISCIPLINE", "ST") };
            IReadOnlyList<Primitive> drawn = SheetBlockContent.Code(box, fields);

            // The band ends at 112: a rule under it, and the column rules from it down to the box's foot.
            var rules = Lines(drawn).Select(p => string.Join(" ", p.Points.Select(pt => pt.X + "," + pt.Y))).ToList();
            Assert.Equal(new[] { "570,112 831,112", "657,112 657,100", "744,112 744,100" }, rules);
            Assert.All(Lines(drawn), p =>
            {
                Assert.Equal(0.25, p.Stroke.Width);
                Assert.Equal(SizeUnit.Paper, p.Stroke.Unit);
            });
            Assert.Equal(112 - 3.2, Text(drawn, "ZONE").Anchor.Y, Digits);
            Assert.Equal(112 - 9, Text(drawn, "Z1").Anchor.Y, Digits);

            Assert.Empty(SheetBlockContent.Code(box, new List<(string, string)>()));
            Assert.Throws<ArgumentException>(() => SheetBlockContent.Code(Bottom(Box, 15.9), fields));
        }

        [Fact]
        public void TitleBlock_EveryRuleAndValue_AsTheExample()
        {
            Bounds box = Bottom(Box, 40);
            IReadOnlyList<Primitive> drawn = SheetBlockContent.TitleBlock(box, "PILE TYPE P1", "24 PILES", "AB", "CD", "EF", "2026-12-20",
                                                                          "PRJ-ORG-Z1-ST-DR-P1-0002", "AS SHOWN", "2 OF 3");
            double top = box.MaxY, q = 261 / 4.0;

            // Row 2 parted in quarters (124 to 114), row 3 at its half and three quarters (114 to 100).
            var vertical = Lines(drawn).Where(p => Math.Abs(p.Points[0].X - p.Points[1].X) < 1e-9)
                                       .Select(p => (Math.Round(p.Points[0].X, 9), Math.Round(p.Points[0].Y, 9), Math.Round(p.Points[1].Y, 9)))
                                       .OrderBy(s => s.Item2).ThenBy(s => s.Item1);
            Assert.Equal(new[]
            {
                (Math.Round(570 + 2 * q, 9), top - 26, top - 40), (Math.Round(570 + 3 * q, 9), top - 26, top - 40),
                (Math.Round(570 + q, 9), top - 16, top - 26), (Math.Round(570 + 2 * q, 9), top - 16, top - 26), (Math.Round(570 + 3 * q, 9), top - 16, top - 26),
            }, vertical);
            Assert.All(Lines(drawn), p => Assert.Equal(0.25, p.Stroke.Width));

            Assert.Equal(570 + 130.5, Text(drawn, "24 PILES").Anchor.X, Digits);
            foreach (string value in new[] { "AB", "CD", "EF", "2026-12-20" })
                Assert.Equal(2.6, Text(drawn, value).Em, 9);
            Assert.Equal(3, Text(drawn, "2 OF 3").Em, 9);
            foreach (string value in new[] { "PILE TYPE P1", "24 PILES", "AB", "CD", "EF", "2026-12-20", "PRJ-ORG-Z1-ST-DR-P1-0002", "AS SHOWN", "2 OF 3" })
                Assert.Equal(SheetRoles.Text, Text(drawn, value).Role);

            Assert.Throws<ArgumentException>(() => SheetBlockContent.TitleBlock(Bottom(Box, 39.9), "T", "S", "A", "B", "C", "D", "N", "SC", "SH"));
        }

        // ---- the five-row title block (#1557) -------------------------------------------------------------------

        // The blocks column is 150 mm wide (#1106 -7902054322); the values are CS-02's, as #1557's page draws them.
        private static readonly Bounds IsoBox = new Bounds(600, 100, 750, 160);

        private static IReadOnlyList<Primitive> Iso(Bounds box, string legalOwner = "[CONTRACTOR]")
            => SheetBlockContent.IsoTitleBlock(box, legalOwner, "REINFORCEMENT SHOP DRAWING", "PILE TYPE P1",
                                               "24 PILES · DIAMETER 1,200 · ELEVATION AND SECTIONS", "[AB]", "[CD]", "[EF]",
                                               "AS SHOWN", "A1", "mm / m", "2 OF 3", "RX-CS-P1-02", "0", "2026-12-22");

        // Each text of the block: its cell (left, right, top, foot), and its capitals' height by role (#1469, option A).
        private static readonly (string Text, double Left, double Right, double Top, double Foot, double Cap)[] IsoTexts =
        {
            ("LEGAL OWNER", 600, 675, 160, 150, 1.8), ("[CONTRACTOR]", 600, 675, 160, 150, 2.5),
            ("DOCUMENT TYPE", 675, 750, 160, 150, 1.8), ("REINFORCEMENT SHOP DRAWING", 675, 750, 160, 150, 2.5),
            ("DRAWING TITLE", 600, 750, 150, 134, 1.8), ("PILE TYPE P1", 600, 750, 150, 134, 3.5),
            ("24 PILES · DIAMETER 1,200 · ELEVATION AND SECTIONS", 600, 750, 150, 134, 1.8),
            ("DRAWN", 600, 650, 134, 124, 1.8), ("[AB]", 600, 650, 134, 124, 2.5),
            ("REVIEWED", 650, 700, 134, 124, 1.8), ("[CD]", 650, 700, 134, 124, 2.5),
            ("APPROVED", 700, 750, 134, 124, 1.8), ("[EF]", 700, 750, 134, 124, 2.5),
            ("SCALE", 600, 637.5, 124, 114, 1.8), ("AS SHOWN", 600, 637.5, 124, 114, 2.5),
            ("SHEET SIZE", 637.5, 675, 124, 114, 1.8), ("A1", 637.5, 675, 124, 114, 2.5),
            ("UNITS", 675, 712.5, 124, 114, 1.8), ("mm / m", 675, 712.5, 124, 114, 2.5),
            ("SHEET", 712.5, 750, 124, 114, 1.8), ("2 OF 3", 712.5, 750, 124, 114, 2.5),
            ("DRAWING NO.", 600, 675, 114, 100, 1.8), ("RX-CS-P1-02", 600, 675, 114, 100, 3.5),
            ("REV.", 675, 693.75, 114, 100, 1.8), ("0", 675, 693.75, 114, 100, 3.5),
            ("DATE", 693.75, 750, 114, 100, 1.8), ("2026-12-22", 693.75, 750, 114, 100, 2.5),
        };

        private static bool IsName(Label label) => label.Role == SheetRoles.BlockLabel;

        private static TrueTypeFont SegoeUi()
            => new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));

        // Where a one-line label's ink lies as the PDF sets it: a box the font's ascent and descent tall, the capitals from
        // the baseline up, and what hangs under the baseline within the descent.
        private static (double Left, double Right, double Baseline, double CapTop, double BoxFoot) Ink(Label label, TrueTypeFont font)
        {
            double unit = label.Em / font.UnitsPerEm;
            Bounds page = SheetSize.A1.Paper;
            Bounds box = FontMeasure.OnPaper(label, new PaperTransform(page, 1, 1, page.Centre), font);
            double baseline = box.MinY - font.Descent * unit;
            return (box.MinX, box.MaxX, baseline, baseline + font.CapHeight * unit, box.MinY);
        }

        [Fact]
        public void IsoTitleBlock_FiveRows_AddUpTo60()
        {
            Assert.Equal(60, SheetBlockContent.IsoTitleBlockHeightMm());
            IReadOnlyList<Primitive> drawn = Iso(IsoBox);

            // The rows' rules, 10, 16, 10, 10 and 14 mm apart from the box's top.
            Assert.Equal(new[] { (150.0, 600.0, 750.0), (134, 600, 750), (124, 600, 750), (114, 600, 750) },
                         Lines(drawn).Where(p => p.Points[0].Y == p.Points[1].Y).Select(p => (p.Points[0].Y, p.Points[0].X, p.Points[1].X)));
            // The cells' rules, each its own row tall: a half; thirds; quarters; a half and an eighth.
            Assert.Equal(new[]
                         {
                             (675.0, 160.0, 150.0), (650, 134, 124), (700, 134, 124), (637.5, 124, 114), (675, 124, 114), (712.5, 124, 114),
                             (675, 114, 100), (693.75, 114, 100),
                         },
                         Lines(drawn).Where(p => p.Points[0].Y != p.Points[1].Y)
                                     .Select(p => (Math.Round(p.Points[0].X, 9), Math.Round(p.Points[0].Y, 9), Math.Round(p.Points[1].Y, 9))));
            Assert.All(Lines(drawn), p =>
            {
                Assert.Equal(SheetRoles.TableRule, p.Stroke.Role);
                Assert.Equal(0.25, p.Stroke.Width);
                Assert.Equal(SizeUnit.Paper, p.Stroke.Unit);
            });
        }

        [Fact]
        public void IsoTitleBlock_EachTextInItsCell()
        {
            IReadOnlyList<Primitive> drawn = Iso(IsoBox);

            Assert.Equal(IsoTexts.Select(e => e.Text).OrderBy(x => x, StringComparer.Ordinal),
                         Labels(drawn).Select(l => l.Text).OrderBy(x => x, StringComparer.Ordinal));
            foreach (var e in IsoTexts)
            {
                Label label = Text(drawn, e.Text);
                Assert.InRange(label.Anchor.Y, e.Foot, e.Top);
                Assert.Equal(SizeUnit.Paper, label.Unit);
                // A name comes right before its value: gray at its cell's top left; a value is ink, centred in its cell.
                if (e.Cap == 1.8 && e.Text != "24 PILES · DIAMETER 1,200 · ELEVATION AND SECTIONS")
                {
                    Assert.Equal((SheetRoles.BlockLabel, LabelAlignment.TopLeft), (label.Role, label.Alignment));
                    Assert.Equal(e.Left + 1.5, label.Anchor.X, Digits);
                    Assert.Equal(e.Top - 0.6, label.Anchor.Y, Digits);
                }
                else
                {
                    Assert.Equal((SheetRoles.Text, LabelAlignment.BottomCentre), (label.Role, label.Alignment));
                    Assert.Equal((e.Left + e.Right) / 2, label.Anchor.X, Digits);
                }
            }
        }

        [Fact]
        public void IsoTitleBlock_CapitalsAtTheOwnersSizes_NoneUnder18()
        {
            TrueTypeFont font = SegoeUi();
            IReadOnlyList<Label> labels = Labels(Iso(IsoBox));

            Assert.Equal(IsoTexts.Length, labels.Count);
            foreach (var e in IsoTexts)
            {
                var ink = Ink(labels.Single(l => l.Text == e.Text), font);
                Assert.Equal(e.Cap, ink.CapTop - ink.Baseline, Digits);
                Assert.True(ink.CapTop - ink.Baseline >= 1.8 - 1e-9, e.Text);
            }
        }

        [Fact]
        public void IsoTitleBlock_ValuesOnTheirRowsBaselines()
        {
            TrueTypeFont font = SegoeUi();
            IReadOnlyList<Primitive> drawn = Iso(IsoBox);

            // 2 mm over a 10 mm row's foot, 3.5 over the last row's; the title 9.7 and the supplementary title 13.4 under their row's top.
            var expected = new[]
            {
                ("[CONTRACTOR]", 152.0), ("REINFORCEMENT SHOP DRAWING", 152), ("PILE TYPE P1", 140.3),
                ("24 PILES · DIAMETER 1,200 · ELEVATION AND SECTIONS", 136.6), ("[AB]", 126), ("[CD]", 126), ("[EF]", 126),
                ("AS SHOWN", 116), ("A1", 116), ("mm / m", 116), ("2 OF 3", 116), ("RX-CS-P1-02", 103.5), ("0", 103.5), ("2026-12-22", 103.5),
            };
            foreach ((string text, double baseline) in expected)
                Assert.Equal(baseline, Ink(Text(drawn, text), font).Baseline, Digits);
        }

        [Fact]
        public void IsoTitleBlock_NoTextTouchesARuleOrAnother()
        {
            TrueTypeFont font = SegoeUi();
            IReadOnlyList<Primitive> drawn = Iso(IsoBox);
            Assert.NotEmpty(drawn);

            foreach (var cell in IsoTexts.GroupBy(e => (e.Left, e.Top)))
            {
                var inks = cell.Select(e => (Cell: e, Ink: Ink(Text(drawn, e.Text), font))).ToList();
                foreach (var (e, ink) in inks)
                {
                    Assert.True(ink.Left >= e.Left + 1 && ink.Right <= e.Right - 1, e.Text + " is wider than its cell");
                    Assert.True(ink.CapTop <= e.Top - 1 && ink.BoxFoot >= e.Foot + 1, e.Text + " leaves its cell");
                }
                // Down the cell: a name, its value, and under the title the supplementary title, a millimetre apart at least.
                for (int i = 1; i < inks.Count; i++)
                    Assert.True(inks[i - 1].Ink.Baseline - inks[i].Ink.CapTop >= 1, inks[i].Cell.Text + " is on the text over it");
            }
        }

        [Fact]
        public void IsoTitleBlock_LongAndBlankValues_AsTodaysBlock_AndRefusals()
        {
            // A long value is drawn whole, at its size and in its place, as TitleBlock draws one.
            string wide = new string('W', 80);
            Label asked = Text(Iso(IsoBox), "[CONTRACTOR]"), drawn = Text(Iso(IsoBox, wide), wide);
            Assert.Equal((asked.Anchor, asked.Size), (drawn.Anchor, drawn.Size));

            // A blank value leaves its cell's name alone.
            Assert.Equal(IsoTexts.Length - 1, Labels(Iso(IsoBox, " ")).Count);
            Assert.Equal(IsoTexts.Length - 1, Labels(Iso(IsoBox, null)).Count);

            // A taller box keeps the block at its top; a lower one is refused.
            IReadOnlyList<Primitive> taller = Iso(new Bounds(600, 100, 750, 165));
            Assert.All(Labels(Iso(IsoBox)), l => Assert.Equal(l.Anchor.Y + 5, Text(taller, l.Text).Anchor.Y, Digits));
            Assert.Throws<ArgumentException>(() => Iso(new Bounds(600, 100, 750, 159.9)));
            Assert.Throws<ArgumentException>(() => Iso(Bounds.Empty));
        }
    }
}

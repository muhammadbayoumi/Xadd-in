using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using Xunit;
using PlatformSheet = mbi.platform.drawing.Sheet;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>
    /// Sheet 2 takes up to three sections. Further cuts move all sections to <see cref="RebarXSheet3"/>.
    /// Each cut shares its row and scale with the spiral and ring that occur there.
    /// </summary>
    public class SectionsSheetTests
    {
        private const double Tolerance = 1e-6;

        private static readonly TitleBlock Title = new TitleBlock("[Legal owner]", "[Project]", "[Client]", "[AB]", "[CD]", "[EF]",
                                                                  TitleBlock.DefaultStatus, "PRJ-RX", null);

        private static readonly IReadOnlyList<string> Notes = new[] { "ALL DIMENSIONS ARE IN mm AND LEVELS IN m. DO NOT SCALE." };

        // P1's two runs of main bars: 20 T25 to 10 m, then 10 T25 to the toe.
        private static LongitudinalZoneRow[] TwoRuns()
            => new[] { new LongitudinalZoneRow(0, "P1", 0, 10000, 20, 25), new LongitudinalZoneRow(1, "P1", 10000, 18000, 10, 25) };

        private static SpiralZoneRow Spiral(int row, double from, double to, double pitch) => new SpiralZoneRow(row, "P1", from, to, 12, pitch);

        // P1's zones on the diameter given: three cuts, at the top, at 3 m where the spiral opens out and at 10 m where the
        // main bars change.
        private static PileTypeSchedule Three(double diameter)
            => RebarXSheet2Tests.Type(diameter, 18000, TwoRuns(), new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 18000, 150) });

        // Four cuts, A to D. B and C share a spiral zone. All four share the default ring.
        private static PileTypeSchedule Four(double diameter, RingZoneRow[] rings = null)
            => RebarXSheet2Tests.Type(diameter, 18000, TwoRuns(),
                                      new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 15000, 150), Spiral(2, 15000, 18000, 100) }, null, rings);

        // P1's zones with the spiral changing at 6 m as well: five cuts, A to E.
        private static PileTypeSchedule Five(double diameter)
            => RebarXSheet2Tests.Type(diameter, 18000, TwoRuns(),
                                      new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 6000, 150), Spiral(2, 6000, 15000, 125), Spiral(3, 15000, 18000, 100) });

        // Four's spiral zones with runs of main bars of one length: more than three cuts, and, from nine runs, a main bars' column
        // too wide for sheet 2's head and toe details side by side.
        private static PileTypeSchedule Runs(int runs, double diameter)
            => RebarXSheet2Tests.Type(diameter, 18000,
                                      Enumerable.Range(0, runs).Select(i => new LongitudinalZoneRow(i, "P1", i * 18000.0 / runs, (i + 1) * 18000.0 / runs, runs + 11 - i, 25)).ToArray(),
                                      new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 15000, 150), Spiral(2, 15000, 18000, 100) });

        private static PlatformSheet Sheet2(PileTypeSchedule type, int sheets)
            => RebarXSheet2.Of(type, Title, Notes, Array.Empty<Party>(), Array.Empty<Revision>(), Array.Empty<Reference>(), null, sheets, "v1");

        private static PlatformSheet Sheet3(PileTypeSchedule type, int sheets = 4)
            => RebarXSheet3.Of(type, Title, Notes, Array.Empty<Party>(), Array.Empty<Revision>(), Array.Empty<Reference>(), null, sheets, "v1");

        private static readonly SectionOptions Detailed = new SectionOptions(SectionProfile.Detailed);

        // Check the actual steel in each viewport. A repeated mark still needs its own pair of
        // drawings at every cut, with the same axis, scale and room for the complete stock piece.
        private static void CheckRows(PileTypeSchedule type, PlatformSheet sheet, double ratio)
        {
            var cuts = PileSections.CutsOf(type);
            Viewport[] sections = Named(sheet, "section-"), rows = Named(sheet, "details-");
            Assert.Equal(cuts.Count, sections.Length);
            Assert.Equal(cuts.Count, rows.Length);
            for (int i = 0; i < cuts.Count; i++)
            {
                Viewport section = sections[i], row = rows[i];
                Assert.Equal("section-" + cuts[i].Letter, section.Id);
                Assert.Equal("details-" + cuts[i].Letter, row.Id);
                Near(ratio, section.Transform.Ratio);
                Near(ratio, row.Transform.Ratio);
                Assert.True(section.Paper.Height >= type.Row.Diameter / ratio + 30.25 - Tolerance);
                Near(6, row.Paper.MinX - section.Paper.MaxX);
                Assert.True(row.Paper.MaxY >= section.Paper.MaxY - Tolerance);
                Near(section.Paper.MinY, row.Paper.MinY);
                Assert.True(row.Paper.MaxX <= RebarXSheet2.BlocksColumn.MinX + Tolerance);
                if (i > 0 && Math.Abs(rows[i - 1].Paper.MinX - row.Paper.MinX) < Tolerance)
                    Near(2, rows[i - 1].Paper.MinY - row.Paper.MaxY);

                var steel = row.Scene.Layers.Single(l => l.Id == "details").Primitives;
                var coil = steel.OfType<Polyline>().SelectMany(p => p.Points).Select(p => row.Transform.ToPaper(p)).ToList();
                var circle = steel.OfType<Arc>().OrderByDescending(a => a.Radius).First();
                Point2 centre = row.Transform.ToPaper(circle.Centre);
                double axis = section.Transform.ToPaper(new Point2(0, 0)).Y;
                Near(axis, centre.Y);
                Near(axis, (coil.Min(p => p.Y) + coil.Max(p => p.Y)) / 2);
                Assert.True(coil.Max(p => p.X) < centre.X - circle.Radius * 1000 / ratio);
                CheckCaptions(type, cuts[i], section, row);
            }
        }

        // The viewports have different origins. Compare the actual baselines in millimetres on the sheet.
        private static void CheckCaptions(PileTypeSchedule type, SectionCut cut, Viewport section, Viewport row)
        {
            string scale = "1:" + section.Transform.Ratio.ToString("0", CultureInfo.InvariantCulture);
            int cage = 1 + type.Cages.TakeWhile(c => c.To < cut.At).Count();
            string suffix = " · CAGE " + cage.ToString("00", CultureInfo.InvariantCulture);
            double scaleY = section.Paper.MinY + 3, titleY = scaleY + 5.25;
            double foot = section.Transform.ToPaper(new Point2(0, 0)).Y - type.Row.Diameter / (2 * section.Transform.Ratio);
            Assert.True(titleY <= foot - 9 + Tolerance);

            double Caption(Viewport view, Label title, Label under)
            {
                Assert.Equal((5.0, SizeUnit.Paper, LabelAlignment.BottomCentre), (title.Size, title.Unit, title.Alignment));
                Assert.Equal((3.5, SizeUnit.Paper, LabelAlignment.BottomCentre), (under.Size, under.Unit, under.Alignment));
                Assert.Equal(scale, under.Text);
                Point2 name = view.Transform.ToPaper(title.Anchor), below = view.Transform.ToPaper(under.Anchor);
                Near(name.X, below.X);
                Near(titleY, name.Y + Label.DescentPerEm * title.Em);
                Near(scaleY, below.Y + Label.DescentPerEm * under.Em);
                return name.X;
            }

            Label[] heading = section.Scene.Layers.Single(l => l.Id == "title").Primitives.Cast<Label>().ToArray();
            Assert.Equal(2, heading.Length);
            Assert.StartsWith("SECTION " + cut.Letter + "–" + cut.Letter, heading[0].Text);
            Caption(section, heading[0], heading[1]);

            Label[] labels = row.Scene.Layers.Single(l => l.Id == "details.texts").Primitives.OfType<Label>().ToArray();
            int ring = Array.FindIndex(labels, l => l.Text.StartsWith("RING ", StringComparison.Ordinal));
            Assert.InRange(ring, 2, labels.Length - 2);
            Assert.Equal("SPIRAL" + suffix, labels[0].Text);
            Assert.Equal("RING" + suffix, labels[ring].Text);
            double spiralX = Caption(row, labels[0], labels[1]);
            double ringX = Caption(row, labels[ring], labels[ring + 1]);
            Near(row.Paper.MinX + (row.Paper.Width - 6) / 4, spiralX);
            Assert.InRange(ringX, (row.Paper.MinX + row.Paper.MaxX + 6) / 2, row.Paper.MaxX);
            foreach (var note in labels.Skip(2).Take(ring - 2).Concat(labels.Skip(ring + 2)))
                Assert.True(row.Transform.ToPaper(note.Anchor).Y >= titleY + 5 - Tolerance, note.Text);
        }

        private static void CentredColumn(PlatformSheet sheet)
        {
            Viewport[] sections = Named(sheet, "section-"), rows = Named(sheet, "details-");
            var room = RebarXSheet3.Room;
            Assert.All(sections, v => Near(sections[0].Paper.MinX, v.Paper.MinX));
            Near(sections[0].Paper.MinX - room.MinX, room.MaxX - rows[0].Paper.MaxX);
            Near(room.MaxY - rows[0].Paper.MaxY, rows.Last().Paper.MinY - room.MinY);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Sheet2_CaptionsStayAlignedWithOrWithoutDetailNotes(bool notes)
        {
            var options = notes ? Detailed : new SectionOptions(SectionProfile.Custom,
                spiralDiameter: false, pitch: false, stock: false, lap: false, cuts: false, endTurns: false,
                ringDimensions: false, ringText: false);
            var type = OnSheet2(options);
            var sheet = Sheet2(type, 3);
            foreach (var cut in PileSections.CutsOf(type))
            {
                var row = sheet.Find(RebarXSheet2.DetailsSlotId(cut));
                int count = row.Scene.Layers.Single(l => l.Id == "details.texts").Primitives.OfType<Label>().Count();
                if (notes) Assert.True(count > 4);
                else Assert.Equal(4, count);
                CheckCaptions(type, cut, sheet.Find(RebarXSheet2.SectionId(cut)), row);
            }
        }

        /// <summary>The spiral details in the six workbook cases give turns only to the scheduled marks.</summary>
        [Theory]
        [InlineData(1, 9000, "+1.5 TURNS AT TOP AND TOE")]
        [InlineData(2, 18000, "(03, 04) \u00B7 +1.5 TURNS AT TOP (03, 05) \u00B7 +1.5 TURNS AT TOE")]
        [InlineData(7, 11500, "(03, 04) \u00B7 +1.5 TURNS AT TOP (03, 05) \u00B7 +1.5 TURNS AT TOE")]
        [InlineData(16, 24900, "+1.5 TURNS AT TOP +1.5 TURNS AT TOE")]
        [InlineData(21, 24900, "+1.5 TURNS AT TOP +1.5 TURNS AT TOE")]
        [InlineData(22, 18000, "(03, 04) \u00B7 +1.5 TURNS AT TOP (03, 05) \u00B7 +1.5 TURNS AT TOE")]
        public void Spiral_turns_by_mark(int number, double length, string expected)
        {
            bool bundled = number == 16 || number == 21;
            string id = bundled ? "TP1" : "P1";
            var project = new PileProject(
                bundled ? new PilePreferences(12000, 43.75, 50, 48, 80, cover: 100, projection: 53.125, embedment: 75, bottomCover: 100)
                        : new PilePreferences(12000, 60, 48, 48, 100, cover: 100, projection: 40, embedment: 75, bottomCover: 100,
                                              fullStockBars: number == 22 ? FullStockBars.FromBottom : FullStockBars.FromTop),
                new[] { new PileTypeRow(0, id, bundled ? 1000 : 1200, 100, length, 1) },
                bundled ? new[] { new LongitudinalZoneRow(0, id, 0, 20900, 26, 32, 2),
                                  number == 21 ? new LongitudinalZoneRow(1, id, 20900, length, 26, 25, 2)
                                               : new LongitudinalZoneRow(1, id, 20900, length, 13, 32) }
                        : new[] { new LongitudinalZoneRow(0, id, 0, length, 12, 25) },
                bundled ? new[] { new SpiralZoneRow(0, id, 0, 20900, 16, 150), new SpiralZoneRow(1, id, 20900, length, 12, 150) }
                        : new[] { Spiral(0, 0, length, 150) },
                new[] { new RingZoneRow(0, id, 0, length, 20, 2000) },
                new[] { new PileRow(0, "P-01", id, 1000, 2000, -2, -2.1 - length / 1000, cap: "PC1") },
                new[] { new PileCapRow(0, "PC1", bundled ? 2500 : 1500) });
            var type = PileSchedule.Build(project).Types.Single();
            var sheet = number == 21 ? Sheet3(type) : Sheet2(type, 3);
            if (bundled)
                foreach (var cut in PileSections.CutsOf(type))
                    CheckCaptions(type, cut, sheet.Find(RebarXSheet2.SectionId(cut)), sheet.Find(RebarXSheet2.DetailsSlotId(cut)));
            var notes = new List<string>();
            foreach (var view in Named(sheet, "details-"))
                foreach (Label line in view.Scene.Layers.Single(l => l.Id == "details.texts").Primitives.OfType<Label>())
                {
                    if (!line.Text.Contains("+") && !line.Text.StartsWith("AT ", StringComparison.Ordinal)) continue;
                    Assert.True(view.Transform.ToPaper(line.Anchor).X + DetailParts.Width(line.Text) <= view.Paper.MaxX + Tolerance, line.Text);
                    notes.Add(line.Text);
                }
            Assert.Equal(expected, string.Join(" ", notes));
        }

        private static Viewport[] Named(PlatformSheet sheet, string prefix)
            => sheet.Viewports.Where(v => v.Id.StartsWith(prefix, StringComparison.Ordinal)).ToArray();

        // The detail titles without their separate scale lines.
        private static IEnumerable<string> DetailTitles(Viewport details)
            => details.Scene.Layers.Single(l => l.Id == "details.texts").Primitives.OfType<Label>().Select(l => l.Text)
                      .Where(t => t.StartsWith("SPIRAL ", StringComparison.Ordinal) || t.StartsWith("RING ", StringComparison.Ordinal));

        private static string[] TitleBlockTexts(PlatformSheet sheet)
            => sheet.Viewports[0].Scene.Layers.Where(l => l.Id == "block.title").SelectMany(l => l.Primitives).OfType<Label>()
                    .Select(l => l.Text).ToArray();

        /// <summary>Generated sheet text uses ungrouped numbers, including dimensions, notes and the title block.</summary>
        [Theory]
        [InlineData(false, false)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        public void Sheet_numbers_have_no_thousands_separator(bool bundled, bool capped)
        {
            var preferences = new PilePreferences(12000, 60, 60, 60, 100, roundAsCode: false,
                barShapeReference: BarShapeReference.Bs8666Of2005, cover: 75, projection: 40, embedment: 75,
                maxLiftedCageLength: Example.AnyCage, showLapSections: false);
            var runs = bundled ? new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 20, 25, 2) } : TwoRuns();
            var type = RebarXSheet2Tests.Type(1200, 18000, runs,
                new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 10000, 150), Spiral(2, 10000, 15000, 125), Spiral(3, 15000, 18000, 100) },
                capped ? 1500 : (double?)null);
            var notes = SheetNotes.Lines(type, preferences, Array.Empty<string>());
            if (bundled) Assert.Contains(notes, line => line.Contains("STAGGERED"));

            // No key plan or user-entered notes. The paper viewport includes both notes and title.
            var sheets = new[]
            {
                RebarXSheet2.Of(type, Title, notes, 4, "v1"),
                RebarXSheet3.Of(type, Title, notes, Array.Empty<Party>(), Array.Empty<Revision>(), Array.Empty<Reference>(), null, 4, "v1")
            };
            foreach (var sheet in sheets)
            {
                var primitives = sheet.Viewports.SelectMany(v => v.Scene.Layers).SelectMany(l => l.Primitives).ToList();
                var texts = primitives.OfType<Label>().Select(l => l.Text)
                    .Concat(primitives.OfType<Dimension>().Select(d => d.Text))
                    .Concat(primitives.OfType<ArcDimension>().Select(d => d.Text));
                Assert.All(texts, text => Assert.DoesNotMatch("[0-9],[0-9]{3}", text ?? ""));
            }
        }

        private static void Near(double expected, double actual) => Assert.InRange(actual, expected - Tolerance, expected + Tolerance);

        private static void Box(double minX, double minY, double maxX, double maxY, Bounds actual)
        {
            Near(minX, actual.MinX);
            Near(minY, actual.MinY);
            Near(maxX, actual.MaxX);
            Near(maxY, actual.MaxY);
        }

        [Fact]
        public void Sheet2_SectionsTooTallAt1To10_AreDrawnAt1To20_WithTheirDetailsAt1To20()
        {
            // #1541. The details grow the rows to fit the actual stock bars.
            PileTypeSchedule type = Three(1500);
            PlatformSheet sheet = Sheet2(type, 3);
            Assert.Null(RebarXSheet2.DetailsLeftOut(type));

            Viewport[] sections = Named(sheet, "section-"), details = Named(sheet, "details-");
            Assert.Equal(new[] { "section-A", "section-B", "section-C" }, sections.Select(v => v.Id));
            Assert.Equal(new[] { "details-A", "details-B", "details-C" }, details.Select(v => v.Id));
            Assert.All(sections.Concat(details), v => Near(20, v.Transform.Ratio));

            CheckRows(type, sheet, 20);
            Bounds head = sheet.Find(RebarXSheet2.HeadDetailSlot).Paper;
            Near(584 - head.MaxY, details.Last().Paper.MinY - 10);
            Assert.True(head.MinY > details[0].Paper.MaxY);
            Assert.All(sections, v => Near(122.04, v.Paper.Width));
            Assert.All(details, v => Near(2 * 87.5 + 6, v.Paper.Width));
            Assert.Contains(sections, v => v.Paper.Height > SectionUnits.Height(type, 20) + Tolerance);

            // Sheet 2 draws the sections, so its title block still names them.
            Assert.Contains("24 PILES \u00B7 DIAMETER 1500 \u00B7 ELEVATION AND SECTIONS", TitleBlockTexts(sheet));
        }

        [Fact]
        public void Sheet2_WideTypesStepDownUntilBothDevelopmentsFit()
        {
            foreach (double diameter in new[] { 1800.0, 2000, 2400 })
            {
                PileTypeSchedule type = RebarXSheet2Tests.Type(diameter, 18000, TwoRuns(), new[] { Spiral(0, 0, 18000, 150) });
                Assert.Equal(2, PileSections.CutsOf(type).Count);
                PlatformSheet sheet = Sheet2(type, 3);
                Viewport[] drawn = Named(sheet, "section-").Concat(Named(sheet, "details-")).ToArray();
                Assert.Equal(4, drawn.Length);
                CheckRows(type, sheet, diameter == 2400 ? 25 : 20);
                Assert.All(drawn, v => Assert.True(v.Paper.MaxX <= RebarXSheet2.BlocksColumn.MinX, v.Id + " " + v.Paper));
            }

            // The second column of steel also needs room on a 1600 mm pile.
            PileTypeSchedule fits = RebarXSheet2Tests.Type(1600, 18000, TwoRuns(), new[] { Spiral(0, 0, 18000, 150) });
            CheckRows(fits, Sheet2(fits, 3), 20);
        }

        [Fact]
        public void Sheet2_TooTallEvenWithoutDetails_NamesTheBoxAndTheScale()
        {
            var fits = Three(3100);
            CheckRows(fits, Sheet2(fits, 3), 30);
            PileTypeSchedule type = Three(5600);
            var e = Assert.Throws<InvalidOperationException>(() => Sheet2(type, 3));
            Assert.Equal("The box \"detail-pile-head\" and 3 sections at 1:25, each 254.25 mm tall, need 883 mm down the middle "
                         + "column and the frame's drawing area has 574 mm: the pile type does not fit sheet 2.", e.Message);
            Assert.Throws<InvalidOperationException>(() => RebarXSheet2.Slots(type));
            Assert.Throws<InvalidOperationException>(() => RebarXSheet2.DetailsLeftOut(type));
        }

        [Theory]
        [InlineData(2400.0, 25.0)]
        [InlineData(2500.0, 25.0)]
        [InlineData(3000.0, 30.0)]
        public void Sheet2_ScalesTheSectionsWithTheirRepeatedDetails(double diameter, double ratio)
        {
            PileTypeSchedule type = Three(diameter);
            Assert.False(RebarXSheet3.Needed(type));
            Assert.Null(RebarXSheet2.DetailsLeftOut(type));
            PlatformSheet sheet = Sheet2(type, 3);
            CheckRows(type, sheet, ratio);
            Viewport[] details = Named(sheet, "details-");

            // At the chosen scale the last ring's words end over the frame's bottom centring mark, 10 mm tall, with 1 mm clear.
            Assert.All(details.SelectMany(CentringMarks.Words), w => Assert.True(w.MinY >= 10 + 10 + 1 - Tolerance, w.ToString()));
        }

        // One longitudinal run and three spiral zones sharing one ring mark.
        private static PileTypeSchedule ThreeZones(double diameter, double[] pitches, RingZoneRow[] rings = null, double cage = 18000, double? cap = null)
            => RebarXSheet2Tests.Type(diameter, cage, new[] { new LongitudinalZoneRow(0, "P1", 0, cage, 28, 32) },
                                      pitches.Select((pitch, i) => Spiral(i, cage / 3 * i, cage / 3 * (i + 1), pitch)).ToArray(), cap,
                                      rings ?? new[] { new RingZoneRow(0, "P1", 0, cage, 20, 2000) });

        // Check the lower frame mark after fitting both details in every row (#1670).
        [Theory]
        [InlineData(2500.0)]
        [InlineData(2600.0)]
        [InlineData(2800.0)]
        public void Sheet2_RingsBesideSpirals_EndOverTheCentringMark(double diameter)
        {
            PileTypeSchedule type = ThreeZones(diameter, new[] { 100.0, 150.0, 200.0 });
            PlatformSheet sheet = Sheet2(type, 3);
            Viewport[] details = Named(sheet, "details-");
            CheckRows(type, sheet, diameter == 2800 ? 30 : 25);
            Assert.All(details.SelectMany(CentringMarks.Words), w => Assert.True(w.MinY >= 10 + 10 + 1 - Tolerance, w.ToString()));
        }

        [Theory]
        [InlineData(2500.0)]
        [InlineData(2600.0)]
        public void Sheet2_TheTallestSpiralFitsBesideTheLastSection(double diameter)
        {
            PlatformSheet sheet = Sheet2(ThreeZones(diameter, new[] { 100.0, 150.0, 300.0 }), 3);
            Viewport[] sections = Named(sheet, "section-"), details = Named(sheet, "details-");
            Assert.Equal(6, details.SelectMany(DetailTitles).Count());
            Assert.All(sections.Concat(details), v => Near(25, v.Transform.Ratio));
            Near(sections.Last().Paper.MinY, details.Last().Paper.MinY);
        }

        [Fact]
        public void Sheet2_BothDevelopmentsShareTheSectionAxisAndStayInTheirRow()
        {
            foreach (var type in new[] { Three(1500), ThreeZones(1200, new[] { 250.0, 200.0, 250.0 }) })
            {
                var layout = RebarXSheet2.Layout.Of(type);
                Assert.Null(layout.DetailsLeftOut);
                double ratio = layout.Sections.Ratio;
                foreach (var unit in layout.Sections.Units)
                {
                    Assert.Equal(2, unit.Details.Count);
                    Assert.All(unit.Details, item => Assert.Equal(unit.Cut.At, item.At));
                    Assert.True(unit.Details[1].Beside);
                    var origin = SectionUnits.DetailsOrigin(unit.DetailsBox.Value, type, unit.Details, ratio);
                    Near(SectionUnits.Axis(unit.Section, type, ratio).Y, origin.Y - DetailsScene.CentreFromTop(type, unit.Details, ratio));
                    Near(unit.DetailsBox.Value.MinY, unit.Section.MinY);
                    Assert.True(unit.Section.Height >= SectionUnits.Height(type, ratio) - Tolerance);
                }
                Assert.Equal(6, Named(Sheet2(type, 3), "details-").SelectMany(DetailTitles).Count());
            }
        }

        [Fact]
        public void Sheet2_OneSpiralAndOneRing_AreRepeatedAtEveryChangeOfMainBars()
        {
            PileTypeSchedule type = RebarXSheet2Tests.Type(2500, 18000,
                Enumerable.Range(0, 3).Select(i => new LongitudinalZoneRow(i, "P1", i * 6000, (i + 1) * 6000, 30 - 5 * i, 25)).ToArray(),
                new[] { Spiral(0, 0, 18000, 150) });
            var assigned = RebarXSheet2.Assign(PileSections.CutsOf(type));
            Assert.All(assigned, row =>
            {
                Assert.Same(assigned[0][0].Zone, row[0].Zone);
                Assert.Same(assigned[0][1].Zone, row[1].Zone);
            });
            CheckRows(type, Sheet2(type, 3), 30);
            Assert.DoesNotContain(RebarXSheet2.Slots(type), s => s.Id.StartsWith("details-", StringComparison.Ordinal));
        }

        [Fact]
        public void Sheet2_ThreeRingSizesFitWithTheMatchingSpiralAtEachCut()
        {
            PileTypeSchedule type = ThreeZones(3000, new[] { 100.0, 150.0, 200.0 },
                Enumerable.Range(0, 3).Select(i => new RingZoneRow(i, "P1", i * 6000, (i + 1) * 6000, new[] { 16, 20, 25 }[i], 2000)).ToArray());
            Assert.Null(RebarXSheet2.DetailsLeftOut(type));
            CheckRows(type, Sheet2(type, 3), 30);
            Assert.Equal(new[] { 16d, 20, 25 }, RebarXSheet2.Layout.Of(type).Sections.Units.Select(u => u.Details[1].Zone.Bar));
        }

        [Fact]
        public void Sheet2_At1To25_ATypeWithNoSpiralAndNoRing_IsDrawn()
        {
            PileTypeSchedule type = RebarXSheet2Tests.Type(2500, 18000,
                Enumerable.Range(0, 3).Select(i => new LongitudinalZoneRow(i, "P1", i * 6000, (i + 1) * 6000, 30 - 5 * i, 25)).ToArray(),
                Array.Empty<SpiralZoneRow>(), null, Array.Empty<RingZoneRow>());
            Assert.Null(RebarXSheet2.DetailsLeftOut(type));
            Assert.All(Named(Sheet2(type, 3), "section-"), v =>
            {
                Near(25, v.Transform.Ratio);
                Near(2500.0 / 25 + 30.25, v.Paper.Height);
            });
        }

        [Fact]
        public void Sheet2_OneRun_AlignsSpiralAndRingTitlesInTwoColumns()
        {
            PileTypeSchedule type = ThreeZones(2300, new[] { 100.0, 150.0, 200.0 }, null, 9000, 1500);
            Viewport[] details = Named(Sheet2(type, 3), "details-");
            Assert.Equal(6, details.SelectMany(DetailTitles).Count());
            double[] titles = details.SelectMany(v => v.Scene.Layers.Single(l => l.Id == "details.texts").Primitives.OfType<Label>()
                .Where(l => l.Text.StartsWith("SPIRAL ", StringComparison.Ordinal) || l.Text.StartsWith("RING ", StringComparison.Ordinal))
                .Select(l => Math.Round(v.Transform.ToPaper(l.Anchor).X, 3))).Distinct().ToArray();
            Assert.Equal(2, titles.Length);                      // the ring stands right of its spiral, not under it
        }

        // Six cuts from six spiral zones of 3 m, at 1000 and 1100 mm by turns, under 20 bars of 25 mm (ChatGPT's case on #2471).
        private static PileTypeSchedule Six(double diameter, params double[] ringSizes)
            => RebarXSheet2Tests.Type(diameter, 18000, new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 20, 25) },
                Enumerable.Range(0, 6).Select(i => Spiral(i, 3000 * i, 3000 * i + 3000, i % 2 == 0 ? 1000 : 1100)).ToArray(), null,
                ringSizes.Select((size, i) => new RingZoneRow(i, "P1", 18000.0 / ringSizes.Length * i, 18000.0 / ringSizes.Length * (i + 1), size, 2000)).ToArray());

        // #1839. The fallback scales let all six cuts retain both details.
        [Theory]
        [InlineData(2700.0)]
        [InlineData(3000.0)]
        public void Sheet3_SixCuts_ShowEverySpiralAndRepeatTheRingAtEachCut(double diameter)
        {
            string[] spirals = { "spiral 0-3000", "spiral 3000-6000", "spiral 6000-9000", "spiral 9000-12000", "spiral 12000-15000", "spiral 15000-18000" };
            foreach (bool three in new[] { false, true })
            {
                PileTypeSchedule type = three ? Six(diameter, 16, 20, 25) : Six(diameter, 20);
                PlatformSheet sheet = Sheet3(type);
                Assert.Equal(new[] { "section-A", "section-B", "section-C", "section-D", "section-E", "section-F" }, Named(sheet, "section-").Select(v => v.Id));
                CheckRows(type, sheet, 40);

                List<DetailItem> drawn = RebarXSheet3.Layout(type).Units.SelectMany(u => u.Details).ToList();
                Assert.Equal(spirals, drawn.Where(d => d.Kind == DetailKind.Spiral).Select(d => d.ToString()));
                Assert.Equal(three ? new[] { 16.0, 16, 20, 20, 25, 25 } : Enumerable.Repeat(20.0, 6).ToArray(),
                             drawn.Where(d => d.Kind == DetailKind.Ring).Select(d => d.Zone.Bar));
                Assert.Equal(drawn.Count, Named(sheet, "details-").SelectMany(DetailTitles).Count());
                Assert.Null(RebarXSheet2.DetailsWarning(type));
            }
        }

        // Six ring sizes: as many as there is no room for are left out, each named, and the six sections and spirals still print.
        [Fact]
        public void Sheet3_WhereSeveralDetailsHaveNoRoom_EachIsNamed()
        {
            PileTypeSchedule fits = Six(3000, 16, 20, 25, 28, 32, 40);
            CheckRows(fits, Sheet3(fits), 40);
            Assert.Null(RebarXSheet2.DetailsWarning(fits));
            PileTypeSchedule type = Six(4200, 16, 20, 25, 28, 32, 40);
            Assert.Equal(6, Named(Sheet3(type), "section-").Length);
            DetailItem[] drawn = RebarXSheet3.Layout(type).Units.SelectMany(u => u.Details).ToArray();
            Assert.Equal(6, drawn.Count(d => d.Kind == DetailKind.Spiral));
            Assert.Equal(new[] { 16.0, 20, 25, 28 }, drawn.Where(d => d.Kind == DetailKind.Ring).Select(d => d.Zone.Bar).OrderBy(b => b));
            Assert.Equal("Sheet 3 for pile type P1 omits the details of the H32 rings, the H40 rings because they do not fit beside the sections.",
                         RebarXSheet2.DetailsWarning(type));
        }

        // Both reasons on one sheet are both told: no room for the last ring, and a spiral zone like its neighbour.
        [Fact]
        public void DetailsWarning_OnTheSectionsSheet_GivesBothReasons()
        {
            double[] pitches = { 1000, 1000, 1100, 1000, 1100, 1000, 1100 };
            PileTypeSchedule Pile(double diameter) => RebarXSheet2Tests.Type(diameter, 21000, new[] { new LongitudinalZoneRow(0, "P1", 0, 21000, 20, 25) },
                pitches.Select((pitch, i) => Spiral(i, 3000 * i, 3000 * i + 3000, pitch)).ToArray(), null,
                new[] { new RingZoneRow(0, "P1", 0, 9000, 16, 2000), new RingZoneRow(1, "P1", 9000, 15000, 20, 2000), new RingZoneRow(2, "P1", 15000, 21000, 25, 2000) });
            string shared = "Sheet 3 for pile type P1 has no detail of the spiral from 3000 to 6000 mm: the bar and pitch are the same as in the zone beside it, "
                          + "whose section and detail stand for both.";
            Assert.Equal(shared, RebarXSheet2.DetailsWarning(Pile(3000)));
            PileTypeSchedule type = Pile(4200);
            Assert.Equal(6, PileSections.CutsOf(type).Count);
            Assert.Equal("Sheet 3 for pile type P1 omits the details of the H25 rings because they do not fit beside the sections. "
                       + shared, RebarXSheet2.DetailsWarning(type));
        }

        // The widest supported diameter still shows both details at every cut.
        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        public void Sheet2_OneOrTwoCutsAt3000_HaveEveryDetail(int cuts)
        {
            SpiralZoneRow[] spirals = cuts == 1 ? new[] { Spiral(0, 0, 18000, 150) } : new[] { Spiral(0, 0, 9000, 100), Spiral(1, 9000, 18000, 150) };
            PileTypeSchedule type = RebarXSheet2Tests.Type(3000, 18000, new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 28, 32) }, spirals);
            PlatformSheet sheet = Sheet2(type, 3);
            Assert.Equal(cuts, Named(sheet, "section-").Length);
            CheckRows(type, sheet, 30);
            Assert.Null(RebarXSheet2.DetailsWarning(type));
        }

        // A section at a lap, as RebarX cuts them unless a project turns them off, names both of the bars that lap.
        [Theory]
        [InlineData(2700.0, 1)]
        [InlineData(3000.0, 1)]
        [InlineData(3000.0, 2)]
        public void Sections_AtALap_NoNameTouchesAnotherOrItsLine(double diameter, int bundle)
        {
            PileTypeSchedule type = RebarXSheet2Tests.Type(diameter, 18000,
                new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 72, 32, bundle), new LongitudinalZoneRow(1, "P1", 9000, 18000, 72, 25, bundle) },
                new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 15000, 150), Spiral(2, 15000, 18000, 100) }, null, null, 12000, 0, true, Detailed);
            SectionCut lap = PileSections.CutsOf(type).First(c => c.AtLap);
            Viewport[] sections = Named(RebarXSheet3.Needed(type) ? Sheet3(type) : Sheet2(type, 3), "section-");
            Assert.All(sections, v => { Near(40, v.Transform.Ratio); NamesClear(v, DetailParts.Line); });
            Assert.True(sections.Single(v => v.Id == "section-" + lap.Letter).Scene.Layers.Single(l => l.Id == "callouts").Primitives.OfType<Label>().Count() >= 5);
        }

        // Two spiral zones alike and one under the other are one section and one detail: the user is told of the other (#2470).
        [Fact]
        public void DetailsWarning_NamesTheSpiralZoneAnotherStandsFor()
        {
            LongitudinalZoneRow[] run = { new LongitudinalZoneRow(0, "P1", 0, 18000, 28, 32) };
            PileTypeSchedule alike = RebarXSheet2Tests.Type(3000, 18000, run, new[] { Spiral(0, 0, 4500, 100), Spiral(1, 4500, 9000, 100), Spiral(2, 9000, 13500, 150), Spiral(3, 13500, 18000, 200) });
            Assert.Equal(3, PileSections.CutsOf(alike).Count);
            Assert.Equal("Sheet 2 for pile type P1 has no detail of the spiral from 4500 to 9000 mm: the bar and pitch are the same as in the zone beside it, "
                         + "whose section and detail stand for both.", RebarXSheet2.DetailsWarning(alike));
            Assert.Null(RebarXSheet2.DetailsWarning(ThreeZones(3000, new[] { 100.0, 150.0, 200.0 })));
            Assert.Null(RebarXSheet2.DetailsWarning(Four(3000)));
        }

        // Each name's box on paper stands clear of the others' boxes and of the lines to their bars.
        private static void NamesClear(Viewport section, double line)
        {
            Layer callouts = section.Scene.Layers.Single(l => l.Id == "callouts");
            Label[] names = callouts.Primitives.OfType<Label>().ToArray();
            Polyline[] leaders = callouts.Primitives.OfType<Polyline>().ToArray();
            Assert.True(names.Length >= 3);
            Assert.Equal(names.Count(n => !n.Text.StartsWith("LAST ", StringComparison.Ordinal)), leaders.Length);
            Bounds[] boxes = names.Select(n => (At: section.Transform.ToPaper(n.Anchor), n.Text))
                .Select(n => new Bounds(n.At.X, n.At.Y - line / 2, n.At.X + DetailParts.Width(n.Text), n.At.Y + line / 2)).ToArray();
            for (int i = 0; i < names.Length; i++)
                for (int j = 0; j < names.Length; j++)
                {
                    if (i == j) continue;
                    Assert.False(boxes[i].MinX < boxes[j].MaxX && boxes[j].MinX < boxes[i].MaxX
                                 && boxes[i].MinY < boxes[j].MaxY - Tolerance && boxes[j].MinY < boxes[i].MaxY - Tolerance, section.Id + " " + names[i].Text + " over " + names[j].Text);
                    if (j >= leaders.Length) continue;    // LAST follows the ring name and shares its leader.
                    Point2[] to = leaders[j].Points.Select(p => section.Transform.ToPaper(p)).ToArray();
                    Assert.False(to.Any(p => p.Y > boxes[i].MinY + Tolerance && p.Y < boxes[i].MaxY - Tolerance)
                                 && to.Max(p => p.X) > boxes[i].MinX && to.Min(p => p.X) < boxes[i].MaxX, section.Id + " " + names[j].Text + "'s line in " + names[i].Text);
                }
        }

        // Two bundles leave one gap at the right: the spiral's and the ring's names take two places in it (#1670). They were on one line.
        [Theory]
        [InlineData(1200.0, 2, 20.0)]
        [InlineData(2000.0, 2, 20.0)]
        [InlineData(2500.0, 2, 25.0)]
        [InlineData(3000.0, 2, 30.0)]
        [InlineData(3000.0, 1, 30.0)]
        public void Sections_OfFourBars_NoNameTouchesAnotherOrItsLine(double diameter, int bundle, double ratio)
        {
            var run = new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 4, 32, bundle) };
            Viewport[] two = Named(Sheet2(RebarXSheet2Tests.Type(diameter, 18000, run, new[] { Spiral(0, 0, 6000, 100), Spiral(1, 6000, 12000, 150), Spiral(2, 12000, 18000, 200) }, sections: Detailed), 3), "section-");
            Assert.All(two, v => Near(ratio, v.Transform.Ratio));
            Viewport[] three = Named(Sheet3(RebarXSheet2Tests.Type(diameter, 18000, run,
                new[] { Spiral(0, 0, 4000, 100), Spiral(1, 4000, 9000, 150), Spiral(2, 9000, 14000, 200), Spiral(3, 14000, 18000, 250) }, sections: Detailed)), "section-");
            Assert.All(two.Concat(three), v => NamesClear(v, v.Transform.Ratio >= 25 ? DetailParts.Line : 1.45 * RebarXSheet2.TextMm));
        }

        // The ring leader now includes its spacing and a separate line for the last gap.
        [Theory]
        [InlineData(1200.0, 20, 1, 10.0, "56.3,29.213 50.802,46.243 48.052,-41.966 48.052,-47.166")]
        [InlineData(1200.0, 20, 2, 10.0, "56.3,-14.274 56.3,14.274 50.802,0 48.052,27.685 48.052,22.485")]
        [InlineData(2000.0, 28, 1, 20.0, "46.3,27.964 40.802,38.907 38.052,-41.106 38.052,-46.306")]
        [InlineData(2000.0, 28, 2, 20.0, "46.3,-9.363 46.3,9.363 40.802,0 38.052,-18.896 38.052,-24.096")]
        public void Section_AtTheFinerScales_ReservesPositionsForTheFinalRingGap(double diameter, int bars, int bundle, double ratio, string places)
        {
            PileTypeSchedule type = RebarXSheet2Tests.Type(diameter, 18000, new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, bars, 32, bundle) },
                                                           new[] { Spiral(0, 0, 9000, 100), Spiral(1, 9000, 18000, 150) }, sections: Detailed);
            Point2[] at = SectionScene.OnSheet(type, PileSections.CutsOf(type)[0], ratio, "v").Layers.Single(l => l.Id == "callouts").Primitives.OfType<Label>()
                                      .Select(l => new Point2(l.Anchor.X * 1000 / ratio, l.Anchor.Y * 1000 / ratio)).ToArray();
            double[][] expected = places.Split(' ').Select(p => p.Split(',').Select(n => double.Parse(n, CultureInfo.InvariantCulture)).ToArray()).ToArray();
            Assert.Equal(expected.Length, at.Length);
            for (int i = 0; i < at.Length; i++)
            {
                Assert.InRange(at[i].X, expected[i][0] - 0.001, expected[i][0] + 0.001);
                Assert.InRange(at[i].Y, expected[i][1] - 0.001, expected[i][1] + 0.001);
            }
        }

        // The crowded sections: laps of two bar sizes, and bundles (#1670).
        [Theory]
        [InlineData(2700.0, 1)]
        [InlineData(3000.0, 1)]
        [InlineData(2700.0, 2)]
        [InlineData(3000.0, 2)]
        public void Sheet3_Detailed_NoNameCoversAnother(double diameter, int bundle)
        {
            foreach (int bars in new[] { 24, 30, 36, 44 })
            {
                PileTypeSchedule type = RebarXSheet2Tests.Type(diameter, 18000,
                    new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, bars, 32, bundle), new LongitudinalZoneRow(1, "P1", 9000, 18000, bars - 4, 25, bundle) },
                    new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 15000, 150), Spiral(2, 15000, 18000, 100) }, sections: Detailed);
                foreach (Viewport section in Named(Sheet3(type), "section-"))
                {
                    Near(diameter == 2700 ? 25 : 30, section.Transform.Ratio);
                    NamesClear(section, DetailParts.Line);
                }
            }
        }

        // At 1:25 and smaller scales, leave a whole line between names so their backgrounds stay clear (#1670).
        [Theory]
        [InlineData(2500.0)]
        [InlineData(2700.0)]
        [InlineData(3000.0)]
        public void Sheet2_Detailed_NoNameCoversAnother(double diameter)
        {
            foreach (int bars in new[] { 20, 28, 36 })
            {
                PileTypeSchedule type = RebarXSheet2Tests.Type(diameter, 18000, new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, bars, 32) },
                                                               new[] { Spiral(0, 0, 6000, 100), Spiral(1, 6000, 12000, 150), Spiral(2, 12000, 18000, 200) }, sections: Detailed);
                foreach (Viewport section in Named(Sheet2(type, 3), "section-"))
                {
                    Near(diameter == 3000 ? 30 : 25, section.Transform.Ratio);
                    NamesClear(section, DetailParts.Line);
                }
            }
        }

        // The fifth cut may need a second column at the scale used for four.
        [Theory]
        [InlineData(2600.0, 25.0)]
        [InlineData(2700.0, 25.0)]
        [InlineData(3000.0, 30.0)]
        public void Sheet3_FourAndFiveCuts_KeepBothDetailsAtTheFirstScaleThatFits(double diameter, double fourScale)
        {
            foreach (PileTypeSchedule type in new[] { Four(diameter), Five(diameter) })
            {
                double ratio = PileSections.CutsOf(type).Count == 4 ? fourScale : 40;
                Near(ratio, RebarXSheet3.SectionRatioOf(type));
                PlatformSheet sheet = Sheet3(type);
                Viewport[] details = Named(sheet, "details-");
                Assert.Equal(PileSections.CutsOf(type).Count, Named(sheet, "section-").Length);
                Assert.Equal(RebarXSheet2.Assign(PileSections.CutsOf(type)).Sum(items => items.Count), details.SelectMany(DetailTitles).Count());
                Assert.All(Named(sheet, "section-").Concat(details), v => Near(ratio, v.Transform.Ratio));
            }
        }

        // The names of two bar sizes at a lap stand clear of the circle (#1670).
        [Fact]
        public void Sheet3_Detailed_TheNamesStandClearOfTheCircle()
        {
            PileTypeSchedule type = RebarXSheet2Tests.Type(3000, 18000,
                new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 36, 32), new LongitudinalZoneRow(1, "P1", 9000, 18000, 28, 25) },
                new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 15000, 150), Spiral(2, 15000, 18000, 100) }, sections: Detailed);
            foreach (Viewport section in Named(Sheet3(type), "section-"))
            {
                Near(30, section.Transform.Ratio);
                double middle = section.Transform.ToPaper(new Point2(0, 0)).X;
                Bounds[] right = CentringMarks.Words(section).Where(w => w.MinX > middle && w.Width > 10 && w.MaxY < section.Paper.MaxY - 10 && w.MinY > section.Paper.MinY + 15).ToArray();
                Assert.NotEmpty(right);
                Assert.All(right, w => Assert.True(w.MinX >= middle + 1500 / section.Transform.Ratio, section.Id + " " + w));
            }
        }

        // Keep the details beside their section, with or without the main bars' heading.
        [Theory]
        [InlineData(1200.0, null, 20.0, true)]
        [InlineData(1200.0, 1500.0, 20.0, true)]
        [InlineData(2400.0, null, 25.0, false)]
        [InlineData(2400.0, 1500.0, 25.0, true)]
        public void Sheet2_ScalesRepeatedRowsWithoutDisplacingTheHead(double diameter, double? cap, double ratio, bool heading)
        {
            PileTypeSchedule type = RebarXSheet2Tests.Type(diameter, 18000, new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 20, 25) },
                                                           new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 15000, 150), Spiral(2, 15000, 18000, 100) }, cap);
            Assert.Null(RebarXSheet2.DetailsLeftOut(type));
            PlatformSheet sheet = Sheet2(type, 3);
            CheckRows(type, sheet, ratio);
            Viewport[] details = Named(sheet, "details-");
            Assert.Equal(heading, RebarXSheet2.Layout.Of(type).Heading);
            Assert.All(Named(sheet, "section-"), v => Near(254.68, v.Paper.MinX));
            // The ring's last line ends over the frame's bottom centring mark, 10 mm tall, with 1 mm clear.
            Assert.All(details.SelectMany(CentringMarks.Words), w => Assert.True(w.MinY >= 10 + 10 + 1 - Tolerance, w.ToString()));
        }

        [Fact]
        public void EmptyDetailRowsKeepTheSectionHeightAndDoNotShiftItsCentre()
        {
            var type = Three(1200);
            var empty = Array.Empty<DetailItem>();
            Near(SectionUnits.Height(type, 10), SectionUnits.HeightWith(type, empty, 10));
            Near(0, SectionUnits.Offset(type, empty, 10));
        }

        [Fact]
        public void Sheet2_ScalesEachRingSizeWithItsOwnZoneBeforeOmittingAnyDetails()
        {
            PileTypeSchedule type = RebarXSheet2Tests.Type(2400, 18000, new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 20, 25) },
                                                           new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 15000, 150), Spiral(2, 15000, 18000, 100) }, null,
                                                           RebarXSheet2Tests.ThreeRingSizes());
            IReadOnlyList<IReadOnlyList<DetailItem>> details = RebarXSheet2.Assign(PileSections.CutsOf(type));
            Assert.All(details, row => Assert.Equal(2, row.Count));
            Assert.Equal(new[] { 16d, 20, 25 }, details.Select(row => row[1].Zone.Bar));
            Assert.Null(RebarXSheet2.DetailsLeftOut(type));
            CheckRows(type, Sheet2(type, 3), 25);
        }

        [Fact]
        public void Sheet2_WhenNoScaleCanFitItsDetails_TheSectionRemainsAndTheOmissionIsReported()
        {
            var type = RebarXSheet2Tests.Type(5400, 18000, new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 28, 32) },
                                             new[] { Spiral(0, 0, 18000, 150) });
            Assert.Contains("do not fit the middle column", RebarXSheet2.DetailsLeftOut(type));
            Assert.Contains("omits the spiral and ring details", RebarXSheet2.DetailsWarning(type));
            PlatformSheet sheet = Sheet2(type, 3);
            Assert.Empty(Named(sheet, "details-"));
            Assert.Equal(20, Assert.Single(Named(sheet, "section-")).Transform.Ratio);
        }

        [Fact]
        public void Sheet2_OfATypeWithMoreThanThreeCuts_KeepsTheHeadAndToeRowAlone()
        {
            // The owner's (c) and (d) on #1521: a type of more than three cuts has every section on its sections sheet. Sheet 2
            // draws no section and no detail; its middle column holds the head and toe row, centred in the frame's height.
            PileTypeSchedule type = Four(1200);
            Assert.Equal(4, PileSections.CutsOf(type).Count);
            Assert.True(RebarXSheet3.Needed(type));
            PlatformSheet sheet = Sheet2(type, 4);
            Assert.Empty(Named(sheet, "section-"));
            Assert.Empty(Named(sheet, "details-"));
            Assert.Null(RebarXSheet2.DetailsLeftOut(type));
            Assert.Empty(RebarXSheet2.Slots(type));

            // Under the row, 2 mm down, the line that sends the reader there, at the views' title size: the row and the line,
            // 114.25 + 2 + 5 mm, centred in the frame's height (the coordinator's ruling on #1521's Q3, in #788's form).
            Bounds head = sheet.Find(RebarXSheet2.HeadDetailSlot).Paper;
            Near(584 - (574 - 121.25) / 2, head.MaxY);
            Label see = Assert.Single(sheet.Viewports[0].Scene.Layers.Single(l => l.Id == RebarXSheet2.SeeSectionsId).Primitives.OfType<Label>());
            Assert.Equal("SECTIONS A TO D: SEE SHEET 3", see.Text);
            Near(head.MinX, see.Anchor.X);
            Near(head.MinY - 2, see.Anchor.Y);
            Assert.Equal(LabelAlignment.TopLeft, see.Alignment);
            Near(5, see.Size);
            Assert.Equal(3, RebarXSheet3.SectionsSheetOf(type));
            Assert.Equal(4, RebarXSheet3.SheetsOf(type));
            Assert.Equal(2, RebarXSheet3.SectionsSheetOf(RebarXSheet2Tests.P1()));
            Assert.Equal(3, RebarXSheet3.SheetsOf(RebarXSheet2Tests.P1()));
            Assert.DoesNotContain(Sheet2(RebarXSheet2Tests.P1(), 3).Viewports[0].Scene.Layers, l => l.Id == RebarXSheet2.SeeSectionsId);

            string[] texts = TitleBlockTexts(sheet);
            Assert.Contains("PILE TYPE P1", texts);
            Assert.Contains("24 PILES \u00B7 DIAMETER 1200 \u00B7 ELEVATION", texts);
            Assert.Contains("PRJ-RX-P1-02", texts);
            Assert.Contains("2 OF 4", texts);

            // Its sections sheet is its sheet 3, so it has 3 sheets at least.
            Assert.Throws<ArgumentOutOfRangeException>(() => Sheet2(type, 2));
        }

        [Fact]
        public void Sheet3_IsMade_OnlyForMoreThanThreeCuts()
        {
            PileTypeSchedule p1 = RebarXSheet2Tests.P1();
            Assert.Equal(3, PileSections.CutsOf(p1).Count);
            Assert.False(RebarXSheet3.Needed(p1));
            var three = Assert.Throws<ArgumentException>(() => Sheet3(p1));
            Assert.Equal("type", three.ParamName);
            Assert.StartsWith("The pile type has no sections sheet: it has 3 cuts or fewer.", three.Message);
            Assert.Throws<ArgumentException>(() => RebarXSheet3.SectionRatioOf(p1));
            Assert.StartsWith("The sections sheet is one of 3 sheets or more.",
                              Assert.Throws<ArgumentOutOfRangeException>(() => Sheet3(Four(1200), 2)).Message);
            Assert.Throws<ArgumentNullException>(() => RebarXSheet3.Needed(null));
            Assert.Throws<ArgumentNullException>(() => RebarXSheet3.Of(Four(1200), null, Notes, Array.Empty<Party>(), Array.Empty<Revision>(),
                                                                        Array.Empty<Reference>(), null, 4, "v1"));
        }

        [Fact]
        public void Sheet3_DrawsEveryDevelopmentInOneCentredColumnAtTheFirstScaleThatFits()
        {
            PileTypeSchedule type = Four(1200);
            PlatformSheet sheet = Sheet3(type);
            Assert.Equal(new[] { RebarXSheet2.PaperId, "section-A", "details-A", "section-B", "details-B", "section-C", "details-C",
                                 "section-D", "details-D" }, sheet.Viewports.Select(v => v.Id));
            Box(10, 10, 681, 584, RebarXSheet3.Room);
            CheckRows(type, sheet, 20);
            CentredColumn(sheet);
            var section = sheet.Find("section-A");
            var details = sheet.Find("details-A");
            Near(107.04, section.Paper.Width);
            // At this scale the bar data is wider than the two steel outlines.
            double words = DetailsScene.Widths(type, 20).Words;
            Assert.True(words > 72.5);
            Near(2 * words + 6, details.Paper.Width);
            Point2 axis = section.Transform.ToPaper(new Point2(0, 0));
            Near(section.Paper.MinX + 42, axis.X);
            Near(section.Paper.MaxY - 43, axis.Y);
        }

        [Fact]
        public void Sheet3_StepsDownWhenTheLastRowWouldNeedASecondColumnThatIsTooWide()
        {
            // The 1110 mm pile still fits at 1:10. Adding 10 mm to its diameter needs
            // 4 × 142.25 + 3 × 2 = 575 mm, one more than the available height.
            var fits = Four(1110);
            CheckRows(fits, Sheet3(fits), 10);
            var type = Four(1120);
            var sheet = Sheet3(type);
            CheckRows(type, sheet, 20);
            CentredColumn(sheet);
        }

        [Fact]
        public void Sheet3_EachRowHoldsItsCompleteDetailsAtTheChosenScale()
        {
            // At 1:10 the extra rise in the third spiral makes the stack exceed the frame.
            PileTypeSchedule type = RebarXSheet2Tests.Type(1110, 18000, TwoRuns(),
                new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 10000, 150), Spiral(2, 10000, 15000, 200), Spiral(3, 15000, 18000, 100) });
            IReadOnlyList<IReadOnlyList<DetailItem>> assigned = RebarXSheet2.Assign(PileSections.CutsOf(type));
            Assert.All(assigned, row => Assert.Equal(2, row.Count));
            Assert.True(assigned.Sum(row => SectionUnits.HeightWith(type, row, 10)) + 6 > RebarXSheet3.Room.Height);
            PlatformSheet sheet = Sheet3(type);
            CheckRows(type, sheet, 20);
            CentredColumn(sheet);
            var rows = Named(sheet, "details-");
            Assert.All(rows, row => Assert.True(row.Paper.Height > 30.25 + 1110.0 / 20));
            Assert.True(rows[2].Paper.Height > rows[1].Paper.Height);
        }

        [Fact]
        public void Sheet3_AUnitItsSpiralGrows_PushesTheNextUnitDownByItsGrownHeight()
        {
            // A single 300 mm spiral zone spans B and C. Both cuts draw the entire bar.
            PileTypeSchedule type = RebarXSheet2Tests.Type(800, 18000, TwoRuns(),
                new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 15000, 300), Spiral(2, 15000, 18000, 100) });
            PlatformSheet sheet = Sheet3(type);
            CheckRows(type, sheet, 10);
            var rows = Named(sheet, "details-");
            Assert.True(rows[1].Paper.Height > 2 * 110.25);
            Near(rows[1].Paper.Height, rows[2].Paper.Height);
            Near(rows[0].Paper.MaxY, rows[2].Paper.MaxY);
            Near(rows[1].Paper.MaxX + 6, sheet.Find("section-C").Paper.MinX);
            Near(rows[0].Paper.MinX, rows[1].Paper.MinX);
            Assert.True(rows[0].Paper.Height + rows[1].Paper.Height + rows[2].Paper.Height + 4 > RebarXSheet3.Room.Height);
        }

        [Fact]
        public void Sheet3_OfATypeWithNoRing_NamesItsSpiralDetailsOnly()
        {
            // The shared spiral appears at both B and C with its original mark.
            PlatformSheet sheet = Sheet3(Four(1200, Array.Empty<RingZoneRow>()));
            Assert.Contains("24 PILES \u00B7 DIAMETER 1200 \u00B7 SECTIONS AND SPIRAL DETAILS", TitleBlockTexts(sheet));
            var rows = Named(sheet, "details-");
            Assert.Equal(new[] { "details-A", "details-B", "details-C", "details-D" }, rows.Select(v => v.Id));
            Assert.All(rows, row => Assert.StartsWith("SPIRAL ", Assert.Single(DetailTitles(row))));
            Assert.Equal(DetailTitles(rows[1]), DetailTitles(rows[2]));
        }

        // The line under the title only names details that appear on the sheet (#1521).
        [Theory]
        [InlineData(true, true, "SECTIONS, SPIRAL AND RING DETAILS")]
        [InlineData(true, false, "SECTIONS AND SPIRAL DETAILS")]
        [InlineData(false, true, "SECTIONS AND RING DETAILS")]
        [InlineData(false, false, "SECTIONS")]
        public void Sheet3_NamesOnlyTheDetailsItDraws(bool spirals, bool rings, string shows)
        {
            PileTypeSchedule type = Four(1200);
            IReadOnlyList<SectionCut> cuts = PileSections.CutsOf(type);
            IReadOnlyList<IReadOnlyList<DetailItem>> details = RebarXSheet2.Assign(cuts);
            Assert.Contains(details, items => items.Any(d => d.Kind == DetailKind.Spiral));
            Assert.Contains(details, items => items.Any(d => d.Kind == DetailKind.Ring));

            var sections = new SectionsLayout(RebarXSheet2.SectionRatio, RebarXSheet3.Number);
            var box = new Bounds(0, 0, 1, 1);
            for (int i = 0; i < cuts.Count; i++)
                sections.Add(cuts[i], box, details[i].Where(d => d.Kind == DetailKind.Spiral ? spirals : rings).ToList(), box);
            Assert.Equal(shows, RebarXSheet3.Shows(sections));
        }

        [Fact]
        public void ATypeWhoseBarsCollide_IsRefused_ByTheSectionsSheet_AsBySheet2()
        {
            // Rings no further apart than their bar's size run into each other, so no scene draws the type (PileScenes.Drawable).
            var rings = new[] { new RingZoneRow(0, "P1", 0, 18000, 20, 20) };
            PileTypeSchedule four = Four(1200, rings);
            PileTypeSchedule three = RebarXSheet2Tests.Type(1200, 18000, TwoRuns(), new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 18000, 150) }, null, rings);
            Assert.Equal(PileLeftOutReason.BarsCollide, PileScenes.Refusal(four));
            foreach (ArgumentException e in new[] { Assert.Throws<ArgumentException>(() => Sheet3(four)),
                                                    Assert.Throws<ArgumentException>(() => Sheet2(three, 3)) })
            {
                Assert.Equal("type", e.ParamName);
                Assert.StartsWith("The pile type is not drawn: its drawing stops.", e.Message);
            }
        }

        [Fact]
        public void EverySection_IsNamedUnderIt_WithItsScale()
        {
            // #1412: the title stands at least 9 mm under the circle. A taller development lowers
            // the shared baseline, keeping the scale 5.25 mm below it and both centred on the pile.
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            foreach ((PileTypeSchedule type, PlatformSheet sheet, string scale) in new[]
            {
                (RebarXSheet2Tests.P1(), Sheet2(RebarXSheet2Tests.P1(), 3), "1:20"), (Three(2000), Sheet2(Three(2000), 3), "1:20"),
                (Four(1110), Sheet3(Four(1110)), "1:10"), (Four(1200), Sheet3(Four(1200)), "1:20"),
            })
            {
                IReadOnlyList<SectionCut> cuts = PileSections.CutsOf(type);
                Assert.Equal(cuts.Count, Named(sheet, "section-").Length);
                foreach (SectionCut cut in cuts)
                {
                    Viewport view = sheet.Find(RebarXSheet2.SectionId(cut));
                    Label[] title = view.Scene.Layers.Single(l => l.Id == "title").Primitives.Cast<Label>().ToArray();
                    Assert.Equal(new[] { "SECTION " + cut.Letter + "–" + cut.Letter, scale }, title.Select(l => l.Text));
                    Assert.Equal(new[] { 5.0, 3.5 }, title.Select(l => l.Size));
                    Point2 axis = view.Transform.ToPaper(new Point2(0, 0));
                    double foot = axis.Y - type.Row.Diameter / 2 / view.Transform.Ratio;
                    Bounds name = RebarXSheet2Tests.OnPaper(view, title[0], font), under = RebarXSheet2Tests.OnPaper(view, title[1], font);
                    double baseline = name.MinY + Label.DescentPerEm * title[0].Em;
                    Assert.True(baseline <= foot - 9 + Tolerance);
                    Near(baseline - 5.25, under.MinY + Label.DescentPerEm * title[1].Em);
                    Near(view.Paper.MinY + 3, baseline - 5.25);
                    foreach (Bounds box in new[] { name, under })
                    {
                        Near(axis.X, (box.MinX + box.MaxX) / 2);
                        Assert.True(view.Paper.Contains(box), cut.Letter + "'s title " + box + " passes its unit " + view.Paper + ".");
                    }
                }
            }
        }

        [Fact]
        public void EverySection_IsDimensioned_ByItsDiameterAndItsCover()
        {
            // #1412, as rev 7 dimensions a section (docs/rebarx/pages/2026-12-16-drawing-sheet-sections/build.py:145-155): the
            // pile's diameter on a line 5 mm over the circle, and the cover to the spiral at the pile's middle on the left, its
            // figure outside the circle. Both numbers are the schedule's. On sheet 2 at both scales, and on sheet 3.
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            foreach ((PileTypeSchedule type, PlatformSheet sheet, string diameter, double cover) in new[]
            {
                (RebarXSheet2Tests.P1(), Sheet2(RebarXSheet2Tests.P1(), 3), "Ø1200", 75.0), (Three(2000), Sheet2(Three(2000), 3), "Ø2000", 75.0),
                (Four(1200), Sheet3(Four(1200)), "Ø1200", 75.0), (Covered(50), Sheet2(Covered(50), 3), "Ø1200", 50.0),
            })
                foreach (Viewport view in Named(sheet, "section-"))
                {
                    double ratio = view.Transform.Ratio, r = type.Row.Diameter / 2 / ratio;
                    Point2 axis = view.Transform.ToPaper(new Point2(0, 0));
                    Dimension[] dims = view.Scene.Layers.Single(l => l.Id == "dimensions").Primitives.Cast<Dimension>().ToArray();
                    Assert.Equal(new[] { diameter, cover.ToString("0") }, dims.Select(d => d.Text));
                    Assert.All(dims, d => Assert.Equal((3.5, SizeUnit.Paper), (d.Size, d.Unit)));

                    Point2 from = view.Transform.ToPaper(dims[0].From), to = view.Transform.ToPaper(dims[0].To);
                    Near(axis.X - r, from.X);
                    Near(axis.X + r, to.X);
                    Near(r + 5, dims[0].Offset * 1000 / ratio);
                    from = view.Transform.ToPaper(dims[1].From);
                    to = view.Transform.ToPaper(dims[1].To);
                    Near(axis.X - r, from.X);
                    Near(axis.X - r + cover / ratio, to.X);
                    Near(axis.Y, to.Y);

                    // Their figures stand in the unit, the cover's clear of the circle and of the diameter's line up from its side.
                    Bounds Figure(Dimension d) => FontMeasure.OnPaper(d.Parts(view.Transform.View).OfType<Label>().Single(), view.Transform, font);
                    Assert.True(Figure(dims[1]).MaxX < axis.X - r - 1, "The cover's figure meets the circle.");
                    Assert.True(Figure(dims[0]).MaxY < view.Paper.MaxY, "The diameter's figure passes the unit's top.");
                }
        }

        [Theory]
        [InlineData(75.0, 12.0)]
        [InlineData(62.5, 12.0)]
        [InlineData(150.0, 12.0)]
        [InlineData(112.5, 14.746)]
        [InlineData(112.25, 17.496)]
        public void ACoversWholeFigure_PrintsInItsSectionsUnit(double cover, double left)
        {
            // 112.5 lost its first digit at the unit's left edge and printed 12.5 (#1877's gate): the room there grows with it,
            // and the unit keeps its width, so that no pile's sheet is refused for its cover's figure.
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            Viewport view = Assert.Single(Named(Sheet2(Covered(cover), 3), "section-"));
            Near(167.04, view.Paper.Width);
            Assert.InRange(view.Transform.ToPaper(new Point2(0, 0)).X - 60 - view.Paper.MinX, left - 0.01, left + 0.01);
            Dimension dimension = view.Scene.Layers.Single(l => l.Id == "dimensions").Primitives.Cast<Dimension>().Last();
            var figure = new Label(default(EntityRef), dimension.TextAt.Value, dimension.Text, 3.5, SizeUnit.Paper, LabelAlignment.BottomCentre, 0, PileRoles.Annotation);
            Bounds box = RebarXSheet2Tests.OnPaper(view, figure, font);
            Assert.True(view.Paper.Contains(box), dimension.Text + " " + box + " passes its unit " + view.Paper + ".");
        }

        // A 1200 mm pile with one zone and the given cover, mm.
        private static PileTypeSchedule Covered(double cover)
        {
            var project = new PileProject(new PilePreferences(12000, 60, 60, 60, 100, cover: cover, maxLiftedCageLength: Example.AnyCage), new[] { new PileTypeRow(0, "P1", 1200, null, 9000, 4) },
                                          new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 12, 25) }, new[] { new SpiralZoneRow(0, "P1", 0, 9000, 12, 150) },
                                          new RingZoneRow[0], new PileRow[0]);
            return PileSchedule.Build(project).Types.Single();
        }

        [Fact]
        public void ASectionWithNoCover_IsDimensionedByItsDiameterAlone()
        {
            PileTypeSchedule type = RebarXSheet2Tests.P1();
            Assert.Equal(new[] { "Ø1200" }, SectionScene.Dimensions(type.Mark, 1200, 0, 10).Select(d => d.Text));
            Assert.Equal(new[] { "Ø1200" }, SectionScene.Dimensions(type.Mark, 1200, double.NaN, 10).Select(d => d.Text));
        }

        [Theory]
        [InlineData(250.0)]
        [InlineData(300.0)]
        [InlineData(600.0)]
        public void ASmallPilesTitle_AtTheCoarserScale_StaysWholeInItsUnit(double diameter)
        {
            // At 1:20 a small pile's circle is narrower than its title, which then moves right, never cut at the unit's edge.
            PileTypeSchedule type = RebarXSheet2Tests.Type(diameter, 9000, new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 6, 12) },
                                                           new[] { new SpiralZoneRow(0, "P1", 0, 9000, 8, 150) });
            SectionCut cut = PileSections.CutsOf(type)[0];
            var unit = new Bounds(300, 100, 300 + SectionUnits.Width(type, 20), 100 + SectionUnits.Height(type, 20));
            var view = new Viewport("section-A", SectionScene.OnSheet(type, cut, 20, "v1"), RebarXSheet2.Placed(unit, 20, 1, SectionUnits.Axis(unit, type, 20)));
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            foreach (Label line in view.Scene.Layers.Single(l => l.Id == "title").Primitives.Cast<Label>())
            {
                Bounds box = RebarXSheet2Tests.OnPaper(view, line, font);
                Assert.True(unit.Contains(box), line.Text + " " + box + " passes " + unit);
            }
        }

        [Fact]
        public void TheWindowsSection_KeepsItsOwnCaption_WithNoTitleInTheDrawing()
        {
            // The Drawing pane names each section over its canvas, where a scale on paper means nothing.
            PileTypeSchedule p1 = RebarXSheet2Tests.P1();
            Assert.DoesNotContain(SectionScene.Draw(p1, PileSections.CutsOf(p1)[0], "v1").Layers, l => l.Id == "title");
        }

        [Theory]
        [InlineData(1500.0, 100.0)]
        [InlineData(1900.0, 200.0)]
        [InlineData(850.0, 200.0)]
        public void Sheet3_NoWordsStandOnACentringMark(double diameter, double pitch)
        {
            // #1864: the frame's bottom mark stood between "=" and "4,750" in the label under the last ring, read as a 1.
            int zones = diameter == 1500 ? 4 : 3;
            double Down(int i) => 18000.0 * i / zones;
            PileTypeSchedule type = RebarXSheet2Tests.Type(diameter, 18000, TwoRuns(),
                Enumerable.Range(0, zones).Select(i => Spiral(i, Down(i), Down(i + 1), pitch + 25 * (i % 3))).ToArray(), null,
                new[] { new RingZoneRow(0, "P1", 0, 9000, 20, 2000), new RingZoneRow(1, "P1", 9000, 18000, 20, 3000) });
            PlatformSheet sheet = Sheet3(type);
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            double middle = SheetSize.A1.Width / 2, end = SheetFrame.DefaultMarginMm + SheetFrame.CentringMarkReachMm;
            foreach (Viewport view in Named(sheet, "section-").Concat(Named(sheet, "details-")))
            {
                Assert.True(RebarXSheet3.Room.Contains(view.Paper), view.Id + " " + view.Paper + " passes the room.");
                foreach (Label words in view.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>())
                {
                    Bounds box = RebarXSheet2Tests.OnPaper(view, words, font);
                    Assert.True(box.MaxX < middle - 0.5 || box.MinX > middle + 0.5 || (box.MinY > end && box.MaxY < SheetSize.A1.Height - end),
                                "«" + words.Text + "» " + box + " stands on a centring mark.");
                }
            }
        }

        [Fact]
        public void Sheet2_TheElevationsLevelsCutLettersAndCapTop_KeepTheirSides()
        {
            // #1864: which side of its place each of these is written on. Turned, a level or a letter runs into the pile, and
            // CAP TOP leaves the cap.
            Viewport elevation = Sheet2(RebarXSheet2Tests.Type(1200, 18000, TwoRuns(), new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 18000, 150) }, 1500), 3)
                                 .Find(RebarXSheet2.ElevationId);
            Label[] words = elevation.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().ToArray();
            string[] Sides(Func<Label, bool> which) => words.Where(which).Select(l => l.Text + " " + l.Alignment).ToArray();

            Assert.Single(words, l => l.Text.StartsWith("CUT-OFF") && l.Alignment == LabelAlignment.BottomRight);
            Assert.Equal(new[] { "A BottomCentre", "B BottomCentre", "C BottomCentre" }, Sides(l => l.Text.Length == 1 && l.Anchor.X < 0));
            Assert.Equal(new[] { "A MiddleLeft", "B MiddleLeft", "C MiddleLeft" }, Sides(l => l.Text.Length == 1 && l.Anchor.X > 0));
            Label cap = Assert.Single(words, l => l.Text.StartsWith("CAP TOP", StringComparison.Ordinal));
            Assert.Equal(LabelAlignment.BottomRight, cap.Alignment);
        }

        [Fact]
        public void Sheet2_TheElevation_ShowsThePilesDiameterOverItsTop_AndTheCoverNearItsFoot()
        {
            // #1412, as rev 7 draws the elevation (docs/rebarx/pages/2026-12-16-drawing-sheet-elevation-full/build.py): the
            // pile's diameter on a line 8 mm over its top, face to face (:384-389), and a callout COVER 75, 750 mm over the
            // cage's foot, its dot on the pile's right face and a line from there in over the cover (:234, :423-425).
            foreach ((PileTypeSchedule type, string diameter, string words) in new[]
            {
                (RebarXSheet2Tests.P1(), "Ø1200", "COVER 75"), (Three(2000), "Ø2000", "COVER 75"), (Covered(62.5), "Ø1200", "COVER 62.5"),
            })
            {
                Viewport view = Sheet2(type, 3).Find(RebarXSheet2.ElevationId);
                Primitive[] drawn = view.Scene.Layers.Single(l => l.Id == "annotation").Primitives.ToArray();
                double half = type.Row.Diameter / 2000, length = type.Row.CageLength / 1000;      // m
                Dimension width = Assert.Single(drawn.OfType<Dimension>(), d => d.From.Y == d.To.Y);
                Assert.Equal((diameter, 3.5, SizeUnit.Paper), (width.Text, width.Size, width.Unit));
                Assert.Equal((new Point2(-half, 0), new Point2(half, 0)), (width.From, width.To));
                // Bare on the cap's fill, as SOFFIT and CAP TOP are.
                Assert.False(width.Halo);
                Near(8, view.Transform.ToPaper(new Point2(0, width.Offset)).Y - view.Transform.ToPaper(new Point2(0, 0)).Y);

                Label cover = Assert.Single(drawn.OfType<Label>(), l => l.Text.StartsWith("COVER", StringComparison.Ordinal));
                Assert.Equal(words, cover.Text);
                int at = Array.IndexOf(drawn, cover);
                var dot = Assert.IsType<Marker>(drawn[at - 2]);
                Near(half, dot.Point.X);
                Near(-(length - 0.75), dot.Point.Y);
                Point2[] line = Assert.IsType<Polyline>(drawn[at + 1]).Points.ToArray();
                Assert.Equal(new[] { Math.Round(half - type.Cover / 1000, 9), Math.Round(half, 9) }, line.Select(p => Math.Round(p.X, 9)));
                Assert.All(line, p => Near(dot.Point.Y, p.Y));
            }
        }

        [Fact]
        public void TheElevationsCover_StandsClearOfACutsLevel()
        {
            // The bars change at 4.5 m, so a cut runs 750 mm over the foot, where the cover would else stand.
            PileTypeSchedule type = RebarXSheet2Tests.Type(600, 6000,
                new[] { new LongitudinalZoneRow(0, "P1", 0, 4500, 12, 25), new LongitudinalZoneRow(1, "P1", 4500, 6000, 6, 25) },
                new[] { Spiral(0, 0, 1200, 100), Spiral(1, 1200, 6000, 150) }, null);
            Assert.Contains(PileSections.CutsOf(type), cut => Math.Abs(cut.At - 5250) < 1e-6);
            double ratio = RebarXSheet2.ElevationRatioOf(type), exaggeration = RebarXSheet2.ElevationExaggeration(type);
            Label cover = Assert.Single(ElevationScene.Draw(type, "v1", exaggeration, null, ratio).Layers.SelectMany(l => l.Primitives).OfType<Label>(),
                                        l => l.Text.StartsWith("COVER ", StringComparison.Ordinal));
            Assert.All(PileSections.CutsOf(type), cut =>
                Assert.True(Math.Abs(-cover.Anchor.Y * 1000 - cut.At) * exaggeration / ratio >= 1.45 * 3.5 - 1e-6, "The cover stands on cut " + cut.Letter + "."));
        }

        [Theory]
        // With section places, an inner pattern crosses the figure over the head even with three zones. Sheet 2 refuses
        // four zones today (#1655), so the elevation is drawn on its own, at its scale across.
        [InlineData(1200.0, 9000.0, 1500.0, 3, true)]
        [InlineData(1200.0, 9000.0, 1500.0, 4, true)]
        // Long piles are drawn narrow (ElevationRatioOf): the bars would pass behind the figure, and in the last the cap's top too.
        [InlineData(1000.0, 30000.0, 1000.0, 1, true)]
        [InlineData(1000.0, 25000.0, 900.0, 1, true)]
        [InlineData(1200.0, 30000.0, 700.0, 1, true)]
        // Drawn 14 mm wide, narrower than its figure.
        [InlineData(1200.0, 18000.0, 500.0, 1, true)]
        // A thin cap whose top alone would run through the figure, and no cap at all.
        [InlineData(1200.0, 18000.0, 400.0, 1, true)]
        [InlineData(900.0, 20000.0, 600.0, 1, true)]
        [InlineData(900.0, 31000.0, 900.0, 1, true)]
        [InlineData(750.0, 25000.0, 750.0, 1, true)]
        [InlineData(1200.0, 18000.0, null, 1, false)]
        // The top of the pile head's dashed box alone: just inside a cap's top, and over bars without a cap.
        [InlineData(900.0, 30000.0, 900.0, 1, true, 20.0)]
        [InlineData(1200.0, 45000.0, null, 1, true)]
        public void TheElevationsDiameter_StandsWhereNoLineRunsThroughIt(double diameter, double cage, double? cap, int zones, bool under, double bar = 25)
        {
            PileTypeSchedule type = RebarXSheet2Tests.Type(diameter, cage,
                Enumerable.Range(0, zones).Select(i => new LongitudinalZoneRow(i, "P1", cage / 5 * i, i == zones - 1 ? cage : cage / 5 * (i + 1), 6 * (zones - i) + 6, bar)).ToArray(),
                new[] { Spiral(0, 0, cage, 150) }, cap);
            double ratio = RebarXSheet2.ElevationRatioOf(type), exaggeration = RebarXSheet2.ElevationExaggeration(type), down = exaggeration * 1000 / ratio;
            Scene elevation = ElevationScene.Draw(type, "v1", exaggeration, null, ratio);
            // With the pile head's box, as sheet 2 adds it.
            Layer box = HeadDetailScene.OnElevation(type, HeadDetailScene.PlanOf(type, 177.88, 114.25), elevation, ratio, exaggeration, 110 * ratio, 100);
            Primitive[] drawn = elevation.Layers.Concat(new[] { box }).SelectMany(l => l.Primitives).ToArray();
            Dimension width = Assert.Single(drawn.OfType<Dimension>(), d => d.From.Y == d.To.Y);
            Assert.False(width.Halo);
            Assert.Equal(DimensionTextSide.Above, width.TextSide);
            Label name = Assert.Single(drawn.OfType<Label>(), l => l.Text == "ELEVATION P1 \u00B7 NTS");
            Near(under ? -cage / 1000 : 0, width.From.Y);
            Near(under ? -7 : 8, width.Offset * down);
            Near(under ? -18.5 : -13, (name.Anchor.Y + cage / 1000) * down);

            // The figure's letters, mm of paper from the axis and from the line: 3.5 mm tall, 1.1 to 1.6 over it, 2.9 mm a character. They
            // stand over the pile's own width, or, where that is too narrow for them, clear of its right face, on the line run out.
            double line = (width.From.Y + width.Offset) * down, half = width.Text.Length * 2.9 / 2, face = diameter / 2 / ratio, middle = 0;
            if (width.TextAt.HasValue)
            {
                Assert.True(half + 0.25 > face, "The figure had room between the extension lines.");
                middle = width.TextAt.Value.X * 1000 / ratio;
                Near(line, width.TextAt.Value.Y * down);
                Assert.True(middle - half > face + 1.6, "The right extension line runs through the figure.");
            }
            else Assert.True(half < face, "The extension lines run through the figure.");
            foreach (Polyline p in drawn.OfType<Polyline>())
                for (int i = 1; i < p.Points.Count; i++)
                {
                    double x0 = p.Points[i - 1].X * 1000 / ratio, x1 = p.Points[i].X * 1000 / ratio, y0 = p.Points[i - 1].Y * down, y1 = p.Points[i].Y * down;
                    Assert.False(Math.Min(x0, x1) < middle + half && Math.Max(x0, x1) > middle - half && Math.Min(y0, y1) < line + 5.1 && Math.Max(y0, y1) > line + 1.1,
                                 p.Stroke.Role + " runs through the figure.");
                }
        }

        [Fact]
        public void Sheet2_TheElevationsCover_TakesAFreePlace_AndMovesNoOtherCallout()
        {
            // Leave the same 450 mm cage inside the concrete when removing the 75 mm cover on both sides.
            Viewport Elevation(double side)
            {
                var project = new PileProject(new PilePreferences(12000, 60, 60, 60, 100, cover: side, elevation: new ElevationOptions(ElevationProfile.Detailed)),
                    new[] { new PileTypeRow(0, "P1", 450 + 2 * side, null, 1500, 4) },
                    new[] { new LongitudinalZoneRow(0, "P1", 0, 900, 12, 25), new LongitudinalZoneRow(1, "P1", 900, 1500, 6, 25) },
                    new[] { Spiral(0, 0, 200, 100), Spiral(1, 200, 500, 150), Spiral(2, 500, 1500, 200) },
                    new[] { new RingZoneRow(0, "P1", 0, 1500, 20, 2000) }, new PileRow[0]);
                return Sheet2(PileSchedule.Build(project).Types.Single(), 3).Find(RebarXSheet2.ElevationId);
            }
            Label[] Column(Viewport elevation) => elevation.Scene.Layers.Single(l => l.Id == "annotation").Primitives.OfType<Label>()
                .Where(l => l.Alignment == LabelAlignment.MiddleLeft && l.Text.Length > 1).ToArray();
            Viewport view = Elevation(75);
            Label[] lines = Column(view);
            Label cover = Assert.Single(lines, l => l.Text == "COVER 75");
            double at = view.Transform.ToPaper(cover.Anchor).Y;
            Assert.InRange(cover.Anchor.Y, -1.5, 0);
            var toe = view.Scene.Layers.Single(l => l.Id == "detail-box.toe");
            double caption = view.Transform.ToPaper(toe.Primitives.OfType<Label>().Single().Anchor).Y;
            double leader = toe.Primitives.OfType<Polyline>().Last().Points.Max(p => view.Transform.ToPaper(p).Y);
            Assert.All(lines, line =>
            {
                double centre = view.Transform.ToPaper(line.Anchor).Y;
                Assert.True(centre - caption > RebarXSheet2.TextMm && centre - leader > RebarXSheet2.TextMm / 2, line.Text);
            });
            // #2156 leaves 75 mm at each end. At 1:20 across and (1500 + 1425) / 524 down, the three
            // flat half turns take 3 x 24 x 5.58206 / 20 = 20.095 mm. The first front centre is 75 + 20.095 + 75.
            // Counting up from 1425 - 20.095 gives the bar at minus 3 pitches of 200 and the last spiral at
            // minus 350. Each following row adds 1.45 x 3.5 x 5.58206 = 28.329 mm, including both TOPs.
            Label[] others = lines.Where(l => l != cover).ToArray();
            Assert.Equal(new[] { -0.1701, -0.1984, -0.5, -0.5283, -0.5567, -0.8049, -0.8332, -1.0549, -1.0832, -1.1116 },
                         others.Select(l => Math.Round(l.Anchor.Y, 4)));
            Assert.Equal(new[] { "+1.5 TURNS AT TOP", "TOP 0.200", "TOP 0.500", "+1.5 TURNS AT TOE" },
                         new[] { others[1].Text, others[4].Text, others[8].Text, others[9].Text });
            Assert.Equal(Column(Elevation(0)).Select(l => (l.Text, l.Anchor.Y)), others.Select(l => (l.Text, l.Anchor.Y)));
            Assert.All(lines.Where(l => l != cover), l => Assert.True(Math.Abs(view.Transform.ToPaper(l.Anchor).Y - at) >= 1.45 * 3.5 - 0.01, l.Text));
        }

        /// <summary>A crowded column gives up the pitch changes' levels before the end turns.</summary>
        [Fact]
        public void Lower_spirals_in_a_short_cage_keep_both_turns()
        {
            // Ten 60 mm stretches between the two 75 mm end covers.
            var zones = Enumerable.Range(0, 10).Select(i => Spiral(i, i == 0 ? 0 : 75 + 60 * i,
                i == 9 ? 750 : 135 + 60 * i, i % 2 == 0 ? 100 : 120)).ToArray();
            var project = new PileProject(new PilePreferences(12000, 60, 60, 60, 100, cover: 75, elevation: new ElevationOptions(ElevationProfile.Detailed)),
                new[] { new PileTypeRow(0, "P1", 600, null, 750, 4) }, new[] { new LongitudinalZoneRow(0, "P1", 0, 750, 12, 25) },
                zones, Array.Empty<RingZoneRow>(), Array.Empty<PileRow>());
            var type = PileSchedule.Build(project).Types.Single();
            double ratio = RebarXSheet2.ElevationRatioOf(type), exaggeration = RebarXSheet2.ElevationExaggeration(type);
            // One pitch clear of the top and each cut, at 5.075 x (750 + 1425) / 524 = 21.065 mm per row.
            // At most 2 rows before the first cut, 3 in the next 97.5 mm, 1 in each of eight 60 mm gaps
            // and 4 after the last cut. Only 17 places for 10 pitches, 9 TOPs, 2 turns, a bar and cover (23).
            Assert.Equal(21.065, 1.45 * 3.5 * ratio / exaggeration, 3);
            Assert.Equal(new[] { 67.5, 165, 225, 285, 345, 405, 465, 525, 585, 645 }, PileSections.CutsOf(type).Select(c => c.At));
            string[] Column(Scene scene) => scene.Layers.Single(l => l.Id == "annotation").Primitives.OfType<Label>()
                .Where(l => l.Alignment == LabelAlignment.MiddleLeft && l.Text.Length > 1).Select(l => l.Text).ToArray();
            string[] shortColumn = Column(Sheet2(type, 3).Find(RebarXSheet2.ElevationId).Scene);
            Assert.Equal(10, shortColumn.Count(t => t.Contains(" H12 @")));
            Assert.Equal(new[] { "+1.5 TURNS AT TOP", "+1.5 TURNS AT TOE" },
                         shortColumn.Where(t => t.StartsWith("TOP ", StringComparison.Ordinal) || t.StartsWith("+", StringComparison.Ordinal)));
            // Twice the paper height admits all nine starts, from 135 to 615 mm.
            string[] tall = Column(ElevationScene.Draw(type, "v1", exaggeration, null, ratio / 2));
            Assert.Equal(23, tall.Length);
            // Counts go before starts. With room each repeated middle mark names one bar.
            // The end bars have their own extra turns.
            Assert.Equal(8, tall.Count(t => t.Contains(" 1 H12 @")));
            Assert.Equal(shortColumn.OrderBy(t => t), tall.Where(t => !t.StartsWith("TOP ", StringComparison.Ordinal))
                .Select(t => t.Replace(" 1 H12 @", " H12 @")).OrderBy(t => t));
            Assert.Equal(zones.Skip(1).Select(z => FormattableString.Invariant($"TOP {z.From / 1000:0.000}")),
                         tall.Where(t => t.StartsWith("TOP ", StringComparison.Ordinal)));
        }

        [Fact]
        public void Holding_NamesTheSheet_ItsDrawingDoesNotFit()
        {
            // A drawing that passes its box is refused, never clipped, on the sheet it is on: P1's section in a box 100 mm wide.
            PileTypeSchedule p1 = RebarXSheet2Tests.P1();
            SectionCut cut = PileSections.CutsOf(p1)[0];
            var small = new Bounds(300, 100, 400, 250);
            var drawn = new Viewport("section-A", SectionScene.Draw(p1, cut, "v1"), PaperTransform.AtRatio(small, 10, 1, new Point2(-0.02, 0)));
            Assert.EndsWith(": the pile type does not fit sheet 2.", Assert.Throws<InvalidOperationException>(() => RebarXSheet2.Holding(drawn)).Message);
            Assert.EndsWith(": the pile type does not fit sheet 3.",
                            Assert.Throws<InvalidOperationException>(() => RebarXSheet2.Holding(drawn, RebarXSheet3.Number)).Message);

            // The sections sheet lays its sections out as its own, and holds each drawing on it.
            Assert.Equal(RebarXSheet3.Number, RebarXSheet3.Layout(Four(1200)).Sheet);
            var sections = new SectionsLayout(RebarXSheet2.SectionRatio, RebarXSheet3.Number);
            sections.Add(cut, small, Array.Empty<DetailItem>(), new Bounds(406, 100, 531, 250));
            Assert.EndsWith(": the pile type does not fit sheet 3.",
                            Assert.Throws<InvalidOperationException>(() => sections.Viewports(p1, "v1").ToList()).Message);

            // So are its details: A's spiral in a box 20 mm wide, beside a unit that holds its section.
            var unit = new Bounds(300, 100, 300 + SectionUnits.Width(p1, 10), 100 + SectionUnits.Height(p1, 10));
            var details = new SectionsLayout(RebarXSheet2.SectionRatio, RebarXSheet3.Number);
            details.Add(cut, unit, RebarXSheet2.Assign(PileSections.CutsOf(p1))[0], new Bounds(unit.MaxX + 6, unit.MinY, unit.MaxX + 26, unit.MaxY));
            var narrow = Assert.Throws<InvalidOperationException>(() => details.Viewports(p1, "v1").ToList());
            Assert.StartsWith("The box \"details-A\" ", narrow.Message);
            Assert.EndsWith(": the pile type does not fit sheet 3.", narrow.Message);

            // Sheet 2 lays its sections out as its own, so their refusals name sheet 2.
            Assert.Equal(2, RebarXSheet2.Layout.Of(p1).Sections.Sheet);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        public void Sheet3_AGrownUnit_CountsAtItsGrownHeight_WhereTheColumnBreaks(int grown)
        {
            // A and B are the alternative locations of the long spiral. C and D repeat the same mark.
            double[] pitches = { 100, 100 };
            pitches[grown] = 300;
            PileTypeSchedule type = RebarXSheet2Tests.Type(800, 18000, TwoRuns(),
                new[] { Spiral(0, 0, 3000, pitches[0]), Spiral(1, 3000, 6000, pitches[1]), Spiral(2, 6000, 15000, 150), Spiral(3, 15000, 18000, 100) });
            IReadOnlyList<IReadOnlyList<DetailItem>> assigned = RebarXSheet2.Assign(PileSections.CutsOf(type));
            Assert.Equal(5, assigned.Count);

            double grownHeight = SectionUnits.HeightWith(type, assigned[grown], 10);
            double other = SectionUnits.HeightWith(type, assigned[1 - grown], 10);
            Assert.True(grownHeight > other + 100);
            PlatformSheet sheet = Sheet3(type);
            CheckRows(type, sheet, 10);
            Viewport[] rows = Named(sheet, "details-");
            Near(grownHeight, rows[grown].Paper.Height);
            Near(rows[0].Paper.MaxY, rows[3].Paper.MaxY);
            Near(rows[0].Paper.MaxX + 6, sheet.Find("section-D").Paper.MinX);
            Near(rows[3].Paper.MinX, rows[4].Paper.MinX);
            Assert.True(rows.Take(4).Sum(r => r.Paper.Height) + 6 > RebarXSheet3.Room.Height);
        }

        [Fact]
        public void Sheet3_TitleBlock_NamesTheSectionsSheet_AndTheBlocksStandAsOnSheet2()
        {
            // The title names the type. The subtitle and drawing number identify sheet 3.
            PileTypeSchedule type = Four(1200);
            PlatformSheet three = Sheet3(type), two = Sheet2(type, 4);
            string[] texts = TitleBlockTexts(three);
            Assert.Contains("PILE TYPE P1", texts);
            Assert.Contains("24 PILES \u00B7 DIAMETER 1200 \u00B7 SECTIONS, SPIRAL AND RING DETAILS", texts);
            Assert.Contains("PRJ-RX-P1-03", texts);
            Assert.Contains("3 OF 4", texts);

            // The notes stay fixed (#660). The legend takes its height from this sheet's entries.
            RebarXScheduleSheetTests.SamePaper(two.Viewports[0], three.Viewports[0]);
        }

        [Fact]
        public void Sheet3_TooWideAt1To10_IsDrawnAt1To20()
        {
            // At 1:20 the four rows fit in one column, with both developments beside each cut.
            PileTypeSchedule type = Four(1500);
            PlatformSheet sheet = Sheet3(type);
            Near(20, RebarXSheet3.SectionRatioOf(type));
            Viewport[] sections = Named(sheet, "section-"), details = Named(sheet, "details-");
            Assert.Equal(4, sections.Length);
            Assert.Equal(4, details.Length);
            Assert.All(sections.Concat(details), v => Near(20, v.Transform.Ratio));
            CheckRows(type, sheet, 20);
            CentredColumn(sheet);
            Near(10 + (671 - 122.04 - 6 - 181) / 2, sections[0].Paper.MinX);
            Assert.All(details, d => Near(181, d.Paper.Width));
        }

        // A short drawing must never truncate a stock bar to make the layout fit (#1892).
        [Fact]
        public void Sheet3_ShortOfRoom_PreservesTheFullScheduledSpiralAtEveryCut()
        {
            PileTypeSchedule type = RebarXSheet2Tests.Type(2650, 18000,
                Enumerable.Range(0, 6).Select(i => new LongitudinalZoneRow(i, "P1", i * 3000, (i + 1) * 3000, 40 - i, 25)).ToArray(),
                new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 6000, 340), Spiral(2, 6000, 15000, 330), Spiral(3, 15000, 18000, 340) }, null,
                Enumerable.Range(0, 3).Select(i => new RingZoneRow(i, "P1", i * 6000, (i + 1) * 6000, new[] { 16, 20, 25 }[i], 2000)).ToArray());
            Assert.Equal(6, PileSections.CutsOf(type).Count);
            PlatformSheet sheet = Sheet3(type);
            CheckRows(type, sheet, 40);
            var cuts = PileSections.CutsOf(type);
            foreach (var cut in cuts)
            {
                var view = sheet.Find(RebarXSheet2.DetailsSlotId(cut));
                var coil = view.Scene.Layers.Single(l => l.Id == "details").Primitives.OfType<Polyline>().ToArray();
                Assert.Contains(coil, p => p.Stroke.Kind == LineKind.Dashed);
                var bar = PileSections.SpiralBars(type, cut.Spiral).Select(p => p.Bar)
                    .First(b => coil[0].Entity.Equals(new EntityRef(PileEntities.Bar, b.Mark)));
                double expectedRise = bar.C.Value * bar.B.Value;
                double start = coil[0].Points[0].Y;
                Assert.Contains(coil, p => Math.Abs((start - p.Points.Last().Y) * 1000 - expectedRise) <= Tolerance);
            }
        }

        // Every spiral zone needs the corresponding ring mark at that particular cut (#1976).
        [Theory]
        [InlineData(1500.0, 10)]
        [InlineData(2000.0, 8)]
        public void Sheet3_WithManyCuts_HasRoomForTheRingsLines(double diameter, int zones)
        {
            double cage = zones * 3000;
            PileTypeSchedule type = RebarXSheet2Tests.Type(diameter, cage,
                new[] { new LongitudinalZoneRow(0, "P1", 0, cage / 2, 16, 32), new LongitudinalZoneRow(1, "P1", cage / 2, cage, 16, 25) },
                Enumerable.Range(0, zones).Select(i => Spiral(i, i * 3000, (i + 1) * 3000, i % 2 == 0 ? 100 : 150)).ToArray());
            PlatformSheet sheet = Sheet3(type);
            CheckRows(type, sheet, zones == 10 ? 20 : 30);
            Assert.Equal(zones, Named(sheet, "details-").Length);
        }

        [Fact]
        public void Sheet3_TooWideEvenWithoutDetails_IsRefused_NamingTheBox()
        {
            var wide = Four(3300);
            CheckRows(wide, Sheet3(wide), 30);
            // Even without its developments a 10 m pile cannot fit four cuts on this sheet.
            PileTypeSchedule type = Four(10000);
            var e = Assert.Throws<InvalidOperationException>(() => Sheet3(type));
            Assert.StartsWith("The box \"section-A\" ", e.Message);
            Assert.EndsWith(" passes the frame's drawing area (10, 10)-(831, 584). The sections at 1:25 do not fit the pile type's sections sheet.",
                            e.Message);
        }
        // The line names the cuts from the first to the last, however many there are: five cuts are A TO E (#1597's tests
        // review, SHOULD-6).
        [Fact]
        public void Sheet2_NamesEveryCut_ItSendsToSheet3_FromTheFirstToTheLast()
        {
            PileTypeSchedule type = Five(1200);
            Assert.Equal("ABCDE", string.Concat(PileSections.CutsOf(type).Select(c => c.Letter)));
            Label see = Assert.Single(Sheet2(type, 4).Viewports[0].Scene.Layers.Single(l => l.Id == RebarXSheet2.SeeSectionsId)
                                                     .Primitives.OfType<Label>());
            Assert.Equal("SECTIONS A TO E: SEE SHEET 3", see.Text);
        }

        // #1597. Slots and DetailsLeftOut must report the same refusal as Of.
        [Fact]
        public void SlotsAndDetailsLeftOut_RefuseATypeNoStepFitsForItsBoxes_InOfsWords()
        {
            PileTypeSchedule At(double diameter) => RebarXSheet2Tests.Type(diameter, 18000, TwoRuns(), new[] { Spiral(0, 0, 18000, 150) });
            var fits = At(4500);
            CheckRows(fits, Sheet2(fits, 3), 50);
            PileTypeSchedule type = At(5200);
            Assert.Equal("AB", string.Concat(PileSections.CutsOf(type).Select(c => c.Letter)));
            string refused = Assert.Throws<InvalidOperationException>(() => Sheet2(type, 3)).Message;
            Assert.Contains("and 2 sections at 1:25", refused);
            Assert.EndsWith("does not fit sheet 2.", refused);
            Assert.Equal(refused, Assert.Throws<InvalidOperationException>(() => RebarXSheet2.Slots(type)).Message);
            Assert.Equal(refused, Assert.Throws<InvalidOperationException>(() => RebarXSheet2.DetailsLeftOut(type)).Message);
        }

        // A pile whose number of main bars changes five times in a 30 m cage, bars of 12 m, one spiral and one ring zone (#2483).
        internal static PileTypeSchedule FiveChanges(double diameter, double? cap)
            => RebarXSheet2Tests.Type(diameter, 30000,
                                      Enumerable.Range(0, 6).Select(i => new LongitudinalZoneRow(i, "P1", i * 5000, (i + 1) * 5000, 20 - 2 * i, 32)).ToArray(),
                                      new[] { Spiral(0, 0, 30000, 150) }, cap, below: 100);

        // A 30 m pile whose main bars go down by two at each of the counts, with one spiral.
        internal static PileTypeSchedule Counts(int counts, double diameter, SectionOptions sections = null)
            => RebarXSheet2Tests.Type(diameter, 30000,
                                      Enumerable.Range(0, counts).Select(i => new LongitudinalZoneRow(i, "P1", i * 30000.0 / counts, (i + 1) * 30000.0 / counts, 32 - 2 * i, 32)).ToArray(),
                                      new[] { Spiral(0, 0, 30000, 150) }, below: 100, sections: sections);

        // A repeated mark now occupies a box in each column. Fit them all first (#2575).
        [Theory]
        [InlineData(9, 2200.0, 30.0)]
        [InlineData(9, 2600.0, 40.0)]
        [InlineData(12, 2200.0, 40.0)]
        [InlineData(12, 2600.0, 50.0)]
        public void RepeatedMarks_HaveRoomAtEveryCutAcrossColumns(int counts, double diameter, double ratio)
        {
            PileTypeSchedule type = Counts(counts, diameter, Detailed);
            SectionsLayout laid = RebarXSheet3.Layout(type);
            Assert.Equal(ratio, laid.Ratio);
            Assert.Equal(PileSections.CutsOf(type).Count, laid.Units.Count);
            Assert.Null(RebarXSheet2.DetailsWarning(type));          // no detail is left out for it
            var columns = laid.Units.GroupBy(u => u.Section.MinX).OrderBy(c => c.Key).ToList();
            Assert.Equal(2, columns.Count);
            Assert.All(laid.Units, u => { Assert.NotNull(u.DetailsBox); Assert.Equal(2, u.Details.Count); });
            double Right(IEnumerable<SectionsLayout.Unit> column) => column.Max(u => Math.Max(u.Section.MaxX, u.DetailsBox?.MaxX ?? 0));
            for (int i = 1; i < columns.Count; i++)
                Assert.Equal(SectionUnits.DetailsGapMm, columns[i].Key - Right(columns[i - 1]), 6);
            // The group stands in the room's middle.
            Assert.Equal(columns[0].Key - RebarXSheet3.Room.MinX, RebarXSheet3.Room.MaxX - Right(columns.Last()), 6);
            Assert.True(columns[0].Key >= RebarXSheet3.Room.MinX);
            // Every name stands right of the bar it points to, so none covers it.
            var leaders = laid.Viewports(type, "v1").SelectMany(v => v.Scene.Layers).Where(l => l.Id == "callouts").SelectMany(l => l.Primitives).OfType<Polyline>().ToList();
            Assert.NotEmpty(leaders);
            Assert.All(leaders, l => Assert.True(l.Points[0].X < l.Points[1].X));
        }

        [Fact]
        public void RepeatedSpiral_WithNoRing_UsesOneBoxPerSection()
        {
            PileTypeSchedule type = RebarXSheet2Tests.Type(2750, 30000,
                Enumerable.Range(0, 8).Select(i => new LongitudinalZoneRow(i, "P1", i * 3750, (i + 1) * 3750, 32 - 2 * i, 32)).ToArray(),
                new[] { Spiral(0, 0, 30000, 2000) }, below: 100, rings: new RingZoneRow[0]);
            Assert.Null(RebarXSheet2.DetailsWarning(type));
            var rows = RebarXSheet3.Layout(type).Units;
            Assert.Equal(8, rows.Count);
            Assert.All(rows, u => Assert.Equal(DetailKind.Spiral, Assert.Single(u.Details).Kind));
        }

        [Fact]
        public void ColumnsWithoutDevelopments_ReserveNoEmptyBoxes()
        {
            var options = new SectionOptions(SectionProfile.Custom, spiralDetail: false, ringDetail: false);
            var bare = RebarXSheet3.Layout(Counts(5, 2200, options));
            Assert.All(bare.Units, u => { Assert.Empty(u.Details); Assert.Null(u.DetailsBox); });
            SectionsLayout laid = RebarXSheet3.Layout(Counts(5, 2200));
            Assert.Equal(30, laid.Ratio);
            Assert.All(laid.Units, u => Assert.NotNull(u.DetailsBox));
        }

        // How many bar names stand on their section: the name starts short of the circle's edge at its height.
        private static int NamesOnSections(PlatformSheet sheet, double diameter)
            => Named(sheet, "section-").Sum(v =>
            {
                double mm = 1000 / v.Transform.Ratio, r = diameter / 2 / v.Transform.Ratio;
                return v.Scene.Layers.Single(l => l.Id == "callouts").Primitives.OfType<Label>().Count(l =>
                {
                    double y = Math.Max(0, Math.Abs(l.Anchor.Y * mm) - RebarXSheet2.TextMm / 2);
                    return y < r && l.Anchor.X * mm - 0.8 < Math.Sqrt(r * r - y * y);
                });
            });

        // The names move out only if the unit's own width would put text on the section (#2604).
        [Theory]
        [InlineData(5, 1400.0)]
        [InlineData(5, 1800.0)]
        [InlineData(5, 2200.0)]
        [InlineData(5, 2600.0)]
        public void Sheet3_the_names_stand_clear_of_their_section(int counts, double diameter)
        {
            PileTypeSchedule type = Counts(counts, diameter, Detailed);
            SectionsLayout laid = RebarXSheet3.Layout(type);
            bool needsSpace = laid.NamesCover(type);
            PlatformSheet sheet = Sheet3(type);
            Assert.Equal(0, NamesOnSections(sheet, diameter));
            Assert.Equal(laid.Units.Where(u => u.Details.Count > 0).Select(u => u.DetailsBox.Value.MinX), Named(sheet, "details-").Select(v => v.Transform.Paper.MinX));
            Assert.Null(RebarXSheet2.DetailsWarning(type));
            Assert.All(laid.Units, u =>
            {
                double added = u.Section.Width - SectionUnits.Width(type, laid.Ratio);
                if (needsSpace) Assert.InRange(added, 1, 11.96 + 1e-6);
                else Near(0, added);
            });
            double right = laid.Units.Max(u => u.DetailsBox.Value.MaxX);

            double off = (laid.Units.Min(u => u.Section.MinX) - RebarXSheet3.Room.MinX - (RebarXSheet3.Room.MaxX - right)) / 2;
            Assert.InRange(Math.Abs(off), 0, diameter == 2200 ? 3.5 : 1e-6);
        }

        // The details move with the wider section in the same row on sheet 2.
        [Fact]
        public void Sheet2_the_names_stand_clear_of_their_section()
        {
            PileTypeSchedule type = OnSheet2(Detailed);
            PlatformSheet sheet = Sheet2(type, 3);
            Assert.All(Named(sheet, "section-"), v => Assert.Equal(20, v.Transform.Ratio));
            Assert.Equal(0, NamesOnSections(sheet, 1400));
            Bounds section = Named(sheet, "section-").First().Transform.Paper;
            Assert.Equal(SectionUnits.Width(type, 20) + 11.96, section.Width, 6);
            var rows = Named(sheet, "details-");
            Assert.Equal(3, rows.Length);
            Assert.All(rows, row => Assert.Equal(section.MaxX + SectionUnits.DetailsGapMm, row.Paper.MinX, 6));
        }

        internal static PileTypeSchedule OnSheet2(SectionOptions sections = null) => RebarXSheet2Tests.Type(1400, 30000,
            Enumerable.Range(0, 3).Select(i => new LongitudinalZoneRow(i, "P1", i * 10000, (i + 1) * 10000, 16 - 2 * i, 20)).ToArray(),
            new[] { Spiral(0, 0, 30000, 150) }, below: 100, sections: sections);

        // Names that are clear already stay where they are.
        [Fact]
        public void Names_clear_of_their_section_do_not_move()
        {
            PileTypeSchedule type = Counts(3, 2200, Detailed);
            SectionsLayout laid = RebarXSheet3.Layout(type);
            Assert.Equal(20, laid.Ratio);
            Assert.False(laid.NamesCover(type));
            Assert.All(laid.Units, u => Assert.Equal(SectionUnits.Width(type, laid.Ratio), u.Section.Width, 9));
        }

        [Fact]
        public void Sheet2_names_clear_of_their_section_do_not_move()
        {
            PileTypeSchedule type = Counts(2, 2200, Detailed);
            Assert.False(RebarXSheet3.Needed(type));
            List<Viewport> sections = Named(Sheet2(type, 3), "section-").ToList();
            Assert.NotEmpty(sections);
            Assert.All(sections, v => Assert.Equal(25, v.Transform.Ratio));
            Assert.All(sections, v => Assert.Equal(SectionUnits.Width(type, 25), v.Transform.Paper.Width, 9));
        }

        [Fact]
        public void Sheet2_FinalRingSpacing_AlsoStandsClearOfTheCircle()
        {
            var type = Counts(2, 1800, Detailed);
            PlatformSheet sheet = Sheet2(type, 3);
            var names = Named(sheet, "section-").SelectMany(v => v.Scene.Layers.Single(l => l.Id == "callouts").Primitives.OfType<Label>());
            Assert.Contains(names, n => n.Text.StartsWith("LAST ", StringComparison.Ordinal));
            Assert.Equal(0, NamesOnSections(sheet, 1800));
        }

        // Where the main bars' columns leave no width for both details, the toe's stands under the head's at the head's scale: the
        // sections are on sheet 3, so the column has the height (#2483).
        [Theory]
        [InlineData(1400.0, null)]
        [InlineData(1400.0, 1500.0)]
        [InlineData(3000.0, null)]
        [InlineData(3000.0, 1500.0)]
        public void The_toe_stands_under_the_head_where_the_two_have_no_width(double diameter, double? cap)
        {
            PileTypeSchedule type = FiveChanges(diameter, cap);
            PlatformSheet sheet = Sheet2(type, 4);
            Viewport View(string id) => sheet.Viewports.Single(v => v.Id == id);
            Viewport head = View(RebarXSheet2.HeadDetailSlot), toe = View(RebarXSheet2.ToeDetailSlot);
            Assert.Equal(head.Paper.MinX, toe.Paper.MinX, 9);
            Assert.Equal(8, head.Paper.MinY - toe.Paper.MaxY, 9);
            Assert.Equal(91, toe.Paper.Height, 9);
            Assert.Equal(head.Transform.Ratio, toe.Transform.Ratio);
            Assert.True(Math.Max(head.Paper.MaxX, toe.Paper.MaxX) < RebarXSheet2.BlocksColumn.MinX);
            // The line that sends to the sections sheet is under both, and the group stands in the frame's middle.
            Label see = Assert.Single(sheet.Viewports[0].Scene.Layers.Single(l => l.Id == RebarXSheet2.SeeSectionsId).Primitives.OfType<Label>());
            Assert.Equal("SECTIONS A TO F: SEE SHEET 3", see.Text);
            Assert.Equal(2, toe.Paper.MinY - see.Anchor.Y, 9);
            Assert.Equal(RebarXSheet2.Inside.MaxY - head.Paper.MaxY, see.Anchor.Y - RebarXSheet2.TitleMm - RebarXSheet2.Inside.MinY, 9);
            Assert.Null(RebarXSheet2.DetailsLeftOut(type));
        }

        // The head's detail over the toe's still takes the free height: a 4 m cap is drawn whole, and in its own box (#2483).
        [Fact]
        public void The_head_over_the_toe_takes_the_height_a_deep_cap_needs()
        {
            var layout = RebarXSheet2.Layout.Of(FiveChanges(1400, 4000));
            Assert.True(layout.Under);
            Assert.Equal(0, layout.HeadPlan.Cut);
            Assert.Equal(20, layout.HeadPlan.Ratio);       // in the head's first height it is whole only at 1:100
            Assert.Equal(20, layout.ToePlan.Ratio);
            Assert.True(layout.HeadDetail.Height > 4000 / layout.HeadPlan.Ratio);
            Assert.True(layout.HeadPlan.Foot + layout.HeadPlan.Above / layout.HeadPlan.Ratio <= layout.HeadDetail.Height + 1e-6);
        }

        // Where both have the width they stay side by side, on one foot.
        [Fact]
        public void The_toe_stays_beside_the_head_where_the_two_have_the_width()
        {
            PlatformSheet sheet = Sheet2(Five(1200), 4);
            Bounds head = sheet.Viewports.Single(v => v.Id == RebarXSheet2.HeadDetailSlot).Paper, toe = sheet.Viewports.Single(v => v.Id == RebarXSheet2.ToeDetailSlot).Paper;
            Assert.Equal(6, toe.MinX - head.MaxX, 9);
            Assert.Equal(head.MinY, toe.MinY, 9);
        }

        // A type of more than three cuts has the head and toe details alone in sheet 2's middle column. Runs enough widen the main
        // bars' column until even the head's, over the toe's, passes the blocks column: Of refuses the type, and Slots and
        // DetailsLeftOut refuse it in the same words (#1597's tests review, SHOULD-7).
        [Fact]
        public void SlotsAndDetailsLeftOut_RefuseATypeWhoseRowAlonePassesTheBlocks_InOfsWords()
        {
            Assert.NotNull(Sheet2(Runs(9, 1200), 4));
            PileTypeSchedule type = Runs(30, 1200);
            Assert.True(RebarXSheet3.Needed(type));
            string refused = Assert.Throws<InvalidOperationException>(() => Sheet2(type, 4)).Message;
            Assert.Contains(RebarXSheet2.HeadDetailSlot, refused);
            Assert.Equal(refused, Assert.Throws<InvalidOperationException>(() => RebarXSheet2.Slots(type)).Message);
            Assert.Equal(refused, Assert.Throws<InvalidOperationException>(() => RebarXSheet2.DetailsLeftOut(type)).Message);
        }
    }
}

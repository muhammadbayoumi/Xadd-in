using System;
using System.Collections.Generic;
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
    /// <summary>The lists on the drawing sheets and on their continuation sheet (#2403).</summary>
    public class RebarXListsSheetTests
    {
        private static readonly TitleBlock Title = new TitleBlock("[Owner]", "[Project]", "[Client]", "AB", "CD", "EF",
                                                                   TitleBlock.DefaultStatus, "PRJ-RX", null);
        private static readonly Party[] Parties = Array.Empty<Party>();
        private static readonly Revision[] Revisions = Array.Empty<Revision>();
        private static readonly TrueTypeFont Font = new TrueTypeFont(File.ReadAllBytes(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));

        // Case 21, as in SectionsSheetTests.
        private static readonly PileSchedule Trial = PileSchedule.Build(new PileProject(
            new PilePreferences(12000, 43.75, 50, 48, 80, cover: 100, projection: 53.125, embedment: 75, bottomCover: 100, lapSections: LapSections.WhereNeeded),
            new[] { new PileTypeRow(0, "TP1", 1000, 100, 24900, 4) },
            new[] { new LongitudinalZoneRow(0, "TP1", 0, 20900, 26, 32, 2), new LongitudinalZoneRow(1, "TP1", 20900, 24900, 26, 25, 2) },
            new[] { new SpiralZoneRow(0, "TP1", 0, 20900, 16, 150), new SpiralZoneRow(1, "TP1", 20900, 24900, 12, 150) },
            new[] { new RingZoneRow(0, "TP1", 0, 24900, 20, 2000) },
            Enumerable.Range(0, 4).Select(i => new PileRow(i, "P-0" + (i + 1), "TP1", 1000 + 3 * (i % 2), 2000 + 3 * (i / 2), -2, -27, cap: "PC1")).ToArray(),
            new[] { new PileCapRow(0, "PC1", 2500) }));
        private static readonly PileTypeSchedule Type = Trial.Types.Single();
        private static readonly IReadOnlyList<KeyPlanPile> Plan = Trial.KeyPlan(Type);
        private static IReadOnlyList<string> Notes(int count) => SheetNotes.Lines(Type, Trial.Preferences,
            Enumerable.Range(1, count).Select(i => "PROJECT NOTE " + i).ToArray());
        private static Reference[] Docs(int count) => Enumerable.Range(1, count).Select(i => new Reference(i, "LAYOUT", "D-" + i)).ToArray();

        private static readonly string LongNote = string.Join(" ", Enumerable.Repeat("CHECK THE PILE MARK AGAINST THE LAYOUT.", 5));

        [Theory]
        [InlineData(0, 1, "ALL 1 DOCUMENT")]
        [InlineData(1, 1, "AND 1 MORE DOCUMENT")]
        [InlineData(1, 2, "AND 2 MORE DOCUMENTS")]
        public void DocumentCountMatchesPrintedRows(int printed, int left, string summary)
            => Assert.Equal(summary, RebarXListsSheet.DocumentSummary(printed, left));

        [Fact]
        public void SingleColumnCountsAllDocumentsWhenOnlyTheSummaryFits()
        {
            var fit = RebarXListsSheet.Fit(SheetSize.A3, Type, Notes(100), Notes(0), Revisions, Docs(2), Plan);
            var result = RebarXListsSheet.Of(SheetSize.A3, fit, Title, Parties, "v", new List<string>().AddRange);
            Assert.Equal(2, result.Unprinted);
            var references = result.Sheet.Viewports[0].Scene.Layers.Single(l => l.Id == "lists.references.0");
            Assert.Contains("ALL 2 DOCUMENTS", references.Primitives.OfType<Label>().Select(l => l.Text));
            Assert.Contains(Words(result.Sheet), l => l.Text.Contains("AND " + result.UnprintedNotes + " MORE PROJECT NOTES"));
        }

        /// <summary>Wrapping keeps the numbers beside the same notes and project continuations unnumbered.</summary>
        [Fact]
        public void MeasuredNotes()
        {
            var own = Notes(0);
            var notes = own.Concat(new[] { " PROJECT NOTES:", " FIRST", "  " + LongNote }).ToArray();
            Assert.Same(notes, RebarXListsSheet.Fit(SheetSize.A1, Type, notes, own, Revisions, Docs(0), Plan, null).Notes);
            var lines = RebarXListsSheet.Fit(SheetSize.A1, Type, notes, own, Revisions, Docs(0), Plan, SheetFont.Width(Font)).Notes;
            Label[] Printed(IReadOnlyList<string> text) => SheetBlockContent.Notes(
                new Bounds(0, 0, RebarXSheet2.ColumnWidthMm, SheetBlockContent.NotesHeightMm(text.Count)), text).OfType<Label>().ToArray();
            var labels = Printed(lines);
            Assert.All(labels, l => Assert.True(l.Anchor.X + SheetFont.Width(Font)(l.Text) * l.Em <= RebarXSheet2.ColumnWidthMm - 1.5, l.Text));
            string[] Numbers(Label[] all) => all.Where(l => l.Anchor.X == 3)
                .Select(l => l.Text + all.Single(t => t.Anchor.Y == l.Anchor.Y && t != l).Text.Split(' ')[0]).ToArray();
            Assert.Equal(Numbers(Printed(own)), Numbers(labels));
            var project = lines.SkipWhile(s => s != " PROJECT NOTES:").Skip(1).ToArray();
            Assert.True(project.Length > 1);
            Assert.StartsWith(" FIRST CHECK", project[0]);
            Assert.All(project.Skip(1), s => Assert.StartsWith("  ", s));
            Assert.Equal("FIRST " + LongNote, string.Join(" ", project.Select(s => s.Trim())));
        }

        /// <summary>RebarX's own notes lose their fixed breaks and wrap by width, with or without the project's.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void OwnNotesWrap(bool project)
        {
            var own = new[] { "FIRST", " GOES ON.", LongNote };
            var notes = project ? own.Concat(new[] { " PROJECT NOTES:", " LAST" }).ToArray() : own;
            var lines = RebarXListsSheet.Fit(SheetSize.A1, Type, notes, own, Revisions, Docs(0), Plan, SheetFont.Width(Font)).Notes;
            Assert.Equal("FIRST GOES ON.", lines[0]);
            var wrapped = lines.Skip(1).TakeWhile(s => s != " PROJECT NOTES:").ToArray();
            Assert.True(wrapped.Length > 1);
            Assert.All(wrapped.Skip(1), s => Assert.StartsWith(" ", s));
            Assert.Equal(LongNote, string.Join(" ", wrapped.Select(s => s.Trim())));
            Assert.Equal(project ? new[] { " PROJECT NOTES:", " LAST" } : new string[0], lines.Skip(1 + wrapped.Length));
        }

        /// <summary>The pointer counts whole notes and the full list preserves every word across columns.</summary>
        [Fact]
        public void WrappedLists()
        {
            var project = Enumerable.Range(1, 40).Select(i => "MARK" + i + " " + LongNote).ToArray();
            var notes = SheetNotes.Lines(Type, Trial.Preferences, project);
            var fit = RebarXListsSheet.Fit(SheetSize.A1, Type, notes, Notes(0), Revisions, Docs(0), Plan, SheetFont.Width(Font));
            int left = fit.ProjectNotesLeft;
            Assert.InRange(left, 2, project.Length - 1);
            Assert.Equal(" AND " + left + " MORE PROJECT NOTES: SEE SHEET 4.", fit.Notes.Last());
            Assert.Equal(string.Join(" ", project.Take(project.Length - left)),
                string.Join(" ", fit.Notes.Take(fit.Notes.Count - 1).SkipWhile(s => s != " PROJECT NOTES:").Skip(1).Select(s => s.Trim())));
            var extra = RebarXListsSheet.Of(SheetSize.A1, fit, Title, Parties, "v", new List<string>().AddRange);
            Assert.Equal(0, extra.UnprintedNotes);
            var printed = extra.Sheet.Viewports[0].Scene.Layers.Where(l => l.Id.StartsWith("lists.notes."))
                .SelectMany(l => l.Primitives).OfType<Label>().Where(l => !int.TryParse(l.Text.TrimEnd('.'), out _));
            Assert.Equal(string.Join(" ", notes.Select(s => s.Trim())), string.Join(" ", printed.Select(l => l.Text)));
        }

        private static double Room(double plan) => RebarXSheet2.BlocksColumn(SheetSize.A1).Height - plan - 12 * SheetBlocks.GapMm
            - SheetBlockContent.LegendHeightMm(13)
            - 6 * SheetBlockContent.PartyHeightMm() - SheetBlockContent.IsoTitleBlockHeightMm()
            - SheetBlockContent.ProjectHeightMm() - SheetBlockContent.RevisionsHeightMm(5, 0);

        private static int Capacity(int lines, double plan) => Enumerable.Range(0, 121).Last(n =>
            SheetBlockContent.NotesHeightMm(lines) + SheetBlockContent.ReferencesHeightMm(n) <= Room(plan) + 1e-9);

        private static IEnumerable<Label> Words(PlatformSheet sheet) => sheet.Viewports[0].Scene.Layers
            .Where(l => l.Id != "sheet.grid").SelectMany(l => l.Primitives).OfType<Label>();
        private static string[] Column(PlatformSheet sheet) => sheet.Viewports[0].Scene.Layers
            .Where(l => l.Id.StartsWith("block.") && l.Id != "block.title" && l.Id != "block.legend").SelectMany(l => l.Primitives)
            .OfType<Label>().Select(l => l.Text).ToArray();

        /// <summary>All four sheets use the same five rows and the last revision's date and mark.</summary>
        [Theory]
        [InlineData(false, false)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public void IsoTitles(bool dated, bool custom)
        {
            var title = custom ? new TitleBlock("[Owner]", "[Project]", "[Client]", "AB", "CD", "EF",
                TitleBlock.DefaultStatus, "PRJ-RX-", null, "SHOP DRAWING", "TENSION PILES", "1:50") : Title;
            var revisions = dated ? new[] { new Revision(0, "A", "2026-12-01", "FIRST", "", "", ""),
                new Revision(1, "B", "2026-12-02", "SECOND", "", "", "") } : Revisions;
            var width = SheetFont.Width(Font);
            var fit = RebarXListsSheet.Fit(SheetSize.A1, Type, Notes(0), Notes(0), revisions, Docs(60), Plan, width);
            var sheets = new[] {
                RebarXSheet2.Of(SheetSize.A1, Type, title, fit.Notes, Parties, revisions, fit.References, Plan, 4, "v", new List<string>().AddRange, width),
                RebarXSheet3.Of(SheetSize.A1, Type, title, fit.Notes, Parties, revisions, fit.References, Plan, 4, "v", new List<string>().AddRange, width),
                RebarXScheduleSheet.Of(SheetSize.A1, Type, title, fit.Notes, Parties, revisions, fit.References, Plan, 4, "v", new List<string>().AddRange, width),
                RebarXListsSheet.Of(SheetSize.A1, fit, title, Parties, "v", new List<string>().AddRange, width).Sheet };
            string[] shows = { "ELEVATION", "SECTIONS, SPIRAL AND RING DETAILS", "BAR SCHEDULE AND SUMMARY", "NOTES AND REFERENCES" };
            for (int i = 0; i < sheets.Length; i++)
            {
                var sheet = sheets[i];
                var box = JoinedColumnTests.Frames(sheet.Viewports[0].Scene, sheet.Size).First();
                Assert.Equal(RebarXSheet2.BlocksColumn(SheetSize.A1).MinY, box.MinY);
                Assert.Equal(60, box.Height);
                var expected = new[] { "LEGAL OWNER", "[Owner]", "DOCUMENT TYPE", custom ? "SHOP DRAWING" : "REINFORCEMENT SHOP DRAWING",
                    "DRAWING TITLE", custom ? "TENSION PILES TP1" : "PILE TYPE TP1", "4 PILES \u00B7 DIAMETER 1000 \u00B7 " + shows[i],
                    "DRAWN", "AB", "REVIEWED", "CD", "APPROVED", "EF", "SCALE", custom ? "1:50" : "AS SHOWN", "SHEET SIZE", sheet.Size.Name,
                    "UNITS", "mm / m", "SHEET", (i + 1) + " OF 4", "DRAWING NO.", "PRJ-RX-0" + (i + 1) + (dated ? "-B" : ""), "REV." };
                Assert.Equal(expected.Concat(dated ? new[] { "B", "DATE", "2026-12-02" } : new[] { "DATE" }),
                    RebarXScheduleSheetTests.Title(sheet));
            }
        }

        /// <summary>One extra document moves the full list to sheet 4. All four sheets keep the minimum capital height.</summary>
        [Fact]
        public void MeasuredDocumentLimit()
        {
            var width = SheetFont.Width(Font);
            var notes = Notes(0);
            RebarXListsSheet Fit(int n) => RebarXListsSheet.Fit(SheetSize.A1, Type, notes, notes, Revisions, Docs(n), Plan, width);
            int rows = Capacity(Fit(0).Notes.Count, 37);
            Assert.Equal(3, Fit(rows).Sheets);
            var fit = Fit(rows + 1);
            Assert.Equal(4, fit.Sheets);
            var lists = RebarXListsSheet.Of(SheetSize.A1, fit, Title, Parties, "v", new List<string>().AddRange, width).Sheet;
            Assert.Equal(Docs(rows + 1).Select(r => r.Document), lists.Viewports[0].Scene.Layers
                .Where(l => l.Id.StartsWith("lists.references.")).SelectMany(l => l.Primitives).OfType<Label>()
                .Where(l => l.Text.StartsWith("D-")).Select(l => l.Text));
            var sheets = new[] {
                RebarXSheet2.Of(SheetSize.A1, Type, Title, fit.Notes, Parties, Revisions, fit.References, Plan, 4, "v", new List<string>().AddRange, width),
                RebarXSheet3.Of(SheetSize.A1, Type, Title, fit.Notes, Parties, Revisions, fit.References, Plan, 4, "v", new List<string>().AddRange, width),
                RebarXScheduleSheet.Of(SheetSize.A1, Type, Title, fit.Notes, Parties, Revisions, fit.References, Plan, 4, "v", new List<string>().AddRange, width),
                lists };
            var common = new[] { "NTS", "REV", "CHK", "APP", "NO." };
            string[] Symbols(PlatformSheet sheet) => sheet.Viewports[0].Scene.Layers.Single(l => l.Id == "block.legend")
                .Primitives.OfType<Label>().Where((_, i) => i % 2 == 0).Select(l => l.Text).ToArray();
            // The first level printed is the first ring TOP, 450 mm below cut-off −2.000 (#298).
            Assert.Equal(new[] { "26 H32", "13\u00D72H32", "@", "43.75d", "L", "(01)", "\u22122.450" }.Concat(common), Symbols(sheets[0]));
            Assert.Equal(new[] { "26 H32", "13\u00D72H32", "@", "50d", "L", "(04)" }.Concat(common), Symbols(sheets[1]));
            foreach (var sheet in sheets.Skip(2)) Assert.Equal(new[] { "43.75d" }.Concat(common), Symbols(sheet));
            Bounds[] FixedBlocks(PlatformSheet sheet) => JoinedColumnTests.Frames(sheet.Viewports[0].Scene, sheet.Size)
                .TakeWhile(b => b.MinY < RebarXSheet2Tests.Frame(sheet.Viewports[0].Scene, "LEGEND").MinY).ToArray();
            foreach (var sheet in sheets)
            {
                Assert.Equal(FixedBlocks(sheets[0]), FixedBlocks(sheet));
                Assert.Contains(Words(sheet), l => l.Text.Contains("DIAMETER 1000"));
            }
            foreach (var sheet in sheets)
                foreach (var view in sheet.Viewports)
                    foreach (var layer in view.Scene.Layers)
                        foreach (var item in layer.Primitives)
                        {
                            IEnumerable<Primitive> parts = item is Dimension d ? d.Parts(view.Transform.View)
                                : item is ArcDimension a ? a.Parts(view.Transform.View) : new[] { item };
                            foreach (var label in parts.OfType<Label>())
                                Assert.True(view.Transform.PaperLength(label.Size, label.Unit) >= 1.8 - 1e-9, layer.Id + " " + label.Text);
                        }
        }

        /// <summary>Every sheet gives its blocks the font's widths, so a value too wide for its place is drawn smaller.</summary>
        [Fact]
        public void LongValuesShrink()
        {
            var width = SheetFont.Width(Font);
            // A fifth wider than its room in capitals of 2.5 mm.
            string Wide(string start, double room)
            {
                while (width(start) * 2.5 / Label.CapHeightPerEm < 1.2 * room) start += "X";
                return start;
            }
            string party = Wide("PARTY", 144), change = Wide("CHANGE", 71.5), type = Wide("TYPE", 91.5), owner = Wide("OWNER", 72);
            var title = new TitleBlock(owner, "[Project]", "[Client]", "AB", "CD", "EF", TitleBlock.DefaultStatus, "PRJ-RX", null);
            var parties = new[] { new Party(0, PartyRole.Contractor, party, null, null) };
            var revisions = new[] { new Revision(0, "A", "2026-12-28", change, "AB", "CD", "EF") };
            var docs = Enumerable.Range(1, 60).Select(i => new Reference(i, type, "D-" + i)).ToArray();
            var fit = RebarXListsSheet.Fit(SheetSize.A1, Type, Notes(0), Notes(0), revisions, docs, Plan, width);
            var full = RebarXListsSheet.Of(SheetSize.A1, fit, title, parties, "v", new List<string>().AddRange, width).Sheet;
            var sheets = new[] {
                RebarXSheet2.Of(SheetSize.A1, Type, title, fit.Notes, parties, revisions, fit.References, Plan, fit.Sheets, "v", new List<string>().AddRange, width),
                RebarXSheet3.Of(SheetSize.A1, Type, title, fit.Notes, parties, revisions, fit.References, Plan, fit.Sheets, "v", new List<string>().AddRange, width),
                RebarXScheduleSheet.Of(SheetSize.A1, Type, title, fit.Notes, parties, revisions, fit.References, Plan, fit.Sheets, "v", new List<string>().AddRange, width),
                full };
            foreach (var sheet in sheets)
                foreach (var (text, room) in new[] { (party, 144.0), (change, 71.5), (type, 91.5), (owner, 72) })
                {
                    var labels = Words(sheet).Where(l => l.Text == text).ToArray();
                    Assert.NotEmpty(labels);
                    Assert.All(labels, l => Assert.True(l.Size >= 1.8 && width(text) * l.Em <= room + 1e-9, text));
                }
            Assert.Contains(full.Viewports[0].Scene.Layers.Where(l => l.Id.StartsWith("lists.references.")).SelectMany(l => l.Primitives)
                .OfType<Label>(), l => l.Text == type);
        }

        /// <summary>The two drawings and the full lists point to the same last sheet.</summary>
        [Fact]
        public void TrialColumnAndFullLists()
        {
            var fit = RebarXListsSheet.Fit(SheetSize.A1, Type, Notes(8), Notes(0), Revisions, Docs(38), Plan, SheetFont.Width(Font));
            int keep = Capacity(fit.Notes.Count, 37) - 1;
            Assert.Equal(38 - keep, fit.DocumentsLeft);
            Assert.Equal("AND " + (38 - keep) + " MORE DOCUMENTS", fit.References.Last().Type);
            Assert.Equal("SEE SHEET 4", fit.References.Last().Document);
            var two = RebarXSheet2.Of(SheetSize.A1, Type, Title, fit.Notes, Parties, Revisions, fit.References, Plan, fit.Sheets, "v", new List<string>().AddRange);
            var three = RebarXSheet3.Of(SheetSize.A1, Type, Title, fit.Notes, Parties, Revisions, fit.References, Plan, fit.Sheets, "v", new List<string>().AddRange);
            var extra = RebarXListsSheet.Of(SheetSize.A1, fit, Title, Parties, "v", new List<string>().AddRange).Sheet;
            Assert.Equal(Column(two), Column(three));
            Assert.Equal(Column(two), Column(extra));
            Assert.Contains(Words(two), l => l.Text == "1 OF 4");
            Assert.Contains(Words(three), l => l.Text == "2 OF 4");
            Assert.Contains(Words(extra), l => l.Text == "4 OF 4");
            Assert.Contains(Words(extra), l => l.Text == "PILE TYPE TP1");
            CheckText(extra);
        }

        private static void CheckText(PlatformSheet sheet)
        {
            var boxes = new List<Bounds>();
            foreach (var label in Words(sheet))
            {
                var box = RebarXSheet2Tests.OnPaper(sheet.Viewports[0], label, Font);
                Assert.True(RebarXSheet2.Inside(SheetSize.A1).Contains(box), label.Text);
                Assert.DoesNotContain(boxes, b => b.MinX < box.MaxX && box.MinX < b.MaxX && b.MinY < box.MaxY && box.MinY < b.MaxY);
                boxes.Add(box);
            }
        }

        /// <summary>Every prefix fits and each complete list reads in input order across columns.</summary>
        [Theory]
        [InlineData(0)]
        [InlineData(8)]
        [InlineData(40)]
        public void AllCounts(int count)
        {
            var notes = Notes(count);
            var own = Notes(0);
            for (int n = 0; n <= 120; n++)
            {
                var docs = Docs(n);
                var fit = RebarXListsSheet.Fit(SheetSize.A1, Type, notes, own, Revisions, docs, Plan);
                Assert.True(SheetBlockContent.NotesHeightMm(fit.Notes.Count) + SheetBlockContent.ReferencesHeightMm(fit.References.Count) <= Room(37) + 1e-9);
                Assert.Equal(notes.Take(notes.Count - fit.ProjectNotesLeft), fit.Notes.Take(fit.Notes.Count - (fit.ProjectNotesLeft > 0 ? 1 : 0)));
                Assert.Equal(docs.Take(n - fit.DocumentsLeft), fit.References.Where(r => r.Document.StartsWith("D-")));
                if (fit.ProjectNotesLeft > 0)
                {
                    Assert.Equal(n == 1 ? 0 : n, fit.DocumentsLeft);
                    if (n > 1) Assert.Equal("ALL " + n + " DOCUMENTS", fit.References.Single().Type);
                    int left = fit.ProjectNotesLeft;
                    Assert.Equal(" AND " + left + " MORE PROJECT NOTE" + (left == 1 ? "" : "S") + ": SEE SHEET 4.", fit.Notes.Last());
                }
                else
                {
                    int rows = Capacity(notes.Count, 37);
                    Assert.Equal(n <= rows ? 0 : n - rows + 1, fit.DocumentsLeft);
                }
                if (fit.DocumentsLeft + fit.ProjectNotesLeft == 0)
                {
                    Assert.Same(notes, fit.Notes);
                    Assert.Same(docs, fit.References);
                    Assert.Equal(3, fit.Sheets);
                    continue;
                }
                var result = RebarXListsSheet.Of(SheetSize.A1, fit, Title, Parties, "v", new List<string>().AddRange);
                Assert.Equal(0, result.Unprinted);
                var words = Words(result.Sheet).Where(l => l.Anchor.X < RebarXSheet3.Room(SheetSize.A1).MaxX).Select(l => l.Text).ToArray();
                Assert.Equal(docs.Select(r => r.Document), words.Where(s => s.StartsWith("D-")));
                Assert.Equal(notes.Select(s => s.Trim()), words.Where(s => notes.Any(line => line.Trim() == s)));
            }
        }

        /// <summary>One row over costs two documents, with four rows of piles or no plan.</summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void FourthSheet(bool piles)
        {
            var schedule = RebarXSheet2Tests.Schedule();
            var type = schedule.Types.Single();
            var plan = piles ? schedule.KeyPlan(type) : Array.Empty<KeyPlanPile>();
            var notes = SheetNotes.Lines(type, schedule.Preferences, Array.Empty<string>());
            int rows = Capacity(notes.Count, piles ? 51 : SheetBlocks.LabelBandMm);
            var fit = RebarXListsSheet.Fit(SheetSize.A1, type, notes, notes, Revisions, Docs(rows + 1), plan);
            Assert.Equal(2, fit.DocumentsLeft);
            Assert.Equal("SEE SHEET 3", fit.References.Last().Document);
            var extra = RebarXListsSheet.Of(SheetSize.A1, fit, Title, Parties, "v", new List<string>().AddRange).Sheet;
            Assert.Contains(Words(extra), l => l.Text == "3 OF 3");
            Assert.Equal(plan.Count, extra.Viewports[0].Scene.Layers.SelectMany(l => l.Primitives).OfType<Marker>().Count());
        }

        /// <summary>No project lists and exact fits keep both drawings unchanged.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void SameDrawings(bool full)
        {
            var notes = Notes(full ? 8 : 0);
            var docs = Docs(full ? Capacity(notes.Count, 37) : 0);
            var fit = RebarXListsSheet.Fit(SheetSize.A1, Type, notes, Notes(0), Revisions, docs, Plan);
            foreach (bool sections in new[] { false, true })
            {
                PlatformSheet Draw(IReadOnlyList<string> lines, IReadOnlyList<Reference> refs, int total) => sections
                    ? RebarXSheet3.Of(SheetSize.A1, Type, Title, lines, Parties, Revisions, refs, Plan, total, "v", new List<string>().AddRange)
                    : RebarXSheet2.Of(SheetSize.A1, Type, Title, lines, Parties, Revisions, refs, Plan, total, "v", new List<string>().AddRange);
                Assert.Equal(SheetPdf.Write(Draw(notes, docs, 3), Font), SheetPdf.Write(Draw(fit.Notes, fit.References, fit.Sheets), Font));
            }
        }

        /// <summary>Continuation lines belong to the note above, including the last or only note.</summary>
        [Theory]
        [InlineData(0)]
        [InlineData(3)]
        public void WholeNote(int before)
        {
            var lines = Notes(before + 1).Concat(Enumerable.Repeat("  CONTINUED", 70)).ToArray();
            var fit = RebarXListsSheet.Fit(SheetSize.A1, Type, lines, Notes(0), Revisions, Docs(0), Plan);
            Assert.Equal(1, fit.ProjectNotesLeft);
            Assert.Equal(lines.Take(Notes(0).Count + 1 + before), fit.Notes.Take(fit.Notes.Count - 1));
            Assert.Equal(before == 0 ? " ALL 1 PROJECT NOTE: SEE SHEET 4." : " AND 1 MORE PROJECT NOTE: SEE SHEET 4.", fit.Notes.Last());
        }

        /// <summary>Notes continue too, leaving two columns for documents and the warning.</summary>
        [Fact]
        public void FourColumns()
        {
            var fit = RebarXListsSheet.Fit(SheetSize.A1, Type, Notes(140), Notes(0), Revisions, Docs(300), Plan, SheetFont.Width(Font));
            var result = RebarXListsSheet.Of(SheetSize.A1, fit, Title, Parties, "v", new List<string>().AddRange, SheetFont.Width(Font));
            int rows = Enumerable.Range(1, 150).Last(i => SheetBlockContent.ReferencesHeightMm(i) <= RebarXSheet3.Room(SheetSize.A1).Height - 28);
            Assert.Equal(300 - (2 * rows - 1), result.Unprinted);
            var words = Words(result.Sheet).Where(l => l.Anchor.X < RebarXSheet3.Room(SheetSize.A1).MaxX).Select(l => l.Text).ToArray();
            Assert.Equal(2, words.Count(s => s == "NOTES"));
            Assert.Equal(2, words.Count(s => s == "DOCUMENT NO."));
            Assert.Contains("AND " + result.Unprinted + " MORE DOCUMENTS", words);
            Assert.Contains("SHORTEN THE REFERENCES TABLE", words);
            CheckText(result.Sheet);
        }

        /// <summary>Notes past the sheet's room end with a line that counts the rest, and the documents keep a column.</summary>
        [Theory]
        [InlineData(0)]
        [InlineData(50)]
        public void NotesPastTheSheet(int documents)
        {
            var fit = RebarXListsSheet.Fit(SheetSize.A1, Type, Notes(700), Notes(0), Revisions, Docs(documents), Plan, SheetFont.Width(Font));
            var result = RebarXListsSheet.Of(SheetSize.A1, fit, Title, Parties, "v", new List<string>().AddRange);
            int lines = Enumerable.Range(1, 200).Last(i => SheetBlockContent.NotesHeightMm(i) <= RebarXSheet3.Room(SheetSize.A1).Height - 28);
            // The own notes, the heading and the line that counts the rest take room too.
            int own = RebarXListsSheet.Fit(SheetSize.A1, Type, Notes(0), Notes(0), Revisions, Docs(0), Plan, SheetFont.Width(Font)).Notes.Count;
            int printed = lines * (documents > 0 ? 3 : 4) - own - 2;
            Assert.Equal(700 - printed, result.UnprintedNotes);
            Assert.Equal(0, result.Unprinted);
            var words = Words(result.Sheet).Where(l => l.Anchor.X < RebarXSheet3.Room(SheetSize.A1).MaxX).Select(l => l.Text).ToArray();
            Assert.Equal(printed, words.Count(s => s.StartsWith("PROJECT NOTE ")));
            Assert.Contains("AND " + (700 - printed) + " MORE PROJECT NOTES: SHORTEN PROJECT NOTES IN SETTINGS.", words);
            Assert.Equal(Docs(documents).Select(r => r.Document), words.Where(s => s.StartsWith("D-")));
            CheckText(result.Sheet);
        }

        /// <summary>Notes that fill the sheet to its last line lose none; one more costs two, for the line that counts them.</summary>
        [Theory]
        [InlineData(0, 0)]
        [InlineData(1, 2)]
        public void NotesToTheLastLine(int more, int left)
        {
            int lines = Enumerable.Range(1, 200).Last(i => SheetBlockContent.NotesHeightMm(i) <= RebarXSheet3.Room(SheetSize.A1).Height - 28);
            var fit = RebarXListsSheet.Fit(SheetSize.A1, Type, Notes(4 * lines - Notes(0).Count - 1 + more), Notes(0), Revisions, Docs(0), Plan);
            Assert.Equal(left, RebarXListsSheet.Of(SheetSize.A1, fit, Title, Parties, "v", new List<string>().AddRange).UnprintedNotes);
        }

        /// <summary>With no project note to cut, the lists stay as they are and the column's own guard answers.</summary>
        [Fact]
        public void OwnNotesAlonePastTheColumn()
        {
            var own = Enumerable.Repeat("A NOTE OF THE PROGRAM.", 120).ToArray();
            var fit = RebarXListsSheet.Fit(SheetSize.A1, Type, own, own, Revisions, Docs(1), Plan);
            Assert.Same(own, fit.Notes);
            Assert.Equal(0, fit.ProjectNotesLeft);
        }
    }
}

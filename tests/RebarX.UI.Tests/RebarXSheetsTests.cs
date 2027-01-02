using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using mbi.rebarx.ui.results;
using Xunit;
// Here Sheet is the fixture that reads a table, so a sheet of the drawing has its full name.
using PlatformSheet = mbi.platform.drawing.Sheet;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// What one read of the tables gives RebarX's sheets, as <see cref="RebarXSheets"/> holds it: where Of gives none (#1982),
    /// what it keeps of the read, the type drawn first, and whether a type has a sections sheet. It holds too the cases of the
    /// sheets the class makes (#1983): a pile type's elevation sheet and its sections sheet, the reason kept with the last one of each
    /// where there is none, and the drawn types with a sheet missing. Each reads the example workbook with the tables its input
    /// puts in place of the example's own. No window is made.
    /// </summary>
    public class RebarXSheetsTests
    {
        // What the core makes of the example, with the tables given in place of its own, and one table refused, if any.
        internal static RebarXRead Read(TableSchema refused, params TableSnapshot[] instead)
        {
            WorkbookSnapshot book = Example.Workbook(instead);
            return RebarXRead.Of(RebarXTables.All.ToDictionary(schema => schema, schema => schema == refused
                ? ReadResult.Fail(WriteOutcome.Busy, null) : ReadResult.Of(book.Tables[schema.TableId])), TextHasher.Instance);
        }

        private static RebarXSheets Of(params TableSnapshot[] instead) => RebarXSheets.Of(Read(null, instead));

        // The same, with the log the sheets' warnings go to.
        private static RebarXSheets Of(IModuleLog log, params TableSnapshot[] instead) => RebarXSheets.Of(Read(null, instead), log);

        [Fact]
        public void PartyLogosTravelToEverySheet()
        {
            using var b = new System.Drawing.Bitmap(1, 1);
            using var stream = new System.IO.MemoryStream();
            b.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
            var image = new ImageData(stream.ToArray());
            var xml = PartyLogos.Write(new Dictionary<PartyRole, IReadOnlyList<ImageData>>
            {
                [PartyRole.Owner] = Enumerable.Repeat(image, 5).ToList(),
                [PartyRole.Contractor] = new[] { image },
            });
            var read = Read(null, Sheet.Read(RebarXTables.Parties, Sheet.Row("Owner", "Studio"), Sheet.Row("Owner", "Other")));
            var sheets = RebarXSheets.Of(read, data: xml);
            Assert.Contains("2 left out", Assert.Single(sheets.LogoWarnings));
            Assert.Equal(4, PartyLogos.Capacity(170));
            Assert.Equal(3, PartyLogos.Capacity(130));
            Assert.Equal(2, PartyLogos.Capacity(100));
            foreach (var s in new[] { sheets.SheetOf("P1", out _), sheets.ScheduleSheetOf("P1", out _) })
            {
                Assert.Equal(3, s.Viewports.SelectMany(v => v.Scene.Layers).SelectMany(l => l.Primitives).OfType<SceneImage>().Count());
                Assert.Single(mbi.cad.SheetCad.ImageFiles(s, "one"));
                Assert.Contains("data:image/png", mbi.platform.drawing.svg.SheetSvg.Write(s, SheetFont.Read(out _), "sheet"));
                Assert.Contains("/Image", System.Text.Encoding.ASCII.GetString(mbi.platform.drawing.pdf.SheetPdf.Write(s, SheetFont.Read(out _))));
            }
            Assert.Contains("newer", Assert.Single(RebarXSheets.Of(read, data: xml.Replace("version=\"1\"", "version=\"9\"")).LogoWarnings));
            Assert.Contains("Owner", Assert.Single(RebarXSheets.Of(read, data: xml.Replace(Convert.ToBase64String(image.Bytes), "bad")).LogoWarnings));
        }

        /// <summary>A logo no RebarX prepared is left out, and the page the export adds says so.</summary>
        [Theory]
        [InlineData(805, 10)]
        [InlineData(10, 214)]
        public void AnOversizeLogoIsLeftOutAndTheWarningsPageSaysSo(int width, int height)
        {
            var data = PartyLogos.Write(new Dictionary<PartyRole, IReadOnlyList<ImageData>> { [PartyRole.Owner] = new[] { SampleLogo(0, width, height) } });
            var sheets = RebarXSheets.Of(Read(null, Sheet.Read(RebarXTables.Parties, Sheet.Row("Owner", "Studio"))), data: data);
            Assert.DoesNotContain(sheets.SheetOf("P1", out _).Viewports.SelectMany(v => v.Scene.Layers).SelectMany(l => l.Primitives), p => p is SceneImage);
            string warning = Assert.Single(sheets.LogoWarnings);
            Assert.StartsWith("Owner (Studio) has an unreadable logo.", warning);
            var page = RebarXExport.Warnings(sheets, new Dictionary<string, string>());
            Assert.Contains(page.Types.Single(t => t.Mark == null).Findings, f => f.Title == warning);
        }

        /// <summary>Every edit makes the sheets again. The logos are checked once for as long as their text is the same.</summary>
        [Fact]
        public void LogosAreCheckedOnceForOneDocument()
        {
            var read = Read(null, Sheet.Read(RebarXTables.Parties, Sheet.Row("Owner", "Studio")));
            string data = PartyLogos.Write(new Dictionary<PartyRole, IReadOnlyList<ImageData>> { [PartyRole.Owner] = new[] { SampleLogo(0) } });
            ImageData Logo(string text) => Assert.Single(((PartyLogos)RebarXSheets.Of(read, data: text).Parties).For(PartyRole.Owner, 170));
            Assert.Same(Logo(data), Logo(data));
            Assert.Equal(Logo(data).Bytes, Logo(string.Copy(data)).Bytes);
        }

        private static ImageData SampleLogo(int index, int width = 804, int height = 213)
        {
            using var bitmap = new System.Drawing.Bitmap(width, height);
            using var g = System.Drawing.Graphics.FromImage(bitmap);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.ScaleTransform(width / 804f, height / 213f);
            using var ink = new System.Drawing.SolidBrush(new[] { System.Drawing.Color.MidnightBlue, System.Drawing.Color.Teal, System.Drawing.Color.DarkRed }[index % 3]);
            g.FillEllipse(ink, 10, 10, 192, 192);
            g.FillPolygon(System.Drawing.Brushes.White, new[] { new System.Drawing.Point(40,135), new System.Drawing.Point(108,40), new System.Drawing.Point(175,135) });
            if (index == 3) g.Clear(System.Drawing.Color.Transparent);
            using var font = new System.Drawing.Font("Segoe UI", 114, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Pixel);
            g.DrawString(new[] { "NORTH", "DELTA", "RIDGE", "OPEN" }[index], font, ink, 204, 18);
            using var stream = new System.IO.MemoryStream();
            bitmap.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
            return new ImageData(stream.ToArray());
        }

        [Fact]
        public void PartyLogosInCadUseTheExportedNamesAndSizes()
        {
            var roles = new[] { PartyRole.Contractor, PartyRole.ContractorDesigner, PartyRole.OwnerConsultant, PartyRole.OwnerDesigner, PartyRole.Pmo, PartyRole.Owner };
            var rows = roles.Select(r => Sheet.Row(RebarXTables.PartyRoleName(r), "Sample " + (1 + (int)r))).ToArray();
            var samples = new[] { SampleLogo(0), SampleLogo(1), SampleLogo(2) };
            var data = PartyLogos.Write(new Dictionary<PartyRole, IReadOnlyList<ImageData>>
            {
                [roles[0]] = samples.Take(1).ToArray(), [roles[1]] = samples.Skip(1).ToArray(), [roles[2]] = samples,
                [roles[3]] = new[] { SampleLogo(1, 800, 20) }, [roles[4]] = new[] { SampleLogo(2, 5, 200) },
                [roles[5]] = new[] { SampleLogo(3) },
            });
            var sheets = RebarXSheets.Of(Read(null, Sheet.Read(RebarXTables.Parties, rows)), size: SheetSize.A1, data: data);
            var sheet = sheets.SheetOf("P1", out _);
            var files = mbi.cad.SheetCad.ImageFiles(sheet, "sample");
            Assert.Equal(6, files.Count);
            Assert.All(files.Keys, name => Assert.Matches("^sample [0-9A-F]{8}[.]png$", name));
            // Every drawing of the project names the same file for the same picture.
            Assert.Equal(files.Keys, mbi.cad.SheetCad.ImageFiles(sheets.ScheduleSheetOf("P1", out _), "sample").Keys);
            using var dwg = new System.IO.MemoryStream();
            using var dxf = new System.IO.MemoryStream();
            mbi.cad.SheetCad.WriteDwgWithDxf(dwg, sheet, "sample")(dxf);
            var cad = ACadSharp.IO.DxfReader.Read(new System.IO.MemoryStream(dxf.ToArray()), null);
            foreach (var doc in new[] { cad, ACadSharp.IO.DwgReader.Read(new System.IO.MemoryStream(dwg.ToArray()), null) })
            {
                var images = doc.Entities.OfType<ACadSharp.Entities.RasterImage>().ToList();
                Assert.Equal(9, images.Count);
                foreach (var image in images)
                {
                    Assert.Contains(System.IO.Path.GetFileName(image.Definition.FileName), files.Keys);
                    Assert.InRange(image.UVector.X * image.Size.X, 0.01, 34.001);
                    Assert.InRange(image.VVector.Y * image.Size.Y, 0.01, 9.001);
                }
            }
            var plan = RebarXFolder.Of(sheets, System.IO.Path.GetTempPath(), "Sample", "P1", true, default);
            Assert.Equal(6, plan.Files.Count(f => f.Key.EndsWith(".png")));
        }

        private static TableSnapshot Types(params object[][] rows) => Sheet.Read(RebarXTables.PileTypes, rows);

        private static readonly object[] P1 = Example.Rows()[PileTables.Types][0];

        /// <summary>The middle continuation counts before the next type.</summary>
        [Fact]
        public void ProjectNumbersWithLists()
        {
            var sheets = Of(Copies(3).Append(References(200)).ToArray());
            Assert.Contains("SEE SHEET 6", Words(sheets.SheetOf("P2", out _)));
            Assert.Contains("6 OF 9", Words(sheets.ListsSheetOf("P2", out _)));
            Assert.Contains("7 OF 9", Words(sheets.SheetOf("P3", out _)));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void FailedFitLeavesOtherTypesNumbered(bool argument)
        {
            var read = Read(null, Copies(3));
            read.NumberSheets(SheetSize.A1, (size, type, schedule, input, width, first, digits) =>
            {
                if (type.Mark != "P2")
                    return RebarXListsSheet.ForProject(size, type, schedule, input, width, first, digits);
                if (argument) throw new ArgumentException("private note");
                throw new InvalidOperationException("private note");
            });
            var log = new Log();
            var sheets = RebarXSheets.Of(read, log);
            Assert.Equal(4, read.Numbers(SheetSize.A1).Total);
            Assert.Contains("1 OF 4", Words(sheets.SheetOf("P1", out _)));
            Assert.Contains("2 OF 4", Words(sheets.ScheduleSheetOf("P1", out _)));
            Assert.Null(sheets.SheetOf("P2", out var reason));
            Assert.Equal("P2 has no elevation sheet: RebarX couldn't draw it.", reason);
            Assert.DoesNotContain("private note", Assert.Single(log.Warnings));
            Assert.Null(sheets.ScheduleSheetView("P2"));
            Assert.Null(sheets.ListsSheetView("P2"));
            Assert.Null(sheets.ScheduleSheetOf("P2", out var scheduleReason));
            Assert.Equal(reason, scheduleReason);
            Assert.Contains("3 OF 4", Words(sheets.SheetOf("P3", out _)));
            Assert.Contains("4 OF 4", Words(sheets.ScheduleSheetOf("P3", out _)));
            Assert.Equal(reason, Assert.Single(sheets.NoSheets()).Value);
        }

        internal static TableSnapshot[] Copies(int count)
        {
            var rows = Example.Rows();
            TableSnapshot Repeat(TableSchema schema, string key) => Sheet.Read(schema,
                Enumerable.Range(1, count).SelectMany(i => rows[key].Select(row =>
                    new object[] { "P" + i }.Concat(row.Skip(1)).ToArray())).ToArray());
            return new[] { Repeat(RebarXTables.PileTypes, PileTables.Types),
                Repeat(RebarXTables.LongitudinalZones, PileTables.Longitudinal),
                Repeat(RebarXTables.SpiralZones, PileTables.Spiral), Repeat(RebarXTables.RingZones, PileTables.Rings) };
        }

        private static TableSnapshot[] LetterProject(string project)
        {
            var marks = Enumerable.Range(1, 30).Select(i => "P" + i).ToArray();
            var settings = FindingWordsTests.Put(PileTables.Settings, 0, RebarXTables.ProjectName, project).Value;
            return new[] {
                Sheet.Read(RebarXTables.Settings, settings),
                Types(marks.Select(m => Sheet.Row(m, 1000, 75, 24000, 1)).ToArray()),
                Sheet.Read(RebarXTables.LongitudinalZones, marks.Select(m => Sheet.Row(m, 1, 24000, 12, 25)).ToArray()),
                Sheet.Read(RebarXTables.SpiralZones, marks.Select(m => Sheet.Row(m, 1, 24000, 12, 150)).ToArray()),
                Sheet.Read(RebarXTables.RingZones, marks.Select(m => Sheet.Row(m, 1, 24000, 20, 2000)).ToArray()) };
        }

        /// <summary>A check cannot have made a sheet if it never even asked for the drawing layouts.</summary>
        [Fact]
        public void ThirtyTypesCheckLettersWithoutDrawing()
        {
            var read = Read(null, LetterProject("A\U0001D11E"));
            Assert.Single(read.Letters(SheetSize.A1));
            Assert.Throws<OperationCanceledException>(() => RebarXFindings.Of(read.Input, read.Schedule,
                cancellation: new System.Threading.CancellationToken(true)));
            // The first request for drawing numbers runs the fit callback. A previous composition would reuse its cache.
            int calls = 0;
            read.NumberSheets(SheetSize.A1, (size, type, schedule, input, width, first, digits) =>
            {
                calls++;
                return RebarXListsSheet.ForProject(size, type, schedule, input, width, first, digits);
            });
            Assert.Equal(30, calls);
        }

        /// <summary>Compare the warning with actual sheet text, including sheets that survive a refused elevation.</summary>
        [Theory]
        [InlineData(1, "A1")]
        [InlineData(1, "A2")]
        [InlineData(1, "A3")]
        [InlineData(11, "A3")]
        public async System.Threading.Tasks.Task LetterWarningsMatchSheetText(int number, string paper)
        {
            var size = paper == "A1" ? SheetSize.A1 : paper == "A2" ? SheetSize.A2 : SheetSize.A3;
            var book = await Drawing.SheetTextFitTests.Book(number);
            var row = book.Tables[PileTables.Settings].Rows.Single();
            const string letter = "\U0001D11E";
            foreach (var column in new[] { RebarXTables.ProjectName, RebarXTables.Notes, RebarXTables.DrawingTitle })
            {
                var header = RebarXTables.HeaderOf(PileTables.Settings, column);
                object Value(string name)
                {
                    if (name == header) return letter;
                    var cell = row[name];
                    if (cell.Kind == CellKind.Number) return cell.Number;
                    if (cell.Kind == CellKind.Boolean) return cell.Boolean;
                    return cell.Text;
                }
                var settings = Sheet.Read(RebarXTables.Settings, RebarXTables.Settings.Columns.Select(c => Value(c.Header)).ToArray());
                var read = Read(null, book.Tables.Values.Where(v => v.TableId != PileTables.Settings).Append(settings).ToArray());
                var sheets = RebarXSheets.Of(read, size: size);
                var pages = new List<PlatformSheet> { sheets.SheetOf("P1", out _), sheets.ScheduleSheetOf("P1", out _),
                    sheets.ListsSheetOf("P1", out _) };
                for (int page = 0; page < sheets.SectionPages("P1"); page++)
                    pages.Add(sheets.SectionsSheetOf("P1", out _, page));
                bool printed = pages.Any(page => page != null && Words(page).Contains(letter));
                Assert.True(printed);
                Assert.Equal(new[] { mbi.platform.TableEntities.Cell(PileTables.Settings, "", header) },
                    Assert.Single(read.Letters(size)).Subjects);
            }
        }

        private static string Words(PlatformSheet page) => string.Join(" ", page.Viewports.SelectMany(v => v.Scene.Layers)
            .SelectMany(l => l.Primitives).OfType<mbi.platform.drawing.Label>().Select(l => l.Text));

        /// <summary>Both title blocks and the notes follow the schedule, even when P2 is opened first.</summary>
        [Fact]
        public void ProjectNumbersAcrossTypes()
        {
            var sheets = Of(Copies(2).Append(Sheet.Read(RebarXTables.Revisions,
                Sheet.Row("A", "2026-01-01", "First"))).ToArray());
            Assert.Contains("01-A", Drawing.RebarXScheduleSheetTests.Title(sheets.SheetOf("P1", out _)));
            Assert.Contains("02-A", Drawing.RebarXScheduleSheetTests.Title(sheets.ScheduleSheetOf("P1", out _)));
            Assert.Contains("03-A", Drawing.RebarXScheduleSheetTests.Title(sheets.SheetOf("P2", out _)));
            Assert.Contains("04-A", Drawing.RebarXScheduleSheetTests.Title(sheets.ScheduleSheetOf("P2", out _)));
            foreach (int i in new[] { 2, 1 })
            {
                string mark = "P" + i;
                string elevation = Words(sheets.SheetOf(mark, out _));
                Assert.Contains((2 * i - 1) + " OF 4", elevation);
                Assert.Contains("BAR SCHEDULE: SEE SHEET " + (2 * i), elevation);
                Assert.Contains(2 * i + " OF 4", Words(sheets.ScheduleSheetOf(mark, out _)));
                Assert.Equal("Sheet " + (2 * i), sheets.ScheduleSheetView(mark));
                if (i == 2) Assert.DoesNotContain("SHEET 2", elevation.ToUpperInvariant());
            }
        }

        /// <summary>A cage too short to draw between two types takes no number, on the sheets and on the forms in Excel.</summary>
        [Fact]
        public void ProjectNumbersPassATypeThatIsNotDrawn()
        {
            var rows = Example.Rows();
            TableSnapshot Between(TableSchema schema, string key, params object[] p2) => Sheet.Read(schema, new[] { "P1", "P2", "P3" }
                .SelectMany(m => m == "P2" ? new[] { p2 } : rows[key].Select(r => new object[] { m }.Concat(r.Skip(1)).ToArray())).ToArray());
            var tables = new[]
            {
                Between(RebarXTables.PileTypes, PileTables.Types, "P2", 7812.5, 75, 0.03, 1),
                Between(RebarXTables.LongitudinalZones, PileTables.Longitudinal, "P2", 1, 0.03, 16, 20),
                Between(RebarXTables.SpiralZones, PileTables.Spiral, "P2", 1, 0.03, 10, 150),
            };
            var sheets = Of(tables);
            Assert.Equal("P2", Assert.Single(sheets.Drawings.LeftOut).Mark);
            Assert.Contains("3 OF 4", Words(sheets.SheetOf("P3", out _)));

            var book = Example.Workbook(tables);
            var reads = RebarXTables.All.ToDictionary(t => t, t => ReadResult.Of(book.Tables[t.TableId]));
            var forms = RebarXInputs.SheetsOf(RebarXSheets.DefaultSize, book, DateTimeOffset.MinValue, "Book", reads, TextHasher.Instance).Printed;
            Assert.Equal(new[] { "02 01", "P2 01", "04 01" }, forms.Select(form =>
                form.Cells.Single(c => c.Range.FirstRow == 2 && c.Range.FirstColumn == 15).Value.Text));
        }

        /// <summary>The second type's warnings, their page and its notes name its own sheets, project notes or none.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void ProjectNumbersInTheSecondTypesWarnings(bool projectNotes)
        {
            object[][] Both(params object[] row) => new[] { "P1", "P2" }.Select(m => new object[] { m }.Concat(row).ToArray()).ToArray();
            var tables = new List<TableSnapshot>
            {
                Types(Both(2000, 75, 60000, 1)),
                Sheet.Read(RebarXTables.LongitudinalZones, Enumerable.Range(1, 15).SelectMany(i => Both(i, 4000, 44 - 2 * i, 25)).ToArray()),
                Sheet.Read(RebarXTables.SpiralZones, Both(1, 60000, 12, 150)),
                Sheet.Read(RebarXTables.RingZones, Both(1, 60000, 20, 2000)),
            };
            if (projectNotes) tables.Add(LongSettings());
            var sheets = Of(tables.ToArray());
            string words = Words(sheets.SheetOf("P2", out _));
            Assert.Contains("SHEET 4 DRAWS", words);
            Assert.DoesNotContain("SHEET 1", words);
            Assert.StartsWith("Sheet 4 ", sheets.ScaleWarnings["P2"]);
            var page = ProjectWarnings.Of(SheetSize.A1, sheets.Read, sheets.Drawings.LeftOut, sheets.NoSheets(), sheets.ScaleWarnings, sheets.DetailsWarnings, sheets.ListWarnings);
            Assert.Equal("Sheets 4, 5 and 6", page.Types.Single(t => t.Mark == "P2").State);
        }

        /// <summary>RebarX's own notes wrap with room for the project's widest sheet number.</summary>
        [Fact]
        public void OwnNotesWrapForTheWidestSheetNumber()
        {
            var read = Read(null);
            var type = read.Schedule.Types[0];
            var own = SheetNotes.Lines(type, read.Schedule.Preferences, Array.Empty<string>(), 101, 100);
            var whole = new List<string>();
            foreach (string line in own)
                if (line.StartsWith(" ", StringComparison.Ordinal)) whole[whole.Count - 1] += " " + line.TrimStart(' ');
                else whole.Add(line);
            for (int letters = 40; letters <= 90; letters++)
            {
                Func<string, double> width = text => text.Length * 100.0 / letters;
                var expected = whole.SelectMany(note => mbi.platform.drawing.SheetBlockContent.NoteLines(note, RebarXSheet2.ColumnWidthMm, width).Select((l, n) => (n == 0 ? "" : " ") + l));
                Assert.Equal(expected, RebarXListsSheet.Fit(SheetSize.A1, type, own, own, read.Input.Revisions, read.Input.References, null, width, 100, 3).Notes);
            }
        }

        /// <summary>Sections take a number before the schedule. A missing cage and a stopped drawing take none.</summary>
        [Fact]
        public void ProjectNumbersWithSections()
        {
            var tables = WithP5(1200);
            tables[0] = Types(Sheet.Row("P5", 1200, 75, 18000, 1), Sheet.Row("P2", 1200, 75, 18000, 4),
                Sheet.Row("P4", 1200, 75, null, 4), P1);
            var sheets = Of(tables);
            string words = Words(sheets.SheetOf("P5", out _));
            Assert.Contains("SEE SHEET 2", words);
            Assert.Contains("SEE SHEET 3", words);
            Assert.Contains("2 OF 5", Words(sheets.SectionsSheetOf("P5", out _)));
            Assert.Contains("4 OF 5", Words(sheets.SheetOf("P1", out _)));
        }

        // The example's tables with a second type, P5, after P1's rows in each: its cage has three spiral zones, so four cuts
        // and a sections sheet (#1521), where P1 has three cuts and none.
        private static TableSnapshot[] WithP5(int diameter)
        {
            Dictionary<string, object[][]> rows = Example.Rows();
            return new[]
            {
                Types(P1, Sheet.Row("P5", diameter, 75, 18000, 1)),
                Sheet.Read(RebarXTables.LongitudinalZones, rows[PileTables.Longitudinal].Concat(new[]
                {
                    Sheet.Row("P5", 1, 10000, 20, 25), Sheet.Row("P5", 2, 8000, 10, 25),
                }).ToArray()),
                Sheet.Read(RebarXTables.SpiralZones, rows[PileTables.Spiral].Concat(P5Spiral(diameter)).ToArray()),
                Sheet.Read(RebarXTables.RingZones, rows[PileTables.Rings].Concat(new[] { Sheet.Row("P5", 1, 18000, 20, 2000) }).ToArray()),
            }.Concat(diameter == 3500 ? new[] { SameSteelOnce() } : Array.Empty<TableSnapshot>()).ToArray();
        }

        // P5's spiral: three zones, or at 3500 mm across 24 of a pitch each. With SameSteelOnce all their sections go on one sheet,
        // and fit it at no scale (#2575); a section in every cage takes more sheets in place of a refusal (#3114).
        internal static object[][] P5Spiral(int diameter) => diameter == 3500
            ? Enumerable.Range(1, 24).Select(i => Sheet.Row("P5", i, 750, 12, 100 + 5 * i)).ToArray()
            : new[] { Sheet.Row("P5", 1, 3000, 12, 100), Sheet.Row("P5", 2, 12000, 12, 150), Sheet.Row("P5", 3, 3000, 12, 100) };

        /// <summary>The example's settings, with one section for all the cages of the same steel.</summary>
        internal static TableSnapshot SameSteelOnce()
        {
            object[] row = Example.Rows()[PileTables.Settings].Single();
            var fields = RebarXTables.CoreColumns(PileTables.Settings).ToList();
            Array.Resize(ref row, fields.Count);
            row[fields.IndexOf(PileTables.CageSections)] = "Same steel once";
            return Example.Settings(row);
        }

        // A log that keeps each warning's text, so that a test can count them; Info and Error are dropped.
        private sealed class Log : IModuleLog
        {
            public List<string> Warnings { get; } = new List<string>();

            public void Info(string message)
            {
            }

            public void Warning(string message) => Warnings.Add(message);

            public void Error(string message, Exception exception)
            {
            }
        }

        // The References table with that many rows, each a drawing the sheet refers to.
        private static TableSnapshot References(int count)
            => Sheet.Read(RebarXTables.References, Enumerable.Range(1, count).Select(i => Sheet.Row("GENERAL ARRANGEMENT", "GA-" + i)).ToArray());

        // WithP5's tables at 3500 mm, with two more types typed: P2 has no zone yet, and P4 has no cage length, so the drawings
        // leave it out. P5's elevation sheet fits at 3500 mm, and its sections sheet does not.
        private static TableSnapshot[] FourTypes()
        {
            TableSnapshot[] tables = WithP5(3500);
            tables[0] = Types(P1, Sheet.Row("P2", 1200, 75, 18000, 4), Sheet.Row("P4", 1200, 75, null, 4), Sheet.Row("P5", 3500, 75, 18000, 1));
            return tables;
        }

        [Fact]
        public void Of_NoRead_GivesNone()
        {
            Assert.Null(RebarXSheets.Of(null));
        }

        [Fact]
        public void Of_AReadWithARefusedBlockTable_GivesNone()
        {
            // The sheet's blocks print the References table, which Calculate never reads (#1598): the schedule stands, and the
            // sheets are not made.
            RebarXRead read = Read(RebarXTables.References);

            Assert.NotNull(read);
            Assert.False(read.Complete);
            Assert.Null(RebarXSheets.Of(read));
        }

        /// <summary>The owner cell stays labelled even without a contractor.</summary>
        [Theory]
        [InlineData("Contractor", "Builder")]
        [InlineData("Owner", "")]
        public void LegalOwnerCell(string role, string expected)
        {
            var sheets = Of(Sheet.Read(RebarXTables.Parties, Sheet.Row(role, "Builder")));
            Assert.Equal(expected, sheets.Title.LegalOwner);
            var title = Drawing.RebarXScheduleSheetTests.Title(sheets.SheetOf("P1", out _));
            Assert.Contains("LEGAL OWNER", title);
            Assert.Equal(expected != "", title.Contains("Builder"));
        }

        [Fact]
        public void Of_GivesTheSchedulesDrawings_AndSettingsValues()
        {
            // The Settings row as the example types it, then the project's name, who drew, checked and approved, and its one note.
            object[] settings = Example.SettingsRow()
                .Concat(new object[] { "Tower A", "Dana Drafter", "Chris Checker", "Alex Approver", "Laps are staggered." }).ToArray();
            RebarXRead read = Read(null, Example.Settings(settings));

            RebarXSheets sheets = RebarXSheets.Of(read);

            Assert.Same(read, sheets.Read);
            Assert.Same(read.Schedule, sheets.Schedule);
            Assert.Equal(read.Snapshot.Fingerprint, sheets.Version);
            Assert.Equal(new[] { "P1" }, sheets.Drawings.Types.Select(t => t.Mark));
            Assert.Equal("Tower A", sheets.Name);
            Assert.Equal("Tower A", sheets.Title.Project);
            Assert.Equal(new[] { "Dana Drafter", "Chris Checker", "Alex Approver" },
                         new[] { sheets.Title.DrawnBy, sheets.Title.CheckedBy, sheets.Title.ApprovedBy });
            Assert.Equal(new[] { "Laps are staggered." }, sheets.Notes);
            Assert.Empty(sheets.ScaleWarnings);
        }

        [Fact]
        public void FirstDrawn_IsTheFirstTypeWithACage()
        {
            // P2 is typed first and has no zone in any table (#1886): its outline is drawn, and the type with a cage is first.
            RebarXSheets sheets = Of(Types(Sheet.Row("P2", 1200, 75, 18000, 4), P1));

            Assert.True(sheets.WaitsForItsCage("P2"));
            Assert.False(sheets.WaitsForItsCage("P1"));
            Assert.Equal("P1", sheets.FirstDrawn);
        }

        [Fact]
        public void FirstDrawn_WhereNoTypeHasACage_IsTheFirst()
        {
            RebarXSheets sheets = Of(Types(Sheet.Row("P2", 1200, 75, 18000, 4), Sheet.Row("P3", 1200, 75, 18000, 4)));

            Assert.Equal("P2", sheets.FirstDrawn);
        }

        [Fact]
        public void FirstDrawn_PassesATypeLeftOut_AndIsNullWhereNoneIsDrawn()
        {
            // P4 has no cage length, so the drawings leave it out: the first type drawn comes first.
            RebarXSheets withP1 = Of(Types(Sheet.Row("P4", 1200, 75, null, 4), P1));
            Assert.Equal(new[] { "P4" }, withP1.Drawings.LeftOut.Select(t => t.Mark));
            Assert.Null(withP1.ScheduleSheetView("P4"));
            Assert.Equal("P1", withP1.FirstDrawn);

            // Alone, nothing is drawn and there is no first type.
            Assert.Null(Of(Types(Sheet.Row("P4", 1200, 75, null, 4))).FirstDrawn);
        }

        [Theory]
        [InlineData("P5", true)]
        [InlineData("p5", true)]
        [InlineData("P1", false)]
        [InlineData("P9", false)]
        [InlineData(null, false)]
        public void NeedsSectionsSheet_OfATypeWithMoreThanThreeCuts(string mark, bool expected)
        {
            // P5 has four cuts, so a sections sheet; P1 has three, so none. A mark the schedule does not have has none.
            Assert.Equal(expected, Of(WithP5(1200)).NeedsSectionsSheet(mark));
        }

        [Fact]
        public void SheetOf_AReadyType_GivesItsSheetAndNoReason_MadeOnce()
        {
            var log = new Log();
            RebarXSheets sheets = Of(log);

            PlatformSheet sheet = sheets.SheetOf("P1", out string noSheet);
            Assert.NotNull(sheet);
            Assert.Null(noSheet);

            // Asked again for the mark, the sheet kept is given and nothing is made or logged.
            Assert.Same(sheet, sheets.SheetOf("P1", out noSheet));
            Assert.Null(noSheet);
            Assert.Empty(log.Warnings);

            // P1 has three cuts, so no sections sheet, and no reason either.
            Assert.Null(sheets.SectionsSheetOf("P1", out noSheet));
            Assert.Null(noSheet);
        }

        /// <summary>Only the last requested schedule is kept.</summary>
        [Fact]
        public void ScheduleSheetByMark()
        {
            var sheets = Of(WithP5(1200));
            var first = sheets.ScheduleSheetOf("P1", out var why);
            Assert.NotNull(first);
            Assert.Null(why);
            Assert.Same(first, sheets.ScheduleSheetOf("P1", out _));
            var other = sheets.ScheduleSheetOf("P5", out why);
            Assert.NotNull(other);
            Assert.NotSame(first, other);
            Assert.Null(why);
        }

        /// <summary>A type left out of the drawings has no schedule sheet, though its zones are typed.</summary>
        [Fact]
        public void ScheduleSheetOfATypeLeftOut()
        {
            TableSnapshot[] tables = WithP5(1200);
            tables[0] = Types(P1, Sheet.Row("P5", 1200, 75, null, 1));
            var sheets = Of(tables);
            Assert.Equal("P5", Assert.Single(sheets.Drawings.LeftOut).Mark);
            Assert.NotEmpty(sheets.Schedule.Types.Single(t => t.Mark == "P5").Zones);
            Assert.Null(sheets.SheetOf("P5", out var refusal));
            Assert.Equal("needs a valid Diameter, Cover and Cage length", refusal);
            Assert.Equal(Assert.Single(sheets.Drawings.LeftOut).Why, refusal);
            Assert.Null(sheets.ScheduleSheetView("P5"));
            Assert.Null(sheets.ScheduleSheetOf("P5", out var why));
            Assert.Null(why);
        }

        /// <summary>A cage with its spiral left out still has a schedule.</summary>
        [Fact]
        public void ScheduleWithoutSpiral()
        {
            var sheets = Of(Sheet.Read(RebarXTables.SpiralZones));
            Assert.NotNull(sheets.ScheduleSheetOf("P1", out var why));
            Assert.Null(why);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("P9")]
        public void NoSuchType_GivesNoSheetAndNoReason_EvenAfterARefusal(string mark)
        {
            // A refusal is kept for its mark alone: a mark the schedule does not have has no sheet and no reason, not the words
            // of the mark asked of before it. Nor has it that mark's sheet. Each is asked twice: the second answer is the kept one.
            RebarXSheets sheets = Of(FourTypes());
            Assert.Null(sheets.SheetOf("P2", out string noSheet));
            Assert.NotNull(noSheet);
            AssertNoneTwice();
            Assert.NotNull(sheets.SheetOf("P1", out noSheet));
            AssertNoneTwice();
            Assert.Null(sheets.SectionsSheetOf("P5", out noSheet));
            Assert.NotNull(noSheet);
            AssertNoneTwice();
            sheets = Of(WithP5(1200));
            Assert.NotNull(sheets.SectionsSheetOf("P5", out noSheet));
            AssertNoneTwice();

            void AssertNoneTwice()
            {
                for (int ask = 0; ask < 2; ask++)
                {
                    Assert.Null(sheets.SheetOf(mark, out string why));
                    Assert.Null(why);
                    Assert.Null(sheets.SectionsSheetOf(mark, out why));
                    Assert.Null(why);
                    Assert.Null(sheets.ScheduleSheetView(mark));
                    Assert.Null(sheets.ScheduleSheetOf(mark, out why));
                    Assert.Null(why);
                }
            }
        }

        [Fact]
        public void SheetOf_ATypeWithNoCage_SaysWhatToType()
        {
            var log = new Log();
            RebarXSheets sheets = Of(log, Types(P1, Sheet.Row("P2", 1200, 75, 18000, 4)));
            const string words = "P2 has no elevation sheet: its cage isn't entered yet. Type its zones in Cage first.";
            Assert.Null(sheets.ScheduleSheetView("P2"));

            Assert.Null(sheets.SheetOf("P2", out string noSheet));
            Assert.Equal(words, noSheet);
            Assert.Null(sheets.SheetOf("P2", out noSheet));
            Assert.Equal(words, noSheet);
            Assert.Empty(log.Warnings);

            Assert.NotNull(sheets.SheetOf("P1", out noSheet));
            Assert.Null(noSheet);
        }

        private static readonly string LongNote = string.Join(" ", Enumerable.Repeat("Check the pile number against the layout.", 5));
        private static TableSnapshot LongSettings()
        {
            var row = Example.Rows()[PileTables.Settings].Single();
            row[RebarXTables.CoreColumns(PileTables.Settings).ToList().IndexOf(RebarXTables.Notes)] = LongNote;
            return Example.Settings(row);
        }

        /// <summary>The complete project note prints within the frame.</summary>
        [Fact]
        public void LongProjectNote()
        {
            var view = Of(LongSettings()).SheetOf("P1", out _).Viewports[0];
            var lines = view.Scene.Layers.Single(l => l.Id == "block.notes").Primitives.OfType<mbi.platform.drawing.Label>()
                .SkipWhile(l => l.Text != "PROJECT NOTES:").Skip(1).ToArray();
            Assert.True(lines.Length > 1);
            Assert.Equal(LongNote, string.Join(" ", lines.Select(l => l.Text)));
            Assert.All(lines, l => Assert.True(Drawing.RebarXSheet2Tests.OnPaper(view, l, SheetFont.Read(out _)).MaxX
                <= RebarXSheet2.BlocksColumn(SheetSize.A1).MaxX - 1.5));
        }

        /// <summary>Without the font the original line survives and one warning explains both fallbacks.</summary>
        [Fact]
        public void MissingNoteFont()
        {
            // The host registers the font once. Hold its lock while simulating an unreadable file.
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
            var file = typeof(SheetFont).GetField("_file", flags);
            var font = typeof(SheetFont).GetField("_font", flags);
            lock (typeof(SheetFont).GetField("Gate", flags).GetValue(null))
            {
                var original = file.GetValue(null);
                var cached = font.GetValue(null);
                try
                {
                    file.SetValue(null, new Func<byte[]>(() => throw new System.IO.IOException()));
                    font.SetValue(null, null);
                    var log = new Log();
                    var page = Of(log, LongSettings()).SheetOf("P1", out _);
                    Assert.Contains(page.Viewports[0].Scene.Layers.Single(l => l.Id == "block.notes").Primitives
                        .OfType<mbi.platform.drawing.Label>(), l => l.Text == LongNote);
                    Assert.EndsWith("The project name prints on one line, and long notes are not wrapped.", Assert.Single(log.Warnings));
                }
                finally
                {
                    file.SetValue(null, original);
                    font.SetValue(null, cached);
                }
            }
        }

        /// <summary>One extra line moves the last fitting project notes to a complete lists sheet.</summary>
        [Fact]
        public void ScheduleNoteUsesOneLine()
        {
            var original = Of(References(0));
            var type = original.Schedule.Types.Single();
            var lines = SheetNotes.Lines(type, original.Schedule.Preferences, Array.Empty<string>());
            int own = RebarXListsSheet.Fit(SheetSize.A1, type, lines, lines, original.Revisions, original.References,
                original.Schedule.KeyPlan(type), SheetFont.Width(SheetFont.Read(out _))).Notes.Count;
            int count = 0;
            while (true)
            {
                mbi.rebarx.ui.drawing.RebarXSheet2.Column(SheetSize.A1, own + 1 + count + 1, original.Revisions, 0, original.Schedule.KeyPlan(type), out double over);
                if (over > 0) break;
                count++;
            }
            var notes = Enumerable.Range(1, count).Select(i => "Note " + i).ToArray();
            var sheets = Of(References(0), Example.Settings(Example.SettingsRow().Concat(new object[]
            {
                "Bridge", null, null, null, string.Join("\n", notes)
            }).ToArray()));
            string[] Lines(PlatformSheet page) => page.Viewports[0].Scene.Layers.Single(l => l.Id == "block.notes")
                .Primitives.OfType<mbi.platform.drawing.Label>().Select(l => l.Text).ToArray();
            var printed = Lines(sheets.SheetOf("P1", out _));
            Assert.Contains("BAR SCHEDULE: SEE SHEET 3.", printed);
            Assert.Equal(printed, Lines(sheets.ScheduleSheetOf("P1", out _)));
            Assert.Equal("Sheet 4", sheets.ListsSheetView("P1"));
            var extra = sheets.ListsSheetOf("P1", out _);
            var all = extra.Viewports.SelectMany(v => v.Scene.Layers).SelectMany(l => l.Primitives)
                .OfType<mbi.platform.drawing.Label>().Select(l => l.Text.Trim()).ToArray();
            Assert.All(notes, note => Assert.Contains(note, all));
        }

        /// <summary>Overflowing documents have a continuation and a single warning.</summary>
        [Theory]
        [InlineData(200, false)]
        [InlineData(500, true)]
        public void LongListsKeepBothSheets(int documents, bool omitted)
        {
            RebarXSheets sheets = Of(References(documents));
            Assert.NotNull(sheets.SheetOf("P1", out string why));
            Assert.Null(why);
            Assert.True(sheets.NeedsListsSheet("P1"));
            var extra = sheets.ListsSheetOf("P1", out why);
            Assert.Null(why);
            Assert.NotNull(extra);
            Assert.Contains("2 OF 3", Drawing.RebarXScheduleSheetTests.Title(sheets.ScheduleSheetOf("P1", out _)));
            Assert.Contains("3 OF 3", Drawing.RebarXScheduleSheetTests.Title(extra));
            Assert.Same(extra, sheets.ListsSheetOf("P1", out _));
            Assert.Empty(sheets.NoSheets());
            string detail = Assert.Single(sheets.ListWarnings).Value.Detail;
            if (omitted) Assert.EndsWith("documents are on no sheet. Shorten the References table.", detail);
            else Assert.EndsWith("The whole list is on Sheet 3.", detail);
            Assert.False(sheets.NeedsListsSheet(null));
            Assert.False(sheets.NeedsListsSheet("missing"));
            Assert.Null(Of().ListsSheetOf("P1", out why));
            Assert.Null(why);
        }

        /// <summary>Project notes that even the lists' sheet has no room for are counted in the warning, beside the documents.</summary>
        [Theory]
        [InlineData(0, "are on no sheet. Shorten Project notes in Settings.")]
        [InlineData(500, "are on no sheet. Shorten the References table and Project notes in Settings.")]
        public void NotesOnNoSheet_AreInTheWarning(int documents, string end)
        {
            const int typed = 600;
            RebarXSheets sheets = Of(References(documents), Example.Settings(Example.SettingsRow().Concat(new object[]
            {
                "Bridge", null, null, null, string.Join("\n", Enumerable.Range(1, typed).Select(i => "Note " + i)),
            }).ToArray()));
            Assert.NotNull(sheets.ListsSheetOf("P1", out string why));
            Assert.Null(why);

            string detail = Assert.Single(sheets.ListWarnings).Value.Detail;
            Assert.EndsWith(end, detail);
            PileTypeSchedule type = sheets.Schedule.Types.Single();
            var own = SheetNotes.Lines(type, sheets.Schedule.Preferences, new string[0], 3);
            var fit = mbi.rebarx.ui.drawing.RebarXListsSheet.Fit(SheetSize.A1, type, SheetNotes.Lines(type, sheets.Schedule.Preferences, sheets.Notes, 3), own,
                                           sheets.Revisions, sheets.References, sheets.Schedule.KeyPlan(type), SheetFont.Width(SheetFont.Read(out _)));
            int left = mbi.rebarx.ui.drawing.RebarXListsSheet.Of(SheetSize.A1, fit, sheets.Title, sheets.Parties, sheets.Version, new List<string>().AddRange).UnprintedNotes;
            Assert.InRange(left, 1, typed - 1);
            Assert.Contains(left + " project notes are on no sheet", detail);
        }

        [Fact]
        public void SheetOf_ATypeThatDoesNotFit_SaysSo_AndLogsTheRow_Once()
        {
            var log = new Log();
            RebarXSheets sheets = Of(log, Types(Sheet.Row("P1", 3100, 75, 18000, 24)));

            Assert.Null(sheets.SheetOf("P1", out string noSheet));
            Assert.Equal("P1 has no Sheet 1: its drawings don't fit on the sheet.", noSheet);
            Assert.Null(sheets.SheetOf("P1", out noSheet));
            Assert.Equal("P1 has no Sheet 1: its drawings don't fit on the sheet.", noSheet);

            // The refusal is logged once, in all, and names the row alone.
            string warning = Assert.Single(log.Warnings);
            Assert.StartsWith("RebarX has no sheet 1 for Pile types, row 1 (", warning);
        }

        [Fact]
        public void SectionsSheetOf_ATypeWithMoreThanThreeCuts_GivesItsSheet3()
        {
            RebarXSheets sheets = Of(WithP5(1200));

            PlatformSheet sheet2 = sheets.SheetOf("P5", out string noSheet);
            Assert.NotNull(sheet2);
            PlatformSheet sheet3 = sheets.SectionsSheetOf("P5", out noSheet);
            Assert.NotNull(sheet3);
            Assert.NotSame(sheet2, sheet3);
            Assert.Null(noSheet);

            Assert.Same(sheet3, sheets.SectionsSheetOf("P5", out noSheet));
            Assert.Null(noSheet);
        }

        [Fact]
        public void SectionsSheetOf_ATypeThatDoesNotFit_SaysSoOfSheet3Alone()
        {
            var log = new Log();
            RebarXSheets sheets = Of(log, WithP5(3500));

            Assert.NotNull(sheets.SheetOf("P5", out string noSheet));
            Assert.Null(noSheet);
            Assert.Null(sheets.SectionsSheetOf("P5", out noSheet));
            Assert.Equal("P5 has no Sheet 4: its drawings don't fit on the sheet.", noSheet);
            Assert.Null(sheets.SectionsSheetOf("P5", out noSheet));
            Assert.Equal("P5 has no Sheet 4: its drawings don't fit on the sheet.", noSheet);

            string warning = Assert.Single(log.Warnings);
            Assert.StartsWith("RebarX has no sheet 4 for Pile types, row 2 (", warning);
        }

        [Fact]
        public void NoSheets_NamesEachDrawnTypeWithASheetMissing_AndNoTypeLeftOut()
        {
            var log = new Log();
            RebarXSheets sheets = Of(log, FourTypes());

            // The elevation sheet of P1 is made and kept; P5's sections sheet is refused once.
            PlatformSheet kept = sheets.SheetOf("P1", out string noSheet);
            Assert.NotNull(kept);
            Assert.Null(noSheet);
            Assert.Null(sheets.SectionsSheetOf("P5", out noSheet));
            string warning = Assert.Single(log.Warnings);

            IReadOnlyDictionary<string, string> none = sheets.NoSheets();

            Assert.Equal(new[] { "P4" }, sheets.Drawings.LeftOut.Select(t => t.Mark));
            Assert.Equal(new[] { "P2", "P5" }, none.Keys.OrderBy(key => key, StringComparer.Ordinal));
            Assert.Equal("P2 has no elevation sheet: its cage isn't entered yet. Type its zones in Cage first.", none["P2"]);
            Assert.Equal("P5 has no Sheet 4: its drawings don't fit on the sheet.", none["P5"]);

            // The scan keeps P1's sheet and P5's refusal, including the warning already logged.
            Assert.Same(none, sheets.NoSheets());
            Assert.Same(kept, sheets.SheetOf("P1", out noSheet));
            Assert.Null(noSheet);
            Assert.Equal(warning, Assert.Single(log.Warnings));
        }

        [Fact]
        public void NoSheets_ReusesAllFourSheetsAlreadyShown()
        {
            var sheets = Of(ExportTests.CaseTables(true, true));
            Assert.NotNull(sheets.SheetOf("P1", out _));
            Assert.NotNull(sheets.SectionsSheetOf("P1", out _));
            Assert.NotNull(sheets.ScheduleSheetOf("P1", out _));
            Assert.NotNull(sheets.ListsSheetOf("P1", out _));
            int made = sheets.Made;

            Assert.Empty(sheets.NoSheets());

            Assert.Equal(made, sheets.Made);
            Assert.Single(sheets.ListWarnings);
        }

        [Theory]
        [InlineData("P1")]
        [InlineData("P5")]
        public void NoSheets_ChecksOtherTypesWithoutReplacingThePreview(string mark)
        {
            var sheets = Of(WithP5(1200).Concat(new[] { References(38) }).ToArray());
            var schedule = sheets.ScheduleSheetOf(mark, out _);
            var lists = sheets.ListsSheetOf(mark, out _);
            Assert.NotNull(schedule);
            Assert.NotNull(lists);

            Assert.Empty(sheets.NoSheets());

            Assert.Equal(2, sheets.ListWarnings.Count);
            Assert.Same(schedule, sheets.ScheduleSheetOf(mark, out _));
            Assert.Same(lists, sheets.ListsSheetOf(mark, out _));
            Assert.Equal(7, sheets.Made);
        }

        [Fact]
        public void SheetOf_WhenBothDetailsFitAtOneToTwenty_DropsTheScaleWarning()
        {
            var sheets = Of(
                Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 2000, 75, 9000, 1)),
                Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 2500, 24, 32), Sheet.Row("P1", 2, 500, 24, 25),
                    Sheet.Row("P1", 3, 500, 20, 25), Sheet.Row("P1", 4, 2500, 16, 25), Sheet.Row("P1", 5, 3000, 12, 25)),
                Sheet.Read(RebarXTables.SpiralZones, Sheet.Row("P1", 1, 9000, 12, 150)),
                Sheet.Read(RebarXTables.RingZones, Sheet.Row("P1", 1, 9000, 20, 2000)),
                Sheet.Read(RebarXTables.Piles, Sheet.Row("Q1", "P1", 1000, 2000, -2.5, -11.6)));
            var sheet = sheets.SheetOf("P1", out string noSheet);
            Assert.Null(noSheet);
            Assert.Equal(20, sheet.Find(RebarXSheet2.HeadDetailSlot).Transform.Ratio);
            Assert.Equal(20, sheet.Find(RebarXSheet2.ToeDetailSlot).Transform.Ratio);
            Assert.Empty(sheets.ScaleWarnings);
        }

        // Fifteen runs leave too little width even at the elevation's 1:22.7.
        internal static TableSnapshot[] SmallerDetails()
            => new[]
            {
                Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 2000, 75, 60000, 1)),
                Sheet.Read(RebarXTables.LongitudinalZones,
                    Enumerable.Range(1, 15).Select(i => Sheet.Row("P1", i, 4000, 44 - 2 * i, 25)).ToArray()),
                Sheet.Read(RebarXTables.SpiralZones, Sheet.Row("P1", 1, 60000, 12, 150)),
                Sheet.Read(RebarXTables.RingZones, Sheet.Row("P1", 1, 60000, 20, 2000)),
                Sheet.Read(RebarXTables.Piles, Sheet.Row("Q1", "P1", 1000, 2000, -2.5, -62.6))
            };

        [Fact]
        public void SheetOf_WithASmallerHeadDetail_KeepsTheScaleWarning()
        {
            var log = new Log();
            RebarXSheets sheets = Of(log, SmallerDetails());

            Assert.NotNull(sheets.SheetOf("P1", out string noSheet));
            Assert.Null(noSheet);

            KeyValuePair<string, string> warning = Assert.Single(sheets.ScaleWarnings);
            Assert.Equal("P1", warning.Key);
            Assert.Contains("head detail at 1:40", warning.Value);
            Assert.Equal(new[] { "Pile types, row 1, Diameter. " + warning.Value }, log.Warnings);
        }

        // Findings never stop the drawing (#1839): where a wide pile's short cage has no room for the way Settings asks, its
        // The elevation sheet comes with the default's levels and says why (#1739).
        [Theory]
        [InlineData("From highest to lowest", 2000, false)]
        [InlineData("Above or below the cut-off", 2000, false)]
        [InlineData("Levels at cut-off and toe only", 2000, false)]
        [InlineData("Levels at cut-off and toe only", 3000, false)]
        [InlineData("Levels at cut-off and toe only", 1200, false)]
        // A bar stopping short adds BOTTOM 5.000 BELOW CUT-OFF beside the pile.
        [InlineData("Levels at cut-off and toe only", 1400, true, 5000)]
        public void SheetOf_WithNoRoomForTheChosenLevels_WritesTheDefaultsAndSaysWhy(string way, int diameter, bool falls, int end = 6000)
        {
            var log = new Log();
            RebarXSheets sheets = LevelSheets(log, way, diameter, 24, 25, 1500, end);
            var sheet = sheets.SheetOf("P1", out string noSheet);
            Assert.Null(noSheet);
            string[] words = sheet.Viewports.SelectMany(v => v.Scene.Layers).SelectMany(l => l.Primitives).OfType<mbi.platform.drawing.Label>().Select(l => l.Text).ToArray();
            string told = string.Join(" ", sheets.ScaleWarnings.Values);
            Assert.Equal(falls, told.StartsWith("Sheet 1 shows each level from highest to lowest, not the way Settings asks under Levels where cut-offs differ. "
                                                + "The sheet has no room for that way with this pile diameter and cage length.", StringComparison.Ordinal));
            Assert.Equal(falls, log.Warnings.Any(w => w.StartsWith("Pile types, row 1, Diameter. Sheet 1 shows each level", StringComparison.Ordinal)));
            // The cap's top: -0.500 at the highest pile and -1.500 at the lowest.
            bool two = words.Contains("CAP TOP −0.500\nTO −1.500");
            Assert.Equal(falls || way == "From highest to lowest", two);
            if (falls) Assert.Contains("BOTTOM −7.000 TO −8.000", words);
        }

        private static RebarXSheets LevelSheets(Log log, string way, int diameter, int bars, int size, int cap, int end = 6000)
        {
            var headers = RebarXTables.Settings.Columns.Select(c => c.Header).ToArray();
            var cells = new object[headers.Length];
            Example.SettingsRow().CopyTo(cells, 0);
            cells[Array.IndexOf(headers, "Bottom cover")] = 75;
            cells[Array.IndexOf(headers, "Levels where cut-offs differ")] = way;
            return Of(log, Sheet.Read(RebarXTables.Settings, cells),
                Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", diameter, 75, 6000, 2)),
                Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, end, bars, size)),
                Sheet.Read(RebarXTables.SpiralZones, Sheet.Row("P1", 1, 6000, 12, 150)),
                Sheet.Read(RebarXTables.RingZones, Sheet.Row("P1", 1, 6000, 20, 2000)),
                Sheet.Read(RebarXTables.Piles, Sheet.Row("Q1", "P1", 1000, 2000, -2.0, -8.075, null, null, "PC1"), Sheet.Row("Q2", "P1", 9000, 2000, -3.0, -9.075, null, null, "PC1")),
                Sheet.Read(RebarXTables.PileCaps, Sheet.Row("PC1", cap)));
        }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.window;
using mbi.platform.validation;
using mbi.rebarx.core;
using mbi.rebarx.ui.results;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using mbi.window.core;
using UglyToad.PdfPig;
using Xunit;
using ButtonState = mbi.window.core.ButtonState;
using PlatformSheet = mbi.platform.drawing.Sheet;
using Label = mbi.platform.drawing.Label;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// RebarX's export of the elevation sheet (#1315, #1106 T6d): the split «Export PDF ▾ Export CAD (DWG + DXF)» on the pages that open
    /// with the Drawing tab, the files it writes where the save dialog says, and the Drawing tab's Sheet view. The export itself
    /// is <see cref="RebarXExport"/>'s (#2507), which the tab asks; these go through the window, as the user does. No window is
    /// shown and no dialog opens: the test's own dialogs answer the save dialog with a path in a temporary folder.
    /// </summary>
    public class ExportTests : IDisposable
    {
        private const double PointsPerMm = 72 / 25.4;

        private readonly string _folder = Path.Combine(Path.GetTempPath(), "rebarx-export-" + Guid.NewGuid().ToString("N"));

        public ExportTests()
        {
            Directory.CreateDirectory(_folder);
        }

        public void Dispose()
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        private void CheckPdfFiles(string stem)
        {
            var expected = new[] { "Bar schedule", "Sheet 1", "Sheet 2", "Spiral detail" };
            Assert.Equal(expected.Select(name => stem + " - " + name + ".pdf"), Directory.GetFiles(_folder).Select(Path.GetFileName).OrderBy(n => n));
        }

        internal void CheckTurnedOff(WorkbookSnapshot book)
        {
            var reader = new Reader();
            reader.Add(book.Tables.Values);
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            using (RebarXContent content = Content(context, reader))
            {
                Assert.True(Slot(Export(content)).Press());
                Assert.Contains(content.Content.StatusItems, i => i.Text.EndsWith("(1 warning turned off in Settings).", StringComparison.Ordinal));
                string page = Assert.Single(Directory.GetFiles(_folder, "*Warnings.pdf"));
                Assert.Contains(Squeezed("1 warning turned off in Settings"), PdfText(page));
            }
        }

        [Fact]
        public void DrawingPage_HasTheExportSplit_PdfThenCad()
        {
            using (RebarXContent content = Content(new Context()))
            {
                WindowPage[] pages = content.Content.Groups.Single().Elements.Single().Pages.ToArray();
                foreach (WindowPage page in pages.Where(p => p.OpensWithTab == RebarXDrawingTab.TabId))
                {
                    PageAction export = page.Export;
                    Assert.NotNull(export);
                    Assert.Equal(("rebarx.export-pdf", "Export PDF"), (export.Id, export.Label));
                    PageAction cad = Assert.Single(export.Alternatives);
                    Assert.Equal(("rebarx.export-cad", "Export CAD (DWG + DXF)"), (cad.Id, cad.Label));
                    Assert.Null(export.Action.Confirm);
                    Assert.Null(cad.Action.Confirm);
                    Assert.Equal(ButtonState.Active, Slot(export).State);
                    Assert.Equal(ButtonState.Active, Slot(cad).State);
                }
                Assert.Equal(new[] { RebarXContent.PileTypesPage, RebarXContent.CagePage, RebarXContent.PilesPage },
                             pages.Where(p => p.Export != null).Select(p => p.Id));
            }
        }

        [Fact]
        public void Export_NoSheet_CannotAct()
        {
            // Without a hasher nothing is drawn, so the chosen type has no sheet.
            var context = new Context();
            using (var content = new RebarXContent(context, Reader.Example()))
            {
                PageAction export = content.Content.Page(RebarXContent.PilesPage).Export;
                Assert.Equal(ButtonState.Inactive, Slot(export).State);
                Assert.Equal(ButtonState.Inactive, Slot(export.Alternatives.Single()).State);
                Assert.False(Slot(export).Press());
                Assert.Empty(context.Asked);
            }

            // A type whose cage the reading refuses (no cage length) is not drawn, and has no sheet either.
            var refused = new Context();
            var reader = Reader.Example();
            reader.Add(new[] { Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, null, 24)) });
            using (var content = new RebarXContent(refused, reader, hasher: TextHasher.Instance))
            {
                PageAction export = content.Content.Page(RebarXContent.PilesPage).Export;
                Assert.Equal(ButtonState.Inactive, Slot(export).State);
                Assert.Equal(ButtonState.Inactive, Slot(export.Alternatives.Single()).State);
            }
        }

        [Fact]
        public void ExportPdf_WritesAPdf_ThatReopens()
        {
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            using (RebarXContent content = Content(context, Named()))
            {
                Assert.True(Slot(Export(content)).Press());

                // The default name: the workbook's, as the project has none, then the type and the sheet.
                (string title, string fileName, string filter) = Assert.Single(context.Asked);
                Assert.Equal("Export PDF", title);
                Assert.Equal("Tower A - P1 - Sheet 1.pdf", fileName);
                Assert.Contains("*.pdf", filter);

                string path = Path.Combine(_folder, fileName);
                CheckPdfFiles("Tower A - P1");
                using (PdfDocument pdf = PdfDocument.Open(File.ReadAllBytes(path)))
                {
                    Assert.Equal(1, pdf.NumberOfPages);
                    // A1 landscape, 841 × 594 mm.
                    Assert.Equal(841 * PointsPerMm, pdf.GetPage(1).Width, 1);
                    Assert.Equal(594 * PointsPerMm, pdf.GetPage(1).Height, 1);
                    Assert.Contains("SHEET", pdf.GetPage(1).Text);
                }

                // The sheet's own words (answers 4 and 5): SHEET 1 OF 2, the title block's values from Settings, and the notes.
                string text = PdfText(path);
                Assert.Contains(Squeezed("PILE TYPE P1"), text);
                Assert.Contains(Squeezed("1 OF 2"), text);
                foreach (string typed in Typed) Assert.Contains(Squeezed(typed), text);

                // No dialog says so: the status line does, for a few seconds.
                Assert.Empty(context.Informed);
                Assert.Empty(context.Errors);
                Assert.Contains(content.Content.StatusItems, i => i.Text == "Saved Tower A - P1 - Sheet 1.pdf.");
            }
        }

        [Fact]
        public void ExportPdf_PrintsThePartiesRevisionsAndReferences()
        {
            // The sheet's parties, revisions and references blocks print what their tables hold (#1360): one contractor,
            // with no Arabic name, one revision and one reference, in the example's workbook.
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            Reader reader = Named();
            reader.Add(new[]
            {
                Sheet.Read(RebarXTables.Parties, Sheet.Row("Contractor", "Acme Builders", null, "Jeddah")),
                Sheet.Read(RebarXTables.Revisions, Sheet.Row("0", "2026-01-01", "FOR APPROVAL", "AB", "CD", "EF")),
                Sheet.Read(RebarXTables.References, Sheet.Row("GENERAL ARRANGEMENT", "GA-001")),
            });
            using (RebarXContent content = Content(context, reader))
            {
                Assert.True(Slot(Export(content)).Press());

                (string title, string fileName, string filter) = Assert.Single(context.Asked);
                Assert.Equal("Export PDF", title);
                Assert.Equal("Tower A - P1 - Sheet 1.pdf", fileName);
                Assert.Contains("*.pdf", filter);

                string path = Path.Combine(_folder, fileName);
                CheckPdfFiles("Tower A - P1");
                using (PdfDocument pdf = PdfDocument.Open(File.ReadAllBytes(path)))
                {
                    Assert.Equal(1, pdf.NumberOfPages);
                    // A1 landscape, 841 × 594 mm.
                    Assert.Equal(841 * PointsPerMm, pdf.GetPage(1).Width, 1);
                    Assert.Equal(594 * PointsPerMm, pdf.GetPage(1).Height, 1);
                }

                // The three blocks' rows in the PDF's text, and Settings' values still.
                string text = PdfText(path);
                foreach (string typed in new[] { "Acme Builders", "Jeddah", "FOR APPROVAL", "GENERAL ARRANGEMENT", "GA-001" })
                    Assert.Contains(Squeezed(typed), text);
                foreach (string typed in Typed) Assert.Contains(Squeezed(typed), text);

                Assert.Empty(context.Informed);
                Assert.Empty(context.Errors);
                Assert.Contains(content.Content.StatusItems, i => i.Text == "Saved Tower A - P1 - Sheet 1.pdf.");
            }
        }

        [Fact]
        public void ExportPdf_PrintsTheModelsNotesAboveTheProjectNotes()
        {
            // The notes block (#1450): the notes RebarX writes from the model, numbered, then PROJECT NOTES and the lines typed
            // in Settings, neither numbered, in the order the block draws them.
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            using (RebarXContent content = Content(context, Named()))
            {
                Assert.True(Slot(Export(content)).Press());

                string text = PdfText(Path.Combine(_folder, "Tower A - P1 - Sheet 1.pdf"));
                Assert.Contains(Squeezed("1. ALL DIMENSIONS ARE IN mm AND LEVELS IN m. DO NOT SCALE. 2. SHAPE CODES AND STEEL NOTATION TO BS 8666:2005."
                                         + " 3. H: STEEL GRADE B500A, B500B OR B500C TO BS 4449."), text);
                Assert.Contains(Squeezed("8. WHERE THE SPIRAL CHANGES PITCH OR SIZE INSIDE A CAGE, ONE SPIRAL LAPS THE OTHER."
                                         + " 9. RINGS ARE FIXED INSIDE THE LONGITUDINAL BARS; AT A JOINT THEY ARE THE UPPER CAGE'S."
                                         + " 10. CUT LENGTHS ARE ROUNDED UP TO A MULTIPLE OF 25 mm."
                                         + " 11. BAR SCHEDULE: SEE SHEET 2."
                                         + " PROJECT NOTES: " + Typed[4] + " " + Typed[5]), text);
                Assert.Empty(context.Errors);
            }
        }

        [Fact]
        public void ExportPdf_PrintsTheKeyPlan()
        {
            // The sheet's key plan block draws the type's piles from the schedule (#1385): the example's workbook, unchanged,
            // shows P1's own piles, and the caption under them counts the 24.
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            using (RebarXContent content = Content(context, Named()))
            {
                Assert.True(Slot(Export(content)).Press());

                (string title, string fileName, string filter) = Assert.Single(context.Asked);
                Assert.Equal("Export PDF", title);
                Assert.Equal("Tower A - P1 - Sheet 1.pdf", fileName);
                Assert.Contains("*.pdf", filter);

                string path = Path.Combine(_folder, fileName);
                CheckPdfFiles("Tower A - P1");
                using (PdfDocument pdf = PdfDocument.Open(File.ReadAllBytes(path)))
                {
                    Assert.Equal(1, pdf.NumberOfPages);
                    // A1 landscape, 841 × 594 mm.
                    Assert.Equal(841 * PointsPerMm, pdf.GetPage(1).Width, 1);
                    Assert.Equal(594 * PointsPerMm, pdf.GetPage(1).Height, 1);
                }

                // The key plan's caption in the PDF's text, and Settings' values still.
                string text = PdfText(path);
                Assert.Contains(Squeezed("PILE TYPE P1: THIS DRAWING (24 PILES)"), text);
                foreach (string typed in Typed) Assert.Contains(Squeezed(typed), text);

                Assert.Empty(context.Informed);
                Assert.Empty(context.Errors);
                Assert.Contains(content.Content.StatusItems, i => i.Text == "Saved Tower A - P1 - Sheet 1.pdf.");
            }
        }

        [Fact]
        public void ExportPdf_NoProjectName_TakesTheWorkbooksName()
        {
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            using (RebarXContent content = Content(context))
            {
                Assert.True(Slot(Export(content)).Press());
                Assert.Equal("Bridge - P1 - Sheet 1.pdf", Assert.Single(context.Asked).FileName);
                CheckPdfFiles("Bridge - P1");
            }
        }

        [Fact]
        public void Export_OverExistingFiles_ReplacesThem()
        {
            // The save dialog asks before it replaces a file, so a second export over the first is the usual case.
            string pdf = Path.Combine(_folder, "Bridge - P1 - Sheet 1.pdf");
            string dwg = Path.Combine(_folder, "Bridge - P1 - Sheet 1.dwg");
            string dxf = Path.Combine(_folder, "Bridge - P1 - Sheet 1.dxf");
            string bars = Path.Combine(_folder, "Bridge - P1 - Bar schedule.pdf");
            string spiral = Path.Combine(_folder, "Bridge - P1 - Spiral detail.pdf");
            foreach (string old in new[] { bars, spiral, pdf, dwg, dxf }) File.WriteAllText(old, "old");
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            using (RebarXContent content = Content(context))
            {
                Assert.True(Slot(Export(content)).Press());
                Assert.True(Slot(Export(content).Alternatives.Single()).Press());

                Assert.Empty(context.Errors);
                Assert.Contains(Squeezed("P1-02 01"), PdfText(bars));
                Assert.Contains("LAP", PdfText(spiral));
                // The sheets and both A4 PDFs, with no temporary file or backup beside them.
                Assert.Equal(new[] { bars, spiral, dwg, dxf, pdf, dwg.Replace("Sheet 1", "Sheet 2"), dxf.Replace("Sheet 1", "Sheet 2"), pdf.Replace("Sheet 1", "Sheet 2") }.OrderBy(p => p), Directory.GetFiles(_folder).OrderBy(p => p));
                using (PdfDocument document = PdfDocument.Open(File.ReadAllBytes(pdf))) Assert.Equal(1, document.NumberOfPages);
                Assert.NotEmpty(DwgReader.Read(dwg, null).Entities);
                Assert.NotEmpty(DxfReader.Read(dxf, null).Entities);
            }
        }

        /// <summary>Locking either DXF restores any earlier files and leaves no new ones.</summary>
        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        public void ExportCad_DxfLocked_KeepsTheEarlierPair(int lockedSheet)
        {
            // #1315 rule 4: a failed export leaves the folder as it was. The DXF is open in a CAD program; the DWG is moved
            // first, and is put back when the DXF cannot be replaced.
            string dwg = Path.Combine(_folder, "Bridge - P1 - Sheet 1.dwg");
            string dxf = Path.Combine(_folder, $"Bridge - P1 - Sheet {lockedSheet}.dxf");
            File.WriteAllText(dwg, "earlier dwg");
            File.WriteAllText(dxf, "earlier dxf");
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            using (RebarXContent content = Content(context))
            using (new FileStream(dxf, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Slot(Export(content).Alternatives.Single()).Press();

                (string title, string message) = Assert.Single(context.Errors);
                Assert.Equal("Export CAD", title);
                Assert.False(string.IsNullOrWhiteSpace(message));
                Assert.DoesNotContain(content.Content.StatusItems, i => i.Text.StartsWith("Saved", StringComparison.Ordinal));
            }
            Assert.Equal(new[] { dwg, dxf }.OrderBy(p => p), Directory.GetFiles(_folder).OrderBy(p => p));
            Assert.Equal("earlier dwg", File.ReadAllText(dwg));
            Assert.Equal("earlier dxf", File.ReadAllText(dxf));
        }

        [Fact]
        public void WriteAll_ALaterMoveFails_TheEarlierNewFileIsGone()
        {
            // With no earlier file, the first file moved is deleted when the second cannot take its name: here a folder holds it.
            string first = Path.Combine(_folder, "a.dwg");
            string second = Path.Combine(_folder, "a.dxf");
            Directory.CreateDirectory(second);
            var targets = new[]
            {
                new KeyValuePair<string, Action<Stream>>(first, stream => stream.WriteByte(1)),
                new KeyValuePair<string, Action<Stream>>(second, stream => stream.WriteByte(2)),
            };

            Assert.ThrowsAny<IOException>(() => RebarXExport.WriteAll(targets));

            Assert.Empty(Directory.GetFiles(_folder));
            Assert.Equal(new[] { second }, Directory.GetDirectories(_folder));
        }

        [Fact]
        public void Export_AfterRecognize_WritesTheNewTables()
        {
            // The sheet made of the tables read before is not kept past a Recognize (#1315 tests S3).
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            Reader reader = Named();
            using (var content = new RebarXContent(context, reader, hasher: TextHasher.Instance))
            {
                Assert.True(Slot(Export(content)).Press());
                string path = Path.Combine(_folder, "Tower A - P1 - Sheet 1.pdf");
                Assert.Contains(Squeezed("Dana Drafter"), PdfText(path));

                reader.Add(new[] { Example.Settings(Example.SettingsRow().Concat(new object[] { "Tower A", "Sami Second" }).ToArray()) });
                PageAction recognize = content.Content.Page(RebarXContent.PilesPage).OtherActions
                                              .Single(a => a.Id == RebarXContent.RecognizeAgainAction);
                Assert.True(Slot(recognize).Press());
                Assert.True(Slot(Export(content)).Press());

                string text = PdfText(path);
                Assert.Contains(Squeezed("Sami Second"), text);
                Assert.DoesNotContain(Squeezed("Dana Drafter"), text);
            }
        }

        [Fact]
        public void Sheet3_OfATypeWithMoreThanThreeCuts_IsAViewOfItsOwn_AndTheExportWritesItBesideSheet2()
        {
            // #1521: P5 has four cuts, so its sections and their details are on its sections sheet, the fourth sheet of five. The tab
            // shows that sheet as a view of its own while P5 is chosen, and the export writes it as its own file beside the
            // chosen one, as the DXF beside the DWG (the coordinator's ruling on #1521's Q5).
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            using (var content = Content(context, FourCuts()))
            using (var body = Assert.IsAssignableFrom<Panel>(content.CreateTabBody(RebarXDrawingTab.TabId)))
            {
                ComboBox picker = body.Controls.OfType<ComboBox>().Single();
                Assert.Equal(new[] { "P1", "P5" }, picker.Items.Cast<string>());
                Control views = body.Controls.Cast<Control>().Single(c => c.AccessibleName == "View");
                Assert.Equal(new[] { "Elevation and sections", "Sheet 1", "Sheet 2" }, views.Controls.OfType<RadioButton>().Select(c => c.Text));

                picker.SelectedIndex = 1;
                RadioButton[] choices = views.Controls.OfType<RadioButton>().ToArray();
                Assert.Equal(new[] { "Elevation and sections", "Sheet 3", "Sheet 4", "Sheet 5" }, choices.Select(c => c.Text));
                choices[2].Checked = true;
                Assert.Equal(new[] { false, false, true, false }, choices.Select(c => c.Checked));
                DrawingCanvas sheet = body.Controls.OfType<DrawingCanvas>().Single(c => c.AccessibleName == "Sheet 4, P5");
                Assert.Contains("PILE TYPE P5", Texts(sheet.Scene));
                Assert.Contains("4 OF 5", Texts(sheet.Scene));

                // The sections and schedule are beside the chosen file.
                Assert.True(Slot(Export(content)).Press());
                Assert.Equal("Bridge - P5 - Sheet 3.pdf", Assert.Single(context.Asked).FileName);
                string two = Path.Combine(_folder, "Bridge - P5 - Sheet 3.pdf"), three = Path.Combine(_folder, "Bridge - P5 - Sheet 4.pdf");
                string bars = Path.Combine(_folder, "Bridge - P5 - Bar schedule.pdf");
                Assert.Contains(Squeezed("P5-05 01"), PdfText(bars));
                Assert.Equal(new[] { bars, two, three, Path.Combine(_folder, "Bridge - P5 - Sheet 5.pdf"), Path.Combine(_folder, "Bridge - P5 - Spiral detail.pdf") }, Directory.GetFiles(_folder).OrderBy(p => p));
                Assert.Contains(Squeezed("SECTIONS A TO D: SEE SHEET 4"), PdfText(two));
                Assert.Contains(Squeezed("3 OF 5"), PdfText(two));
                Assert.Contains(Squeezed("PILE TYPE P5"), PdfText(three));
                Assert.Contains(Squeezed("4 OF 5"), PdfText(three));

                // Its CAD: a DWG and a DXF of each sheet.
                Assert.True(Slot(Export(content).Alternatives.Single()).Press());
                Assert.Empty(context.Errors);
                Assert.Equal(11, Directory.GetFiles(_folder).Length);
                Assert.True(File.Exists(Path.Combine(_folder, "Bridge - P5 - Sheet 4.dwg")));
                Assert.True(File.Exists(Path.Combine(_folder, "Bridge - P5 - Sheet 4.dxf")));
                // Each sheet's CAD holds that sheet: the elevation its number and the line that sends the reader on, the sections sheet its own
                // number (#1597's tests review, SHOULD-5).
                foreach (string kind in new[] { ".dwg", ".dxf" })
                {
                    string[] second = CadTexts(Path.Combine(_folder, "Bridge - P5 - Sheet 3" + kind));
                    string[] third = CadTexts(Path.Combine(_folder, "Bridge - P5 - Sheet 4" + kind));
                    Assert.Contains("3 OF 5", second);
                    Assert.Contains("SECTIONS A TO D: SEE SHEET 4", second);
                    Assert.DoesNotContain("4 OF 5", second);
                    Assert.Contains("4 OF 5", third);
                    Assert.Contains("5 OF 5", CadTexts(Path.Combine(_folder, "Bridge - P5 - Sheet 5" + kind)));
                    Assert.DoesNotContain("3 OF 5", third);
                }

                // Back to P1, which has no sections sheet: its view goes, and Sheet 1 is shown in its place.
                picker.SelectedIndex = 0;
                choices = views.Controls.OfType<RadioButton>().ToArray();
                Assert.Equal(new[] { "Elevation and sections", "Sheet 1", "Sheet 2" }, choices.Select(c => c.Text));
                Assert.True(choices[1].Checked);
                Assert.Single(body.Controls.OfType<DrawingCanvas>(), c => c.AccessibleName == "Sheet 1, P1");
            }
        }

        [Fact]
        public void LeavingATypeWithASectionsSheet_KeepsTheView_WhereSheet3WasNotTheOneShown()
        {
            // Switching types keeps the drawing view when the sections sheet was not selected.
            using (var content = Content(new Context(), FourCuts()))
            using (var body = Assert.IsAssignableFrom<Panel>(content.CreateTabBody(RebarXDrawingTab.TabId)))
            {
                ComboBox picker = body.Controls.OfType<ComboBox>().Single();
                picker.SelectedItem = "P5";
                Choices(body)[0].Checked = true;
                Assert.Equal(new[] { true, false, false, false }, Choices(body).Select(c => c.Checked));

                picker.SelectedItem = "P1";
                Assert.Equal(new[] { "Elevation and sections", "Sheet 1", "Sheet 2" }, Choices(body).Select(c => c.Text));
                Assert.Equal(new[] { true, false, false }, Choices(body).Select(c => c.Checked));
                Assert.Contains(body.Controls.OfType<DrawingCanvas>(), c => c.AccessibleName == "Elevation, P1");
            }
        }

        [Fact]
        public void Export_OfATypeWhoseSectionsSheetIsRefused_CannotAct()
        {
            // The export writes both sheets or neither (#1521). At Ø3500, P5's elevation sheet composes and its sections sheet does
            // not, its 24 cuts passing the frame: the export is off for P5, as for a type with no sheet (#1597's tests
            // review, SHOULD-3).
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            using (var content = Content(context, FourCuts(3500)))
            using (var body = Assert.IsAssignableFrom<Panel>(content.CreateTabBody(RebarXDrawingTab.TabId)))
            {
                body.Controls.OfType<ComboBox>().Single().SelectedItem = "P5";
                PageAction export = Export(content);
                Assert.Equal(ButtonState.Inactive, Slot(export).State);
                Assert.Equal(ButtonState.Inactive, Slot(export.Alternatives.Single()).State);
                Assert.False(Slot(export).Press());
                Assert.Empty(context.Asked);
                Assert.Empty(Directory.GetFiles(_folder));

                // P1 has no sections sheet, and its export acts.
                body.Controls.OfType<ComboBox>().Single().SelectedItem = "P1";
                Assert.Equal(ButtonState.Active, Slot(Export(content)).State);
            }
        }

        [Fact]
        public void Export_WhereNoTypeIsDrawn_SaysSo()
        {
            // Turns that run into each other (V-01) leave P1, the only type, out: the window's own «Not available yet» said nothing of it (#1439).
            var reader = Reader.Example();
            reader.Add(new[] { Sheet.Read(RebarXTables.SpiralZones, Sheet.Row("P1", 1, 18000, 12, 12)) });
            using (var content = Content(new Context(), reader))
            using (content.CreateTabBody(RebarXDrawingTab.TabId))
                Assert.Equal((ButtonState.Inactive, "No pile type is drawn, so there's no sheet to export."), (Slot(Export(content)).State, Slot(Export(content)).ReasonText));
        }

        // Whether the Drawing tab says, right under its list of types, that the one shown has no cage.
        private static bool SaysNoCage(Control body)
        {
            System.Windows.Forms.Label words = body.Controls.OfType<System.Windows.Forms.Label>().SingleOrDefault(l => l.Text == "Cage not entered yet");
            if (words == null) return false;
            Assert.Equal(body.Controls.GetChildIndex(body.Controls.OfType<ComboBox>().Single()) - 1, body.Controls.GetChildIndex(words));
            return true;
        }

        [Fact]
        public void Export_WhereNoTypeHasACageYet_IsOffAndSaysWhatToType_AndTheOutlineIsDrawn()
        {
            var reader = Reader.Example();
            reader.Add(new[] { PileTables.Longitudinal, PileTables.Spiral, PileTables.Rings }.Select(t => Sheet.Read(RebarXTables.Find(t))).ToArray());
            using (var content = Content(new Context(), reader))
            using (Control body = content.CreateTabBody(RebarXDrawingTab.TabId))
            {
                Assert.Equal((ButtonState.Inactive, "P1 has no elevation sheet: its cage isn't entered yet. Type its zones in Cage first."),
                             (Slot(Export(content)).State, Slot(Export(content)).ReasonText));
                Assert.True(SaysNoCage(body));
                Assert.NotNull(body.Controls.OfType<DrawingCanvas>().Single(c => c.AccessibleName == RebarXDrawingTab.ElevationCaption("P1")).Scene);
            }
        }

        [Fact]
        public void SheetView_OfATypeWithNoSheet2_SaysSoAndWhy_AndExportGivesTheReason()
        {
            // At 3100 mm across no scale fits P1's drawings on sheet 1: the view was blank and the export off, with no word of
            // either (#1748).
            const string why = "P1 has no Sheet 1: its drawings don't fit on the sheet.";
            using (var content = Content(new Context(), WideP1()))
            using (var body = Assert.IsAssignableFrom<Panel>(content.CreateTabBody(RebarXDrawingTab.TabId)))
            {
                Choices(body)[1].Checked = true;
                DrawingCanvas sheet = body.Controls.OfType<DrawingCanvas>().Single(c => c.AccessibleName == "Sheet 1, P1");
                Assert.Null(sheet.Scene);
                Assert.Equal(why, sheet.NoSceneText);
                // The words stand under the views, on screen in the smallest window: a sheet's height put them below its foot.
                Assert.Equal(RebarXDrawingTab.NoSheetHeightDip * sheet.Dpi / 96, sheet.Height);
                PageAction export = Export(content);
                Assert.Equal((ButtonState.Inactive, why), (Slot(export).State, Slot(export).ReasonText));
                Assert.Equal(why, Slot(export.Alternatives.Single()).ReasonText);
            }
        }

        [Fact]
        public void SheetView_OfATypeWhoseSectionsSheetIsRefused_SaysSo_AndTheWordsGoWithTheType()
        {
            // P5's elevation sheet composes at 3500 mm across and its sections sheet does not. The export writes both or neither, so it gives
            // the sections sheet's reason on every view (#1748).
            const string why = "P5 has no Sheet 4: its drawings don't fit on the sheet.";
            using (var content = Content(new Context(), FourCuts(3500)))
            using (var body = Assert.IsAssignableFrom<Panel>(content.CreateTabBody(RebarXDrawingTab.TabId)))
            {
                ComboBox picker = body.Controls.OfType<ComboBox>().Single();
                picker.SelectedItem = "P5";
                Assert.Equal(why, Slot(Export(content)).ReasonText);
                Choices(body)[1].Checked = true;
                DrawingCanvas sheet = body.Controls.OfType<DrawingCanvas>().Single(c => c.AccessibleName == "Sheet 3, P5");
                Assert.NotNull(sheet.Scene);
                Assert.Null(sheet.NoSceneText);
                Choices(body)[2].Checked = true;
                Assert.Null(sheet.Scene);
                Assert.Equal(why, sheet.NoSceneText);

                Assert.Equal(RebarXDrawingTab.NoSheetHeightDip * sheet.Dpi / 96, sheet.Height);

                picker.SelectedItem = "P1";
                Assert.NotNull(sheet.Scene);
                Assert.Null(sheet.NoSceneText);
                Assert.Equal(480 * sheet.Dpi / 96, sheet.Height);
                Assert.Null(Slot(Export(content)).ReasonText);
            }
        }

        [Fact]
        public void ChoosingAnotherTypeWithNoSheet_RedrawsTheWindow_SoTheExportsReasonNamesIt()
        {
            // The export stays off from P1 to P5, and its reason changes (#1748).
            var context = new Context();
            Reader reader = FourCuts(3500);
            object[][] types = Example.Rows()[PileTables.Types];
            types[0] = (object[])types[0].Clone();
            types[0][1] = 3100;
            reader.Add(new[] { Sheet.Read(RebarXTables.PileTypes, types.Concat(new[] { Sheet.Row("P5", 3500, 75, 18000, null) }).ToArray()) });
            using (var content = Content(context, reader))
            using (var body = Assert.IsAssignableFrom<Panel>(content.CreateTabBody(RebarXDrawingTab.TabId)))
            {
                ComboBox picker = body.Controls.OfType<ComboBox>().Single();
                Assert.Equal("P1", picker.SelectedItem);
                Assert.StartsWith("P1 has no Sheet 1", Slot(Export(content)).ReasonText);
                int redraws = context.Redraws;
                picker.SelectedItem = "P5";
                Assert.StartsWith("P5 has no Sheet 4", Slot(Export(content)).ReasonText);
                Assert.Equal(redraws + 1, context.Redraws);
            }
        }

        /// <summary>Long lists leave a sheet available, and shortening them returns the view to Sheet 1.</summary>
        [Theory]
        [InlineData(200, 1)]
        [InlineData(1, 200)]
        [InlineData(38, 1)]
        [InlineData(30, 37)]
        [InlineData(100, 100)]
        public void LongLists_KeepSheet2AndExport(int references, int notes)
        {
            Reader reader = Lists(references, notes);
            using (var content = Content(new Context(), reader))
            using (var body = Assert.IsAssignableFrom<Panel>(content.CreateTabBody(RebarXDrawingTab.TabId)))
            {
                Choices(body)[1].Checked = true;
                Assert.NotNull(SheetCanvas(body).Scene);
                Assert.Equal(ButtonState.Active, Slot(Export(content)).State);
                Assert.Equal("Sheet 3", Choices(body).Last().Text);
                Choices(body).Last().Checked = true;
                reader.Add(ListTables(1, 1));
                PageAction recognize = content.Content.Page(RebarXContent.PilesPage).OtherActions
                                              .Single(a => a.Id == RebarXContent.RecognizeAgainAction);
                Assert.True(Slot(recognize).Press());
                Assert.True(Choices(body)[1].Checked);
                Assert.NotNull(SheetCanvas(body).Scene);
            }
        }

        /// <summary>The same view follows the chosen type, even when its number changes.</summary>
        [Fact]
        public void ListsFollowTheType()
        {
            Reader reader = FourCuts();
            reader.Add(ListTables(200, 1));
            reader.Add(new[] { Sheet.Read(RebarXTables.PileTypes, Example.Rows()[PileTables.Types][0],
                Sheet.Row("P5", 1200, 75, 18000, null), Sheet.Row("P2", 1200, 75, 18000, 4)) });
            using (var content = Content(new Context(), reader))
            using (var body = Assert.IsAssignableFrom<Panel>(content.CreateTabBody(RebarXDrawingTab.TabId)))
            {
                Choices(body).Single(c => c.Text == "Sheet 3").Checked = true;
                var picker = body.Controls.OfType<ComboBox>().Single();
                picker.SelectedItem = "P5";
                Assert.Equal("Sheet 7", Choices(body).Single(c => c.Checked).Text);
                Assert.NotNull(body.Controls.OfType<DrawingCanvas>().Single(c => c.AccessibleName == "Sheet 7, P5").Scene);
                Choices(body)[2].Checked = true;
                Assert.NotNull(body.Controls.OfType<DrawingCanvas>().Single(c => c.AccessibleName == "Sheet 5, P5").Scene);
                Choices(body).Last().Checked = true;
                picker.SelectedItem = "P1";
                Assert.Equal("Sheet 3", Choices(body).Single(c => c.Checked).Text);
                picker.SelectedItem = "P2";
                Assert.Equal("Elevation sheet", Choices(body).Single(c => c.Checked).Text);
            }
        }

        /// <summary>The sections sheet appears while the selected schedule stays visible.</summary>
        [Fact]
        public void ScheduleFollowsTheType()
        {
            using var content = Content(new Context(), FourCuts());
            using var body = Assert.IsAssignableFrom<Panel>(content.CreateTabBody(RebarXDrawingTab.TabId));
            Choices(body).Last().Checked = true;
            body.Controls.OfType<ComboBox>().Single().SelectedItem = "P5";
            Assert.Equal("Sheet 5", Choices(body).Single(c => c.Checked).Text);
            var canvas = body.Controls.OfType<DrawingCanvas>().Single(c => c.AccessibleName == "Sheet 5, P5");
            Assert.Contains("PILE TYPE P5", Texts(canvas.Scene));

            // The body asked for again shows the first type, P1, on its own schedule.
            using var again = Assert.IsAssignableFrom<Panel>(content.CreateTabBody(RebarXDrawingTab.TabId));
            Assert.Equal(new[] { false, false, true }, Choices(again).Select(c => c.Checked));
            Assert.Single(again.Controls.OfType<DrawingCanvas>(), c => c.AccessibleName == "Sheet 2, P1");
            // Another view chosen leaves the schedule's.
            Choices(again)[1].Checked = true;
            Assert.Equal(new[] { false, true, false }, Choices(again).Select(c => c.Checked));
        }

        /// <summary>The actual case workbooks export all numbered views.</summary>
        [Theory]
        [InlineData(1, false, "12")]
        [InlineData(1, true, "12")]
        [InlineData(11, false, "123")]
        [InlineData(11, true, "123")]
        public async System.Threading.Tasks.Task ScheduleFiles(int number, bool cad, string numbers)
        {
            var reader = Reader.Example();
            reader.Add((await Drawing.SheetTextFitTests.Book(number)).Tables.Values);
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            using var content = Content(context, reader);
            using var body = Assert.IsAssignableFrom<Panel>(content.CreateTabBody(RebarXDrawingTab.TabId));
            Assert.Equal(new[] { "Elevation and sections" }.Concat(numbers.Select(n => "Sheet " + n)), Choices(body).Select(c => c.Text));
            Assert.True(Slot(cad ? Export(content).Alternatives.Single() : Export(content)).Press());
            Assert.Empty(context.Errors);
            string first = Assert.Single(context.Asked).FileName;
            string bars = Path.Combine(_folder, Path.ChangeExtension(first.Replace("Sheet 1", "Bar schedule"), ".pdf"));
            Assert.Equal(!cad, File.Exists(bars));
            if (!cad)
            {
                string page = PdfText(bars);
                Assert.Contains(Squeezed(number == 1 ? "P1-02 01" : "P1-03 01"), page);
                if (number == 1) Assert.Contains(Squeezed("PAGE TOTAL 2800.0"), page);
            }
            foreach (string ext in cad ? new[] { ".dwg", ".dxf" } : new[] { ".pdf" })
            {
                var files = Directory.GetFiles(_folder, "* - Sheet *" + ext).OrderBy(p => p).ToArray();
                Assert.Equal(numbers.Select(n => Path.Combine(_folder, Path.ChangeExtension(first.Replace("Sheet 1", "Sheet " + n), ext))), files);
                foreach (string path in files)
                {
                    string note = "BAR SCHEDULE: SEE SHEET " + numbers.Last() + ".";
                    if (cad) Assert.Contains(note, CadTexts(path));
                    else Assert.Contains(Squeezed(note), PdfText(path));
                }
            }
        }

        /// <summary>Cases 01 and 21, with the same project lists.</summary>
        internal static TableSnapshot[] CaseTables(bool paired, bool lists)
        {
            int length = paired ? 24900 : 9000;
            object[] settings = Example.SettingsRow();
            settings[14] = paired ? 53.125 : 40;
            if (paired)
            {
                settings[1] = 43.75;
                settings[2] = 50;
                settings[3] = 48;
                settings[4] = 80;
            }
            return new[]
            {
                Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", paired ? 1000 : 1200, 100, length, 4, 100)),
                Sheet.Read(RebarXTables.LongitudinalZones, paired
                    ? new[] { Sheet.Row("P1", 1, 20900, 26, 32, 2), Sheet.Row("P1", 2, 4000, 26, 25, 2) }
                    : new[] { Sheet.Row("P1", 1, length, 12, 25) }),
                Sheet.Read(RebarXTables.SpiralZones, paired
                    ? new[] { Sheet.Row("P1", 1, 20900, 16, 150), Sheet.Row("P1", 2, 4000, 12, 150) }
                    : new[] { Sheet.Row("P1", 1, length, 12, 150) }),
                Sheet.Read(RebarXTables.RingZones, Sheet.Row("P1", 1, length, 20, 2000)),
                Sheet.Read(RebarXTables.Piles, Enumerable.Range(0, 4).Select(i =>
                    Sheet.Row("A" + i, "P1", 1000 + 3 * (i % 2), 2000 + 3 * (i / 2), -2, paired ? -27 : -11.1, null, null, "PC1")).ToArray()),
                Sheet.Read(RebarXTables.PileCaps, Sheet.Row("PC1", paired ? 2500 : 1500)),
                References(lists ? 38 : 0),
                Example.Settings(settings.Concat(new object[] { "Bridge", null, null, null,
                    lists ? string.Join("\n", Enumerable.Range(1, 8).Select(i => "Note " + i)) : null }).ToArray()),
            };
        }

        /// <summary>Each numbered view has its own export, with a single warnings page.</summary>
        [Theory]
        [InlineData(true, true, false, "1234")]
        [InlineData(true, true, true, "1234")]
        [InlineData(false, true, false, "123")]
        [InlineData(false, true, true, "123")]
        [InlineData(true, false, false, "123")]
        [InlineData(true, false, true, "123")]
        [InlineData(false, false, true, "12")]
        [InlineData(false, false, false, "12")]
        public void CaseViewsAndFiles(bool paired, bool lists, bool cad, string numbers)
        {
            Reader reader = Reader.Example();
            reader.Add(CaseTables(paired, lists));
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            using (var content = Content(context, reader))
            using (var body = Assert.IsAssignableFrom<Panel>(content.CreateTabBody(RebarXDrawingTab.TabId)))
            {
                Assert.Equal(new[] { "Elevation and sections" }.Concat(numbers.Select(n => "Sheet " + n)), Choices(body).Select(c => c.Text));
                Assert.True(Slot(cad ? Export(content).Alternatives.Single() : Export(content)).Press());
                Assert.Empty(context.Errors);
            }
            if (cad && !paired && !lists)
            {
                var dxf = DxfReader.Read(Path.Combine(_folder, "Bridge - P1 - Sheet 1.dxf"), null);
                Assert.Equal(2.5, Assert.Single(dxf.Entities.OfType<MText>(), t => t.Value == "REINFORCEMENT SHOP DRAWING").Height, 9);
            }
            var extensions = cad ? new[] { ".dwg", ".dxf" } : new[] { ".pdf" };
            var files = numbers.SelectMany(n => extensions.Select(e => "Bridge - P1 - Sheet " + n + e)).Concat(paired || lists ? new[] { "Bridge - Warnings.pdf" } : new string[0]);
            if (!cad) files = files.Append("Bridge - P1 - Bar schedule.pdf").Append("Bridge - P1 - Spiral detail.pdf");
            Assert.Equal(files.OrderBy(f => f), Directory.GetFiles(_folder).Select(Path.GetFileName).OrderBy(f => f));
            if (!paired && !lists) return;      // nothing to warn of
            string text = PdfText(Path.Combine(_folder, "Bridge - Warnings.pdf"));
            Assert.Equal(lists, text.Contains(Squeezed("P1's lists are longer than the space beside its drawings.")));
            // The page names every sheet the export wrote.
            Assert.Contains(Squeezed("Sheets " + string.Join(", ", numbers.Take(numbers.Length - 1)) + " and " + numbers.Last()), text);
            if (lists)
            {
                var read = RebarXRead.Of(RebarXTables.All.ToDictionary(s => s, reader.Read), TextHasher.Instance);
                var type = read.Schedule.Types.Single();
                var fit = RebarXListsSheet.Fit(type, SheetNotes.Lines(type, read.Schedule.Preferences, read.Input.ProjectNotes, RebarXScheduleSheet.NumberOf(type)),
                    SheetNotes.Lines(type, read.Schedule.Preferences, Array.Empty<string>(), RebarXScheduleSheet.NumberOf(type)), read.Input.Revisions,
                    read.Input.References, read.Schedule.KeyPlan(type), SheetFont.Width(SheetFont.Read(out _)));
                Assert.Contains(Squeezed(fit.DocumentsLeft + " of 38 documents don't fit there. The whole list is on Sheet " + fit.Sheets + "."), text);
                if (!cad) Assert.Contains("GA-38", PdfText(Path.Combine(_folder, "Bridge - P1 - Sheet " + numbers.Last() + ".pdf")));
            }
        }

        /// <summary>One type's export warns of every type whose lists need a further sheet, and its sheets count that sheet.</summary>
        [Fact]
        public void OneTypesExport_WarnsOfEveryTypesLists()
        {
            Reader reader = FourCuts();
            reader.Add(ListTables(38, 8));
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            using (var content = Content(context, reader))
            using (var body = Assert.IsAssignableFrom<Panel>(content.CreateTabBody(RebarXDrawingTab.TabId)))
            {
                Assert.True(Slot(Export(content)).Press());
                Assert.Empty(context.Errors);
            }
            Assert.Contains(Squeezed("1 OF 7"), PdfText(Path.Combine(_folder, "Tower A - P1 - Sheet 1.pdf")));
            using (PdfDocument pdf = PdfDocument.Open(File.ReadAllBytes(Path.Combine(_folder, "Tower A - Warnings.pdf"))))
            {
                string text = Squeezed(string.Concat(pdf.GetPages().Select(p => p.Text)));
                Assert.Contains(Squeezed("P1's lists are longer than the space beside its drawings."), text);
                Assert.Contains(Squeezed("P5's lists are longer than the space beside its drawings."), text);
            }
        }

        /// <summary>The keyboard goes through the views in the order they stand in, including the lists view.</summary>
        [Fact]
        public void TheViewsKeyboardOrder_IsTheirOrder()
        {
            Reader reader = FourCuts();
            reader.Add(ListTables(38, 8));
            using (var content = Content(new Context(), reader))
            using (var body = Assert.IsAssignableFrom<Panel>(content.CreateTabBody(RebarXDrawingTab.TabId)))
            {
                foreach (string mark in new[] { "P5", "P1", "P5" })
                {
                    body.Controls.OfType<ComboBox>().Single().SelectedItem = mark;
                    var views = Choices(body);
                    Assert.Equal(mark == "P5" ? "Sheet 7" : "Sheet 3", views.Last().Text);
                    Assert.Equal(views.Select(v => v.Text), views.OrderBy(v => v.TabIndex).Select(v => v.Text));
                    Assert.Equal(views.Count(), views.Select(v => v.TabIndex).Distinct().Count());
                }
            }
        }

        /// <summary>A locked last sheet leaves no partial export.</summary>
        [Fact]
        public void LockedListsSheetLeavesTheSetUnwritten()
        {
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            string locked = Path.Combine(_folder, "Tower A - P1 - Sheet 3.pdf");
            File.WriteAllText(locked, "kept");
            using (var content = Content(context, Lists(38, 8)))
            using (new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Slot(Export(content)).Press();
                Assert.Single(context.Errors);
                // The log gives the type's row, never its name (#2252).
                string line = Assert.Single(context.Warnings, w => w.StartsWith("RebarX could not write the sheets", StringComparison.Ordinal));
                Assert.StartsWith("RebarX could not write the sheets for Pile types, row 1 (", line);
                Assert.Equal(new[] { locked }, Directory.GetFiles(_folder));
            }
            Assert.Equal("kept", File.ReadAllText(locked));
        }

        private static DrawingCanvas SheetCanvas(Panel body) =>
            body.Controls.OfType<DrawingCanvas>().Single(c => c.AccessibleName == "Sheet 1, P1");

        // The example with that many references and lines of project notes.
        private static Reader Lists(int references, int notes)
        {
            Reader reader = Reader.Example();
            reader.Add(ListTables(references, notes));
            return reader;
        }

        private static TableSnapshot References(int count) =>
            Sheet.Read(RebarXTables.References, Enumerable.Range(1, count).Select(i => Sheet.Row("GENERAL ARRANGEMENT", "GA-" + i)).ToArray());

        private static TableSnapshot[] ListTables(int references, int notes) => new[]
        {
            References(references),
            Example.Settings(Example.SettingsRow().Concat(new object[]
            {
                Typed[0], Typed[1], Typed[2], Typed[3], string.Join("\n", Enumerable.Range(1, notes).Select(i => "Note " + i)),
            }).ToArray()),
        };

        // A setting the core replaces prints as the value the bars are made with, not as it was typed (#1839).
        [Fact]
        public void SheetView_PrintsTheSettingsTheScheduleUsed()
        {
            Reader reader = Reader.Example();
            reader.Add(new[] { Example.Settings(Sheet.Row(0, 60, 60, 60, 25)) });
            using (var content = Content(new Context(), reader))
            using (var body = Assert.IsAssignableFrom<Panel>(content.CreateTabBody(RebarXDrawingTab.TabId)))
            {
                Choices(body)[1].Checked = true;
                string words = string.Join(" ", Texts(body.Controls.OfType<DrawingCanvas>().Single(c => c.AccessibleName == "Sheet 1, P1").Scene));
                Assert.Contains("CUT FROM 12000 mm STOCK", words.Replace("\n", " "));
            }
        }

        // Docs' case 13: a Cage length typed 9 for 9,000 (#1839). Its bars are made, and no sheet holds them: the view and the
        // export name the cause, not only that the drawings don't fit.
        [Fact]
        public void SheetView_OfACageShorterThanThePileIsWide_NamesItsCageLength_AndSoDoesTheExport()
        {
            const string why = "P1 has no Sheet 1: its Cage length, 9 mm, is too short to draw. Lengths are in mm.";
            Reader reader = Reader.Example();
            object[] settings = Example.SettingsRow();
            settings[RebarXTables.CoreColumns(PileTables.Settings).ToList().IndexOf(PileTables.Projection)] = 40;
            settings[RebarXTables.CoreColumns(PileTables.Settings).ToList().IndexOf(PileTables.Embedment)] = 75;
            reader.Add(new[]
            {
                Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 9, 24)), Example.Settings(settings),
                Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 9000, 12, 25)),
                Sheet.Read(RebarXTables.SpiralZones, Sheet.Row("P1", 1, 9000, 12, 150)),
                Sheet.Read(RebarXTables.RingZones, Sheet.Row("P1", 1, 9000, 20, 2000)),
            });
            using (var content = Content(new Context(), reader))
            using (var body = Assert.IsAssignableFrom<Panel>(content.CreateTabBody(RebarXDrawingTab.TabId)))
            {
                Choices(body)[1].Checked = true;
                Assert.Equal(why, body.Controls.OfType<DrawingCanvas>().Single(c => c.AccessibleName == "Sheet 1, P1").NoSceneText);
                Assert.Equal((ButtonState.Inactive, why), (Slot(Export(content)).State, Slot(Export(content)).ReasonText));
            }
        }

        /// <summary>
        /// The warnings page lists a type drawn with no sheet right after the types not drawn, with the reason, whether it has
        /// findings (P5's cage, typed in metres) or not (P3, whose drawings don't fit); the message counts both (#1858, #1839).
        /// </summary>
        [Fact]
        public void WarningsPage_ListsATypeWithNoSheet_AfterThoseNotDrawn_WithTheReason()
        {
            Dictionary<string, object[][]> rows = Example.Rows();
            Reader reader = Reader.Example();
            object[] settings = Example.SettingsRow();
            settings[RebarXTables.CoreColumns(PileTables.Settings).ToList().IndexOf(PileTables.Projection)] = 40;
            settings[RebarXTables.CoreColumns(PileTables.Settings).ToList().IndexOf(PileTables.Embedment)] = 75;
            reader.Add(new[]
            {
                Example.Settings(settings),
                Sheet.Read(RebarXTables.PileTypes, rows[PileTables.Types].Concat(new[]
                {
                    Sheet.Row("P4", 1000, 75, null, 1), Sheet.Row("P5", 1200, 75, 9, 1),
                }).ToArray()),
                Sheet.Read(RebarXTables.LongitudinalZones, rows[PileTables.Longitudinal].Concat(new[] { Sheet.Row("P5", 1, 9, 12, 25) }).ToArray()),
                Sheet.Read(RebarXTables.SpiralZones, rows[PileTables.Spiral].Concat(new[] { Sheet.Row("P5", 1, 9, 12, 150) }).ToArray()),
                Sheet.Read(RebarXTables.Piles, rows[PileTables.Piles].Concat(new[] { Sheet.Row("T1", "P5", 1300, 2100, -2.5, -11.6, null, null, "PC1") }).ToArray()),
            });
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            using (RebarXContent content = Content(context, reader))
            {
                Slot(Export(content)).Press();
                Assert.Empty(context.Errors);
                string text = PdfText(Path.Combine(_folder, "Bridge - Warnings.pdf"));
                int p4 = text.IndexOf(Squeezed("Pile type P4"), StringComparison.Ordinal), p5 = text.IndexOf(Squeezed("Pile type P5"), StringComparison.Ordinal);
                Assert.True(p4 >= 0 && p4 < p5, text);
                Assert.Contains(Squeezed("P5 has no Sheet 4: its Cage length, 9 mm, is too short to draw. Lengths are in mm."), text.Substring(p5));
                // The state stands at the right of its head, and the text has it first.
                Assert.EndsWith(Squeezed("No sheet"), text.Substring(0, p5));
                Assert.Contains("(1 pile type not drawn, 1 pile type with no sheet, ", Assert.Single(content.Content.StatusItems, i => i.Text.StartsWith("Saved", StringComparison.Ordinal)).Text);
            }
        }

        [Theory]
        [InlineData(12, 20, "Bar")]
        [InlineData(6, 25, "Count")]
        public void Bars_laid_in_place_of_those_typed_are_counted_marked_on_their_cell_and_on_the_warnings_page(int count, int bar, string column)
        {
            // #2470: 500 mm of fewer or smaller bars, through which the 12 of 25 mm run.
            WorkbookSnapshot book = Example.Workbook(
                Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 18000, 4)),
                Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 6000, 12, 25), Sheet.Row("P1", 2, 500, count, bar),
                                                           Sheet.Row("P1", 3, 11500, 12, 25)));
            RebarXRead read = RebarXRead.Of(RebarXTables.All.ToDictionary(schema => schema, schema => ReadResult.Of(book.Tables[schema.TableId])), TextHasher.Instance);

            ProjectWarnings page = ProjectWarnings.Of(read, PileDrawings.LeftOutOf(read.Schedule));

            Finding laid = Assert.Single(page.Types.Single(t => t.Mark == "P1").Findings, f => f.RuleId == PileRules.BarsContinue);
            Assert.Equal(Severity.Warning, laid.Severity);
            Assert.True(page.Warnings >= 1);
            Assert.True(TableEntities.TryRead(Assert.Single(laid.Subjects), out string table, out _, out string header));
            Assert.Equal((RebarXTables.LongitudinalZones.TableId, column), (table, header));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Export_WithATypeWhoseCageIsNotEntered_WritesTheReadyOne_AndNamesTheOther(bool first)
        {
            // P2 is typed and has no zones yet (#1886): neither an error nor a warning, and still named beside the drawings.
            // Above the ready type or under it, the ready one is exported.
            object[] ready = Sheet.Row("P1", 1200, 75, 18000, null), waits = Sheet.Row("P2", 1200, 75, 18000, 4);
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes, first ? waits : ready, first ? ready : waits);
            WorkbookSnapshot book = Example.Workbook(types);
            RebarXRead read = RebarXRead.Of(RebarXTables.All.ToDictionary(schema => schema, schema => ReadResult.Of(book.Tables[schema.TableId])), TextHasher.Instance);
            ProjectWarnings page = ProjectWarnings.Of(read, PileDrawings.LeftOutOf(read.Schedule));

            Assert.Equal((0, 0), (page.Errors, page.Warnings));
            TypeWarnings p2 = Assert.Single(page.Types, t => t.Mark == "P2");
            Assert.Equal("P2", p2.Mark);
            Finding why = Assert.Single(p2.Findings);
            Assert.Equal((Severity.Info, "P2's cage isn't entered yet, so it has no bars and no sheet."), (why.Severity, why.Title));
            Assert.Equal("Type its zones in Cage.", why.Detail);

            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            var reader = Reader.Example();
            reader.Add(new[] { types });
            using (RebarXContent content = Content(context, reader))
            {
                Slot(Export(content)).Press();
                Assert.Contains("P1", Assert.Single(context.Asked).ToString());
                Assert.Contains(Squeezed("P2 has no elevation sheet: its cage isn't entered yet. Type its zones in Cage first."), PdfText(Path.Combine(_folder, "Bridge - Warnings.pdf")));
                Assert.Contains(content.Content.StatusItems, i => i.Text.EndsWith("Bridge - Warnings.pdf (1 pile type with no sheet).", StringComparison.Ordinal));

                // The tab shows the ready type first. With P2 chosen its outline is drawn, and its export is off, for its own reason.
                using (Control body = content.CreateTabBody(RebarXDrawingTab.TabId))
                {
                    ComboBox picker = body.Controls.OfType<ComboBox>().Single();
                    Assert.Equal(("P1", false), ((string)picker.SelectedItem, SaysNoCage(body)));
                    picker.SelectedItem = "P2";
                    Assert.True(SaysNoCage(body));
                    Assert.NotNull(body.Controls.OfType<DrawingCanvas>().Single(c => c.AccessibleName == RebarXDrawingTab.ElevationCaption("P2")).Scene);
                    Assert.Equal((ButtonState.Inactive, "P2 has no elevation sheet: its cage isn't entered yet. Type its zones in Cage first."),
                                 (Slot(Export(content)).State, Slot(Export(content)).ReasonText));
                    Assert.False(Slot(Export(content)).Press());
                    Assert.Single(context.Asked);
                    picker.SelectedItem = "P1";
                    Assert.Equal((false, ButtonState.Active), (SaysNoCage(body), Slot(Export(content)).State));
                }
            }
        }

        [Fact]
        public void WarningsPage_ListsATypeWithNoSheet_ThatHasNoFinding()
        {
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            using (RebarXContent content = Content(context, ThreeTypes()))
            {
                Slot(Export(content)).Press();
                string text = PdfText(Path.Combine(_folder, "Bridge - Warnings.pdf"));
                Assert.Contains(Squeezed("Pile type P3"), text);
                Assert.Contains(Squeezed("P3 has no Sheet 5: its drawings don't fit on the sheet."), text);
                Assert.Contains("1 pile type with no sheet", Assert.Single(content.Content.StatusItems, i => i.Text.StartsWith("Saved", StringComparison.Ordinal)).Text);
            }
        }

        [Fact]
        public void NoSheetWords_SayOnlyWhatIsKnown()
        {
            PileTypeSchedule type = PileSchedule.Build(PileInput.Read(Example.Workbook()).Project).Types.First();
            InvalidOperationException fit = Assert.Throws<InvalidOperationException>(
                () => RebarXSheet2.Check(new[] { ("a", Bounds.Of(new[] { new Point2(0, 0), new Point2(9999, 9999) })) }, Bounds.Of(new[] { new Point2(0, 0), new Point2(1, 1) })));
            Assert.Equal("P1 has no Sheet 2: its drawings don't fit on the sheet.", RebarXSheets.NoSheetText("P1", "Sheet 2", type, fit));
            // A details' box its drawing passes, which no pile is known to give since #1978.
            Scene details = DetailsScene.Draw(type, new[] { new DetailItem(DetailKind.Spiral, type.SpiralZones[0], 0) }, 10, "v1");
            InvalidOperationException wide = Assert.Throws<InvalidOperationException>(
                () => RebarXSheet2.Holding(new mbi.platform.drawing.Viewport("details-A", details, PaperTransform.AtRatio(new Bounds(0, 0, 10, 10), 10, 1, new Point2(0, 0)))));
            Assert.Equal("P1 has no Sheet 2: the ring and spiral details of a 1,200 mm pile don't fit on the sheet.", RebarXSheets.NoSheetText("P1", "Sheet 2", type, wide));
            // A bar missing from the schedule: no cause the user can be told.
            Assert.Equal("P1 has no Sheet 2: RebarX couldn't draw it.",
                         RebarXSheets.NoSheetText("P1", "Sheet 2", type, new InvalidOperationException("no bar")));
        }

        // The example's tables with P1 made 3100 mm across.
        private static Reader WideP1()
        {
            Dictionary<string, object[][]> rows = Example.Rows();
            Reader reader = Reader.Example();
            object[] p1 = (object[])rows[PileTables.Types][0].Clone();
            p1[1] = 3100;
            rows[PileTables.Types][0] = p1;
            reader.Add(new[] { Sheet.Read(RebarXTables.PileTypes, rows[PileTables.Types]) });
            return reader;
        }

        [Fact]
        public void Export_AfterRecognize_WritesTheNewSectionsSheet()
        {
            // The sections sheet made of the tables read before is not kept past a Recognize, as the elevation sheet is not
            // (Export_AfterRecognize_WritesTheNewTables): the drafter typed after it is in the sections sheet's title block (#1597's
            // tests review, SHOULD-4).
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            Reader reader = FourCuts();
            using (var content = Content(context, reader))
            using (var body = Assert.IsAssignableFrom<Panel>(content.CreateTabBody(RebarXDrawingTab.TabId)))
            {
                body.Controls.OfType<ComboBox>().Single().SelectedItem = "P5";
                Assert.True(Slot(Export(content)).Press());
                string third = Path.Combine(_folder, "Bridge - P5 - Sheet 4.pdf");
                Assert.DoesNotContain(Squeezed("Sami Second"), PdfText(third));

                reader.Add(new[] { Example.Settings(Example.SettingsRow().Concat(new object[] { "Bridge", "Sami Second" }).ToArray()) });
                PageAction recognize = content.Content.Page(RebarXContent.PilesPage).OtherActions
                                              .Single(a => a.Id == RebarXContent.RecognizeAgainAction);
                Assert.True(Slot(recognize).Press());
                Assert.Equal("P5", body.Controls.OfType<ComboBox>().Single().SelectedItem);
                Assert.True(Slot(Export(content)).Press());
                Assert.Contains(Squeezed("Sami Second"), PdfText(third));
            }
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void TheTabsBodyAskedForAgain_ShowsSheet3_WhereTheTypeItShowsHasOne_ElseSheet2(bool p5First)
        {
            // Views made again, for a body the window asks for again, show the sections sheet again where the type the body
            // shows, the first, has one, and else its elevation sheet (#1521 with #1574's kept views; #1597's tests review, SHOULD-8).
            using (var content = Content(new Context(), FourCuts(p5First: p5First)))
            using (var first = Assert.IsAssignableFrom<Panel>(content.CreateTabBody(RebarXDrawingTab.TabId)))
            {
                first.Controls.OfType<ComboBox>().Single().SelectedItem = "P5";
                Choices(first)[2].Checked = true;
                using (var again = Assert.IsAssignableFrom<Panel>(content.CreateTabBody(RebarXDrawingTab.TabId)))
                {
                    string shown = p5First ? "P5" : "P1";
                    Assert.Equal(shown, again.Controls.OfType<ComboBox>().Single().SelectedItem);
                    Assert.Equal(p5First ? new[] { false, false, true, false } : new[] { false, true, false }, Choices(again).Select(c => c.Checked));
                    Assert.Single(again.Controls.OfType<DrawingCanvas>(), c => c.AccessibleName == (p5First ? "Sheet 2, P5" : "Sheet 1, P1"));
                }
            }
        }

        [Fact]
        public void SectionsSheetPath_IsBesideTheChosenFile()
        {
            Assert.Equal(Path.Combine(_folder, "Bridge - P5 - Sheet 3.pdf"),
                         RebarXExport.Sibling(Path.Combine(_folder, "Bridge - P5 - Sheet 2.pdf"), "Sheet 2", "Sheet 3"));
            Assert.Equal(Path.Combine(_folder, "mine - Sheet 3.dwg"), RebarXExport.Sibling(Path.Combine(_folder, "mine.dwg"), "Sheet 2", "Sheet 3"));
        }

        [Fact]
        public void Export_WritesTheChosenType_AndTheSheetViewFollowsIt()
        {
            // Rule 1 with more than one type: the export writes the type the tab shows, not the first.
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            using (var content = new RebarXContent(context, ThreeTypes(), hasher: TextHasher.Instance))
            using (var body = Assert.IsAssignableFrom<Panel>(content.CreateTabBody(RebarXDrawingTab.TabId)))
            {
                ComboBox picker = body.Controls.OfType<ComboBox>().Single();
                Assert.Equal(new[] { "P1", "P2", "P3" }, picker.Items.Cast<string>());
                Choices(body)[1].Checked = true;
                Assert.Single(body.Controls.OfType<DrawingCanvas>(), c => c.AccessibleName == "Sheet 1, P1");

                picker.SelectedIndex = 1;

                // The sheet view shows P2's sheet, as the export writes it.
                DrawingCanvas sheet = body.Controls.OfType<DrawingCanvas>().Single(c => c.AccessibleName == "Sheet 3, P2");
                Assert.Contains(Texts(sheet.Scene), t => t.Contains("PILE TYPE P2"));
                Assert.True(Slot(Export(content)).Press());
                Assert.Equal("Bridge - P2 - Sheet 3.pdf", Assert.Single(context.Asked).FileName);
                string text = PdfText(Path.Combine(_folder, "Bridge - P2 - Sheet 3.pdf"));
                Assert.Contains(Squeezed("PILE TYPE P2"), text);
                // Its key plan is P2's own (#1385, the #1408 gate's SHOULD-1): the caption counts P2's piles, not another type's.
                Assert.Contains(Squeezed("PILE TYPE P2: THIS DRAWING (2 PILES)"), text);
                Assert.DoesNotContain(Squeezed("PILE TYPE P1"), text);

                // P3 is drawn but too wide for its elevation sheet: choosing it redraws the window, so the split shows it cannot act.
                int redraws = context.Redraws;
                picker.SelectedIndex = 2;
                Assert.Equal(redraws + 1, context.Redraws);
                Assert.Equal(ButtonState.Inactive, Slot(Export(content)).State);
                picker.SelectedIndex = 1;
                Assert.Equal(redraws + 2, context.Redraws);
                Assert.Equal(ButtonState.Active, Slot(Export(content)).State);
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Export_WhenDetailsDoNotFit_WarnsOnceForTheAffectedType(bool cad)
        {
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            using (RebarXContent content = Content(context, Overflowing()))
            {
                // Export P1 without previewing P4. The warnings cover the whole project.
                Assert.True(Slot(cad ? Export(content).Alternatives.Single() : Export(content)).Press());
                Assert.Empty(context.Errors);
            }
            Assert.True(File.Exists(Path.Combine(_folder, "Bridge - P1 - Sheet 1." + (cad ? "dwg" : "pdf"))));
            string text = PdfText(Path.Combine(_folder, "Bridge - Warnings.pdf"));
            string warning = Squeezed("Sheet 3 for pile type P4 omits the spiral and ring details because they do not fit beside the other drawings on this sheet. "
                                      + "See the Bar schedule for each bar's A, B and Length. B is the spiral pitch or the ring lap.");
            Assert.Contains(warning, text);
            Assert.Equal(text.IndexOf(warning, StringComparison.Ordinal), text.LastIndexOf(warning, StringComparison.Ordinal));
            Assert.DoesNotContain(Squeezed("Sheet 1 for pile type P1 omits"), text);
            Assert.DoesNotContain(Squeezed("middle column"), text);
        }

        // The sections sheet that leaves out one detail, and the spiral zone another stands for, are on the warnings page too (#1670, #2470).
        [Theory]
        [InlineData(true, "Sheet 4 for pile type P4 omits the details of the H25 rings because they do not fit beside the sections.")]
        [InlineData(false, "Sheet 3 for pile type P4 has no detail of the spiral from 3000 to 9000 mm: the bar and pitch are the same as in the zone beside it, whose section and detail stand for both.")]
        public void Export_OfASheetThatLeavesOutADetail_SaysWhichAndWhy(bool six, string warning)
        {
            object[][] spirals = six ? Enumerable.Range(0, 6).Select(i => new object[] { "P4", i + 1, 3000, 12, i % 2 == 0 ? 1000 : 1100 }).ToArray()
                                     : new[] { new object[] { "P4", 1, 3000, 12, 100 }, new object[] { "P4", 2, 6000, 12, 100 }, new object[] { "P4", 3, 9000, 12, 150 } };
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            using (RebarXContent content = Content(context, Overflowing(six ? 3000 : 1200, spirals, six ? new[] { 16, 20, 25 } : new[] { 20 })))
            {
                Assert.True(Slot(Export(content)).Press());
                Assert.Empty(context.Errors);
            }
            string text = PdfText(Path.Combine(_folder, "Bridge - Warnings.pdf"));
            Assert.Contains(Squeezed(warning), text);
        }

        [Fact]
        public void Sheet2_OfATypeWhoseDetailsDoNotFit_IsDrawnWithoutThem_AndTheTabSaysSoOnce()
        {
            // P4 is RebarXSheet2Tests' Sheet2_DetailsThatOverflowTheColumn_AreLeftOut_... type.
            var context = new Context();
            using (var content = Content(context, Overflowing()))
            using (var body = Assert.IsAssignableFrom<Panel>(content.CreateTabBody(RebarXDrawingTab.TabId)))
            {
                ComboBox picker = body.Controls.OfType<ComboBox>().Single();
                Assert.Equal(new[] { "P1", "P4" }, picker.Items.Cast<string>());
                Choices(body)[1].Checked = true;
                // P1's details fit: its sheet is drawn with them, and nothing is said.
                Assert.Single(body.Controls.OfType<DrawingCanvas>(), c => c.AccessibleName == "Sheet 1, P1");
                Assert.Empty(context.Warnings);

                picker.SelectedIndex = 1;

                // P4's sheet is drawn and can be exported; the log identifies the row without copying the type's name.
                Assert.Single(body.Controls.OfType<DrawingCanvas>(), c => c.AccessibleName == "Sheet 3, P4");
                Assert.Equal(ButtonState.Active, Slot(Export(content)).State);
                Assert.Equal("Sheet 3 for Pile types, row 2 omits details.",
                             Assert.Single(context.Warnings));
            }
        }

        [Fact]
        public void Export_AfterTheUndoNoticeWasClosedByItsX_DoesNotBringItBack()
        {
            // #1318's rule 9: the window's × counts as seen. The "Saved" item makes the pages again, as a Recognize does.
            var store = new RebarXEditingTests.Store();
            int claims = 0;
            using (var owner = new Form { ShowInTaskbar = false })
            using (var window = new ShellWindow(new EditingWindowApi(), owner.Handle, 600, 400))
            using (var view = new WindowView(window, WindowTheme.Contrast(), new EditingFrameApi()))
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(800, 600) })
            {
                var context = new Context { View = view, Answer = name => Path.Combine(_folder, name) };
                using (var content = new RebarXContent(context, store.Counted, hasher: TextHasher.Instance,
                                                       workbook: new WorkbookRef("wb-1", "Bridge.xlsx"), store: store,
                                                       claimUndoNotice: () => claims++ == 0))
                {
                    WindowPage caps() => content.Content.Page(RebarXContent.PileCapsPage);
                    Control page = content.CreatePageBody(RebarXContent.PileCapsPage);
                    form.Controls.Add(page);
                    IntPtr made = form.Handle;
                    TableView table = RebarXEditingTests.Descendants(page).OfType<TableView>().Single();
                    IntPtr own = table.Handle;
                    RebarXEditingTests.Type(table.Controls.OfType<TableEditor>().Single(), 1, RebarXTables.PileCaps.Columns[0].Header, "PC2");
                    Assert.Single(caps().Banners, b => b.Id == "rebarx.undo-notice");
                    Assert.True(caps().Close("rebarx.undo-notice"));

                    Assert.True(Slot(Export(content)).Press());

                    Assert.Contains(content.Content.StatusItems, i => i.Text.StartsWith("Saved", StringComparison.Ordinal));
                    Assert.Empty(caps().Banners);
                    Assert.Equal(1, claims);
                }
            }
        }

        [Fact]
        public void ExportCad_WritesDwgAndDxf_ThatReopen()
        {
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            // A project's name, typed in Settings, names the files before the workbook's does.
            using (RebarXContent content = Content(context, Named()))
            {
                Assert.True(Slot(Export(content).Alternatives.Single()).Press());

                (string title, string fileName, string filter) = Assert.Single(context.Asked);
                Assert.Equal("Export CAD", title);
                Assert.Equal("Tower A - P1 - Sheet 1.dwg", fileName);
                Assert.Contains("*.dwg", filter);

                string dwg = Path.Combine(_folder, fileName);
                string dxf = Path.Combine(_folder, "Tower A - P1 - Sheet 1.dxf");
                Assert.Equal(new[] { dwg, dxf, dwg.Replace("Sheet 1", "Sheet 2"), dxf.Replace("Sheet 1", "Sheet 2") }.OrderBy(p => p), Directory.GetFiles(_folder).OrderBy(p => p));
                CadDocument fromDwg = DwgReader.Read(dwg, null);
                CadDocument fromDxf = DxfReader.Read(dxf, null);
                Assert.Equal(2.5, Assert.Single(fromDxf.Entities.OfType<MText>(), t => t.Value == Typed[4]).Height, 9);
                Assert.NotEmpty(fromDwg.Entities);
                Assert.Equal(fromDwg.Entities.Count(), fromDxf.Entities.Count());
                // The sheet's own words in both: SHEET 1 OF 2, the title block's values from Settings, and the notes.
                foreach (CadDocument document in new[] { fromDwg, fromDxf })
                {
                    string[] texts = document.Entities.OfType<MText>().Select(t => t.Value).ToArray();
                    Assert.Contains("1 OF 2", texts);
                    foreach (string typed in Typed) Assert.Contains(texts, t => t.Contains(typed));
                }

                Assert.Empty(context.Informed);
                Assert.Empty(context.Errors);
                Assert.Contains(content.Content.StatusItems, i => i.Text == "Saved Tower A - P1 - Sheet 1.dwg.");
            }
        }

        // The example, and P2 and P3 as ThreeTypes has them, with what the warnings page tells of (#1839): P1's typed count
        // is not its piles' (a Warning), a pile of P2 names a cap the caps lack (a Warning that names no type), and P4 has no
        // cage length, so an Error leaves it out of the drawings.
        private static Reader Warned()
        {
            Dictionary<string, object[][]> rows = Example.Rows();
            Reader reader = ThreeTypes();
            object[] p1 = (object[])rows[PileTables.Types][0].Clone();
            p1[4] = 7;
            reader.Add(new[]
            {
                Sheet.Read(RebarXTables.PileTypes, new[]
                {
                    p1, Sheet.Row("P2", 1000, 75, 12000, null), Sheet.Row("P3", 3100, 75, 18000, null), Sheet.Row("P4", 1000, 75, null, null),
                }),
                Sheet.Read(RebarXTables.Piles, rows[PileTables.Piles].Concat(new[]
                {
                    Sheet.Row("Q1", "P2", 1100, 2100, -2.5, -14.575, null, null, "PC9"),
                    Sheet.Row("Q2", "P2", 1110, 2100, -2.5, -14.575, null, null, "PC1"),
                    Sheet.Row("R1", "P3", 1200, 2200, -2.5, -20.575, null, null, "PC1"),
                    Sheet.Row("R2", "P3", 1210, 2200, -2.5, -20.575, null, null, "PC1"),
                }).ToArray()),
            });
            return reader;
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Export_WithASmallerHeadDetail_PrintsTheSheetAndNamesTheScalesAndCell(bool cad)
        {
            Reader reader = Reader.Example();
            reader.Add(new[]
            {
                Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 2000, 75, 9000, 1)),
                Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 2500, 24, 32), Sheet.Row("P1", 2, 500, 24, 25),
                    Sheet.Row("P1", 3, 500, 20, 25), Sheet.Row("P1", 4, 2500, 16, 25), Sheet.Row("P1", 5, 3000, 12, 25)),
                Sheet.Read(RebarXTables.SpiralZones, Sheet.Row("P1", 1, 9000, 12, 150)),
                Sheet.Read(RebarXTables.RingZones, Sheet.Row("P1", 1, 9000, 20, 2000)),
                Sheet.Read(RebarXTables.Piles, Sheet.Row("Q1", "P1", 1000, 2000, -2.5, -11.6)),
            });
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            using (RebarXContent content = Content(context, reader))
            {
                Assert.True(Slot(cad ? Export(content).Alternatives.Single() : Export(content)).Press(),
                    string.Join(", ", context.Errors.Select(e => e.Message)));
                Assert.Empty(context.Errors);
            }
            Assert.True(File.Exists(Path.Combine(_folder, "Bridge - P1 - Sheet 1." + (cad ? "dwg" : "pdf"))));
            string text = PdfText(Path.Combine(_folder, "Bridge - Warnings.pdf"));
            Assert.Contains(Squeezed("Pile type P1"), text);
            Assert.Contains(Squeezed("Warning"), text);
            Assert.Contains(Squeezed("head detail at 1:25 and the toe detail at 1:25"), text);
            Assert.Contains(Squeezed("no room at the elevation's 1:22.7"), text);
            Assert.Contains(Squeezed("Pile types · P1 · Diameter"), text);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Export_WithWarnings_SavesThemBesideTheSheets(bool cad)
        {
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            using (RebarXContent content = Content(context, Warned()))
            {
                Assert.True(Slot(cad ? Export(content).Alternatives.Single() : Export(content)).Press());

                Assert.Empty(context.Errors);
                Assert.Single(context.Asked);
                string page = Path.Combine(_folder, "Bridge - Warnings.pdf");
                string[] sheets = cad ? new[] { "Bridge - P1 - Sheet 1.dwg", "Bridge - P1 - Sheet 1.dxf" } : new[] { "Bridge - P1 - Sheet 1.pdf" };
                var files = sheets.Concat(sheets.Select(s => s.Replace("Sheet 1", "Sheet 2"))).Append("Bridge - Warnings.pdf");
                if (!cad) files = files.Append("Bridge - P1 - Bar schedule.pdf").Append("Bridge - P1 - Spiral detail.pdf");
                Assert.Equal(files.OrderBy(n => n), Directory.GetFiles(_folder).Select(Path.GetFileName).OrderBy(n => n));

                string text;
                using (PdfDocument pdf = PdfDocument.Open(File.ReadAllBytes(page)))
                    text = Squeezed(string.Concat(pdf.GetPages().Select(p => p.Text)));
                // The type not drawn first, with why; then each type with its own, whichever was exported.
                int p4 = text.IndexOf(Squeezed("Pile type P4"), StringComparison.Ordinal), p1 = text.IndexOf(Squeezed("Pile type P1"), StringComparison.Ordinal),
                    p2 = text.IndexOf(Squeezed("Pile type P2"), StringComparison.Ordinal);
                Assert.True(p4 >= 0 && p4 < p1 && p1 < p2, text);
                Assert.Contains(Squeezed("Not drawn: needs a valid Diameter, Cover and Cage length"), text);
                Assert.Contains(PileRules.TypedCountDiffers, text.Substring(p1, p2 - p1));
                Assert.Contains(PileRules.UnknownCap, text.Substring(p2));
                // P3's drawings don't fit on a sheet (#1858), so it stands before the types that are drawn; it also has D-02.
                int p3 = text.IndexOf(Squeezed("Pile type P3"), StringComparison.Ordinal);
                Assert.True(p4 < p3 && p3 < p1, text);
                Assert.Contains(PileRules.DetailingLeastSteel, text.Substring(p3, p1 - p3));
                // Where it is, and an Info left to the Issues tab, save that P4 has no zones yet (#1886).
                Assert.Contains(Squeezed("Piles · Q1"), text);
                Assert.DoesNotContain("Info", text.Substring(p3));
                Assert.Contains(Squeezed("Info P4's cage isn't entered yet, so it has no bars and no sheet."), text.Substring(p4, p3 - p4));

                // The message counts what the page numbers, and names the page.
                StatusItem saved = Assert.Single(content.Content.StatusItems, i => i.Text.StartsWith("Saved", StringComparison.Ordinal));
                Match counted = Regex.Match(saved.Text, @"^Saved " + Regex.Escape(sheets[0]) + @" and Bridge - Warnings\.pdf \((.+)\)\.$");
                Assert.True(counted.Success, saved.Text);
                Assert.Equal("1 pile type not drawn, 1 pile type with no sheet, 1 error, 4 warnings", counted.Groups[1].Value);
                Assert.Contains(Squeezed(counted.Groups[1].Value), text);
                Assert.Equal(1, Regex.Matches(text, @"(?<!-\d)\dError").Count);
                Assert.Equal(4, Regex.Matches(text, @"(?<!-\d)\dWarning(?!s)").Count);
                // P4 is named by no pile, though Piles has some (#1915).
                Assert.Contains(Squeezed("P4's number of piles isn't known, so it has no totals."), text.Substring(p4, p3 - p4));

                // Nothing of it on the sheet.
                string sheet = cad ? Squeezed(string.Concat(CadTexts(Path.Combine(_folder, sheets[0])))) : PdfText(Path.Combine(_folder, sheets[0]));
                Assert.DoesNotContain(PileRules.TypedCountDiffers, sheet);
                Assert.DoesNotContain("arning", sheet);
            }
        }

        [Fact]
        public void WarningsPage_PutsATypesErrorsFirst_AndGivesTheDetail_AndACageTooShortToDraw()
        {
            // P4 has no cage length (Errors), and its pile a cap the caps lack (a Warning); P6's cage is 0.03 mm, as metres
            // typed for something else would be; two piles without a mark have words for a coordinate, one finding whose second
            // line names the other row.
            Dictionary<string, object[][]> rows = Example.Rows();
            Reader reader = Reader.Example();
            reader.Add(new[]
            {
                Sheet.Read(RebarXTables.PileTypes, rows[PileTables.Types].Concat(new[]
                {
                    Sheet.Row("P4", 1000, 75, null, null), Sheet.Row("P6", 7812.5, 75, 0.03, 1),
                }).ToArray()),
                Sheet.Read(RebarXTables.LongitudinalZones, rows[PileTables.Longitudinal].Concat(new[] { Sheet.Row("P6", 1, 0.03, 16, 20) }).ToArray()),
                Sheet.Read(RebarXTables.SpiralZones, rows[PileTables.Spiral].Concat(new[] { Sheet.Row("P6", 1, 0.03, 10, 150) }).ToArray()),
                Sheet.Read(RebarXTables.Piles, rows[PileTables.Piles].Concat(new[]
                {
                    Sheet.Row("Q1", "P4", 1100, 2100, -2.5, -14.575, null, null, "PC9"),
                    Sheet.Row(null, "P1", "east", 2100, -2.5, -20.575, null, null, "PC1"), Sheet.Row(null, "P1", "west", 2100, -2.5, -20.575, null, null, "PC1"),
                }).ToArray()),
            });
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            using (RebarXContent content = Content(context, reader))
            {
                Slot(Export(content)).Press();
                Assert.Empty(context.Errors);
            }
            string text = PdfText(Path.Combine(_folder, "Bridge - Warnings.pdf"));
            int p4 = text.IndexOf(Squeezed("Pile type P4"), StringComparison.Ordinal), p6 = text.IndexOf(Squeezed("Pile type P6"), StringComparison.Ordinal);
            Assert.True(p4 >= 0 && p4 < p6, text);
            string ofP4 = text.Substring(p4, p6 - p4);
            Assert.Matches(@"1Error.*(?<!-\d)\dWarning", ofP4);
            Assert.DoesNotMatch(@"(?<!-\d)\dWarning.*(?<!-\d)\dError", ofP4);
            Assert.Contains(PileRules.UnknownCap, ofP4);
            Assert.Contains(Squeezed("too short to draw (0.03 mm)"), text);
            Assert.Contains("Alsoonrow", text);
        }

        [Fact]
        public void Export_OfTypesWhoseMarksHoldALineFeedOrHalfACharacter_StillSavesTheWarningsPage()
        {
            // Alt+Enter in a mark's cell, and half of an emoji, as LEFT gives; neither type has a cage length, so each is on the page.
            Reader reader = Reader.Example();
            reader.Add(new[]
            {
                Sheet.Read(RebarXTables.PileTypes, Example.Rows()[PileTables.Types].Concat(new[]
                {
                    Sheet.Row("P4\nA", 1000, 75, null, null), Sheet.Row("P5" + (char)0xD83D, 1000, 75, null, null),
                }).ToArray()),
            });
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            using (RebarXContent content = Content(context, reader))
            {
                Slot(Export(content)).Press();

                Assert.Empty(context.Errors);
                string text = PdfText(Path.Combine(_folder, "Bridge - Warnings.pdf"));
                Assert.Contains(Squeezed("Pile type P4 A"), text);
                Assert.Contains(Squeezed("Pile type P5"), text);
            }
        }

        [Fact]
        public void Export_IntoAFolderWithALongPath_SavesTheWarningsPageUnderItsShortName()
        {
            // The sheet's own name was shortened in the dialog; the page's, with the project's name, would pass Windows' limit.
            string deep = _folder;
            while (deep.Length < 224) deep = Path.Combine(deep, new string('d', Math.Min(40, 224 - deep.Length)));
            Directory.CreateDirectory(deep);
            var context = new Context { Answer = name => Path.Combine(deep, "s.pdf") };
            using (RebarXContent content = Content(context, Warned()))
            {
                Slot(Export(content)).Press();

                Assert.Empty(context.Errors);
                Assert.Equal(new[] { "s - BBS.pdf", "s - Sheet 2.pdf", "s - SP.pdf", "s.pdf", "Warnings.pdf" }, Directory.GetFiles(deep).Select(Path.GetFileName).OrderBy(n => n, StringComparer.OrdinalIgnoreCase));
            }
        }

        [Fact]
        public void Export_WithNoWarning_SavesNoPage_AndSaysAnEarlierOneIsOld()
        {
            string page = Path.Combine(_folder, "Bridge - Warnings.pdf");
            File.WriteAllText(page, "earlier");
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            var reader = Reader.Example();
            reader.Add(new[] { Sheet.Read(RebarXTables.RingZones, Sheet.Row("P1", 1, 18000, 16, 1195)) });
            using (RebarXContent content = Content(context, reader))
            {
                Assert.True(Slot(Export(content)).Press());

                Assert.Equal("earlier", File.ReadAllText(page));
                Assert.Contains(content.Content.StatusItems,
                                i => i.Text == "Saved Bridge - P1 - Sheet 1.pdf. No warnings now: Bridge - Warnings.pdf is from an earlier export.");
            }
        }

        [Fact]
        public void Export_TheWarningsPageOpenElsewhere_SaysWhichFile_AndWritesNothing()
        {
            string page = Path.Combine(_folder, "Bridge - Warnings.pdf");
            File.WriteAllText(page, "earlier");
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            using (RebarXContent content = Content(context, Warned()))
            {
                using (new FileStream(page, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    Slot(Export(content)).Press();

                    Assert.Contains("Bridge - Warnings.pdf", Assert.Single(context.Errors).Message);
                    Assert.Equal(new[] { page }, Directory.GetFiles(_folder));
                }
                Assert.Equal("earlier", File.ReadAllText(page));
                // Closed, the next export replaces it.
                Slot(Export(content)).Press();
                Assert.Contains(Squeezed("Pile type P4"), PdfText(page));
            }
        }

        [Fact]
        public void Export_ToTheWarningsPagesOwnName_KeepsBoth()
        {
            var context = new Context { Answer = name => Path.Combine(_folder, "Bridge - Warnings.pdf") };
            using (RebarXContent content = Content(context, Warned()))
            {
                Slot(Export(content)).Press();

                Assert.Contains(Squeezed("PILE TYPE P1"), PdfText(Path.Combine(_folder, "Bridge - Warnings.pdf")));
                Assert.Contains(Squeezed("Pile type P4"), PdfText(Path.Combine(_folder, "Bridge - Warnings (2).pdf")));
            }
        }

        [Fact]
        public void WarningsPage_OfManyFindings_RunsOverPages_InsideTheMargins_WithEveryFinding()
        {
            // Sixty piles of P1, each naming its own missing cap, one with a name wider than a line.
            Dictionary<string, object[][]> rows = Example.Rows();
            Reader reader = Reader.Example();
            string wide = "PC" + new string('W', 200);
            reader.Add(new[]
            {
                Sheet.Read(RebarXTables.Piles, rows[PileTables.Piles].Concat(Enumerable.Range(1, 60).Select(i =>
                    Sheet.Row("Z" + i, "P1", 5000 + 10 * i, 2100, -2.5, -20.575, null, null, i == 30 ? wide : "NC" + i))).ToArray()),
            });
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            using (RebarXContent content = Content(context, reader))
            {
                Slot(Export(content)).Press();
                Assert.Empty(context.Errors);
            }
            using (PdfDocument pdf = PdfDocument.Open(File.ReadAllBytes(Path.Combine(_folder, "Bridge - Warnings.pdf"))))
            {
                Assert.InRange(pdf.NumberOfPages, 2, 20);
                string all = "";
                foreach (UglyToad.PdfPig.Content.Page one in pdf.GetPages())
                {
                    Assert.Equal(210 * PointsPerMm, one.Width, 1);
                    Assert.All(one.Letters, l => Assert.InRange(l.GlyphRectangle.Right, 17 * PointsPerMm, 192.5 * PointsPerMm));
                    Assert.All(one.Letters, l => Assert.InRange(l.GlyphRectangle.Bottom, 16 * PointsPerMm, 280 * PointsPerMm));
                    string text = Squeezed(one.Text);
                    Assert.Contains(Squeezed("Page " + one.Number + " of " + pdf.NumberOfPages), text);
                    Assert.Contains(Squeezed(one.Number == 1 ? "Pile type P1" : "Pile type P1, continued"), text);
                    all += text;
                }
                for (int i = 1; i <= 60; i++) Assert.Contains(Squeezed("Piles · Z" + i + "·"), all);
            }
        }

        /// <summary>The A4 schedule carries Settings and the latest revision.</summary>
        [Fact]
        public void ExportPdf_BarScheduleUsesTheTitleAndLastRevision()
        {
            Reader reader = Named();
            reader.Add(new[]
            {
                Sheet.Read(RebarXTables.Revisions,
                    Sheet.Row("A", "2026-01-01", "FOR APPROVAL", "AB", "CD", "EF"),
                    Sheet.Row("B", "2026-02-02", "FOR CONSTRUCTION", "AB", "CD", "EF")),
            });
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            using var content = Content(context, reader);
            Assert.True(Slot(Export(content)).Press());
            string page = PdfText(Path.Combine(_folder, "Tower A - P1 - Bar schedule.pdf"));
            foreach (string value in Typed.Take(3)) Assert.Contains(Squeezed(value), page);
            Assert.Contains(Squeezed("P1-02 01 B"), page);
            Assert.Contains(Squeezed("DATE REVISED: 2026-02-02"), page);
        }

        /// <summary>Turning rounding off changes the schedule's conformity line.</summary>
        [Fact]
        public void ExportPdf_BarScheduleWithoutRounding()
        {
            Reader reader = Reader.Example();
            object[] settings = Example.SettingsRow();
            settings[RebarXTables.CoreColumns(PileTables.Settings).ToList().IndexOf(PileTables.RoundAsCode)] = false;
            reader.Add(new[] { Example.Settings(settings) });
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            using var content = Content(context, reader);
            Assert.True(Slot(Export(content)).Press());
            Assert.Contains(Squeezed("SHAPE CODES AND STEEL NOTATION TO BS 8666:2005."),
                PdfText(Path.Combine(_folder, "Bridge - P1 - Bar schedule.pdf")));
        }

        /// <summary>Two bar sizes share a single monochrome page of symbolic diagrams.</summary>
        [Fact]
        public void ExportPdf_OneSpiralDetailForAllCages()
        {
            var reader = Reader.Example();
            reader.Add(CaseTables(true, false));
            var context = new Context { Answer = name => Path.Combine(_folder, "mine.pdf") };
            using var content = Content(context, reader);
            Assert.True(Slot(Export(content)).Press());
            Assert.Empty(context.Errors);
            string path = Assert.Single(Directory.GetFiles(_folder, "*Spiral detail*.pdf"));
            Assert.Equal("mine - Spiral detail.pdf", Path.GetFileName(path));
            using var pdf = PdfDocument.Open(File.ReadAllBytes(path));
            var page = Assert.Single(pdf.GetPages());
            Assert.Equal(297 * PointsPerMm, page.Width, 1);
            Assert.Equal(210 * PointsPerMm, page.Height, 1);
            var words = page.GetWords().Select(word => word.Text).ToArray();
            Assert.Contains("A", words);
            Assert.Contains("B", words);
            string text = Squeezed(page.Text);
            foreach (string caption in new[]
            {
                "SPIRAL BAR", "Turns per bar", "Centreline diameter", "LAP", "Lap angle", "Vertical rise over lap",
                "ELEVATION", "LAP IN PLAN", "SPLICE IN CONTACT", "DEVELOPED LAP", "HEAD TURNS", "TOE TURNS",
            })
                Assert.Contains(Squeezed(caption), text, StringComparison.Ordinal);
            Assert.DoesNotMatch(@"\d", page.Text);

            // The exported diagrams stay vector paths and use only shades of gray, including their lettering.
            Assert.Empty(page.GetImages());
            Assert.NotEmpty(page.Paths);
            var colours = page.Paths.Where(p => p.IsStroked).Select(p => p.StrokeColor)
                .Concat(page.Paths.Where(p => p.IsFilled).Select(p => p.FillColor))
                .Concat(page.Letters.Select(letter => letter.Color));
            foreach (var colour in colours)
            {
                var (r, g, b) = colour.ToRGBValues();
                Assert.Equal(r, g);
                Assert.Equal(g, b);
            }
        }

        [Fact]
        public void ExportPdf_WithMainBarsAlone_OmitsSpiralDetail()
        {
            var reader = Reader.Example();
            reader.Add(new[] { Sheet.Read(RebarXTables.SpiralZones), Sheet.Read(RebarXTables.RingZones) });
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            using var content = Content(context, reader);
            Assert.True(Slot(Export(content)).Press());
            Assert.Empty(context.Errors);
            Assert.Single(Directory.GetFiles(_folder, "*Bar schedule.pdf"));
            Assert.Empty(Directory.GetFiles(_folder, "*Spiral detail.pdf"));
        }

        /// <summary>A locked companion PDF rolls back the sheets and leaves the earlier file alone.</summary>
        [Theory]
        [InlineData("Bar schedule")]
        [InlineData("Spiral detail")]
        public void ExportPdf_CompanionLocked_NamesItAndWritesNothing(string name)
        {
            string locked = Path.Combine(_folder, "Bridge - P1 - " + name + ".pdf");
            File.WriteAllText(locked, "kept");
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            using var content = Content(context);
            using (new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Slot(Export(content)).Press();
                Assert.Contains(Path.GetFileName(locked), Assert.Single(context.Errors).Message);
                Assert.Equal(new[] { locked }, Directory.GetFiles(_folder));
            }
            Assert.Equal("kept", File.ReadAllText(locked));
        }

        [Fact]
        public void Export_Cancelled_WritesNothing()
        {
            var context = new Context { Answer = name => null };
            using (RebarXContent content = Content(context))
            {
                Slot(Export(content)).Press();
                Slot(Export(content).Alternatives.Single()).Press();

                Assert.Equal(2, context.Asked.Count);
                Assert.Empty(Directory.GetFileSystemEntries(_folder));
                Assert.Empty(context.Errors);
                Assert.DoesNotContain(content.Content.StatusItems, i => i.Text.StartsWith("Saved", StringComparison.Ordinal));
            }
        }

        [Fact]
        public void Export_WriteFails_ShowsTheError_NoFileLeft()
        {
            // A folder that is gone by the time the file is written.
            string gone = Path.Combine(_folder, "gone");
            var context = new Context { Answer = name => Path.Combine(gone, name) };
            using (RebarXContent content = Content(context))
            {
                Slot(Export(content)).Press();
                Slot(Export(content).Alternatives.Single()).Press();

                Assert.Equal(new[] { "Export PDF", "Export CAD" }, context.Errors.Select(e => e.Title));
                Assert.All(context.Errors, e => Assert.Contains("gone", e.Message));
                Assert.Empty(Directory.GetFileSystemEntries(_folder));
                Assert.DoesNotContain(content.Content.StatusItems, i => i.Text.StartsWith("Saved", StringComparison.Ordinal));
            }

            // A file that is locked: the error names the IO's words, and neither the file nor a temporary one is left changed.
            string locked = Path.Combine(_folder, "Bridge - P1 - Sheet 1.pdf");
            File.WriteAllText(locked, "kept");
            var second = new Context { Answer = name => Path.Combine(_folder, name) };
            using (RebarXContent content = Content(second))
            using (new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Slot(Export(content)).Press();

                (string title, string message) = Assert.Single(second.Errors);
                Assert.Equal("Export PDF", title);
                Assert.False(string.IsNullOrWhiteSpace(message));
                Assert.Equal(new[] { locked }, Directory.GetFiles(_folder));
            }
            Assert.Equal("kept", File.ReadAllText(locked));
        }

        [Fact]
        public void DrawingTab_SheetView_ShowsTheSheetScene()
        {
            var context = new Context();
            using (RebarXContent content = Content(context))
            using (var body = Assert.IsAssignableFrom<Panel>(content.CreateTabBody(RebarXDrawingTab.TabId)))
            {
                Control views = body.Controls.Cast<Control>().Single(c => c.AccessibleName == "View");
                RadioButton[] choices = views.Controls.OfType<RadioButton>().ToArray();
                Assert.Equal(new[] { "Elevation and sections", "Sheet 1", "Sheet 2" }, choices.Select(c => c.Text));
                Assert.Equal(new[] { true, false, false }, choices.Select(c => c.Checked));
                Assert.DoesNotContain(body.Controls.OfType<DrawingCanvas>(), c => c.AccessibleName == "Sheet 1, P1");

                choices[1].Checked = true;
                Assert.Equal(new[] { false, true, false }, choices.Select(c => c.Checked));

                DrawingCanvas sheet = body.Controls.OfType<DrawingCanvas>().Single(c => c.AccessibleName == "Sheet 1, P1");
                Scene expected = SheetScene.Of(ExpectedSheet());
                Assert.Equal(expected.Version, sheet.Scene.Version);
                Assert.Equal(expected.Layers.Count, sheet.Scene.Layers.Count);
                // A sheet's world unit is the paper's millimetre: the zoom is capped for paper (#1306 item 2).
                Assert.Equal(DrawingCanvas.MostScaleDipPerMillimetre, sheet.MostScaleDipPerUnit);
                // Back to the other view: the elevation still shows the type. (A control of a body never shown reads Visible
                // false whatever it was set to, so which canvases show is left to the owner's check in Excel.)
                choices[0].Checked = true;
                Assert.Equal(new[] { true, false, false }, choices.Select(c => c.Checked));
                Assert.NotNull(body.Controls.OfType<DrawingCanvas>().Single(c => c.AccessibleName == "Elevation, P1").Scene);
            }
        }

        // The sheet the example's P1 gives: its schedule, the project's title block (blank where Settings has no column for a
        // value, #1323), the model's notes with no project notes (#1450), SHEET 1 OF 2, and the inputs' fingerprint as each
        // scene's version.
        private static PlatformSheet ExpectedSheet()
        {
            WorkbookSnapshot workbook = Example.Workbook();
            PileInput input = PileInput.Read(workbook);
            PileSchedule schedule = PileSchedule.Build(input.Project);
            PileTypeSchedule type = schedule.Types.Single();
            var title = new TitleBlock("", "", "", "", "", "", TitleBlock.DefaultStatus, "", null);
            return RebarXSheet2.Of(type, title, SheetNotes.Lines(type, input.Project.Preferences, input.ProjectNotes, 2), input.Parties, input.Revisions, input.References, schedule.KeyPlan(type), 2,
                                   workbook.Fingerprint);
        }

        private RebarXContent Content(Context context, Reader reader = null) =>
            new RebarXContent(context, reader ?? Reader.Example(), hasher: TextHasher.Instance);

        // What Named types in Settings, each printed on the sheet: the project, who drew, checked and approved, and two notes.
        private static readonly string[] Typed =
        {
            "Tower A", "Dana Drafter", "Chris Checker", "Alex Approver", "Cover to the links is 75 mm.", "Laps are staggered.",
        };

        // The example with Settings' sheet values typed.
        private static Reader Named()
        {
            Reader reader = Reader.Example();
            reader.Add(new[] { Example.Settings(Example.SettingsRow().Concat(new object[]
            {
                Typed[0], Typed[1], Typed[2], Typed[3], Typed[4] + "\n" + Typed[5],
            }).ToArray()) });
            return reader;
        }

        // The example with two more types: P2, 1000 mm across with a 12000 mm cage, which has an elevation sheet; and P3, P1's cage on
        // a 3100 mm pile, which the tab draws and the elevation sheet refuses, as its three sections do not fit the middle column even at
        // 1:25 (SectionsSheetTests' Sheet2_ATypeTooTallEvenAt1To25_IsRefused_NamingTheBoxAndTheScale). Each has two piles of its own.
        private static Reader ThreeTypes()
        {
            Dictionary<string, object[][]> rows = Example.Rows();
            Reader reader = Reader.Example();
            reader.Add(new[]
            {
                Sheet.Read(RebarXTables.PileTypes, rows[PileTables.Types].Concat(new[]
                {
                    Sheet.Row("P2", 1000, 75, 12000, null), Sheet.Row("P3", 3100, 75, 18000, null),
                }).ToArray()),
                Sheet.Read(RebarXTables.LongitudinalZones, rows[PileTables.Longitudinal].Concat(new[]
                {
                    Sheet.Row("P2", 1, 12000, 16, 20), Sheet.Row("P3", 1, 10000, 20, 25), Sheet.Row("P3", 2, 8000, 10, 25),
                }).ToArray()),
                Sheet.Read(RebarXTables.SpiralZones, rows[PileTables.Spiral].Concat(new[]
                {
                    Sheet.Row("P2", 1, 12000, 10, 150), Sheet.Row("P3", 1, 3000, 12, 100), Sheet.Row("P3", 2, 15000, 12, 150),
                }).ToArray()),
                Sheet.Read(RebarXTables.RingZones, rows[PileTables.Rings].Concat(new[]
                {
                    Sheet.Row("P2", 1, 12000, 16, 2500), Sheet.Row("P3", 1, 18000, 20, 2000),
                }).ToArray()),
                Sheet.Read(RebarXTables.Piles, rows[PileTables.Piles].Concat(new[]
                {
                    Sheet.Row("Q1", "P2", 1100, 2100, -2.5, -14.575, null, null, "PC1"),
                    Sheet.Row("Q2", "P2", 1110, 2100, -2.5, -14.575, null, null, "PC1"),
                    Sheet.Row("R1", "P3", 1200, 2200, -2.5, -20.575, null, null, "PC1"),
                    Sheet.Row("R2", "P3", 1210, 2200, -2.5, -20.575, null, null, "PC1"),
                }).ToArray()),
            });
            return reader;
        }

        // The example with P4: a 1200 mm pile, an 18 m cage of 20 T25, and its spiral at 100 for 3 m at the top and the toe and
        // at 150 between, with no cap. Its three sections each show a spiral zone, so the ring's detail would grow the last
        // unit and the middle column would need 611.25 mm of 574 (RebarXSheet2Tests' overflow case).
        private static Reader Overflowing(int diameter = 1200, object[][] spirals = null, int[] ringSizes = null)
        {
            object[][] rings = ringSizes == null
                // Three sizes: one size's ring fits a column of details beside the sections (#1670).
                ? new[] { new object[] { "P4", 1, 3000, 16, 2000 }, new object[] { "P4", 2, 12000, 20, 2000 }, new object[] { "P4", 3, 3000, 25, 2000 } }
                : ringSizes.Select((size, i) => new object[] { "P4", i + 1, 18000 / ringSizes.Length, size, 2000 }).ToArray();
            spirals = spirals ?? new[] { new object[] { "P4", 1, 3000, 12, 100 }, new object[] { "P4", 2, 12000, 12, 150 }, new object[] { "P4", 3, 3000, 12, 100 } };
            Dictionary<string, object[][]> rows = Example.Rows();
            Reader reader = Reader.Example();
            reader.Add(new[]
            {
                Sheet.Read(RebarXTables.PileTypes, rows[PileTables.Types].Concat(new[] { Sheet.Row("P4", diameter, 75, 18000, null) }).ToArray()),
                Sheet.Read(RebarXTables.LongitudinalZones,
                           rows[PileTables.Longitudinal].Concat(new[] { Sheet.Row("P4", 1, 18000, 20, 25) }).ToArray()),
                Sheet.Read(RebarXTables.SpiralZones, rows[PileTables.Spiral].Concat(spirals.Select(row => Sheet.Row(row))).ToArray()),
                Sheet.Read(RebarXTables.RingZones, rows[PileTables.Rings].Concat(rings.Select(row => Sheet.Row(row))).ToArray()),
                Sheet.Read(RebarXTables.Piles, rows[PileTables.Piles].Concat(new[]
                {
                    Sheet.Row("S1", "P4", 1300, 2300, -2.5, -20.575, null, null, null),
                    Sheet.Row("S2", "P4", 1310, 2300, -2.5, -20.575, null, null, null),
                }).ToArray()),
            });
            return reader;
        }

        // The example with P5: P1's pile and main bars, and its spiral at 100 for 3 m at the top and the toe and at 150 between,
        // with no cap. Its four cuts, A to D, put its sections on its sections sheet (#1521). Its diameter is 1200 mm unless a
        // test gives its own; its type comes after the example's, or first where p5First says so.
        private static Reader FourCuts(int diameter = 1200, bool p5First = false)
        {
            Dictionary<string, object[][]> rows = Example.Rows();
            Reader reader = Reader.Example();
            reader.Add(new[]
            {
                Sheet.Read(RebarXTables.PileTypes, p5First
                    ? new[] { Sheet.Row("P5", diameter, 75, 18000, null) }.Concat(rows[PileTables.Types]).ToArray()
                    : rows[PileTables.Types].Concat(new[] { Sheet.Row("P5", diameter, 75, 18000, null) }).ToArray()),
                Sheet.Read(RebarXTables.LongitudinalZones, rows[PileTables.Longitudinal].Concat(new[]
                {
                    Sheet.Row("P5", 1, 10000, 20, 25), Sheet.Row("P5", 2, 8000, 10, 25),
                }).ToArray()),
                Sheet.Read(RebarXTables.SpiralZones, rows[PileTables.Spiral].Concat(RebarXSheetsTests.P5Spiral(diameter)).ToArray()),
                Sheet.Read(RebarXTables.RingZones, rows[PileTables.Rings].Concat(new[] { Sheet.Row("P5", 1, 18000, 20, 2000) }).ToArray()),
                Sheet.Read(RebarXTables.Piles, rows[PileTables.Piles].Concat(new[]
                {
                    Sheet.Row("T1", "P5", 1400, 2400, -2.5, -20.575, null, null, null),
                    Sheet.Row("T2", "P5", 1410, 2400, -2.5, -20.575, null, null, null),
                }).ToArray()),
            });
            return reader;
        }

        // The words of a PDF's one page, and the words looked for in them, with no white space: the PDF places each word, and
        // its spaces are not kept as characters.
        private static string PdfText(string path)
        {
            using (PdfDocument pdf = PdfDocument.Open(File.ReadAllBytes(path))) return Squeezed(pdf.GetPage(1).Text);
        }

        private static string Squeezed(string text) => new string(text.Where(c => !char.IsWhiteSpace(c)).ToArray());

        // Every label's text in a sheet's scenes.
        private static IEnumerable<string> Texts(Scene scene) =>
            scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Select(l => l.Text);

        // The view choices of a body, in their order: the drawings followed by the numbered sheets.
        private static RadioButton[] Choices(Control body)
            => body.Controls.Cast<Control>().Single(c => c.AccessibleName == "View").Controls.OfType<RadioButton>().ToArray();

        // The words of a DWG or DXF the export wrote: its multiline texts.
        private static string[] CadTexts(string path)
            => (path.EndsWith(".dwg", StringComparison.Ordinal) ? DwgReader.Read(path, null) : DxfReader.Read(path, null))
               .Entities.OfType<MText>().Select(t => t.Value).ToArray();

        private static PageAction Export(RebarXContent content) => content.Content.Page(RebarXContent.PilesPage).Export;

        private static ButtonSlot Slot(PageAction action) => new ButtonSlot(ButtonScope.Fixed, action.Id, null, action.Action);

        /// <summary>
        /// The window's side: canvases it makes without showing them, a workbook named Bridge.xlsx, and dialogs that never
        /// open: the save dialog answers with <see cref="Answer"/> of the name it was given, and the others are kept.
        /// </summary>
        private sealed class Context : IShellContext, IModuleLog, IDialogs, IWorkbookInfo
        {
            public Func<string, string> Answer { get; set; } = name => null;
            public List<(string Title, string FileName, string Filter)> Asked { get; } = new List<(string, string, string)>();
            public List<(string Title, string Message)> Errors { get; } = new List<(string, string)>();
            public List<string> Informed { get; } = new List<string>();
            public int Redraws { get; private set; }
            // The window's view, which makes the pages' tables; none where a test opens no page.
            public WindowView View { get; set; }

            public IWorkbookInfo Workbook => this;
            public string DisplayName => "Bridge.xlsx";
            public IShellDispatcher Dispatcher => null;
            public IDialogs Dialogs => this;
            public IModuleLog Log => this;
            public void Redraw() => Redraws++;
            public TableView CreateTable(TableSchema schema) =>
                View != null ? View.CreateTable(schema) : throw new InvalidOperationException("No window.");
            public DrawingCanvas CreateCanvas(string caption) => new DrawingCanvas { AccessibleName = caption };
            public ChoiceRow CreateChoiceRow(string label) =>
                View != null ? View.CreateChoiceRow(label) : throw new InvalidOperationException("No window.");

            public void Info(string message) { }
            public void Warning(string message) => Warnings.Add(message);
            public List<string> Warnings { get; } = new List<string>();
            public void Error(string message, Exception exception) { }

            public void Inform(string title, string message) => Informed.Add(message);
            public void Warn(string title, string message) { }
            void IDialogs.Error(string title, string message) => Errors.Add((title, message));
            public bool Confirm(string title, string message, string confirmLabel) => false;
            public void Success(string title, string message) { }
            public bool Confirm(string title, string message, string confirmLabel, ButtonEmphasis emphasis) => false;

            public string SaveFile(string title, string fileName, string filter)
            {
                Asked.Add((title, fileName, filter));
                return Answer(fileName);
            }
        }

        /// <summary>The example's seven tables by id; a table added replaces the one of its id.</summary>
        private sealed class Reader : ITableReader
        {
            private readonly Dictionary<string, TableSnapshot> _tables = new Dictionary<string, TableSnapshot>(StringComparer.Ordinal);

            public static Reader Example()
            {
                var reader = new Reader();
                reader.Add(RebarXTables.All.Select(t => RebarX.UI.Tests.Example.Table(t.TableId)));
                return reader;
            }

            public void Add(IEnumerable<TableSnapshot> tables)
            {
                foreach (TableSnapshot table in tables) _tables[table.TableId] = table;
            }

            public ReadResult Read(TableSchema schema)
            {
                TableSnapshot found;
                return _tables.TryGetValue(schema.TableId, out found) ? ReadResult.Of(found) : ReadResult.Fail(WriteOutcome.Missing, null);
            }
        }
    }
}

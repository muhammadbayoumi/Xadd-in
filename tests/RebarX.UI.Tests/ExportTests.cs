using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using ACadSharp;
using ACadSharp.IO;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using mbi.window.core;
using UglyToad.PdfPig;
using Xunit;
using ButtonState = mbi.window.core.ButtonState;
using PlatformSheet = mbi.platform.drawing.Sheet;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// RebarX's export of sheet 2 (#1315, #1106 T6d): the split «Export PDF ▾ Export CAD (DWG + DXF)» on the pages that open
    /// with the Drawing tab, the files it writes where the save dialog says, and the Drawing tab's Sheet view. No window is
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
                    Assert.Null(export.Action.ConfirmText);
                    Assert.Null(cad.Action.ConfirmText);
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
            using (RebarXContent content = Content(context))
            {
                Assert.True(Slot(Export(content)).Press());

                // The default name: the workbook's, as the project has none, then the type and the sheet.
                (string title, string fileName, string filter) = Assert.Single(context.Asked);
                Assert.Equal("Export PDF", title);
                Assert.Equal("Bridge - P1 - Sheet 2.pdf", fileName);
                Assert.Contains("*.pdf", filter);

                string path = Path.Combine(_folder, fileName);
                Assert.Equal(new[] { path }, Directory.GetFiles(_folder));
                using (PdfDocument pdf = PdfDocument.Open(File.ReadAllBytes(path)))
                {
                    Assert.Equal(1, pdf.NumberOfPages);
                    // A1 landscape, 841 × 594 mm.
                    Assert.Equal(841 * PointsPerMm, pdf.GetPage(1).Width, 1);
                    Assert.Equal(594 * PointsPerMm, pdf.GetPage(1).Height, 1);
                    Assert.Contains("SHEET", pdf.GetPage(1).Text);
                }

                // No dialog says so: the status line does, for a few seconds.
                Assert.Empty(context.Informed);
                Assert.Empty(context.Errors);
                Assert.Contains(content.Content.StatusItems, i => i.Text == "Saved Bridge - P1 - Sheet 2.pdf.");
            }
        }

        [Fact]
        public void ExportCad_WritesDwgAndDxf_ThatReopen()
        {
            var context = new Context { Answer = name => Path.Combine(_folder, name) };
            // A project's name, typed in Settings, names the files before the workbook's does.
            var reader = Reader.Example();
            reader.Add(new[] { Example.Settings(Example.SettingsRow().Concat(new object[] { "Tower A" }).ToArray()) });
            using (var content = new RebarXContent(context, reader, hasher: TextHasher.Instance))
            {
                Assert.True(Slot(Export(content).Alternatives.Single()).Press());

                (string title, string fileName, string filter) = Assert.Single(context.Asked);
                Assert.Equal("Export CAD", title);
                Assert.Equal("Tower A - P1 - Sheet 2.dwg", fileName);
                Assert.Contains("*.dwg", filter);

                string dwg = Path.Combine(_folder, fileName);
                string dxf = Path.Combine(_folder, "Tower A - P1 - Sheet 2.dxf");
                Assert.Equal(new[] { dwg, dxf }.OrderBy(p => p), Directory.GetFiles(_folder).OrderBy(p => p));
                CadDocument fromDwg = DwgReader.Read(dwg, null);
                CadDocument fromDxf = DxfReader.Read(dxf, null);
                Assert.NotEmpty(fromDwg.Entities);
                Assert.Equal(fromDwg.Entities.Count(), fromDxf.Entities.Count());

                Assert.Empty(context.Informed);
                Assert.Empty(context.Errors);
                Assert.Contains(content.Content.StatusItems, i => i.Text == "Saved Tower A - P1 - Sheet 2.dwg.");
            }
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
            string locked = Path.Combine(_folder, "Bridge - P1 - Sheet 2.pdf");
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
                Assert.Equal(new[] { "Elevation and sections", "Sheet 2" }, choices.Select(c => c.Text));
                Assert.Equal(new[] { true, false }, choices.Select(c => c.Checked));
                Assert.Empty(body.Controls.OfType<DrawingCanvas>().Where(c => c.AccessibleName == "Sheet 2, P1"));

                choices[1].Checked = true;
                Assert.Equal(new[] { false, true }, choices.Select(c => c.Checked));

                DrawingCanvas sheet = body.Controls.OfType<DrawingCanvas>().Single(c => c.AccessibleName == "Sheet 2, P1");
                Scene expected = SheetScene.Of(ExpectedSheet());
                Assert.Equal(expected.Version, sheet.Scene.Version);
                Assert.Equal(expected.Layers.Count, sheet.Scene.Layers.Count);
                // A sheet's world unit is the paper's millimetre: the zoom is capped for paper (#1306 item 2).
                Assert.Equal(DrawingCanvas.MostScaleDipPerMillimetre, sheet.MostScaleDipPerUnit);
                // Back to the other view: the elevation still shows the type. (A control of a body never shown reads Visible
                // false whatever it was set to, so which canvases show is left to the owner's check in Excel.)
                choices[0].Checked = true;
                Assert.Equal(new[] { true, false }, choices.Select(c => c.Checked));
                Assert.NotNull(body.Controls.OfType<DrawingCanvas>().Single(c => c.AccessibleName == "Elevation, P1").Scene);
            }
        }

        // The sheet the example's P1 gives: its schedule, the project's title block (blank where Settings has no column for a
        // value, #1323), no notes, SHEET 2 OF 3, and the inputs' fingerprint as each scene's version.
        private static PlatformSheet ExpectedSheet()
        {
            WorkbookSnapshot workbook = Example.Workbook();
            PileInput input = PileInput.Read(workbook);
            PileTypeSchedule type = PileSchedule.Build(input.Project).Types.Single();
            var title = new TitleBlock("", "", "", "", "", "", TitleBlock.DefaultStatus, "", null);
            return RebarXSheet2.Of(type, title, input.ProjectNotes, 3, workbook.Fingerprint);
        }

        private RebarXContent Content(Context context) => new RebarXContent(context, Reader.Example(), hasher: TextHasher.Instance);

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

            public IWorkbookInfo Workbook => this;
            public string DisplayName => "Bridge.xlsx";
            public IShellDispatcher Dispatcher => null;
            public IDialogs Dialogs => this;
            public IModuleLog Log => this;
            public void Redraw() { }
            public TableView CreateTable(TableSchema schema) => throw new InvalidOperationException("No window.");
            public DrawingCanvas CreateCanvas(string caption) => new DrawingCanvas { AccessibleName = caption };

            public void Info(string message) { }
            public void Warning(string message) { }
            public void Error(string message, Exception exception) { }

            public void Inform(string title, string message) => Informed.Add(message);
            public void Warn(string title, string message) { }
            void IDialogs.Error(string title, string message) => Errors.Add((title, message));
            public bool Confirm(string title, string message, string confirmLabel) => false;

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

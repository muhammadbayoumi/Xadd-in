using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using mbi.cad;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using mbi.window.core;
// The control's Label: the drawing namespace has a scene's Label too.
using Label = System.Windows.Forms.Label;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// The body of RebarX's Drawing tab in the side pane (T6b of study #1167; #310 -7881637742 step 3): a list of the drawn
    /// pile types' marks, and under it the chosen type's elevation and a section at each of its cuts, one canvas each, from
    /// <see cref="PileDrawings"/> of the tables read. When nothing can be drawn, the body says so in the canvas's own words
    /// (<see cref="DrawingCanvas.EmptyText"/>). <see cref="RebarXContent"/> makes the body when the window asks for the tab's,
    /// and fills it again at each Recognize. The window owns the body and disposes it; the content disposes the controls it
    /// replaces in it. UI thread.
    /// <para>
    /// The tab also holds sheet 2 of the chosen type (#1315, #1106 T6d): its view picker shows the sheet in place of the
    /// elevation and sections, and <see cref="Export"/>, the split the pages that open with the tab give, writes it as a PDF,
    /// or as a DWG with a DXF beside it, where the save dialog says.
    /// </para>
    /// </summary>
    internal sealed class RebarXDrawingTab : IDisposable
    {
        internal const string TabId = "rebarx.drawing";
        internal const string TabTitle = "Drawing";

        /// <summary>The accessible name of the list of the drawn types' marks.</summary>
        internal const string PickerName = "Pile type";

        // The canvases' heights, in device-independent pixels: the elevation is the tallest, as a pile is long and narrow; the
        // body scrolls when they do not fit. The session's own values (no design gives them).
        private const int ElevationHeightDip = 480;
        private const int SectionHeightDip = 240;
        // The sheet's canvas: as high as the elevation's, so the A1 shows whole across the pane. The session's own value.
        private const int SheetHeightDip = 480;

        /// <summary>The accessible name of the group of the tab's two views.</summary>
        internal const string ViewPickerName = "View";
        internal const string DrawingsView = "Elevation and sections";
        internal const string SheetView = "Sheet 2";

        // The export split (#1191's core API): Export PDF, with Export CAD (DWG + DXF) in its menu.
        internal const string ExportPdfAction = "rebarx.export-pdf";
        internal const string ExportPdfText = "Export PDF";
        internal const string ExportCadAction = "rebarx.export-cad";
        internal const string ExportCadText = "Export CAD (DWG + DXF)";
        // The titles of the save dialog and of an error: the export's words without the formats' list.
        internal const string ExportPdfTitle = "Export PDF";
        internal const string ExportCadTitle = "Export CAD";
        private const string PdfFilter = "PDF files (*.pdf)|*.pdf";
        private const string CadFilter = "DWG files (*.dwg)|*.dwg";

        /// <summary>The status item that says a file was saved, shown for <see cref="SavedShownMs"/>.</summary>
        internal const string SavedItemId = "rebarx.saved";
        private const int SavedShownMs = 4000;

        // SHEET 2 OF n: the builder's rule (docs/rebarx/pages/2026-12-20-t6-sheet-placement/build.py:309-310) gives 2 sheets
        // when the bar schedule fits sheet 2's right column, else 3. Sheet 2 holds no bar schedule in this build, so 3; when
        // the schedule joins sheet 2, n follows the rule's fits (#1315, the task owner's answer 4).
        private const int SheetsOfAType = 3;

        // The font the PDF is written in: Segoe UI from the Windows fonts folder (#1106's own writer and a Segoe subset).
        private const string FontFile = "segoeui.ttf";
        private const string FontName = "Segoe UI";

        private readonly IShellContext _context;
        private readonly IContentHasher _hasher;
        // The body the window asked for last, or null before it asked.
        private PlaceKeepingPanel _body;
        private ComboBox _picker;
        private DrawingCanvas _elevation;
        private readonly List<DrawingCanvas> _sections = new List<DrawingCanvas>();
        private PileDrawings _drawings;
        // The mark of the type the canvases show.
        private string _shownMark;
        // The canvases whose paint failed (DrawingCanvas.DrawFailed), made again before they show another type.
        private readonly HashSet<DrawingCanvas> _failed = new HashSet<DrawingCanvas>();
        // The tab's two views, a choice of two under the list of types (the session's own form: a ComboBox for two items
        // hides one of them), and the sheet's canvas, made the first time the sheet is shown.
        private RadioButton _drawingsChoice;
        private RadioButton _sheetChoice;
        private DrawingCanvas _sheetCanvas;

        // The tables read now, the content's; and what the content does when the status line changes.
        private readonly Func<IReadOnlyDictionary<TableSchema, ReadResult>> _reads;
        private readonly Action _statusChanged;
        // The project read from the reads last asked of, and the sheet of the mark last asked of: the split asks whether it
        // can act each time the window redraws.
        private IReadOnlyDictionary<TableSchema, ReadResult> _projectReads;
        private SheetProject _project;
        private string _sheetMark;
        private Sheet _sheet;
        // The timer that takes "Saved …" from the status line again.
        private Timer _savedTimer;

        /// <summary>
        /// Makes the tab's maker. <paramref name="context"/> makes the canvases; <paramref name="hasher"/> builds the snapshot
        /// the drawings are read from, as Calculate's, and where the host gives none nothing is drawn. <paramref name="reads"/>
        /// gives the tables read now, which the export writes the sheet of; <paramref name="statusChanged"/> is called when
        /// <see cref="Saved"/> changes. Either may be null, and the export then has no sheet, or the line no signal.
        /// </summary>
        internal RebarXDrawingTab(IShellContext context, IContentHasher hasher,
                                  Func<IReadOnlyDictionary<TableSchema, ReadResult>> reads = null, Action statusChanged = null)
        {
            _context = context;
            _hasher = hasher;
            _reads = reads;
            _statusChanged = statusChanged;
            // No confirm: the save dialog is the question. Each acts only while the chosen type has a sheet.
            Export = new PageAction(ExportPdfAction, ExportPdfText, null, new ButtonAction(() => Run(false), HasSheet), new[]
            {
                new PageAction(ExportCadAction, ExportCadText, null, new ButtonAction(() => Run(true), HasSheet)),
            });
        }

        /// <summary>
        /// The export split, «Export PDF ▾ Export CAD (DWG + DXF)», built once: the pages that open with the tab give it as
        /// their export (A2.3).
        /// </summary>
        internal PageAction Export { get; }

        /// <summary>The status line's item that says which file was saved last, for a few seconds after; null otherwise.</summary>
        internal StatusItem Saved { get; private set; }

        /// <summary>Stops the timer of <see cref="Saved"/>.</summary>
        public void Dispose()
        {
            _savedTimer?.Dispose();
            _savedTimer = null;
        }

        /// <summary>The tab's body, filled from <paramref name="reads"/>; the window owns it.</summary>
        internal Control CreateBody(IReadOnlyDictionary<TableSchema, ReadResult> reads)
        {
            if (_context == null) throw new InvalidOperationException("RebarX makes its drawings only in a window.");
            // A pane that keeps its place when a canvas it partly shows is clicked (#1288).
            var body = new PlaceKeepingPanel { Dock = DockStyle.Fill };
            _body = body;
            Fill(reads, null);
            return body;
        }

        /// <summary>
        /// Fills the body again from <paramref name="reads"/>, if it was made and the window still holds it, keeping the
        /// chosen mark when it is still drawn, and else the first.
        /// </summary>
        internal void Refill(IReadOnlyDictionary<TableSchema, ReadResult> reads)
        {
            if (_body == null) return;
            if (_body.IsDisposed)
            {
                _body = null;
                return;
            }
            Fill(reads, _picker?.SelectedItem as string);
        }

        /// <summary>
        /// The tab's one path from the tables read to the drawings: the found tables as one snapshot, read as Calculate reads
        /// them (<see cref="PileInput.Read"/>), the core's schedule of its project, and <see cref="PileDrawings.Draw"/> of it.
        /// Null when a table was refused (<see cref="RebarXCalculate.Usable"/>, the rule Calculate runs by), or when there is
        /// no hasher to build the snapshot with. Each scene's version is the snapshot's fingerprint, the inputs' fingerprint
        /// that <see cref="mbi.platform.drawing.Scene.Version"/> and <see cref="PileDrawings.Draw"/> define it as (#1196's
        /// correction from #1248's gate).
        /// </summary>
        internal static PileDrawings Drawings(IReadOnlyDictionary<TableSchema, ReadResult> reads, IContentHasher hasher)
        {
            if (reads == null || hasher == null) return null;
            if (!RebarXCalculate.Usable(reads)) return null;
            WorkbookSnapshot snapshot = RebarXCalculate.SnapshotOf(reads, 0, hasher);
            PileSchedule schedule = PileSchedule.Build(PileInput.Read(snapshot).Project);
            return PileDrawings.Draw(schedule, snapshot.Fingerprint);
        }

        // Replaces what the body holds with the drawings of the reads: the list, what is left out, and the chosen type's
        // canvases; or the one label that says nothing can be drawn.
        private void Fill(IReadOnlyDictionary<TableSchema, ReadResult> reads, string keepMark)
        {
            foreach (Control old in _body.Controls.Cast<Control>().ToArray()) old.Dispose();
            bool keepSheet = _sheetChoice != null && _sheetChoice.Checked;
            _picker = null;
            _drawingsChoice = null;
            _sheetChoice = null;
            _sheetCanvas = null;
            _elevation = null;
            _sections.Clear();
            _failed.Clear();
            _drawings = null;

            PileDrawings drawings;
            try
            {
                drawings = Drawings(reads, _hasher);
            }
            catch (Exception ex)
            {
                // The type alone: a message may hold a cell's text or a path.
                _context.Log?.Warning("RebarX could not draw the pile types (" + ex.GetType().Name + ").");
                drawings = null;
            }
            if (drawings == null || drawings.Types.Count == 0)
            {
                _body.Controls.Add(new Label { Text = DrawingCanvas.EmptyText, Dock = DockStyle.Fill, TextAlign = System.Drawing.ContentAlignment.MiddleCenter });
                return;
            }
            _drawings = drawings;

            // Each control is docked to the top and put in front of the others, so it lies under those added before it.
            _picker = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top, AccessibleName = PickerName };
            foreach (PileTypeDrawing type in drawings.Types) _picker.Items.Add(type.Mark);
            Stack(_picker);
            if (drawings.LeftOut.Count > 0)
            {
                Stack(new Label
                {
                    Text = string.Join(Environment.NewLine, drawings.LeftOut.Select(t => "Not drawn: " + t.Mark + " (" + t.Reason + ")")),
                    Dock = DockStyle.Top, AutoSize = true,
                });
            }

            Stack(Views(keepSheet));

            int index = keepMark == null ? -1 : _picker.Items.IndexOf(keepMark);
            PileTypeDrawing chosen = drawings.Types[Math.Max(0, index)];
            _elevation = Canvas(ElevationCaption(chosen.Mark), ElevationHeightDip);
            Show(chosen);
            _picker.SelectedIndex = Math.Max(0, index);
            _picker.SelectedIndexChanged += (sender, e) => Choose();
        }

        // The choice of the two views, the sheet's chosen when it was before a Recognize.
        private Control Views(bool sheet)
        {
            var views = new FlowLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false,
                AccessibleName = ViewPickerName, AccessibleRole = AccessibleRole.Grouping,
            };
            _drawingsChoice = new RadioButton { Text = DrawingsView, AutoSize = true, Checked = !sheet };
            _sheetChoice = new RadioButton { Text = SheetView, AutoSize = true, Checked = sheet };
            views.Controls.Add(_drawingsChoice);
            views.Controls.Add(_sheetChoice);
            _drawingsChoice.CheckedChanged += (sender, e) => Picked(_drawingsChoice, _sheetChoice);
            _sheetChoice.CheckedChanged += (sender, e) => Picked(_sheetChoice, _drawingsChoice);
            return views;
        }

        // One view checked: the other is unchecked, as a group of two does, and the view shown.
        private void Picked(RadioButton picked, RadioButton other)
        {
            if (!picked.Checked) return;
            other.Checked = false;
            ShowView();
        }

        // The type chosen in the list, drawn. When the export can act on one type and not on the other, the window redraws,
        // so the split follows the type: it acts only on a type with a sheet.
        private void Choose()
        {
            if (_drawings == null || _picker == null || _picker.SelectedIndex < 0) return;
            bool hadSheet = SheetOf(_shownMark) != null;
            Show(_drawings.Types[_picker.SelectedIndex]);
            if (HasSheet() != hadSheet) _context?.Redraw();
        }

        // The view chosen: the elevation and the sections, or in their place the chosen type's sheet 2 on its own canvas,
        // capped for paper (a sheet's world unit is the millimetre, #1167 -7902199164; #1306 item 2). A type with no sheet
        // shows the canvas's empty words.
        private void ShowView()
        {
            if (_sheetChoice == null || _elevation == null) return;
            bool sheet = _sheetChoice.Checked;
            _elevation.Visible = !sheet;
            foreach (DrawingCanvas section in _sections) section.Visible = !sheet;
            if (!sheet)
            {
                if (_sheetCanvas != null) _sheetCanvas.Visible = false;
                return;
            }
            if (_sheetCanvas == null) _sheetCanvas = Canvas(SheetCaption(_shownMark), SheetHeightDip);
            else if (_failed.Contains(_sheetCanvas)) _sheetCanvas = Remade(_sheetCanvas, SheetHeightDip);
            _sheetCanvas.MostScaleDipPerUnit = DrawingCanvas.MostScaleDipPerMillimetre;
            _sheetCanvas.AccessibleName = SheetCaption(_shownMark);
            _sheetCanvas.Visible = true;
            Sheet shown = SheetOf(_shownMark);
            Scene scene = null;
            try
            {
                if (shown != null) scene = SheetScene.Of(shown);
            }
            catch (InvalidOperationException ex)
            {
                _context?.Log?.Warning("RebarX could not show sheet 2 of pile type " + _shownMark + " (" + ex.GetType().Name + ").");
            }
            _sheetCanvas.Scene = scene;
        }

        // Sets the canvases' scenes and names to the type's, making the section canvases again when their count differs. A
        // canvas whose paint failed is made again first: the canvas keeps a failure by the scene's version, which every type
        // of one read shares, so a reused one would show the failure for the next type without trying it.
        private void Show(PileTypeDrawing type)
        {
            _shownMark = type.Mark;
            if (_failed.Contains(_elevation)) _elevation = Remade(_elevation, ElevationHeightDip);
            for (int i = 0; i < _sections.Count; i++)
                if (_failed.Contains(_sections[i])) _sections[i] = Remade(_sections[i], SectionHeightDip);
            _elevation.AccessibleName = ElevationCaption(type.Mark);
            _elevation.Scene = type.Elevation;
            if (_sections.Count != type.Sections.Count)
            {
                foreach (DrawingCanvas old in _sections) old.Dispose();
                _sections.Clear();
                foreach (PileSectionDrawing section in type.Sections)
                    _sections.Add(Canvas(SectionCaption(section, type.Mark), SectionHeightDip));
            }
            for (int i = 0; i < type.Sections.Count; i++)
            {
                _sections[i].AccessibleName = SectionCaption(type.Sections[i], type.Mark);
                _sections[i].Scene = type.Sections[i].Scene;
            }
            ShowView();
        }

        // A canvas under those in the body, as high as the height given at the canvas's DPI, then at each DPI the window gives
        // it: the canvas redraws at a new DPI (DrawingCanvas.ApplyDpi), and its height follows then.
        private DrawingCanvas Canvas(string caption, int heightDip)
        {
            DrawingCanvas canvas = Made(caption, heightDip);
            Stack(canvas);
            return canvas;
        }

        private DrawingCanvas Made(string caption, int heightDip)
        {
            DrawingCanvas canvas = _context.CreateCanvas(caption);
            canvas.Dock = DockStyle.Top;
            // The body scrolls: its wheel scrolls it, and Ctrl+wheel zooms a drawing (the owner, 2026-12-21, #1288 Q1).
            canvas.PlainWheelZooms = false;
            canvas.Height = DpiScale.ToPixels(heightDip, canvas.Dpi);
            canvas.Invalidated += (sender, e) => FitHeight(canvas, heightDip);
            canvas.DrawFailed += (sender, e) =>
            {
                _failed.Add(canvas);
                // The canvas sends the user to the Log Viewer: the type's mark and the exception's type, never its message.
                _context?.Log?.Warning("RebarX could not draw pile type " + _shownMark + " (" + e.GetType().Name + ").");
            };
            return canvas;
        }

        private static void FitHeight(DrawingCanvas canvas, int heightDip)
        {
            int height = DpiScale.ToPixels(heightDip, canvas.Dpi);
            if (canvas.Height != height) canvas.Height = height;
        }

        // A new canvas in the failed one's place, which is disposed.
        private DrawingCanvas Remade(DrawingCanvas failed, int heightDip)
        {
            DrawingCanvas canvas = Made(failed.AccessibleName, heightDip);
            int at = _body.Controls.GetChildIndex(failed);
            _failed.Remove(failed);
            failed.Dispose();
            _body.Controls.Add(canvas);
            _body.Controls.SetChildIndex(canvas, at);
            return canvas;
        }

        // Puts a control under those already in the body.
        private void Stack(Control control)
        {
            _body.Controls.Add(control);
            _body.Controls.SetChildIndex(control, 0);
        }

        internal static string ElevationCaption(string mark) => "Elevation, " + mark;

        internal static string SheetCaption(string mark) => "Sheet 2, " + mark;

        // ---- Sheet 2 and its export (#1315) ----

        // Whether the chosen type has a sheet: the split's condition.
        private bool HasSheet() => SheetOf(ChosenMark()) != null;

        // The type the export writes: the one the tab shows, or before the tab was made, the first the tab would show.
        private string ChosenMark()
        {
            string picked = _picker != null && !_picker.IsDisposed ? _picker.SelectedItem as string : null;
            if (picked != null) return picked;
            SheetProject project = ProjectOf(_reads?.Invoke());
            return project?.FirstDrawn;
        }

        // The chosen type's sheet 2, or null where the reads are not usable, the schedule does not compute, or the sheet does
        // not compose (RebarXSheet2.Of refuses the type). Kept for the reads and the mark it was made of.
        private Sheet SheetOf(string mark)
        {
            if (mark == null) return null;
            SheetProject project = ProjectOf(_reads?.Invoke());
            if (project == null) return null;
            if (_sheetMark == mark) return _sheet;
            _sheetMark = mark;
            _sheet = null;
            PileTypeSchedule type = project.Schedule.Types.FirstOrDefault(t => PileMarks.Comparer.Equals(t.Mark, mark));
            if (type == null) return null;
            try
            {
                _sheet = RebarXSheet2.Of(type, project.Title, project.Notes, SheetsOfAType, project.Version);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException)
            {
                // The type alone: a message may hold a cell's text.
                _context?.Log?.Warning("RebarX has no sheet 2 of pile type " + mark + " (" + ex.GetType().Name + ").");
            }
            return _sheet;
        }

        // The project the sheets are made of, read once for each reads: the schedule, the title block, the notes and the
        // inputs' fingerprint, as the tab's drawings read them (Drawings). Null where the drawings would be.
        private SheetProject ProjectOf(IReadOnlyDictionary<TableSchema, ReadResult> reads)
        {
            if (reads == null) return null;
            if (ReferenceEquals(reads, _projectReads)) return _project;
            _projectReads = reads;
            _project = null;
            _sheetMark = null;
            _sheet = null;
            if (_hasher == null || !RebarXCalculate.Usable(reads)) return null;
            try
            {
                WorkbookSnapshot snapshot = RebarXCalculate.SnapshotOf(reads, 0, _hasher);
                PileInput input = PileInput.Read(snapshot);
                _project = new SheetProject(PileSchedule.Build(input.Project), input.ProjectNotes, snapshot);
            }
            catch (Exception ex)
            {
                _context?.Log?.Warning("RebarX could not read the project for sheet 2 (" + ex.GetType().Name + ").");
            }
            return _project;
        }

        // An export's press: asks where to save, then writes the chosen type's sheet there. Cancel writes nothing. A write
        // that fails shows the error and leaves no file; one that ends says so in the status line, never in a dialog.
        private void Run(bool cad)
        {
            string title = cad ? ExportCadTitle : ExportPdfTitle;
            string mark = ChosenMark();
            Sheet sheet = SheetOf(mark);
            if (sheet == null) return;
            // Without the host's dialogs there is no one to ask where, so nothing is written.
            mbi.platform.IDialogs dialogs = _context?.Dialogs;
            if (dialogs == null) return;
            string path = dialogs.SaveFile(title, FileBaseName(mark) + (cad ? ".dwg" : ".pdf"), cad ? CadFilter : PdfFilter);
            if (string.IsNullOrEmpty(path)) return;

            var targets = new List<KeyValuePair<string, Action<Stream>>>();
            if (cad)
            {
                targets.Add(new KeyValuePair<string, Action<Stream>>(path, stream => SheetCad.WriteDwg(stream, sheet)));
                // The DXF beside the DWG, with the same name.
                targets.Add(new KeyValuePair<string, Action<Stream>>(Path.ChangeExtension(path, ".dxf"), stream => SheetCad.WriteDxf(stream, sheet)));
            }
            else
            {
                string fontPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), FontFile);
                TrueTypeFont font;
                try
                {
                    font = new TrueTypeFont(File.ReadAllBytes(fontPath));
                }
                catch (Exception ex)
                {
                    _context?.Log?.Warning("RebarX could not read the font " + FontName + " (" + ex.GetType().Name + ").");
                    dialogs.Error(title, "RebarX could not read the font " + FontName + " (" + fontPath + "). Nothing was written.");
                    return;
                }
                targets.Add(new KeyValuePair<string, Action<Stream>>(path, stream =>
                {
                    byte[] bytes = SheetPdf.Write(sheet, font);
                    stream.Write(bytes, 0, bytes.Length);
                }));
            }

            try
            {
                WriteAll(targets);
            }
            catch (Exception ex)
            {
                _context?.Log?.Warning("RebarX could not write sheet 2 of pile type " + mark + " (" + ex.GetType().Name + ").");
                dialogs.Error(title, ex.Message);
                return;
            }
            ShowSaved(Path.GetFileName(path));
        }

        // Writes each file to a temporary name in its folder, then moves them all to their names, so a write that fails
        // leaves no part of a file: what was written is deleted, and a file it would have replaced is left as it was, apart
        // from a DWG already moved when its DXF then fails, which is deleted with it.
        internal static void WriteAll(IReadOnlyList<KeyValuePair<string, Action<Stream>>> targets)
        {
            var temps = new List<string>();
            var moved = new List<string>();
            try
            {
                foreach (KeyValuePair<string, Action<Stream>> target in targets)
                {
                    string temp = Path.Combine(Path.GetDirectoryName(target.Key),
                                               "~" + Path.GetFileName(target.Key) + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp");
                    using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        temps.Add(temp);
                        target.Value(stream);
                    }
                }
                for (int i = 0; i < targets.Count; i++)
                {
                    string name = targets[i].Key;
                    if (File.Exists(name)) File.Replace(temps[i], name, null);
                    else File.Move(temps[i], name);
                    moved.Add(name);
                }
            }
            catch
            {
                foreach (string file in temps.Concat(moved)) TryDelete(file);
                throw;
            }
        }

        private static void TryDelete(string file)
        {
            try
            {
                if (File.Exists(file)) File.Delete(file);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        // The file's name without its extension: the project's name typed in Settings, or else the workbook's, then the type
        // and the sheet, "Bridge - P1 - Sheet 2"; a character a file name cannot hold is written as "_".
        private string FileBaseName(string mark)
        {
            string name = _project?.Name;
            if (string.IsNullOrWhiteSpace(name))
            {
                string workbook = _context?.Workbook?.DisplayName;
                name = string.IsNullOrWhiteSpace(workbook) ? null : Path.GetFileNameWithoutExtension(workbook.Trim());
            }
            string full = (string.IsNullOrWhiteSpace(name) ? "" : name.Trim() + " - ") + mark + " - Sheet 2";
            char[] invalid = Path.GetInvalidFileNameChars();
            return new string(full.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        }

        // "Saved <file name>." in the status line for a few seconds (#1315 rule 5; its look waits on #1289's gaps 4–5).
        private void ShowSaved(string fileName)
        {
            Saved = new StatusItem(SavedItemId, "Saved " + fileName + ".", StatusTone.Neutral);
            _statusChanged?.Invoke();
            if (_savedTimer == null)
            {
                _savedTimer = new Timer { Interval = SavedShownMs };
                _savedTimer.Tick += (sender, e) =>
                {
                    _savedTimer.Stop();
                    Saved = null;
                    _statusChanged?.Invoke();
                };
            }
            _savedTimer.Stop();
            _savedTimer.Start();
        }

        /// <summary>What every sheet 2 of a read is made of: the schedule, the title block, the notes and the version.</summary>
        private sealed class SheetProject
        {
            internal SheetProject(PileSchedule schedule, IReadOnlyList<string> notes, WorkbookSnapshot snapshot)
            {
                Schedule = schedule;
                Notes = notes;
                Version = snapshot.Fingerprint;
                Func<string, string> setting = column => SettingText(snapshot, column);
                Name = setting(RebarXTables.ProjectName);
                // The values Settings has a column for; the legal owner, the client and the drawing number's prefix are blank
                // until their columns come (#1323), and the status is a new project's.
                Title = new TitleBlock("", Name, "", setting(RebarXTables.DrawnBy), setting(RebarXTables.CheckedBy),
                                       setting(RebarXTables.ApprovedBy), TitleBlock.DefaultStatus, "", null);
                IReadOnlyList<string> repeated = RepeatedMarks.Of(schedule);
                FirstDrawn = schedule.Types
                    .Where(t => PileScenes.Refusal(t) == null && !repeated.Contains(t.Mark, PileMarks.Comparer))
                    .Select(t => t.Mark).FirstOrDefault();
            }

            internal PileSchedule Schedule { get; }
            internal IReadOnlyList<string> Notes { get; }
            internal string Version { get; }
            internal string Name { get; }
            internal TitleBlock Title { get; }
            internal string FirstDrawn { get; }

            // A Settings cell of the first row as text: an error as blank, as the reading takes a mark.
            private static string SettingText(WorkbookSnapshot snapshot, string column)
            {
                TableSnapshot settings;
                if (!snapshot.Tables.TryGetValue(PileTables.Settings, out settings)) return "";
                RowSnapshot row = settings.Rows.FirstOrDefault();
                if (row == null) return "";
                CellValue cell = row[RebarXTables.HeaderOf(PileTables.Settings, column)];
                return cell.Kind == CellKind.Error ? "" : cell.ToString().Trim();
            }
        }

        internal static string SectionCaption(PileSectionDrawing section, string mark) => "Section " + section.Cut.Letter + ", " + mark;
    }
}

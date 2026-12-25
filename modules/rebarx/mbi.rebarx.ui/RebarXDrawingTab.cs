using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using mbi.cad;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using mbi.rebarx.ui.results;
using mbi.window.core;
// The control's Label: the drawing namespace has a scene's Label too.
using Label = System.Windows.Forms.Label;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// The body of RebarX's Drawing tab in the side pane (T6b of study #1167; #310 -7881637742 step 3): a list of the drawn
    /// pile types' marks, and under it the chosen type's elevation and a section at each of its cuts, one canvas each, from
    /// <see cref="PileDrawings"/> of the tables read. When nothing can be drawn, the body says so in the canvas's own words
    /// (<see cref="DrawingCanvas.EmptyText"/>), under the types left out and their reasons. <see cref="RebarXContent"/> makes the body when the window asks for the tab's,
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
        // A sheet's canvas while it says why there is no sheet (#1748): room for the sentence on four lines, and short enough
        // to be whole in the smallest window's pane. This session's own value, from the gallery's 600 x 400 picture.
        internal const int NoSheetHeightDip = 120;

        /// <summary>The accessible name of the group of the tab's two views.</summary>
        internal const string ViewPickerName = "View";
        internal const string DrawingsView = "Elevation and sections";
        internal const string SheetView = "Sheet 2";
        // The sections sheet's number as the tab writes it, from the one place that decides it (#1521).
        private static readonly string SectionsSheet = RebarXSheet3.Number.ToString(CultureInfo.InvariantCulture);
        // The sections sheet's view, there while the type shown has one (#1521, the coordinator's ruling on its Q5).
        internal static readonly string SectionsSheetView = "Sheet " + SectionsSheet;
        // What ends a sheet's file name, before the sheet's number: "Bridge - P1 - Sheet 2".
        private const string SheetFileSuffix = " - Sheet ";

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

        // The font the PDF is written in: Segoe UI from the Windows fonts folder (#1106's own writer and a Segoe subset).
        private const string FontFile = "segoeui.ttf";
        private const string FontName = "Segoe UI";

        private readonly IShellContext _context;
        // What the core makes of the reads, the content's one read of them, which the result columns share (#1378 part 2).
        private readonly Func<IReadOnlyDictionary<TableSchema, ReadResult>, RebarXRead> _core;
        // The body the window asked for last, or null before it asked.
        private PlaceKeepingPanel _body;
        private ComboBox _picker;
        private DrawingCanvas _elevation;
        private readonly List<DrawingCanvas> _sections = new List<DrawingCanvas>();
        // The "Not drawn" lines, one for each type left out, in the body's order.
        private readonly List<Label> _notDrawn = new List<Label>();
        private PileDrawings _drawings;
        // Says that the type shown has no cage yet; null where it has one.
        private Label _noCage;
        // The mark of the type the canvases show.
        private string _shownMark;
        // The canvases whose paint failed (DrawingCanvas.DrawFailed), made again before they show another type.
        private readonly HashSet<DrawingCanvas> _failed = new HashSet<DrawingCanvas>();
        // The view, the drawing or the link a press is on while the reads a model change brought inside it are held, and those
        // reads (HoldForPress).
        private Control _pressed;
        private IReadOnlyDictionary<TableSchema, ReadResult> _heldReads;
        // The tab's two views, a choice of two under the list of types (the session's own form: a ComboBox for two items
        // hides one of them), and the sheet's canvas, made the first time the sheet is shown.
        private RadioButton _drawingsChoice;
        private RadioButton _sheetChoice;
        private DrawingCanvas _sheetCanvas;
        // The views' group, and in it the sections sheet's view while the type shown has a sections sheet (#1521).
        private FlowLayoutPanel _views;
        private RadioButton _sectionsChoice;

        // The tables read now, the content's; and what the content does when the status line changes.
        private readonly Func<IReadOnlyDictionary<TableSchema, ReadResult>> _reads;
        private readonly Action _statusChanged;
        // What the reads last asked of give the tab (Current), and the sheet of the mark last asked of: the split asks
        // whether it can act each time the window redraws, and the body is filled at each Recognize, from the one read.
        private IReadOnlyDictionary<TableSchema, ReadResult> _readOf;
        private TabRead _read;
        private string _sheetMark;
        private Sheet _sheet;
        // Why that mark has no sheet 2 (NoSheetText), or null where it has one.
        private string _noSheet;
        // The sections sheet of the mark last asked of (#1521), kept as the sheet 2 is.
        private string _sectionsMark;
        private Sheet _sectionsSheet;
        private string _noSectionsSheet;
        // The timer that takes "Saved …" from the status line again.
        private Timer _savedTimer;

        /// <summary>
        /// Makes the tab's maker. <paramref name="context"/> makes the canvases; <paramref name="core"/> gives what the core
        /// makes of a reads, the one read the content shares with its result columns (<see cref="RebarXResults.ReadOf"/>:
        /// snapshot, input and schedule, as Calculate reads them), and where it gives none nothing is drawn.
        /// <paramref name="reads"/> gives the tables read now, which the export writes the sheet of;
        /// <paramref name="statusChanged"/> is called when <see cref="Saved"/> changes. Either may be null, and the export
        /// then has no sheet, or the line no signal.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="core"/> is null.</exception>
        internal RebarXDrawingTab(IShellContext context, Func<IReadOnlyDictionary<TableSchema, ReadResult>, RebarXRead> core,
                                  Func<IReadOnlyDictionary<TableSchema, ReadResult>> reads = null, Action statusChanged = null)
        {
            _context = context;
            _core = core ?? throw new ArgumentNullException(nameof(core));
            _reads = reads;
            _statusChanged = statusChanged;
            // No confirm: the save dialog is the question. Each acts only while the chosen type has a sheet.
            Export = new PageAction(ExportPdfAction, ExportPdfText, null, new ButtonAction(() => Run(false), HasSheet, WhyNoExport), new[]
            {
                new PageAction(ExportCadAction, ExportCadText, null, new ButtonAction(() => Run(true), HasSheet, WhyNoExport)),
            });
        }

        /// <summary>
        /// The export split, «Export PDF ▾ Export CAD (DWG + DXF)», built once: the pages that open with the tab give it as
        /// their export (A2.3).
        /// </summary>
        internal PageAction Export { get; }

        /// <summary>
        /// Opens the issues that stop a pile type, by its mark (#1439): what a press on its "Not drawn" line does. Null, where
        /// RebarX's tables are not checked, leaves the lines words alone. Set before the body is made.
        /// </summary>
        internal Action<string> ShowWhatStops { get; set; }

        /// <summary>Called first by an export: the new row being typed is judged in full, as the files say what is wrong (#1916).</summary>
        internal Action Exporting { get; set; }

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
        /// Forgets what the tab read, as the content calls it at each Recognize and at each change it follows, then fills the
        /// body again from <paramref name="reads"/>, if it was made and the window still holds it, keeping the chosen mark
        /// when it is still drawn, and else the first. Reads that come inside a press on a view or a drawing are held, and the refill is
        /// done when the press is over; until then the tab answers from the reads its body shows (<see cref="HoldForPress"/>,
        /// <see cref="ReadsShown"/>, #1574, #1603).
        /// </summary>
        internal void Refill(IReadOnlyDictionary<TableSchema, ReadResult> reads)
        {
            if (_body != null && _body.IsDisposed) _body = null;
            if (HoldForPress(reads)) return;
            Redo(reads);
        }

        // The refill itself, at once or when the press that held it is over: forget what the tab read, then fill the body again
        // keeping the chosen mark, if the window still holds the body. The drawing the press was on, if any, keeps its place.
        private void Redo(IReadOnlyDictionary<TableSchema, ReadResult> reads, DrawingCanvas pressed = null)
        {
            _readOf = null;
            if (_body != null && !_body.IsDisposed && !_body.Disposing) Fill(reads, _picker?.SelectedItem as string, pressed);
        }

        // The reads the tab answers from: the content's; or while a press holds newer ones, those its body shows, so that the
        // click that ends the press and the window's redraw inside it ask about the type the body shows (#1574).
        private IReadOnlyDictionary<TableSchema, ReadResult> ReadsShown() => _heldReads != null ? _readOf : _reads?.Invoke();

        /// <summary>
        /// The tab's one path from the tables read to the drawings and the sheets: what the core makes of the reads, the
        /// content's one read of them (<see cref="RebarXRead"/>: the found tables as one snapshot, read as Calculate reads them,
        /// and the core's schedule of its project), and <see cref="PileDrawings.Draw"/> of it. Null when any table was refused
        /// (<see cref="RebarXRead.Complete"/>: the sheet's blocks print tables Calculate never reads, #1598), or when there is
        /// no hasher to build the snapshot with. Each scene's version is the snapshot's fingerprint, the inputs' fingerprint that
        /// <see cref="mbi.platform.drawing.Scene.Version"/> and <see cref="PileDrawings.Draw"/> define it as (#1196's
        /// correction from #1248's gate).
        /// </summary>
        private TabRead ReadOf(IReadOnlyDictionary<TableSchema, ReadResult> reads)
        {
            RebarXRead read = _core(reads);
            if (read == null || !read.Complete) return null;
            return new TabRead(read, PileDrawings.Draw(read.Schedule, read.Snapshot.Fingerprint));
        }

        // What the reads give the tab, read once for each reads (ReadOf): the body's drawings and the export's sheets are
        // both made of it. A new reads, or one forgotten (Refill), forgets the sheet made of the old. Null where ReadOf is,
        // or where it failed, which is logged once.
        private TabRead Current(IReadOnlyDictionary<TableSchema, ReadResult> reads)
        {
            if (reads == null) return null;
            if (ReferenceEquals(reads, _readOf)) return _read;
            _readOf = reads;
            _read = null;
            _sheetMark = null;
            _sheet = null;
            _noSheet = null;
            _sectionsMark = null;
            _sectionsSheet = null;
            _noSectionsSheet = null;
            try
            {
                _read = ReadOf(reads);
            }
            catch (Exception ex)
            {
                // The type alone: a message may hold a cell's text or a path.
                _context?.Log?.Warning("RebarX could not draw the pile types (" + ex.GetType().Name + ").");
            }
            return _read;
        }

        // Replaces what the body holds with the drawings of the reads: the list, what is left out, and the chosen type's
        // canvases; or the label that says nothing can be drawn, under the types left out when there are any.
        // A "Not drawn" line stays too while its type is left out, types drawn or not (#1439).
        // Where types are drawn before and after, the list, the views and the canvases stay the controls they were (#1574,
        // #1603). A press on one of them first moves the focus, a value left open in a table is confirmed as the focus leaves
        // it, and that model change refills the tab inside the press: a control made again in its place never saw the button
        // go down, so the press was lost.
        // A kept canvas is fitted, with nothing selected, as a new one is; but the one a press was on keeps its place and what
        // the press selected, while the type it shows stays.
        private void Fill(IReadOnlyDictionary<TableSchema, ReadResult> reads, string keepMark, DrawingCanvas pressed = null)
        {
            _body.SuspendLayout();
            try
            {
                Replace(reads, keepMark, pressed);
            }
            finally
            {
                _body.ResumeLayout();
            }
        }

        private void Replace(IReadOnlyDictionary<TableSchema, ReadResult> reads, string keepMark, DrawingCanvas pressed)
        {
            PileDrawings drawings = Current(reads)?.Drawings;
            bool drawn = drawings != null && drawings.Types.Count > 0;
            ComboBox picker = drawn && InBody(_picker) ? _picker : null;
            Control views = drawn && InBody(_sheetChoice?.Parent) ? _sheetChoice.Parent : null;
            bool keepSheet = _sheetChoice != null && _sheetChoice.Checked;
            bool keepSections = _sectionsChoice != null && _sectionsChoice.Checked;
            DrawingCanvas[] canvases = drawn ? Canvases().ToArray() : new DrawingCanvas[0];
            Label[] notDrawn = NotDrawnLines(drawings);
            foreach (Control old in _body.Controls.Cast<Control>().ToArray())
                if (old != picker && old != views && !canvases.Contains(old) && !notDrawn.Contains(old)) old.Dispose();
            _notDrawn.Clear();
            _notDrawn.AddRange(notDrawn);
            _picker = picker;
            if (views == null)
            {
                _drawingsChoice = null;
                _sheetChoice = null;
                _sectionsChoice = null;
                _views = null;
            }
            if (canvases.Length == 0)
            {
                _sheetCanvas = null;
                _elevation = null;
                _sections.Clear();
                _failed.Clear();
            }
            _drawings = null;

            if (!drawn)
            {
                // No type disappears without its reason (#310 -7736065657), drawn or not (#1357 fault a): the list stays above
                // the empty state, which is in front so that it docks last and fills what the list leaves.
                foreach (Label line in notDrawn) Stack(line);
                Stack(new Label { Text = DrawingCanvas.EmptyText, Dock = DockStyle.Fill, TextAlign = System.Drawing.ContentAlignment.MiddleCenter });
                return;
            }
            _drawings = drawings;

            // Each control is docked to the top and put in front of the others, so it lies under those added before it. A kept
            // list takes the reads' marks, and chooses nothing while it is filled.
            if (_picker == null) _picker = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top, AccessibleName = PickerName };
            else _picker.SelectedIndexChanged -= PickerChanged;
            object[] marks = drawings.Types.Select(t => (object)t.Mark).ToArray();
            if (!_picker.Items.Cast<object>().SequenceEqual(marks))
            {
                _picker.Items.Clear();
                _picker.Items.AddRange(marks);
            }
            Stack(_picker);
            foreach (Label line in notDrawn) Stack(line);

            Stack(views ?? Views(keepSheet || keepSections));

            int index = keepMark == null ? -1 : _picker.Items.IndexOf(keepMark);
            if (index < 0) index = Math.Max(0, _picker.Items.IndexOf(Current(reads).FirstDrawn));
            PileTypeDrawing chosen = drawings.Types[index];
            foreach (DrawingCanvas canvas in canvases)
            {
                Stack(canvas);
                if (canvas == pressed && chosen.Mark == _shownMark) continue;
                canvas.Select(default(EntityRef));
                canvas.FitToExtents();
            }
            if (_elevation == null) _elevation = Canvas(ElevationCaption(chosen.Mark), ElevationHeightDip);
            Show(chosen);
            // Views made again show the sections sheet again where the type kept has one, else its sheet 2. Views kept hold
            // what was checked, and SectionsView keeps or takes away their sections sheet's view (#1574).
            if (views == null && keepSections && _sectionsChoice != null) _sectionsChoice.Checked = true;
            _picker.SelectedIndex = index;
            _picker.SelectedIndexChanged += PickerChanged;
        }

        // Whether the body the window holds now holds the control: one the window asked for again holds none of the last's.
        private bool InBody(Control control) => _body != null && control != null && !control.IsDisposed && control.Parent == _body;

        // The canvases the body holds, from top to bottom: the elevation, the sections, and the sheet's once it was shown.
        private IEnumerable<DrawingCanvas> Canvases() => new[] { _elevation }.Concat(_sections).Concat(new[] { _sheetCanvas }).Where(InBody);

        private void PickerChanged(object sender, EventArgs e) => Choose();

        // A press on a view, a drawing or a "Not drawn" link takes the focus as the button goes down, and a value left open in a
        // table is confirmed as the focus leaves it: the model change comes inside the press. Its reads are held until the press is over, so the
        // press ends on the control it began on, whatever the refill moves or makes again. A "Not drawn" line above the views
        // comes or goes, and with nothing drawn the views go (#1574); a drawing fitted again would have another bar under the
        // pointer (#1603). True when the reads are held. A refill outside a press drops what was held.
        private bool HoldForPress(IReadOnlyDictionary<TableSchema, ReadResult> reads)
        {
            Control pressed = (Control.MouseButtons & MouseButtons.Left) == 0 ? null
                : new Control[] { _drawingsChoice, _sheetChoice, _sectionsChoice }.Where(view => InBody(view?.Parent))
                    .Concat(Canvases()).Concat(_notDrawn.Where(InBody))
                    .FirstOrDefault(control => control.Focused);
            if (pressed == null)
            {
                _heldReads = null;
                return false;
            }
            _heldReads = reads;
            if (_pressed != pressed)
            {
                // A control whose press never ended, its body let go, waits for nothing any more.
                if (_pressed != null) _pressed.MouseCaptureChanged -= PressOver;
                _pressed = pressed;
                pressed.MouseCaptureChanged += PressOver;
                // The control takes the capture once the focus has moved; a press that leaves it without one has nothing to wait for.
                pressed.BeginInvoke(new Action(() =>
                {
                    if (_pressed == pressed && !pressed.Capture) PressOver(pressed, EventArgs.Empty);
                }));
            }
            return true;
        }

        // The press is over: the button came up and the control let the capture go, or it never took it. The refill the press
        // held is done, and the window redraws, as it does after the content's refill.
        private void PressOver(object sender, EventArgs e)
        {
            if (sender != _pressed) return;
            Control pressed = _pressed;
            pressed.MouseCaptureChanged -= PressOver;
            // Windows' link lets the capture go before it is followed, and the refill may take its line away: it waits for that.
            if (pressed is LinkLine)
                pressed.BeginInvoke(new Action(() =>
                {
                    if (_pressed == pressed) EndPress();
                }));
            else EndPress();
        }

        private void EndPress()
        {
            var drawing = _pressed as DrawingCanvas;
            _pressed = null;
            IReadOnlyDictionary<TableSchema, ReadResult> reads = _heldReads;
            _heldReads = null;
            if (reads == null) return;
            Redo(reads, drawing);
            _context?.Redraw();
        }

        // Each type left out, with its reason, one to a line (the owner's answer, #310 -7736065657). Its line is a link to
        // the issues that stop the type (#1439), as where its bars run into each other (#1839); a proportion's is words alone, as
        // the drawings leave that type out by a rule of their own and no issue need say it. A type's line stays the control it
        // was while its words do.
        private Label[] NotDrawnLines(PileDrawings drawings)
        {
            if (drawings == null) return new Label[0];
            return drawings.LeftOut.Select(type =>
            {
                string words = "Not drawn: " + type.Mark + " (" + type.Why + ")";
                return _notDrawn.FirstOrDefault(line => InBody(line) && line.Text == words) ?? NotDrawnLine(type, words);
            }).ToArray();
        }

        private Label NotDrawnLine(PileLeftOut type, string words)
        {
            Label line = null;
            if (type.Reason != PileLeftOutReason.Proportion && ShowWhatStops != null)
            {
                LinkLine link = _context.CreateLink(words);
                string mark = type.Mark;
                if (link != null) link.LinkClicked += (sender, e) =>
                {
                    if (e.Button == MouseButtons.Left) ShowWhatStops(mark);
                };
                line = link;
            }
            if (line == null) line = new Label { Text = words, AutoSize = true, UseMnemonic = false };
            line.Dock = DockStyle.Top;
            return line;
        }

        // The choice of the views, the sheet's chosen when it was before a Recognize. The sections sheet's view joins them for a
        // type that has one (SectionsView).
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
            RadioButton drawings = _drawingsChoice, sheet2 = _sheetChoice;
            drawings.CheckedChanged += (sender, e) => Picked(drawings);
            sheet2.CheckedChanged += (sender, e) => Picked(sheet2);
            _views = views;
            return views;
        }

        // The sections sheet's view, there while the type shown has a sections sheet (#1521): added after Sheet 2 when one
        // comes, and taken away when it goes, Sheet 2 shown in its place if it was shown.
        private void SectionsView(bool needed)
        {
            if (_views == null) return;
            if (needed && _sectionsChoice == null)
            {
                var choice = new RadioButton { Text = SectionsSheetView, AutoSize = true };
                _views.Controls.Add(choice);
                choice.CheckedChanged += (sender, e) => Picked(choice);
                _sectionsChoice = choice;
            }
            else if (!needed && _sectionsChoice != null)
            {
                RadioButton gone = _sectionsChoice;
                bool shown = gone.Checked;
                _sectionsChoice = null;
                _views.Controls.Remove(gone);
                gone.Dispose();
                if (shown) _sheetChoice.Checked = true;
            }
        }

        // One view checked: the others are unchecked, as a group does, and the view shown.
        private void Picked(RadioButton picked)
        {
            if (!picked.Checked) return;
            foreach (RadioButton other in new[] { _drawingsChoice, _sheetChoice, _sectionsChoice })
                if (other != null && other != picked) other.Checked = false;
            ShowView();
        }

        // The type chosen in the list, drawn. When the export can act on one type and not on the other, or is off for another
        // reason (#1748), the window redraws, so the split follows the type: it acts only on a type with a sheet.
        private void Choose()
        {
            if (_drawings == null || _picker == null || _picker.SelectedIndex < 0) return;
            bool hadSheet = Exportable(_shownMark);
            string was = WhyNoExport(_shownMark);
            Show(_drawings.Types[_picker.SelectedIndex]);
            if (HasSheet() != hadSheet || WhyNoExport() != was) _context?.Redraw();
        }

        // The view chosen: the elevation and the sections, or in their place the chosen type's sheet 2, or its sections sheet,
        // on the sheet's canvas, capped for paper (a sheet's world unit is the millimetre, #1167 -7902199164; #1306 item 2). A
        // type with no such sheet says so there, and why (NoSheetText, #1748).
        private void ShowView()
        {
            if (_sheetChoice == null || _elevation == null) return;
            bool sections = _sectionsChoice != null && _sectionsChoice.Checked;
            bool sheet = _sheetChoice.Checked || sections;
            _elevation.Visible = !sheet;
            foreach (DrawingCanvas section in _sections) section.Visible = !sheet;
            if (!sheet)
            {
                if (_sheetCanvas != null) _sheetCanvas.Visible = false;
                return;
            }
            string caption = sections ? SectionsSheetCaption(_shownMark) : SheetCaption(_shownMark);
            if (_sheetCanvas == null) _sheetCanvas = Canvas(caption, SheetHeightDip);
            else if (_failed.Contains(_sheetCanvas)) _sheetCanvas = Remade(_sheetCanvas, SheetHeightDip);
            _sheetCanvas.MostScaleDipPerUnit = DrawingCanvas.MostScaleDipPerMillimetre;
            _sheetCanvas.AccessibleName = caption;
            _sheetCanvas.Visible = true;
            Sheet shown = sections ? SectionsSheetOf(_shownMark) : SheetOf(_shownMark);
            Scene scene = null;
            string none = shown != null ? null : sections ? _noSectionsSheet : _noSheet;
            try
            {
                if (shown != null) scene = SheetScene.Of(shown);
            }
            catch (InvalidOperationException ex)
            {
                _context?.Log?.Warning("RebarX could not show sheet " + (sections ? SectionsSheet : "2") + " of pile type " + _shownMark
                                       + " (" + ex.GetType().Name + ").");
                none = DrawingCanvas.FailureText;
            }
            _sheetCanvas.NoSceneText = none;
            _sheetCanvas.Scene = scene;
            FitHeight(_sheetCanvas, SheetHeightDip);
        }

        // Sets the canvases' scenes and names to the type's, making the section canvases again when their count differs. A
        // canvas whose paint failed is made again first: the canvas keeps a failure by the scene's version, which every type
        // of one read shares, so a reused one would show the failure for the next type without trying it.
        private void Show(PileTypeDrawing type)
        {
            _shownMark = type.Mark;
            // Of a type with no cage the outline alone is drawn, to see its sizes as they are typed, and a line under the list
            // says so (#1886).
            _noCage?.Dispose();
            _noCage = null;
            if (Current(ReadsShown())?.WaitsForItsCage(type.Mark) == true)
            {
                _noCage = new Label { Text = RebarXResults.NoCageYet, AutoSize = true, Dock = DockStyle.Top };
                _body.Controls.Add(_noCage);
                // Added last, it takes the list's place in the order, which puts it right under the list.
                _body.Controls.SetChildIndex(_noCage, _body.Controls.GetChildIndex(_picker));
            }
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
            SectionsView(NeedsSectionsSheet(type.Mark));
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
            bool words = canvas.Scene == null && canvas.NoSceneText != null;
            int height = DpiScale.ToPixels(words ? NoSheetHeightDip : heightDip, canvas.Dpi);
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

        internal static string SectionsSheetCaption(string mark) => SectionsSheetView + ", " + mark;

        // ---- Sheet 2 and its export (#1315) ----

        /// <summary>
        /// Why a type has no sheet, in words for the user (#1748; #296 may reword them): the view of the sheet says it in the
        /// drawing's place, and the export gives it as the reason it is off. It names a cause only where the refusal is one of
        /// that kind. The refusal's own message stays out: it names boxes of the sheet, and may hold a cell's text.
        /// </summary>
        /// <param name="mark">The type's mark.</param>
        /// <param name="sheet">The sheet as its view names it: «Sheet 2».</param>
        /// <param name="type">The type's schedule.</param>
        /// <param name="refusal">What the sheet's making threw.</param>
        internal static string NoSheetText(string mark, string sheet, PileTypeSchedule type, Exception refusal)
        {
            bool noFit = RebarXSheet2.IsNoFit(refusal), proportion = !Scene.TakesExaggeration(RebarXSheet2.ElevationExaggeration(type));
            // A cage shorter than the pile is wide is named, with the unit it was likely typed without (#1839).
            string why = (noFit || proportion) && PileScenes.ShortCage(type) != null ? PileScenes.ShortCage(type)
                : RebarXSheet2.IsDetailsTooWide(refusal) ? "the ring and spiral details of a " + type.Row.Diameter.ToString("#,0.###", CultureInfo.InvariantCulture) + " mm pile don't fit on the sheet"
                : noFit ? "its drawings don't fit on the sheet"
                : proportion ? "its Cage length is too long or too short to draw on the sheet"
                : "RebarX couldn't draw it";
            return mark + " has no " + sheet + ": " + why + ".";
        }

        /// <summary>
        /// Why a type with no zone in any table has no sheet: its outline is drawn, and a sheet of it would show no bar (#1886).
        /// </summary>
        internal static string NoCageText(string mark, string sheet) => mark + " has no " + sheet + ": its cage isn't entered yet. Type its zones in Cage first.";

        /// <summary>
        /// Why a type has no sheet where the lists beside the drawings overfill their column: it names the list whose
        /// shortening is enough, either one where each is, or both where neither is (#1776 item 1).
        /// </summary>
        /// <param name="mark">The type's mark.</param>
        /// <param name="sheet">The sheet as its view names it: «Sheet 2».</param>
        /// <param name="over">How much more height the blocks need than their column has, in mm.</param>
        /// <param name="references">How many references are typed.</param>
        /// <param name="projectLines">How many lines of the notes block the project's notes take, their heading included.</param>
        internal static string ListsTooLongText(string mark, string sheet, double over, int references, int projectLines)
        {
            bool byReferences = SheetBlockContent.ReferencesHeightMm(references) - SheetBlockContent.ReferencesHeightMm(0) >= over;
            bool byNotes = SheetBlockContent.NotesHeightMm(projectLines) - SheetBlockContent.NotesHeightMm(0) >= over;
            const string table = "the References table", notes = "Project notes in Settings";
            string shorten = byReferences == byNotes ? table + (byReferences ? " or " : " and ") + notes : byReferences ? table : notes;
            return mark + " has no " + sheet + ": the lists beside the drawings don't fit on it. Shorten " + shorten + ".";
        }

        // The words of a sheet's refusal: the lists' where they are too long, or else NoSheetText's.
        private static string WhyNoSheet(string mark, string sheet, PileTypeSchedule type, TabRead project, Exception refusal)
        {
            double? over = RebarXSheet2.ListsOver(refusal);
            if (over == null) return NoSheetText(mark, sheet, type, refusal);
            int projectLines = SheetNotes.Lines(type, project.Schedule.Preferences, project.Notes).Count
                             - SheetNotes.Lines(type, project.Schedule.Preferences, Array.Empty<string>()).Count;
            return ListsTooLongText(mark, sheet, over.Value, project.References.Count, projectLines);
        }

        /// <summary>Why the export is off where the tables are read and no pile type is drawn (#1615's last case; #296 may reword it).</summary>
        internal const string NothingDrawnText = "No pile type is drawn, so there's no sheet to export.";

        // Why the export is off for the chosen type: the reason of the first of its sheets that does not compose, as it writes
        // them together or not at all. Null, the window's own words, where the reads are not usable.
        private string WhyNoExport() => WhyNoExport(ChosenMark());

        private string WhyNoExport(string mark)
        {
            if (Current(ReadsShown()) == null) return null;
            if (mark == null) return NothingDrawnText;
            if (SheetOf(mark) == null) return _noSheet;
            return NeedsSectionsSheet(mark) && SectionsSheetOf(mark) == null ? _noSectionsSheet : null;
        }

        // Whether the chosen type's sheets compose: the split's condition.
        private bool HasSheet() => Exportable(ChosenMark());

        // Whether a type's sheets all compose: its sheet 2, and its sections sheet where it has one (#1521). The export writes
        // them together or not at all.
        private bool Exportable(string mark) => SheetOf(mark) != null && (!NeedsSectionsSheet(mark) || SectionsSheetOf(mark) != null);

        // Whether the type of the mark has a sections sheet (RebarXSheet3.Needed): false where the reads are not usable.
        private bool NeedsSectionsSheet(string mark)
        {
            if (mark == null) return false;
            PileTypeSchedule type = Current(ReadsShown())?.Schedule.Types.FirstOrDefault(t => PileMarks.Comparer.Equals(t.Mark, mark));
            return type != null && RebarXSheet3.Needed(type);
        }

        // The type the export writes: the one the tab shows, or before the tab was made, the first the tab would show.
        private string ChosenMark()
        {
            string picked = _picker != null && !_picker.IsDisposed ? _picker.SelectedItem as string : null;
            if (picked != null) return picked;
            return Current(ReadsShown())?.FirstDrawn;
        }

        // The chosen type's sheet 2, or null where the reads are not usable, the schedule does not compute, or the sheet does
        // not compose (RebarXSheet2.Of refuses the type). Kept for the reads and the mark it was made of.
        private Sheet SheetOf(string mark)
        {
            if (mark == null) return null;
            TabRead project = Current(ReadsShown());
            if (project == null) return null;
            if (_sheetMark == mark) return _sheet;
            _sheetMark = mark;
            _sheet = null;
            _noSheet = null;
            PileTypeSchedule type = project.Schedule.Types.FirstOrDefault(t => PileMarks.Comparer.Equals(t.Mark, mark));
            if (type == null) return null;
            _sheet = Compose(type, project, out _noSheet);
            return _sheet;
        }

        // A type's sheet 2, or null with the reason where it does not compose.
        private Sheet Compose(PileTypeSchedule type, TabRead project, out string noSheet)
        {
            noSheet = null;
            if (type.Zones.Count == 0)
            {
                noSheet = NoCageText(type.Mark, SheetView);
                return null;
            }
            try
            {
                // The notes block: the model's notes for the type, then the project's (#1450).
                IReadOnlyList<string> notes = SheetNotes.Lines(type, project.Schedule.Preferences, project.Notes);
                Sheet sheet = RebarXSheet2.Of(type, project.Title, notes, project.Parties, project.Revisions, project.References,
                                              project.Schedule.KeyPlan(type), RebarXSheet3.SheetsOf(type), project.Version);
                string leftOut = RebarXSheet2.DetailsLeftOut(type);
                if (leftOut != null) _context?.Log?.Warning("RebarX drew sheet 2 of pile type " + type.Mark + " without its spiral and ring details. " + leftOut);
                string smaller = RebarXSheet2.ScaleWarning(type, sheet);
                if (smaller != null)
                {
                    project.ScaleWarnings[type.Mark] = smaller;
                    _context?.Log?.Warning("Pile types, " + type.Mark + ", Diameter. " + smaller);
                }
                return sheet;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException)
            {
                // The type alone: a message may hold a cell's text.
                _context?.Log?.Warning("RebarX has no sheet 2 of pile type " + type.Mark + " (" + ex.GetType().Name + ").");
                noSheet = WhyNoSheet(type.Mark, SheetView, type, project, ex);
                return null;
            }
        }

        // Why each type that is drawn has no sheet, by its mark, for the warnings page (#1858; the coordinator's ruling on
        // case 13, #1839). Every type's sheets are composed to know it, once for a read of the tables.
        private IReadOnlyDictionary<string, string> NoSheets(TabRead project)
        {
            if (project.NoSheets != null) return project.NoSheets;
            var none = new Dictionary<string, string>(PileMarks.Comparer);
            foreach (PileTypeSchedule type in project.Schedule.Types)
            {
                if (none.ContainsKey(type.Mark) || project.Drawings.LeftOut.Any(l => PileMarks.Comparer.Equals(l.Mark, type.Mark))) continue;
                string why;
                Compose(type, project, out why);
                if (why == null && RebarXSheet3.Needed(type)) ComposeSections(type, project, out why);
                if (why != null) none.Add(type.Mark, why);
            }
            return project.NoSheets = none;
        }

        // The chosen type's sections sheet (#1521), or null where it has none, the reads are not usable, or the sheet does not
        // compose (RebarXSheet3.Of refuses the type). Kept for the reads and the mark it was made of, as the sheet 2 is.
        private Sheet SectionsSheetOf(string mark)
        {
            if (mark == null) return null;
            TabRead project = Current(ReadsShown());
            if (project == null) return null;
            if (_sectionsMark == mark) return _sectionsSheet;
            _sectionsMark = mark;
            _sectionsSheet = null;
            _noSectionsSheet = null;
            PileTypeSchedule type = project.Schedule.Types.FirstOrDefault(t => PileMarks.Comparer.Equals(t.Mark, mark));
            if (type == null || !RebarXSheet3.Needed(type)) return null;
            _sectionsSheet = ComposeSections(type, project, out _noSectionsSheet);
            return _sectionsSheet;
        }

        // A type's sections sheet, or null with the reason where it does not compose.
        private Sheet ComposeSections(PileTypeSchedule type, TabRead project, out string noSheet)
        {
            noSheet = null;
            try
            {
                IReadOnlyList<string> notes = SheetNotes.Lines(type, project.Schedule.Preferences, project.Notes);
                return RebarXSheet3.Of(type, project.Title, notes, project.Parties, project.Revisions, project.References,
                                       project.Schedule.KeyPlan(type), RebarXSheet3.SheetsOf(type), project.Version);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException)
            {
                // The type alone: a message may hold a cell's text.
                _context?.Log?.Warning("RebarX has no sheet " + SectionsSheet + " of pile type " + type.Mark + " (" + ex.GetType().Name + ").");
                noSheet = WhyNoSheet(type.Mark, SectionsSheetView, type, project, ex);
                return null;
            }
        }

        // The sections sheet's file beside the chosen one: its name with the " - Sheet 2" FileBaseName ends it with made
        // " - Sheet 3", or else " - Sheet 3" after it, in the same folder with the same extension.
        internal static string SectionsSheetPath(string path)
        {
            string two = SheetFileSuffix + "2", three = SheetFileSuffix + SectionsSheet;
            string name = Path.GetFileNameWithoutExtension(path);
            name = name.EndsWith(two, StringComparison.OrdinalIgnoreCase) ? name.Substring(0, name.Length - two.Length) + three : name + three;
            return Path.Combine(Path.GetDirectoryName(path) ?? "", name + Path.GetExtension(path));
        }

        /// <summary>
        /// A table as the window names it, from its table id: its page, and its caption where the page holds several. The
        /// warnings page says where a finding is with it (#1839); null leaves the table out.
        /// </summary>
        internal Func<string, string> NameOfTable { get; set; }

        // Where a finding is, as the Issues tab's row says it: its rule where the words do not begin with it, the table, the
        // row's key and the column (RebarXIssuesTab.Place).
        private string PlaceOf(Finding finding)
        {
            var parts = new List<string> { RebarXIssuesTab.RuleShown(finding) };
            string tableId, key, header;
            if (finding.Subjects.Count > 0 && TableEntities.TryRead(finding.Subjects[0], out tableId, out key, out header))
            {
                parts.Add(NameOfTable?.Invoke(tableId));
                if (!string.IsNullOrWhiteSpace(key)) parts.Add(TableReading.DisplayKey(key));
                parts.Add(header);
            }
            return string.Join(" · ", parts.Where(p => !string.IsNullOrWhiteSpace(p)));
        }

        // The warnings page's file: one for the project, in the folder of the exported sheet, "Bridge - Warnings.pdf", so each
        // export brings it up to date. A name the export writes a sheet to is never taken.
        private string WarningsPath(string path, IEnumerable<string> taken)
        {
            string project = ProjectName();
            string name = FileName((project == null ? "" : project + " - ") + WarningsPdf.Title), folder = Path.GetDirectoryName(path) ?? "";
            // The user cannot shorten this name in the dialog, so a path near Windows' limit (MAX_PATH, 260) goes without the
            // project's; 20 are left for the temporary name's ending (Beside).
            if (folder.Length + 1 + name.Length + ".pdf".Length > 260 - 20) name = WarningsPdf.Title;
            string file = Path.Combine(folder, name + ".pdf");
            return taken.Contains(file, StringComparer.OrdinalIgnoreCase) ? Path.Combine(folder, name + " (2).pdf") : file;
        }

        // An export's press: asks where to save, then writes the chosen type's sheet there, and beside it the project's
        // warnings page while there is anything to warn of (#1839). Cancel writes nothing. A write
        // that fails shows the error and leaves no file; one that ends says so in the status line, never in a dialog.
        private void Run(bool cad)
        {
            Exporting?.Invoke();
            string title = cad ? ExportCadTitle : ExportPdfTitle;
            string mark = ChosenMark();
            Sheet sheet = SheetOf(mark);
            if (sheet == null) return;
            // A type with a sections sheet writes it too, its own file beside the chosen one (#1521, the coordinator's ruling on
            // its Q5), as the DXF beside the DWG.
            bool needs = NeedsSectionsSheet(mark);
            Sheet sections = needs ? SectionsSheetOf(mark) : null;
            if (needs && sections == null) return;
            // Of the read the sheets were made of, so before the dialog.
            TabRead project = Current(ReadsShown());
            if (project == null) return;
            ProjectWarnings warnings = ProjectWarnings.Of(project.Read, project.Drawings.LeftOut, NoSheets(project), project.ScaleWarnings);
            // Without the host's dialogs there is no one to ask where, so nothing is written.
            mbi.platform.IDialogs dialogs = _context?.Dialogs;
            if (dialogs == null) return;
            string path = dialogs.SaveFile(title, FileBaseName(mark) + (cad ? ".dwg" : ".pdf"), cad ? CadFilter : PdfFilter);
            if (string.IsNullOrEmpty(path)) return;

            var sheets = new List<KeyValuePair<string, Sheet>> { new KeyValuePair<string, Sheet>(path, sheet) };
            if (sections != null) sheets.Add(new KeyValuePair<string, Sheet>(SectionsSheetPath(path), sections));
            var targets = new List<KeyValuePair<string, Action<Stream>>>();
            TrueTypeFont font = null;
            if (!cad || !warnings.IsEmpty)
            {
                string fontPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), FontFile);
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
            }
            if (cad)
            {
                foreach (KeyValuePair<string, Sheet> one in sheets)
                {
                    Sheet drawn = one.Value;
                    targets.Add(new KeyValuePair<string, Action<Stream>>(one.Key, stream => SheetCad.WriteDwg(stream, drawn)));
                    // The DXF beside the DWG, with the same name.
                    targets.Add(new KeyValuePair<string, Action<Stream>>(Path.ChangeExtension(one.Key, ".dxf"), stream => SheetCad.WriteDxf(stream, drawn)));
                }
            }
            else
            {
                foreach (KeyValuePair<string, Sheet> one in sheets)
                {
                    Sheet drawn = one.Value;
                    targets.Add(new KeyValuePair<string, Action<Stream>>(one.Key, stream =>
                    {
                        byte[] bytes = SheetPdf.Write(drawn, font);
                        stream.Write(bytes, 0, bytes.Length);
                    }));
                }
            }
            string page = WarningsPath(path, targets.Select(t => t.Key).ToList());
            if (!warnings.IsEmpty)
            {
                targets.Add(new KeyValuePair<string, Action<Stream>>(page, stream =>
                {
                    byte[] bytes = WarningsPdf.Write(warnings, ProjectName(), PlaceOf, font);
                    stream.Write(bytes, 0, bytes.Length);
                }));
            }

            // Runs on the window's thread, by the owner's word on #1327 (architecture SHOULD-2, 2026-12-21: «Name the bound,
            // merge»). Its bound: two sheets at most, sheet 2 and, where the type has one, its sections sheet; for each a PDF,
            // or a DWG and a DXF, of a few MB, written to the folder the user has just picked in the save dialog; the warnings page, a few
            // pages of text (#1839); and for the PDFs the font read above once (Segoe UI, about 1 MB). The slowest measured, a 16-cut type's first CAD export of a
            // session in a 32-bit process, took 0.85 s (#1597's performance review). The platform has no background runner
            // yet (design-shell §12); this write moves onto it with Calculate's when it comes.
            try
            {
                WriteAll(targets);
            }
            catch (Exception ex)
            {
                _context?.Log?.Warning("RebarX could not write " + (sections == null ? "sheet 2" : "sheets 2 and " + SectionsSheet) + " of pile type " + mark
                                       + " (" + ex.GetType().Name + ").");
                dialogs.Error(title, ex.Message);
                return;
            }
            string saved = "Saved " + Path.GetFileName(path);
            if (!warnings.IsEmpty) ShowSaved(saved + " and " + Path.GetFileName(page) + " (" + warnings.Count + ").");
            // The page of an earlier export is the user's file, so it is never deleted: the line says it is out of date.
            else if (File.Exists(page)) ShowSaved(saved + ". No warnings now: " + Path.GetFileName(page) + " is from an earlier export.");
            else ShowSaved(saved + ".");
        }

        // Writes each file to a temporary name in its folder, then moves them all to their names, so a write that fails
        // leaves the folder as it was (#1315 rule 4): what was written is deleted, and a file a move would replace is first
        // kept under a backup name in its folder (File.Replace's backup), put back if a later move fails, and deleted only
        // once every file is in place. So no part of a file is left, and no earlier file is lost: a DXF that cannot be
        // replaced, as when it is open in a CAD program, leaves the earlier DWG beside it.
        internal static void WriteAll(IReadOnlyList<KeyValuePair<string, Action<Stream>>> targets)
        {
            var temps = new List<string>();
            // Each target a move began, with the backup of the file it replaced, or null where there was none.
            var moved = new List<KeyValuePair<string, string>>();
            try
            {
                foreach (KeyValuePair<string, Action<Stream>> target in targets)
                {
                    string temp = Beside(target.Key, ".tmp");
                    using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        temps.Add(temp);
                        target.Value(stream);
                    }
                }
                for (int i = 0; i < targets.Count; i++)
                {
                    string name = targets[i].Key;
                    if (File.Exists(name))
                    {
                        string backup = Beside(name, ".bak");
                        // Listed before the call: a Replace that fails after it moved the old file to its backup puts it back.
                        moved.Add(new KeyValuePair<string, string>(name, backup));
                        try
                        {
                            File.Replace(temps[i], name, backup);
                        }
                        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                        {
                            // Windows' own words name no file, and the user chose only one of them.
                            throw new IOException("RebarX could not replace " + Path.GetFileName(name)
                                                  + ". If it is open in another program, close it there, then export again. Nothing was written.", ex);
                        }
                    }
                    else
                    {
                        File.Move(temps[i], name);
                        moved.Add(new KeyValuePair<string, string>(name, null));
                    }
                }
            }
            catch
            {
                // The last move first: each new file goes, and the file it replaced comes back under its name.
                for (int i = moved.Count - 1; i >= 0; i--) Restore(moved[i].Key, moved[i].Value);
                foreach (string temp in temps) TryDelete(temp);
                throw;
            }
            foreach (KeyValuePair<string, string> done in moved)
                if (done.Value != null) TryDelete(done.Value);
        }

        // A name in the file's folder that no one chose: "~<file>.<8 hex>" and the extension.
        private static string Beside(string file, string extension) =>
            Path.Combine(Path.GetDirectoryName(file), "~" + Path.GetFileName(file) + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + extension);

        // Undoes one move: without a backup the new file is deleted; with one, the backup takes its name again, over the new
        // file where the move put it there. A backup that cannot be put back stays in the folder under its own name, so the
        // earlier file is never deleted.
        private static void Restore(string name, string backup)
        {
            if (backup == null)
            {
                TryDelete(name);
                return;
            }
            if (!File.Exists(backup)) return;
            try
            {
                if (File.Exists(name)) File.Replace(backup, name, null);
                else File.Move(backup, name);
            }
            catch (IOException)
            {
                // The earlier file stays as the backup: the error the export shows is the write's, which comes first.
                return;
            }
            catch (UnauthorizedAccessException)
            {
                // As above: the backup is kept, never deleted.
                return;
            }
        }

        // Deletes a file the export made, where it can; one it cannot is left, and the export's own error, if any, is shown.
        private static bool TryDelete(string file)
        {
            try
            {
                if (File.Exists(file)) File.Delete(file);
                return true;
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }

        // The file's name without its extension: the project's name typed in Settings, or else the workbook's, then the type
        // and the sheet, "Bridge - P1 - Sheet 2"; a character a file name cannot hold is written as "_".
        private string FileBaseName(string mark)
        {
            string name = ProjectName();
            return FileName((name == null ? "" : name + " - ") + mark + SheetFileSuffix + "2");
        }

        // The project's name typed in Settings, or else the workbook's; null for neither.
        private string ProjectName()
        {
            string name = _read?.Name;
            if (string.IsNullOrWhiteSpace(name))
            {
                string workbook = _context?.Workbook?.DisplayName;
                name = string.IsNullOrWhiteSpace(workbook) ? null : Path.GetFileNameWithoutExtension(workbook.Trim());
            }
            return string.IsNullOrWhiteSpace(name) ? null : name.Trim();
        }

        private static string FileName(string name)
        {
            char[] invalid = Path.GetInvalidFileNameChars();
            return new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        }

        // What was saved, in the status line for a few seconds (#1315 rule 5; its look waits on #1289's gaps 4–5).
        private void ShowSaved(string words)
        {
            Saved = new StatusItem(SavedItemId, words, StatusTone.Neutral);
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

        /// <summary>
        /// What one read of the tables gives the tab: the drawings the body shows, and what every sheet 2 of the read is made
        /// of, the schedule and the Settings it was built with (PileSchedule.Preferences, #1839), the title block, the notes, the
        /// parties, the revisions, the references and the version.
        /// </summary>
        private sealed class TabRead
        {
            internal TabRead(RebarXRead read, PileDrawings drawings)
            {
                PileInput input = read.Input;
                Read = read;
                Schedule = read.Schedule;
                Drawings = drawings;
                Notes = input.ProjectNotes;
                Parties = input.Parties;
                Revisions = input.Revisions;
                References = input.References;
                Version = read.Snapshot.Fingerprint;
                Name = input.SettingText(RebarXTables.ProjectName);
                // The values Settings has a column for; the legal owner, the client and the drawing number's prefix are blank
                // until their columns come (#1323), and the status is a new project's.
                Title = new TitleBlock("", Name, "", input.SettingText(RebarXTables.DrawnBy), input.SettingText(RebarXTables.CheckedBy),
                                       input.SettingText(RebarXTables.ApprovedBy), TitleBlock.DefaultStatus, "", null);
            }

            // What the core made of the tables, which the warnings page is made of (#1839).
            internal RebarXRead Read { get; }
            internal PileSchedule Schedule { get; }
            internal PileDrawings Drawings { get; }
            internal IReadOnlyList<string> Notes { get; }
            internal IReadOnlyList<Party> Parties { get; }
            internal IReadOnlyList<Revision> Revisions { get; }
            internal IReadOnlyList<Reference> References { get; }
            internal string Version { get; }
            internal string Name { get; }
            internal TitleBlock Title { get; }

            // Why each drawn type with no sheet has none, once an export asked (RebarXDrawingTab.NoSheets).
            internal IReadOnlyDictionary<string, string> NoSheets { get; set; }

            // Recorded by Compose for this read only, once per mark even after repeated previews.
            internal Dictionary<string, string> ScaleWarnings { get; } = new Dictionary<string, string>(PileMarks.Comparer);

            // The type the tab shows first: the first PileDrawings.Draw draws, by its own rule, that has a cage, or else the first.
            internal string FirstDrawn => (Drawings.Types.FirstOrDefault(t => !WaitsForItsCage(t.Mark)) ?? Drawings.Types.FirstOrDefault())?.Mark;

            /// <summary>Whether a type has no zone in any table yet (#1886).</summary>
            internal bool WaitsForItsCage(string mark) => Schedule.Types.FirstOrDefault(t => PileMarks.Comparer.Equals(t.Mark, mark))?.Zones.Count == 0;
        }

        internal static string SectionCaption(PileSectionDrawing section, string mark) =>
            "Section " + section.Cut.Letter + ", " + mark + (section.Cut.AtLap ? ", at lap" : "");
    }
}

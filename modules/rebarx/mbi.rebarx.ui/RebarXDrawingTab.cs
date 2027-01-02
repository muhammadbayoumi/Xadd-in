using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.window;
using mbi.rebarx.pages;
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
    /// The tab also holds the elevation sheet of the chosen type (#1315, #1106 T6d): its view picker shows the sheet in place of the
    /// elevation and sections, and <see cref="Export"/>, the split the pages that open with the tab give, has it written as a
    /// PDF, or as a DWG with a DXF beside it, where the save dialog says. The export itself is <see cref="RebarXExport"/>'s,
    /// which has no window and is asked for the type the tab shows; the tab keeps what it shows of it: the "Saved" item.
    /// </para>
    /// </summary>
    internal sealed class RebarXDrawingTab : IDisposable
    {
        internal const string TabId = RebarXTabs.DrawingId;
        internal const string TabTitle = RebarXTabs.DrawingTitle;

        /// <summary>The accessible name of the list of the drawn types' marks.</summary>
        internal const string PickerName = PileDrawingBodies.PickerName;

        // The sheet's canvas: as high as the elevation's, so the A1 shows whole across the pane. The session's own value.
        private const int SheetHeightDip = 480;
        // A sheet's canvas while it says why there is no sheet (#1748): room for the sentence on four lines, and short enough
        // to be whole in the smallest window's pane. This session's own value, from the gallery's 600 x 400 picture.
        internal const int NoSheetHeightDip = 120;

        /// <summary>The accessible name of the group of the tab's views.</summary>
        internal const string ViewPickerName = "View";
        internal const string DrawingsView = PileDrawingBodies.DrawingsView;

        /// <summary>The status item that says a file was saved, shown for <see cref="SavedShownMs"/>.</summary>
        internal const string SavedItemId = "rebarx.saved";
        private const int SavedShownMs = 4000;

        private readonly IShellContext _context;
        private readonly mbi.platform.projects.IResultWorkbook _results;
        private readonly IContentHasher _hasher;
        // The host can supply its dialogs after the tab is built. Take them when the button is used.
        private ISheetExport Exporter => new RebarXExport(_context?.Dialogs, _context?.Log,
            () => _context.ValidationScheduler(), workbook: _results, hasher: _hasher, ui: _context?.Dispatcher);
        private bool _disposed;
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
        // The tab's first two views, which every type has, under the list of types (the session's own form: a ComboBox
        // hides all but one), and the sheet's canvas, made the first time the sheet is shown.
        private RadioButton _drawingsChoice;
        private RadioButton _sheetChoice;
        private DrawingCanvas _sheetCanvas;
        // The views' group, and in it the sections sheet's view while the type shown has a sections sheet (#1521).
        private FlowLayoutPanel _views;
        private readonly List<RadioButton> _layoutChoices = new List<RadioButton>();
        private readonly List<RadioButton> _moreSections = new List<RadioButton>();
        private RadioButton _sectionsChoice, _scheduleChoice, _listsChoice;

        // The tables read now, the content's; and what the content does when the status line changes.
        private readonly Func<IReadOnlyDictionary<TableSchema, ReadResult>> _reads;
        private readonly Action _statusChanged;
        // What the reads last asked of give the tab (Current): the split asks whether it can act each time the window redraws,
        // and the body is filled at each Recognize, from the one read.
        private IReadOnlyDictionary<TableSchema, ReadResult> _readOf;
        private RebarXSheets _read;
        // The timer that takes "Saved …" from the status line again.
        private IDisposable _savedTimer;

        /// <summary>
        /// Makes the tab's maker. <paramref name="context"/> makes the canvases; <paramref name="core"/> gives what the core
        /// makes of a reads, the one read the content shares with its result columns (<see cref="RebarXReads.ReadOf"/>:
        /// snapshot, input and schedule, as Calculate reads them), and where it gives none nothing is drawn.
        /// <paramref name="reads"/> gives the tables read now, which the export writes the sheet of;
        /// <paramref name="statusChanged"/> is called when <see cref="Saved"/> changes. Either may be null, and the export
        /// then has no sheet, or the line no signal.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="core"/> is null.</exception>
        internal RebarXDrawingTab(IShellContext context, Func<IReadOnlyDictionary<TableSchema, ReadResult>, RebarXRead> core,
                                  Func<IReadOnlyDictionary<TableSchema, ReadResult>> reads = null, Action statusChanged = null,
                                  mbi.platform.projects.IResultWorkbook results = null, IContentHasher hasher = null)
        {
            _context = context;
            _results = results;
            _hasher = hasher;
            _core = core ?? throw new ArgumentNullException(nameof(core));
            _reads = reads;
            _statusChanged = statusChanged;
        }

        internal SheetExport Folder { get; } = new SheetExport();

        internal PageAction Export => Folder.Menu(ChosenMark(), Current(ReadsShown())?.Schedule.Types.Count > 1,
            () => !_disposed, HasSheet, () => HasSheet() || Folder.Any(Current(ReadsShown()), RebarXExport.CanExport),
            WhyNoExport, Run, (all, token) =>
            {
                Exporting?.Invoke();
                string mark = ChosenMark();
                _savedTimer?.Dispose();
                return Folder.Write(Exporter, Current(ReadsShown()), all ? null : mark,
                    System.IO.Path.GetFileNameWithoutExtension(_context?.Workbook?.DisplayName), token, text =>
                    {
                        if (_disposed) return;
                        Saved = text == null ? null : new StatusItem(SavedItemId, text);
                        _statusChanged?.Invoke();
                    }, () => _context?.Redraw());
            });

        /// <summary>
        /// Opens the issues that stop a pile type, by its mark (#1439): what a press on its "Not drawn" line does. Null, where
        /// RebarX's tables are not checked, leaves the lines words alone. Set before the body is made.
        /// </summary>
        internal Action<string> ShowWhatStops { get; set; }

        /// <summary>Called first by an export: the new row being typed is judged in full, as the files say what is wrong (#1916).</summary>
        internal Action Exporting { get; set; }

        /// <summary>The status line's item that says which file was saved last, for a few seconds after; null otherwise.</summary>
        internal StatusItem Saved { get; private set; }

        /// <summary>
        /// Stops the timer of <see cref="Saved"/>, and says the window is gone: an export still to write after its dialog
        /// then writes nothing (<see cref="Run"/>, its <c>alive</c>).
        /// </summary>
        public void Dispose()
        {
            _disposed = true;
            Folder.Cancel();
            _savedTimer?.Dispose();
            _savedTimer = null;
        }

        /// <summary>The tab's body, filled from <paramref name="reads"/>; the window owns it.</summary>
        internal Control CreateBody(IReadOnlyDictionary<TableSchema, ReadResult> reads)
        {
            if (_context == null) throw new InvalidOperationException("RebarX makes its drawings only in a window.");
            RebarXExport.DrawingShown(_context.ValidationScheduler());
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

        // What the reads give the tab, read once for each reads (RebarXSheets.Of): the body's drawings and the export's sheets
        // are both made of it. A new reads, or one forgotten (Refill), forgets the sheet made of the old. Null where
        // RebarXSheets.Of is, or where it failed, which is logged once.
        private RebarXSheets Current(IReadOnlyDictionary<TableSchema, ReadResult> reads)
        {
            if (reads == null) return null;
            if (ReferenceEquals(reads, _readOf)) return _read;
            _readOf = reads;
            _read = null;
            try
            {
                _read = RebarXSheets.Of(_core(reads), _context?.Log);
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
            bool keepSchedule = _scheduleChoice?.Checked == true;
            bool keepLists = _listsChoice?.Checked == true;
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
                _moreSections.Clear();
                _layoutChoices.Clear();
                _scheduleChoice = null;
                _listsChoice = null;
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
                var project = Current(reads);
                if (project != null && project.LayoutPages.Any())
                {
                    foreach (int n in project.LayoutPages)
                        Canvas(project.LayoutView(n), SheetHeightDip).Scene = SheetScene.Of(project.LayoutSheet(n));
                    return;
                }
                // A table that the reads do not hold was not asked for, so it refused nothing.
                string empty = drawings == null && reads != null
                    ? RebarXWords.Unread(schema => reads.TryGetValue(schema, out ReadResult read) ? read : ReadResult.Fail(WriteOutcome.Missing, null))
                    : DrawingCanvas.EmptyText;
                Stack(new Label { Text = empty, Dock = DockStyle.Fill, TextAlign = System.Drawing.ContentAlignment.MiddleCenter });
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

            Stack(views ?? Views(keepSheet || keepSections || keepSchedule || keepLists));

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
            if (_elevation == null) _elevation = Canvas(ElevationCaption(chosen.Mark), PileDrawingBodies.ElevationHeightDip);
            Show(chosen);
            // Views made again show the sections sheet again where the type kept has one, else its elevation sheet. Views kept hold
            // what was checked, and OptionalView keeps or takes away their sections sheet's view (#1574).
            if (views == null && keepSections && _sectionsChoice != null) _sectionsChoice.Checked = true;
            if (views == null && keepSchedule && _scheduleChoice != null) _scheduleChoice.Checked = true;
            if (views == null && keepLists && _listsChoice != null) _listsChoice.Checked = true;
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
                : new Control[] { _drawingsChoice, _sheetChoice, _sectionsChoice, _scheduleChoice, _listsChoice }.Concat(_moreSections).Concat(_layoutChoices).Where(view => InBody(view?.Parent))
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
            _statusChanged?.Invoke();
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
                string words = PileDrawingBodies.NotDrawnText(type);
                return _notDrawn.FirstOrDefault(line => InBody(line) && line.Text == words) ?? NotDrawnLine(type, words);
            }).ToArray();
        }

        private Label NotDrawnLine(PileLeftOut type, string words)
        {
            Label line = null;
            if (PileDrawingBodies.HasIssues(type) && ShowWhatStops != null)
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
        // type that has one (OptionalView).
        private Control Views(bool sheet)
        {
            var views = new FlowLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false,
                AccessibleName = ViewPickerName, AccessibleRole = AccessibleRole.Grouping,
            };
            _drawingsChoice = new RadioButton { Text = DrawingsView, AutoSize = true, Checked = !sheet };
            _sheetChoice = new RadioButton { Text = "Elevation sheet", AutoSize = true, Checked = sheet };
            views.Controls.Add(_drawingsChoice);
            views.Controls.Add(_sheetChoice);
            RadioButton drawings = _drawingsChoice, sheet2 = _sheetChoice;
            drawings.CheckedChanged += (sender, e) => Picked(drawings);
            sheet2.CheckedChanged += (sender, e) => Picked(sheet2);
            _views = views;
            return views;
        }

        // Keep the same button when the lists sheet changes number between types.
        private void OptionalView(ref RadioButton button, string title)
        {
            if (_views == null) return;
            if (title != null && button == null)
            {
                var choice = new RadioButton { Text = title, AutoSize = true };
                _views.Controls.Add(choice);
                choice.CheckedChanged += (sender, e) => Picked(choice);
                button = choice;
            }
            else if (title != null) button.Text = title;
            else if (button != null)
            {
                RadioButton gone = button;
                bool shown = gone.Checked;
                button = null;
                _views.Controls.Remove(gone);
                gone.Dispose();
                if (shown) _sheetChoice.Checked = true;
            }
        }

        // One view checked: the others are unchecked, as a group does, and the view shown.
        private void Picked(RadioButton picked)
        {
            if (!picked.Checked) return;
            foreach (RadioButton other in new[] { _drawingsChoice, _sheetChoice, _sectionsChoice, _scheduleChoice, _listsChoice }.Concat(_moreSections).Concat(_layoutChoices))
                if (other != null && other != picked) other.Checked = false;
            ShowView();
            if (_shownMark != null && !RebarXExport.CanExport(Current(ReadsShown()), _shownMark)) _context?.Redraw();
        }

        // The type chosen in the list, drawn. When the export can act on one type and not on the other, or is off for another
        // reason (#1748), the window redraws, so the split follows the type: it acts only on a type with a sheet.
        private void Choose()
        {
            if (_drawings == null || _picker == null || _picker.SelectedIndex < 0) return;
            Show(_drawings.Types[_picker.SelectedIndex]);
            _statusChanged?.Invoke();
        }

        // The view chosen: the elevation and the sections, or in their place the chosen type's elevation sheet, or its sections sheet,
        // on the sheet's canvas, capped for paper (a sheet's world unit is the millimetre, #1167 -7902199164; #1306 item 2). A
        // type with no such sheet says so there, and why (RebarXSheets.NoSheetText, #1748).
        private void ShowView()
        {
            if (_sheetChoice == null || _elevation == null) return;
            int page = _moreSections.FindIndex(b => b.Checked) + 1;
            bool sections = page > 0 || _sectionsChoice != null && _sectionsChoice.Checked;
            bool schedule = _scheduleChoice?.Checked == true;
            bool lists = _listsChoice?.Checked == true;
            int layout = _layoutChoices.FindIndex(b => b.Checked) + 1;
            bool sheet = layout > 0 || _sheetChoice.Checked || sections || schedule || lists;
            _elevation.Visible = !sheet;
            foreach (DrawingCanvas section in _sections) section.Visible = !sheet;
            if (!sheet)
            {
                if (_sheetCanvas != null) _sheetCanvas.Visible = false;
                return;
            }
            string view = layout > 0 ? _layoutChoices[layout - 1].Text : lists ? _listsChoice.Text : schedule ? _scheduleChoice.Text : page > 0 ? _moreSections[page - 1].Text : sections ? _sectionsChoice.Text : _sheetChoice.Text;
            string caption = view + ", " + _shownMark;
            if (_sheetCanvas == null) _sheetCanvas = Canvas(caption, SheetHeightDip);
            else if (_failed.Contains(_sheetCanvas)) _sheetCanvas = Remade(_sheetCanvas, SheetHeightDip);
            _sheetCanvas.MostScaleDipPerUnit = DrawingCanvas.MostScaleDipPerMillimetre;
            _sheetCanvas.AccessibleName = caption;
            _sheetCanvas.Visible = true;
            string none = null;
            Sheet shown = layout > 0 ? Current(ReadsShown()).LayoutSheet(layout) : lists ? Current(ReadsShown()).ListsSheetOf(_shownMark, out none)
                : schedule ? Current(ReadsShown()).ScheduleSheetOf(_shownMark, out none)
                : page > 0 ? Current(ReadsShown()).SectionsSheetOf(_shownMark, out none, page)
                : sections ? SectionsSheetOf(_shownMark, out none) : SheetOf(_shownMark, out none);
            Scene scene = null;
            try
            {
                if (shown != null) scene = SheetScene.Of(shown);
            }
            catch (InvalidOperationException ex)
            {
                _context?.Log?.Warning("RebarX could not show " + view + " for " + LocationOf(_shownMark)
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
            if (_failed.Contains(_elevation)) _elevation = Remade(_elevation, PileDrawingBodies.ElevationHeightDip);
            for (int i = 0; i < _sections.Count; i++)
                if (_failed.Contains(_sections[i])) _sections[i] = Remade(_sections[i], PileDrawingBodies.SectionHeightDip);
            var elevation = PileDrawingBodies.Elevation(type);
            _elevation.AccessibleName = elevation.Caption;
            _elevation.ArrangeAnnotations = elevation.Layout;
            _elevation.Scene = elevation.Scene;
            if (_sections.Count != type.Sections.Count)
            {
                foreach (DrawingCanvas old in _sections) old.Dispose();
                _sections.Clear();
                foreach (PileSectionDrawing section in type.Sections)
                    _sections.Add(Canvas(SectionCaption(section, type.Mark), PileDrawingBodies.SectionHeightDip));
            }
            for (int i = 0; i < type.Sections.Count; i++)
            {
                _sections[i].AccessibleName = SectionCaption(type.Sections[i], type.Mark);
                _sections[i].Scene = type.Sections[i].Scene;
            }
            var project = Current(ReadsShown());
            _sheetChoice.Text = project?.ElevationTitle(type.Mark) ?? "Elevation sheet";
            OptionalView(ref _sectionsChoice, NeedsSectionsSheet(type.Mark) ? project?.SectionsView(type.Mark) : null);
            int more = Math.Max(0, (project?.SectionPages(type.Mark) ?? 0) - 1);
            while (_moreSections.Count > more)
            {
                var gone = _moreSections.Last();
                _moreSections.RemoveAt(_moreSections.Count - 1);
                OptionalView(ref gone, null);
            }
            for (int i = 0; i < more; i++)
            {
                RadioButton button = i < _moreSections.Count ? _moreSections[i] : null;
                OptionalView(ref button, project.SectionsView(type.Mark, i + 1));
                if (i == _moreSections.Count) _moreSections.Add(button);
            }
            OptionalView(ref _scheduleChoice, project?.ScheduleSheetView(type.Mark));
            OptionalView(ref _listsChoice, project?.ListsSheetView(type.Mark));
            // A newly added sections view goes before the schedule, both on screen and for the keyboard.
            while (_layoutChoices.Count > (project?.Numbers.Layout.Count ?? 0))
            {
                var gone = _layoutChoices.Last();
                _layoutChoices.RemoveAt(_layoutChoices.Count - 1);
                OptionalView(ref gone, null);
            }
            if (project != null && _views != null)
                foreach (int n in project.LayoutPages)
                {
                    RadioButton button = n <= _layoutChoices.Count ? _layoutChoices[n - 1] : null;
                    OptionalView(ref button, project.LayoutView(n));
                    if (n > _layoutChoices.Count) _layoutChoices.Add(button);
                    _views.Controls.SetChildIndex(button, n);
                }
            if (_views != null)
            {
                int index = 1 + _layoutChoices.Count;
                _views.Controls.SetChildIndex(_sheetChoice, index++);
                if (_sectionsChoice != null) _views.Controls.SetChildIndex(_sectionsChoice, index++);
                foreach (var section in _moreSections) _views.Controls.SetChildIndex(section, index++);
                for (int i = 0; i < _views.Controls.Count; i++) _views.Controls[i].TabIndex = i;
            }
            ShowView();
        }

        // Where a type stands in its table, for the log, which never holds a name the user typed.
        private string LocationOf(string mark) => Current(ReadsShown())?.LocationOf(mark) ?? "a pile type";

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
                // The canvas sends the user to the Log Viewer: the type's row and the exception's type, never its message.
                _context?.Log?.Warning("RebarX could not draw " + LocationOf(_shownMark) + " (" + e.GetType().Name + ").");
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

        internal static string ElevationCaption(string mark) => PileDrawingBodies.ElevationCaption(mark);

        // ---- the elevation sheet and its export (#1315) ----

        // Why the export is off for the chosen type (RebarXExport.WhyNot): the reason of the first of its sheets that does not
        // compose, as it writes them together or not at all. Null, the window's own words, where the reads are not usable.
        private string WhyNoExport() => Exporter.WhyNot(Current(ReadsShown()), ChosenMark());

        // Whether the chosen type's sheets compose: the split's condition. The export writes all of a type's sheets together.
        private bool HasSheet() => RebarXExport.CanExport(Current(ReadsShown()), ChosenMark());

        // Whether the type of the mark has a sections sheet (RebarXSheet3.Needed): false where the reads are not usable.
        private bool NeedsSectionsSheet(string mark)
        {
            return Current(ReadsShown())?.NeedsSectionsSheet(mark) == true;
        }

        // The type the export writes: the one the tab shows, or before the tab was made, the first the tab would show.
        private string ChosenMark()
        {
            string picked = _picker != null && !_picker.IsDisposed ? _picker.SelectedItem as string : null;
            if (picked != null && _layoutChoices.Any(b => b.Checked) && !RebarXExport.CanExport(Current(ReadsShown()), picked))
                return null;
            if (picked != null) return picked;
            return Current(ReadsShown())?.FirstDrawn;
        }

        // The chosen type's elevation sheet and, where it has none, the reason (RebarXSheets.SheetOf); null for both where the reads
        // are not usable.
        private Sheet SheetOf(string mark, out string noSheet)
        {
            noSheet = null;
            return Current(ReadsShown())?.SheetOf(mark, out noSheet);
        }

        // The chosen type's sections sheet (#1521) and, where it needs one and has none, the reason
        // (RebarXSheets.SectionsSheetOf); null for both where the reads are not usable.
        private Sheet SectionsSheetOf(string mark, out string noSheet)
        {
            noSheet = null;
            return Current(ReadsShown())?.SectionsSheetOf(mark, out noSheet);
        }

        // An export's press, from the tab's button: the export, which has no window (RebarXExport), asks where to save and
        // writes the chosen type's sheets there, with the project's warnings page beside them (#1839), of the read the tab
        // shows. What was saved is said in the status line, which is the tab's; nothing is said in a dialog, save a write that
        // failed, and the export shows that itself.
        private void Run(bool cad)
        {
            Exporting?.Invoke();
            string saved = Exporter.Run(cad, Current(ReadsShown()), ChosenMark(),
                System.IO.Path.GetFileNameWithoutExtension(_context?.Workbook?.DisplayName), () => !_disposed);
            if (saved != null) ShowSaved(saved);
        }

        // What was saved, in the status line for a few seconds (#1315 rule 5; its look waits on #1289's gaps 4–5).
        private void ShowSaved(string words)
        {
            Saved = new StatusItem(SavedItemId, words, StatusTone.Neutral);
            _statusChanged?.Invoke();
            // A second export begins the time anew.
            _savedTimer?.Dispose();
            _savedTimer = Exporter.After(SavedShownMs, () =>
            {
                Saved = null;
                _statusChanged?.Invoke();
            });
        }

        internal static string SectionCaption(PileSectionDrawing section, string mark) =>
            PileDrawingBodies.SectionCaption(section, mark);
    }
}

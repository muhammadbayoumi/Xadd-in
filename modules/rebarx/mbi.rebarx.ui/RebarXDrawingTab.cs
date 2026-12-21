using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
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
    /// </summary>
    internal sealed class RebarXDrawingTab
    {
        internal const string TabId = "rebarx.drawing";
        internal const string TabTitle = "Drawing";

        /// <summary>The accessible name of the list of the drawn types' marks.</summary>
        internal const string PickerName = "Pile type";

        // The canvases' heights, in device-independent pixels: the elevation is the tallest, as a pile is long and narrow; the
        // body scrolls when they do not fit. The session's own values (no design gives them).
        private const int ElevationHeightDip = 480;
        private const int SectionHeightDip = 240;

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

        /// <summary>
        /// Makes the tab's maker. <paramref name="context"/> makes the canvases; <paramref name="hasher"/> builds the snapshot
        /// the drawings are read from, as Calculate's, and where the host gives none nothing is drawn.
        /// </summary>
        internal RebarXDrawingTab(IShellContext context, IContentHasher hasher)
        {
            _context = context;
            _hasher = hasher;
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
            _picker = null;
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

            int index = keepMark == null ? -1 : _picker.Items.IndexOf(keepMark);
            PileTypeDrawing chosen = drawings.Types[Math.Max(0, index)];
            _elevation = Canvas(ElevationCaption(chosen.Mark), ElevationHeightDip);
            Show(chosen);
            _picker.SelectedIndex = Math.Max(0, index);
            _picker.SelectedIndexChanged += (sender, e) => Choose();
        }

        // The type chosen in the list, drawn.
        private void Choose()
        {
            if (_drawings == null || _picker == null || _picker.SelectedIndex < 0) return;
            Show(_drawings.Types[_picker.SelectedIndex]);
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

        internal static string SectionCaption(PileSectionDrawing section, string mark) => "Section " + section.Cut.Letter + ", " + mark;
    }
}

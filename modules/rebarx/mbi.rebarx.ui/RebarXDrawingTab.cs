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
        private Panel _body;
        private ComboBox _picker;
        private DrawingCanvas _elevation;
        private readonly List<DrawingCanvas> _sections = new List<DrawingCanvas>();
        private PileDrawings _drawings;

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
            var body = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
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
        /// Null when a table was refused (Busy, Locked, Failed, as <see cref="RebarXCalculate.CanRun"/> stops a press for), or
        /// when there is no hasher to build the snapshot with.
        /// </summary>
        internal static PileDrawings Drawings(IReadOnlyDictionary<TableSchema, ReadResult> reads, IContentHasher hasher)
        {
            if (reads == null || hasher == null) return null;
            if (!reads.Values.All(read => read.Found || read.Outcome == WriteOutcome.Missing)) return null;
            var snapshot = new WorkbookSnapshot(reads.Values.Where(read => read.Found).Select(read => read.Snapshot), 0, hasher);
            PileSchedule schedule = PileSchedule.Build(PileInput.Read(snapshot).Project);
            return PileDrawings.Draw(schedule, RebarXModule.Version.ToString());
        }

        // Replaces what the body holds with the drawings of the reads: the list, what is left out, and the chosen type's
        // canvases; or the one label that says nothing can be drawn.
        private void Fill(IReadOnlyDictionary<TableSchema, ReadResult> reads, string keepMark)
        {
            foreach (Control old in _body.Controls.Cast<Control>().ToArray()) old.Dispose();
            _picker = null;
            _elevation = null;
            _sections.Clear();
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

        // Sets the canvases' scenes and names to the type's, making the section canvases again when their count differs.
        private void Show(PileTypeDrawing type)
        {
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

        private DrawingCanvas Canvas(string caption, int heightDip)
        {
            DrawingCanvas canvas = _context.CreateCanvas(caption);
            int dpi = canvas.Dpi > 0 ? canvas.Dpi : 96;
            canvas.Dock = DockStyle.Top;
            canvas.Height = heightDip * dpi / 96;
            Stack(canvas);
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

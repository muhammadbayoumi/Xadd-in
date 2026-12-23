using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbi.platform.hosting;

namespace mbi.platform.window
{
    /// <summary>
    /// A choice's list box in the pack's colours (#1721, #1887): the open list's rows, the current one in the selection's fill,
    /// and the arrow's button in the same fill, where Windows draws both in its blue. A contrast theme keeps Windows' own. The
    /// text selected inside the box stays Windows' blue: its edit field draws it and takes no colour for it.
    /// </summary>
    internal sealed class ChoiceBoxColours : NativeWindow
    {
        private static readonly ConditionalWeakTable<TableChoiceBox, ChoiceBoxColours> Coloured = new ConditionalWeakTable<TableChoiceBox, ChoiceBoxColours>();

        private readonly TableChoiceBox _box;
        private TableEditorColours _colours;
        private int _dpi;

        private ChoiceBoxColours(TableChoiceBox box)
        {
            _box = box;
            box.DrawItem += (s, e) => DrawRow(e);
            box.HandleCreated += (s, e) => AssignHandle(box.Handle);
            box.HandleDestroyed += (s, e) => ReleaseHandle();
            if (box.IsHandleCreated) AssignHandle(box.Handle);
        }

        /// <summary>Colours the box, or colours it anew: Windows reuses one box for every choice of a grid.</summary>
        internal static void Apply(TableChoiceBox box, TableEditorColours colours, int dpi)
        {
            ChoiceBoxColours own = Coloured.GetValue(box, b => new ChoiceBoxColours(b));
            own._colours = colours;
            own._dpi = dpi;
            DrawMode mode = colours.IsContrast ? DrawMode.Normal : DrawMode.OwnerDrawFixed;
            if (box.DrawMode != mode)
            {
                // The rows, and so the box, keep the height Windows gave them.
                int height = box.ItemHeight;
                box.DrawMode = mode;
                if (mode == DrawMode.OwnerDrawFixed) box.ItemHeight = height;
            }
            if (box.IsHandleCreated) box.Invalidate();
        }

        /// <summary>The arrow, in the middle of <paramref name="room"/>: a chevron, as Windows draws it.</summary>
        internal static void DrawArrow(Graphics graphics, Rectangle room, Color colour, int dpi)
        {
            float half = DpiScale.ToPixels(4, dpi), x = room.X + room.Width / 2f, y = room.Y + room.Height / 2f;
            SmoothingMode before = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(colour, Math.Max(1f, dpi / 96f)))
                graphics.DrawLines(pen, new[] { new PointF(x - half, y - half / 2), new PointF(x, y + half / 2), new PointF(x + half, y - half / 2) });
            graphics.SmoothingMode = before;
        }

        private void DrawRow(DrawItemEventArgs e)
        {
            // Windows asks for the edit field's row too in a fixed list; this box's edit field draws itself.
            if (e.Index < 0 || (e.State & DrawItemState.ComboBoxEdit) != 0) return;
            bool current = (e.State & DrawItemState.Selected) != 0;
            using (var ground = new SolidBrush(current ? _colours.SelectionFill ?? SystemColors.Highlight : _colours.Background))
                e.Graphics.FillRectangle(ground, e.Bounds);
            TextRenderer.DrawText(e.Graphics, _box.GetItemText(_box.Items[e.Index]), e.Font, e.Bounds, _colours.Foreground,
                                  TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg != WM_PAINT || _colours == null || _colours.IsContrast)
            {
                base.WndProc(ref m);
                return;
            }
            base.WndProc(ref m);
            // Over the button Windows has just drawn, in this same paint.
            Rectangle room = Button();
            if (room.IsEmpty) return;
            using (Graphics graphics = Graphics.FromHwnd(Handle))
            using (var ground = new SolidBrush(_colours.SelectionFill ?? _colours.Background))
            {
                graphics.FillRectangle(ground, room);
                DrawArrow(graphics, room, _colours.Foreground, _dpi);
            }
        }

        // The arrow's button, as Windows answers CB_GETCOMBOBOXINFO, by the same managed way the box asks for its list.
        private Rectangle Button()
        {
            int size = Marshal.SizeOf(typeof(ComboBoxInfo));
            IntPtr at = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(new ComboBoxInfo { Size = size }, at, false);
                Message m = Message.Create(Handle, CB_GETCOMBOBOXINFO, IntPtr.Zero, at);
                DefWndProc(ref m);
                if (m.Result == IntPtr.Zero) return Rectangle.Empty;
                Edges button = ((ComboBoxInfo)Marshal.PtrToStructure(at, typeof(ComboBoxInfo))).Button;
                return Rectangle.FromLTRB(button.Left, button.Top, button.Right, button.Bottom);
            }
            finally
            {
                Marshal.FreeHGlobal(at);
            }
        }

        private const int WM_PAINT = 0x000F;
        private const int CB_GETCOMBOBOXINFO = 0x0164;

        [StructLayout(LayoutKind.Sequential)]
        private struct Edges
        {
            public int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ComboBoxInfo
        {
            public int Size;
            public Edges Item, Button;
            public int ButtonState;
            public IntPtr Combo, Edit, List;
        }
    }
}

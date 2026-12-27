using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Windows.Forms.VisualStyles;

namespace mbi.platform.window
{
    /// <summary>
    /// A text cell of the <see cref="TableEditor"/>: Windows' own, its error glyph laid out where the editor draws it, in
    /// the room its column keeps (#147 S2, S6, S8), so the glyph's tooltip shows over the glyph.
    /// </summary>
    internal sealed class TableTextCell : DataGridViewTextBoxCell
    {
        protected override void Paint(Graphics graphics, Rectangle clipBounds, Rectangle cellBounds, int rowIndex,
                                      DataGridViewElementStates cellState, object value, object formattedValue, string errorText,
                                      DataGridViewCellStyle cellStyle, DataGridViewAdvancedBorderStyle advancedBorderStyle,
                                      DataGridViewPaintParts paintParts)
        {
            if ((paintParts & DataGridViewPaintParts.ContentForeground) != 0 && DataGridView is TableEditor editor
                && formattedValue is string text && rowIndex >= 0)
                formattedValue = editor.KeyForPaint(this, text, cellStyle);
            base.Paint(graphics, clipBounds, cellBounds, rowIndex, cellState, value, formattedValue, errorText, cellStyle,
                       advancedBorderStyle, paintParts);
        }

        /// <inheritdoc cref="TableCellWords.Shown"/>
        protected override object GetFormattedValue(object value, int rowIndex, ref DataGridViewCellStyle cellStyle,
                                                    TypeConverter valueTypeConverter, TypeConverter formattedValueTypeConverter,
                                                    DataGridViewDataErrorContexts context) =>
            TableCellWords.Shown(base.GetFormattedValue(value, rowIndex, ref cellStyle, valueTypeConverter, formattedValueTypeConverter, context),
                                 cellStyle, context);

        protected override Rectangle GetErrorIconBounds(Graphics graphics, DataGridViewCellStyle cellStyle, int rowIndex)
        {
            var editor = DataGridView as TableEditor;
            Rectangle icon = base.GetErrorIconBounds(graphics, editor == null || rowIndex < 0 ? cellStyle : editor.GlyphStyle(cellStyle), rowIndex);
            return editor == null ? icon : editor.SignBounds(icon);
        }

        /// <summary>The typing box stands inside the selection's ring (<see cref="RingRoom"/>, #1887).</summary>
        public override void PositionEditingControl(bool setLocation, bool setSize, Rectangle cellBounds, Rectangle cellClip,
                                                    DataGridViewCellStyle cellStyle, bool singleVerticalBorderAdded,
                                                    bool singleHorizontalBorderAdded, bool isFirstDisplayedColumn, bool isFirstDisplayedRow)
        {
            RingRoom.Take((DataGridView as TableEditor)?.RingRoomOf(this) ?? Padding.Empty, ref cellBounds, ref cellClip, ref cellStyle);
            base.PositionEditingControl(setLocation, setSize, cellBounds, cellClip, cellStyle, singleVerticalBorderAdded,
                                        singleHorizontalBorderAdded, isFirstDisplayedColumn, isFirstDisplayedRow);
        }

        protected override AccessibleObject CreateAccessibilityInstance() => new Accessible(this);

        /// <summary>The cell to a screen reader: "Easting, A-02", what it says besides its value, and its value as shown.</summary>
        private sealed class Accessible : DataGridViewTextBoxCellAccessibleObject
        {
            public Accessible(DataGridViewCell owner) : base(owner)
            {
            }

            public override string Name => TableCellWords.Name(Owner) ?? base.Name;

            public override string Description => TableCellWords.Description(Owner) ?? base.Description;

            public override string Help => TableCellWords.Description(Owner) ?? base.Help;

            public override string Value
            {
                get => TableCellWords.Value(Owner) ?? base.Value;
                set { } // changes nothing: see TableCellWords.Value
            }
        }
    }

    /// <summary>The room a selected cell's ring takes from the box a value is typed in (#1887).</summary>
    internal static class RingRoom
    {
        /// <summary>
        /// Takes <paramref name="room"/> off the cell the box is laid out in, and off the style's padding, so that the typed
        /// value stands where the cell shows it.
        /// </summary>
        internal static void Take(Padding room, ref Rectangle cell, ref Rectangle clip, ref DataGridViewCellStyle style)
        {
            if (room == Padding.Empty) return;
            cell = new Rectangle(cell.X + room.Left, cell.Y + room.Top, Math.Max(0, cell.Width - room.Horizontal), Math.Max(0, cell.Height - room.Vertical));
            clip = Rectangle.Intersect(clip, cell);
            Padding old = style.Padding;
            style = new DataGridViewCellStyle(style)
            {
                Padding = new Padding(Math.Max(0, old.Left - room.Left), Math.Max(0, old.Top - room.Top),
                                      Math.Max(0, old.Right - room.Right), Math.Max(0, old.Bottom - room.Bottom))
            };
        }
    }

    /// <summary>The words the editor's cells give a screen reader, read from the editor that holds them (#147 N11, item 24).</summary>
    internal static class TableCellWords
    {
        /// <summary>The cell's name, "Easting, A-02", or <c>null</c> to keep Windows'.</summary>
        internal static string Name(DataGridViewCell cell) =>
            cell?.DataGridView is TableEditor editor ? editor.CellName(cell.ColumnIndex, cell.RowIndex) : null;

        /// <summary>What the cell says besides its value, or <c>null</c> to keep Windows'.</summary>
        internal static string Description(DataGridViewCell cell) =>
            cell?.DataGridView is TableEditor editor ? editor.DescribeCell(cell.ColumnIndex, cell.RowIndex) : null;

        /// <summary>
        /// What the cell shows, a blank cell "", where Windows' own reads "(null)"; or <c>null</c> to keep Windows' (a cell
        /// outside a row). A value UI Automation sets changes nothing (the cells' empty setters): Windows' own would write
        /// it into the cell past the editor's checks (no parse, no validation, no commit), so Excel would never get it; a
        /// screen reader user edits through the editor, as anyone else does (F2 or typing).
        /// </summary>
        internal static string Value(DataGridViewCell cell) =>
            cell?.RowIndex >= 0 ? cell.FormattedValue as string ?? string.Empty : null;

        /// <summary>
        /// The value a cell shows, <paramref name="formatted"/>, with «↓» after an inherited one where it is drawn
        /// or measured (#1377 Q1 A). The mark is part of the words Windows draws, so the cell needs no drawing of its own
        /// (stage 5's re-check, reviewer A N2); copying, the start of an edit and UI Automation's value read the value
        /// with other contexts, so they take the value alone. <see cref="TableEditor"/>'s formatting leaves the value's
        /// kind on the style.
        /// </summary>
        internal static object Shown(object formatted, DataGridViewCellStyle style, DataGridViewDataErrorContexts context) =>
            formatted is string text && style?.Tag is ValueKind kind
            && (context & (DataGridViewDataErrorContexts.Display | DataGridViewDataErrorContexts.PreferredSize)) != 0
                ? text + ValueLook.MarkOf(kind)
                : formatted;
    }

    /// <summary>
    /// A row of the <see cref="TableEditor"/>: Windows' row, named to a screen reader by its key, where Windows' says "Row"
    /// and a zero-based index (#147 N11).
    /// </summary>
    internal sealed class TableGridRow : DataGridViewRow
    {
        protected override AccessibleObject CreateAccessibilityInstance() => new Accessible(this);

        private sealed class Accessible : DataGridViewRowAccessibleObject
        {
            public Accessible(DataGridViewRow owner) : base(owner)
            {
            }

            public override string Name => (Owner?.DataGridView as TableEditor)?.RowName(Owner.Index) ?? base.Name;
        }
    }

    /// <summary>A row's header, named by the row's key (#147 N11); it says its glyph's words (#147 items 4 and 11).</summary>
    internal sealed class TableRowHeaderCell : DataGridViewRowHeaderCell
    {
        protected override AccessibleObject CreateAccessibilityInstance() => new Accessible(this);

        private sealed class Accessible : DataGridViewRowHeaderCellAccessibleObject
        {
            public Accessible(DataGridViewRowHeaderCell owner) : base(owner)
            {
            }

            public override string Name => (Owner?.DataGridView as TableEditor)?.RowName(Owner.RowIndex) ?? base.Name;

            public override string Description => Glyph ?? base.Description;

            public override string Help => Glyph ?? base.Help;

            private string Glyph => string.IsNullOrEmpty(Owner?.OwningRow?.ErrorText) ? null : Owner.OwningRow.ErrorText;
        }
    }

    /// <summary>
    /// A column's header, which says its glyph's words, such as a column the sheet lacks; the × column's, which shows no
    /// words, is named "Delete" (#147 N13).
    /// </summary>
    internal sealed class TableColumnHeaderCell : DataGridViewColumnHeaderCell
    {
        protected override AccessibleObject CreateAccessibilityInstance() => new Accessible(this);

        private sealed class Accessible : DataGridViewColumnHeaderCellAccessibleObject
        {
            public Accessible(DataGridViewColumnHeaderCell owner) : base(owner)
            {
            }

            public override string Name => (Owner?.DataGridView as TableEditor)?.ColumnHeaderName(Owner.ColumnIndex) ?? base.Name;

            public override string Description => Glyph ?? base.Description;

            public override string Help => Glyph ?? base.Help;

            private string Glyph => string.IsNullOrEmpty(Owner?.ErrorText) ? null : Owner.ErrorText;
        }
    }

    /// <summary>
    /// A row's × (#147: «one × per row»): "Delete row" and the row's key to a screen reader (#147 item 3). Turned off by a
    /// rule, it is unavailable to UI Automation and says why; invoked anyway, the editor deletes nothing and says why.
    /// </summary>
    internal sealed class TableDeleteCell : DataGridViewButtonCell
    {
        protected override AccessibleObject CreateAccessibilityInstance() => new Accessible(this);

        private sealed class Accessible : DataGridViewButtonCellAccessibleObject
        {
            public Accessible(DataGridViewCell owner) : base(owner)
            {
            }

            private TableEditor Editor => Owner?.RowIndex >= 0 ? Owner.DataGridView as TableEditor : null;

            private string OffReason => Editor?.DeleteOffReason(Owner.RowIndex);

            public override string Name => Editor?.DeleteName(Owner.RowIndex) ?? base.Name;

            public override string Description => Editor == null ? base.Description : OffReason;

            public override string Help => Editor == null ? base.Help : OffReason;

            public override AccessibleStates State => OffReason != null ? base.State | AccessibleStates.Unavailable : base.State;

            public override string DefaultAction => OffReason != null ? string.Empty : base.DefaultAction;
        }
    }

    /// <summary>
    /// A choice cell of the <see cref="TableEditor"/>: Windows' combo box cell, its list the column's choices (#147 item 10;
    /// map row 7). It shows its value as the editor formats it, so a value that is no choice, as a read may give one, shows
    /// as text, where Windows' own cell would raise a data error.
    /// </summary>
    internal sealed class TableChoiceCell : DataGridViewComboBoxCell
    {
        public override Type EditType => typeof(TableChoiceBox);

        /// <summary>
        /// Where the editor draws the glyph, so its tooltip shows there (#147 S6): in the room the cell keeps (#147 round 8),
        /// or, on the current cell, left of Windows' drop-down arrow, where Windows lays it out (#147 S7).
        /// </summary>
        protected override Rectangle GetErrorIconBounds(Graphics graphics, DataGridViewCellStyle cellStyle, int rowIndex)
        {
            var editor = DataGridView as TableEditor;
            Rectangle icon = base.GetErrorIconBounds(graphics, editor == null || rowIndex < 0 ? cellStyle : editor.GlyphStyle(cellStyle), rowIndex);
            return editor == null ? icon : editor.SignBounds(icon);
        }

        /// <summary>The typing box stands inside the selection's ring (<see cref="RingRoom"/>, #1887).</summary>
        public override void PositionEditingControl(bool setLocation, bool setSize, Rectangle cellBounds, Rectangle cellClip,
                                                    DataGridViewCellStyle cellStyle, bool singleVerticalBorderAdded,
                                                    bool singleHorizontalBorderAdded, bool isFirstDisplayedColumn, bool isFirstDisplayedRow)
        {
            RingRoom.Take((DataGridView as TableEditor)?.RingRoomOf(this) ?? Padding.Empty, ref cellBounds, ref cellClip, ref cellStyle);
            base.PositionEditingControl(setLocation, setSize, cellBounds, cellClip, cellStyle, singleVerticalBorderAdded,
                                        singleHorizontalBorderAdded, isFirstDisplayedColumn, isFirstDisplayedRow);
        }

        /// <summary>Whether the cell shows Windows' drop-down arrow on the given row: always, or on the current cell only.</summary>
        internal bool ShowsDropDown(int rowIndex)
        {
            if (DisplayStyle == DataGridViewComboBoxDisplayStyle.Nothing) return false;
            if (!DisplayStyleForCurrentCellOnly) return true;
            return DataGridView != null && DataGridView.CurrentCellAddress == new Point(ColumnIndex, rowIndex);
        }

        /// <summary>
        /// Paints the cell. In a dark pack the closed box the current cell shows is the grid's own painting, which Windows'
        /// light combo theme would draw white (#974): the cell draws it in the face Windows gives its dark fields
        /// (<c>DarkMode_CFD::Combobox</c>, the class the editor's combo box takes through the host's seam), with the same
        /// layout: the arrow at the trailing end, the text and a glyph before it (#147 S7). Elsewhere Windows paints it.
        /// </summary>
        protected override void Paint(Graphics graphics, Rectangle clipBounds, Rectangle cellBounds, int rowIndex,
                                      DataGridViewElementStates cellState, object value, object formattedValue, string errorText,
                                      DataGridViewCellStyle cellStyle, DataGridViewAdvancedBorderStyle advancedBorderStyle,
                                      DataGridViewPaintParts paintParts)
        {
            var editor = DataGridView as TableEditor;
            VisualStyleRenderer face = editor != null && rowIndex >= 0 && editor.DarkNativeLook && !editor.IsCurrentCellInEditMode
                                       && ShowsDropDown(rowIndex) ? DarkField(ReadOnlyPart) : null;
            VisualStyleRenderer arrow = face == null ? null : DarkField(DropDownPart);
            if (arrow == null)
            {
                base.Paint(graphics, clipBounds, cellBounds, rowIndex, cellState, value, formattedValue, errorText, cellStyle,
                           advancedBorderStyle, paintParts);
                return;
            }

            const DataGridViewPaintParts own = DataGridViewPaintParts.ContentBackground | DataGridViewPaintParts.ContentForeground
                                               | DataGridViewPaintParts.ErrorIcon | DataGridViewPaintParts.Focus;
            base.Paint(graphics, clipBounds, cellBounds, rowIndex, cellState, value, formattedValue, errorText, cellStyle,
                       advancedBorderStyle, paintParts & ~own);

            Rectangle edges = BorderWidths(advancedBorderStyle);
            // Inside the padding, where Windows draws its own box and lays the editor out.
            Padding padding = cellStyle.Padding;
            var box = new Rectangle(cellBounds.X + edges.X + padding.Left, cellBounds.Y + edges.Y + padding.Top,
                                    cellBounds.Width - edges.X - edges.Width - padding.Horizontal,
                                    cellBounds.Height - edges.Y - edges.Height - padding.Vertical);
            if (box.Width <= 0 || box.Height <= 0) return;
            // Windows' own width for the cell's arrow (DataGridViewComboBoxCell), so the box keeps the light pack's layout.
            int arrowWidth = Math.Max(0, Math.Min(SystemInformation.HorizontalScrollBarThumbWidth, box.Width - 2 * ArrowMargin - 1));
            var arrowBox = new Rectangle(box.Right - arrowWidth - 1, box.Y + 1, arrowWidth, Math.Max(0, box.Height - 2));
            if ((paintParts & DataGridViewPaintParts.ContentBackground) != 0)
            {
                face.DrawBackground(graphics, box, clipBounds);
                if (arrowWidth > 0) arrow.DrawBackground(graphics, arrowBox, clipBounds);
            }

            var text = new Rectangle(box.X + ArrowMargin, box.Y, arrowBox.X - box.X - ArrowMargin, box.Height);
            if ((paintParts & DataGridViewPaintParts.ContentForeground) != 0 && text.Width > 0 && formattedValue is string shown)
            {
                // The cell style's alignment, as Windows' own cell follows it: a number to the right (TableEditor.AlignmentOf).
                TextRenderer.DrawText(graphics, shown, cellStyle.Font, text, face.GetColor(ColorProperty.TextColor),
                                      Across(cellStyle.Alignment) | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
                                      | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.PreserveGraphicsClipping);
            }
            if ((paintParts & DataGridViewPaintParts.ErrorIcon) != 0 && editor.ShowCellErrors && !string.IsNullOrEmpty(errorText))
                PaintErrorIcon(graphics, clipBounds, text, errorText);
            // Windows' focus cue last, over the face: painted before it, the face would cover it (#1014's pictures).
            if ((paintParts & DataGridViewPaintParts.Focus) != 0)
            {
                base.Paint(graphics, clipBounds, cellBounds, rowIndex, cellState, value, formattedValue, errorText, cellStyle,
                           advancedBorderStyle, DataGridViewPaintParts.Focus);
            }
        }

        /// <summary>The text's horizontal flag for a cell style's alignment.</summary>
        private static TextFormatFlags Across(DataGridViewContentAlignment alignment)
        {
            switch (alignment)
            {
                case DataGridViewContentAlignment.TopRight:
                case DataGridViewContentAlignment.MiddleRight:
                case DataGridViewContentAlignment.BottomRight:
                    return TextFormatFlags.Right;
                case DataGridViewContentAlignment.TopCenter:
                case DataGridViewContentAlignment.MiddleCenter:
                case DataGridViewContentAlignment.BottomCenter:
                    return TextFormatFlags.HorizontalCenter;
                default:
                    return TextFormatFlags.Left;
            }
        }

        // The combo box theme's parts the closed box is drawn with (vsstyle.h: CP_READONLY, CP_DROPDOWNBUTTONRIGHT), in
        // their normal state, and Windows' margin around the cell's arrow (DataGridViewComboBoxCell's 3 px).
        private const int ReadOnlyPart = 5;
        private const int DropDownPart = 6;
        private const int ArrowMargin = 3;

        /// <summary>
        /// A part of Windows' dark field theme, or <c>null</c> where Windows draws no visual styles or has no such class (it
        /// ships it, undocumented, from Windows 10 1809; class N): the light face is then Windows' own, as before #974.
        /// </summary>
        private static VisualStyleRenderer DarkField(int part)
        {
            if (!VisualStyleRenderer.IsSupported) return null;
            VisualStyleElement element = VisualStyleElement.CreateElement("DarkMode_CFD::Combobox", part, 1);
            return VisualStyleRenderer.IsElementDefined(element) ? new VisualStyleRenderer(element) : null;
        }

        protected override object GetFormattedValue(object value, int rowIndex, ref DataGridViewCellStyle cellStyle,
                                                    TypeConverter valueTypeConverter, TypeConverter formattedValueTypeConverter,
                                                    DataGridViewDataErrorContexts context)
        {
            var editor = DataGridView as TableEditor;
            if (editor == null || rowIndex < 0) return base.GetFormattedValue(value, rowIndex, ref cellStyle, valueTypeConverter, formattedValueTypeConverter, context);
            DataGridViewCellFormattingEventArgs e = editor.FormatCell(ColumnIndex, rowIndex, value, cellStyle);
            cellStyle = e.CellStyle;
            // With «↓» after an inherited value where it is drawn or measured (#1377 Q1 A).
            return TableCellWords.Shown(e.Value as string ?? string.Empty, cellStyle, context);
        }

        protected override AccessibleObject CreateAccessibilityInstance() => new Accessible(this);

        /// <summary>The cell to a screen reader: "Type, B-01", what it says besides its value, and its value as shown.</summary>
        private sealed class Accessible : DataGridViewComboBoxCellAccessibleObject
        {
            public Accessible(DataGridViewCell owner) : base(owner)
            {
            }

            public override string Name => TableCellWords.Name(Owner) ?? base.Name;

            public override string Description => TableCellWords.Description(Owner) ?? base.Description;

            public override string Help => TableCellWords.Description(Owner) ?? base.Help;

            public override string Value
            {
                get => TableCellWords.Value(Owner) ?? base.Value;
                set { } // changes nothing: see TableCellWords.Value
            }
        }
    }

    /// <summary>
    /// The box a list cell is edited in (#1718): Windows' own for a combo box cell, made to take text as
    /// <see cref="TableEditor"/> opens it. Windows wrote its own for a fixed list, so it tells the grid of no text typed, and
    /// leaves the cell on the caret keys.
    /// </summary>
    internal sealed class TableChoiceBox : DataGridViewComboBoxEditingControl
    {
        private const int CB_GETCOMBOBOXINFO = 0x0164;

        private readonly ExactList _list = new ExactList();

        // What the list opened over, which Escape gives back.
        private string _textAtOpen = string.Empty;
        private bool _typedAtOpen;

        /// <summary>Whether text was typed in this edit: it stands over an item the pointer only rests on.</summary>
        internal bool Typed { get; set; }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            IntPtr list = ComboWindow(false);
            if (list != IntPtr.Zero) _list.AssignHandle(list);
        }

        // The box's own list window, as Windows answers CB_GETCOMBOBOXINFO. The message goes by WinForms' own managed
        // DefWndProc, with no native call of the platform's, as PageTree's does.
        internal IntPtr ComboWindow(bool edit)
        {
            int size = Marshal.SizeOf(typeof(ComboBoxInfo));
            IntPtr at = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(new ComboBoxInfo { Size = size }, at, false);
                Message m = Message.Create(Handle, CB_GETCOMBOBOXINFO, IntPtr.Zero, at);
                DefWndProc(ref m);
                if (m.Result == IntPtr.Zero) return IntPtr.Zero;
                var info = (ComboBoxInfo)Marshal.PtrToStructure(at, typeof(ComboBoxInfo));
                return edit ? info.Item : info.List;
            }
            finally
            {
                Marshal.FreeHGlobal(at);
            }
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            _list.ReleaseHandle();
            base.OnHandleDestroyed(e);
        }

        protected override void OnTextUpdate(EventArgs e)
        {
            base.OnTextUpdate(e);
            Typed = true;
            EditingControlValueChanged = true;
            EditingControlDataGridView?.NotifyCurrentCellDirty(true);
        }

        /// <summary>The caret after the value where the grid does not ask for it selected (F2), as in a text cell.</summary>
        public override void PrepareEditingControlForEdit(bool selectAll)
        {
            base.PrepareEditingControlForEdit(selectAll);
            Typed = false;
            if (!selectAll) Select(Text.Length, 0);
        }

        protected override void OnDropDown(EventArgs e)
        {
            _textAtOpen = Text;
            _typedAtOpen = Typed;
            base.OnDropDown(e);
            GoOnTyping();
        }

        protected override void OnDropDownClosed(EventArgs e)
        {
            base.OnDropDownClosed(e);
            GoOnTyping();
        }

        // As the list opens and as it closes, Windows selects the text that is an item's, so the next digit took its place: 1, then
        // 2, stored 2 (#1788). It does so after this event, so the caret goes back behind the typed text in the next turn.
        private void GoOnTyping()
        {
            if (!Typed || !IsHandleCreated) return;
            BeginInvoke((MethodInvoker)(() =>
            {
                if (Typed && !IsDisposed && Visible) Select(Text.Length, 0);
            }));
        }

        // The drop-down is a separate native window. Reopen it to apply new colours and dimensions
        // without treating a highlight as a pick, or moving the point Escape returns to.
        internal void RestyleList(Action apply)
        {
            if (!IsHandleCreated || !DroppedDown)
            {
                apply();
                return;
            }
            string original = _textAtOpen, text = Text;
            bool typedAtOpen = _typedAtOpen;
            int index = SelectedIndex, start = SelectionStart, length = SelectionLength;
            bool typed = Typed;
            DroppedDown = false;
            apply();
            if (IsDisposed || !Visible) return;
            if (SelectedIndex != index) SelectedIndex = index;
            if (Text != text) Text = text;
            Select(start, length);
            Typed = typed;
            DroppedDown = true;
            _textAtOpen = original;
            _typedAtOpen = typedAtOpen;
        }

        /// <summary>
        /// Enter on an open list takes the item and is then the grid's own Enter: one press picks and moves down. Escape on one
        /// closes it on the text it opened over, and a second Escape is the grid's, which gives the cell's value back.
        /// </summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape && DroppedDown)
            {
                // What was typed before the list opened is typed again, whatever the arrows went over.
                Typed = _typedAtOpen;
                DroppedDown = false;
                if (Text != _textAtOpen)
                {
                    SelectedIndex = -1;
                    Text = _textAtOpen;
                    Select(Text.Length, 0);
                }
                return true;
            }
            // An arrow picks from the list, so the text typed before stands over it no more: Enter takes the item the list shows,
            // also where the pointer moved it on (#1788).
            if (DroppedDown && (keyData == Keys.Up || keyData == Keys.Down || keyData == Keys.PageUp || keyData == Keys.PageDown)) Typed = false;
            if (keyData == Keys.Enter && DroppedDown)
            {
                // Closed this way, Windows drops the item the pointer is on, the one the list shows as chosen.
                int shown = SelectedIndex;
                DroppedDown = false;
                if (!Typed && shown >= 0) SelectedIndex = shown;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        /// <summary>The caret keys stay in the text while there is text for them to act on, by Windows' rule for a text cell.</summary>
        public override bool EditingControlWantsInputKey(Keys keyData, bool dataGridViewWantsInputKey)
        {
            if (!DroppedDown)
            {
                switch (keyData & Keys.KeyCode)
                {
                    case Keys.Left:
                        if (SelectionLength > 0 || SelectionStart > 0) return true;
                        break;
                    case Keys.Right:
                        if (SelectionLength > 0 || SelectionStart < Text.Length) return true;
                        break;
                    case Keys.Home:
                    case Keys.End:
                        if (SelectionLength < Text.Length) return true;
                        break;
                }
            }
            return base.EditingControlWantsInputKey(keyData, dataGridViewWantsInputKey);
        }

        /// <summary>
        /// The box's own list window. As the list opens or closes, and as the box is resized, Windows asks it for the first item
        /// that starts with the text and puts that item in the text's place: 1 became 10. It is asked for the item that is the
        /// text instead, so only an equal one is ever selected.
        /// </summary>
        private sealed class ExactList : NativeWindow
        {
            private const int LB_FINDSTRING = 0x018F;
            private const int LB_FINDSTRINGEXACT = 0x01A2;

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == LB_FINDSTRING) m.Msg = LB_FINDSTRINGEXACT;
                base.WndProc(ref m);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ComboBoxInfo
        {
            public int Size;
            public int ItemLeft, ItemTop, ItemRight, ItemBottom;
            public int ButtonLeft, ButtonTop, ButtonRight, ButtonBottom;
            public int ButtonState;
            public IntPtr Combo;
            public IntPtr Item;
            public IntPtr List;
        }
    }

    /// <summary>
    /// The row menu drawn in the pack's popover colours (<see cref="TableEditorColours.MenuBack"/>); Windows' menu, its
    /// layout and keys unchanged (D16).
    /// </summary>
    internal sealed class TableMenuRenderer : ToolStripProfessionalRenderer
    {
        private readonly TableEditorColours _colours;

        public TableMenuRenderer(TableEditorColours colours) : base(new Table(colours))
        {
            _colours = colours;
            RoundedEdges = false;
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? _colours.MenuFore : _colours.MenuOff;
            base.OnRenderItemText(e);
        }

        private sealed class Table : ProfessionalColorTable
        {
            private readonly TableEditorColours _c;

            public Table(TableEditorColours colours)
            {
                _c = colours;
                UseSystemColors = false;
            }

            public override Color ToolStripDropDownBackground => _c.MenuBack;
            public override Color ImageMarginGradientBegin => _c.MenuBack;
            public override Color ImageMarginGradientMiddle => _c.MenuBack;
            public override Color ImageMarginGradientEnd => _c.MenuBack;
            public override Color MenuBorder => _c.MenuBorder;
            public override Color MenuItemBorder => _c.MenuHover;
            public override Color MenuItemSelected => _c.MenuHover;
            public override Color MenuItemSelectedGradientBegin => _c.MenuHover;
            public override Color MenuItemSelectedGradientEnd => _c.MenuHover;
            public override Color SeparatorDark => _c.MenuBorder;
            public override Color SeparatorLight => _c.MenuBack;
        }
    }
}

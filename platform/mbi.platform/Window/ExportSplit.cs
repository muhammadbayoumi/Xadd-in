using System.Drawing;
using System.Windows.Forms;

namespace mbi.platform.window
{
    /// <summary>
    /// A2.3, the open page's export (#1191): Windows' own split button (<see cref="ToolStripSplitButton"/>; Fluent's
    /// <c>SplitButton</c> is the same control), its main part running the export's command and its chevron opening the
    /// menu of the export's alternatives, «Export PDF ▾ Export CAD» for RebarX's Drawing page. <see cref="WindowRenderer"/>
    /// draws it. The keyboard reaches both parts as Windows' split button does: Enter or Space presses the main part, and the
    /// Down arrow opens the menu (<see cref="ToolStripDropDownItem"/>). For a screen reader the button is a split button
    /// named by the export's label, whose one child is the chevron, named «Export options» (<see cref="WindowWords.ExportOptions"/>,
    /// the seam agreed on #1167), which opens and closes the menu. UI thread only.
    /// </summary>
    internal sealed class ExportSplit : ToolStripSplitButton
    {
        /// <summary>
        /// Whether the main part's command can act now. While it cannot and an alternative can, the button stays enabled
        /// so its chevron opens the menu: the main part draws its words inactive, takes no hover, and a press runs nothing.
        /// </summary>
        public bool MainActive { get; set; } = true;

        /// <summary>
        /// Whether the pointer is over the chevron's part. Windows' split button reports only that the pointer is on the
        /// button (its <see cref="ToolStripSplitButton.ButtonSelected"/> and <see cref="ToolStripSplitButton.DropDownButtonSelected"/>
        /// are both the item's <see cref="ToolStripItem.Selected"/> on .NET Framework), so the button keeps where the pointer
        /// is, and <see cref="WindowRenderer"/> fills the part under it (#1286's gate).
        /// </summary>
        public bool PointerOnChevron { get; private set; }

        /// <summary>Where the pointer is, in the button's own coordinates; the button draws again when it crosses parts.</summary>
        /// <param name="location">The pointer's place.</param>
        internal void PointAt(Point location) => PutPointer(DropDownButtonBounds.Contains(location));

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            PointAt(e.Location);
        }

        protected override void OnMouseLeave(System.EventArgs e)
        {
            base.OnMouseLeave(e);
            PutPointer(false);
        }

        private void PutPointer(bool onChevron)
        {
            if (PointerOnChevron == onChevron) return;
            PointerOnChevron = onChevron;
            Invalidate();
        }

        protected override AccessibleObject CreateAccessibilityInstance() => new SplitAccessible(this);

        // The split, a split button whose one child is its chevron. Its default action presses the main part, as Windows'
        // split button's does.
        private sealed class SplitAccessible : ToolStripDropDownItemAccessibleObject
        {
            private readonly ExportSplit _owner;
            private readonly ChevronAccessible _chevron;

            public SplitAccessible(ExportSplit owner) : base(owner)
            {
                _owner = owner;
                _chevron = new ChevronAccessible(owner, this);
            }

            public override AccessibleRole Role => AccessibleRole.SplitButton;

            public override string DefaultAction => WindowWords.Press;

            public override void DoDefaultAction() => _owner.PerformButtonClick();

            public override int GetChildCount() => 1;

            public override AccessibleObject GetChild(int index) => index == 0 ? _chevron : null;
        }

        // The chevron: «Export options», a drop-down button that opens the menu of the export's alternatives, or closes it.
        private sealed class ChevronAccessible : AccessibleObject
        {
            private readonly ExportSplit _owner;
            private readonly AccessibleObject _parent;

            public ChevronAccessible(ExportSplit owner, AccessibleObject parent)
            {
                _owner = owner;
                _parent = parent;
            }

            public override string Name => WindowWords.ExportOptions;

            public override AccessibleRole Role => AccessibleRole.ButtonDropDown;

            public override AccessibleObject Parent => _parent;

            public override string DefaultAction => _owner.DropDownButtonPressed ? WindowWords.Close : WindowWords.Open;

            public override AccessibleStates State
            {
                get
                {
                    AccessibleStates states = _owner.Enabled ? AccessibleStates.Focusable : AccessibleStates.Unavailable;
                    states |= _owner.DropDownButtonPressed ? AccessibleStates.Expanded : AccessibleStates.Collapsed;
                    if (!_owner.Available) states |= AccessibleStates.Invisible;
                    return states;
                }
            }

            public override Rectangle Bounds
            {
                get
                {
                    ToolStrip strip = _owner.Owner;
                    if (strip == null || !strip.IsHandleCreated || !_owner.Available) return Rectangle.Empty;
                    Rectangle part = _owner.DropDownButtonBounds;
                    part.Offset(_owner.Bounds.Location);
                    return strip.RectangleToScreen(part);
                }
            }

            public override void DoDefaultAction()
            {
                if (!_owner.Enabled) return;
                if (_owner.DropDownButtonPressed) _owner.HideDropDown();
                else _owner.ShowDropDown();
            }
        }
    }
}

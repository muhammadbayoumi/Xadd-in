using System.Drawing;
using System.Windows.Forms;
using mbi.window.core;
using ButtonState = mbi.window.core.ButtonState;

namespace mbi.platform.window
{
    /// <summary>
    /// How a strip's item draws the place it holds (#267's button list): shown unless its place is hidden or left out,
    /// pressable only while active, named by the window's words, and, while inactive, telling its reason in its tooltip and
    /// accessible description (#262). A1 (<see cref="TopRow"/>), B1a (<see cref="Sidebar"/>) and B2 (<see cref="AccountButton"/>)
    /// all put their places through it, so the rule is decided once. UI thread only.
    /// </summary>
    internal static class SlotLook
    {
        /// <summary>
        /// A place's toolbar button, as A1, D1.end and D1 draw one: named by the place's id, its icon only, at the size its
        /// owner gives it (not auto-sized, the icon not scaled), no tooltip of its own (<see cref="Put"/> gives the place's
        /// words), and a press presses the place. Its owner keeps it among the places it draws, and sets any further
        /// property, so the look is decided once (#982's gate, quality SHOULD-2).
        /// </summary>
        /// <param name="slot">The place.</param>
        public static ToolStripButton Button(ButtonSlot slot)
        {
            var button = new ToolStripButton
            {
                Name = slot.Id,
                DisplayStyle = ToolStripItemDisplayStyle.Image,
                AutoSize = false,
                ImageScaling = ToolStripItemImageScaling.None,
                AutoToolTip = false,
            };
            button.Click += (s, e) => SlotPress.Press((ToolStripItem)s, slot);
            return button;
        }

        /// <summary>
        /// Puts the place's state and words on its item, and its icon, drawn in its state's colour at the DPI. The caller
        /// owns the icon it returns, and frees the item's old one once the new one is in place.
        /// </summary>
        /// <param name="item">The strip's item that holds the place.</param>
        /// <param name="slot">The place.</param>
        /// <param name="words">The window's name for the place's button (<see cref="WindowWords"/>).</param>
        /// <param name="theme">The colours.</param>
        /// <param name="dpi">The strip's DPI, as its owner holds it.</param>
        public static Bitmap Put(ToolStripItem item, ButtonSlot slot, string words, WindowTheme theme, int dpi)
        {
            bool active = PutState(item, slot, words);
            Bitmap image = LucideIcons.Draw(slot.Glyph, active ? theme.IconForeground : theme.IconDisabled, dpi);
            item.Image = image;
            return image;
        }

        /// <summary>
        /// Puts the place's state and name on its item, without its icon: shown unless hidden or left out, pressable only
        /// while active, and, while inactive, its reason on its own line under the name in the tooltip (the name may hold a
        /// colon of its own, as B2's "Account: name") and as the accessible description.
        /// </summary>
        /// <param name="item">The strip's item that holds the place.</param>
        /// <param name="slot">The place.</param>
        /// <param name="name">What the item is called: the window's words for the place, with what it shows where it shows one.</param>
        /// <param name="enabled">Whether the item takes presses, where that is not the place's own state: A2.3's split also
        /// opens its menu while only an alternative acts. Null: while the place is active. Written once, as WinForms clears an
        /// item's selection whenever it is turned off.</param>
        /// <returns>Whether the place is active.</returns>
        public static bool PutState(ToolStripItem item, ButtonSlot slot, string name, bool? enabled = null)
        {
            bool active = slot.State == ButtonState.Active;
            item.Visible = slot.State != ButtonState.Hidden && slot.State != ButtonState.LeftOut;
            item.Enabled = enabled ?? active;
            item.ToolTipText = Tip(slot, name, active);
            item.AccessibleName = name;
            item.AccessibleDescription = active ? null : Reason(slot);
            return active;
        }

        /// <summary>Why an inactive place cannot act: its own words, else the window's "Not available yet".</summary>
        /// <param name="slot">The place.</param>
        public static string Reason(ButtonSlot slot) => slot.ReasonText ?? WindowWords.NotDecided;

        /// <summary>
        /// A place's tooltip: its name while active; while inactive, the name, a new line, then its reason. C's text buttons
        /// (<see cref="ActionButton"/>) take the same words (W-S6 part 3, #903).
        /// </summary>
        /// <param name="slot">The place.</param>
        /// <param name="name">What the place is called.</param>
        /// <param name="active">Whether the place is active.</param>
        public static string Tip(ButtonSlot slot, string name, bool active) => active ? name : name + "\n" + Reason(slot);
    }
}

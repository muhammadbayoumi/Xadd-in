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
        /// <returns>Whether the place is active.</returns>
        public static bool PutState(ToolStripItem item, ButtonSlot slot, string name)
        {
            bool active = slot.State == ButtonState.Active;
            item.Visible = slot.State != ButtonState.Hidden && slot.State != ButtonState.LeftOut;
            item.Enabled = active;
            string reason = slot.ReasonText ?? WindowWords.NotDecided;
            item.ToolTipText = active ? name : name + "\n" + reason;
            item.AccessibleName = name;
            item.AccessibleDescription = active ? null : reason;
            return active;
        }
    }
}

using System;
using mbi.window.core;

namespace mbi.window.web
{
    /// <summary>A window slot with its current label.</summary>
    public sealed class FrameButton
    {
        /// <param name="slot">The button's action, with its state and its reason.</param>
        /// <param name="label">Its words.</param>
        /// <param name="from">The window's width in logical pixels from which it stands in the row; below it, it is in the menu. 0 for always.</param>
        public FrameButton(ButtonSlot slot, string label, int from = 0)
        {
            if (from < 0) throw new ArgumentOutOfRangeException(nameof(from));
            From = from;
            Slot = slot ?? throw new ArgumentNullException(nameof(slot));
            Label = label ?? throw new ArgumentNullException(nameof(label));
        }

        internal ButtonSlot Slot { get; }
        internal string Label { get; }
        internal int From { get; }
    }
}

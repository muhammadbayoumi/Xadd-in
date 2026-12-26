using System;
using mbi.window.core;

namespace mbi.window.web
{
    /// <summary>A window slot with its current label.</summary>
    internal sealed class FrameButton
    {
        internal FrameButton(ButtonSlot slot, string label)
        {
            Slot = slot ?? throw new ArgumentNullException(nameof(slot));
            Label = label ?? throw new ArgumentNullException(nameof(label));
        }

        internal ButtonSlot Slot { get; }
        internal string Label { get; }
    }
}

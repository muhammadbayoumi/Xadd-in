using System;
using mbi.window.core;

namespace mbi.window.web
{
    /// <summary>A window slot with its current label.</summary>
    internal sealed class FrameButton
    {
        internal FrameButton(ButtonSlot slot, string label, int from = 0)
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

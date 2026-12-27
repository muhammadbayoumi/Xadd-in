using System;
using System.Collections.Generic;

namespace mbi.window.web
{
    /// <summary>
    /// The window supplies these places anew for each frame and calls WindowFrame.Changed when they change.
    /// Keep the same ButtonSlot for the same button across calls. Replacing it assigns a new number,
    /// sends another frame and drops any press still on its way to the old slot.
    /// </summary>
    public sealed class FramePlaces
    {
        /// <param name="top">The buttons over the page.</param>
        /// <param name="menu">The groups of a project's menu, by its key.</param>
        /// <param name="account">Who is signed in, or null.</param>
        public FramePlaces(Func<IEnumerable<FrameButton>> top = null,
            Func<string, IEnumerable<IEnumerable<FrameButton>>> menu = null, Func<FrameAccount> account = null)
        {
            Top = top ?? (() => Array.Empty<FrameButton>());
            Menu = menu ?? (key => Array.Empty<FrameButton[]>());
            Account = account ?? (() => null);
        }

        internal Func<IEnumerable<FrameButton>> Top { get; }
        internal Func<string, IEnumerable<IEnumerable<FrameButton>>> Menu { get; }
        internal Func<FrameAccount> Account { get; }
    }
}

using System;
using System.Collections.Generic;
using mbi.platform.hosting;

namespace Window.WebView.Tests
{
    /// <summary>A thread whose DPI context the tests can read.</summary>
    internal sealed class FakeWindows : IDpiApi
    {
        /// <summary>The thread's awareness now: System aware at first, as Excel's calls arrive.</summary>
        public DpiAwareness Thread { get; private set; } = DpiAwareness.SystemAware;

        /// <summary>Whether Windows refuses every context.</summary>
        public bool Refuses { get; set; }

        /// <summary>What was asked while the thread was not Per Monitor v2.</summary>
        public List<string> Outside { get; } = new List<string>();

        /// <summary>Notes <paramref name="what"/> when the thread is not Per Monitor v2.</summary>
        public void Ask(string what)
        {
            if (Thread != DpiAwareness.PerMonitorV2) Outside.Add(what);
        }

        // Zero means a refusal, so no context is zero.
        public IntPtr ContextOf(DpiAwareness awareness) => new IntPtr(1 + (int)awareness);

        public IntPtr SetThreadContext(IntPtr context)
        {
            if (Refuses) return IntPtr.Zero;
            IntPtr old = ContextOf(Thread);
            Thread = (DpiAwareness)(context.ToInt32() - 1);
            return old;
        }
    }
}

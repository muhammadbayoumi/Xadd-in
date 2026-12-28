using System;

namespace mbi.window.webview
{
    /// <summary>
    /// Watches one call that may hold the window's thread too long. The host implements it: such a watch needs a thread of its own, and
    /// code under <c>platform/</c> starts none (guard G13, design 2.6.3).
    /// </summary>
    public interface IHoldWatch
    {
        /// <summary>
        /// From now on, where the result is not disposed within <paramref name="most"/>, <paramref name="late"/> runs once on another
        /// thread. Disposing it ends the watch: <paramref name="late"/> has ended by then, or it never runs.
        /// </summary>
        /// <param name="most">How long the call may take.</param>
        /// <param name="late">Sets the thread free. It must not throw: nobody would catch it.</param>
        IDisposable Start(TimeSpan most, Action late);
    }
}

using System;

namespace mbi.window.webview
{
    /// <summary>
    /// Watches the window's thread, which a browser that hangs can hold. The host implements it: such a watch needs a thread of its own, and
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

        /// <summary>
        /// Watches the thread for as long as the result lives. Where the thread has no turn for <paramref name="most"/>, the browser's own
        /// window is asked, from another thread. Without an answer within <paramref name="answer"/>, <paramref name="hangs"/> runs once
        /// there, and the watch is over. A thread that is only busy, as in a long calculation, is left alone while the browser answers.
        /// </summary>
        /// <param name="most">How long the thread may be without a turn.</param>
        /// <param name="answer">How long the browser's window has to answer.</param>
        /// <param name="hangs">Sets the thread free. It must not throw: nobody would catch it.</param>
        IThreadTurns Follow(TimeSpan most, TimeSpan answer, Action hangs);
    }

    /// <summary>
    /// The turns of the watched thread. The watch begins with the first. Disposing it ends the watch and never waits for the browser: what
    /// it calls has ended by then, or never runs.
    /// </summary>
    public interface IThreadTurns : IDisposable
    {
        /// <summary>The thread has a turn.</summary>
        /// <param name="control">The control the browser's window stands in.</param>
        void Turn(IntPtr control);
    }
}

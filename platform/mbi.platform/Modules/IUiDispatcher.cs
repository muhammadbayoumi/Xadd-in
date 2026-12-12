using System;

namespace mbi.platform.modules
{
    /// <summary>
    /// Excel's UI thread (design 2.2.3), only for work that touches no shell control: shell controls are touched through
    /// the shell's own dispatcher (design 3.3).
    /// </summary>
    public interface IUiDispatcher
    {
        /// <summary>Whether the caller is on Excel's UI thread.</summary>
        bool IsUiThread { get; }

        /// <summary>Queues an action to run on Excel's UI thread, and returns without waiting for it.</summary>
        void Post(Action action);
    }
}

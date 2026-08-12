using System;
using System.Threading;

namespace mbiXaddin.EmailIntegration.Infrastructure
{
    /// <summary>
    /// Schedules an action on an STA-thread. Useful for Outlook COM operations that require
    /// an STA apartment.
    /// </summary>
    public static class StaTaskScheduler
    {
        public static void RunSta(Action action)
        {
            var thread = new Thread(() =>
            {
                try { action(); }
                catch { /* caller should observe via other means; this is fire-and-forget helper */ }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
        }

        public static T RunSta<T>(Func<T> func)
        {
            T result = default;
            Exception captured = null;
            var thread = new Thread(() =>
            {
                try { result = func(); }
                catch (Exception ex) { captured = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (captured != null) throw captured;
            return result;
        }
    }
}

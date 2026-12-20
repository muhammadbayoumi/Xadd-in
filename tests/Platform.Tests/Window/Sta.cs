using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// Runs a piece of a test on its own STA thread and rethrows what it threw. A WinForms combo box asks OLE for its
    /// auto-complete when it becomes the choice cell's editor, which needs an STA thread; xUnit's threads are MTA.
    /// </summary>
    internal static class Sta
    {
        private static readonly TimeSpan Bound = TimeSpan.FromSeconds(30);

        public static void Run(Action action)
        {
            Exception error = null;
            var thread = new Thread(() =>
            {
                try { action(); }
                catch (Exception ex) { error = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();

            Assert.True(thread.Join(Bound), $"The STA thread did not finish within {Bound.TotalSeconds} s.");
            if (error != null) ExceptionDispatchInfo.Capture(error).Throw();
        }
    }
}

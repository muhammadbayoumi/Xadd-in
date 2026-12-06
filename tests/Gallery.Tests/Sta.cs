using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using mbi.gallery;
using Xunit;

// One window at a time: two surfaces shown at once take activation from each other, and a FluentDialog that
// loses activation buzzes.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Gallery.Tests
{
    /// <summary>Runs a piece of a test on its own STA thread, as WinForms requires, and rethrows what it threw.</summary>
    internal static class Sta
    {
        private static readonly TimeSpan Bound = TimeSpan.FromSeconds(30);

        static Sta()
        {
            ScenarioHost.PrepareProcess();
        }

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

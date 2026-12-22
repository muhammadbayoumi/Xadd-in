using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using mbi.platform.window;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// Windows' error glyph, which a row draws on a choice in error (#1299 stage 5 round 3). Every row scales it, as the row
    /// is made, from one image the rows share. GDI+ lets one thread at a time use an image, so rows made at once on two
    /// threads threw «Object is currently in use elsewhere»: xunit runs each test class on a thread of its own, and the
    /// row's tests lost a test that way in three runs of six.
    /// </summary>
    public class ChoiceRowGlyphTests
    {
        [Fact]
        public void Rows_made_at_once_on_several_threads_each_scale_the_error_glyph()
        {
            const int Threads = 8, RowsEach = 50;
            var start = new Barrier(Threads);
            var faults = new ConcurrentQueue<string>();
            Thread[] threads = Enumerable.Range(0, Threads).Select(_ => new Thread(() =>
            {
                // Each thread its own theme, as each test makes its own: only the glyph is shared.
                WindowTheme theme = WindowTheme.From(PackRegistry.ClayLight);
                start.SignalAndWait();
                for (int n = 0; n < RowsEach; n++)
                {
                    try
                    {
                        using (new ChoiceRow("Pile type", theme, 144)) { }
                    }
                    catch (Exception e)
                    {
                        faults.Enqueue(e.GetType().Name + ": " + e.Message);
                    }
                }
            })).ToArray();
            foreach (Thread thread in threads)
            {
                thread.SetApartmentState(ApartmentState.STA);
                thread.IsBackground = true;
                thread.Start();
            }

            foreach (Thread thread in threads)
                Assert.True(thread.Join(TimeSpan.FromSeconds(60)), "Each thread makes its rows within 60 s.");
            Assert.Empty(faults.Distinct());
        }
    }
}

using System;
using System.Collections.Concurrent;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using mbi.platform.hosting;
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
        [Theory]
        [InlineData("clay.light", 96)]
        [InlineData("clay.dark", 96)]
        [InlineData("mint.light", 96)]
        [InlineData("mint.dark", 96)]
        [InlineData("contrast", 96)]
        [InlineData("clay.light", 144)]
        public void A_choice_in_error_carries_the_glyph_on_its_button_chosen_or_not(string pack, int dpi)
        {
            // The mark of a type that is not drawn is on the choice itself, before its words, chosen or not: the line under
            // the choices speaks of the chosen one only, and a tooltip waits for a pointer (the coordinator, stage 7). The
            // glyph is red, which no theme's choice is, but for a few pixels of ClearType at its words' sides.
            Sta.Run(() =>
            {
                WindowTheme theme = pack == "contrast" ? WindowTheme.Contrast()
                    : WindowTheme.From(pack == "clay.light" ? PackRegistry.ClayLight : pack == "clay.dark" ? PackRegistry.ClayDark
                                       : pack == "mint.light" ? PackRegistry.SupabaseLight : PackRegistry.SupabaseDark);
                using (var row = new ChoiceRow("Pile type", theme, dpi))
                {
                    row.Bounds = new Rectangle(0, 0, 800, 200);
                    IntPtr unused = row.Handle;
                    foreach (string chosen in new[] { "P1", "P2" })
                    {
                        row.SetChoices(new[] { new ChoiceRowItem("P1"), new ChoiceRowItem("P2", "Not drawn (Error)") }, chosen);
                        row.PerformLayout();
                        int least = DpiScale.ToPixels(5, dpi) * DpiScale.ToPixels(5, dpi);
                        int red = Red(row.Buttons[1]) - Red(row.Buttons[0]);
                        Assert.True(red >= least, "P2 in error, " + chosen + " chosen, holds " + red + " red pixels more than P1, under " + least);
                        // The words keep their whole width beside it.
                        Assert.False(row.IsCut(1));
                        Assert.Equal("Not drawn (Error)", row.TipOf(1));
                    }
                }
            });
        }

        private static int Red(Control choice)
        {
            using (var picture = new Bitmap(choice.Width, choice.Height))
            {
                choice.DrawToBitmap(picture, new Rectangle(Point.Empty, choice.Size));
                return Enumerable.Range(0, picture.Width).Sum(x => Enumerable.Range(0, picture.Height)
                    .Count(y => { Color p = picture.GetPixel(x, y); return p.R > 150 && p.G < 100 && p.B < 100; }));
            }
        }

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

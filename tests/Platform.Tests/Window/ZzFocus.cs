using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

using mbi.platform.window;
using mbi.platform.hosting;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Window
{
    public class ZzFocus
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        private static readonly System.Diagnostics.Stopwatch W = System.Diagnostics.Stopwatch.StartNew();
        private static void Say(string t) { lock (Gate) File.AppendAllText(Path.Combine(Path.GetTempPath(), "zz1804.txt"), "  " + W.ElapsedMilliseconds + " " + t + "\r\n"); }
        private static readonly object Gate = new object();

        [Theory]
        [InlineData("contrast", false, true)]
        [InlineData("contrast", false, false)]
        [InlineData("contrast", true, true)]
        [InlineData("contrast", true, false)]
        [InlineData("supabase", false, true)]
        [InlineData("supabase", false, false)]
        [InlineData("supabase", true, true)]
        [InlineData("supabase", true, false)]
        public void Zz(string pack, bool other, bool pump)
        {
            string line = pack + (other ? ", another thread's window shown" : ", alone") + (pump ? ", messages pumped" : ", not pumped") + ": ";
            int rings = 0, lost = 0, after = 0, shownBefore = 0, ours = 0; const int Times = 40;
            Color seen = Color.Empty;
            Sta.Run(() =>
            {
                WindowTheme theme = pack == "contrast" ? WindowTheme.Contrast() : WindowTheme.From(PackRegistry.SupabaseDark);
                for (int n = 0; n < Times; n++)
                using (var form = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(0, 0, 640, 240) })
                using (var row = new ChoiceRow("Pile type", theme, pack == "contrast" ? 96 : 144) { Dock = DockStyle.Fill })
                {
                    row.SetChoices(new[] { "P1", "P2", "P3" }.Select(m => new ChoiceRowItem(m)).ToList(), pack == "contrast" ? "P1" : "P2");
                    form.Controls.Add(row);
                    form.Show();
                    Application.DoEvents();
                    RadioButton choice = row.Buttons.Single(b => b.Text == (pack == "contrast" ? "P1" : "P2"));
                    Assert.True(choice.Focus());
                    SendMessage(choice.Handle, 0x0128, (IntPtr)((1 << 16) | 2), IntPtr.Zero);
                    bool went = false;
                    choice.LostFocus += (s, e) => went = true;
                    Thread thief = null;
                    bool about = false, shown = false, done = false;
                    if (other)
                    {
                        thief = new Thread(() =>
                        {
                            using (var f = new Form { ShowInTaskbar = false })
                            {
                                IntPtr made = f.Handle;
                                Volatile.Write(ref about, true);
                                f.Show();
                                Application.DoEvents();
                                Volatile.Write(ref shown, true);
                                while (!Volatile.Read(ref done)) { Application.DoEvents(); Thread.Sleep(2); }
                            }
                        }) { IsBackground = true };
                        thief.SetApartmentState(ApartmentState.STA);
                        thief.Start();
                        // Thread.Sleep takes no message on this thread; the other one has the time to ask for the activation.
                        while (!Volatile.Read(ref about)) Thread.Sleep(2);
                        Thread.Sleep(60);
                        for (int k = 0; pump && k < 1000 && !Volatile.Read(ref shown); k++) { Application.DoEvents(); Thread.Sleep(2); }
                    }
                    if (pump) Application.DoEvents();
                    using (var p = new Bitmap(choice.Width, choice.Height))
                    {
                        choice.DrawToBitmap(p, new Rectangle(Point.Empty, choice.Size));
                        Color at = p.GetPixel(pack == "contrast" ? p.Width - 1 : p.Width / 2, pack == "contrast" ? 1 : 0);
                        if (at.ToArgb() == theme.Choice.Focus.ToArgb()) rings++; else seen = at;
                        if (went) lost++;
                        if (shown) shownBefore++;
                        if (GetForegroundWindow() == form.Handle) ours++;
                    }
                    Volatile.Write(ref done, true);
                    for (int k = 0; k < 2000 && thief != null && thief.IsAlive; k++) { Application.DoEvents(); Thread.Sleep(2); }
                    if (went) after++;
                }
            });
            lock (Gate) File.AppendAllText(Path.Combine(Path.GetTempPath(), "zz1804.txt"),
                line + "ring " + rings + " of " + Times + "; focus lost before the print " + lost + ", by the end " + after
                + "; other window up at the print " + shownBefore + "; no ring's pixel #" + (seen.ToArgb() & 0xFFFFFF).ToString("X6") + "\r\n");
        }
    }
}

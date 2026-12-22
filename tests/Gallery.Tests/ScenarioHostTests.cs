using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbi.gallery;
using mbi.platform.hosting;
using mbi.window.core;
using mbiXaddin.PlatformBridge;
using Xunit;

namespace Gallery.Tests
{
    /// <summary>
    /// What the harness itself promises, on made-up scenarios: a scenario settles only when its own predicate
    /// says so, within the bound; an exception a surface throws inside a window message reaches the step
    /// that ran the message, instead of WinForms' own error dialog; and a scenario's size is the client of the
    /// window it shows, the module window from the catalogue included (#1526).
    /// </summary>
    public class ScenarioHostTests
    {
        private static readonly Point OffScreen = new Point(-20000, -20000);

        /// <summary>Far more than any of these steps takes, and far less than a test run waiting on a dialog.</summary>
        private static readonly TimeSpan FailFast = TimeSpan.FromSeconds(10);

        private static Scenario MadeUp(string state, Func<Form> open, Func<Form, bool> isSettled)
        {
            return new Scenario("Made-up surface", state, new[] { ScenarioSize.Content }, ShowMode.Modal,
                open, isSettled, form => new Marker[0]);
        }

        /// <summary>
        /// The checks count only once Shown has arrived, and only a pump delivers it: a settle that never pumps
        /// never sees this predicate turn true.
        /// </summary>
        [Fact]
        public void A_scenario_settles_when_its_predicate_turns_true_and_not_before()
        {
            int checks = 0;
            bool shown = false;
            Scenario scenario = MadeUp("Settles on the third check after Shown", () =>
            {
                var form = new Form();
                form.Shown += (sender, e) => shown = true;
                return form;
            }, form => shown && ++checks >= 3);

            Sta.Run(() =>
            {
                Form form = ScenarioHost.Build(scenario, ScenarioSize.Content);
                try
                {
                    ScenarioHost.ShowAt(form, OffScreen, null);

                    Assert.True(ScenarioHost.Settle(scenario, form, ScenarioHost.SettleBound));
                    Assert.Equal(3, checks);
                }
                finally
                {
                    ScenarioHost.Close(form);
                }
            }, FailFast);
        }

        [Fact]
        public void A_scenario_that_never_settles_is_reported_once_the_bound_has_passed()
        {
            int checks = 0;
            Scenario scenario = MadeUp("Never settles", () => new Form(), form =>
            {
                checks++;
                return false;
            });
            TimeSpan bound = TimeSpan.FromMilliseconds(200);

            Sta.Run(() =>
            {
                Form form = ScenarioHost.Build(scenario, ScenarioSize.Content);
                try
                {
                    ScenarioHost.ShowAt(form, OffScreen, null);
                    var watch = Stopwatch.StartNew();

                    Assert.False(ScenarioHost.Settle(scenario, form, bound));
                    Assert.True(watch.Elapsed >= bound, $"Settle gave up after {watch.ElapsedMilliseconds} ms, before its bound.");
                    Assert.True(checks >= 1, "Settle never asked the scenario whether it had settled.");
                }
                finally
                {
                    ScenarioHost.Close(form);
                }
            }, FailFast);
        }

        /// <summary>The harness steps a shown scenario goes through, in their order.</summary>
        private static readonly string[] Steps = { "ShowAt", "Settle", "Close" };

        /// <summary>
        /// Load runs inside Show, Shown on the first pump after it, FormClosing inside Close: each is a window
        /// message, which WinForms catches itself. Unanswered, its error dialog would hold the test until the STA
        /// bound and lose the cause; in a session with no desktop it would drop the exception and pass.
        /// The steps before the one that runs the handler must not throw, and only that step is asserted to: an
        /// exception held back by one step and thrown by a later one fails here.
        /// </summary>
        [Theory]
        [InlineData("Load", "ShowAt")]
        [InlineData("Shown", "Settle")]
        [InlineData("FormClosing", "Close")]
        public void An_exception_a_surface_throws_in_a_window_message_reaches_the_step_that_ran_it(string handler, string step)
        {
            string message = "thrown in " + handler;
            Scenario scenario = MadeUp("Throws in " + handler, () => Throwing(handler, message), form => true);
            int expected = Array.IndexOf(Steps, step);
            Assert.True(expected >= 0, "No such step in this test: " + step);

            Sta.Run(() =>
            {
                Form form = ScenarioHost.Build(scenario, ScenarioSize.Content);
                try
                {
                    var watch = Stopwatch.StartNew();
                    for (int i = 0; i < expected; i++)
                    {
                        Exception early = Record.Exception(() => RunStep(Steps[i], scenario, form));
                        Assert.True(early == null, $"{Steps[i]} threw before {step}, the step that runs {handler}: {early}");
                    }

                    var thrown = Assert.Throws<InvalidOperationException>(() => RunStep(step, scenario, form));

                    Assert.Equal(message, thrown.Message);
                    Assert.True(watch.Elapsed < ScenarioHost.SettleBound,
                        $"The exception arrived after {watch.ElapsedMilliseconds} ms, not inside the settle bound.");
                }
                finally
                {
                    ScenarioHost.Close(form);
                }
                Assert.True(form.IsDisposed, "The surface was not disposed after its exception.");
            }, FailFast);
        }

        private static void RunStep(string step, Scenario scenario, Form form)
        {
            switch (step)
            {
                case "ShowAt":
                    ScenarioHost.ShowAt(form, OffScreen, null);
                    break;
                case "Settle":
                    ScenarioHost.Settle(scenario, form, ScenarioHost.SettleBound);
                    break;
                case "Close":
                    ScenarioHost.Close(form);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(step), step, "No such step in this test.");
            }
        }

        /// <summary>
        /// A check that the surface rendered draws it into a bitmap, which sends it a paint message: a Paint that
        /// throws there reaches Draw, as one in Load reaches ShowAt. The Paint throws only once armed, after the
        /// surface settled, so a paint the desktop sends while it settles does not throw first.
        /// </summary>
        [Fact]
        public void An_exception_a_surface_throws_while_it_is_drawn_reaches_Draw()
        {
            const string message = "thrown in Paint";
            bool armed = false;
            Scenario scenario = MadeUp("Throws in Paint", () =>
            {
                var form = new Form();
                form.Paint += (sender, e) =>
                {
                    if (armed) throw new InvalidOperationException(message);
                };
                return form;
            }, form => true);

            Sta.Run(() =>
            {
                Form form = ScenarioHost.Build(scenario, ScenarioSize.Content);
                try
                {
                    ScenarioHost.ShowAt(form, OffScreen, null);
                    ScenarioHost.Settle(scenario, form, ScenarioHost.SettleBound);
                    armed = true;

                    var thrown = Assert.Throws<InvalidOperationException>(() => ScenarioHost.Draw(form).Dispose());
                    Assert.Equal(message, thrown.Message);
                }
                finally
                {
                    armed = false;
                    ScenarioHost.Close(form);
                }
            }, FailFast);
        }

        /// <summary>
        /// A scenario's size is the client of the window the capture copies (#1526). The module window draws its own frame:
        /// its <c>WM_NCCALCSIZE</c> gives the client the window's whole top (DrawnFrame.TryNcCalcSize), so a client sized for
        /// Windows' caption came out taller by the caption's height, 30 logical pixels: the least size, 600 x 400, was captured
        /// at 600 x 430. Measured as the capture copies it, shown and settled, and read from Windows (GetClientRect), since
        /// WinForms keeps the client it was asked for until the window next moves. In device pixels at the window's own DPI:
        /// 96 on CI's runner, 144 on the owner's machine. The sizes fit CI's 1,024 x 768 screen, which caps a wider window.
        /// </summary>
        [Theory]
        [InlineData(WindowSizes.MinimumWidth, WindowSizes.MinimumHeight)]
        [InlineData(WindowSizes.SidebarHiddenUpTo + 1, 480)]
        public void The_module_window_is_shown_with_its_scenario_s_size_as_its_client(int width, int height)
        {
            Scenario scenario = ScenarioCatalog.All.Single(s => s.Id == WindowScenarios.Surface + " / clay-light");
            ScenarioSize size = ScenarioSize.Logical(width, height);
            Sta.Run(() => AssertShownClient(scenario, size), FailFast);
        }

        /// <summary>
        /// Any window is shown with its scenario's size as its client, logical or in pixels: one with Windows' frame, as before
        /// #1526, and one that draws its own frame, whose client takes the window's top, as the module window's does, and its
        /// left side too, so that its width is corrected as well as its height. Made and sized in a Per Monitor v2 block, so a
        /// size in pixels is the window's own, with no DPI scaling between the harness and the window.
        /// </summary>
        [Theory]
        [InlineData(false, true)]
        [InlineData(false, false)]
        [InlineData(true, true)]
        [InlineData(true, false)]
        public void A_window_is_shown_with_its_scenario_s_size_as_its_client(bool drawsItsFrame, bool logical)
        {
            Scenario scenario = MadeUp(drawsItsFrame ? "Draws its own frame" : "Windows' frame",
                () => drawsItsFrame ? new DrawsItsFrame() : new Form { ShowInTaskbar = false }, form => form.Visible);
            ScenarioSize size = logical ? ScenarioSize.Logical(500, 300) : new ScenarioSize("500 x 300 pixels", new Size(500, 300));
            Sta.Run(() =>
            {
                using (DpiContext.Enter(DpiAwareness.PerMonitorV2, NativeDpiApi.Instance))
                    AssertShownClient(scenario, size);
            }, FailFast);
        }

        // Builds, shows and settles the scenario as the capture does, then reads its client from Windows in device pixels.
        private static void AssertShownClient(Scenario scenario, ScenarioSize size)
        {
            Form form = ScenarioHost.Build(scenario, size);
            try
            {
                ScenarioHost.ShowAt(form, OffScreen, null);
                Assert.True(ScenarioHost.Settle(scenario, form, ScenarioHost.SettleBound), $"{scenario.Id} at {size} did not settle.");
                using (DpiContext.Enter(DpiAwareness.PerMonitorV2, NativeDpiApi.Instance))
                {
                    Size expected = size.LogicalSize.HasValue ? size.PixelsAt((int)GetDpiForWindow(form.Handle)) : size.ClientSize.Value;
                    Assert.Equal(expected, ClientOf(form.Handle));
                }
            }
            finally
            {
                ScenarioHost.Close(form);
            }
        }

        /// <summary>A window that draws its own frame: its client takes the window's top, as the module window's does, and its left side.</summary>
        private sealed class DrawsItsFrame : Form
        {
            private const int WM_NCCALCSIZE = 0x0083;

            public DrawsItsFrame()
            {
                ShowInTaskbar = false;
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg != WM_NCCALCSIZE || m.WParam == IntPtr.Zero)
                {
                    base.WndProc(ref m);
                    return;
                }
                // As DrawnFrame.TryNcCalcSize, the client's top goes back to the window's; unlike it, so does its left side.
                Rect proposed = Marshal.PtrToStructure<Rect>(m.LParam);
                base.WndProc(ref m);
                Rect client = Marshal.PtrToStructure<Rect>(m.LParam);
                client.Top = proposed.Top;
                client.Left = proposed.Left;
                Marshal.StructureToPtr(client, m.LParam, false);
                m.Result = IntPtr.Zero;
            }
        }

        private static Size ClientOf(IntPtr window)
        {
            Rect client;
            Assert.True(GetClientRect(window, out client), "GetClientRect failed: " + Marshal.GetLastWin32Error());
            return new Size(client.Right - client.Left, client.Bottom - client.Top);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect
        {
            public int Left, Top, Right, Bottom;
        }

        [DllImport("user32.dll", SetLastError = true)] private static extern bool GetClientRect(IntPtr window, out Rect client);
        [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr window);

        private static Form Throwing(string handler, string message)
        {
            var form = new Form();
            switch (handler)
            {
                case "Load":
                    form.Load += (sender, e) => throw new InvalidOperationException(message);
                    break;
                case "Shown":
                    form.Shown += (sender, e) => throw new InvalidOperationException(message);
                    break;
                case "FormClosing":
                    form.FormClosing += (sender, e) => throw new InvalidOperationException(message);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(handler), handler, "No such handler in this test.");
            }
            return form;
        }
    }
}

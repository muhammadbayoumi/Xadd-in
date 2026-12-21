using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbiXaddin.PlatformBridge;
using Platform.Tests.Window;
using Xunit;

namespace Platform.Tests.Hosting
{
    /// <summary>
    /// #1332: the shell window is modeless on Excel's thread, and Excel's loop keeps every keystroke it pumps for itself,
    /// so a digit typed into a focused cell went to the worksheet cell behind the window. <see cref="PumpLikeExcel"/> is
    /// that loop: it dispatches every message but the keys, which it takes. A window on it gets its keys only through
    /// <see cref="NativeKeyRoute"/>, which the shell window asks for when its handle is born.
    /// </summary>
    public class NativeKeyRouteTests
    {
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_KEYUP = 0x0101;
        private const int WM_CHAR = 0x0102;
        private const int WM_KEYFIRST = 0x0100;
        private const int WM_KEYLAST = 0x0109;
        private const int PM_REMOVE = 1;

        // A cell's editor: its text, and the keys WinForms' pre-processing showed it (ProcessCmdKey runs only there).
        private sealed class Cell : TextBox
        {
            public readonly List<Keys> Commands = new List<Keys>();

            protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
            {
                Commands.Add(keyData);
                return base.ProcessCmdKey(ref msg, keyData);
            }
        }

        [Fact]
        public void Without_a_route_the_host_loop_takes_the_keys_typed_into_a_modeless_window()
        {
            // The symptom as it was: the keys never reach the focused box, the host's loop has them.
            Sta.Run(() =>
            {
                using (var owner = new Form { ShowInTaskbar = false })
                using (var window = new Form { ShowInTaskbar = false })
                {
                    var cell = new Cell();
                    window.Controls.Add(cell);
                    window.Show(owner);
                    cell.Focus();

                    List<int> taken = Type(cell, "15");

                    Assert.Equal(string.Empty, cell.Text);
                    Assert.Contains(WM_CHAR, taken);
                }
            });
        }

        [Fact]
        public void A_shell_window_gets_the_keys_typed_into_it_on_the_host_loop()
        {
            Sta.Run(() =>
            {
                using (var owner = new Form { ShowInTaskbar = false })
                using (var window = new ShellWindow(NativeShellWindowApi.Instance, owner.Handle, 300, 200))
                {
                    var cell = new Cell();
                    window.SetContent(cell);
                    owner.Show();
                    window.ShowOwned();
                    cell.Focus();

                    List<int> taken = Type(cell, "15");
                    Post(cell.Handle, WM_KEYDOWN, (int)Keys.Enter);
                    Post(cell.Handle, WM_KEYUP, (int)Keys.Enter);
                    taken.AddRange(PumpLikeExcel());

                    Assert.Equal("15", cell.Text);
                    Assert.Contains(Keys.Enter, cell.Commands);
                    Assert.Empty(taken);
                }
            });
        }

        [Fact]
        public void Keys_aimed_at_the_owner_stay_with_the_host_loop()
        {
            // Excel's own keys still work while Excel is active: a key to the owner is left to its loop untouched.
            Sta.Run(() =>
            {
                using (var owner = new Form { ShowInTaskbar = false })
                using (var window = new ShellWindow(NativeShellWindowApi.Instance, owner.Handle, 300, 200))
                {
                    window.SetContent(new Cell());
                    owner.Show();
                    window.ShowOwned();

                    Post(owner.Handle, WM_KEYDOWN, '7');
                    Post(owner.Handle, WM_CHAR, '7');
                    List<int> taken = PumpLikeExcel();

                    Assert.Equal(new[] { WM_KEYDOWN, WM_CHAR }, taken);
                }
            });
        }

        [Fact]
        public void A_closed_shell_window_leaves_the_loop_as_it_was()
        {
            Sta.Run(() =>
            {
                using (var owner = new Form { ShowInTaskbar = false })
                {
                    var window = new ShellWindow(NativeShellWindowApi.Instance, owner.Handle, 300, 200);
                    window.SetContent(new Cell());
                    window.ShowOwned();
                    window.Close();
                    window.Dispose();

                    using (var other = new Form { ShowInTaskbar = false })
                    {
                        var cell = new Cell();
                        other.Controls.Add(cell);
                        other.Show(owner);

                        List<int> taken = Type(cell, "3");

                        Assert.Equal(string.Empty, cell.Text);
                        Assert.Contains(WM_CHAR, taken);
                    }
                }
            });
        }

        [Fact]
        public void A_route_ends_once_and_refuses_no_window()
        {
            Assert.Throws<ArgumentNullException>(() => new NativeKeyRoute(null));
            Sta.Run(() =>
            {
                using (var window = new Form { ShowInTaskbar = false })
                {
                    Assert.NotEqual(IntPtr.Zero, window.Handle);
                    var route = new NativeKeyRoute(window);
                    Assert.True(route.IsRouting);
                    route.Dispose();
                    Assert.False(route.IsRouting);
                    route.Dispose();
                }
            });
        }

        // Each character as a typed key: WM_CHAR, the message TranslateMessage would make, so no keyboard layout is read.
        private static List<int> Type(Control target, string text)
        {
            foreach (char c in text) Post(target.Handle, WM_CHAR, c);
            return PumpLikeExcel();
        }

        private static void Post(IntPtr hwnd, int message, int wParam) =>
            Assert.True(PostMessage(hwnd, message, new IntPtr(wParam), IntPtr.Zero));

        /// <summary>Excel's loop, as far as keys go: every message but a key is dispatched; the keys it keeps.</summary>
        private static List<int> PumpLikeExcel()
        {
            var taken = new List<int>();
            Msg msg;
            while (PeekMessage(out msg, IntPtr.Zero, 0, 0, PM_REMOVE))
            {
                if (msg.message >= WM_KEYFIRST && msg.message <= WM_KEYLAST)
                {
                    taken.Add(msg.message);
                    continue;
                }

                TranslateMessage(ref msg);
                DispatchMessage(ref msg);
            }

            return taken;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Msg
        {
            public IntPtr hwnd;
            public int message;
            public IntPtr wParam;
            public IntPtr lParam;
            public int time;
            public int ptX;
            public int ptY;
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PeekMessage(out Msg msg, IntPtr hwnd, uint filterMin, uint filterMax, uint remove);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool TranslateMessage(ref Msg msg);

        [DllImport("user32.dll")]
        private static extern IntPtr DispatchMessage(ref Msg msg);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PostMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);
    }
}

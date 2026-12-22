using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.platform.window;
using mbiXaddin.PlatformBridge;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// The keyboard walk through a row of choices (#1299 stage 5): Tab enters on the chosen choice and leaves past the
    /// scrollbar; the arrows move among the choices, choose as they move and wrap at the ends (APG radio group); a
    /// choice the arrows reach on a line out of sight is scrolled into view; and Space, Enter and a letter change nothing
    /// and never reach the workbook. The row sits in a shell window on the real key
    /// route, pumped as Excel pumps (NativeKeyRouteTests), with forty choices at a width that takes seven lines, two shown.
    /// </summary>
    public class ChoiceRowKeyTests
    {
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_KEYUP = 0x0101;
        private const int WM_KEYFIRST = 0x0100;
        private const int WM_KEYLAST = 0x0109;
        private const int PM_NOREMOVE = 0;
        private const int PM_REMOVE = 1;

        private static void WithRow(Action<ChoiceRow, TextBox, TextBox> act)
        {
            Sta.Run(() =>
            {
                using (var owner = new Form { ShowInTaskbar = false })
                using (var window = new ShellWindow(NativeShellWindowApi.Instance, owner.Handle, 300, 200))
                {
                    var before = new TextBox { Dock = DockStyle.Top, TabIndex = 0 };
                    var row = new ChoiceRow("Pile type") { Dock = DockStyle.Top, TabIndex = 1 };
                    var after = new TextBox { Dock = DockStyle.Fill, Multiline = true, TabIndex = 2 };
                    var content = new Panel();
                    // Docked from the back: before at the top, the row under it, after filling the rest.
                    content.Controls.Add(after);
                    content.Controls.Add(row);
                    content.Controls.Add(before);
                    row.SetChoices(Enumerable.Range(1, 40).Select(i => new ChoiceRowItem("P" + i)).ToList(), "P1");
                    window.SetContent(content);
                    owner.Show();
                    window.ShowOwned();
                    PumpLikeExcel();
                    before.Focus();
                    Assert.Equal(before.Handle, GetFocus());
                    Assert.True(row.ChoicesScrollBar.Visible, "Forty choices at this width pass the row's two lines.");
                    act(row, before, after);
                }
            });
        }

        [Fact]
        public void Tab_enters_on_the_chosen_choice_and_leaves_past_the_scrollbar()
        {
            WithRow((row, before, after) =>
            {
                row.Buttons[4].Checked = true;

                Assert.Empty(Press(Keys.Tab));
                Assert.Equal(row.Buttons[4].Handle, GetFocus());

                Assert.Empty(Press(Keys.Tab));
                Assert.Equal(after.Handle, GetFocus());

                Assert.Empty(PressWithShift(Keys.Tab));
                Assert.Equal(row.Buttons[4].Handle, GetFocus());
                Assert.Equal("P5", row.Chosen);
            });
        }

        [Fact]
        public void The_arrows_move_among_the_choices_and_choose_as_they_move()
        {
            WithRow((row, before, after) =>
            {
                var chose = new List<string>();
                row.Chose += (s, e) => chose.Add(row.Chosen);
                List<string> diag = DIAG1299c_Watch(row);
                Press(Keys.Tab);

                Assert.Empty(Press(Keys.Right));
                Assert.Equal(row.Buttons[1].Handle, GetFocus());
                Assert.Empty(Press(Keys.Down));
                Assert.Equal(row.Buttons[2].Handle, GetFocus());
                Assert.Empty(Press(Keys.Left));
                Assert.Empty(Press(Keys.Up));

                Assert.Equal(row.Buttons[0].Handle, GetFocus());
                Assert.True(chose.SequenceEqual(new[] { "P2", "P3", "P2", "P1" }), "DIAG1299c chose [" + string.Join(", ", chose) + "]: " + string.Join(" | ", diag));
                Assert.Equal(new[] { "P2", "P3", "P2", "P1" }, chose);
                Assert.Equal(1, row.Buttons.Count(b => b.Checked));
                Assert.Equal(1, row.Buttons.Count(b => b.TabStop));
            });
        }

        [Fact]
        public void An_arrow_wraps_at_the_ends_and_brings_a_choice_out_of_sight_into_view()
        {
            WithRow((row, before, after) =>
            {
                List<string> diag = DIAG1299c_Watch(row);
                Press(Keys.Tab);
                Assert.Equal(0, row.ChoicesScrolled);

                // From the first choice back to the last, on the last line, which the row does not show until it scrolls.
                Assert.Empty(Press(Keys.Left));

                RadioButton last = row.Buttons[39];
                Assert.Equal(last.Handle, GetFocus());
                Assert.True(row.Chosen == "P40", "DIAG1299c chosen " + row.Chosen + ": " + string.Join(" | ", diag));
                Assert.Equal("P40", row.Chosen);
                Assert.True(row.ChoicesScrolled > 0);
                Assert.InRange(last.Top, 0, last.Parent.ClientSize.Height - last.Height);

                // And on to the first again, which the row scrolls back to.
                Assert.Empty(Press(Keys.Right));
                Assert.Equal(row.Buttons[0].Handle, GetFocus());
                Assert.Equal(0, row.ChoicesScrolled);
            });
        }

        [Fact]
        public void Space_Enter_and_a_letter_leave_the_choice_where_it_is_and_never_reach_the_workbook()
        {
            WithRow((row, before, after) =>
            {
                var chose = new List<string>();
                row.Chose += (s, e) => chose.Add(row.Chosen);
                Press(Keys.Tab);
                Assert.Empty(Press(Keys.Right));
                chose.Clear();

                // The focused choice is already chosen, as the arrows chose it: Space presses it again, and Enter and a
                // letter have nothing to do here. None of them is handed on to Excel, so none types into a cell.
                foreach (Keys key in new[] { Keys.Space, Keys.Enter, Keys.Q })
                {
                    Assert.Empty(Press(key));
                    Assert.Equal(row.Buttons[1].Handle, GetFocus());
                    Assert.Equal("P2", row.Chosen);
                }

                Assert.Empty(chose);
                Assert.Equal(1, row.Buttons.Count(b => b.Checked));
            });
        }

        [Fact]
        public void A_screen_reader_reads_the_names_and_hears_a_new_line_while_on_a_choice()
        {
            // What UI Automation reads (stage 5 round 2, should fix 3): the row is a group named by its label, each choice a
            // radio button named by its mark, checked where chosen, described by why it carries the error glyph; the line is
            // the group's description. A line that changes while the focus is on a choice is said as a notification.
            WithRow((row, before, after) =>
            {
                string dot = " " + (char)0xB7 + " ";
                row.SetChoices(new[] { new ChoiceRowItem("P1"), new ChoiceRowItem("P2", "Not drawn (Error)"), new ChoiceRowItem("P3") }, "P1");
                row.SetLine(new[] { new ChoiceRowRun("P1"), new ChoiceRowRun("cover ", "75 mm") });

                Assert.Equal(AccessibleRole.Grouping, row.AccessibilityObject.Role);
                Assert.Equal("Pile type", row.AccessibilityObject.Name);
                Assert.Equal("P1" + dot + "cover 75 mm", row.AccessibilityObject.Description);
                Assert.Equal(new[] { "P1", "P2", "P3" }, row.Buttons.Select(b => b.AccessibilityObject.Name));
                Assert.All(row.Buttons, b => Assert.Equal(AccessibleRole.RadioButton, b.AccessibilityObject.Role));
                Assert.Equal(new[] { true, false, false }, row.Buttons.Select(b => (b.AccessibilityObject.State & AccessibleStates.Checked) != 0));
                Assert.Equal(new[] { null, "Not drawn (Error)", null }, row.Buttons.Select(b => b.AccessibilityObject.Description));

                // While the focus is elsewhere, a new line is only the description: nothing is said over what the user does.
                row.SetLine(new[] { new ChoiceRowRun("P1"), new ChoiceRowRun("cover ", "60 mm") });
                Assert.Null(row.LastAnnouncement);

                Assert.Empty(Press(Keys.Tab));
                Assert.Equal(row.Buttons[0].Handle, GetFocus());
                row.SetLine(new[] { new ChoiceRowRun("P1"), new ChoiceRowRun("cover ", "50 mm") });
                Assert.Equal("P1" + dot + "cover 50 mm", row.LastAnnouncement);
                Assert.True(row.LastAnnouncementRaised);
            });
        }

        // DIAG1299c: temporary, for #1299's diagnosis of arrows that move the focus and choose nothing. What the thread's key
        // state said as the focus reached each choice: WinForms' RadioButton.OnEnter chooses only with no mouse button down and
        // Tab up, and only when validation was not cancelled.
        private static List<string> DIAG1299c_Watch(ChoiceRow row)
        {
            var log = new List<string>();
            foreach (RadioButton each in row.Buttons)
            {
                RadioButton button = each;
                button.GotFocus += (s, e) => log.Add("focus " + button.Text + " " + DIAG1299c_State(button));
                button.Enter += (s, e) => log.Add("enter " + button.Text + " " + DIAG1299c_State(button));
            }
            return log;
        }

        private static string DIAG1299c_State(Control control)
        {
            PropertyInfo cancelled = typeof(Control).GetProperty("ValidationCancelled", BindingFlags.NonPublic | BindingFlags.Instance);
            IntPtr root = DIAG1299c_GetAncestor(control.Handle, 2);
            return "Tab=" + DIAG1299c_GetKeyState(0x09) + " Shift=" + DIAG1299c_GetKeyState(0x10) + " L=" + DIAG1299c_GetKeyState(0x01)
                + " R=" + DIAG1299c_GetKeyState(0x02) + " M=" + DIAG1299c_GetKeyState(0x04) + " X1=" + DIAG1299c_GetKeyState(0x05)
                + " X2=" + DIAG1299c_GetKeyState(0x06) + " buttons=" + Control.MouseButtons + " cancelled=" + cancelled?.GetValue(control)
                + " active=" + (DIAG1299c_GetActiveWindow() == root) + " fg=" + (DIAG1299c_GetForegroundWindow() == root)
                + " asyncL=" + DIAG1299c_GetAsyncKeyState(0x01) + " asyncTab=" + DIAG1299c_GetAsyncKeyState(0x09);
        }

        // DIAG1299c: the mechanism's prediction made to happen: a Tab or a left button that the thread's key state holds down
        // while an arrow moves the focus. If that is the mechanism, the focus moves and nothing is chosen.
        [Theory]
        [InlineData(0x09)]
        [InlineData(0x01)]
        public void DIAG1299c_a_key_the_thread_holds_down_stops_the_arrows_choosing(int held)
        {
            WithRow((row, before, after) =>
            {
                var chose = new List<string>();
                row.Chose += (s, e) => chose.Add(row.Chosen);
                Press(Keys.Tab);
                var state = new byte[256];
                Assert.True(GetKeyboardState(state));
                byte was = state[held];
                state[held] = 0x80;
                Assert.True(SetKeyboardState(state));
                try
                {
                    Assert.Empty(Press(Keys.Right));
                }
                finally
                {
                    state[held] = was;
                    SetKeyboardState(state);
                }
                Assert.Equal(row.Buttons[1].Handle, GetFocus());
                Assert.Empty(chose);
            });
        }

        [DllImport("user32.dll", EntryPoint = "GetKeyState")]
        private static extern short DIAG1299c_GetKeyState(int key);

        [DllImport("user32.dll", EntryPoint = "GetAsyncKeyState")]
        private static extern short DIAG1299c_GetAsyncKeyState(int key);

        [DllImport("user32.dll", EntryPoint = "GetActiveWindow")]
        private static extern IntPtr DIAG1299c_GetActiveWindow();

        [DllImport("user32.dll", EntryPoint = "GetForegroundWindow")]
        private static extern IntPtr DIAG1299c_GetForegroundWindow();

        [DllImport("user32.dll", EntryPoint = "GetAncestor")]
        private static extern IntPtr DIAG1299c_GetAncestor(IntPtr hwnd, int flags);

        private static List<int> Press(Keys key)
        {
            Post(GetFocus(), WM_KEYDOWN, (int)key);
            List<int> taken = PumpLikeExcel();
            Post(GetFocus(), WM_KEYUP, (int)key);
            taken.AddRange(PumpLikeExcel());
            return taken;
        }

        // A key pressed while Shift is held: the thread's key state says Shift is down, as Windows' own would.
        private static List<int> PressWithShift(Keys key)
        {
            var state = new byte[256];
            Assert.True(GetKeyboardState(state));
            byte shift = state[(int)Keys.ShiftKey];
            state[(int)Keys.ShiftKey] = 0x80;
            Assert.True(SetKeyboardState(state));
            try
            {
                return Press(key);
            }
            finally
            {
                state[(int)Keys.ShiftKey] = shift;
                SetKeyboardState(state);
            }
        }

        private static void Post(IntPtr hwnd, int message, int wParam)
        {
            IntPtr lParam = message == WM_KEYUP ? new IntPtr(unchecked((int)0xC0000001)) : new IntPtr(1);
            Assert.True(PostMessage(hwnd, message, new IntPtr(wParam), lParam));
        }

        // Excel's loop, as far as keys go (NativeKeyRouteTests.PumpLikeExcel): every message but a key is dispatched.
        private static List<int> PumpLikeExcel()
        {
            var taken = new List<int>();
            Msg msg;
            while (PeekMessage(out msg, IntPtr.Zero, 0, 0, PM_NOREMOVE) && PeekMessage(out msg, IntPtr.Zero, 0, 0, PM_REMOVE))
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

        [DllImport("user32.dll")]
        private static extern IntPtr GetFocus();

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetKeyboardState(byte[] state);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetKeyboardState(byte[] state);
    }
}

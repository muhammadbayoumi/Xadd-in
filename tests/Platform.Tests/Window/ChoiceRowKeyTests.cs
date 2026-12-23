using System;
using System.Collections.Generic;
using System.Linq;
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
    /// They run alone (<see cref="ActiveWindowTests"/>).
    /// </summary>
    [Collection(ActiveWindowTests.Name)]
    public class ChoiceRowKeyTests
    {
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_KEYUP = 0x0101;
        private const int WM_KEYFIRST = 0x0100;
        private const int WM_KEYLAST = 0x0109;
        private const int PM_NOREMOVE = 0;
        private const int PM_REMOVE = 1;

        private static void WithRow(Action<ChoiceRow, TextBox, TextBox> act, Keys heldFromTheStart = Keys.None)
        {
            Sta.Run(() =>
            {
                if (heldFromTheStart != Keys.None) Hold(heldFromTheStart);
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
                    // The walk starts from a key state with nothing down. A thread's key state can say that a key or a mouse
                    // button is down which no test pressed, and this thread never reads its release: a run's left button
                    // (#1299 stage 5 round 3). WinForms' RadioButton then moves on an arrow without choosing, and Shift
                    // turns Tab back.
                    Assert.True(SetKeyboardState(new byte[256]));
                    act(row, before, after);
                }
            });
        }

        // The window's link (#1439) on the same route: Tab reaches it, and Enter follows it and never reaches the workbook.
        [Fact]
        public void Tab_reaches_a_link_and_Enter_follows_it()
        {
            WithRow((row, before, after) =>
            {
                int followed = 0;
                var link = new LinkLine("Not drawn: P1 (Error)", WindowTheme.From(Oxygen.Tokens.PackRegistry.ClayLight)) { Dock = DockStyle.Top, TabIndex = 0 };
                link.LinkClicked += (sender, e) => followed++;
                row.Parent.Controls.Add(link);
                before.TabIndex = 0;
                link.TabIndex = 1;
                row.TabIndex = 2;
                after.TabIndex = 3;

                Assert.Empty(Press(Keys.Tab));
                Assert.Equal(link.Handle, GetFocus());
                Assert.Empty(Press(Keys.Enter));
                Assert.Equal(1, followed);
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
        public void A_change_during_a_press_waits_for_its_end_so_the_press_is_not_lost()
        {
            // A value typed in a table and left open is entered as the pointer presses a choice, and the read it causes marks
            // the chosen type between the button's down and its up. The mark widened P1, so P2 moved from under the pointer,
            // and the focus went back to P1: either way Windows takes the press for no click (#1299 stage 7).
            WithRow((row, before, after) =>
            {
                List<ChoiceRowItem> marked = row.Items.ToList();
                marked[0] = new ChoiceRowItem("P1", "Not drawn (Error)");
                RadioButton second = row.Buttons[1];
                System.Drawing.Rectangle at = second.Bounds;

                SendMessage(second.Handle, WM_LBUTTONDOWN, (IntPtr)1, (IntPtr)((5 << 16) | 5));
                row.SetChoices(marked, "P1");
                row.SetLine(new[] { new ChoiceRowRun("P1"), new ChoiceRowRun("Not drawn (Error)") });

                Assert.Equal(at, second.Bounds);
                Assert.Equal(second.Handle, GetFocus());
                Assert.True(second.Capture);

                // The press ends elsewhere: the row then shows what it was given.
                second.Capture = false;
                Assert.True(second.Left > at.Left, "P1's mark takes its room once the press is over.");
                Assert.False(row.LineBounds.IsEmpty);
            });
        }

        private const int WM_LBUTTONDOWN = 0x0201;

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [Fact]
        public void The_arrows_move_among_the_choices_and_choose_as_they_move()
        {
            WithRow((row, before, after) =>
            {
                var chose = new List<string>();
                row.Chose += (s, e) => chose.Add(row.Chosen);
                Press(Keys.Tab);

                Assert.Empty(Press(Keys.Right));
                Assert.Equal(row.Buttons[1].Handle, GetFocus());
                Assert.Empty(Press(Keys.Down));
                Assert.Equal(row.Buttons[2].Handle, GetFocus());
                Assert.Empty(Press(Keys.Left));
                Assert.Empty(Press(Keys.Up));

                Assert.Equal(row.Buttons[0].Handle, GetFocus());
                Assert.Equal(new[] { "P2", "P3", "P2", "P1" }, chose);
                Assert.Equal(1, row.Buttons.Count(b => b.Checked));
                Assert.Equal(1, row.Buttons.Count(b => b.TabStop));
            });
        }

        [Theory]
        [InlineData(Keys.LButton)]
        [InlineData(Keys.ShiftKey)]
        public void The_arrows_choose_though_the_thread_began_with_a_button_or_Shift_down(Keys held)
        {
            // A run lost the arrows' test so (#1299 stage 5 round 3): the thread's key state said the left button was down
            // from the first choice on, which no test pressed, and WinForms' RadioButton chooses on an arrow only while no
            // mouse button is down. Shift down would turn Tab back.
            WithRow((row, before, after) =>
            {
                var chose = new List<string>();
                row.Chose += (s, e) => chose.Add(row.Chosen);
                Press(Keys.Tab);
                Assert.Empty(Press(Keys.Right));
                Assert.Empty(Press(Keys.Down));

                Assert.Equal(row.Buttons[2].Handle, GetFocus());
                Assert.Equal(new[] { "P2", "P3" }, chose);
            }, held);
        }

        [Fact]
        public void An_arrow_wraps_at_the_ends_and_brings_a_choice_out_of_sight_into_view()
        {
            WithRow((row, before, after) =>
            {
                Press(Keys.Tab);
                Assert.Equal(0, row.ChoicesScrolled);

                // From the first choice back to the last, on the last line, which the row does not show until it scrolls.
                Assert.Empty(Press(Keys.Left));

                RadioButton last = row.Buttons[39];
                Assert.Equal(last.Handle, GetFocus());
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

        private static List<int> Press(Keys key)
        {
            Post(GetFocus(), WM_KEYDOWN, (int)key);
            List<int> taken = PumpLikeExcel();
            Post(GetFocus(), WM_KEYUP, (int)key);
            taken.AddRange(PumpLikeExcel());
            return taken;
        }

        // Sets a key down in this thread's key state, as a key or a mouse button no test pressed can be (see WithRow).
        private static void Hold(Keys key)
        {
            var state = new byte[256];
            Assert.True(GetKeyboardState(state));
            state[(int)key] = 0x80;
            Assert.True(SetKeyboardState(state));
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

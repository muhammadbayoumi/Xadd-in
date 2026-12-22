using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbi.platform.designsystem;
using mbi.platform.window;
using mbi.window.core;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// How a message box's buttons map onto the card (#995 part 2a): the labels, and the answer each press, Esc and the X
    /// give the caller. Cancel, Esc and the X all answer the card's Cancel (AlertCardTests holds that), so one row covers
    /// them.
    /// </summary>
    public class CardAnswersTests
    {
        [Theory]
        // buttons, action label, second label, action →, second →, Cancel/Esc/X →
        [InlineData(MessageBoxButtons.OK, null, null, DialogResult.OK, DialogResult.OK, DialogResult.OK)]
        [InlineData(MessageBoxButtons.OKCancel, "OK", null, DialogResult.OK, DialogResult.Cancel, DialogResult.Cancel)]
        [InlineData(MessageBoxButtons.YesNo, "Yes", null, DialogResult.Yes, DialogResult.No, DialogResult.No)]
        [InlineData(MessageBoxButtons.YesNoCancel, "Yes", "No", DialogResult.Yes, DialogResult.No, DialogResult.Cancel)]
        [InlineData(MessageBoxButtons.RetryCancel, "Retry", null, DialogResult.Retry, DialogResult.Cancel, DialogResult.Cancel)]
        public void Each_box_maps_its_labels_and_answers(MessageBoxButtons buttons, string action, string second,
            DialogResult onAction, DialogResult onSecond, DialogResult onCancel)
        {
            Assert.True(CardAnswers.Maps(buttons));
            CardAnswers answers = CardAnswers.For(buttons);
            Assert.Equal(action, answers.ActionLabel);
            Assert.Equal(second, answers.SecondLabel);
            Assert.Equal(onAction, answers.Map(DialogResult.OK));
            Assert.Equal(onSecond, answers.Map(DialogResult.No));
            Assert.Equal(onCancel, answers.Map(DialogResult.Cancel));
            // A form closed by other means (Alt+F4) answers None or Cancel: both read as Cancel.
            Assert.Equal(onCancel, answers.Map(DialogResult.None));
        }

        [Fact]
        public void A_card_with_no_action_never_answers_the_action_and_one_with_no_second_never_answers_it()
        {
            // OK has no action: an OK from the card (impossible today) still reads as the box's acknowledgement.
            Assert.Equal(DialogResult.OK, CardAnswers.For(MessageBoxButtons.OK).Map(DialogResult.OK));
            // OKCancel has no second answer: a No from the card reads as Cancel, never as a press nobody made.
            Assert.Equal(DialogResult.Cancel, CardAnswers.For(MessageBoxButtons.OKCancel).Map(DialogResult.No));
        }

        [Fact]
        public void AbortRetryIgnore_has_no_card_and_stays_on_Windows_box()
        {
            Assert.False(CardAnswers.Maps(MessageBoxButtons.AbortRetryIgnore));
            Assert.Throws<NotSupportedException>(() => CardAnswers.For(MessageBoxButtons.AbortRetryIgnore));
        }
    }

    /// <summary>
    /// The card alone, owned by a window that is not the mbi window (Excel's for a ribbon message; #995 part 2a, #887 Q1
    /// 1A and 1C): owned, centred on its owner, never TopMost, made inside a Per-Monitor v2 context at the owner's DPI;
    /// with no owner it is centred on the screen. Run on a hidden desktop only.
    /// </summary>
    public class CardAloneTests
    {
        private static readonly WindowTheme Clay = WindowTheme.From(PackRegistry.ClayLight);

        private sealed class NativeOwner : IWin32Window
        {
            public NativeOwner(IntPtr handle) => Handle = handle;
            public IntPtr Handle { get; }
        }

        [Fact]
        public void The_card_is_owned_by_the_given_window_centred_on_it_and_never_TopMost() => Sta.Run(() =>
        {
            using (var window = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(100, 80, 900, 640) })
            {
                window.Show();
                // Excel's window reaches the card as a bare handle, not a Form.
                foreach (IWin32Window owner in new IWin32Window[] { window, new NativeOwner(window.Handle) })
                {
                    IntPtr ownedBy = IntPtr.Zero;
                    bool top = true;
                    Rectangle card = Rectangle.Empty;
                    DialogResult answer = AlertCard.ShowAlone(owner, 96, Clay, null, null, "Sync complete", "Your data are current.",
                        null, ButtonEmphasis.Primary, null, c => c.Shown += (s, e) =>
                        {
                            ownedBy = GetWindow(c.Handle, GW_OWNER);
                            top = c.TopMost;
                            card = c.Bounds;
                            c.DialogResult = DialogResult.Cancel;
                        });
                    Assert.Equal(window.Handle, ownedBy);
                    Assert.False(top);
                    Point mid = Centre(window.Bounds), at = Centre(card);
                    Assert.InRange(at.X, mid.X - 1, mid.X + 1);
                    Assert.InRange(at.Y, mid.Y - 1, mid.Y + 1);
                    Assert.Equal(DialogResult.Cancel, answer);
                }
            }
        });

        [Fact]
        public void With_no_owner_the_card_is_centred_on_the_screen() => Sta.Run(() =>
        {
            Rectangle card = Rectangle.Empty, area = Rectangle.Empty;
            bool top = true;
            AlertCard.ShowAlone(null, 96, Clay, null, null, "Sync complete", "Your data are current.", null, ButtonEmphasis.Primary, null,
                c => c.Shown += (s, e) =>
                {
                    card = c.Bounds;
                    area = Screen.FromHandle(c.Handle).WorkingArea;
                    top = c.TopMost;
                    c.DialogResult = DialogResult.Cancel;
                });
            Point mid = Centre(area), at = Centre(card);
            Assert.InRange(at.X, mid.X - 1, mid.X + 1);
            Assert.InRange(at.Y, mid.Y - 1, mid.Y + 1);
            Assert.False(top);
        });

        [Fact]
        public void The_card_is_made_inside_a_per_monitor_v2_context_at_the_owner_s_DPI_and_the_thread_s_is_restored() => Sta.Run(() =>
        {
            using (var window = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(0, 0, 900, 700) })
            {
                window.Show();
                var api = new AlertCardTests.FakeDpiApi();
                int setsWhileOpen = -1, width = 0;
                AlertCard.ShowAlone(window, 144, Clay, null, api, "Sync complete", "Your data are current.", null, ButtonEmphasis.Primary, null,
                    c => c.Shown += (s, e) =>
                    {
                        setsWhileOpen = api.Sets.Count;
                        width = c.ClientSize.Width;
                        c.DialogResult = DialogResult.Cancel;
                    });
                Assert.Equal(new[] { mbi.platform.hosting.DpiAwareness.PerMonitorV2 }, api.Asked);
                Assert.Equal(1, setsWhileOpen);
                // Clay's 400 at 150 %.
                Assert.Equal(600, width);
                Assert.Equal(new[] { AlertCardTests.FakeDpiApi.PerMonitorV2, AlertCardTests.FakeDpiApi.Old }, api.Sets);
            }
        });

        [Theory]
        [InlineData(MessageBoxButtons.OK, "cancel", DialogResult.OK)]
        [InlineData(MessageBoxButtons.OKCancel, "action", DialogResult.OK)]
        [InlineData(MessageBoxButtons.OKCancel, "cancel", DialogResult.Cancel)]
        [InlineData(MessageBoxButtons.YesNo, "action", DialogResult.Yes)]
        [InlineData(MessageBoxButtons.YesNo, "cancel", DialogResult.No)]
        [InlineData(MessageBoxButtons.YesNo, "x", DialogResult.No)]
        [InlineData(MessageBoxButtons.YesNoCancel, "action", DialogResult.Yes)]
        [InlineData(MessageBoxButtons.YesNoCancel, "second", DialogResult.No)]
        [InlineData(MessageBoxButtons.YesNoCancel, "cancel", DialogResult.Cancel)]
        [InlineData(MessageBoxButtons.YesNoCancel, "esc", DialogResult.Cancel)]
        [InlineData(MessageBoxButtons.RetryCancel, "action", DialogResult.Retry)]
        [InlineData(MessageBoxButtons.RetryCancel, "esc", DialogResult.Cancel)]
        public void A_shown_card_answers_as_CardAnswers_maps_it(MessageBoxButtons buttons, string press, DialogResult expected) => Sta.Run(() =>
        {
            using (var window = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(0, 0, 900, 700) })
            {
                window.Show();
                CardAnswers answers = CardAnswers.For(buttons);
                string focused = null;
                DialogResult card = AlertCard.ShowAlone(window, 96, Clay, null, null, "Excel is Running", "Close the other windows?",
                    answers.ActionLabel, ButtonEmphasis.Primary, answers.SecondLabel, c => c.Shown += (s, e) =>
                    {
                        focused = c.ActiveControl?.Name;
                        if (press == "esc") Escape(c);
                        else if (press == "x") Click(c.Controls["x"]);
                        else ((Button)c.Controls[press]).PerformClick();
                    });
                // Q6 6A: whatever the caller's default button, Cancel holds the first focus.
                Assert.Equal("cancel", focused);
                Assert.Equal(expected, answers.Map(card));
            }
        });

        private static void Escape(AlertCard card) =>
            typeof(AlertCard).GetMethod("ProcessDialogKey", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(card, new object[] { Keys.Escape });

        private static Point Centre(Rectangle r) => new Point(r.Left + r.Width / 2, r.Top + r.Height / 2);

        private static void Click(Control control) =>
            typeof(Control).GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(control, new object[] { EventArgs.Empty });

        private const uint GW_OWNER = 4;

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);
    }
}

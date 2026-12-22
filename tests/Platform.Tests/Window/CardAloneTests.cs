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
    /// How a message box's buttons map onto the card (#995 part 2a): the label, and the answer each press, Esc and the X
    /// give the caller. Cancel, Esc and the X all answer the card's Cancel (AlertCardTests holds that), so one row covers
    /// them. YesNo and YesNoCancel stay on Windows' own box until 2c/2d (#1588 gate, MUST-1).
    /// </summary>
    public class CardAnswersTests
    {
        [Theory]
        // buttons, action label, action →, Cancel/Esc/X →
        [InlineData(MessageBoxButtons.OK, null, DialogResult.OK, DialogResult.OK)]
        [InlineData(MessageBoxButtons.OKCancel, "OK", DialogResult.OK, DialogResult.Cancel)]
        [InlineData(MessageBoxButtons.RetryCancel, "Retry", DialogResult.Retry, DialogResult.Cancel)]
        public void Each_box_on_the_card_maps_its_label_and_answers(MessageBoxButtons buttons, string action,
            DialogResult onAction, DialogResult onCancel)
        {
            Assert.True(CardAnswers.Maps(buttons));
            CardAnswers answers = CardAnswers.For(buttons);
            Assert.Equal(action, answers.ActionLabel);
            Assert.Equal(onAction, answers.Map(DialogResult.OK));
            Assert.Equal(onCancel, answers.Map(DialogResult.Cancel));
            // A No or a form closed by other means (Alt+F4, None) reads as Cancel, never as a press nobody made.
            Assert.Equal(onCancel, answers.Map(DialogResult.No));
            Assert.Equal(onCancel, answers.Map(DialogResult.None));
        }

        [Theory]
        // "Unsaved Work Detected" stops only on Yes: on the card four ways out of five would answer No and lose work.
        [InlineData(MessageBoxButtons.YesNo)]
        [InlineData(MessageBoxButtons.YesNoCancel)]
        [InlineData(MessageBoxButtons.AbortRetryIgnore)]
        public void Boxes_whose_Cancel_is_not_safe_stay_on_Windows_box(MessageBoxButtons buttons)
        {
            Assert.False(CardAnswers.Maps(buttons));
            Assert.Throws<NotSupportedException>(() => CardAnswers.For(buttons));
            bool shown = false;
            Assert.Equal(DialogResult.None, CardAnswers.Ask(buttons, label => { shown = true; return DialogResult.OK; }));
            Assert.False(shown);
        }

        [Theory]
        [InlineData(MessageBoxButtons.OK, DialogResult.Cancel, null, DialogResult.OK)]
        [InlineData(MessageBoxButtons.OKCancel, DialogResult.OK, "OK", DialogResult.OK)]
        [InlineData(MessageBoxButtons.OKCancel, DialogResult.Cancel, "OK", DialogResult.Cancel)]
        [InlineData(MessageBoxButtons.RetryCancel, DialogResult.OK, "Retry", DialogResult.Retry)]
        [InlineData(MessageBoxButtons.RetryCancel, DialogResult.Cancel, "Retry", DialogResult.Cancel)]
        public void Ask_shows_the_card_with_its_label_and_maps_its_answer(MessageBoxButtons buttons, DialogResult card,
            string label, DialogResult expected)
        {
            string shownWith = "not shown";
            Assert.Equal(expected, CardAnswers.Ask(buttons, l => { shownWith = l; return card; }));
            Assert.Equal(label, shownWith);
        }

        [Theory]
        [InlineData(false, DialogResult.OK, ButtonEmphasis.Primary, true)]
        [InlineData(true, DialogResult.OK, ButtonEmphasis.Destructive, true)]
        [InlineData(true, DialogResult.Cancel, ButtonEmphasis.Destructive, false)]
        [InlineData(false, DialogResult.No, ButtonEmphasis.Primary, false)]
        public void Confirm_reads_destructive_in_red_and_only_the_action_confirms(bool destructive, DialogResult card,
            ButtonEmphasis emphasis, bool confirmed)
        {
            ButtonEmphasis? asked = null;
            Assert.Equal(confirmed, CardAnswers.Confirm(destructive, e => { asked = e; return card; }));
            Assert.Equal(emphasis, asked);
        }
    }

    /// <summary>
    /// The confirm label's checks (#1588 gate, SHOULD-1): the rules that do not depend on the DPI, checked before anything
    /// else, and the width, checked at the card's real DPI, where GDI's widths do not scale linearly.
    /// </summary>
    public class CardLabelCheckTests
    {
        [Theory]
        [InlineData("Apply settings")]
        [InlineData("WWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWW")]
        public void The_words_check_takes_1_to_32_characters_with_no_white_space_at_either_end(string label)
        {
            AlertCard.CheckLabelWords(label);
        }

        [Theory]
        [InlineData("WWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWW")] // 33
        [InlineData(" Apply")]
        [InlineData("Apply ")]
        [InlineData("")]
        [InlineData(null)]
        public void The_words_check_refuses_what_ConfirmRequest_refuses(string label)
        {
            Assert.Throws<ArgumentException>(() => AlertCard.CheckLabelWords(label));
        }

        [Fact]
        public void A_label_that_fits_at_96_can_be_refused_at_168_so_the_width_is_checked_at_the_real_DPI() => Sta.Run(() =>
        {
            string label = new string('W', 26) + new string('\u2014', 6);
            AlertCard.CheckLabelWords(label);
            AlertCard.CheckConfirmLabel(label, 96);
            Assert.Throws<ArgumentException>(() => AlertCard.CheckConfirmLabel(label, 168));
        });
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
                // Another window is the active one, so a card shown with no owner would be owned by it, not by the given one.
                using (var other = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(1100, 80, 300, 200) })
                {
                other.Show();
                other.Activate();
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
        [InlineData(MessageBoxButtons.OK, "x", DialogResult.OK)]
        [InlineData(MessageBoxButtons.OKCancel, "action", DialogResult.OK)]
        [InlineData(MessageBoxButtons.OKCancel, "cancel", DialogResult.Cancel)]
        [InlineData(MessageBoxButtons.OKCancel, "esc", DialogResult.Cancel)]
        [InlineData(MessageBoxButtons.RetryCancel, "action", DialogResult.Retry)]
        [InlineData(MessageBoxButtons.RetryCancel, "x", DialogResult.Cancel)]
        [InlineData(MessageBoxButtons.RetryCancel, "esc", DialogResult.Cancel)]
        public void A_shown_card_answers_as_CardAnswers_maps_it(MessageBoxButtons buttons, string press, DialogResult expected) => Sta.Run(() =>
        {
            using (var window = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(0, 0, 900, 700) })
            {
                window.Show();
                string focused = null;
                DialogResult answer = CardAnswers.Ask(buttons, label => AlertCard.ShowAlone(window, 96, Clay, null, null, "Sync failed",
                    "Try again?", label, ButtonEmphasis.Primary, null, c => c.Shown += (s, e) =>
                    {
                        focused = c.ActiveControl?.Name;
                        if (press == "esc") Escape(c);
                        else if (press == "x") Click(c.Controls["x"]);
                        else ((Button)c.Controls[press]).PerformClick();
                    }));
                // Q6 6A: whatever the caller's default button, Cancel holds the first focus.
                Assert.Equal("cancel", focused);
                Assert.Equal(expected, answer);
            }
        });

        [Theory]
        [InlineData(ButtonEmphasis.Primary)]
        [InlineData(ButtonEmphasis.Destructive)]
        public void ShowAlone_gives_the_action_its_emphasis(ButtonEmphasis emphasis) => Sta.Run(() =>
        {
            using (var window = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(0, 0, 900, 700) })
            {
                window.Show();
                ButtonEmphasis? kind = null;
                AlertCard.ShowAlone(window, 96, Clay, null, null, "Delete page?", null, "Delete", emphasis, null, c => c.Shown += (s, e) =>
                {
                    kind = ((AlertCard.CardButton)c.Controls["action"]).Kind;
                    c.DialogResult = DialogResult.Cancel;
                });
                Assert.Equal(emphasis, kind);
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

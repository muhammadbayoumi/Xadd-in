using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using mbi.platform.designsystem;
using mbi.platform.window;
using mbi.window.core;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// The dialog family's card (#887, build part 1, #994): the label's contract at four scales (#822), its keys, focus and
    /// tab order (Q6 6A, Q10 10A, Q11 11A), a body that scrolls, its look per pack (Q5), and its contrast per pack (WCAG
    /// 2.2 AA: 4.5 for words, 3 for the focus ring).
    /// </summary>
    public class AlertCardTests
    {
        private static readonly Pack[] Packs = { PackRegistry.ClayLight, PackRegistry.ClayDark, PackRegistry.SupabaseLight, PackRegistry.SupabaseDark };
        private static readonly int[] Dpis = { 96, 120, 144, 192 };

        private static AlertCard Card(Pack pack, string action = "Delete page", ButtonEmphasis emphasis = ButtonEmphasis.Destructive,
            string second = null, string message = "The page and its tables are removed.", int maxHeight = 0) =>
            new AlertCard(WindowTheme.From(pack), 96, "Delete \u201CBar schedule\u201D?", message, action, emphasis, second, null, maxHeight);

        [Fact]
        public void A_label_of_32_W_fits_beside_Cancel_at_every_scale_and_33_or_a_crowded_row_is_refused()
        {
            foreach (int dpi in Dpis)
            {
                AlertCard.CheckConfirmLabel(new string('W', 32), dpi);
                Assert.Throws<ArgumentException>(() => AlertCard.CheckConfirmLabel(new string('W', 33), dpi));
                Assert.Throws<ArgumentException>(() => AlertCard.CheckConfirmLabel(new string('W', 32), dpi, "Update anyway"));
                Assert.Throws<ArgumentException>(() => AlertCard.CheckConfirmLabel(" Delete", dpi));
                Assert.Throws<ArgumentException>(() => AlertCard.CheckConfirmLabel("", dpi));
                AlertCard.CheckConfirmLabel("Close Excel and update", dpi, "Update anyway");
                // 32 of a glyph wider than W: within the 32 characters, too wide for the row (#994 item 4).
                Assert.Throws<ArgumentException>(() => AlertCard.CheckConfirmLabel(new string('\u2014', 32), dpi));
            }
        }

        [Fact]
        public void The_row_s_fit_counts_Cancel_the_gap_and_the_card_s_padding()
        {
            // The most em dashes that fit beside Cancel at 96 DPI: the label's room is 550 − 2 × 24 − Cancel (84) − the gap
            // (8), so a row without Cancel or with Supabase's padding would let more through.
            int most = 0;
            for (int n = 1; n <= 32; n++)
            {
                try { AlertCard.CheckConfirmLabel(new string('\u2014', n), 96); most = n; }
                catch (ArgumentException) { break; }
            }
            Assert.Equal(MostEmDashes, most);
        }

        private const int MostEmDashes = 30;

        [Fact]
        public void Cancel_is_the_first_focus_and_the_default_and_Esc_the_X_and_Cancel_answer_Cancel() => Sta.Run(() =>
        {
            using (AlertCard card = Card(PackRegistry.ClayLight))
            {
                Control cancel = card.Controls["cancel"];
                Assert.Same(cancel, card.ActiveControl);
                Assert.Same(cancel, card.AcceptButton);
                Assert.Same(cancel, card.CancelButton);
            }
            Assert.Equal(DialogResult.Cancel, Answer(c => Escape(c)));
            Assert.Equal(DialogResult.Cancel, Answer(c => Click(c.Controls["x"])));
            Assert.Equal(DialogResult.Cancel, Answer(c => Click(c.Controls["cancel"])));
            Assert.Equal(DialogResult.OK, Answer(c => Click(c.Controls["action"])));
            Assert.Equal(DialogResult.No, Answer(c => Click(c.Controls["second"]), "Update anyway"));
        });

        [Fact]
        public void The_tab_order_is_the_body_Cancel_the_second_answer_then_the_action_and_the_X_is_no_stop() => Sta.Run(() =>
        {
            using (AlertCard card = Card(PackRegistry.ClayLight, "Close Excel and update", ButtonEmphasis.Destructive, "Update anyway"))
            {
                Assert.Equal(0, card.Controls["body"].TabIndex);
                Assert.Equal(1, card.Controls["cancel"].TabIndex);
                Assert.Equal(2, card.Controls["second"].TabIndex);
                Assert.Equal(3, card.Controls["action"].TabIndex);
                Assert.False(card.Controls["x"].TabStop);
                // On the row: Cancel, the second, the action, from left to right (Q11 11A).
                Assert.True(card.Controls["cancel"].Left < card.Controls["second"].Left);
                Assert.True(card.Controls["second"].Left < card.Controls["action"].Left);
            }
        });

        [Fact]
        public void A_card_with_nothing_to_decide_has_one_button_Close() => Sta.Run(() =>
        {
            using (var card = new AlertCard(WindowTheme.From(PackRegistry.ClayLight), 96, "Couldn't sync your data", "3 tables could not be updated.", null))
            {
                Assert.Equal("Close", card.Controls["cancel"].Text);
                Assert.Null(card.Controls["action"]);
                Assert.Null(card.Controls["second"]);
            }
            Assert.Throws<ArgumentException>(() => new AlertCard(WindowTheme.From(PackRegistry.ClayLight), 96, "Title", null, null, ButtonEmphasis.Primary, "Update anyway"));
            Assert.Throws<ArgumentException>(() => new AlertCard(WindowTheme.From(PackRegistry.ClayLight), 96, " ", null, "Delete"));
        });

        [Fact]
        public void A_long_message_scrolls_in_the_body_which_then_takes_focus_and_a_short_one_does_not() => Sta.Run(() =>
        {
            string notes = string.Join("\n", new string[40]).Replace("\n", "A release note line, long enough to wrap once on the card.\n");
            using (AlertCard card = Card(PackRegistry.ClayLight, "Install update", ButtonEmphasis.Primary, null, notes, 500))
            {
                Assert.True(card.Controls["body"].TabStop);
                Assert.True(card.Height <= 500);
            }
            using (AlertCard card = Card(PackRegistry.ClayLight))
                Assert.False(card.Controls["body"].TabStop);
        });

        [Fact]
        public void The_card_grows_to_fit_its_row_but_never_past_550() => Sta.Run(() =>
        {
            foreach (int dpi in Dpis)
                using (var card = new AlertCard(WindowTheme.From(PackRegistry.ClayLight), dpi, "Title", null, new string('W', 32), ButtonEmphasis.Destructive))
                {
                    Assert.True(card.ClientSize.Width <= mbi.platform.hosting.DpiScale.ToPixels(AlertCard.MaxWidth, dpi));
                    Assert.True(card.ClientSize.Width > mbi.platform.hosting.DpiScale.ToPixels(400, dpi));
                }
        });

        [Fact]
        public void Clay_takes_Claude_s_look_and_Mint_takes_Supabase_s() => Sta.Run(() =>
        {
            Assert.False(AlertCard.IsSupabase(WindowTheme.From(PackRegistry.ClayLight)));
            Assert.False(AlertCard.IsSupabase(WindowTheme.From(PackRegistry.ClayDark)));
            Assert.True(AlertCard.IsSupabase(WindowTheme.From(PackRegistry.SupabaseLight)));
            Assert.True(AlertCard.IsSupabase(WindowTheme.From(PackRegistry.SupabaseDark)));
            using (AlertCard clay = Card(PackRegistry.ClayLight))
            using (AlertCard mint = Card(PackRegistry.SupabaseLight))
            {
                Assert.Equal(400, clay.ClientSize.Width);
                Assert.Equal(384, mint.ClientSize.Width);
                Assert.Equal(new WinFormsColors(PackRegistry.ClayLight.Colors).Card.ToArgb(), clay.Fill.ToArgb());
            }
        });

        [Fact]
        public void An_open_card_takes_the_new_theme_when_Office_s_theme_changes() => Sta.Run(() =>
        {
            var frame = new DrawnFrameTests.FakeApi();
            using (var shown = new AlertCard(WindowTheme.From(PackRegistry.ClayLight), 96, "Install update?", Notes, "Install",
                ButtonEmphasis.Primary, null, frame, 500))
            {
                shown.Show();
                Assert.Equal(new[] { "light" }, frame.ExplorerLooks);
                shown.Retheme(WindowTheme.From(PackRegistry.ClayDark));
                Assert.Equal(new[] { "light", "dark" }, frame.ExplorerLooks);
            }
            using (AlertCard card = Card(PackRegistry.ClayLight))
            {
                card.Retheme(WindowTheme.From(PackRegistry.ClayDark));
                Assert.Equal(new WinFormsColors(PackRegistry.ClayDark.Colors).Card.ToArgb(), card.Fill.ToArgb());
                Assert.Equal(card.Fill.ToArgb(), card.BackColor.ToArgb());
                Assert.Equal(card.Fill.ToArgb(), card.Controls["body"].BackColor.ToArgb());
                Assert.Throws<ArgumentNullException>(() => card.Retheme(null));
            }
        });

        [Fact]
        public void Every_pack_s_words_and_focus_ring_pass_AA_on_the_card() => Sta.Run(() =>
        {
            foreach (Pack pack in Packs)
                using (AlertCard destructive = Card(pack, "Delete page", ButtonEmphasis.Destructive, "Update anyway"))
                using (AlertCard primary = Card(pack, "Install update", ButtonEmphasis.Primary))
                {
                    WindowTheme t = destructive.Theme;
                    Assert.True(PackColours.ContrastRatio(destructive.BodyColour, destructive.Fill) >= 4.5, pack.Id + " body");
                    Assert.True(PackColours.ContrastRatio(destructive.TitleColour, destructive.Fill) >= 4.5, pack.Id + " title");
                    Assert.True(PackColours.ContrastRatio(destructive.BodyRingColour, destructive.Fill) >= 3, pack.Id + " body ring");
                    foreach (var named in new[] { (destructive, "cancel"), (destructive, "second"), (destructive, "action"), (primary, "action") })
                    {
                        var button = (AlertCard.CardButton)named.Item1.Controls[named.Item2];
                        button.Colours(t, out Color fill, out Color edge, out Color words);
                        Assert.True(PackColours.ContrastRatio(words, fill) >= 4.5, pack.Id + " " + named.Item2 + " " + button.Kind);
                    }
                    Color ring = ((AlertCard.CardButton)destructive.Controls["action"]).RingColour(t);
                    Assert.Equal((AlertCard.IsSupabase(t) ? t.Focus : new WinFormsColors(pack.Colors).BorderDestructive).ToArgb(), ring.ToArgb());
                    Assert.True(PackColours.ContrastRatio(ring, destructive.Fill) >= 3, pack.Id + " ring");
                }
        });

        [Fact]
        public void A_contrast_theme_draws_in_Windows_own_colours() => Sta.Run(() =>
        {
            using (var card = new AlertCard(WindowTheme.Contrast(), 96, "Delete page?", "The page is removed.", "Delete",
                ButtonEmphasis.Destructive, "Update anyway"))
            {
                Assert.Equal(SystemColors.Window.ToArgb(), card.Fill.ToArgb());
                Assert.Equal(SystemColors.WindowText.ToArgb(), card.BodyColour.ToArgb());
                Assert.Equal(SystemColors.WindowText.ToArgb(), card.TitleColour.ToArgb());
                Assert.Equal(SystemColors.WindowText.ToArgb(), card.LineColour.ToArgb());
                Assert.Equal(SystemColors.Highlight.ToArgb(), card.BodyRingColour.ToArgb());
                var action = (AlertCard.CardButton)card.Controls["action"];
                action.Colours(card.Theme, out Color fill, out Color edge, out Color words);
                Assert.Equal(SystemColors.Highlight.ToArgb(), fill.ToArgb());
                Assert.Equal(SystemColors.HighlightText.ToArgb(), words.ToArgb());
                Assert.Equal(SystemColors.WindowText.ToArgb(), edge.ToArgb());
                Assert.Equal(SystemColors.Highlight.ToArgb(), action.RingColour(card.Theme).ToArgb());
                var cancel = (AlertCard.CardButton)card.Controls["cancel"];
                cancel.Colours(card.Theme, out fill, out edge, out words);
                Assert.Equal(SystemColors.ButtonFace.ToArgb(), fill.ToArgb());
                Assert.Equal(SystemColors.ControlText.ToArgb(), words.ToArgb());
            }
        });

        [Fact]
        public void Tab_walks_the_body_Cancel_the_second_and_the_action_on_a_shown_card_and_skips_the_X() => Sta.Run(() =>
        {
            using (AlertCard card = Card(PackRegistry.ClayLight, "Close Excel and update", ButtonEmphasis.Destructive, "Update anyway", Notes, 500))
            {
                card.Show();
                Assert.Equal(new[] { "cancel", "second", "action", "body", "cancel" }, Walk(card, 5));
            }
            using (AlertCard card = Card(PackRegistry.ClayLight))
            {
                card.Show();
                Assert.Equal(new[] { "cancel", "action", "cancel" }, Walk(card, 3));
            }
        });

        [Fact]
        public void A_scrolling_body_takes_the_arrows_Page_Down_End_and_Home() => Sta.Run(() =>
        {
            using (AlertCard card = Card(PackRegistry.ClayLight, "Install update", ButtonEmphasis.Primary, null, Notes, 500))
            {
                card.Show();
                var body = (ScrollableControl)card.Controls["body"];
                Key(body, Keys.Down);
                int down = -body.AutoScrollPosition.Y;
                Assert.True(down > 0);
                Key(body, Keys.PageDown);
                Assert.True(-body.AutoScrollPosition.Y > down);
                Key(body, Keys.End);
                int end = -body.AutoScrollPosition.Y;
                Key(body, Keys.Up);
                Assert.True(-body.AutoScrollPosition.Y < end);
                Key(body, Keys.Home);
                Assert.Equal(0, body.AutoScrollPosition.Y);
            }
        });

        [Fact]
        public void A_press_on_the_dim_takes_no_activation() => Sta.Run(() =>
        {
            using (var dim = new AlertCard.DimForm())
            {
                var cp = (CreateParams)typeof(Form).GetProperty("CreateParams", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(dim);
                Assert.NotEqual(0, cp.ExStyle & 0x08000000); // WS_EX_NOACTIVATE
                Assert.True((bool)typeof(Form).GetProperty("ShowWithoutActivation", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(dim));
                var args = new object[] { Message.Create(IntPtr.Zero, 0x21 /* WM_MOUSEACTIVATE */, IntPtr.Zero, IntPtr.Zero) };
                typeof(AlertCard.DimForm).GetMethod("WndProc", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(dim, args);
                Assert.Equal(new IntPtr(3) /* MA_NOACTIVATE */, ((Message)args[0]).Result);
            }
        });

        [Fact]
        public void AskOver_disables_the_window_dims_it_unless_in_contrast_is_never_TopMost_and_answers_only_OK_as_yes() => Sta.Run(() =>
        {
            var cases = new[]
            {
                (WindowTheme.From(PackRegistry.ClayLight), DialogResult.OK, true),
                (WindowTheme.From(PackRegistry.SupabaseDark), DialogResult.Cancel, false),
                (WindowTheme.From(PackRegistry.ClayLight), DialogResult.No, false),
                (WindowTheme.Contrast(), DialogResult.OK, true),
            };
            foreach (var (theme, answer, yes) in cases)
                using (var window = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(0, 0, 800, 600) })
                {
                    window.Show();
                    bool enabled = true, dimmed = false, top = true, owned = false, ran = false;
                    bool said = AlertCard.AskOver(window, 96, theme, null, new ConfirmRequest("Delete page?", null, "Delete"), ButtonEmphasis.Destructive,
                        card => window.BeginInvoke((Action)(() =>
                        {
                            ran = true;
                            enabled = IsWindowEnabled(window.Handle);
                            dimmed = card.Dim.Visible;
                            owned = card.Dim.Owner == window;
                            top = card.TopMost || card.Dim.TopMost;
                            card.DialogResult = answer;
                        })));
                    Assert.True(ran);
                    Assert.False(enabled);
                    Assert.Equal(!theme.IsContrast, dimmed);
                    Assert.True(owned);
                    Assert.False(top);
                    Assert.Equal(yes, said);
                }
        });

        [Fact]
        public void A_retheme_to_contrast_takes_the_dim_away_and_back() => Sta.Run(() =>
        {
            using (var window = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(0, 0, 800, 600) })
            {
                window.Show();
                bool inContrast = true, back = false;
                AlertCard.AskOver(window, 96, WindowTheme.From(PackRegistry.ClayLight), null, new ConfirmRequest("Delete page?", null, "Delete"),
                    ButtonEmphasis.Destructive, card => window.BeginInvoke((Action)(() =>
                    {
                        card.Retheme(WindowTheme.Contrast());
                        inContrast = card.Dim.Visible;
                        card.Retheme(WindowTheme.From(PackRegistry.ClayDark));
                        back = card.Dim.Visible;
                        card.DialogResult = DialogResult.Cancel;
                    })));
                Assert.False(inContrast);
                Assert.True(back);
            }
        });

        [Fact]
        public void AskOver_makes_the_dim_and_the_card_inside_a_per_monitor_v2_context_and_restores_the_thread_s() => Sta.Run(() =>
        {
            using (var window = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(0, 0, 800, 600) })
            {
                window.Show();
                var api = new FakeDpiApi();
                int setsWhileOpen = -1, width = 0;
                AlertCard.AskOver(window, 144, WindowTheme.From(PackRegistry.ClayLight), null, new ConfirmRequest("Delete page?", null, "Delete"),
                    ButtonEmphasis.Destructive, card => window.BeginInvoke((Action)(() =>
                    {
                        setsWhileOpen = api.Sets.Count;
                        width = card.ClientSize.Width;
                        card.DialogResult = DialogResult.Cancel;
                    })), api);
                Assert.Equal(new[] { mbi.platform.hosting.DpiAwareness.PerMonitorV2 }, api.Asked);
                Assert.Equal(1, setsWhileOpen);
                // The card is drawn at the window's DPI it is given: Clay's 400 at 150 %.
                Assert.Equal(600, width);
                Assert.Equal(new[] { FakeDpiApi.PerMonitorV2, FakeDpiApi.Old }, api.Sets);
            }
        });

        internal sealed class FakeDpiApi : mbi.platform.hosting.IDpiApi
        {
            public static readonly IntPtr PerMonitorV2 = new IntPtr(-4);
            public static readonly IntPtr Old = new IntPtr(-2);
            public readonly List<mbi.platform.hosting.DpiAwareness> Asked = new List<mbi.platform.hosting.DpiAwareness>();
            public readonly List<IntPtr> Sets = new List<IntPtr>();

            public IntPtr ContextOf(mbi.platform.hosting.DpiAwareness awareness)
            {
                Asked.Add(awareness);
                return PerMonitorV2;
            }

            public IntPtr SetThreadContext(IntPtr context)
            {
                Sets.Add(context);
                return Old;
            }

            public int TextSize() => 100;
        }

        private static readonly string Notes =
            string.Join("\n", new string[40]).Replace("\n", "A release note line, long enough to wrap once on the card.\n");

        private static string[] Walk(AlertCard card, int stops)
        {
            var seen = new List<string>();
            for (int i = 0; i < stops; i++)
            {
                Control at = card.ActiveControl;
                seen.Add(at.Name);
                card.SelectNextControl(at, true, true, true, true);
            }
            return seen.ToArray();
        }

        private static void Key(Control control, Keys key) =>
            typeof(Control).GetMethod("OnKeyDown", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(control, new object[] { new KeyEventArgs(key) });

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowEnabled(IntPtr hWnd);

        private static DialogResult Answer(Action<AlertCard> press, string second = null)
        {
            using (AlertCard card = Card(PackRegistry.ClayLight, "Delete page", ButtonEmphasis.Destructive, second))
            {
                press(card);
                return card.DialogResult;
            }
        }

        private static void Escape(AlertCard card) =>
            typeof(AlertCard).GetMethod("ProcessDialogKey", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(card, new object[] { Keys.Escape });

        private static void Click(Control control) =>
            typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(control, new object[] { EventArgs.Empty });
    }

    /// <summary>A press on a place that asks first goes through the window's confirm (G2, #994).</summary>
    public class SlotPressTests
    {
        private static ButtonSlot Delete(List<string> ran, string what = "item") => new ButtonSlot(ButtonScope.PerProduct, "g1.delete", "trash-2",
            new ButtonAction(() => ran.Add(what), emphasis: ButtonEmphasis.Destructive, confirm: new ConfirmRequest("Delete it?", null, "Delete")));

        [Fact]
        public void A_yes_runs_the_job_a_no_runs_nothing_and_the_asker_sees_the_question_and_the_emphasis() => Sta.Run(() =>
        {
            foreach (bool yes in new[] { true, false })
                using (var window = new Form())
                using (var button = new Button())
                {
                    window.Controls.Add(button);
                    var ran = new List<string>();
                    ConfirmRequest seen = null;
                    ButtonEmphasis emphasis = ButtonEmphasis.Secondary;
                    SlotPress.SetAsker(window, (r, e) => { seen = r; emphasis = e; return yes; });
                    ButtonSlot slot = Delete(ran);

                    Assert.Equal(yes, SlotPress.Press(button, slot));
                    Assert.Equal(yes ? 1 : 0, ran.Count);
                    Assert.Equal("Delete it?", seen.Title);
                    Assert.Equal(ButtonEmphasis.Destructive, emphasis);
                }
        });

        [Fact]
        public void A_place_that_does_not_ask_runs_at_once_without_the_asker() => Sta.Run(() =>
        {
            using (var window = new Form())
            using (var button = new Button())
            {
                window.Controls.Add(button);
                int asked = 0, ran = 0;
                SlotPress.SetAsker(window, (r, e) => { asked++; return true; });
                var slot = new ButtonSlot(ButtonScope.PerProduct, "a2.main", "play", new ButtonAction(() => ran++));
                Assert.True(SlotPress.Press(button, slot));
                Assert.Equal(1, ran);
                Assert.Equal(0, asked);
            }
        });

        [Fact]
        public void A_yes_to_an_action_replaced_while_the_card_was_open_runs_nothing() => Sta.Run(() =>
        {
            using (var window = new Form())
            using (var button = new Button())
            {
                window.Controls.Add(button);
                var ran = new List<string>();
                ButtonSlot slot = Delete(ran, "page A's item");
                SlotPress.SetAsker(window, (r, e) =>
                {
                    slot.Put("g1.delete", "trash-2", new ButtonAction(() => ran.Add("page B's item"), emphasis: ButtonEmphasis.Destructive,
                        confirm: new ConfirmRequest("Delete it?", null, "Delete")));
                    return true;
                });
                Assert.False(SlotPress.Press(button, slot));
                Assert.Empty(ran);
            }
        });

        [Fact]
        public void A_place_that_asks_in_a_window_with_no_confirm_is_refused_as_ButtonSlot_refuses_it() => Sta.Run(() =>
        {
            using (var window = new Form())
            using (var button = new Button())
            {
                window.Controls.Add(button);
                var ran = new List<string>();
                Assert.Throws<InvalidOperationException>(() => SlotPress.Press(button, Delete(ran)));
                Assert.Empty(ran);
            }
        });

        [Fact]
        public void A_place_that_asks_but_cannot_run_now_is_not_asked() => Sta.Run(() =>
        {
            using (var window = new Form())
            using (var button = new Button())
            {
                window.Controls.Add(button);
                int asked = 0, ran = 0;
                SlotPress.SetAsker(window, (r, e) => { asked++; return true; });
                var slot = new ButtonSlot(ButtonScope.PerProduct, "g1.delete", "trash-2", new ButtonAction(() => ran++, () => false,
                    emphasis: ButtonEmphasis.Destructive, confirm: new ConfirmRequest("Delete it?", null, "Delete")));
                Assert.False(SlotPress.Press(button, slot));
                Assert.Equal(0, asked);
                Assert.Equal(0, ran);
            }
        });

        [Fact]
        public void A_control_on_a_form_the_window_owns_asks_through_the_window() => Sta.Run(() =>
        {
            using (var window = new Form())
            using (var owned = new Form { Owner = window })
            using (var button = new Button())
            {
                owned.Controls.Add(button);
                var ran = new List<string>();
                int asked = 0;
                SlotPress.SetAsker(window, (r, e) => { asked++; return true; });
                Assert.True(SlotPress.Press(button, Delete(ran)));
                Assert.Equal(1, asked);
                Assert.Single(ran);
            }
        });

        [Fact]
        public void An_item_on_a_context_menu_finds_the_window_of_the_control_it_opened_from() => Sta.Run(() =>
        {
            using (var window = new Form { ShowInTaskbar = false })
            using (var other = new Form { ShowInTaskbar = false })
            using (var button = new Button())
            using (var menu = new ContextMenuStrip())
            {
                window.Controls.Add(button);
                window.Show();
                // Another window is the active one: only the control the menu opened from leads to the right window.
                other.Show();
                other.Activate();
                var item = new ToolStripMenuItem("Delete");
                menu.Items.Add(item);
                menu.Show(button, Point.Empty);
                var ran = new List<string>();
                int asked = 0;
                SlotPress.SetAsker(window, (r, e) => { asked++; return true; });
                Assert.True(SlotPress.Press(item, Delete(ran)));
                Assert.Equal(1, asked);
                Assert.Single(ran);
                menu.Close();
            }
        });

        [Fact]
        public void An_item_on_a_drop_down_finds_its_window() => Sta.Run(() =>
        {
            using (var window = new Form())
            using (var strip = new ToolStrip())
            {
                var menu = new ToolStripDropDownButton("More");
                var item = new ToolStripMenuItem("Delete");
                menu.DropDownItems.Add(item);
                strip.Items.Add(menu);
                window.Controls.Add(strip);
                var ran = new List<string>();
                int asked = 0;
                SlotPress.SetAsker(window, (r, e) => { asked++; return true; });
                Assert.True(SlotPress.Press(item, Delete(ran)));
                Assert.Equal(1, asked);
                Assert.Single(ran);
            }
        });

        // This thread's open card. The other test classes run beside this one and share the list of open forms: a search during
        // which one of them opens or closes a window throws, and is made again. A search that threw here left the card open,
        // and the test waiting on it, until Sta's bound (#1634).
        private static AlertCard OwnCard()
        {
            while (true)
            {
                try
                {
                    return Application.OpenForms.OfType<AlertCard>().SingleOrDefault(c => !c.InvokeRequired);
                }
                catch (InvalidOperationException)
                {
                    Thread.Sleep(1);
                }
            }
        }

        [Fact]
        public void The_window_view_asks_on_its_card_and_rethemes_the_open_card() => Sta.Run(() =>
        {
            using (var window = new TestWindow())
            {
                var dpiApi = new AlertCardTests.FakeDpiApi();
                var view = new WindowView(window, WindowTheme.From(PackRegistry.ClayLight), new DrawnFrameTests.FakeApi(), null, dpiApi);
                IntPtr unused = window.Handle;
                var ran = new List<string>();
                string title = null;
                int fill = 0;
                Exception error = null;
                window.BeginInvoke((Action)(() =>
                {
                    AlertCard card = null;
                    try
                    {
                        card = OwnCard();
                        title = card.Text;
                        view.ApplyTheme(WindowTheme.From(PackRegistry.ClayDark));
                        fill = card.Fill.ToArgb();
                    }
                    catch (Exception e) { error = e; }
                    finally { if (card != null) card.DialogResult = DialogResult.OK; }
                }));
                bool pressed = SlotPress.Press(window, Delete(ran));
                Assert.Null(error);
                Assert.True(pressed);
                Assert.Equal("Delete it?", title);
                Assert.Equal(new WinFormsColors(PackRegistry.ClayDark.Colors).Card.ToArgb(), fill);
                Assert.Single(ran);
                // The host's thread DPI calls reach the card: it is made inside a Per-Monitor v2 context (#545).
                Assert.Equal(new[] { mbi.platform.hosting.DpiAwareness.PerMonitorV2 }, dpiApi.Asked);
                view.Dispose();
            }
        });

        private sealed class TestWindow : mbi.platform.hosting.ShellWindow
        {
            private readonly Form _owner;

            public TestWindow() : this(new Form { ShowInTaskbar = false })
            {
            }

            private TestWindow(Form owner) : base(new Platform.Tests.Hosting.FakeShellWindowApi(), owner.Handle, 600, 400)
            {
                _owner = owner;
            }

            protected override void Dispose(bool disposing)
            {
                base.Dispose(disposing);
                if (disposing) _owner.Dispose();
            }

            protected override void ShowCore(IWin32Window owner)
            {
            }
        }

        [Fact]
        public void An_item_on_a_strip_finds_its_window() => Sta.Run(() =>
        {
            using (var window = new Form())
            using (var strip = new ToolStrip())
            {
                var item = new ToolStripButton("Delete");
                strip.Items.Add(item);
                window.Controls.Add(strip);
                var ran = new List<string>();
                SlotPress.SetAsker(window, (r, e) => true);
                Assert.True(SlotPress.Press(item, Delete(ran)));
                Assert.Single(ran);
            }
        });
    }
}

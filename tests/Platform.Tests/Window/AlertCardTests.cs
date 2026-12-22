using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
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
            }
        }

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
            using (AlertCard card = Card(PackRegistry.ClayLight))
            {
                card.Retheme(WindowTheme.From(PackRegistry.ClayDark));
                Assert.Equal(new WinFormsColors(PackRegistry.ClayDark.Colors).Card.ToArgb(), card.Fill.ToArgb());
                Assert.Equal(card.Fill.ToArgb(), card.BackColor.ToArgb());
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
                    Assert.True(PackColours.ContrastRatio(t.Foreground, destructive.Fill) >= 4.5, pack.Id + " title");
                    foreach (var named in new[] { (destructive, "cancel"), (destructive, "second"), (destructive, "action"), (primary, "action") })
                    {
                        var button = (AlertCard.CardButton)named.Item1.Controls[named.Item2];
                        button.Colours(t, out Color fill, out Color edge, out Color words);
                        Assert.True(PackColours.ContrastRatio(words, fill) >= 4.5, pack.Id + " " + named.Item2 + " " + button.Kind);
                    }
                    Color ring = AlertCard.IsSupabase(t) ? t.Focus : new WinFormsColors(pack.Colors).BorderDestructive;
                    Assert.True(PackColours.ContrastRatio(ring, destructive.Fill) >= 3, pack.Id + " ring");
                }
        });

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

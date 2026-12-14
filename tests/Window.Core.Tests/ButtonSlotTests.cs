using System;
using mbi.window.core;
using Xunit;

namespace Window.Core.Tests
{
    /// <summary>
    /// The owner's rule for the window's buttons, set on 2026-12-07 (muhammadbayoumi/oxygen#5,
    /// issuecomment-7492255666): a button is fixed or per product, and one whose use is not decided yet appears in its
    /// place, inactive. The ids and glyphs below are the study's, standing for any button.
    /// </summary>
    public class ButtonSlotTests
    {
        [Fact]
        public void A_button_whose_use_is_not_decided_is_drawn_inactive_in_its_place()
        {
            var usage = new ButtonSlot(ButtonScope.PerProduct, "g4.usage", "gauge");
            var help = new ButtonSlot(ButtonScope.Fixed, "g4.help", "circle-help");

            Assert.Equal(ButtonState.Inactive, usage.State);
            Assert.Equal(ButtonState.Inactive, help.State);
            Assert.False(usage.Press());
            Assert.False(help.Press());

            Assert.Equal(ButtonScope.PerProduct, usage.Scope);
            Assert.Equal("g4.usage", usage.Id);
            Assert.Equal("gauge", usage.Glyph);
            Assert.Equal(ButtonScope.Fixed, help.Scope);
            Assert.Equal("g4.help", help.Id);
            Assert.Equal("circle-help", help.Glyph);
        }

        [Fact]
        public void A_button_with_a_job_is_active_and_pressing_it_does_the_job()
        {
            int pressed = 0;
            var settings = new ButtonSlot(ButtonScope.Fixed, "g4.settings", "settings", () => pressed++);

            Assert.Equal(ButtonState.Active, settings.State);
            Assert.True(settings.Press());
            Assert.Equal(1, pressed);
            Assert.True(settings.Press());
            Assert.Equal(2, pressed);
        }

        [Fact]
        public void A_job_that_cannot_act_now_is_drawn_inactive_and_pressing_does_nothing()
        {
            int pressed = 0;
            bool can = false;
            var back = new ButtonSlot(ButtonScope.Fixed, "a1.back", "chevron-left", () => pressed++, () => can);

            Assert.Equal(ButtonState.Inactive, back.State);
            Assert.False(back.Press());
            Assert.Equal(0, pressed);

            can = true;

            Assert.Equal(ButtonState.Active, back.State);
            Assert.True(back.Press());
            Assert.Equal(1, pressed);
        }

        [Fact]
        public void A_button_may_have_no_glyph()
        {
            var title = new ButtonSlot(ButtonScope.Fixed, "a2.title", null, () => { });

            Assert.Null(title.Glyph);
            Assert.Equal(ButtonState.Active, title.State);

            // Put with no glyph drops the one before, as a constructor with none starts without one.
            var usage = new ButtonSlot(ButtonScope.PerProduct, "g4.usage", "gauge");

            usage.Put("g4.usage", null, () => { });

            Assert.Null(usage.Glyph);
            Assert.Equal(ButtonState.Active, usage.State);
        }

        [Fact]
        public void Pressing_acts_on_the_place_as_it_is_when_pressed()
        {
            // The window draws a place, then the user presses it: what changed in between decides, not the drawing.
            int pressed = 0;
            bool can = true;
            var usage = new ButtonSlot(ButtonScope.PerProduct, "g4.usage", "gauge", () => pressed++, () => can);

            Assert.Equal(ButtonState.Active, usage.State);
            can = false;
            Assert.False(usage.Press());

            can = true;
            Assert.Equal(ButtonState.Active, usage.State);
            usage.Hide();
            Assert.False(usage.Press());

            usage.Show();
            Assert.Equal(ButtonState.Active, usage.State);
            usage.LeaveOut();
            Assert.False(usage.Press());

            Assert.Equal(0, pressed);
        }

        [Fact]
        public void A_fixed_button_refuses_every_change_a_product_makes()
        {
            int pressed = 0;
            var settings = new ButtonSlot(ButtonScope.Fixed, "g4.settings", "settings", () => pressed++);

            Assert.Throws<InvalidOperationException>(() => settings.Put("rebarx.codes", "book-open", () => { }));
            Assert.Throws<InvalidOperationException>(() => settings.Hide());
            Assert.Throws<InvalidOperationException>(() => settings.Show());
            Assert.Throws<InvalidOperationException>(() => settings.LeaveOut());

            Assert.Equal("g4.settings", settings.Id);
            Assert.Equal("settings", settings.Glyph);
            Assert.Equal(ButtonState.Active, settings.State);
            Assert.True(settings.Press());
            Assert.Equal(1, pressed);
        }

        [Fact]
        public void A_fixed_button_whose_use_is_not_decided_refuses_a_product_s_job_too()
        {
            var help = new ButtonSlot(ButtonScope.Fixed, "g4.help", "circle-help");

            Assert.Throws<InvalidOperationException>(() => help.Put("g4.help", "circle-help", () => { }));

            Assert.Equal(ButtonState.Inactive, help.State);
            Assert.False(help.Press());
        }

        [Fact]
        public void A_product_gives_a_per_product_button_another_job_and_icon()
        {
            int usage = 0;
            int licence = 0;
            var slot = new ButtonSlot(ButtonScope.PerProduct, "g4.usage", "gauge", () => usage++);

            slot.Put("g4.usage", "key-round", () => licence++);

            Assert.Equal("g4.usage", slot.Id);
            Assert.Equal("key-round", slot.Glyph);
            Assert.Equal(ButtonState.Active, slot.State);
            Assert.True(slot.Press());
            Assert.Equal(0, usage);
            Assert.Equal(1, licence);
        }

        [Fact]
        public void A_product_puts_another_button_in_a_per_product_place()
        {
            int pressed = 0;
            var slot = new ButtonSlot(ButtonScope.PerProduct, "g4.usage", "gauge");

            slot.Put("rebarx.codes", "book-open", () => pressed++);

            Assert.Equal(ButtonScope.PerProduct, slot.Scope);
            Assert.Equal("rebarx.codes", slot.Id);
            Assert.Equal("book-open", slot.Glyph);
            Assert.Equal(ButtonState.Active, slot.State);
            Assert.True(slot.Press());
            Assert.Equal(1, pressed);
        }

        [Fact]
        public void A_button_put_without_a_job_is_drawn_inactive_until_its_use_is_decided()
        {
            int pressed = 0;
            var slot = new ButtonSlot(ButtonScope.PerProduct, "g4.usage", "gauge", () => pressed++);

            slot.Put("rebarx.codes", "book-open");

            Assert.Equal(ButtonState.Inactive, slot.State);
            Assert.False(slot.Press());
            Assert.Equal(0, pressed);
        }

        [Fact]
        public void A_button_put_with_a_condition_follows_it()
        {
            bool can = false;
            int pressed = 0;
            var slot = new ButtonSlot(ButtonScope.PerProduct, "g4.usage", "gauge");

            slot.Put("rebarx.codes", "book-open", () => pressed++, () => can);

            Assert.Equal(ButtonState.Inactive, slot.State);
            Assert.False(slot.Press());
            can = true;
            Assert.Equal(ButtonState.Active, slot.State);
            Assert.True(slot.Press());
            Assert.Equal(1, pressed);
        }

        [Fact]
        public void A_button_put_without_a_condition_drops_the_one_before()
        {
            int pressed = 0;
            var slot = new ButtonSlot(ButtonScope.PerProduct, "g4.usage", "gauge", () => { }, () => false);

            slot.Put("rebarx.codes", "book-open", () => pressed++);

            Assert.Equal(ButtonState.Active, slot.State);
            Assert.True(slot.Press());
            Assert.Equal(1, pressed);
        }

        [Fact]
        public void A_hidden_button_is_not_drawn_until_shown_again()
        {
            int pressed = 0;
            var logOut = new ButtonSlot(ButtonScope.PerProduct, "g4.log-out", "log-out", () => pressed++);

            logOut.Show();
            Assert.Equal(ButtonState.Active, logOut.State);

            logOut.Hide();
            logOut.Hide();
            Assert.Equal(ButtonState.Hidden, logOut.State);
            Assert.False(logOut.Press());
            Assert.Equal(0, pressed);

            logOut.Show();
            Assert.Equal(ButtonState.Active, logOut.State);
            Assert.True(logOut.Press());
            Assert.Equal(1, pressed);
        }

        [Fact]
        public void A_hidden_button_whose_use_is_not_decided_comes_back_inactive()
        {
            var usage = new ButtonSlot(ButtonScope.PerProduct, "g4.usage", "gauge");

            usage.Hide();
            Assert.Equal(ButtonState.Hidden, usage.State);
            usage.Show();

            Assert.Equal(ButtonState.Inactive, usage.State);
        }

        [Fact]
        public void A_hidden_place_stays_hidden_when_another_button_is_put_in_it()
        {
            int pressed = 0;
            var slot = new ButtonSlot(ButtonScope.PerProduct, "g4.usage", "gauge");
            slot.Hide();

            slot.Put("rebarx.codes", "book-open", () => pressed++);

            Assert.Equal(ButtonState.Hidden, slot.State);
            Assert.False(slot.Press());
            slot.Show();
            Assert.Equal(ButtonState.Active, slot.State);
            Assert.True(slot.Press());
            Assert.Equal(1, pressed);
        }

        [Fact]
        public void A_button_left_out_is_not_drawn_until_a_button_is_put_in_its_place()
        {
            int pressed = 0;
            var upgrade = new ButtonSlot(ButtonScope.PerProduct, "g4.upgrade", "circle-arrow-up", () => pressed++);

            upgrade.LeaveOut();
            upgrade.LeaveOut();

            Assert.Equal(ButtonState.LeftOut, upgrade.State);
            Assert.False(upgrade.Press());
            Assert.Throws<InvalidOperationException>(() => upgrade.Show());
            Assert.Throws<InvalidOperationException>(() => upgrade.Hide());
            Assert.Equal(ButtonState.LeftOut, upgrade.State);
            Assert.Equal(0, pressed);

            upgrade.Put("rebarx.codes", "book-open", () => pressed++);

            Assert.Equal(ButtonState.Active, upgrade.State);
            Assert.Equal("rebarx.codes", upgrade.Id);
            Assert.True(upgrade.Press());
            Assert.Equal(1, pressed);
        }

        [Fact]
        public void A_hidden_button_left_out_draws_the_next_button_put_there()
        {
            var slot = new ButtonSlot(ButtonScope.PerProduct, "g4.usage", "gauge");
            slot.Hide();
            slot.LeaveOut();

            Assert.Equal(ButtonState.LeftOut, slot.State);
            slot.Put("rebarx.codes", "book-open", () => { });

            Assert.Equal(ButtonState.Active, slot.State);
        }

        [Fact]
        public void A_left_out_place_takes_its_own_button_back()
        {
            int pressed = 0;
            var upgrade = new ButtonSlot(ButtonScope.PerProduct, "g4.upgrade", "circle-arrow-up", () => pressed++);
            upgrade.LeaveOut();

            upgrade.Put("g4.upgrade", "circle-arrow-up", () => pressed++);

            Assert.Equal(ButtonState.Active, upgrade.State);
            Assert.True(upgrade.Press());
            Assert.Equal(1, pressed);
        }

        [Fact]
        public void An_undecided_button_put_in_a_left_out_place_appears_there_inactive()
        {
            var upgrade = new ButtonSlot(ButtonScope.PerProduct, "g4.upgrade", "circle-arrow-up", () => { });
            upgrade.LeaveOut();

            upgrade.Put("g4.feedback", "message-circle");

            Assert.Equal(ButtonState.Inactive, upgrade.State);
            Assert.Equal("g4.feedback", upgrade.Id);
            Assert.False(upgrade.Press());
        }

        [Fact]
        public void A_refused_put_leaves_a_hidden_or_left_out_place_as_it_was()
        {
            int pressed = 0;
            var hidden = new ButtonSlot(ButtonScope.PerProduct, "g4.usage", "gauge", () => pressed++);
            var leftOut = new ButtonSlot(ButtonScope.PerProduct, "g4.upgrade", "circle-arrow-up", () => pressed++);
            hidden.Hide();
            leftOut.LeaveOut();

            foreach (var slot in new[] { hidden, leftOut })
            {
                Assert.Throws<ArgumentNullException>(() => slot.Put(null, "x", () => { }));
                Assert.Throws<ArgumentException>(() => slot.Put("   ", "x", () => { }));
                Assert.Throws<ArgumentException>(() => slot.Put("g4.feedback", "   ", () => { }));
                Assert.Throws<ArgumentException>(() => slot.Put("g4.feedback", "message-circle", (Action)null, () => true));
                Assert.False(slot.Press());
            }

            Assert.Equal(ButtonState.Hidden, hidden.State);
            Assert.Equal("g4.usage", hidden.Id);
            Assert.Equal("gauge", hidden.Glyph);
            Assert.Equal(ButtonState.LeftOut, leftOut.State);
            Assert.Equal("g4.upgrade", leftOut.Id);
            Assert.Equal("circle-arrow-up", leftOut.Glyph);
            Assert.Equal(0, pressed);

            hidden.Show();
            Assert.True(hidden.Press());
            Assert.Equal(1, pressed);
        }

        [Fact]
        public void A_missing_id_is_refused_and_changes_nothing()
        {
            Assert.Equal("id", Assert.Throws<ArgumentNullException>(() => new ButtonSlot(ButtonScope.Fixed, null, "x")).ParamName);
            Assert.Equal("id", Assert.Throws<ArgumentException>(() => new ButtonSlot(ButtonScope.Fixed, "", "x")).ParamName);
            Assert.Equal("id", Assert.Throws<ArgumentException>(() => new ButtonSlot(ButtonScope.Fixed, "   ", "x")).ParamName);

            int pressed = 0;
            var slot = new ButtonSlot(ButtonScope.PerProduct, "g4.usage", "gauge", () => pressed++);

            Assert.Equal("id", Assert.Throws<ArgumentNullException>(() => slot.Put(null, "x", () => { })).ParamName);
            Assert.Equal("id", Assert.Throws<ArgumentException>(() => slot.Put("", "x", () => { })).ParamName);
            Assert.Equal("id", Assert.Throws<ArgumentException>(() => slot.Put("   ", "x", () => { })).ParamName);

            Assert.Equal("g4.usage", slot.Id);
            Assert.Equal("gauge", slot.Glyph);
            Assert.Equal(ButtonState.Active, slot.State);
            Assert.True(slot.Press());
            Assert.Equal(1, pressed);
        }

        [Fact]
        public void A_blank_glyph_is_refused_and_changes_nothing()
        {
            Assert.Equal("glyph", Assert.Throws<ArgumentException>(() => new ButtonSlot(ButtonScope.Fixed, "a1.back", "")).ParamName);
            Assert.Equal("glyph", Assert.Throws<ArgumentException>(() => new ButtonSlot(ButtonScope.Fixed, "a1.back", "   ")).ParamName);

            int pressed = 0;
            var slot = new ButtonSlot(ButtonScope.PerProduct, "g4.usage", "gauge", () => pressed++);

            Assert.Equal("glyph", Assert.Throws<ArgumentException>(() => slot.Put("g4.feedback", "", () => { })).ParamName);
            Assert.Equal("glyph", Assert.Throws<ArgumentException>(() => slot.Put("g4.feedback", "\t", () => { })).ParamName);

            Assert.Equal("g4.usage", slot.Id);
            Assert.Equal("gauge", slot.Glyph);
            Assert.Equal(ButtonState.Active, slot.State);
            Assert.True(slot.Press());
            Assert.Equal(1, pressed);
        }

        [Fact]
        public void A_condition_without_a_job_is_refused_and_changes_nothing()
        {
            Assert.Equal("canPress", Assert.Throws<ArgumentException>(
                () => new ButtonSlot(ButtonScope.Fixed, "a1.back", "chevron-left", (Action)null, () => true)).ParamName);

            int pressed = 0;
            var slot = new ButtonSlot(ButtonScope.PerProduct, "g4.usage", "gauge", () => pressed++);

            Assert.Equal("canPress", Assert.Throws<ArgumentException>(
                () => slot.Put("rebarx.codes", "book-open", (Action)null, () => true)).ParamName);

            Assert.Equal("g4.usage", slot.Id);
            Assert.Equal("gauge", slot.Glyph);
            Assert.True(slot.Press());
            Assert.Equal(1, pressed);
        }

        [Fact]
        public void A_scope_that_is_neither_fixed_nor_per_product_is_refused()
        {
            Assert.Equal("scope", Assert.Throws<ArgumentOutOfRangeException>(
                () => new ButtonSlot((ButtonScope)2, "a1.back", "chevron-left")).ParamName);
            Assert.Equal("scope", Assert.Throws<ArgumentOutOfRangeException>(
                () => new ButtonSlot((ButtonScope)(-1), "a1.back", "chevron-left")).ParamName);
        }
    }
}

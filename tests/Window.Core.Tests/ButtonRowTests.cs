using System;
using mbi.window.core;
using Xunit;

namespace Window.Core.Tests
{
    /// <summary>
    /// One row of the window's list of buttons (#267): what it says of its button, and what it refuses. The list counts
    /// each row as a button, but one place holds one button, so a row says whether it is one, or the row where a
    /// product's own go, or neither.
    /// </summary>
    public class ButtonRowTests
    {
        [Fact]
        public void A_row_s_part_is_its_code_before_its_number()
        {
            Assert.Equal("A1", new ButtonRow("A1.3", ButtonScope.Fixed, true, "a1.back").Part);
            Assert.Equal("B1a", new ButtonRow("B1a.6", ButtonScope.Fixed, true, "b1a.more").Part);
            Assert.Equal("G4", new ButtonRow("G4.10", ButtonScope.PerProduct, false, "g4.log-out").Part);
        }

        [Fact]
        public void A_row_that_is_one_button_carries_its_id_and_its_glyph()
        {
            var settings = new ButtonRow("G4.2", ButtonScope.Fixed, true, "g4.settings", "settings");

            Assert.Equal("G4.2", settings.Code);
            Assert.Equal(ButtonScope.Fixed, settings.Scope);
            Assert.True(settings.Decided);
            Assert.Equal("g4.settings", settings.Id);
            Assert.Equal("settings", settings.Glyph);
            Assert.False(settings.Own);
        }

        [Fact]
        public void A_button_s_use_is_decided_or_not_and_a_button_may_have_no_glyph()
        {
            var usage = new ButtonRow("G4.3", ButtonScope.PerProduct, false, "g4.usage", "gauge");
            var cancel = new ButtonRow("G2.1", ButtonScope.Fixed, true, "g2.cancel");

            Assert.False(usage.Decided);
            Assert.Null(cancel.Glyph);
        }

        [Fact]
        public void A_row_that_is_not_one_button_has_no_id_and_no_glyph()
        {
            var controls = new ButtonRow("A3.1", ButtonScope.Fixed, true);
            var density = new ButtonRow("F3.4", ButtonScope.Fixed, false);

            foreach (ButtonRow row in new[] { controls, density })
            {
                Assert.Null(row.Id);
                Assert.Null(row.Glyph);
                Assert.False(row.Own);
            }

            Assert.True(controls.Decided);
            Assert.False(density.Decided);
        }

        [Fact]
        public void A_row_that_holds_a_product_s_own_is_per_product_and_is_no_button()
        {
            var own = new ButtonRow("G4.9", ButtonScope.PerProduct, true, own: true);

            Assert.True(own.Own);
            Assert.Equal(ButtonScope.PerProduct, own.Scope);
            Assert.Null(own.Id);
            Assert.Null(own.Glyph);
        }

        [Fact]
        public void A_missing_code_is_refused()
        {
            Assert.Equal("code", Assert.Throws<ArgumentNullException>(() => new ButtonRow(null, ButtonScope.Fixed, true)).ParamName);

            foreach (string blank in new[] { "", "   ", "\t" })
                Assert.Equal("code", Assert.Throws<ArgumentException>(() => new ButtonRow(blank, ButtonScope.Fixed, true)).ParamName);
        }

        [Fact]
        public void A_code_that_is_not_a_part_and_a_number_is_refused()
        {
            foreach (string code in new[] { "A1", "A1.", ".3", " .3", "A1.x", "A1.3.4", "A1..3", "A1.3 " })
                Assert.Equal("code", Assert.Throws<ArgumentException>(() => new ButtonRow(code, ButtonScope.Fixed, true)).ParamName);
        }

        [Fact]
        public void A_scope_that_is_neither_fixed_nor_per_product_is_refused()
        {
            Assert.Equal("scope", Assert.Throws<ArgumentOutOfRangeException>(
                () => new ButtonRow("A1.1", (ButtonScope)2, true, "a1.menu")).ParamName);
            Assert.Equal("scope", Assert.Throws<ArgumentOutOfRangeException>(
                () => new ButtonRow("A1.1", (ButtonScope)(-1), true, "a1.menu")).ParamName);
        }

        [Fact]
        public void A_blank_id_or_glyph_is_refused()
        {
            foreach (string blank in new[] { "", "   ", "\t" })
            {
                Assert.Equal("id", Assert.Throws<ArgumentException>(
                    () => new ButtonRow("A1.1", ButtonScope.Fixed, true, blank, "menu")).ParamName);
                Assert.Equal("glyph", Assert.Throws<ArgumentException>(
                    () => new ButtonRow("A1.1", ButtonScope.Fixed, true, "a1.menu", blank)).ParamName);
            }
        }

        [Fact]
        public void A_row_that_holds_a_product_s_own_refuses_an_id_a_glyph_and_a_fixed_scope()
        {
            Assert.Equal("own", Assert.Throws<ArgumentException>(
                () => new ButtonRow("G4.9", ButtonScope.PerProduct, true, "g4.own", own: true)).ParamName);
            Assert.Equal("own", Assert.Throws<ArgumentException>(
                () => new ButtonRow("G4.9", ButtonScope.PerProduct, true, glyph: "x", own: true)).ParamName);
            Assert.Equal("own", Assert.Throws<ArgumentException>(
                () => new ButtonRow("G4.9", ButtonScope.Fixed, true, own: true)).ParamName);
        }
    }
}

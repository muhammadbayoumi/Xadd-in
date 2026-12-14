using System;
using System.Collections.Generic;
using mbi.window.core;
using Xunit;

namespace Window.Core.Tests
{
    /// <summary>
    /// One row of the window's list of buttons (#267): what it says of its buttons, and what it refuses. A row names one
    /// button, several (the owner's answer of 2026-12-14, issuecomment-7689255565), the place where a product's own go, or
    /// none. The scope, id and glyph rules are the place's (<see cref="ButtonSlot"/>): a row goes through them and keeps
    /// only its own.
    /// </summary>
    public class ButtonRowTests
    {
        // A row that is one button, as the list writes its 45.
        private static ButtonRow One(string code, ButtonScope scope, bool decided, string id, string glyph = null)
        {
            return new ButtonRow(code, scope, decided, new[] { new NamedButton(id, glyph) });
        }

        [Fact]
        public void A_row_s_part_is_its_code_before_its_number()
        {
            Assert.Equal("A1", One("A1.3", ButtonScope.Fixed, true, "a1.back").Part);
            Assert.Equal("B1a", One("B1a.6", ButtonScope.Fixed, true, "b1a.more").Part);
            Assert.Equal("G4", One("G4.10", ButtonScope.PerProduct, false, "g4.log-out").Part);
            Assert.Equal("G7", new ButtonRow("G7.1", ButtonScope.Fixed, false, new[] { new NamedButton("g7.file") }).Part);
        }

        [Fact]
        public void A_row_that_is_one_button_carries_its_id_and_its_glyph()
        {
            ButtonRow settings = One("G4.2", ButtonScope.Fixed, true, "g4.settings", "settings");

            Assert.Equal("G4.2", settings.Code);
            Assert.Equal(ButtonScope.Fixed, settings.Scope);
            Assert.True(settings.Decided);
            Assert.Equal("g4.settings", settings.Id);
            Assert.Equal("settings", settings.Glyph);
            Assert.False(settings.Own);
            Assert.Single(settings.Buttons);
            Assert.Equal("g4.settings", settings.Buttons[0].Id);
            Assert.Equal("settings", settings.Buttons[0].Glyph);
        }

        [Fact]
        public void A_row_can_name_several_buttons_in_order_and_keeps_its_own_copy()
        {
            var source = new[]
            {
                new NamedButton("f2.accessibility", "accessibility"),
                new NamedButton("f2.language", "globe"),
            };
            var row = new ButtonRow("F2.4", ButtonScope.Fixed, true, source);
            source[0] = new NamedButton("f2.other");

            Assert.Equal("F2.4", row.Code);
            Assert.Equal("F2", row.Part);
            Assert.Equal(ButtonScope.Fixed, row.Scope);
            Assert.True(row.Decided);
            Assert.False(row.Own);
            Assert.Null(row.Id);
            Assert.Null(row.Glyph);
            Assert.Equal(2, row.Buttons.Count);
            Assert.Equal("f2.accessibility", row.Buttons[0].Id);
            Assert.Equal("accessibility", row.Buttons[0].Glyph);
            Assert.Equal("f2.language", row.Buttons[1].Id);
            Assert.Equal("globe", row.Buttons[1].Glyph);
            Assert.Throws<NotSupportedException>(() => ((IList<NamedButton>)row.Buttons)[0] = null);
        }

        [Fact]
        public void A_row_that_names_no_button_has_no_id_and_no_glyph()
        {
            var controls = new ButtonRow("A3.1", ButtonScope.Fixed, true);
            var density = new ButtonRow("F3.4", ButtonScope.Fixed, false, Array.Empty<NamedButton>());

            foreach (ButtonRow row in new[] { controls, density })
            {
                Assert.Null(row.Id);
                Assert.Null(row.Glyph);
                Assert.False(row.Own);
                Assert.Empty(row.Buttons);
            }

            Assert.True(controls.Decided);
            Assert.False(density.Decided);
        }

        [Fact]
        public void A_button_s_use_is_decided_or_not_and_a_button_may_have_no_glyph()
        {
            ButtonRow usage = One("G4.3", ButtonScope.PerProduct, false, "g4.usage", "gauge");
            ButtonRow cancel = One("G2.1", ButtonScope.Fixed, true, "g2.cancel");

            Assert.False(usage.Decided);
            Assert.Null(cancel.Glyph);
        }

        [Fact]
        public void A_row_that_holds_a_product_s_own_is_per_product_and_is_no_button()
        {
            var own = new ButtonRow("G4.9", ButtonScope.PerProduct, true, own: true);

            Assert.True(own.Own);
            Assert.Equal(ButtonScope.PerProduct, own.Scope);
            Assert.Null(own.Id);
            Assert.Null(own.Glyph);
            Assert.Empty(own.Buttons);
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

        [Theory]
        [InlineData(2)]
        [InlineData(-1)]
        public void A_scope_that_is_neither_fixed_nor_per_product_is_refused_as_a_place_refuses_it(int scope)
        {
            var bad = (ButtonScope)scope;

            Assert.Equal("scope", Assert.Throws<ArgumentOutOfRangeException>(() => new ButtonSlot(bad, "f2.language", "globe")).ParamName);
            Assert.Equal("scope", Assert.Throws<ArgumentOutOfRangeException>(
                () => One("F2.4", bad, true, "f2.language", "globe")).ParamName);
            Assert.Equal("scope", Assert.Throws<ArgumentOutOfRangeException>(
                () => new ButtonRow("F2.4", bad, true, new[] { new NamedButton("f2.accessibility"), new NamedButton("f2.language", "globe") })).ParamName);
        }

        [Theory]
        [InlineData("a1.menu", "menu")]
        [InlineData("a1.menu", null)]
        [InlineData("a1.menu", "")]
        [InlineData("a1.menu", "   ")]
        [InlineData("a1.menu", "\t")]
        [InlineData(null, "menu")]
        [InlineData("", "menu")]
        [InlineData("   ", "menu")]
        [InlineData("\t", "menu")]
        [InlineData("a1.menu", "a glyph name longer than twenty characters")]
        public void A_row_with_an_id_accepts_exactly_the_ids_and_glyphs_a_place_accepts(string id, string glyph)
        {
            Exception placeError = Record.Exception(() => new ButtonSlot(ButtonScope.Fixed, id, glyph));
            Exception buttonError = Record.Exception(() => new NamedButton(id, glyph));
            Exception rowError = Record.Exception(() => One("A1.1", ButtonScope.Fixed, true, id, glyph));
            Exception severalError = Record.Exception(() => new ButtonRow("F2.4", ButtonScope.Fixed, true, new[] { new NamedButton("f2.language"), new NamedButton(id, glyph) }));

            Assert.Equal(placeError?.GetType(), buttonError?.GetType());
            Assert.Equal(placeError?.GetType(), rowError?.GetType());
            Assert.Equal(placeError?.GetType(), severalError?.GetType());
            if (placeError is ArgumentException placeArg)
            {
                Assert.Equal(placeArg.ParamName, Assert.IsAssignableFrom<ArgumentException>(buttonError).ParamName);
                Assert.Equal(placeArg.ParamName, Assert.IsAssignableFrom<ArgumentException>(rowError).ParamName);
                Assert.Equal(placeArg.ParamName, Assert.IsAssignableFrom<ArgumentException>(severalError).ParamName);
            }
        }

        [Fact]
        public void Null_buttons_and_two_buttons_with_one_id_are_refused()
        {
            Assert.Equal("buttons", Assert.Throws<ArgumentException>(
                () => new ButtonRow("F2.4", ButtonScope.Fixed, true, new[] { new NamedButton("f2.language"), null })).ParamName);
            Assert.Equal("buttons", Assert.Throws<ArgumentException>(
                () => new ButtonRow("F2.4", ButtonScope.Fixed, true, new[] { new NamedButton("f2.language"), new NamedButton("f2.language") })).ParamName);
        }

        [Fact]
        public void A_row_that_holds_a_product_s_own_refuses_a_button_and_a_fixed_scope()
        {
            Assert.Equal("own", Assert.Throws<ArgumentException>(
                () => new ButtonRow("G4.9", ButtonScope.PerProduct, true, new[] { new NamedButton("g4.own") }, own: true)).ParamName);
            Assert.Equal("own", Assert.Throws<ArgumentException>(
                () => new ButtonRow("G4.9", ButtonScope.Fixed, true, own: true)).ParamName);
        }
    }
}

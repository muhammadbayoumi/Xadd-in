using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using mbi.window.core;
using Xunit;

namespace Window.Core.Tests
{
    /// <summary>
    /// A part of the window that holds buttons, as step 2 of the plan #306 asks (#267): it holds its places in order, a
    /// product's own where the list puts them. A product adds a button of its own in a part that takes one, and a part
    /// that takes none refuses it. The owner's words are «زر جديد بجانب الأزرار الموجودة» ("A new button beside the
    /// existing buttons", 2026-12-09) and «Where the list puts them (Recommended)» (2026-12-12, issuecomment-7651630187).
    /// A page's actions fill A2's place and G1's items, as the one model decided (#262).
    /// </summary>
    public class ButtonPartTests
    {
        private static readonly Action Nothing = () => { };
        private static readonly ButtonAction DoesNothing = new ButtonAction(() => { });

        // G4's eight buttons of the window's own, in the list's order. Its other two rows are a line and the product's own.
        private static readonly string[] WindowOwn =
        {
            "g4.settings", "g4.usage", "g4.language", "g4.help", "g4.feedback", "g4.upgrade", "g4.get-apps", "g4.log-out",
        };

        // A part as the window builds it before it gives any action: no part of the window is drawn yet.
        private static ButtonPart Part(string code)
        {
            return new ButtonPart(code, row => null);
        }

        private static string[] Ids(ButtonPart part)
        {
            return part.Places.Select(place => place.Id).ToArray();
        }

        private static int At(ButtonPart part, ButtonSlot place)
        {
            for (int i = 0; i < part.Places.Count; i++)
                if (ReferenceEquals(part.Places[i], place))
                    return i;
            return -1;
        }

        [Fact]
        public void A_part_holds_the_list_s_rows_for_it_in_their_order()
        {
            var g4 = Part("G4");

            Assert.Equal("G4", g4.Code);
            Assert.Equal(Enumerable.Range(1, 10).Select(n => "G4." + n), g4.Rows.Select(row => row.Code));
            Assert.True(g4.Rows.All(row => row.Part == "G4"));
        }

        [Fact]
        public void A_part_holds_a_place_for_each_row_that_is_one_button_and_none_for_the_others()
        {
            // G4.1 is a line and G4.9 holds a product's own, so neither has a place of its own.
            Assert.Equal(WindowOwn, Ids(Part("G4")));

            // Parts whose every row names several buttons, one for each tab, job or group, or a setting.
            foreach (string code in new[] { "A3", "B1b", "D5", "F3", "G7" })
            {
                ButtonPart part = Part(code);

                Assert.NotEmpty(part.Rows);
                Assert.Empty(part.Places);
            }
        }

        [Fact]
        public void Every_row_of_the_list_is_in_one_of_the_twenty_parts_and_the_45_buttons_have_their_place()
        {
            List<ButtonPart> parts = WindowButtons.PartCodes.Select(Part).ToList();

            Assert.Equal(20, parts.Count);
            Assert.Equal(80, parts.Sum(part => part.Rows.Count));
            Assert.Equal(45, parts.Sum(part => part.Places.Count));
            Assert.Equal(WindowButtons.Rows.Select(row => row.Code), parts.SelectMany(part => part.Rows).Select(row => row.Code));
            Assert.Equal(WindowButtons.Rows.Where(row => row.Id != null).Select(row => row.Id),
                parts.SelectMany(part => part.Places).Select(place => place.Id));
        }

        [Fact]
        public void A_place_takes_its_scope_its_id_and_its_glyph_from_its_row()
        {
            ButtonSlot settings = Part("G4")["g4.settings"];
            ButtonSlot usage = Part("G4")["g4.usage"];
            ButtonSlot cancel = Part("G2")["g2.cancel"];

            Assert.Equal(ButtonScope.Fixed, settings.Scope);
            Assert.Equal("g4.settings", settings.Id);
            Assert.Equal("settings", settings.Glyph);

            Assert.Equal(ButtonScope.PerProduct, usage.Scope);
            Assert.Equal("gauge", usage.Glyph);

            Assert.Null(cancel.Glyph);
        }

        [Fact]
        public void A_button_whose_use_is_not_decided_starts_with_no_action_and_the_window_is_not_asked_for_one()
        {
            var asked = new List<string>();
            var g4 = new ButtonPart("G4", row => { asked.Add(row.Id); return null; });
            ButtonSlot usage = g4["g4.usage"];

            // G4's decided buttons are Settings and Language alone.
            Assert.Equal(new[] { "g4.settings", "g4.language" }, asked);
            Assert.Null(usage.Action);
            Assert.Equal(ButtonState.Inactive, usage.State);
            Assert.Equal(InactiveReason.NotDecided, usage.Reason);
            Assert.False(usage.Press());
        }

        [Fact]
        public void The_window_gives_a_decided_button_its_action()
        {
            int closed = 0;
            var action = new ButtonAction(() => closed++);
            ButtonSlot close = new ButtonPart("F1", row => action)["f1.close"];

            Assert.Same(action, close.Action);
            Assert.Equal(ButtonState.Active, close.State);
            Assert.True(close.Press());
            Assert.Equal(1, closed);
        }

        [Fact]
        public void The_window_is_asked_once_for_each_decided_button_and_for_no_other_row()
        {
            var asked = new List<string>();
            var a2 = new ButtonPart("A2", row => { asked.Add(row.Code); return null; });

            // A2.3 Share is not decided, and A2's four rows are each one button.
            Assert.Equal(new[] { "A2.1", "A2.2", "A2.4" }, asked);
            Assert.Equal(4, a2.Places.Count);
        }

        [Fact]
        public void A_decided_button_starts_with_no_action_where_none_is_given()
        {
            // A page gives A2 its main action, as part 6 builds. Until then the place says what any place without an
            // action says, while its row says its use is decided.
            var a2 = Part("A2");

            Assert.True(a2.Rows.Single(row => row.Id == "a2.main").Decided);
            Assert.Null(a2["a2.main"].Action);
            Assert.Equal(ButtonState.Inactive, a2["a2.main"].State);
            Assert.Equal(InactiveReason.NotDecided, a2["a2.main"].Reason);
            Assert.False(a2["a2.main"].Press());
        }

        [Fact]
        public void A_part_the_list_does_not_have_is_refused()
        {
            // C1, D3 and G3 are pieces of the window that hold no button.
            foreach (string code in new[] { "C1", "D3", "G3", "X9", "", "   " })
                Assert.Equal("code", Assert.Throws<ArgumentException>(() => Part(code)).ParamName);
            Assert.Equal("code", Assert.Throws<ArgumentNullException>(() => Part(null)).ParamName);
            Assert.Equal("actionOf", Assert.Throws<ArgumentNullException>(() => new ButtonPart("A1", null)).ParamName);
        }

        [Fact]
        public void A_part_is_found_by_its_code_and_a_place_by_its_id()
        {
            ButtonPart g4 = Part("G4");

            Assert.Equal("g4.usage", g4["g4.usage"].Id);
            Assert.Null(g4["rebarx.codes"]);
            Assert.Null(g4["f1.close"]);
            Assert.Null(g4["G4.USAGE"]);
            Assert.Null(g4[null]);
            Assert.Null(g4[""]);
        }

        [Fact]
        public void A_product_changes_a_per_product_place_and_cannot_change_a_fixed_one()
        {
            ButtonSlot usage = Part("G4")["g4.usage"];
            ButtonSlot settings = Part("G4")["g4.settings"];

            usage.LeaveOut();
            Assert.Equal(ButtonState.LeftOut, usage.State);
            Assert.Throws<InvalidOperationException>(() => settings.LeaveOut());
            Assert.Throws<InvalidOperationException>(() => settings.Put("rebarx.codes", "book-open", Nothing));
        }

        [Fact]
        public void A_product_adds_a_button_of_its_own_in_a_part_that_takes_one()
        {
            int pressed = 0;
            var g4 = Part("G4");

            ButtonSlot own = g4.AddOwn("rebarx.codes", "book-open", new ButtonAction(() => pressed++));

            Assert.Equal(ButtonScope.PerProduct, own.Scope);
            Assert.Equal("rebarx.codes", own.Id);
            Assert.Equal("book-open", own.Glyph);
            Assert.Same(own, g4["rebarx.codes"]);
            Assert.Equal(9, g4.Places.Count);
            Assert.Equal(ButtonState.Active, own.State);
            Assert.True(own.Press());
            Assert.Equal(1, pressed);
        }

        [Theory]
        [InlineData("D2", "D2.2", "d2.title", null)]
        [InlineData("E2", "E2.2", null, null)]
        [InlineData("F2", "F2.6", "f2.appearance", "f2.window")]
        [InlineData("G1", "G1.2", null, "g1.delete")]
        [InlineData("G4", "G4.9", "g4.get-apps", "g4.log-out")]
        [InlineData("G5", "G5.1", null, "g5.changes")]
        public void A_product_s_own_button_sits_where_the_list_puts_it(string code, string ownRow, string before, string after)
        {
            ButtonPart part = Part(code);
            Assert.Equal(ownRow, part.Rows.Single(row => row.Own).Code);

            ButtonSlot own = part.AddOwn("rebarx.own", null, DoesNothing);
            int at = At(part, own);

            Assert.True(at >= 0);
            Assert.Equal(before, at > 0 ? part.Places[at - 1].Id : null);
            Assert.Equal(after, at + 1 < part.Places.Count ? part.Places[at + 1].Id : null);
        }

        [Fact]
        public void A_product_s_own_buttons_keep_the_order_they_were_added_in()
        {
            var g4 = Part("G4");

            g4.AddOwn("rebarx.first", null, DoesNothing);
            g4.AddOwn("rebarx.second", null, DoesNothing);
            g4.AddOwn("rebarx.third", null, DoesNothing);

            Assert.Equal(new[] { "g4.settings", "g4.usage", "g4.language", "g4.help", "g4.feedback", "g4.upgrade", "g4.get-apps",
                                 "rebarx.first", "rebarx.second", "rebarx.third", "g4.log-out" }, Ids(g4));
        }

        [Fact]
        public void Six_parts_take_a_product_s_own_button_and_the_other_fourteen_do_not()
        {
            Assert.Equal(new[] { "D2", "E2", "F2", "G1", "G4", "G5" }, WindowButtons.PartCodes.Where(code => Part(code).TakesOwn));
            Assert.Equal(14, WindowButtons.PartCodes.Count(code => !Part(code).TakesOwn));
        }

        [Fact]
        public void A_part_that_takes_no_own_button_refuses_one_and_holds_what_it_held()
        {
            foreach (string code in WindowButtons.PartCodes.Where(code => !Part(code).TakesOwn))
            {
                ButtonPart part = Part(code);
                string[] before = Ids(part);

                InvalidOperationException refused = Assert.Throws<InvalidOperationException>(() => part.AddOwn("rebarx.own", null, DoesNothing));

                Assert.Contains("'" + code + "'", refused.Message);
                Assert.Equal(before, Ids(part));
                Assert.Null(part["rebarx.own"]);
            }
        }

        [Fact]
        public void A_part_that_takes_no_own_button_refuses_one_without_an_action_too()
        {
            var a1 = Part("A1");

            Assert.Throws<InvalidOperationException>(() => a1.AddOwn("rebarx.own", null));
            Assert.Throws<InvalidOperationException>(() => a1.AddOwn("rebarx.own", "book-open"));
            Assert.Equal(5, a1.Places.Count);
        }

        [Fact]
        public void A_product_s_own_button_follows_the_same_rule_as_the_window_s()
        {
            // Inactive until decided; it can be hidden, left out, and given another job and icon.
            ButtonSlot own = Part("G4").AddOwn("rebarx.codes", null);

            Assert.Equal(ButtonState.Inactive, own.State);
            Assert.Equal(InactiveReason.NotDecided, own.Reason);
            Assert.False(own.Press());

            own.Put("rebarx.codes", "book-open", Nothing);
            Assert.Equal(ButtonState.Active, own.State);

            own.Hide();
            Assert.Equal(ButtonState.Hidden, own.State);
            own.Show();
            own.LeaveOut();
            Assert.Equal(ButtonState.LeftOut, own.State);
            Assert.Throws<InvalidOperationException>(() => own.Hide());
            own.Put("rebarx.codes", "book-open", Nothing);
            Assert.Equal(ButtonState.Active, own.State);
        }

        [Fact]
        public void A_product_s_own_button_may_have_no_glyph()
        {
            ButtonSlot own = Part("G4").AddOwn("rebarx.codes", null, DoesNothing);

            Assert.Null(own.Glyph);
            Assert.Equal(ButtonState.Active, own.State);
        }

        [Fact]
        public void A_product_s_own_button_needs_an_id_no_place_in_the_part_has()
        {
            var g4 = Part("G4");

            Assert.Equal("id", Assert.Throws<ArgumentException>(() => g4.AddOwn("g4.settings", "x", DoesNothing)).ParamName);
            Assert.Equal(8, g4.Places.Count);

            g4.AddOwn("rebarx.first", null, DoesNothing);

            Assert.Equal("id", Assert.Throws<ArgumentException>(() => g4.AddOwn("rebarx.first", null, DoesNothing)).ParamName);
            Assert.Equal(9, g4.Places.Count);
        }

        [Fact]
        public void The_same_own_id_may_be_used_in_two_parts()
        {
            // A product's Details is a tab, and an item of a page's title menu.
            ButtonSlot inD2 = Part("D2").AddOwn("rebarx.details", null, DoesNothing);
            ButtonSlot inG1 = Part("G1").AddOwn("rebarx.details", null, DoesNothing);

            Assert.NotSame(inD2, inG1);
        }

        [Fact]
        public void An_own_button_with_a_missing_id_or_a_blank_glyph_is_refused_and_changes_nothing()
        {
            var g4 = Part("G4");

            Assert.Equal("id", Assert.Throws<ArgumentNullException>(() => g4.AddOwn(null, "x", DoesNothing)).ParamName);
            foreach (string blank in new[] { "", "   " })
            {
                Assert.Equal("id", Assert.Throws<ArgumentException>(() => g4.AddOwn(blank, "x", DoesNothing)).ParamName);
                Assert.Equal("glyph", Assert.Throws<ArgumentException>(() => g4.AddOwn("rebarx.own", blank, DoesNothing)).ParamName);
            }

            Assert.Equal(8, g4.Places.Count);
        }

        [Fact]
        public void ClearOwn_removes_what_the_product_added_and_leaves_the_window_s_own()
        {
            var g4 = Part("G4");
            g4.AddOwn("rebarx.first", null, DoesNothing);
            g4.AddOwn("rebarx.second", null, DoesNothing);

            g4.ClearOwn();

            Assert.Equal(WindowOwn, Ids(g4));
            Assert.Null(g4["rebarx.first"]);
            Assert.Null(g4["rebarx.second"]);
            Assert.True(g4.TakesOwn);
        }

        [Fact]
        public void ClearOwn_leaves_a_part_able_to_take_a_product_s_own_again()
        {
            var g1 = Part("G1");

            g1.AddOwn("rebarx.first", null, DoesNothing);
            g1.ClearOwn();
            g1.ClearOwn();
            ButtonSlot again = g1.AddOwn("rebarx.first", null, DoesNothing);

            Assert.Equal(new[] { "rebarx.first", "g1.delete" }, Ids(g1));
            Assert.Same(again, g1["rebarx.first"]);
        }

        [Fact]
        public void ClearOwn_on_a_part_that_takes_none_changes_nothing()
        {
            ButtonPart a1 = Part("A1");
            string[] before = Ids(a1);

            a1.ClearOwn();

            Assert.Equal(before, Ids(a1));
        }

        [Fact]
        public void A_place_keeps_its_changes_when_a_product_s_own_are_cleared()
        {
            var g4 = Part("G4");
            g4["g4.usage"].LeaveOut();
            g4.AddOwn("rebarx.own", null, DoesNothing);

            g4.ClearOwn();

            Assert.Equal(ButtonState.LeftOut, g4["g4.usage"].State);
        }

        [Fact]
        public void The_places_and_the_rows_cannot_be_changed_from_outside()
        {
            ButtonPart g4 = Part("G4");

            Assert.Throws<NotSupportedException>(() => ((IList<ButtonSlot>)g4.Places).Add(null));
            Assert.Throws<NotSupportedException>(() => ((IList<ButtonRow>)g4.Rows).RemoveAt(0));
        }

        [Fact]
        public void Two_parts_are_two_parts()
        {
            ButtonPart g4 = Part("G4");
            g4["g4.usage"].LeaveOut();
            g4.AddOwn("rebarx.own", null, DoesNothing);

            ButtonPart builtAgain = Part("G4");

            Assert.Equal(ButtonState.Inactive, builtAgain["g4.usage"].State);
            Assert.Null(builtAgain["rebarx.own"]);
            Assert.NotSame(g4["g4.settings"], builtAgain["g4.settings"]);
        }

        [Fact]
        public void A_page_s_main_action_goes_in_A2_s_one_place_for_it()
        {
            // The roles the owner approved: A2 holds the title and one main action, and the page's other actions wait in
            // its title menu (G1) (muhammadbayoumi/oxygen#5, issuecomment-7507608871).
            var a2 = Part("A2");

            Assert.Equal(new[] { "a2.title", "a2.main", "a2.share", "a2.activity-toggle" }, Ids(a2));
            ButtonSlot main = a2["a2.main"];
            Assert.Equal(ButtonScope.PerProduct, main.Scope);

            var done = new TaskCompletionSource<bool>();
            int started = 0;
            var write = new ButtonAction((t, p) => { started++; return done.Task; }, emphasis: ButtonEmphasis.Primary,
                confirmText: "Write the bar schedule?");
            main.Put("rebarx.write-schedule", null, write);

            Assert.Equal(ButtonEmphasis.Primary, main.Emphasis);
            Assert.Equal("Write the bar schedule?", main.ConfirmText);
            Assert.True(main.PressConfirmed(write));
            Assert.Equal(1, started);
            Assert.True(main.Running.IsRunning);
        }

        [Fact]
        public void The_next_page_s_main_action_takes_A2_s_place_and_the_work_runs_on()
        {
            var a2 = Part("A2");
            ButtonSlot main = a2["a2.main"];
            var done = new TaskCompletionSource<bool>();
            var write = new ButtonAction((t, p) => done.Task);
            main.Put("rebarx.write-schedule", null, write);
            Assert.True(main.Press());

            int opened = 0;
            main.Put("rebarx.open", null, new ButtonAction(() => opened++));

            Assert.Equal("rebarx.open", main.Id);
            Assert.True(main.Press());
            Assert.Equal(1, opened);

            // The run is the action's (#330): where the same action is put again, its work keeps the button from acting.
            ButtonSlot again = a2["a2.share"];
            again.Put("rebarx.write-schedule", null, write);
            Assert.True(again.Running.IsRunning);
            Assert.Equal(ButtonState.Inactive, again.State);
            Assert.Equal(InactiveReason.CannotActNow, again.Reason);
        }

        [Fact]
        public void A_page_s_actions_fill_G1_s_items_and_the_next_page_s_replace_them()
        {
            var g1 = Part("G1");

            g1.AddOwn("rebarx.export-dxf", null, DoesNothing);
            g1.AddOwn("rebarx.details", null, new ButtonAction(Nothing, () => false));
            Assert.Equal(new[] { "rebarx.export-dxf", "rebarx.details", "g1.delete" }, Ids(g1));
            Assert.Equal(ButtonState.Inactive, g1["rebarx.details"].State);

            // The next page: its actions take the row, and the page before keeps none there.
            g1.ClearOwn();
            g1.AddOwn("rebarx.refresh", null, DoesNothing);

            Assert.Equal(new[] { "rebarx.refresh", "g1.delete" }, Ids(g1));
            Assert.Null(g1["rebarx.export-dxf"]);
            Assert.Null(g1["rebarx.details"]);
            Assert.Equal(ButtonState.Inactive, g1["g1.delete"].State);
        }
    }
}

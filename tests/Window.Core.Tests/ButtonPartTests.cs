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
    /// existing buttons", 2026-12-09), «Where the list puts them (Recommended)» (2026-12-12, issuecomment-7651630187), and
    /// on 2026-12-14 a place for each named button (78 places since A2.5, #526; 70 since W-S6 part 5, #961) and each window id belonging to its own row alone
    /// (issuecomment-7689255565). A page's main action fills A2's place, as the one model decided (#262), and a product's own items fill G1.2.
    /// </summary>
    public class ButtonPartTests
    {
        private static readonly Action Nothing = () => { };
        private static readonly ButtonAction DoesNothing = new ButtonAction(() => { });

        // G4's six buttons of the window's own, in the list's order. Its other two rows are a line and the product's own.
        // Upgrade plan and Get apps and extensions were taken out (#961 -7868595598, point 6).
        private static readonly string[] WindowOwn =
        {
            "g4.settings", "g4.usage", "g4.language", "g4.help", "g4.feedback", "g4.log-out",
        };

        // G1's ten buttons of the window's own, in the list's order. G1.1 is a muted line and G1.2 holds a product's own.
        // Open in web and Install as app were taken out (#961 -7868595598, point 6).
        private static readonly string[] G1WindowOwn =
        {
            "g1.share", "g1.export",
            "g1.pin", "g1.rename", "g1.duplicate",
            "g1.add-to-project", "g1.refresh", "g1.details", "g1.give-feedback",
            "g1.delete",
        };

        // F2's twelve buttons of the window's own, in the list's order. F2.6 sits between Privacy and Window. Wellbeing,
        // Capabilities, Plugins and Code were taken out (#961 -7868595598, point 6).
        private static readonly string[] F2WindowOwn =
        {
            "f2.search",
            "f2.account", "f2.billing", "f2.usage",
            "f2.appearance",
            "f2.accessibility", "f2.language",
            "f2.your-claude", "f2.notifications", "f2.privacy",
            "f2.window",
            "f2.about",
        };

        // A part as the window builds it before it gives any action: no part of the window is drawn yet.
        private static ButtonPart Part(string code)
        {
            return new ButtonPart(code, id => null);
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
            // G4.7 and G4.8 were taken out, and the codes after keep their numbers (#961 -7868595598, point 6).
            Assert.Equal(new[] { "G4.1", "G4.2", "G4.3", "G4.4", "G4.5", "G4.6", "G4.9", "G4.10" }, g4.Rows.Select(row => row.Code));
            Assert.True(g4.Rows.All(row => row.Part == "G4"));
        }

        [Fact]
        public void A_part_holds_a_place_for_each_named_button_and_none_for_rows_without_places()
        {
            // G4.1 is a line and G4.9 holds a product's own, so neither has a place of its own.
            Assert.Equal(WindowOwn, Ids(Part("G4")));

            // Parts whose rows are only window controls, page content or settings controls.
            foreach (string code in new[] { "A3", "B1b", "D5", "F3" })
            {
                ButtonPart part = Part(code);

                Assert.NotEmpty(part.Rows);
                Assert.Empty(part.Places);
            }

            // G6 and G7 hold the places of their multi-button rows in order.
            Assert.Equal(new[] { "g6.left", "g6.right", "g6.top", "g6.bottom", "g6.expand", "g6.new-window" }, Ids(Part("G6")));
            Assert.Equal(new[] { "g7.file", "g7.edit", "g7.view", "g7.go", "g7.help" }, Ids(Part("G7")));
            Assert.All(Part("G7").Places, place =>
            {
                Assert.Equal(ButtonScope.Fixed, place.Scope);
                Assert.Null(place.Glyph);
                Assert.Equal(InactiveReason.NotDecided, place.Reason);
            });
        }

        [Theory]
        [InlineData("A1", 5)]
        [InlineData("A2", 5)]
        [InlineData("A3", 0)]
        [InlineData("B1a", 6)]
        [InlineData("B1b", 0)]
        [InlineData("B2", 1)]
        [InlineData("D1", 3)]
        [InlineData("D2", 1)]
        [InlineData("D5", 0)]
        [InlineData("E1", 1)]
        [InlineData("E2", 0)]
        [InlineData("F1", 1)]
        [InlineData("F2", 12)]
        [InlineData("F3", 0)]
        [InlineData("G1", 10)]
        [InlineData("G2", 2)]
        [InlineData("G4", 6)]
        [InlineData("G5", 6)]
        [InlineData("G6", 6)]
        [InlineData("G7", 5)]
        public void Each_part_s_count_of_places_is_the_list_s(string code, int places)
        {
            Assert.Equal(places, Part(code).Places.Count);
        }

        [Fact]
        public void Every_row_of_the_list_is_in_one_of_the_twenty_parts_and_the_70_buttons_have_their_place()
        {
            List<ButtonPart> parts = WindowButtons.PartCodes.Select(Part).ToList();

            Assert.Equal(20, parts.Count);
            Assert.Equal(78, parts.Sum(part => part.Rows.Count));
            Assert.Equal(70, parts.Sum(part => part.Places.Count));
            Assert.Equal(33, parts.SelectMany(part => part.Places).Count(place => place.Scope == ButtonScope.Fixed));
            Assert.Equal(37, parts.SelectMany(part => part.Places).Count(place => place.Scope == ButtonScope.PerProduct));
            Assert.Equal(WindowButtons.Rows.Select(row => row.Code), parts.SelectMany(part => part.Rows).Select(row => row.Code));
            Assert.Equal(WindowButtons.Rows.SelectMany(row => row.Buttons).Select(button => button.Id),
                parts.SelectMany(part => part.Places).Select(place => place.Id));
        }

        [Fact]
        public void F2_s_places_are_its_12_in_order_with_the_product_s_own_between_privacy_and_window()
        {
            var f2 = Part("F2");

            Assert.Equal(F2WindowOwn, Ids(f2));

            f2.AddOwn("rebarx.codes", "book-open", DoesNothing);

            string[] expected = F2WindowOwn.Take(10).Concat(new[] { "rebarx.codes" }).Concat(F2WindowOwn.Skip(10)).ToArray();
            Assert.Equal(expected, Ids(f2));
        }

        [Fact]
        public void G1_s_places_are_its_12_in_order_with_the_product_s_own_before_share()
        {
            var g1 = Part("G1");

            Assert.Equal(G1WindowOwn, Ids(g1));

            g1.AddOwn("rebarx.export-dxf", null, DoesNothing);

            Assert.Equal(new[] { "rebarx.export-dxf" }.Concat(G1WindowOwn).ToArray(), Ids(g1));
        }

        [Fact]
        public void A_place_takes_its_scope_its_id_and_its_glyph_from_its_row()
        {
            ButtonSlot settings = Part("G4")["g4.settings"];
            ButtonSlot usage = Part("G4")["g4.usage"];
            ButtonSlot cancel = Part("G2")["g2.cancel"];
            ButtonSlot language = Part("F2")["f2.language"];
            ButtonSlot billing = Part("F2")["f2.billing"];

            Assert.Equal(ButtonScope.Fixed, settings.Scope);
            Assert.Equal("g4.settings", settings.Id);
            Assert.Equal("settings", settings.Glyph);

            Assert.Equal(ButtonScope.PerProduct, usage.Scope);
            Assert.Equal("gauge", usage.Glyph);

            Assert.Null(cancel.Glyph);

            Assert.Equal(ButtonScope.Fixed, language.Scope);
            Assert.Equal("globe", language.Glyph);

            Assert.Equal(ButtonScope.PerProduct, billing.Scope);
            Assert.Equal("credit-card", billing.Glyph);
        }

        [Fact]
        public void A_button_whose_use_is_not_decided_starts_with_no_action_and_the_window_is_not_asked_for_one()
        {
            var asked = new List<string>();
            var g4 = new ButtonPart("G4", id => { asked.Add(id); return null; });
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
            ButtonSlot close = new ButtonPart("F1", id => action)["f1.close"];

            Assert.Same(action, close.Action);
            Assert.Equal(ButtonState.Active, close.State);
            Assert.True(close.Press());
            Assert.Equal(1, closed);
        }

        [Fact]
        public void The_window_is_asked_once_for_each_decided_button_and_for_no_other_row()
        {
            var askedA2 = new List<string>();
            var a2 = new ButtonPart("A2", id => { askedA2.Add(id); return null; });

            // A2.3 Share is not decided, and A2's five rows are each one button.
            Assert.Equal(new[] { "a2.title", "a2.main", "a2.activity-toggle", "a2.more" }, askedA2);
            Assert.Equal(5, a2.Places.Count);

            // F2.4 names two decided buttons: each is asked by its own id and can take its own action.
            int accessibilityRuns = 0;
            int languageRuns = 0;
            var askedF2 = new List<string>();
            var f2 = new ButtonPart("F2", id =>
            {
                askedF2.Add(id);
                if (id == "f2.accessibility")
                    return new ButtonAction(() => accessibilityRuns++);
                if (id == "f2.language")
                    return new ButtonAction(() => languageRuns++);
                return null;
            });

            Assert.Equal(new[] { "f2.search", "f2.appearance", "f2.accessibility", "f2.language", "f2.window", "f2.about" }, askedF2);
            Assert.True(f2["f2.accessibility"].Press());
            Assert.True(f2["f2.language"].Press());
            Assert.Equal(1, accessibilityRuns);
            Assert.Equal(1, languageRuns);
        }

        [Fact]
        public void A_decided_button_starts_with_no_action_where_none_is_given()
        {
            // A page gives A2 its main action, as part 6 builds. Until then its reason is CannotActNow, never NotDecided,
            // so the place's Reason stays the one source the tooltip reads (#262).
            var a2 = Part("A2");

            Assert.True(a2.Rows.Single(row => row.Id == "a2.main").Decided);
            Assert.Null(a2["a2.main"].Action);
            Assert.Equal(ButtonState.Inactive, a2["a2.main"].State);
            Assert.Equal(InactiveReason.CannotActNow, a2["a2.main"].Reason);
            Assert.False(a2["a2.main"].Press());
        }

        [Fact]
        public void Every_place_across_the_twenty_parts_matches_its_row_s_scope_and_decided_reason()
        {
            int decided = 0;
            int undecided = 0;

            foreach (string code in WindowButtons.PartCodes)
            {
                ButtonPart part = Part(code);
                foreach (ButtonRow row in part.Rows)
                {
                    foreach (NamedButton button in row.Buttons)
                    {
                        ButtonSlot place = part[button.Id];

                        Assert.NotNull(place);
                        Assert.Equal(row.Scope, place.Scope);
                        Assert.Equal(button.Glyph, place.Glyph);
                        Assert.Equal(ButtonState.Inactive, place.State);
                        if (row.Decided)
                        {
                            decided++;
                            Assert.NotEqual(InactiveReason.NotDecided, place.Reason);
                            Assert.Equal(InactiveReason.CannotActNow, place.Reason);
                        }
                        else
                        {
                            undecided++;
                            Assert.Equal(InactiveReason.NotDecided, place.Reason);
                        }
                    }
                }
            }

            Assert.Equal(30, decided);
            Assert.Equal(40, undecided);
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
        public void A_place_is_found_by_the_id_a_put_gave_it()
        {
            var a2 = Part("A2");
            ButtonSlot main = a2["a2.main"];

            main.Put("rebarx.write-schedule", null, DoesNothing);

            Assert.Same(main, a2["rebarx.write-schedule"]);
            Assert.Null(a2["a2.main"]);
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
            Assert.Equal(7, g4.Places.Count);
            Assert.Equal(ButtonState.Active, own.State);
            Assert.True(own.Press());
            Assert.Equal(1, pressed);
        }

        [Theory]
        [InlineData("D2", "D2.2", "d2.title", null)]
        [InlineData("E2", "E2.2", null, null)]
        [InlineData("F2", "F2.6", "f2.privacy", "f2.window")]
        [InlineData("G1", "G1.2", null, "g1.share")]
        [InlineData("G4", "G4.9", "g4.feedback", "g4.log-out")]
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

            Assert.Equal(new[] { "g4.settings", "g4.usage", "g4.language", "g4.help", "g4.feedback",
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
            Assert.Equal(6, g4.Places.Count);

            g4.AddOwn("rebarx.first", null, DoesNothing);

            Assert.Equal("id", Assert.Throws<ArgumentException>(() => g4.AddOwn("rebarx.first", null, DoesNothing)).ParamName);
            Assert.Equal(7, g4.Places.Count);
        }

        [Fact]
        public void An_own_button_cannot_take_the_id_of_a_hidden_or_left_out_place()
        {
            var g4 = Part("G4");
            ButtonSlot usage = g4["g4.usage"];
            ButtonSlot feedback = g4["g4.feedback"];

            usage.Put("rebarx.usage", "gauge", DoesNothing);
            usage.Hide();
            feedback.Put("rebarx.feedback", "message-circle", DoesNothing);
            feedback.LeaveOut();

            Assert.Equal("id", Assert.Throws<ArgumentException>(() => g4.AddOwn("rebarx.usage", null, DoesNothing)).ParamName);
            Assert.Equal("id", Assert.Throws<ArgumentException>(() => g4.AddOwn("rebarx.feedback", null, DoesNothing)).ParamName);
            Assert.Equal(6, g4.Places.Count);
            Assert.Same(usage, g4["rebarx.usage"]);
            Assert.Same(feedback, g4["rebarx.feedback"]);
        }

        [Theory]
        [InlineData("3a-own-put-window-id-in-same-part")]
        [InlineData("3b-own-put-fixed-id-in-same-part")]
        [InlineData("3c-page-put-fixed-id-in-a2")]
        [InlineData("3d-per-product-put-fixed-id-in-g4")]
        [InlineData("3e-add-own-with-freed-row-id")]
        [InlineData("3f-g1-add-own-with-g4-window-id")]
        [InlineData("3f-g5-add-own-with-a1-window-id")]
        [InlineData("3g-put-window-id-of-another-part")]
        [InlineData("3h-put-duplicate-product-id-action")]
        [InlineData("3i-put-duplicate-product-id-delegate")]
        [InlineData("3j-add-own-with-one-of-the-32-new-ids")]
        [InlineData("3k-put-sibling-id-within-same-multi-button-row")]
        public void Ids_stay_distinct_and_each_window_id_belongs_to_its_own_place_alone(string route)
        {
            ButtonPart part;
            Action attempt;

            switch (route)
            {
                case "3a-own-put-window-id-in-same-part":
                    part = Part("G4");
                    ButtonSlot g4Own = part.AddOwn("rebarx.own", null, DoesNothing);
                    attempt = () => g4Own.Put("g4.log-out", "log-out", DoesNothing);
                    break;
                case "3b-own-put-fixed-id-in-same-part":
                    part = Part("F2");
                    ButtonSlot f2Own = part.AddOwn("rebarx.own", null, DoesNothing);
                    attempt = () => f2Own.Put("f2.window", "app-window", Nothing);
                    break;
                case "3c-page-put-fixed-id-in-a2":
                    part = Part("A2");
                    attempt = () => part["a2.main"].Put("a2.activity-toggle", "list", DoesNothing);
                    break;
                case "3d-per-product-put-fixed-id-in-g4":
                    part = Part("G4");
                    attempt = () => part["g4.usage"].Put("g4.language", "globe", Nothing);
                    break;
                case "3e-add-own-with-freed-row-id":
                    part = Part("G4");
                    part["g4.usage"].Put("rebarx.usage", "gauge", DoesNothing);
                    attempt = () => part.AddOwn("g4.usage", "gauge", DoesNothing);
                    break;
                case "3f-g1-add-own-with-g4-window-id":
                    part = Part("G1");
                    attempt = () => part.AddOwn("g4.settings", "settings", DoesNothing);
                    break;
                case "3f-g5-add-own-with-a1-window-id":
                    part = Part("G5");
                    attempt = () => part.AddOwn("a1.back", "chevron-left", DoesNothing);
                    break;
                case "3g-put-window-id-of-another-part":
                    part = Part("G4");
                    attempt = () => part["g4.usage"].Put("a1.back", "chevron-left", DoesNothing);
                    break;
                case "3h-put-duplicate-product-id-action":
                    part = Part("A2");
                    part["a2.main"].Put("rebarx.shared", null, DoesNothing);
                    attempt = () => part["a2.share"].Put("rebarx.shared", "upload", DoesNothing);
                    break;
                case "3i-put-duplicate-product-id-delegate":
                    part = Part("A2");
                    part["a2.main"].Put("rebarx.shared", null, DoesNothing);
                    attempt = () => part["a2.share"].Put("rebarx.shared", "upload", Nothing);
                    break;
                case "3j-add-own-with-one-of-the-32-new-ids":
                    part = Part("G4");
                    attempt = () => part.AddOwn("g7.help", null, DoesNothing);
                    break;
                case "3k-put-sibling-id-within-same-multi-button-row":
                    part = Part("F2");
                    part["f2.account"].Put("rebarx.account", "user", DoesNothing);
                    attempt = () => part["f2.billing"].Put("f2.account", "user", DoesNothing);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(route), route, null);
            }

            string[] before = Ids(part);
            string[] fixedIds = part.Rows.Where(row => row.Scope == ButtonScope.Fixed)
                .SelectMany(row => row.Buttons).Select(button => button.Id).ToArray();

            ArgumentException refused = Assert.Throws<ArgumentException>(attempt);

            Assert.Equal("id", refused.ParamName);
            Assert.Contains("an id of its own", refused.Message);
            Assert.Equal(before, Ids(part));
            foreach (string fixedId in fixedIds)
                Assert.Equal(ButtonScope.Fixed, part[fixedId].Scope);
        }

        [Fact]
        public void Putting_a_place_s_own_row_id_or_current_id_back_is_accepted_and_refused_put_leaves_left_out_alone()
        {
            var g4 = Part("G4");
            ButtonSlot usage = g4["g4.usage"];

            usage.Put("rebarx.usage", "gauge", DoesNothing);
            usage.Put("rebarx.usage", "heart", Nothing);
            Assert.Equal("rebarx.usage", usage.Id);
            Assert.Equal("heart", usage.Glyph);

            // Putting the place's own row id back is allowed.
            usage.Put("g4.usage", "gauge", DoesNothing);
            Assert.Same(usage, g4["g4.usage"]);

            // A refused Put on a left-out place leaves it left out and unchanged.
            usage.LeaveOut();
            Assert.Throws<ArgumentException>(() => usage.Put("g4.language", "globe", DoesNothing));
            Assert.Throws<ArgumentException>(() => usage.Put("g4.language", "globe", Nothing));
            Assert.Equal(ButtonState.LeftOut, usage.State);
            Assert.Equal("g4.usage", usage.Id);
        }

        [Fact]
        public void Every_part_s_ids_stay_distinct_through_add_put_and_clear_in_sequence()
        {
            foreach (string code in WindowButtons.PartCodes)
            {
                ButtonPart part = Part(code);
                ButtonSlot perProduct = part.Places.FirstOrDefault(place => place.Scope == ButtonScope.PerProduct);

                if (part.TakesOwn)
                {
                    ButtonSlot own = part.AddOwn("rebarx.first", null, DoesNothing);
                    Assert.Equal(part.Places.Count, Ids(part).Distinct().Count());

                    own.Put("rebarx.renamed", "book-open", DoesNothing);
                    Assert.Equal(part.Places.Count, Ids(part).Distinct().Count());
                }

                if (perProduct != null)
                {
                    string rowId = perProduct.Id;
                    perProduct.Put("rebarx.replaced", null, DoesNothing);
                    Assert.Equal(part.Places.Count, Ids(part).Distinct().Count());

                    perProduct.Put(rowId, perProduct.Glyph, DoesNothing);
                    Assert.Equal(part.Places.Count, Ids(part).Distinct().Count());
                }

                part.ClearOwn();
                Assert.Equal(part.Places.Count, Ids(part).Distinct().Count());
            }
        }

        [Fact]
        public void A_put_without_an_action_says_not_decided_in_a_decided_row_s_place_too()
        {
            // A product's button put without an action is a button whose use is not decided, wherever its place is.
            ButtonSlot byAction = Part("A2")["a2.main"];
            ButtonSlot byDelegate = Part("A2")["a2.main"];

            Assert.Equal(InactiveReason.CannotActNow, byAction.Reason);
            Assert.Equal(InactiveReason.CannotActNow, byDelegate.Reason);

            byAction.Put("rebarx.later", null, (ButtonAction)null);
            byDelegate.Put("rebarx.later", null, (Action)null);

            foreach (ButtonSlot main in new[] { byAction, byDelegate })
            {
                Assert.Equal(InactiveReason.NotDecided, main.Reason);
                Assert.Equal(ButtonState.Inactive, main.State);
            }
        }

        [Theory]
        [InlineData("A2", "a2.main")]
        [InlineData("D2", "d2.title")]
        [InlineData("E1", "e1.retry")]
        [InlineData("G2", "g2.action")]
        public void A_decided_place_given_its_own_id_back_says_again_it_cannot_act_now(string code, string ownId)
        {
            // A product's button took the place, then its own id comes back with no action yet, as when a page gives
            // way. The place says then what it said when it was made: its row is decided, so never NotDecided.
            ButtonSlot place = Part(code)[ownId];

            Assert.Equal(InactiveReason.CannotActNow, place.Reason);

            place.Put("rebarx.x", null, (ButtonAction)null);
            Assert.Equal(InactiveReason.NotDecided, place.Reason);
            place.Put(ownId, null, (ButtonAction)null);
            Assert.Equal(InactiveReason.CannotActNow, place.Reason);

            // The same last step through the other form of Put.
            place.Put("rebarx.x", null, (Action)null);
            Assert.Equal(InactiveReason.NotDecided, place.Reason);
            place.Put(ownId, null, (Action)null);
            Assert.Equal(InactiveReason.CannotActNow, place.Reason);
        }

        [Fact]
        public void An_undecided_place_given_its_own_id_back_still_says_not_decided()
        {
            // What comes back is the reason the place was made with, which for a button whose use is not decided is
            // NotDecided.
            ButtonSlot usage = Part("G4")["g4.usage"];

            usage.Put("rebarx.usage", null, (ButtonAction)null);
            Assert.Equal(InactiveReason.NotDecided, usage.Reason);

            usage.Put("g4.usage", null, (ButtonAction)null);
            Assert.Equal(InactiveReason.NotDecided, usage.Reason);
        }

        [Fact]
        public void A_place_outside_any_part_still_accepts_any_non_blank_id()
        {
            var standalone = new ButtonSlot(ButtonScope.PerProduct, "rebarx.one", null, DoesNothing);

            standalone.Put("g4.settings", "settings", DoesNothing);
            Assert.Equal("g4.settings", standalone.Id);
        }

        [Fact]
        public void A_place_outside_any_part_given_its_own_id_back_with_no_action_still_says_not_decided()
        {
            // It was made to say NotDecided without an action, so its made reason coming back changes nothing there.
            ButtonSlot standalone = new ButtonSlot(ButtonScope.PerProduct, "rebarx.one", null);

            standalone.Put("rebarx.one", null, (ButtonAction)null);
            Assert.Equal(InactiveReason.NotDecided, standalone.Reason);

            standalone.Put("rebarx.one", null, (Action)null);
            Assert.Equal(InactiveReason.NotDecided, standalone.Reason);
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

            Assert.Equal(6, g4.Places.Count);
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

            Assert.Equal(new[] { "rebarx.first" }.Concat(G1WindowOwn).ToArray(), Ids(g1));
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

            Assert.Throws<NotSupportedException>(() => ((IList<ButtonSlot>)g4.Places)[0] = null);
            Assert.Throws<NotSupportedException>(() => ((IList<ButtonRow>)g4.Rows)[0] = null);
        }

        [Fact]
        public void A_places_list_read_before_a_change_does_not_change_under_its_reader()
        {
            var g4 = Part("G4");
            IReadOnlyList<ButtonSlot> before = g4.Places;

            g4.AddOwn("rebarx.own", null, DoesNothing);
            Assert.Equal(6, before.Count);
            Assert.Equal(7, g4.Places.Count);

            IReadOnlyList<ButtonSlot> withOwn = g4.Places;
            g4.ClearOwn();
            Assert.Equal(7, withOwn.Count);
            Assert.Equal(6, g4.Places.Count);

            int seen = 0;
            foreach (ButtonSlot place in g4.Places)
            {
                seen++;
                g4.ClearOwn();
                g4.AddOwn("rebarx.during-" + seen, null, DoesNothing);
            }
            Assert.Equal(6, seen);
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
            // The roles the owner approved: A2 holds the title and one main action (muhammadbayoumi/oxygen#5,
            // issuecomment-7507608871), and the page's other actions wait in ⋯ More's menu, A2.5 (#526).
            var a2 = Part("A2");

            Assert.Equal(new[] { "a2.title", "a2.main", "a2.share", "a2.activity-toggle", "a2.more" }, Ids(a2));
            ButtonSlot main = a2["a2.main"];
            Assert.Equal(ButtonScope.PerProduct, main.Scope);

            var done = new TaskCompletionSource<bool>();
            int started = 0;
            var write = new ButtonAction((t, p) => { started++; return done.Task; }, emphasis: ButtonEmphasis.Primary,
                confirm: new ConfirmRequest("Write the bar schedule?", null, "Write"));
            main.Put("rebarx.write-schedule", null, write);

            Assert.Equal(ButtonEmphasis.Primary, main.Emphasis);
            Assert.Equal("Write the bar schedule?", main.Confirm.Title);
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
        public void A_product_s_own_items_fill_G1_2_and_the_next_ones_replace_them()
        {
            var g1 = Part("G1");

            g1.AddOwn("rebarx.export-dxf", null, DoesNothing);
            g1.AddOwn("rebarx.details", null, new ButtonAction(Nothing, () => false));
            Assert.Equal(new[] { "rebarx.export-dxf", "rebarx.details" }.Concat(G1WindowOwn).ToArray(), Ids(g1));
            Assert.Equal(ButtonState.Inactive, g1["rebarx.details"].State);

            // The next page: its actions take the row, and the page before keeps none there.
            g1.ClearOwn();
            g1.AddOwn("rebarx.refresh", null, DoesNothing);

            Assert.Equal(new[] { "rebarx.refresh" }.Concat(G1WindowOwn).ToArray(), Ids(g1));
            Assert.Null(g1["rebarx.export-dxf"]);
            Assert.Null(g1["rebarx.details"]);
            Assert.Equal(ButtonState.Inactive, g1["g1.delete"].State);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using mbi.window.core;
using Xunit;

namespace Window.Core.Tests
{
    /// <summary>
    /// A place keeps the label of the product's button put in it (#472, task 6e1: the owner's answer of 2026-12-14,
    /// #306 issuecomment-7705789443), a row finds its place whatever id the place holds now (#348 item 1), and a tab's
    /// buttons split as a page's actions do (#306 issuecomment-7708926349).
    /// </summary>
    public class PlaceLabelTests
    {
        private static readonly ButtonAction DoesNothing = new ButtonAction(() => { });

        // G1's twelve buttons of the window's own, in the list's order. G1.1 is a muted line and G1.2 holds a product's
        // own.
        private static readonly string[] G1WindowOwn =
        {
            "g1.share", "g1.export", "g1.open-in-web",
            "g1.pin", "g1.install-as-app", "g1.rename", "g1.duplicate",
            "g1.add-to-project", "g1.refresh", "g1.details", "g1.give-feedback",
            "g1.delete",
        };

        // A part as the window builds it before it gives any action.
        private static ButtonPart Part(string code)
        {
            return new ButtonPart(code, id => null);
        }

        // The part's row that has the code.
        private static ButtonRow Row(ButtonPart part, string code)
        {
            return part.Rows.Single(row => row.Code == code);
        }

        private static string[] Ids(ButtonPart part)
        {
            return part.Places.Select(place => place.Id).ToArray();
        }

        // A2.2's place, where the open page's main action goes: per product, and made with "a2.main".
        private static ButtonSlot A2MainPlace()
        {
            var a2 = Part("A2");
            return a2.PlaceOf(Row(a2, "A2.2"));
        }

        // A product's button that is not a main one: its use is not decided where no job is given.
        private static PageAction Plain(string id, string label, ButtonAction action = null)
        {
            return new PageAction(id, label, "file-output", action);
        }

        // A product's main button: given, and with the primary emphasis.
        private static PageAction Primary(string id, string label)
        {
            var job = new ButtonAction(() => { }, emphasis: ButtonEmphasis.Primary);
            return new PageAction(id, label, "file-output", job);
        }

        [Fact]
        public void A_place_has_no_label_until_a_product_puts_its_button()
        {
            foreach (string code in new[] { "A2", "G1" })
            {
                foreach (ButtonSlot place in Part(code).Places)
                    Assert.Null(place.Label);
            }

            var own = new ButtonSlot(ButtonScope.PerProduct, "rebarx.write", "file-output", DoesNothing);
            Assert.Null(own.Label);
        }

        [Fact]
        public void Putting_a_product_s_button_keeps_its_label()
        {
            var action = new ButtonAction(() => { });
            ButtonSlot place = A2MainPlace();
            Assert.Equal("a2.main", place.Id);

            place.Put(new PageAction("rebarx.write-schedule", "Write schedule", "file-output", action));

            Assert.Equal("rebarx.write-schedule", place.Id);
            Assert.Equal("file-output", place.Glyph);
            Assert.Same(action, place.Action);
            Assert.Equal("Write schedule", place.Label);
        }

        [Fact]
        public void Putting_by_id_clears_the_label()
        {
            ButtonSlot place = A2MainPlace();
            place.Put(Plain("rebarx.write-schedule", "Write schedule", DoesNothing));

            place.Put("rebarx.other", null, (ButtonAction)null);
            Assert.Null(place.Label);

            // The other Put, which takes a job, clears it the same way.
            place.Put(Plain("rebarx.write-schedule", "Write schedule", DoesNothing));
            place.Put("rebarx.third", null, new Action(() => { }));
            Assert.Null(place.Label);
            Assert.Equal("rebarx.third", place.Id);
        }

        [Fact]
        public void A_refused_put_leaves_the_label()
        {
            ButtonSlot place = A2MainPlace();
            place.Put(Plain("rebarx.write-schedule", "Write schedule", DoesNothing));

            // "a2.share" is the id of another row of the list: the part refuses it before the place changes.
            ArgumentException refused = Assert.Throws<ArgumentException>(
                () => place.Put("a2.share", null, (ButtonAction)null));
            Assert.Equal("id", refused.ParamName);
            Assert.Equal("rebarx.write-schedule", place.Id);
            Assert.Equal("Write schedule", place.Label);

            // A product's button that another place of the part holds is refused the same way.
            var g1 = Part("G1");
            g1.AddOwn(Plain("rebarx.write", "Write", DoesNothing));
            ButtonSlot second = g1.AddOwn(Plain("rebarx.other", "Other", DoesNothing));

            Assert.Equal("id", Assert.Throws<ArgumentException>(
                () => second.Put(Plain("rebarx.write", "Write", DoesNothing))).ParamName);
            Assert.Equal("rebarx.other", second.Id);
            Assert.Equal("Other", second.Label);
        }

        [Fact]
        public void Putting_null_is_refused()
        {
            ButtonSlot place = A2MainPlace();

            Assert.Equal("button", Assert.Throws<ArgumentNullException>(() => place.Put((PageAction)null)).ParamName);
            Assert.Equal("a2.main", place.Id);
            Assert.Null(place.Label);
        }

        [Fact]
        public void Putting_into_a_fixed_place_is_refused_and_leaves_no_label()
        {
            var a2 = Part("A2");
            ButtonSlot place = a2.PlaceOf(Row(a2, "A2.1"));
            Assert.Equal(ButtonScope.Fixed, place.Scope);

            Assert.Throws<InvalidOperationException>(
                () => place.Put(Plain("rebarx.write-schedule", "Write", DoesNothing)));
            Assert.Equal("a2.title", place.Id);
            Assert.Null(place.Label);
        }

        [Fact]
        public void AddOwn_keeps_the_label()
        {
            var g1 = Part("G1");
            ButtonSlot first = g1.AddOwn(new PageAction("rebarx.first", "First", null, DoesNothing));
            ButtonSlot labelled = g1.AddOwn(Plain("rebarx.own", "Product's own", DoesNothing));

            Assert.Equal("Product's own", labelled.Label);
            Assert.Equal("rebarx.own", labelled.Id);
            Assert.Equal("file-output", labelled.Glyph);
            Assert.Same(DoesNothing, labelled.Action);
            Assert.Same(labelled, g1["rebarx.own"]);
            Assert.Equal("First", first.Label);
            // Drawn last among G1's own, as the other AddOwn draws one.
            Assert.Equal(new[] { "rebarx.first", "rebarx.own" }.Concat(G1WindowOwn), Ids(g1));

            // An id of the window's list is refused by PageAction, and by AddOwn, and adds nothing.
            int count = g1.Places.Count;
            Assert.Equal("id", Assert.Throws<ArgumentException>(
                () => g1.AddOwn(new PageAction("g1.share", "Share", null, DoesNothing))).ParamName);
            Assert.Equal("id", Assert.Throws<ArgumentException>(
                () => g1.AddOwn("g1.share", null, DoesNothing)).ParamName);
            Assert.Equal(count, g1.Places.Count);

            Assert.Equal("button", Assert.Throws<ArgumentNullException>(() => g1.AddOwn((PageAction)null)).ParamName);
            Assert.Equal(count, g1.Places.Count);
        }

        [Fact]
        public void ClearOwn_removes_labelled_places_too()
        {
            var g1 = Part("G1");
            g1.AddOwn("rebarx.first", null, DoesNothing);
            g1.AddOwn(Plain("rebarx.own", "Product's own", DoesNothing));

            g1.ClearOwn();

            Assert.Equal(G1WindowOwn, Ids(g1));
            Assert.Null(g1["rebarx.first"]);
            Assert.Null(g1["rebarx.own"]);
        }

        [Fact]
        public void PlaceOf_finds_a_row_s_place_after_a_put()
        {
            var a2 = Part("A2");
            ButtonRow row = Row(a2, "A2.2");
            ButtonSlot before = a2.PlaceOf(row);
            Assert.Same(a2["a2.main"], before);

            before.Put(Plain("rebarx.write-schedule", "Write schedule", DoesNothing));

            // The indexer finds a place only by the id it holds now; the row finds it whatever it holds (#348 item 1).
            Assert.Null(a2["a2.main"]);
            Assert.Same(before, a2["rebarx.write-schedule"]);
            Assert.Same(before, a2.PlaceOf(row));
            Assert.Equal("Write schedule", a2.PlaceOf(row).Label);
        }

        [Fact]
        public void PlaceOf_finds_each_button_of_a_row_of_several()
        {
            var g1 = Part("G1");
            ButtonRow row = Row(g1, "G1.3");
            Assert.Equal(3, row.Buttons.Count);

            Assert.Same(g1["g1.share"], g1.PlaceOf(row));
            Assert.Same(g1["g1.share"], g1.PlaceOf(row, 0));
            Assert.Same(g1["g1.export"], g1.PlaceOf(row, 1));
            Assert.Same(g1["g1.open-in-web"], g1.PlaceOf(row, 2));
        }

        [Fact]
        public void PlaceOf_finds_a_row_given_by_WindowButtons_too()
        {
            var g1 = Part("G1");
            ButtonRow row = WindowButtons.Rows.Single(one => one.Code == "G1.3");
            Assert.Same(g1["g1.export"], g1.PlaceOf(row, 1));

            // The same row again, made anew with its code: found by the code, not by the row's object.
            var again = new ButtonRow("G1.3", ButtonScope.PerProduct, false, new[]
            {
                new NamedButton("g1.share", "upload"), new NamedButton("g1.export", "arrow-down-to-line"),
            });
            Assert.Same(g1["g1.share"], g1.PlaceOf(again));
            Assert.Same(g1["g1.export"], g1.PlaceOf(again, 1));
        }

        [Fact]
        public void PlaceOf_returns_null_for_a_row_of_another_part_a_row_with_no_button_and_the_own_row()
        {
            var g1 = Part("G1");
            ButtonRow ownRow = g1.Rows.Single(row => row.Own);
            ButtonRow line = Row(g1, "G1.1");
            Assert.Empty(line.Buttons);
            var a2 = Part("A2");

            Assert.Null(g1.PlaceOf(Row(a2, "A2.2")));
            Assert.Null(g1.PlaceOf(Row(a2, "A2.2"), 0));
            Assert.Null(g1.PlaceOf(line));
            Assert.Null(g1.PlaceOf(ownRow));
            // A row that names no button has no place at any index: it is not refused.
            Assert.Null(g1.PlaceOf(ownRow, 3));
            Assert.Null(g1.PlaceOf(line, -1));
        }

        [Fact]
        public void PlaceOf_refuses_a_null_row_and_a_button_out_of_range()
        {
            var a2 = Part("A2");
            ButtonRow row = Row(a2, "A2.2");

            Assert.Equal("row", Assert.Throws<ArgumentNullException>(() => a2.PlaceOf(null)).ParamName);
            Assert.Equal("button", Assert.Throws<ArgumentOutOfRangeException>(
                () => a2.PlaceOf(row, -1)).ParamName);
            Assert.Equal("button", Assert.Throws<ArgumentOutOfRangeException>(
                () => a2.PlaceOf(row, 1)).ParamName);
        }

        [Fact]
        public void PlaceOf_tells_rows_apart_by_letter_case()
        {
            // ButtonRow takes a code in small letters too, so the same code in another case can be given.
            var lower = new ButtonRow("a2.2", ButtonScope.PerProduct, true, new[] { new NamedButton("a2.main") });
            var a2 = Part("A2");

            Assert.Null(a2.PlaceOf(lower));
            Assert.Equal("a2.main", a2.PlaceOf(Row(a2, "A2.2")).Id);
        }

        [Fact]
        public void A_tab_splits_its_buttons_as_a_page_does()
        {
            PageAction share = Plain("rebarx.share", "Share", DoesNothing);
            PageAction write = Primary("rebarx.write-schedule", "Write schedule");
            PageAction details = Plain("rebarx.details", "Details");

            var tab = new SideTab("rebarx.schedule", "Schedule", new[] { share, write, details });

            Assert.Same(write, tab.MainButton);
            Assert.Equal(new[] { share, details }, tab.OtherButtons);
            Assert.Equal(new[] { share, write, details }, tab.Buttons);
        }

        [Fact]
        public void A_tab_with_no_main_button_has_none()
        {
            PageAction share = Plain("rebarx.share", "Share", DoesNothing);
            PageAction details = Plain("rebarx.details", "Details");

            var tab = new SideTab("rebarx.schedule", "Schedule", new[] { share, details });

            Assert.Null(tab.MainButton);
            Assert.Equal(new[] { share, details }, tab.OtherButtons);
            Assert.Equal(new[] { share, details }, tab.Buttons);
        }

        [Fact]
        public void A_tab_refuses_two_main_buttons()
        {
            PageAction write = Primary("rebarx.write", "Write");
            PageAction remove = Primary("rebarx.delete", "Delete");

            ArgumentException error = Assert.Throws<ArgumentException>(
                () => new SideTab("rebarx.schedule", "Schedule", new[] { write, remove }));

            Assert.Equal("buttons", error.ParamName);
            Assert.Contains("one main button", error.Message);
        }

        [Fact]
        public void A_tab_copies_its_buttons()
        {
            PageAction share = Plain("rebarx.share", "Share", DoesNothing);
            PageAction write = Primary("rebarx.write-schedule", "Write schedule");
            var buttons = new List<PageAction> { share, write };

            var tab = new SideTab("rebarx.schedule", "Schedule", buttons);

            buttons.Add(Plain("rebarx.details", "Details"));
            Assert.Equal(new[] { share, write }, tab.Buttons);
            Assert.Single(tab.OtherButtons);
            Assert.Same(share, tab.OtherButtons[0]);
        }

        [Fact]
        public void A_tab_with_no_buttons_has_empty_lists_and_no_main()
        {
            SideTab[] tabs =
            {
                new SideTab("rebarx.notes", "Notes"),
                new SideTab("rebarx.notes", "Notes", new PageAction[0]),
            };

            foreach (SideTab tab in tabs)
            {
                Assert.Null(tab.MainButton);
                Assert.Empty(tab.Buttons);
                Assert.Empty(tab.OtherButtons);
            }
        }

        [Fact]
        public void A_tab_keeps_two_buttons_whose_ids_differ_only_in_letter_case()
        {
            PageAction lower = Plain("rebarx.write", "Write");
            PageAction upper = Plain("REBARX.WRITE", "Write");

            var tab = new SideTab("rebarx.schedule", "Schedule", new[] { lower, upper });

            Assert.Equal(new[] { lower, upper }, tab.Buttons);
            Assert.Equal(new[] { lower, upper }, tab.OtherButtons);
        }
    }
}

using System;
using System.Linq;
using mbi.window.core;
using Xunit;

namespace Window.Core.Tests
{
    /// <summary>
    /// A page's export (#1191): an action with alternatives, which A2.3, the place Share held, draws as a split button, its
    /// label on the main part and its alternatives in the menu its chevron opens. A page with none leaves A2.3 out. The seam
    /// agreed on #1167 (2026-12-20): the window core carries it, and RebarX's Drawing page only sets it (T6d).
    /// </summary>
    public class PageExportTests
    {
        private static PageAction Plain(string id, string label, Func<bool> canRun = null, Action run = null)
        {
            return new PageAction(id, label, null, new ButtonAction(run ?? (() => { }), canRun));
        }

        private static PageAction Export(params PageAction[] alternatives)
        {
            return new PageAction("rebarx.export-pdf", "Export PDF", null, new ButtonAction(() => { }), alternatives);
        }

        private static PageAction Cad()
        {
            return Plain("rebarx.export-cad", "Export CAD (DWG + DXF)");
        }

        private sealed class Window
        {
            public readonly ButtonPart A2 = new ButtonPart("A2", id => null);
            public readonly ButtonPart D2 = new ButtonPart("D2", id => null);
            public readonly PageOpener Opener;

            public Window()
            {
                Opener = new PageOpener(A2, D2);
            }

            public ButtonSlot Place(string code)
            {
                return A2.PlaceOf(A2.Rows.Single(row => row.Code == code));
            }
        }

        private static WindowContent Content(params WindowPage[] pages)
        {
            var piles = new PageElement("rebarx.piles", "Piles", pages);
            return new WindowContent(new[] { new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[] { piles }) }, new SideTab[0]);
        }

        [Fact]
        public void An_action_keeps_its_alternatives_in_order_and_has_none_by_default()
        {
            PageAction dwg = Plain("rebarx.dwg", "DWG");
            PageAction dxf = Plain("rebarx.dxf", "DXF");

            var export = new PageAction("rebarx.pdf", "PDF", null, null, new[] { dwg, dxf });

            Assert.Equal(new[] { dwg, dxf }, export.Alternatives);
            Assert.Empty(Plain("rebarx.one", "One").Alternatives);
            Assert.Empty(new PageAction("rebarx.two", "Two", null, null, null).Alternatives);
        }

        [Fact]
        public void An_action_refuses_a_null_a_nested_or_a_repeated_alternative()
        {
            PageAction nested = Export(Cad());

            Assert.Equal("alternatives", Assert.Throws<ArgumentException>(
                () => new PageAction("rebarx.pdf", "PDF", null, null, new PageAction[] { null })).ParamName);
            Assert.Equal("alternatives", Assert.Throws<ArgumentException>(
                () => new PageAction("rebarx.pdf", "PDF", null, null, new[] { nested })).ParamName);
            Assert.Equal("alternatives", Assert.Throws<ArgumentException>(
                () => new PageAction("rebarx.pdf", "PDF", null, null, new[] { Cad(), Cad() })).ParamName);
            Assert.Equal("alternatives", Assert.Throws<ArgumentException>(
                () => new PageAction("rebarx.pdf", "PDF", null, null, new[] { Plain("rebarx.pdf", "Again") })).ParamName);
        }

        // Ids are told apart letter by letter, as every id of the window is: one differing only in case is another id.
        [Fact]
        public void Alternatives_whose_ids_differ_only_in_case_are_two()
        {
            var export = new PageAction("rebarx.pdf", "PDF", null, null, new[] { Plain("rebarx.dwg", "DWG"), Plain("REBARX.DWG", "DWG too"), Plain("Rebarx.Pdf", "PDF too") });

            Assert.Equal(3, export.Alternatives.Count);
        }

        [Fact]
        public void A_page_keeps_its_export_and_has_none_by_default()
        {
            PageAction export = Export(Cad());

            var page = new WindowPage("rebarx.drawing", "Drawing", export: export);

            Assert.Same(export, page.Export);
            Assert.Null(new WindowPage("rebarx.inputs", "Inputs").Export);
        }

        [Fact]
        public void A_page_refuses_an_export_with_no_alternatives()
        {
            var plain = new PageAction("rebarx.export-pdf", "Export PDF", null, null);

            Assert.Equal("export", Assert.Throws<ArgumentException>(
                () => new WindowPage("rebarx.drawing", "Drawing", export: plain)).ParamName);
        }

        [Fact]
        public void A_page_refuses_an_export_whose_id_or_an_alternative_s_is_another_action_s()
        {
            PageAction main = new PageAction("rebarx.export-cad", "Write", null, new ButtonAction(() => { }, emphasis: ButtonEmphasis.Primary));
            PageAction empty = Plain("rebarx.export-pdf", "Recognize");
            var choice = new PageChoice("rebarx.export-cad", "Choose", null, new[] { Plain("rebarx.pile", "Pile") });

            Assert.Equal("export", Assert.Throws<ArgumentException>(
                () => new WindowPage("rebarx.drawing", "Drawing", actions: new[] { main }, export: Export(Cad()))).ParamName);
            Assert.Equal("export", Assert.Throws<ArgumentException>(
                () => new WindowPage("rebarx.drawing", "Drawing", emptyAction: empty, export: Export(Cad()))).ParamName);
            Assert.Equal("export", Assert.Throws<ArgumentException>(
                () => new WindowPage("rebarx.drawing", "Drawing", emptyChoice: choice, export: Export(Cad()))).ParamName);
        }

        // The split runs its commands at once: ButtonSlot.Press refuses one that asks first, so the page refuses it when made.
        [Fact]
        public void A_page_refuses_an_export_or_an_alternative_that_asks_first()
        {
            var asks = new ButtonAction(() => { }, confirm: new ConfirmRequest("Export now?", null, "Export"));
            var mainAsks = new PageAction("rebarx.export-pdf", "Export PDF", null, asks, new[] { Cad() });
            var optionAsks = Export(new PageAction("rebarx.export-cad", "Export CAD", null, asks));

            Assert.Equal("export", Assert.Throws<ArgumentException>(
                () => new WindowPage("rebarx.drawing", "Drawing", export: mainAsks)).ParamName);
            Assert.Equal("export", Assert.Throws<ArgumentException>(
                () => new WindowPage("rebarx.drawing", "Drawing", export: optionAsks)).ParamName);
        }

        [Fact]
        public void A_page_refuses_alternatives_anywhere_but_its_export()
        {
            PageAction split = Export(Cad());
            var choice = new PageChoice("rebarx.choose", "Choose", null, new[] { split });

            Assert.Equal("actions", Assert.Throws<ArgumentException>(
                () => new WindowPage("rebarx.drawing", "Drawing", actions: new[] { split })).ParamName);
            Assert.Equal("emptyAction", Assert.Throws<ArgumentException>(
                () => new WindowPage("rebarx.drawing", "Drawing", emptyAction: split)).ParamName);
            Assert.Equal("emptyChoice", Assert.Throws<ArgumentException>(
                () => new WindowPage("rebarx.drawing", "Drawing", emptyChoice: choice)).ParamName);
        }

        [Fact]
        public void A2_3_is_left_out_until_a_page_with_an_export_opens()
        {
            var window = new Window();

            Assert.Equal(ButtonState.LeftOut, window.Place("A2.3").State);
            Assert.Empty(window.Opener.ExportPlaces);
        }

        [Fact]
        public void Opening_a_page_with_an_export_puts_it_in_A2_3_and_its_alternatives_in_order()
        {
            var window = new Window();
            PageAction dwg = Plain("rebarx.dwg", "DWG");
            PageAction dxf = Plain("rebarx.dxf", "DXF");
            PageAction export = Export(dwg, dxf);

            window.Opener.Open(Content(new WindowPage("rebarx.drawing", "Drawing", export: export)), "rebarx.drawing");

            ButtonSlot place = window.Place("A2.3");
            Assert.Equal("rebarx.export-pdf", place.Id);
            Assert.Equal("Export PDF", place.Label);
            Assert.Same(export.Action, place.Action);
            Assert.Equal(ButtonState.Active, place.State);
            Assert.Equal(new[] { "rebarx.dwg", "rebarx.dxf" }, window.Opener.ExportPlaces.Select(p => p.Id));
            Assert.Equal(new[] { "DWG", "DXF" }, window.Opener.ExportPlaces.Select(p => p.Label));
            Assert.Same(dwg.Action, window.Opener.ExportPlaces[0].Action);
        }

        [Fact]
        public void An_alternative_s_place_acts_only_while_it_can_and_runs_its_own_job()
        {
            var window = new Window();
            bool ready = false;
            int ran = 0;
            PageAction cad = Plain("rebarx.export-cad", "Export CAD (DWG + DXF)", () => ready, () => ran++);
            window.Opener.Open(Content(new WindowPage("rebarx.drawing", "Drawing", export: Export(cad))), "rebarx.drawing");
            ButtonSlot place = window.Opener.ExportPlaces.Single();

            Assert.Equal(ButtonState.Inactive, place.State);
            Assert.Equal(InactiveReason.CannotActNow, place.Reason);
            Assert.False(place.Press());
            ready = true;
            Assert.True(place.Press());
            Assert.Equal(1, ran);
            Assert.Equal(ButtonState.Active, window.Place("A2.3").State);
        }

        [Fact]
        public void A_page_with_no_export_and_a_close_leave_A2_3_out()
        {
            var window = new Window();
            var drawing = new WindowPage("rebarx.drawing", "Drawing", export: Export(Cad()));
            var inputs = new WindowPage("rebarx.inputs", "Inputs");
            WindowContent content = Content(drawing, inputs);

            window.Opener.Open(content, "rebarx.drawing");
            window.Opener.Open(content, "rebarx.inputs");
            Assert.Equal(ButtonState.LeftOut, window.Place("A2.3").State);
            Assert.Empty(window.Opener.ExportPlaces);

            window.Opener.Open(content, "rebarx.drawing");
            window.Opener.Close();
            Assert.Equal(ButtonState.LeftOut, window.Place("A2.3").State);
            Assert.Empty(window.Opener.ExportPlaces);
        }

        [Fact]
        public void One_page_s_export_id_is_free_for_the_next_page_s_main_action_and_back()
        {
            var window = new Window();
            var first = new WindowPage("rebarx.first", "First",
                actions: new[] { new PageAction("rebarx.x", "X", null, new ButtonAction(() => { }, emphasis: ButtonEmphasis.Primary)) },
                export: new PageAction("rebarx.y", "Y", null, null, new[] { Plain("rebarx.z", "Z") }));
            var second = new WindowPage("rebarx.second", "Second",
                actions: new[] { new PageAction("rebarx.y", "Y", null, new ButtonAction(() => { }, emphasis: ButtonEmphasis.Primary)) },
                export: new PageAction("rebarx.x", "X", null, null, new[] { Plain("rebarx.z", "Z") }));
            var third = new WindowPage("rebarx.third", "Third",
                export: new PageAction("rebarx.y", "Y", null, null, new[] { Plain("rebarx.z", "Z") }));
            WindowContent content = Content(first, second, third);

            window.Opener.Open(content, "rebarx.first");
            window.Opener.Open(content, "rebarx.second");
            Assert.Equal("rebarx.y", window.Place("A2.2").Id);
            Assert.Equal("rebarx.x", window.Place("A2.3").Id);

            window.Opener.Open(content, "rebarx.third");
            Assert.Equal(ButtonState.LeftOut, window.Place("A2.2").State);
            Assert.Equal("rebarx.y", window.Place("A2.3").Id);

            // Closed, both places hold the ids and glyphs their rows made them with again (#267's list).
            window.Opener.Close();
            Assert.Equal(WindowButtons.MainId, window.Place("A2.2").Id);
            Assert.Null(window.Place("A2.2").Glyph);
            Assert.Equal(WindowButtons.ShareId, window.Place("A2.3").Id);
            Assert.Equal("upload", window.Place("A2.3").Glyph);
            Assert.Equal(ButtonState.LeftOut, window.Place("A2.3").State);
        }

        [Fact]
        public void An_export_whose_id_a_product_s_put_holds_is_refused_before_any_change()
        {
            var window = new Window();
            var plain = new WindowPage("rebarx.inputs", "Inputs");
            var drawing = new WindowPage("rebarx.drawing", "Drawing", export: Export(Cad()));
            WindowContent content = Content(plain, drawing);
            window.Opener.Open(content, "rebarx.inputs");
            window.Place("A2.5").Put("rebarx.export-pdf", null, (ButtonAction)null);

            var error = Assert.Throws<ArgumentException>(() => window.Opener.Open(content, "rebarx.drawing"));

            Assert.Equal("pageId", error.ParamName);
            Assert.Same(plain, window.Opener.Page);
            Assert.Equal(ButtonState.LeftOut, window.Place("A2.3").State);
            Assert.Empty(window.Opener.ExportPlaces);
        }
    }
}

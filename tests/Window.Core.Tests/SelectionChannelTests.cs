using System;
using System.Collections.Generic;
using System.Linq;
using mbi.window.core;
using Xunit;

namespace Window.Core.Tests
{
    /// <summary>
    /// The selection channel (W-S6 part 4, #900; the contract #306 -7749705805, with SH-4's amendments -7749950693): one
    /// selection per page, shared by the page, the side pane and Excel. A repeat of the current selection is dropped, so
    /// the three never echo one another; keys arrive canonical and are compared ordinally.
    /// </summary>
    public class SelectionChannelTests
    {
        private static List<SelectionChangedEventArgs> Watch(SelectionChannel channel)
        {
            var seen = new List<SelectionChangedEventArgs>();
            channel.Changed += (s, e) => seen.Add(e);
            return seen;
        }

        [Fact]
        public void Choosing_the_opening_cell_counts_once()
        {
            var channel = new SelectionChannel();
            var cell = new PageSelection("ducts", "D-01", 2, "Mark");
            var opened = SelectionSource.Opened;
            channel.Select(cell, opened);
            var seen = Watch(channel);
            Assert.False(channel.Select(cell, opened));
            Assert.True(channel.Select(cell, SelectionSource.Page));
            Assert.False(channel.Select(cell, SelectionSource.Pane));
            Assert.Equal(SelectionSource.Page, Assert.Single(seen).Source);
        }

        [Fact]
        public void A_page_holds_one_channel_with_nothing_selected()
        {
            var page = new WindowPage("rebarx.schedule", "Bar schedule");

            Assert.NotNull(page.Selection);
            Assert.Same(page.Selection, page.Selection);
            Assert.Null(page.Selection.Current);
            Assert.Null(page.Selection.Source);
        }

        [Fact]
        public void Each_change_names_its_sender_and_its_listeners_already_read_it_as_current()
        {
            var channel = new SelectionChannel();
            var current = new List<PageSelection>();
            channel.Changed += (s, e) => current.Add(channel.Current);
            List<SelectionChangedEventArgs> seen = Watch(channel);
            var page = new PageSelection("rebarx.zones", "PC|3");
            var excel = new PageSelection("rebarx.zones", "PC|4");
            var pane = new PageSelection("rebarx.zones", "PC|5");

            channel.Select(page, SelectionSource.Page);
            channel.Select(excel, SelectionSource.Excel);
            channel.Select(pane, SelectionSource.Pane);

            Assert.Equal(new[] { SelectionSource.Page, SelectionSource.Excel, SelectionSource.Pane }, seen.Select(e => e.Source));
            Assert.Equal(new[] { page, excel, pane }, current);
            Assert.Equal(SelectionSource.Pane, channel.Source);
        }

        [Fact]
        public void A_selection_sent_from_inside_Changed_reaches_every_listener_last()
        {
            var channel = new SelectionChannel();
            var row = new PageSelection("rebarx.zones", "PC|3");
            var cell = new PageSelection("rebarx.zones", "PC|3", column: "Length");
            // Excel answers the page's row with a cell, at once, from inside Changed (SH-4's SelectionChange).
            channel.Changed += (s, e) => { if (e.Source != SelectionSource.Excel) channel.Select(cell, SelectionSource.Excel); };
            List<SelectionChangedEventArgs> seen = Watch(channel);

            Assert.True(channel.Select(row, SelectionSource.Page));

            Assert.Equal(cell, channel.Current);
            Assert.Equal(new[] { row, cell }, seen.Select(e => e.Selection));
            Assert.Equal(SelectionSource.Excel, seen[1].Source);
        }

        [Fact]
        public void An_echo_back_to_the_raised_selection_still_reaches_the_listener_that_answered_in_between()
        {
            var channel = new SelectionChannel();
            var row = new PageSelection("rebarx.zones", "PC|3");
            var cell = new PageSelection("rebarx.zones", "PC|3", column: "Length");
            PageSelection excelShows = null;
            // Excel shows what the others send, and answers a row with its cell at once.
            channel.Changed += (s, e) =>
            {
                excelShows = e.Selection;
                if (e.Source != SelectionSource.Excel) { excelShows = cell; channel.Select(cell, SelectionSource.Excel); }
            };
            // The pane shows what it is sent, and sends it back.
            channel.Changed += (s, e) => { if (e.Source != SelectionSource.Pane) channel.Select(e.Selection, SelectionSource.Pane); };

            channel.Select(row, SelectionSource.Page);

            Assert.Equal(channel.Current, excelShows);
        }

        [Fact]
        public void A_repeat_of_the_current_selection_is_dropped_whoever_sends_it()
        {
            var channel = new SelectionChannel();
            List<SelectionChangedEventArgs> seen = Watch(channel);

            Assert.True(channel.Select(new PageSelection("rebarx.zones", "PC|3"), SelectionSource.Page));
            // Excel answers with the same row, as SH-4 maps its SelectionChange: the same value, a new object.
            Assert.False(channel.Select(new PageSelection("rebarx.zones", "PC|3"), SelectionSource.Excel));
            Assert.False(channel.Select(new PageSelection("rebarx.zones", "PC|3"), SelectionSource.Pane));

            Assert.Single(seen);
            Assert.Equal(SelectionSource.Page, seen[0].Source);
            Assert.Equal(new PageSelection("rebarx.zones", "PC|3"), seen[0].Selection);
            Assert.Equal(SelectionSource.Page, channel.Source);
        }

        [Fact]
        public void Another_row_or_column_or_table_is_not_a_repeat()
        {
            var channel = new SelectionChannel();
            List<SelectionChangedEventArgs> seen = Watch(channel);

            channel.Select(new PageSelection("rebarx.zones", "PC|3"), SelectionSource.Page);
            channel.Select(new PageSelection("rebarx.zones", "PC|3", column: "Length"), SelectionSource.Page);
            channel.Select(new PageSelection("rebarx.zones", "PC|4", column: "Length"), SelectionSource.Pane);
            channel.Select(new PageSelection("rebarx.piles", "PC|4", column: "Length"), SelectionSource.Excel);

            Assert.Equal(4, seen.Count);
            Assert.Equal(SelectionSource.Excel, channel.Source);
        }

        [Fact]
        public void Keys_are_compared_ordinally_so_the_caller_makes_them_canonical()
        {
            // The core stays BCL-only and knows no key comparer: SH-4 puts every key in its canonical form first.
            Assert.NotEqual(new PageSelection("rebarx.zones", "pc|3"), new PageSelection("rebarx.zones", "PC|3"));
            Assert.NotEqual(new PageSelection("Rebarx.zones", "PC|3"), new PageSelection("rebarx.zones", "PC|3"));
            Assert.NotEqual(
                new PageSelection("rebarx.zones", "PC|3", column: "length"),
                new PageSelection("rebarx.zones", "PC|3", column: "Length"));
        }

        [Fact]
        public void A_renumbered_zone_is_a_new_selection_once_re_pointed()
        {
            // SH-2's Rekeyed list re-points the selection after a renumbering: zone 3 becomes zone 2.
            var channel = new SelectionChannel();
            List<SelectionChangedEventArgs> seen = Watch(channel);
            var before = new PageSelection("rebarx.zones", "PC|3", column: "Length");
            channel.Select(before, SelectionSource.Page);

            PageSelection after = before.Rekeyed("PC|2");

            Assert.Equal("rebarx.zones", after.TableId);
            Assert.Equal("PC|2", after.Key);
            Assert.Equal("Length", after.Column);
            Assert.Null(after.SheetRow);
            Assert.NotEqual(before, after);
            Assert.True(channel.Select(after, SelectionSource.Excel));
            Assert.False(channel.Select(before.Rekeyed("PC|2"), SelectionSource.Page));
            Assert.Equal(2, seen.Count);
            Assert.Equal("PC|2", channel.Current.Key);
        }

        [Fact]
        public void A_blank_key_falls_back_to_the_sheet_row()
        {
            var blank = new PageSelection("rebarx.zones", "  ", sheetRow: 12);
            var none = new PageSelection("rebarx.zones", null, sheetRow: 12);

            Assert.Null(blank.Key);
            Assert.Equal(12, blank.SheetRow);
            Assert.Equal(blank, none);
            Assert.Equal(blank.GetHashCode(), none.GetHashCode());
            Assert.NotEqual(blank, new PageSelection("rebarx.zones", null, sheetRow: 13));

            var channel = new SelectionChannel();
            Assert.True(channel.Select(blank, SelectionSource.Excel));
            Assert.False(channel.Select(none, SelectionSource.Page));

            // A blank key needs its sheet row: it has nothing else to point at the row.
            Assert.Throws<ArgumentException>(() => new PageSelection("rebarx.zones", " "));
        }

        [Fact]
        public void A_repeated_key_is_told_apart_by_its_sheet_row()
        {
            var first = new PageSelection("rebarx.zones", "PC|3", sheetRow: 5);
            var second = new PageSelection("rebarx.zones", "PC|3", sheetRow: 9);

            Assert.NotEqual(first, second);
            Assert.NotEqual(first, new PageSelection("rebarx.zones", "PC|3"));
            Assert.Equal(first, new PageSelection("rebarx.zones", "PC|3", sheetRow: 5));
        }

        [Fact]
        public void Clearing_the_selection_is_a_change_once()
        {
            var channel = new SelectionChannel();
            List<SelectionChangedEventArgs> seen = Watch(channel);
            channel.Select(new PageSelection("rebarx.zones", "PC|3"), SelectionSource.Page);

            Assert.True(channel.Select(null, SelectionSource.Excel));
            Assert.False(channel.Select(null, SelectionSource.Page));

            Assert.Equal(2, seen.Count);
            Assert.Null(seen[1].Selection);
            Assert.Null(channel.Current);
        }

        [Fact]
        public void What_cannot_be_a_selection_is_refused()
        {
            Assert.Throws<ArgumentNullException>(() => new PageSelection(null, "PC|3"));
            Assert.Throws<ArgumentException>(() => new PageSelection(" ", "PC|3"));
            Assert.Throws<ArgumentException>(() => new PageSelection("rebarx.zones", "PC|3", column: " "));
            Assert.Throws<ArgumentOutOfRangeException>(() => new PageSelection("rebarx.zones", "PC|3", sheetRow: 0));
            Assert.Throws<ArgumentException>(() => new PageSelection("rebarx.zones", "PC|3").Rekeyed(" "));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new SelectionChannel().Select(new PageSelection("rebarx.zones", "PC|3"), (SelectionSource)7));
        }
    }
}

using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// The MENU_LAYOUT cell is authored by hand in a Google Sheet, so every value this parser can meet
    /// is a value a human typed. These pin what each one does — and, more importantly, the difference
    /// between a cell left EMPTY (no opinion) and a cell filled WRONG (a mistake worth reporting).
    /// </summary>
    public class MenuLayoutTests
    {
        // ── The six shapes: three structures × two sizes ──

        [Theory]
        [InlineData("Nested", MenuLayout.Nested)]
        [InlineData("NestedLarge", MenuLayout.NestedLarge)]
        [InlineData("Grouped", MenuLayout.Grouped)]
        [InlineData("GroupedLarge", MenuLayout.GroupedLarge)]
        [InlineData("Flat", MenuLayout.Flat)]
        [InlineData("FlatLarge", MenuLayout.FlatLarge)]
        public void Each_shape_resolves_from_its_own_name(string raw, MenuLayout expected)
        {
            Assert.Equal(expected, MenuLayoutParser.Parse(raw, out bool unknown));
            Assert.False(unknown);
        }

        /// <summary>
        /// A live sheet still holds "Tiles" from before the size became its own axis. A cell that worked
        /// yesterday must not become an unrecognised value today — the rollout rule for this column has
        /// always been reader first, cell second, and that runs in both directions.
        /// </summary>
        [Fact]
        public void The_old_Tiles_spelling_still_parses_as_GroupedLarge()
        {
            Assert.Equal(MenuLayout.GroupedLarge, MenuLayoutParser.Parse("Tiles", out bool unknown));
            Assert.False(unknown);
        }

        // ── The two axes are genuinely independent ──

        [Theory]
        [InlineData(MenuLayout.Nested, false, false, false, true)]
        [InlineData(MenuLayout.NestedLarge, false, false, true, false)]
        [InlineData(MenuLayout.Grouped, true, true, false, true)]
        [InlineData(MenuLayout.GroupedLarge, true, true, true, false)]
        [InlineData(MenuLayout.Flat, true, false, false, true)]
        [InlineData(MenuLayout.FlatLarge, true, false, true, false)]
        public void Structure_and_size_answer_separately(
            MenuLayout layout, bool flattened, bool headers, bool large, bool footer)
        {
            Assert.Equal(flattened, MenuLayoutParser.IsFlattened(layout));
            Assert.Equal(headers, MenuLayoutParser.ShowsGroupHeaders(layout));
            Assert.Equal(large, MenuLayoutParser.UsesLargeIcons(layout));

            // The footer follows SIZE, not structure: at 32px it renders as one more tile and reads as
            // another document rather than a status line.
            Assert.Equal(footer, MenuLayoutParser.ShowsFooter(layout));
        }

        [Theory]
        [InlineData(MenuLayout.NestedLarge, MenuLayout.Nested)]
        [InlineData(MenuLayout.GroupedLarge, MenuLayout.Grouped)]
        [InlineData(MenuLayout.FlatLarge, MenuLayout.Flat)]
        public void Dropping_the_size_keeps_the_structure(MenuLayout large, MenuLayout regular)
        {
            // When the platform refuses the size, the author's STRUCTURE survives. The first version
            // fell back to Grouped from everything, which answered a size problem by silently reshaping
            // the menu into something nobody asked for.
            Assert.Equal(regular, MenuLayoutParser.WithoutLargeIcons(large));
            Assert.Equal(large, MenuLayoutParser.WithLargeIcons(regular));
        }

        [Theory]
        [InlineData(MenuLayout.Nested)]
        [InlineData(MenuLayout.Grouped)]
        [InlineData(MenuLayout.Flat)]
        [InlineData(MenuLayout.NestedLarge)]
        [InlineData(MenuLayout.GroupedLarge)]
        [InlineData(MenuLayout.FlatLarge)]
        public void The_size_switches_only_ever_move_the_size(MenuLayout any)
        {
            // They are PROJECTIONS onto a size, not inverses of each other — an earlier version of this
            // test asserted a round trip and failed on correct code. What must hold is that applying
            // either one lands in the same place no matter what size you started from: a menu nested
            // inside a large parent and then refused by the platform must come out where the same menu
            // would have, had it never been enlarged.
            Assert.Equal(MenuLayoutParser.WithoutLargeIcons(any),
                         MenuLayoutParser.WithoutLargeIcons(MenuLayoutParser.WithLargeIcons(any)));
            Assert.Equal(MenuLayoutParser.WithLargeIcons(any),
                         MenuLayoutParser.WithLargeIcons(MenuLayoutParser.WithoutLargeIcons(any)));

            Assert.True(MenuLayoutParser.UsesLargeIcons(MenuLayoutParser.WithLargeIcons(any)));
            Assert.False(MenuLayoutParser.UsesLargeIcons(MenuLayoutParser.WithoutLargeIcons(any)));

            // Structure is preserved by both directions — the whole point of splitting the axes.
            Assert.Equal(MenuLayoutParser.IsFlattened(any),
                         MenuLayoutParser.IsFlattened(MenuLayoutParser.WithLargeIcons(any)));
            Assert.Equal(MenuLayoutParser.ShowsGroupHeaders(any),
                         MenuLayoutParser.ShowsGroupHeaders(MenuLayoutParser.WithoutLargeIcons(any)));
        }

        [Theory]
        [InlineData("tiles")]
        [InlineData("TILES")]
        [InlineData("  Tiles  ")]
        public void Case_and_padding_do_not_matter(string raw)
        {
            // A sheet is typed by people; "tiles" must not silently become the default.
            Assert.Equal(MenuLayout.Tiles, MenuLayoutParser.Parse(raw, out bool unknown));
            Assert.False(unknown);
        }

        // ── Blank is not a mistake ──

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void An_empty_cell_means_no_opinion_and_is_not_reported(string raw)
        {
            // Every existing row has this cell empty. Flagging it would fire a warning per row on every
            // menu build — the same distinction LicenseProfileMapper draws for a missing plan.
            Assert.Equal(MenuLayout.Nested, MenuLayoutParser.Parse(raw, out bool unknown));
            Assert.False(unknown);
        }

        [Fact]
        public void The_default_is_exactly_what_the_addin_did_before_this_column()
        {
            Assert.Equal(MenuLayout.Nested, MenuLayoutParser.Default);
            Assert.Equal(MenuLayout.Nested, MenuLayoutParser.Parse(null, out _));
        }

        // ── A filled-in mistake IS reported ──

        [Theory]
        [InlineData("Tile")]        // near miss
        [InlineData("Large")]       // the old ItemSize vocabulary
        [InlineData("DataTypes")]
        [InlineData("nested-flat")]
        public void An_unresolvable_cell_falls_back_AND_is_flagged(string raw)
        {
            Assert.Equal(MenuLayout.Nested, MenuLayoutParser.Parse(raw, out bool unknown));
            Assert.True(unknown, $"\"{raw}\" must be reported — silence sends the author hunting for a shape that never applied.");
        }

        [Theory]
        [InlineData("2")]
        [InlineData("0")]
        [InlineData("7")]
        public void A_numeric_cell_is_rejected_rather_than_cast(string raw)
        {
            // Enum.TryParse accepts numeric strings and returns TRUE for values outside the enum, so
            // "7" would otherwise become an undefined MenuLayout that no switch handles. Enum.IsDefined
            // is what stops it — the same pairing LicenseProfileMapper uses for the licence tier.
            Assert.Equal(MenuLayout.Nested, MenuLayoutParser.Parse(raw, out bool unknown));
            Assert.True(unknown);
        }

        // ── The shape predicates the renderer branches on ──

        [Fact]
        public void Only_Nested_keeps_the_sub_menus()
        {
            Assert.False(MenuLayoutParser.IsFlattened(MenuLayout.Nested));
            Assert.True(MenuLayoutParser.IsFlattened(MenuLayout.Grouped));
            Assert.True(MenuLayoutParser.IsFlattened(MenuLayout.Tiles));
            Assert.True(MenuLayoutParser.IsFlattened(MenuLayout.Flat));
        }

        [Fact]
        public void Flat_is_the_one_flattened_shape_that_drops_the_group_headers()
        {
            Assert.True(MenuLayoutParser.ShowsGroupHeaders(MenuLayout.Grouped));
            Assert.True(MenuLayoutParser.ShowsGroupHeaders(MenuLayout.Tiles));
            Assert.False(MenuLayoutParser.ShowsGroupHeaders(MenuLayout.Flat));
        }

        [Fact]
        public void Only_Tiles_uses_large_icons()
        {
            Assert.True(MenuLayoutParser.UsesLargeIcons(MenuLayout.Tiles));
            Assert.False(MenuLayoutParser.UsesLargeIcons(MenuLayout.Grouped));
            Assert.False(MenuLayoutParser.UsesLargeIcons(MenuLayout.Nested));
            Assert.False(MenuLayoutParser.UsesLargeIcons(MenuLayout.Flat));
        }

        [Fact]
        public void Only_Tiles_drops_the_count_footer()
        {
            // As a large tile the footer would read as one more document rather than a status line.
            Assert.False(MenuLayoutParser.ShowsFooter(MenuLayout.Tiles));
            Assert.True(MenuLayoutParser.ShowsFooter(MenuLayout.Nested));
            Assert.True(MenuLayoutParser.ShowsFooter(MenuLayout.Grouped));
            Assert.True(MenuLayoutParser.ShowsFooter(MenuLayout.Flat));
        }

        [Fact]
        public void Grouped_and_Tiles_differ_only_in_icon_size_and_footer()
        {
            // The claim the shared renderer rests on. If a third axis ever separates them, this fails
            // and the renderer needs splitting rather than a quiet extra flag.
            Assert.Equal(MenuLayoutParser.IsFlattened(MenuLayout.Grouped),
                         MenuLayoutParser.IsFlattened(MenuLayout.Tiles));
            Assert.Equal(MenuLayoutParser.ShowsGroupHeaders(MenuLayout.Grouped),
                         MenuLayoutParser.ShowsGroupHeaders(MenuLayout.Tiles));

            Assert.NotEqual(MenuLayoutParser.UsesLargeIcons(MenuLayout.Grouped),
                            MenuLayoutParser.UsesLargeIcons(MenuLayout.Tiles));
            Assert.NotEqual(MenuLayoutParser.ShowsFooter(MenuLayout.Grouped),
                            MenuLayoutParser.ShowsFooter(MenuLayout.Tiles));
        }

        // ── The message a misconfigured author is shown ──

        [Fact]
        public void The_warning_lists_every_valid_spelling()
        {
            // Sourced from the enum itself, so the list the author is shown can never drift from the
            // list the parser honours — the rule ActionRouter.KnownActions already follows.
            foreach (MenuLayout v in System.Enum.GetValues(typeof(MenuLayout)))
                Assert.Contains(v.ToString(), MenuLayoutParser.ValidValues);
        }

        [Fact]
        public void Every_shape_round_trips_through_its_own_name()
        {
            // Fails the day a shape is added to the enum whose name the parser cannot read back.
            foreach (MenuLayout v in System.Enum.GetValues(typeof(MenuLayout)))
            {
                Assert.Equal(v, MenuLayoutParser.Parse(v.ToString(), out bool unknown));
                Assert.False(unknown, $"{v} does not round-trip.");
            }
        }
    }
}

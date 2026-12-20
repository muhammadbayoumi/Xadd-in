using System;
using System.Collections.Generic;
using System.Linq;
using mbi.window.core;
using Xunit;

namespace Window.Core.Tests
{
    /// <summary>
    /// The window's own buttons as data: the list the owner accepted on 2026-12-12 (#267, issuecomment-7645586986), with
    /// the row added the same day for a product's own in the account menu (issuecomment-7651630187) and the owner's
    /// answer of 2026-12-14 giving each of the 32 buttons named by the nine multi-button rows a place of its own
    /// (issuecomment-7689255565). Step 2 of the plan #306 asks that the buttons are data in the core, each in its part
    /// and with its scope, and that a test holds each part's count to the table. The glyphs are the study's
    /// (muhammadbayoumi/oxygen#7, drafts/mbi-window/parts/buttons.md). The ids are the core's own, since no record holds
    /// them: this is where they are pinned.
    /// </summary>
    public class WindowButtonsTests
    {
        // #267's table, a line per row in the table's order: the row, its scope and its state as the table gives them,
        // then what the row holds in the core: one or more "id glyph" pairs ("-" where a button has no glyph), "own -"
        // where the row holds a product's own, or "- -" where the row holds no place.
        private static readonly string[] Table =
        {
            "A1.1 Fixed Inactive a1.menu menu",
            "A1.2 Fixed Active a1.sidebar-toggle panel-left",
            "A1.3 Fixed Active a1.back chevron-left",
            "A1.4 Fixed Active a1.forward chevron-right",
            "A1.5 PerProduct Inactive a1.mode-switch -",
            "A2.1 Fixed Active a2.title chevron-down",
            "A2.2 PerProduct Active a2.main -",
            "A2.3 PerProduct Inactive a2.share upload",
            "A2.4 Fixed Active a2.activity-toggle list",
            "A2.5 PerProduct Active a2.more ellipsis",
            "A3.1 Fixed Active - -",
            "B1a.1 PerProduct Inactive b1a.new plus",
            "B1a.2 PerProduct Inactive b1a.search search",
            "B1a.3 PerProduct Inactive b1a.projects archive",
            "B1a.4 PerProduct Inactive b1a.artifacts layers-2",
            "B1a.5 PerProduct Inactive b1a.plugins unplug",
            "B1a.6 Fixed Active b1a.more ellipsis",
            "B1b.1 Fixed Active - -",
            "B1b.2 PerProduct Active - -",
            "B1b.3 PerProduct Active - -",
            "B2.1 Fixed Active b2.account chevron-down",
            "D1.1 Fixed Active - -",
            "D1.2 PerProduct Inactive - -",
            "D1.3 Fixed Active d1.open-tab plus",
            "D1.4 Fixed Active d1.move maximize-2",
            "D1.5 Fixed Active d1.side-pane-toggle panel-right",
            "D2.1 PerProduct Active d2.title chevron-down",
            "D2.2 PerProduct Active own -",
            "D5.1 PerProduct Active - -",
            "D5.2 Fixed Active - -",
            "D5.3 PerProduct Active - -",
            "E1.1 PerProduct Active e1.retry rotate-cw",
            "E2.1 Fixed Active - -",
            "E2.2 PerProduct Active own -",
            "F1.1 Fixed Active f1.close x",
            "F2.1 Fixed Active f2.search search",
            "F2.2 PerProduct Inactive f2.account user f2.billing credit-card f2.usage gauge",
            "F2.3 Fixed Active f2.appearance palette",
            "F2.4 Fixed Active f2.accessibility accessibility f2.language globe",
            "F2.5 PerProduct Inactive f2.your-claude concierge-bell f2.capabilities briefcase f2.notifications bell f2.privacy shield f2.wellbeing heart",
            "F2.6 PerProduct Active own -",
            "F2.7 PerProduct Inactive f2.plugins unplug f2.code code-xml",
            "F2.8 Fixed Active f2.window app-window",
            "F2.9 Fixed Active f2.about info",
            "F3.1 Fixed Active - -",
            "F3.2 Fixed Active - -",
            "F3.3 Fixed Active - -",
            "F3.4 Fixed Inactive - -",
            "F3.5 Fixed Inactive - -",
            "F3.6 Fixed Active - -",
            "F3.7 Fixed Active - -",
            "F3.8 Fixed Active - -",
            "G1.1 PerProduct Active - -",
            "G1.2 PerProduct Active own -",
            "G1.3 PerProduct Inactive g1.share upload g1.export arrow-down-to-line g1.open-in-web external-link",
            "G1.4 PerProduct Inactive g1.pin pin g1.install-as-app laptop g1.rename pencil g1.duplicate copy",
            "G1.5 PerProduct Inactive g1.add-to-project archive g1.refresh rotate-cw g1.details info g1.give-feedback megaphone",
            "G1.6 PerProduct Inactive g1.delete trash-2",
            "G2.1 Fixed Active g2.cancel -",
            "G2.2 PerProduct Active g2.action -",
            "G4.1 PerProduct Active - -",
            "G4.2 Fixed Active g4.settings settings",
            "G4.3 PerProduct Inactive g4.usage gauge",
            "G4.4 Fixed Active g4.language globe",
            "G4.5 Fixed Inactive g4.help circle-help",
            "G4.6 PerProduct Inactive g4.feedback message-circle",
            "G4.7 PerProduct Inactive g4.upgrade circle-arrow-up",
            "G4.8 PerProduct Inactive g4.get-apps monitor-smartphone",
            "G4.9 PerProduct Active own -",
            "G4.10 PerProduct Inactive g4.log-out log-out",
            "G5.1 PerProduct Active own -",
            "G5.2 PerProduct Inactive g5.changes diff",
            "G5.3 PerProduct Inactive g5.browser globe",
            "G5.4 PerProduct Inactive g5.files folder",
            "G5.5 PerProduct Inactive g5.terminal terminal",
            "G5.6 PerProduct Inactive g5.side-chat messages-square",
            "G5.7 PerProduct Inactive g5.artifacts layers-2",
            "G6.1 Fixed Active g6.left panel-left g6.right panel-right g6.top panel-top g6.bottom panel-bottom",
            "G6.2 Fixed Active g6.expand maximize-2",
            "G6.3 Fixed Inactive g6.new-window app-window",
            "G7.1 Fixed Inactive g7.file - g7.edit - g7.view - g7.go - g7.help -",
        };

        private static string[] Cells(int row)
        {
            return Table[row].Split(' ');
        }

        private static (string Id, string Glyph)[] ButtonsIn(int row)
        {
            string[] cells = Cells(row);
            if (cells[3] == "-" || cells[3] == "own")
                return Array.Empty<(string, string)>();
            Assert.True((cells.Length - 3) % 2 == 0, "Row " + cells[0] + " needs an id and a glyph for each button.");
            var buttons = new (string, string)[(cells.Length - 3) / 2];
            for (int i = 0; i < buttons.Length; i++)
            {
                string glyph = cells[3 + i * 2 + 1];
                buttons[i] = (cells[3 + i * 2], glyph == "-" ? null : glyph);
            }
            return buttons;
        }

        [Fact]
        public void The_table_here_is_the_owner_s_81_rows()
        {
            // The list grew from 79 to 80 on 2026-12-12 (#267, issuecomment-7651630187), and to 81 on 2026-12-16 with
            // A2.5, ⋯ More (#526, issuecomment-7750097586): 38 fixed and 43 per product. W-S6 part 4 decided D1.4, G6.1
            // and G6.2 (#900): 49 active and 32 inactive.
            Assert.Equal(81, Table.Length);
            Assert.Equal(38, Table.Count(line => line.Split(' ')[1] == "Fixed"));
            Assert.Equal(43, Table.Count(line => line.Split(' ')[1] == "PerProduct"));
            Assert.Equal(49, Table.Count(line => line.Split(' ')[2] == "Active"));
            Assert.Equal(32, Table.Count(line => line.Split(' ')[2] == "Inactive"));
        }

        [Fact]
        public void The_list_holds_the_table_s_rows_in_the_table_s_order()
        {
            Assert.Equal(Table.Length, WindowButtons.Rows.Count);
            for (int i = 0; i < Table.Length; i++)
            {
                string code = Cells(i)[0];

                Assert.True(code == WindowButtons.Rows[i].Code, "Row " + i + ": the table has " + code + ".");
            }
        }

        [Fact]
        public void Each_row_is_in_the_part_its_code_names()
        {
            foreach (ButtonRow row in WindowButtons.Rows)
            {
                Assert.True(row.Code.StartsWith(row.Part + ".", StringComparison.Ordinal),
                    "The row " + row.Code + " is put in the part " + row.Part + ".");
                Assert.True(row.Code.Length > row.Part.Length + 1, "The row " + row.Code + " has no number.");
            }
        }

        [Theory]
        [InlineData("A1", 5)]
        [InlineData("A2", 5)]
        [InlineData("A3", 1)]
        [InlineData("B1a", 6)]
        [InlineData("B1b", 3)]
        [InlineData("B2", 1)]
        [InlineData("D1", 5)]
        [InlineData("D2", 2)]
        [InlineData("D5", 3)]
        [InlineData("E1", 1)]
        [InlineData("E2", 2)]
        [InlineData("F1", 1)]
        [InlineData("F2", 9)]
        [InlineData("F3", 8)]
        [InlineData("G1", 6)]
        [InlineData("G2", 2)]
        [InlineData("G4", 10)]
        [InlineData("G5", 7)]
        [InlineData("G6", 3)]
        [InlineData("G7", 1)]
        public void Each_part_s_count_is_the_table_s(string part, int rows)
        {
            Assert.Equal(rows, Table.Count(line => line.StartsWith(part + ".", StringComparison.Ordinal)));
            Assert.Equal(rows, WindowButtons.Rows.Count(row => row.Part == part));
        }

        [Fact]
        public void The_twenty_parts_are_the_table_s_in_its_order_and_hold_every_row()
        {
            Assert.Equal(new[] { "A1", "A2", "A3", "B1a", "B1b", "B2", "D1", "D2", "D5", "E1", "E2",
                                 "F1", "F2", "F3", "G1", "G2", "G4", "G5", "G6", "G7" }, WindowButtons.PartCodes);
            Assert.Equal(81, WindowButtons.PartCodes.Sum(part => WindowButtons.Rows.Count(row => row.Part == part)));
        }

        [Fact]
        public void Each_row_has_the_scope_the_table_gives_it()
        {
            for (int i = 0; i < Table.Length; i++)
            {
                ButtonScope scope = Cells(i)[1] == "Fixed" ? ButtonScope.Fixed : ButtonScope.PerProduct;
                ButtonRow row = WindowButtons.Rows[i];

                Assert.True(scope == row.Scope,
                    "The row " + row.Code + " is " + row.Scope + " in the core, where the table says " + Cells(i)[1] + ".");
            }
        }

        [Fact]
        public void The_list_counts_what_the_owner_accepted()
        {
            Assert.Equal(38, WindowButtons.Rows.Count(row => row.Scope == ButtonScope.Fixed));
            Assert.Equal(43, WindowButtons.Rows.Count(row => row.Scope == ButtonScope.PerProduct));
        }

        [Fact]
        public void A_row_s_state_says_whether_its_use_is_decided_as_the_table_does()
        {
            for (int i = 0; i < Table.Length; i++)
            {
                bool decided = Cells(i)[2] == "Active";
                ButtonRow row = WindowButtons.Rows[i];

                Assert.True(decided == row.Decided,
                    "The row " + row.Code + " is " + (row.Decided ? "decided" : "not decided") + " in the core, where the table says " + Cells(i)[2] + ".");
            }
        }

        [Fact]
        public void The_owner_s_32_buttons_whose_use_is_not_decided_are_the_table_s()
        {
            Assert.Equal(32, WindowButtons.Rows.Count(row => !row.Decided));
            Assert.Equal(49, WindowButtons.Rows.Count(row => row.Decided));
        }

        [Fact]
        public void Each_named_button_is_known_by_the_id_and_the_glyph_pinned_here()
        {
            for (int i = 0; i < Table.Length; i++)
            {
                ButtonRow row = WindowButtons.Rows[i];
                (string Id, string Glyph)[] expected = ButtonsIn(i);

                if (expected.Length == 0)
                    continue;
                Assert.False(row.Own);
                Assert.True(expected.Length == row.Buttons.Count,
                    "The row " + row.Code + " names " + row.Buttons.Count + " buttons in the core, where this test pins " + expected.Length + ".");
                for (int j = 0; j < expected.Length; j++)
                {
                    NamedButton button = row.Buttons[j];

                    Assert.True(expected[j].Id == button.Id,
                        "The row " + row.Code + " button " + j + " is '" + button.Id + "' in the core, where this test pins '" + expected[j].Id + "'.");
                    Assert.True(expected[j].Glyph == button.Glyph,
                        "The button '" + expected[j].Id + "' has the glyph '" + button.Glyph + "' in the core, where this test pins '" + (expected[j].Glyph ?? "-") + "'.");
                }
                if (expected.Length == 1)
                {
                    Assert.Equal(expected[0].Id, row.Id);
                    Assert.Equal(expected[0].Glyph, row.Glyph);
                }
                else
                {
                    Assert.Null(row.Id);
                    Assert.Null(row.Glyph);
                }
            }
        }

        [Fact]
        public void Six_rows_hold_a_product_s_own_where_the_owner_put_them()
        {
            var own = WindowButtons.Rows.Where(row => row.Own).Select(row => row.Code).ToList();

            Assert.Equal(new[] { "D2.2", "E2.2", "F2.6", "G1.2", "G4.9", "G5.1" }, own);
            foreach (ButtonRow row in WindowButtons.Rows.Where(row => row.Own))
            {
                Assert.Equal(ButtonScope.PerProduct, row.Scope);
                Assert.Null(row.Id);
                Assert.Null(row.Glyph);
                Assert.Empty(row.Buttons);
            }
        }

        [Fact]
        public void The_twenty_rows_with_no_place_hold_no_buttons_and_no_glyph()
        {
            // Lines (G1.1, G4.1), text for now (E2.1), page content (B1b.1-3, D1.1, D1.2, D5.1-3), settings controls
            // (F3.1-8) and Windows' own window controls (A3.1): none holds a ButtonSlot of its own.
            var expected = Table.Where(line => line.Split(' ')[3] == "-").Select(line => line.Split(' ')[0]).ToList();

            Assert.Equal(20, expected.Count);
            var noPlace = WindowButtons.Rows.Where(row => row.Buttons.Count == 0 && !row.Own).ToList();

            Assert.Equal(expected, noPlace.Select(row => row.Code).ToList());
            Assert.All(noPlace, row =>
            {
                Assert.Null(row.Id);
                Assert.Null(row.Glyph);
            });
        }

        [Fact]
        public void The_window_s_78_buttons_have_an_id_each_and_no_two_share_one()
        {
            var buttons = WindowButtons.Rows.SelectMany(row => row.Buttons, (row, button) => (row, button)).ToList();

            Assert.Equal(78, buttons.Count);
            Assert.Equal(33, buttons.Count(pair => pair.row.Scope == ButtonScope.Fixed));
            Assert.Equal(45, buttons.Count(pair => pair.row.Scope == ButtonScope.PerProduct));
            Assert.Equal(30, buttons.Count(pair => pair.row.Decided));
            Assert.Equal(48, buttons.Count(pair => !pair.row.Decided));
            Assert.Equal(buttons.Count, buttons.Select(pair => pair.button.Id).Distinct().Count());
            Assert.Equal(WindowButtons.Rows.Count, WindowButtons.Rows.Select(row => row.Code).Distinct().Count());
        }

        [Fact]
        public void The_ids_are_the_part_in_small_letters_then_the_button_s_name()
        {
            // As part 1 wrote "a1.back" (NavigationButtons.BackId), and as part 2's tests name any button.
            foreach (ButtonRow row in WindowButtons.Rows)
                foreach (NamedButton button in row.Buttons)
                    Assert.True(button.Id.StartsWith(row.Part.ToLowerInvariant() + ".", StringComparison.Ordinal),
                        "The button '" + button.Id + "' is not named after its part " + row.Part + ".");
        }

        [Fact]
        public void The_rows_and_their_buttons_cannot_be_changed_from_outside()
        {
            Assert.Throws<NotSupportedException>(() => ((IList<ButtonRow>)WindowButtons.Rows)[0] = null);
            Assert.Throws<NotSupportedException>(() => ((IList<string>)WindowButtons.PartCodes)[0] = "X1");
            Assert.Throws<NotSupportedException>(() => ((IList<NamedButton>)WindowButtons.Rows[0].Buttons)[0] = null);
            Assert.Throws<NotSupportedException>(() => ((IList<NamedButton>)WindowButtons.Rows.Single(row => row.Code == "F2.2").Buttons)[0] = null);
        }

        [Fact]
        public void Back_and_forward_are_the_rows_3_and_4_of_A1()
        {
            ButtonRow back = WindowButtons.Rows[2];
            ButtonRow forward = WindowButtons.Rows[3];

            Assert.Equal("A1.3", back.Code);
            Assert.Equal(NavigationButtons.BackId, back.Id);
            Assert.Equal("chevron-left", back.Glyph);
            Assert.Equal(ButtonScope.Fixed, back.Scope);
            Assert.True(back.Decided);

            Assert.Equal("A1.4", forward.Code);
            Assert.Equal(NavigationButtons.ForwardId, forward.Id);
            Assert.Equal("chevron-right", forward.Glyph);
            Assert.Equal(ButtonScope.Fixed, forward.Scope);
            Assert.True(forward.Decided);
        }
    }
}

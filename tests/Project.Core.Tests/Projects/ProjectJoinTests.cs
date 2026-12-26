using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.projects;
using Xunit;

namespace Platform.Tests.ProjectList
{
    /// <summary>
    /// The join, one line of the design's tables after another (#1956, section 4.1). A project is written as text: its types with a diameter
    /// and a pitch, their zones with a length, its piles with a level, and one row of settings.
    /// </summary>
    public class ProjectJoinTests
    {
        private const string Types = "P1 600 150; P2 700 200; P3 800 250", Zones = "P1 1 10; P1 2 20; P2 1 30; P2 2 40; P3 1 50", Piles = "K1 P1 -1; K2 P1 -2; K3 P2 -3", Settings = "75 ACI";

        private static IReadOnlyList<TableContent> Project(string types = Types, string zones = Zones, string piles = Piles, string settings = Settings) => new[]
        {
            Table("types", types, "Type", "Diameter", "Pitch"), Table("zones", zones, "Type", "No.", "Length"), Table("piles", piles, "Mark", "Type", "Level"), Table("settings", settings, "Cover", "Code"),
        };

        // A word is a cell: a number where it is one, and blank where it is _.
        internal static TableContent Table(string id, string rows, params string[] headers) => new TableContent(id, "PileX_" + id, 4, headers,
            rows.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(r => r.Trim().Split(' ').Select(w => w == "_" ? CellValue.Empty
                : double.TryParse(w, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double number) ? CellValue.FromNumber(number) : CellValue.FromText(w)).ToArray()));

        // The renames as "table old new", and as "table old -" a row that went here though its name is there again.
        private static Joined Join(IReadOnlyList<TableContent> here, IReadOnlyList<TableContent> there, string renames = "", IReadOnlyList<TableContent> before = null) => Joins.Of(before ?? Project(), here, there, id =>
        {
            List<string[]> known = renames.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(r => r.Trim().Split(' ')).Where(r => r[0] == id).Select(r => r.Skip(1).Select(n => n.Replace('/', '\u001F')).ToArray()).ToList();
            Dictionary<string, string> names = known.Where(r => r[1] != "-").ToDictionary(r => r[0], r => r[1]);
            foreach (string same in Names(before ?? Project(), id).Intersect(Names(here, id)).Where(n => known.All(r => r[0] != n && r[1] != n))) names.Add(same, same);
            return names;
        });

        private static List<string> Names(IReadOnlyList<TableContent> tables, string id) => tables.Single(t => t.TableId == id).Rows.Where(r => !r[0].IsBlank).Select(r => id == "zones" ? r[0] + "\u001F" + r[1] : r[0].ToString())
            .GroupBy(n => n).Where(g => g.Count() == 1 && id != "settings").Select(g => g.Key).ToList();

        private static string Rows(Joined joined, string id) => string.Join("; ", joined.Tables.Single(t => t.TableId == id).Rows.Select(r => string.Join(" ", r.Select(c => c.IsBlank ? "_" : c.ToString()))));

        private static string Notes(Joined joined) => Joins.Text(joined.Notes).TrimEnd('\n');

        private static string Arrived(Joined joined) => string.Join("; ", joined.Arrivals.Select(a => a.TableId + " +" + a.Added + " -" + a.Deleted + " ~" + a.Changed));

        [Fact]
        public void What_one_side_changed_is_taken_and_only_the_other_programs_is_counted()
        {
            Joined joined = Join(Project(types: "P1 600 160; P2 700 200; P3 800 250; P4 900 100", piles: "K1 P1 -1; K3 P2 -3"),
                                 Project(types: "P1 600 150; P2 750 200; P3 800 250", zones: Zones + "; P2 3 45", piles: Piles + "; K4 P3 -4", settings: "80 ACI"));

            Assert.Equal("P1 600 160; P2 750 200; P3 800 250; P4 900 100", Rows(joined, "types"));
            Assert.Equal(Zones + "; P2 3 45", Rows(joined, "zones"));
            Assert.Equal("K1 P1 -1; K3 P2 -3; K4 P3 -4", Rows(joined, "piles"));
            Assert.Equal("80 ACI", Rows(joined, "settings"));
            Assert.Equal("types +0 -0 ~1; zones +1 -0 ~0; piles +1 -0 ~0; settings +0 -0 ~1", Arrived(joined));
            Assert.Equal("", Notes(joined));
        }

        [Fact]
        public void A_side_that_changed_nothing_gives_the_other_side_as_it_is()
        {
            IReadOnlyList<TableContent> changed = Project(types: "P3 800 250; P1 610 _; P9 1 2", zones: "P9 1 5; P1 2 20", piles: "");
            Joined here = Join(changed, Project()), there = Join(Project(), changed), none = Join(Project(), Project());
            Assert.All(changed.Zip(here.Tables, (a, b) => a.HoldsWhat(b)), Assert.True);
            Assert.All(changed.Zip(there.Tables, (a, b) => a.HoldsWhat(b)), Assert.True);
            Assert.Equal(("", "", "types +1 -1 ~2; zones +1 -4 ~0; piles +0 -3 ~0"), (Notes(here), Arrived(here), Arrived(there)));
            Assert.Equal(("", ""), (Notes(none), Arrived(none)));
        }

        [Fact]
        public void A_cell_both_changed_has_the_other_programs_value_and_both_are_told()
        {
            Joined joined = Join(Project(types: "P1 610 150; P2 700 210; P3 800 250", settings: "60 EC2"), Project(types: "P1 620 150; P2 700 210; P3 800 250", settings: "80 ACI"));
            Assert.Equal("P1 620 150; P2 700 210; P3 800 250", Rows(joined, "types"));
            Assert.Equal("80 EC2", Rows(joined, "settings"));
            Assert.Equal("CellsTaken types P1 [types P1 Diameter ht 610|620]\nCellsTaken settings  [settings 0 Cover ht 60|80]", Notes(joined));
        }

        [Fact]
        public void A_new_row_of_one_name_on_both_sides_is_one_row()
        {
            Joined joined = Join(Project(types: Types + "; P4 900 _"), Project(types: Types + "; P4 950 300"));
            Assert.Equal((Types + "; P4 950 300", "CellsTaken types P4 [types P4 Diameter ht 900|950]"), (Rows(joined, "types"), Notes(joined)));
        }

        [Fact]
        public void A_row_gone_on_one_side_goes_unless_the_other_changed_it()
        {
            Joined joined = Join(Project(piles: "K1 P1 -1; K2 P1 -9"), Project(piles: "K2 P1 -2; K3 P2 -8"));
            Assert.Equal("K3 P2 -8", string.Join("", Rows(joined, "piles").Split(';').Select(r => r.Trim()).Where(r => r.StartsWith("K3"))));
            Assert.Equal("K2 P1 -9; K3 P2 -8", Rows(joined, "piles"));
            Assert.Equal("KeptGoneHere piles K3 [piles K3 Level t |-8]", Notes(joined));

            joined = Join(Project(piles: "K1 P1 -7; K2 P1 -2; K3 P2 -3"), Project(piles: "K2 P1 -2; K9 P2 -3"));
            Assert.Equal(("K1 P1 -7; K2 P1 -2; K9 P2 -3", "KeptGoneThere piles K1 {K9} [piles K1 Level h -7|]"), (Rows(joined, "piles"), Notes(joined)));
        }

        // Excel may have given the type's name to another row, so the user is asked to look.
        [Theory]
        [InlineData("P1 600 160; P2 700 200; P3 800 250", Zones, Piles, "[types P1 Pitch h 160|150]")]
        [InlineData(Types, "P1 1 10; P1 2 25; P2 1 30; P2 2 40; P3 1 50", Piles, "[zones P1/2 Length h 25|20]")]
        [InlineData(Types, Zones, "K1 P1 -1; K2 P1 -2; K3 P1 -3", "[piles K3 Type h P1|P2]")]
        [InlineData(Types, Zones, Piles + "; K4 P1 -4", "[piles K4 Mark h K4|] [piles K4 Type h P1|] [piles K4 Level h -4|]")]
        public void A_type_changed_on_both_sides_in_different_cells_has_both_and_is_told(string types, string zones, string piles, string mine)
        {
            Joined joined = Join(Project(types, zones, piles), Project(types: "P1 990 150; P2 700 200; P3 800 250"));
            Assert.Equal("ChangedTwice types P1 " + mine + " [types P1 Diameter t 600|990]", Notes(joined));
            Assert.Equal(zones, Rows(joined, "zones"));
            Assert.Equal(piles, Rows(joined, "piles"));
            Assert.StartsWith("P1 990", Rows(joined, "types"));
        }

        [Fact]
        public void A_rename_here_takes_the_other_programs_changes_with_it()
        {
            string zones = Zones.Replace("P1", "P9"), piles = Piles.Replace("P1", "P9");
            Joined joined = Join(Project("P9 600 150; P2 700 200; P3 800 250", zones, piles), Project(types: "P1 610 150; P2 700 200; P3 800 250", zones: Zones.Replace("P1 2 20", "P1 2 25"), piles: Piles + "; K4 P1 -4"), "types P1 P9");
            Assert.Equal("P9 610 150; P2 700 200; P3 800 250", Rows(joined, "types"));
            Assert.Equal(zones.Replace("P9 2 20", "P9 2 25"), Rows(joined, "zones"));
            Assert.Equal(piles + "; K4 P9 -4", Rows(joined, "piles"));
            Assert.Equal(("", "types +0 -0 ~1; zones +0 -0 ~1; piles +1 -0 ~0"), (Notes(joined), Arrived(joined)));
        }

        // The window renames the type alone, and its zones and piles keep the old name until the user types the new one there.
        [Fact]
        public void Zones_and_piles_that_still_have_the_old_name_mean_the_same_type()
        {
            Joined joined = Join(Project(types: "P9 600 150; P2 700 200; P3 800 250"), Project(zones: Zones.Replace("P1 2 20", "P1 2 25"), piles: "K1 P1 -1; K2 P3 -2; K3 P2 -3; K4 P1 -4"), "types P1 P9");
            Assert.Equal((Zones.Replace("P1 2 20", "P1 2 25"), "K1 P1 -1; K2 P3 -2; K3 P2 -3; K4 P9 -4", ""), (Rows(joined, "zones"), Rows(joined, "piles"), Notes(joined)));
        }

        // Then zones are typed under the new name as well: those under the old one are no longer the type's.
        [Fact]
        public void Zones_left_under_the_old_name_stand_apart_from_new_ones_under_the_new_name()
        {
            const string zones = Zones + "; P9 1 99";
            Joined joined = Join(Project(types: "P9 600 150; P2 700 200; P3 800 250", zones: zones), Project(zones: Zones.Replace("P2 1 30", "P2 1 33")), "types P1 P9");
            Assert.Equal((zones.Replace("P2 1 30", "P2 1 33"), ""), (Rows(joined, "zones"), Notes(joined)));
        }

        [Fact]
        public void Names_swapped_or_passed_on_here_keep_their_rows()
        {
            string Swap(string text) => text.Replace("P1", "PX").Replace("P2", "P1").Replace("PX", "P2");
            Joined joined = Join(Project(Swap(Types), Swap(Zones), Swap(Piles)), Project(types: "P1 610 150; P2 700 200; P3 800 250", piles: Piles + "; K4 P2 -4"), "types P1 P2; types P2 P1; zones P1/1 P2/1; zones P1/2 P2/2; zones P2/1 P1/1; zones P2/2 P1/2");
            Assert.Equal(("P2 610 150; P1 700 200; P3 800 250", Swap(Piles) + "; K4 P1 -4", ""), (Rows(joined, "types"), Rows(joined, "piles"), Notes(joined)));

            string Chain(string text) => text.Replace("P3", "P4").Replace("P2", "P3").Replace("P1", "P2");
            joined = Join(Project(Chain(Types), Chain(Zones), Chain(Piles)), Project(types: "P1 610 150; P2 700 220; P3 800 250"), "types P1 P2; types P2 P3; types P3 P4; zones P1/1 P2/1; zones P1/2 P2/2; zones P2/1 P3/1; zones P2/2 P3/2; zones P3/1 P4/1");
            Assert.Equal(("P2 610 150; P3 700 220; P4 800 250", Chain(Zones), Chain(Piles), ""), (Rows(joined, "types"), Rows(joined, "zones"), Rows(joined, "piles"), Notes(joined)));
        }

        [Fact]
        public void Renames_here_are_taken_back_where_the_names_changed_there_too()
        {
            IReadOnlyList<TableContent> here = Project("P9 600 160; P2 700 200; P8 800 250", Zones.Replace("P1", "P9").Replace("P3", "P8"), Piles.Replace("P1", "P9"));

            // It has a P9 of its own. All of the table's renames go, not only that one.
            Joined joined = Join(here, Project(types: Types + "; P9 900 300", piles: Piles + "; K4 P9 -4"), "types P1 P9; types P3 P8");
            Assert.Equal(("P1 600 160; P2 700 200; P3 800 250; P9 900 300", Zones, Piles + "; K4 P9 -4"), (Rows(joined, "types"), Rows(joined, "zones"), Rows(joined, "piles")));
            Assert.Equal("NamesTakenBack types {P9,P8} [types P9 Type h P9|P1] [types P8 Type h P8|P3]", Notes(joined));

            // Also while nothing there names it yet.
            joined = Join(here, Project(types: Types + "; P9 900 300"), "types P1 P9; types P3 P8");
            Assert.Equal(("P1 600 160; P2 700 200; P3 800 250; P9 900 300", Zones, Piles), (Rows(joined, "types"), Rows(joined, "zones"), Rows(joined, "piles")));
            Assert.Equal("NamesTakenBack types {P9,P8} [types P9 Type h P9|P1] [types P8 Type h P8|P3]", Notes(joined));

            // P1 is gone there, under another name or not: the row was renamed here, so it stays.
            joined = Join(here, Project("P7 600 150; P2 700 200; P3 800 250", Zones.Replace("P1", "P7"), Piles.Replace("P1", "P7")), "types P1 P9; types P3 P8");
            Assert.Equal("P7 600 150; P1 600 160; P2 700 200; P3 800 250", Rows(joined, "types"));
            Assert.Equal("P7 1 10; P7 2 20; P1 1 10; P1 2 20; P2 1 30; P2 2 40; P3 1 50", Rows(joined, "zones"));
            Assert.Equal(Piles.Replace("P1", "P7"), Rows(joined, "piles"));
            Assert.Contains("KeptGoneThere types P1 {P7} [types P9 Type h P9|] [types P9 Pitch h 160|]", Notes(joined));

            // The name is used there by zones, though no type has it.
            joined = Join(here, Project(zones: Zones + "; P9 1 99"), "types P1 P9; types P3 P8");
            Assert.StartsWith("NamesTakenBack types", Notes(joined));
            Assert.Equal(Zones + "; P9 1 99", Rows(joined, "zones"));
        }

        // The five histories of a rename in Excel, none of which can be told from a deletion and a new row (#1955 -8085082668).
        [Theory]
        [InlineData("P1 1 1; P9 2 2; P3 3 3")]
        [InlineData("P3 3 3; P9 2 2; P1 1 1")]
        [InlineData("N1 7 7; P1 1 1; P9 2 2; P3 3 3")]
        [InlineData("P9 2 2; P3 3 3")]
        [InlineData("P1 1 1; N1 9 9; P3 3 3")]
        public void A_rename_there_is_never_guessed(string there)
        {
            IReadOnlyList<TableContent> before = Project("P1 1 1; P2 2 2; P3 3 3", "", ""), here = Project("P1 1 1; P2 5 2; P3 3 3", "", "");

            // With P2 as it was here, what is there stands.
            Joined joined = Join(before, Project(there, "", ""), before: before);
            Assert.Equal((there, ""), (Rows(joined, "types"), Notes(joined)));

            // Changed here, it stays beside whatever is new there, and no value of it moves.
            joined = Join(here, Project(there, "", ""), before: before);
            Assert.Equal(there.Split(new[] { "; " }, StringSplitOptions.None).Concat(new[] { "P2 5 2" }).OrderBy(r => r, StringComparer.Ordinal), Rows(joined, "types").Split(new[] { "; " }, StringSplitOptions.None).OrderBy(r => r, StringComparer.Ordinal));
            string news = string.Join(",", there.Split(';').Select(r => r.Trim().Split(' ')[0]).Where(n => n == "P9" || n == "N1"));
            Assert.Equal("KeptGoneThere types P2 {" + news + "} [types P2 Diameter h 5|]", Notes(joined));
        }

        [Theory]
        [InlineData("P1 600 150; P2 700 200; P3 800 250", "P1 1 10; P1 2 25; P2 1 30; P2 2 40; P3 1 50", Piles, "zones P1/2 Length h 25|")]
        [InlineData(Types, Zones, "K1 P1 -9; K2 P1 -2; K3 P2 -3", "piles K1 Level h -9|-1")]
        [InlineData(Types, "P1 1 10; P2 1 30; P2 2 40; P3 1 50", Piles, "zones P1/2 Type h |")]
        public void A_type_gone_there_stays_whole_where_anything_that_names_it_was_changed_here(string types, string zones, string piles, string mine)
        {
            Joined joined = Join(Project(types, zones, piles), Project("P2 700 200; P3 800 250; P9 600 150", Zones.Replace("P1", "P9"), Piles.Replace("P1", "P9")));
            Assert.Contains("P1 600 150", Rows(joined, "types"));
            Assert.Equal(zones.Split(';').Where(z => z.Contains("P1")).Select(z => z.Trim()), Rows(joined, "zones").Split(';').Where(z => z.Contains("P1")).Select(z => z.Trim()));
            Assert.Contains("P9 1 10; P9 2 20", Rows(joined, "zones"));
            Assert.DoesNotContain("P1", Rows(joined, "piles"));
            Assert.Contains("KeptGoneThere types P1 {P9} [" + mine + "]", Notes(joined));
        }

        [Fact]
        public void A_type_deleted_there_whose_name_another_took_is_told()
        {
            Joined joined = Join(Project(types: "P1 600 160; P2 700 200; P3 800 250"), Project("P1 700 200; P3 800 250", Zones.Replace("P1", "PX").Replace("P2", "P1").Replace("PX 1 10; PX 2 20; ", ""), "K3 P1 -3"));
            Assert.Equal("P1 700 200; P3 800 250", Rows(joined, "types"));
            Assert.Contains("CellsTaken types P1 [types P1 Pitch ht 160|200]", Notes(joined));
        }

        [Fact]
        public void Piles_of_one_type_changed_on_both_sides_are_no_change_of_the_type()
        {
            Joined joined = Join(Project(piles: "K1 P1 -9; K2 P1 -2; K3 P2 -3"), Project(piles: "K1 P1 -1; K2 P1 -8; K3 P2 -3; K4 P1 -4"));
            Assert.Equal(("K1 P1 -9; K2 P1 -8; K3 P2 -3; K4 P1 -4", ""), (Rows(joined, "piles"), Notes(joined)));
        }

        // A pile is moved to P1 here, while the other program gave P1's name to another type.
        [Fact]
        public void A_pile_moved_to_a_type_that_changed_there_is_told()
        {
            Joined joined = Join(Project(piles: "K1 P1 -1; K2 P1 -2; K3 P1 -3"), Project(types: "P1 999 111; P2 700 200; P3 800 250"));
            Assert.Equal("ChangedTwice types P1 [piles K3 Type h P1|P2] [types P1 Diameter t 600|999] [types P1 Pitch t 150|111]", Notes(joined));
        }

        [Fact]
        public void A_pile_the_other_program_adds_to_a_renamed_type_follows_it_past_a_new_one_of_the_old_name()
        {
            Joined joined = Join(Project("P9 600 150; P2 700 200; P3 800 250; P1 500 100", Zones.Replace("P1", "P9") + "; P1 1 5", Piles.Replace("P1", "P9") + "; K8 P1 -8"), Project(piles: Piles + "; K4 P1 -4"), "types P1 P9; zones P1/1 P9/1; zones P1/2 P9/2");
            Assert.Equal((Piles.Replace("P1", "P9") + "; K4 P9 -4; K8 P1 -8", ""), (Rows(joined, "piles"), Notes(joined)));
        }

        [Fact]
        public void A_renamed_pile_follows_the_same_rules()
        {
            Joined joined = Join(Project(piles: "K1a P1 -1; K2 P1 -2; K3 P2 -3"), Project(piles: "K1 P1 -9; K2 P1 -2; K3 P2 -3"), "piles K1 K1a");
            Assert.Equal(("K1a P1 -9; K2 P1 -2; K3 P2 -3", ""), (Rows(joined, "piles"), Notes(joined)));

            joined = Join(Project(piles: "K1 P1 -7; K2 P1 -2; K3 P2 -3"), Project(piles: "K1a P1 -1; K2 P1 -2; K3 P2 -3"));
            Assert.Equal(("K1a P1 -1; K1 P1 -7; K2 P1 -2; K3 P2 -3", "KeptGoneThere piles K1 {K1a} [piles K1 Level h -7|]"), (Rows(joined, "piles"), Notes(joined)));
        }

        [Fact]
        public void Which_zones_a_type_has_comes_from_the_side_that_changed_it()
        {
            // One put in at the top renumbers the rest. The other side changed another type's zone, and that one is taken as well.
            Joined joined = Join(Project(zones: "P1 1 5; P1 2 10; P1 3 20; P2 1 30; P2 2 40; P3 1 50"), Project(zones: "P1 1 10; P1 2 20; P2 1 33; P2 2 40; P3 1 50"));
            Assert.Equal(("P1 1 5; P1 2 10; P1 3 20; P2 1 33; P2 2 40; P3 1 50", ""), (Rows(joined, "zones"), Notes(joined)));

            // The other side changed one of the same type: that goes, and is told.
            joined = Join(Project(zones: "P1 1 5; P1 2 10; P1 3 20; P2 1 30; P2 2 40; P3 1 50"), Project(zones: "P1 1 10; P1 2 25; P2 1 30; P2 2 40; P3 1 50"));
            Assert.Equal(("P1 1 5; P1 2 10; P1 3 20; P2 1 30; P2 2 40; P3 1 50", "PartsTaken zones P1 [zones P1/2 Length t 10|25]"), (Rows(joined, "zones"), Notes(joined)));

            joined = Join(Project(zones: "P1 1 10; P1 2 25; P2 1 30; P2 2 40; P3 1 50"), Project(zones: "P1 1 5; P1 2 10; P1 3 20; P2 1 30; P2 2 40; P3 1 50"));
            Assert.Equal(("P1 1 5; P1 2 10; P1 3 20; P2 1 30; P2 2 40; P3 1 50", "PartsTaken zones P1 [zones P1/2 Length h 25|10]"), (Rows(joined, "zones"), Notes(joined)));

            // Both did: the other program's, and this window's are told.
            joined = Join(Project(zones: "P1 1 5; P1 2 10; P1 3 20; P2 1 30; P2 2 40; P3 1 50"), Project(zones: "P1 1 10; P2 1 30; P2 2 40; P3 1 50"));
            Assert.Equal("P1 1 10; P2 1 30; P2 2 40; P3 1 50", Rows(joined, "zones"));
            Assert.StartsWith("PartsTaken zones P1 [zones P1/1 Length h 5|10]", Notes(joined));

            // The same change on both sides is no question.
            joined = Join(Project(zones: Zones + "; P3 2 60"), Project(zones: Zones + "; P3 2 60"));
            Assert.Equal((Zones + "; P3 2 60", ""), (Rows(joined, "zones"), Notes(joined)));
        }

        // One put in at the top and the last one deleted: the numbers are as they were, and the zones are not.
        [Fact]
        public void Zones_moved_here_under_the_same_numbers_take_no_value_meant_for_another()
        {
            Joined joined = Join(Project(zones: "P1 1 5; P1 2 10; P2 1 30; P2 2 40; P3 1 50"), Project(zones: "P1 1 10; P1 2 25; P2 1 30; P2 2 40; P3 1 50"), "zones P1/1 P1/2");
            Assert.Equal(("P1 1 5; P1 2 10; P2 1 30; P2 2 40; P3 1 50", "PartsTaken zones P1 [zones P1/2 Length t 10|25]"), (Rows(joined, "zones"), Notes(joined)));
        }

        [Theory]
        [InlineData("K1 P1 -1; K1 P1 -2; K3 P2 -3")]
        [InlineData("K1 P1 -1; _ P1 -2; K3 P2 -3")]
        public void A_name_that_two_rows_have_or_none_does_not_touch_the_other_rows(string repeated)
        {
            Joined joined = Join(Project(), Project(piles: repeated));
            Assert.Equal((repeated, ""), (Rows(joined, "piles"), Notes(joined)));
            joined = Join(Project(piles: repeated), Project());
            Assert.Equal((repeated, ""), (Rows(joined, "piles"), Notes(joined)));

            // Both changed the table: each row on its own.
            joined = Join(Project(piles: "K1 P1 -1; K2 P1 -9; K3 P2 -3; K7 P3 -7"), Project(piles: repeated));
            Assert.Equal((repeated.Replace("; K3", "; K2 P1 -9; K3") + "; K7 P3 -7", "KeptGoneThere piles K2 [piles K2 Level h -9|]"), (Rows(joined, "piles"), Notes(joined)));

            // A row both added is there once.
            joined = Join(Project(piles: Piles + "; K7 P3 -7"), Project(piles: repeated + "; K7 P3 -7"));
            Assert.Equal((repeated + "; K7 P3 -7", ""), (Rows(joined, "piles"), Notes(joined)));
        }

        // Rows that share a name: those of the side that changed them. Where both did, the other program's, and what this window typed beside them.
        [Fact]
        public void Rows_that_share_a_name_are_taken_from_the_side_that_changed_them()
        {
            IReadOnlyList<TableContent> before = Project(piles: "K1 P1 -1; K1 P1 -2; K3 P2 -3");
            Joined Of(string here, string there) => Join(Project(piles: here), Project(piles: there), before: before);

            Joined joined = Of("K1 P1 -1; K1 P1 -9; K3 P2 -3", "K1 P1 -1; K1 P1 -2; K3 P2 -4");
            Assert.Equal(("K1 P1 -1; K1 P1 -9; K3 P2 -4", ""), (Rows(joined, "piles"), Notes(joined)));
            joined = Of("K1 P1 -1; K1 P1 -2; K3 P2 -4", "K1 P1 -8; K1 P1 -2; K3 P2 -3");
            Assert.Equal(("K1 P1 -8; K1 P1 -2; K3 P2 -4", ""), (Rows(joined, "piles"), Notes(joined)));
            joined = Of("K1 P1 -1; K1 P1 -9; K3 P2 -3", "K1 P1 -8; K1 P1 -2; K3 P2 -3");
            Assert.Equal(new[] { "K1 P1 -2", "K1 P1 -8", "K1 P1 -9", "K3 P2 -3" }, Rows(joined, "piles").Split(new[] { "; " }, StringSplitOptions.None).OrderBy(r => r, StringComparer.Ordinal));
            Assert.Equal("NameTwice piles K1", Notes(joined));
        }

        [Fact]
        public void A_link_is_followed_in_a_table_of_repeated_names_too()
        {
            const string repeated = "K1 P1 -1; K1 P1 -2; K3 P2 -3";
            Joined joined = Join(Project("P9 600 150; P2 700 200; P3 800 250", Zones.Replace("P1", "P9"), repeated.Replace("P1", "P9")), Project(piles: repeated + "; K4 P1 -4"), "types P1 P9", Project(piles: repeated));
            Assert.Equal((repeated.Replace("P1", "P9") + "; K4 P9 -4", ""), (Rows(joined, "piles"), Notes(joined)));
        }

        [Fact]
        public void Rows_the_other_program_moved_stand_as_it_moved_them_and_new_ones_after_what_they_followed()
        {
            Joined joined = Join(Project(piles: "K1 P1 -1; K7 P1 -7; K2 P1 -2; K3 P2 -3"), Project(piles: "K3 P2 -3; K2 P1 -2; K8 P1 -8; K1 P1 -1"));
            Assert.Equal("K3 P2 -3; K2 P1 -2; K8 P1 -8; K1 P1 -1; K7 P1 -7", Rows(joined, "piles"));
            joined = Join(Project(piles: "K3 P2 -3; K1 P1 -1; K2 P1 -2"), Project(piles: "K1 P1 -1; K2 P1 -2; K8 P1 -8; K3 P2 -3; K9 P1 -9"));
            Assert.Equal("K3 P2 -3; K9 P1 -9; K1 P1 -1; K2 P1 -2; K8 P1 -8", Rows(joined, "piles"));
        }

        [Fact]
        public void Columns_are_the_other_programs_and_a_value_typed_under_one_that_is_gone_is_told()
        {
            IReadOnlyList<TableContent> With(params TableContent[] tables) => Project().Select(t => tables.FirstOrDefault(n => n.TableId == t.TableId) ?? t).ToArray();
            Joined joined = Join(Project(types: "P1 600 160; P2 700 200; P3 800 250"), With(Table("types", "a P1 600; _ P2 700; c P3 800", "Mine", "Type", "Diameter")));
            Assert.Equal(new[] { "Mine", "Type", "Diameter" }, joined.Tables[0].Headers);
            Assert.Equal("a P1 600; _ P2 700; c P3 800", Rows(joined, "types"));
            Assert.Equal("ColumnGone types P1 [types P1 Pitch ht 160|]", Notes(joined));

            // Two columns of one name, or of none, are told apart by their order.
            TableContent two = Table("piles", "K1 P1 a b 1; K2 P2 c d 2", "Mark", "Type", "Note", "Note", ""), here = Table("piles", "K1 P1 a x 1; K2 P2 c d 2", "Mark", "Type", "Note", "Note", ""),
                there = Table("piles", "K1 y b P1 9; K2 c d P2 2", "Mark", "Note", "Note", "Type", "");
            joined = Join(With(here), With(there), before: With(two));
            Assert.Equal("K1 y x P1 9; K2 c d P2 2", Rows(joined, "piles"));
        }

        [Fact]
        public void A_table_that_is_gone_there_stays()
        {
            Joined joined = Join(Project(piles: "K1 P1 -9; K3 P2 -3"), Project().Where(t => t.TableId != "piles").ToArray());
            Assert.Equal(("K1 P1 -9; K3 P2 -3", "TableGone piles", ""), (Rows(joined, "piles"), Notes(joined), Arrived(joined)));
        }

        [Fact]
        public void Settings_have_no_name_and_are_joined_cell_by_cell()
        {
            Assert.Equal("60 EC2", Rows(Join(Project(settings: "60 ACI"), Project(settings: "75 EC2")), "settings"));
            Assert.Equal("60 ACI", Rows(Join(Project(settings: "60 ACI"), Project(settings: "")), "settings"));
            Assert.Equal("", Rows(Join(Project(), Project(settings: "")), "settings"));
        }

        [Fact]
        public void A_number_read_one_bit_off_and_a_blank_written_another_way_are_no_change()
        {
            double pitch = 0.1 + 0.2;
            TableContent Types(double value, CellValue blank) => new TableContent("types", "PileX_types", 4, new[] { "Type", "Diameter", "Pitch" }, new[] { new[] { CellValue.FromText("P1"), CellValue.FromNumber(value), blank } });
            IReadOnlyList<TableContent> With(TableContent types) => new[] { types }.Concat(Project(zones: "", piles: "").Skip(1)).ToArray();
            Joined joined = Join(With(Types(700, CellValue.Empty)), With(Types(BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(pitch) + 1), CellValue.FromText(" "))), before: With(Types(pitch, CellValue.Empty)));
            Assert.Equal((700.0, ""), (joined.Tables[0].Rows[0][1].Number, Notes(joined)));
        }

        // From here on: what ChatGPT found as it read the first version, each with its own example.
        [Fact]
        public void A_type_with_no_name_yet_does_not_cut_the_others_from_their_piles()
        {
            Joined joined = Join(Project("P9 600 150; P1 900 1; _ 800 _", "", ""), Project("P1 600 150", "", "K1 P1 -1"), "types P1 P9", Project("P1 600 150", "", ""));
            Assert.Equal(("P9 600 150; P1 900 1; _ 800 _", "K1 P9 -1"), (Rows(joined, "types"), Rows(joined, "piles")));

            // Nor from a change made there.
            joined = Join(Project("P9 600 150; P1 900 1; _ 800 _", "", "K7 P9 -7"), Project("P1 650 150", "", "K1 P1 -1"), "types P1 P9", Project("P1 600 150", "", ""));
            Assert.Equal("P9 650 150; P1 900 1; _ 800 _", Rows(joined, "types"));
            Assert.Equal("K1 P9 -1; K7 P9 -7", Rows(joined, "piles"));
        }

        [Fact]
        public void A_name_there_of_a_type_that_went_is_not_taken_for_one_renamed_here()
        {
            Joined joined = Join(Project("P2 600 150", "", ""), Project("P1 600 150", "", "K1 P2 -1; K2 P2 -2"), "types P1 P2", Project("P1 600 150; P2 900 1", "", "K1 P2 -1"));
            Assert.Equal(("P1 600 150", "K2 P2 -2", "NamesTakenBack types {P2} [types P2 Type h P2|P1]"), (Rows(joined, "types"), Rows(joined, "piles"), Notes(joined)));
        }

        [Fact]
        public void Every_value_typed_under_a_column_that_is_gone_is_told_and_counts_as_a_change()
        {
            IReadOnlyList<TableContent> Only(TableContent types) => new[] { types }.Concat(Project(zones: "", piles: "").Skip(1)).ToArray();
            IReadOnlyList<TableContent> before = Project("P1 600 150; P2 700 200", "", "");

            // In a row that is new here.
            Joined joined = Join(Project("P1 600 150; P2 700 200; P3 800 175", "", ""), Only(Table("types", "P1 600; P2 700", "Type", "Diameter")), before: before);
            Assert.Equal(("P1 600; P2 700; P3 800", "ColumnGone types P3 [types P3 Pitch ht 175|]"), (Rows(joined, "types"), Notes(joined)));

            // In a row that is gone there: it was changed here, so it stays.
            joined = Join(Project("P1 600 175; P2 700 200", "", ""), Only(Table("types", "P2 700", "Type", "Diameter")), before: before);
            Assert.Equal("P1 600; P2 700", Rows(joined, "types"));
            Assert.Contains("KeptGoneThere types P1", Notes(joined));
            Assert.Contains("ColumnGone types P1 [types P1 Pitch ht 175|]", Notes(joined));

            // And under the second of two columns of one name.
            TableContent two = Table("types", "P1 A B", "Type", "Note", "Note"), typed = Table("types", "P1 A X", "Type", "Note", "Note"), one = Table("types", "P1 A", "Type", "Note");
            joined = Join(Only(typed), Only(one), before: Only(two));
            Assert.Equal(("P1 A", "ColumnGone types P1 [types P1 Note ht X|]"), (Rows(joined, "types"), Notes(joined)));
        }

        [Fact]
        public void Of_rows_that_are_alike_none_is_lost()
        {
            Joined joined = Join(Project(piles: Piles + "; K7 P1 -7; K7 P1 -7"), Project(piles: Piles + "; K7 P1 -7"));
            Assert.Equal((Piles + "; K7 P1 -7; K7 P1 -7", "NameTwice piles K7"), (Rows(joined, "piles"), Notes(joined)));
        }

        [Fact]
        public void Zones_taken_from_one_side_stand_in_its_order()
        {
            Joined joined = Join(Project("P1 600 150", "P1 1 10; P1 2 20", ""), Project("P1 600 150", "P1 2 25; P1 1 10", ""), before: Project("P1 600 150", "P1 1 10", ""));
            Assert.Equal("P1 2 25; P1 1 10", Rows(joined, "zones"));
        }

        [Fact]
        public void The_same_change_to_a_zone_of_a_renamed_type_is_no_question()
        {
            Joined joined = Join(Project("P9 600 150", "P9 1 15", ""), Project("P1 600 150", "P1 1 15", ""), "types P1 P9; zones P1/1 P9/1", Project("P1 600 150", "P1 1 10", ""));
            Assert.Equal(("P9 1 15", ""), (Rows(joined, "zones"), Notes(joined)));
        }

        [Fact]
        public void A_repeated_type_does_not_cut_the_others_from_their_piles()
        {
            const string before = "P1 600 1; X 700 1; X 800 1";
            Joined joined = Join(Project("P9 600 1; X 700 1; X 800 1; P1 900 1", "", ""), Project(before, "", "K1 P1 -1"), "types P1 P9", Project(before, "", ""));
            Assert.Equal(("P9 600 1; X 700 1; X 800 1; P1 900 1", "K1 P9 -1", ""), (Rows(joined, "types"), Rows(joined, "piles"), Notes(joined)));
        }

        // The old name is back, and a new type here has it: both rules at once.
        [Fact]
        public void A_rename_taken_back_onto_a_new_row_of_the_old_name_loses_neither()
        {
            Joined joined = Join(Project("P9 600 1; P1 700 1", "", ""), Project("P1 600 1; P9 900 1", "", ""), "types P1 P9", Project("P1 600 1", "", ""));
            Assert.Equal("P1 600 1; P9 900 1; P1 700 1", Rows(joined, "types"));
            Assert.Equal("NamesTakenBack types {P9} [types P9 Type h P9|P1]\nNameTwice types P1", Notes(joined));
        }

        [Fact]
        public void A_key_of_two_columns_follows_a_rename_too()
        {
            var levels = new TableSchema("levels", "PileX_levels", new[] { "Floor", "Mark" }, new[] { new ColumnSpec("Floor", ColumnType.Text, required: true), new ColumnSpec("Mark", ColumnType.Text, required: true), new ColumnSpec("Level", ColumnType.Number, required: false) }, new TableSheetLayout("levels"));
            Joined Of(string before, string here, string there, params string[] rename) => ProjectJoin.Of(new[] { levels }, new KeyLink[0], new[] { Table("levels", before, "Floor", "Mark", "Level") }, new[] { Table("levels", here, "Floor", "Mark", "Level") },
                new[] { Table("levels", there, "Floor", "Mark", "Level") }, _ => new Dictionary<string, string> { [rename[0].Replace('/', '\u001F')] = rename[1].Replace('/', '\u001F') });

            Joined joined = Of("F1 A 10; F2 A 5", "F1 B 10; F2 A 5", "F1 A 20; F2 A 5", "F1/A", "F1/B");
            Assert.Equal(("F1 B 20; F2 A 5", ""), (Rows(joined, "levels"), Notes(joined)));
            joined = Of("F1 A 10; F2 A 5", "F1 B 10; F2 A 5", "F1 A 10; F2 A 5; F1 B 30", "F1/A", "F1/B");
            Assert.Equal(("F1 A 10; F2 A 5; F1 B 30", "NamesTakenBack levels {F1\u001FB} [levels F1/B Mark h B|A]"), (Rows(joined, "levels"), Notes(joined)));
        }

        [Fact]
        public void A_link_nobody_typed_in_is_no_change_though_its_type_came()
        {
            Joined joined = Join(Project("P1 600 1", "", "K1 _ -1"), Project("P1 600 1; P2 700 1", "", "K1 P2 -1"), before: Project("P1 600 1", "", "K1 P2 -1"));
            Assert.Equal(("K1 _ -1", ""), (Rows(joined, "piles"), Notes(joined)));
        }

        [Fact]
        public void Lengths_typed_in_zones_under_a_column_that_is_gone_are_told()
        {
            IReadOnlyList<TableContent> there = new[] { Table("types", "P1 600 1", "Type", "Diameter", "Pitch"), Table("zones", "P1 1", "Type", "No."), Table("piles", "", "Mark", "Type", "Level"), Project()[3] };
            Joined joined = Join(Project("P1 600 1", "P1 1 15; P1 2 20", ""), there, before: Project("P1 600 1", "P1 1 10", ""));
            Assert.Equal("P1 1; P1 2", Rows(joined, "zones"));
            Assert.Equal("ColumnGone zones P1/1 [zones P1/1 Length ht 15|]\nColumnGone zones P1/2 [zones P1/2 Length ht 20|]", Notes(joined));
        }

        [Fact]
        public void In_a_table_of_repeated_names_only_what_was_typed_under_a_gone_column_is_told()
        {
            IReadOnlyList<TableContent> With(TableContent piles) => Project("P1 600 1", "", "").Select(t => t.TableId == "piles" ? piles : t).ToArray();
            TableContent there = Table("piles", "K1 P1; K1 P1; K2 P1", "Mark", "Type");
            IReadOnlyList<TableContent> before = Project("P1 600 1", "", "K1 P1 -1; K1 P1 -2");
            Assert.Equal("", Notes(Join(before, With(there), before: before)));
            Assert.Equal("ColumnGone piles K1 [piles K1 Level ht -9|]", Notes(Join(Project("P1 600 1", "", "K1 P1 -1; K1 P1 -9"), With(there), before: before)));
        }

        [Fact]
        public void A_table_that_is_gone_there_gets_back_no_row_that_was_deleted_here()
        {
            Joined joined = Join(Project("", "", ""), Project("", "", "K1 P1 -1").Where(t => t.TableId != "types").ToArray(), before: Project("P1 600 1", "", ""));
            Assert.Equal(("", "K1 P1 -1", "TableGone types"), (Rows(joined, "types"), Rows(joined, "piles"), Notes(joined)));

            // Zones and renames too are as they are here.
            joined = Join(Project("P9 600 150; P2 700 200; P3 800 250", Zones.Replace("P1 1 10; ", "").Replace("P1 2", "P9 1"), Piles), Project(piles: Piles + "; K4 P1 -4").Where(t => t.TableId != "types" && t.TableId != "zones").ToArray(), "types P1 P9");
            Assert.Equal(("P9 600 150; P2 700 200; P3 800 250", "P9 1 20; P2 1 30; P2 2 40; P3 1 50", Piles + "; K4 P9 -4"), (Rows(joined, "types"), Rows(joined, "zones"), Rows(joined, "piles")));
            Assert.Equal("TableGone types\nTableGone zones", Notes(joined));
        }

        [Fact]
        public void Rows_of_a_repeated_name_that_were_only_moved_there_stand_as_they_were_moved()
        {
            IReadOnlyList<TableContent> before = Project(piles: "K1 P1 -1; K1 P1 -2; K3 P2 -3");
            Joined joined = Join(before, Project(piles: "K1 P1 -2; K3 P2 -3; K1 P1 -1"), before: before);
            Assert.Equal(("K1 P1 -2; K3 P2 -3; K1 P1 -1", ""), (Rows(joined, "piles"), Notes(joined)));
        }

        [Fact]
        public void A_type_gone_there_stays_where_its_zones_were_only_moved_here()
        {
            Joined joined = Join(Project("P1 600 1", "P1 2 20; P1 1 10", ""), Project("", "", ""), before: Project("P1 600 1", "P1 1 10; P1 2 20", ""));
            Assert.Equal(("P1 600 1", "P1 2 20; P1 1 10", "KeptGoneThere types P1 [zones P1/2 No. h 2|]"), (Rows(joined, "types"), Rows(joined, "zones"), Notes(joined)));
        }

        [Fact]
        public void A_name_given_here_stands_though_its_letters_changed_there()
        {
            Joined joined = Join(Project("P9 600 1", "", ""), Project("p1 650 1", "", ""), "types P1 P9", Project("P1 600 1", "", ""));
            Assert.Equal(("P9 650 1", ""), (Rows(joined, "types"), Notes(joined)));
            joined = Join(Project("P1 600 1", "", ""), Project("p1 600 1", "", ""), before: Project("P1 600 1", "", ""));
            Assert.Equal("p1 600 1", Rows(joined, "types"));
        }

        [Fact]
        public void What_came_is_counted_by_rows_and_not_by_names()
        {
            Joined joined = Join(Project("P9 600 1", "", ""), Project("P1 600 1; P9 900 1", "", ""), "types P1 P9", Project("P1 600 1", "", ""));
            Assert.Equal(("P1 600 1; P9 900 1", "types +1 -0 ~0"), (Rows(joined, "types"), Arrived(joined)));

            // Of rows that share a name, by what they hold.
            joined = Join(Project(piles: "K1 P1 -1; K1 P1 -2; K9 P1 -9"), Project(piles: "K1 P1 -1; K1 P1 -5; K3 P2 -3"), before: Project(piles: "K1 P1 -1; K1 P1 -2"));
            Assert.Equal(("K1 P1 -1; K1 P1 -5; K3 P2 -3; K9 P1 -9", "piles +2 -1 ~0"), (Rows(joined, "piles"), Arrived(joined)));
        }

        // From here on: what the reader of the tests found.
        [Fact]
        public void A_rename_to_a_name_that_piles_had_already_stands()
        {
            const string piles = "K1 P9 -1; K2 P9 -2; K3 P2 -3";
            IReadOnlyList<TableContent> before = Project(piles: piles), here = Project("P9 600 150; P2 700 200; P3 800 250", Zones.Replace("P1", "P9"), piles);
            Joined joined = Join(here, before, "types P1 P9; zones P1/1 P9/1; zones P1/2 P9/2", before);
            Assert.Equal(("P9 600 150; P2 700 200; P3 800 250", piles, ""), (Rows(joined, "types"), Rows(joined, "piles"), Notes(joined)));

            // Where the rename is taken back for a pile that is new there, those that had the name keep it.
            joined = Join(here, Project(piles: piles + "; K5 P9 -5"), "types P1 P9; zones P1/1 P9/1; zones P1/2 P9/2", before);
            Assert.Equal((Types, piles + "; K5 P9 -5"), (Rows(joined, "types"), Rows(joined, "piles")));
            Assert.Equal("NamesTakenBack types {P9} [types P9 Type h P9|P1]", Notes(joined));
        }

        // Nobody typed in the pile. That its type came, went or was renamed is no change of it.
        [Fact]
        public void A_pile_is_not_changed_by_what_happens_to_its_type()
        {
            const string piles = Piles + "; K4 P9 -4";
            IReadOnlyList<TableContent> before = Project(piles: piles), typed = Project(types: Types + "; P9 1 2", piles: piles);
            Assert.Equal((Piles + "; K4 P9 -5", ""), Of(Join(Project(piles: Piles + "; K4 P9 -5"), typed, before: before)));
            Assert.Equal((Piles, ""), Of(Join(Project(), typed, before: before)));
            Assert.Equal((Piles, ""), Of(Join(typed, Project(), before: before)));
            Assert.Equal((Piles + "; K4 P2 -4", ""), Of(Join(typed, Project(piles: Piles + "; K4 P2 -4"), before: before)));

            // The type was renamed here, and one of its two piles has the new name typed in.
            IReadOnlyList<TableContent> half = Project(types: "P9 600 150; P2 700 200; P3 800 250", piles: "K1 P9 -1; K2 P1 -2; K3 P2 -3");
            Assert.Equal(("K1 P9 -1; K3 P2 -3", ""), Of(Join(half, Project(piles: "K1 P1 -1; K3 P2 -3"), "types P1 P9")));
            Assert.Equal(("K1 P9 -1; K2 P3 -2; K3 P2 -3", ""), Of(Join(half, Project(piles: "K1 P1 -1; K2 P3 -2; K3 P2 -3"), "types P1 P9")));
            Assert.Equal(("K1 P9 -1; K2 P1 -8; K3 P2 -3", ""), Of(Join(half, Project(piles: "K1 P1 -1; K2 P1 -8; K3 P2 -3"), "types P1 P9")));

            (string, string) Of(Joined joined) => (Rows(joined, "piles"), Notes(joined));
        }

        // P3 is deleted here, and P2 takes its name. K3 still says P3, which nobody typed, and there it was moved to P2.
        [Fact]
        public void A_pile_moved_there_goes_where_it_was_moved_though_its_old_name_means_that_type_here()
        {
            Joined joined = Join(Project("P1 600 150; P3 700 200", "", "K3 P3 -3"), Project("P1 600 150; P2 700 200; P3 800 250", "", "K3 P2 -3; K4 P3 -4"), "types P2 P3", Project("P1 600 150; P2 700 200; P3 800 250", "", "K3 P3 -3"));
            Assert.Equal(("P1 600 150; P2 700 200; P3 800 250", "K3 P2 -3; K4 P3 -4"), (Rows(joined, "types"), Rows(joined, "piles")));
        }

        // K3 was of P2. There P1 was deleted and P2 took its name, K3 with it: both sides say P1, and mean two types.
        [Fact]
        public void A_pile_moved_here_to_the_name_its_own_type_took_there_is_told()
        {
            Joined joined = Join(Project(piles: "K1 P1 -1; K2 P1 -2; K3 P1 -3"), Project("P1 700 200; P3 800 250", "P1 1 30; P1 2 40; P3 1 50", "K3 P1 -3"));
            Assert.StartsWith("ChangedTwice types P1 [piles K3 Type h P1|P1]", Notes(joined));
        }

        [Fact]
        public void A_zone_given_to_another_type_here_leaves_no_value_for_the_one_in_its_place()
        {
            IReadOnlyList<TableContent> Wide(string zones) => Project().Select(t => t.TableId == "zones" ? Table("zones", zones, "Type", "No.", "Bar", "Length") : t).ToArray();
            Joined joined = Join(Wide("P1 1 a 10; P1 2 a 99; P2 1 a 30; P2 2 a 20; P3 1 a 50"), Wide("P1 1 a 10; P1 2 z 20; P2 1 a 30; P3 1 a 50"), "zones P1/2 P2/2", Wide("P1 1 a 10; P1 2 a 20; P2 1 a 30; P3 1 a 50"));
            Assert.Equal(("P1 1 a 10; P1 2 a 99; P2 1 a 30; P2 2 a 20; P3 1 a 50", "PartsTaken zones P1 [zones P1/2 Bar t a|z]"), (Rows(joined, "zones"), Notes(joined)));

            joined = Join(Wide("P2 1 a 10; P1 1 a 30; P3 1 a 50"), Wide("P1 1 z 10; P2 1 a 30; P3 1 a 50"), "zones P1/1 P2/1; zones P2/1 P1/1", Wide("P1 1 a 10; P2 1 a 30; P3 1 a 50"));
            Assert.Equal("P2 1 a 10; P1 1 a 30; P3 1 a 50", Rows(joined, "zones"));
            Assert.Contains("PartsTaken zones P1 [zones P1/1 Bar t a|z]", Notes(joined));
        }

        [Fact]
        public void Zones_both_sides_took_out_or_moved_are_told_and_only_what_was_typed_is_named()
        {
            // Each deleted another one: the other program's zones stand, and one that was deleted here is back.
            Joined joined = Join(Project(zones: "P1 1 20; P2 1 30; P2 2 40; P3 1 50"), Project(zones: "P2 1 30; P2 2 40; P3 1 50"), "zones P1/2 P1/1");
            Assert.Equal(("P2 1 30; P2 2 40; P3 1 50", "PartsTaken zones P1"), (Rows(joined, "zones"), Notes(joined)));

            // Zones in another order come from the side that moved them.
            joined = Join(Project(), Project(zones: "P1 2 20; P1 1 10; P2 1 30; P2 2 40; P3 1 50"));
            Assert.Equal(("P1 2 20; P1 1 10; P2 1 30; P2 2 40; P3 1 50", ""), (Rows(joined, "zones"), Notes(joined)));

            // Zone 2 here is zone 1 of before: it went, but nobody typed it.
            joined = Join(Project(zones: "P1 1 5; P1 2 10; P1 3 20; P2 1 30; P2 2 40; P3 1 50"), Project(zones: "P1 1 10; P2 1 30; P2 2 40; P3 1 50"), "zones P1/1 P1/2; zones P1/2 P1/3");
            Assert.Equal("PartsTaken zones P1 [zones P1/1 Length h 5|10]", Notes(joined));
        }

        [Fact]
        public void A_type_gone_here_stays_where_its_zone_was_changed_there_and_one_gone_there_with_nothing_new_is_told_alone()
        {
            Joined joined = Join(Project("P2 700 200; P3 800 250", "P2 1 30; P2 2 40; P3 1 50", "K3 P2 -3"), Project(zones: Zones.Replace("P1 2 20", "P1 2 25")));
            Assert.Equal((Types, Zones.Replace("P1 2 20", "P1 2 25"), "K3 P2 -3"), (Rows(joined, "types"), Rows(joined, "zones"), Rows(joined, "piles")));
            Assert.Equal("KeptGoneHere types P1 [zones P1/2 Length t |25]", Notes(joined));

            joined = Join(Project(types: "P1 600 160; P2 700 200; P3 800 250"), Project("P2 700 200; P3 800 250", "P2 1 30; P2 2 40; P3 1 50", "K3 P2 -3"));
            Assert.Equal("KeptGoneThere types P1 [types P1 Pitch h 160|]", Notes(joined));
        }

        [Fact]
        public void In_a_table_of_repeated_names_what_one_side_deleted_stays_deleted()
        {
            const string repeated = "K1 P1 -1; K1 P1 -2; K3 P2 -3";
            IReadOnlyList<TableContent> before = Project(piles: repeated);
            Assert.Equal("K1 P1 -1; K3 P2 -3", Rows(Join(Project(piles: "K1 P1 -1; K3 P2 -3"), before, before: before), "piles"));
            Assert.Equal("K1 P1 -1; K3 P2 -3", Rows(Join(before, Project(piles: "K1 P1 -1; K3 P2 -3"), before: before), "piles"));

            // The same change on both sides is no question.
            Joined joined = Join(Project(piles: repeated + "; K4 P1 -4"), Project(piles: repeated + "; K4 P1 -4"), before: before);
            Assert.Equal((repeated + "; K4 P1 -4", ""), (Rows(joined, "piles"), Notes(joined)));

            // A pile of it that was moved to a type here keeps that type, which is gone there.
            joined = Join(Project(piles: "K1 P1 -1; K1 P1 -2; K3 P3 -3"), Project("P1 600 150; P2 700 200", "P1 1 10; P1 2 20; P2 1 30; P2 2 40", repeated), before: before);
            Assert.Contains("P3 800 250", Rows(joined, "types"));
            Assert.Contains("KeptGoneThere types P3 [piles K3 Type h P3|P2]", Notes(joined));

            // One bit read otherwise is no change there either.
            double level = 0.1 + 0.2, off = BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(level) + 1);
            IReadOnlyList<TableContent> With(double value) => Project(piles: "").Select(t => t.TableId != "piles" ? t : new TableContent("piles", "PileX_piles", 4, new[] { "Mark", "Type", "Level" },
                new[] { 1, 2 }.Select(i => new[] { CellValue.FromText("K1"), CellValue.FromText("P1"), CellValue.FromNumber(value * i) }))).ToArray();
            Assert.Equal(level, Join(With(level), With(off), before: With(level)).Tables[2].Rows[0][2].Number);
        }

        [Fact]
        public void Settings_cleared_there_and_changed_here_stay_and_are_told() =>
            Assert.Equal("KeptGoneThere settings  [settings 0 Cover h 60|]", Notes(Join(Project(settings: "60 ACI"), Project(settings: ""))));

        // From here on: what ChatGPT found as it read the fixes.
        [Theory]
        [InlineData("P9 600 1; P1 900 1", "", "P1 600 1", "P1 600 1; P1 900 1")]
        [InlineData("P9 600 1; X 700 1; X 800 1", "X 700 1; X 800 1", "P1 600 1; X 700 1; X 800 1", "P1 600 1; X 700 1; X 800 1")]
        public void A_type_renamed_here_and_gone_there_stays_whatever_the_other_names_are(string here, string there, string before, string expected)
        {
            Joined joined = Join(Project(here, "", ""), Project(there, "", ""), "types P1 P9", Project(before, "", ""));
            Assert.Equal(expected, Rows(joined, "types"));
            Assert.Contains("KeptGoneThere types P1 [types P9 Type h P9|]", Notes(joined));
        }

        [Theory]
        [InlineData("_ 800 1")]
        [InlineData("X 700 1; X 800 1")]
        public void A_rename_gives_way_to_a_type_of_that_name_there_whatever_the_other_names_are(string others)
        {
            Joined joined = Join(Project("P9 600 1; " + others, "", "K1 P9 -1"), Project("P1 600 1; " + others + "; P9 900 1", "", "K2 P9 -2"), "types P1 P9", Project("P1 600 1; " + others, "", ""));
            Assert.Equal("P1 600 1; " + others + "; P9 900 1", Rows(joined, "types"));
            Assert.Equal("K2 P9 -2; K1 P1 -1", Rows(joined, "piles"));
            Assert.StartsWith("NamesTakenBack types {P9}", Notes(joined));
        }

        [Fact]
        public void A_type_that_comes_brings_back_no_pile_and_splits_no_zones()
        {
            // The pile stands beside two of one name, and nobody typed in it.
            Joined joined = Join(Project("P1 600 1; P9 900 1", "", "K1 P9 -1; K2 P1 -2; K2 P1 -3"), Project("P1 600 1", "", "K2 P1 -2; K2 P1 -3"), before: Project("P1 600 1", "", "K1 P9 -1; K2 P1 -2; K2 P1 -3"));
            Assert.Equal(("K2 P1 -2; K2 P1 -3", ""), (Rows(joined, "piles"), Notes(joined)));
            joined = Join(Project("", "", ""), Project("P9 600 1", "", "K1 P9 -1; K1 P9 -2"), before: Project("", "", "K1 P9 -1; K1 P9 -2"));
            Assert.Equal(("", ""), (Rows(joined, "piles"), Notes(joined)));

            // Zones had the name before the type did.
            joined = Join(Project("P1 600 1; P9 900 1", "P9 1 10", ""), Project("P1 600 1", "P9 1 15", ""), before: Project("P1 600 1", "P9 1 10", ""));
            Assert.Equal(("P9 1 15", ""), (Rows(joined, "zones"), Notes(joined)));
            joined = Join(Project("", "P9 1 15", ""), Project("P9 600 1", "P9 1 10", ""), before: Project("", "P9 1 10", ""));
            Assert.Equal(("P9 1 15", ""), (Rows(joined, "zones"), Notes(joined)));
        }

        [Fact]
        public void A_length_that_went_is_told_though_another_zone_had_it_and_one_that_did_not_go_is_not()
        {
            Joined joined = Join(Project(zones: "P1 1 20; P1 2 20"), Project(zones: "P1 2 20; P1 1 10"), before: Project(zones: "P1 1 10; P1 2 20"));
            Assert.Equal(("P1 2 20; P1 1 10", "PartsTaken zones P1 [zones P1/1 Length h 20|10]"), (Rows(joined, "zones"), Notes(joined)));

            joined = Join(Project(zones: "P1 1 15"), Project(zones: "P1 1 15; P1 2 20"), before: Project(zones: "P1 1 10"));
            Assert.Equal(("P1 1 15; P1 2 20", ""), (Rows(joined, "zones"), Notes(joined)));
        }

        [Fact]
        public void A_column_that_is_gone_is_told_of_only_where_it_was_typed_in()
        {
            IReadOnlyList<TableContent> With(TableContent piles, string types = "P1 600 1; P2 700 1") => Project(types, "", "").Select(t => t.TableId == "piles" ? piles : t).ToArray();

            // K1 is gone there too. It was changed here, under the column that is gone.
            Joined joined = Join(Project("P1 600 1; P2 700 1", "", "K1 P1 -9; K2 P1 -2; K2 P1 -3"), With(Table("piles", "K2 P1; K2 P1", "Mark", "Type")), before: Project("P1 600 1; P2 700 1", "", "K1 P1 -1; K2 P1 -2; K2 P1 -3"));
            Assert.Equal("K1 P1; K2 P1; K2 P1", Rows(joined, "piles"));
            Assert.Contains("ColumnGone piles K1 [piles K1 Level ht -9|]", Notes(joined));
            Assert.Contains("KeptGoneThere piles K1", Notes(joined));

            // One of two of a name was moved to P2: its level is as it was.
            joined = Join(Project("P1 600 1; P2 700 1", "", "K1 P2 -1; K1 P1 -1"), With(Table("piles", "K1 P1; K1 P1", "Mark", "Type")), before: Project("P1 600 1; P2 700 1", "", "K1 P1 -1; K1 P1 -1"));
            Assert.Equal(("K1 P2; K1 P1", ""), (Rows(joined, "piles"), Notes(joined)));

            // The column that names the type is gone. That the type was renamed here is no change of the pile.
            joined = Join(Project("P9 600 1", "", "K1 P9 -1"), With(Table("piles", "", "Mark", "Level"), "P1 600 1"), "types P1 P9", Project("P1 600 1", "", "K1 P1 -1"));
            Assert.Equal(("", ""), (Rows(joined, "piles"), Notes(joined)));
        }

        [Fact]
        public void An_error_in_a_link_is_no_blank()
        {
            TableContent With(CellValue type) => new TableContent("piles", "PileX_piles", 4, new[] { "Mark", "Type", "Level" }, new[] { new[] { CellValue.FromText("K1"), type, CellValue.FromNumber(-1) } });
            IReadOnlyList<TableContent> Of(TableContent piles) => Project("P1 600 1", "", "").Select(t => t.TableId == "piles" ? piles : t).ToArray();
            CellValue error = CellValue.FromError(2042);
            Joined joined = Join(Of(With(CellValue.Empty)), Of(With(error)), before: Of(With(CellValue.Empty)));
            Assert.Equal((error, ""), (joined.Tables[2].Rows[0][1], Notes(joined)));
        }

        [Fact]
        public void Two_columns_of_one_name_are_two_cells_and_a_moved_zone_is_a_change_of_its_type()
        {
            IReadOnlyList<TableContent> Of(string row) => Project("P1 600 1", "", "").Select(t => t.TableId == "types" ? Table("types", row, "Type", "Note", "Note") : t).ToArray();
            Joined joined = Join(Of("P1 x b"), Of("P1 a y"), before: Of("P1 a b"));
            Assert.Equal(("P1 x y", "ChangedTwice types P1 [types P1 Note h x|a] [types P1 Note t b|y]"), (Rows(joined, "types"), Notes(joined)));

            joined = Join(Project("P1 600 1", "P1 2 20; P1 1 10", ""), Project("P1 650 1", "P1 1 10; P1 2 20", ""), before: Project("P1 600 1", "P1 1 10; P1 2 20", ""));
            Assert.Equal(("P1 650 1", "P1 2 20; P1 1 10", "ChangedTwice types P1 [zones P1/2 No. h 2|2] [types P1 Diameter t 600|650]"), (Rows(joined, "types"), Rows(joined, "zones"), Notes(joined)));
        }

        [Fact]
        public void A_second_pile_of_one_mark_that_takes_the_new_name_there_takes_the_rename_back()
        {
            Joined joined = Join(Project("P9 600 1", "", "K1 P9 -1"), Project("P1 600 1", "", "K1 P9 -1; K1 P9 -2"), "types P1 P9", Project("P1 600 1", "", "K1 P9 -1"));
            Assert.Equal(("P1 600 1", "K1 P9 -1; K1 P9 -2", "NamesTakenBack types {P9} [types P9 Type h P9|P1]"), (Rows(joined, "types"), Rows(joined, "piles"), Notes(joined)));
        }

        // From here on: what the reader of the tests found as it read the fixes.
        [Fact]
        public void An_old_pile_given_the_new_name_there_takes_the_rename_back()
        {
            Joined joined = Join(Project("P9 600 150; P2 700 200; P3 800 250", Zones.Replace("P1", "P9"), Piles.Replace("P1", "P9")), Project(piles: "K1 P1 -1; K2 P1 -2; K3 P9 -3"), "types P1 P9; zones P1/1 P9/1; zones P1/2 P9/2");
            Assert.Equal((Types, Zones, "K1 P1 -1; K2 P1 -2; K3 P9 -3"), (Rows(joined, "types"), Rows(joined, "zones"), Rows(joined, "piles")));
            Assert.StartsWith("NamesTakenBack types {P9}", Notes(joined));
        }

        [Fact]
        public void The_same_change_on_both_sides_is_no_question_anywhere()
        {
            // Of a pile, to a type that only this window made.
            Joined joined = Join(Project(types: Types + "; P9 1 2", piles: "K1 P1 -1; K2 P1 -2; K3 P9 -3"), Project(piles: "K1 P1 -1; K2 P1 -2; K3 P9 -3"));
            Assert.Equal(("K1 P1 -1; K2 P1 -2; K3 P9 -3", ""), (Rows(joined, "piles"), Notes(joined)));

            // Of a type and of a pile that both moved to it.
            IReadOnlyList<TableContent> both = Project(types: "P1 600 160; P2 700 200; P3 800 250", piles: "K1 P1 -1; K2 P1 -2; K3 P1 -3");
            Assert.Equal("", Notes(Join(both, Project(types: "P1 600 160; P2 700 200; P3 800 250", piles: "K1 P1 -1; K2 P1 -2; K3 P1 -3"))));
        }

        [Fact]
        public void A_type_deleted_here_is_not_brought_back_by_the_sheet_of_its_zones_being_gone()
        {
            Joined joined = Join(Project("P2 700 200; P3 800 250", "P2 1 30; P2 2 40; P3 1 50", "K3 P2 -3"), Project().Where(t => t.TableId != "zones").ToArray());
            Assert.Equal(("P2 700 200; P3 800 250", "P2 1 30; P2 2 40; P3 1 50", "TableGone zones"), (Rows(joined, "types"), Rows(joined, "zones"), Notes(joined)));
        }

        // Zones can have the name of a type before there is one.
        [Theory]
        [InlineData("P1 600 150; P2 700 200; P3 800 250", "P9 1 95; P9 2 91", Types + "; P9 1 2", "P9 1 90; P9 2 91", "")]
        [InlineData(Types + "; P9 1 2", "P9 1 90; P9 2 91", Types, "P9 1 95; P9 2 91", "")]
        [InlineData("P9 600 150; P2 700 200; P3 800 250", "P9 1 90; P9 2 91", Types, "P9 1 95; P9 2 91", "types P1 P9")]
        public void A_length_typed_in_a_zone_stays_while_its_type_comes(string typesHere, string here, string typesThere, string there, string renames)
        {
            const string rest = "P2 1 30; P2 2 40; P3 1 50; ";
            Joined joined = Join(Project(typesHere, rest + here), Project(typesThere, rest + there), renames, Project(zones: rest + "P9 1 90; P9 2 91"));
            Assert.Equal((rest + "P9 1 95; P9 2 91", ""), (Rows(joined, "zones"), Notes(joined)));
        }

        [Fact]
        public void A_type_renamed_there_stays_here_where_one_of_its_zones_was_made_like_another()
        {
            Joined joined = Join(Project(zones: Zones.Replace("P1 1 10", "P1 1 20")), Project("P9 600 150; P2 700 200; P3 800 250", Zones.Replace("P1", "P9"), Piles.Replace("P1", "P9")));
            Assert.Contains("P1 1 20; P1 2 20", Rows(joined, "zones"));
            Assert.Contains("KeptGoneThere types P1 {P9} [zones P1/1 Length h 20|]", Notes(joined));
        }

        // P1 took the name of P2, which was deleted on both sides. A pile there still has the name, and means the one that went.
        [Fact]
        public void A_name_left_there_by_a_type_that_went_takes_the_rename_back()
        {
            Joined joined = Join(Project("P2 600 150", "", ""), Project("P1 600 150", "", "K3 P2 -8"), "types P1 P2", Project("P1 600 150; P2 700 200", "", "K3 P2 -3"));
            Assert.Equal(("P1 600 150", "K3 P2 -8"), (Rows(joined, "types"), Rows(joined, "piles")));
            Assert.StartsWith("NamesTakenBack types {P2}", Notes(joined));
        }

        [Fact]
        public void A_link_cleared_here_and_an_error_there_are_two_values()
        {
            TableContent With(CellValue type) => new TableContent("piles", "PileX_piles", 4, new[] { "Mark", "Type", "Level" }, new[] { new[] { CellValue.FromText("K1"), type, CellValue.FromNumber(-1) } });
            IReadOnlyList<TableContent> Of(TableContent piles) => Project("P1 600 1", "", "").Select(t => t.TableId == "piles" ? piles : t).ToArray();
            Joined joined = Join(Of(With(CellValue.Empty)), Of(With(CellValue.FromError(2042))), before: Of(With(CellValue.FromText("P1"))));
            Assert.Equal((CellValue.FromError(2042), "CellsTaken piles K1 [piles K1 Type ht |#N/A]"), (joined.Tables[2].Rows[0][1], Notes(joined)));
        }

        // A zone was put in here at the top. Excel's length for the old one is gone, though the new one has the same.
        [Fact]
        public void A_length_that_went_is_told_though_a_zone_of_its_number_has_it_now()
        {
            Joined joined = Join(Project(zones: "P1 1 30; P1 2 20"), Project(zones: "P1 1 30"), "zones P1/1 P1/2", Project(zones: "P1 1 20"));
            Assert.Equal(("P1 1 30; P1 2 20", "PartsTaken zones P1 [zones P1/1 Length t 30|30]"), (Rows(joined, "zones"), Notes(joined)));
        }

        // P1 becomes P9, a name that zones had with no type. The user numbers all of them on.
        [Fact]
        public void Zones_that_had_the_new_name_already_stay_apart_from_those_of_the_renamed_type()
        {
            const string renames = "types P1 P9; zones P1/1 P9/1; zones P9/1 P9/2";
            IReadOnlyList<TableContent> before = Project("P1 600 1", "P1 1 10; P9 1 90", ""), here = Project("P9 600 1", "P9 1 10; P9 2 90", "");
            Joined joined = Join(here, Project("P1 600 1", "P1 1 15; P9 1 90", ""), renames, before);
            Assert.Equal(("P9 600 1", "P9 1 15; P9 2 90", ""), (Rows(joined, "types"), Rows(joined, "zones"), Notes(joined)));

            // One more there clashes with them, and that is told.
            joined = Join(here, Project("P1 600 1", "P1 1 10; P1 2 20; P9 1 90", ""), renames, before);
            Assert.Equal(("P9 1 10; P9 2 20; P9 2 90", "NameTwice zones P9/2"), (Rows(joined, "zones"), Notes(joined)));

            // Taken back, each has the name it had.
            joined = Join(here, Project("P1 600 1; P9 700 1", "P1 1 10; P9 1 90", ""), renames, before);
            Assert.Equal(("P1 600 1; P9 700 1", "P1 1 10; P9 2 90"), (Rows(joined, "types"), Rows(joined, "zones")));
        }

        [Fact]
        public void Rows_with_no_name_are_joined_by_their_turn() =>
            Assert.Equal("60 ACI; 55 BS", Rows(Join(Project(settings: "60 ACI; 50 BS"), Project(settings: "75 ACI; 55 BS"), before: Project(settings: "75 ACI; 50 BS")), "settings"));

        // P1 was given the name of P3 by mistake. The zones of that name are those of the type that always had it.
        [Fact]
        public void Zones_of_a_name_that_two_types_have_now_are_still_the_first_ones()
        {
            Joined joined = Join(Project(types: "P3 600 150; P2 700 200; P3 800 250"), Project(zones: Zones.Replace("P3 1 50", "P3 1 55")));
            Assert.Equal(("P3 600 150; P2 700 200; P3 800 250", Zones.Replace("P3 1 50", "P3 1 55"), ""), (Rows(joined, "types"), Rows(joined, "zones"), Notes(joined)));
        }

        [Fact]
        public void Of_new_zones_only_those_the_other_side_does_not_have_are_told()
        {
            Joined joined = Join(Project(zones: "P1 1 10; P1 2 20; P1 3 7"), Project(zones: "P1 1 10; P1 2 20"), before: Project(zones: "P1 1 10"));
            Assert.Equal(("P1 1 10; P1 2 20", "PartsTaken zones P1 [zones P1/3 Length h 7|]"), (Rows(joined, "zones"), Notes(joined)));
        }

        // P1 becomes P5 and P2 becomes P1. The zone of the first is deleted, and one is typed for the second, which has the same name and number now.
        [Fact]
        public void A_zone_typed_for_another_type_under_an_old_name_is_not_the_old_zone()
        {
            const string renames = "types P1 P5; types P2 P1; zones P1/1 -";
            IReadOnlyList<TableContent> before = Project("P1 600 1; P2 700 1", "P1 1 10", ""), here = Project("P5 600 1; P1 700 1", "P1 1 30", "");
            Joined joined = Join(here, Project("P1 600 1; P2 700 1", "P1 1 20", ""), renames, before);
            Assert.Equal(("P5 600 1; P1 700 1", "P1 1 30"), (Rows(joined, "types"), Rows(joined, "zones")));
            Assert.Equal("PartsTaken zones P5 [zones P1/1 Length t |20]", Notes(joined));

            // The renames are taken back, and the zone goes with its type.
            joined = Join(here, Project("P1 600 1; P2 700 1; P5 1 1", "P1 1 20", ""), renames, before);
            Assert.Equal(("P1 600 1; P2 700 1; P5 1 1", "P2 1 30"), (Rows(joined, "types"), Rows(joined, "zones")));
        }

        // Both typed 30 in the second zone. Here the zones were given another type, and there that type has a zone of its own: neither stands.
        [Fact]
        public void A_length_both_typed_in_a_zone_that_stands_on_neither_side_is_told()
        {
            Joined joined = Join(Project("P1 600 1", "P7 1 10; P7 2 30", ""), Project("P1 600 1; P7 700 1", "P1 1 10; P1 2 30; P7 1 50", ""), "zones P1/1 P7/1; zones P1/2 P7/2", Project("P1 600 1", "P1 1 10; P1 2 20", ""));
            Assert.Equal("P7 1 50", Rows(joined, "zones"));
            Assert.Contains("PartsTaken zones P7 [zones P7/2 Length h 30|", Notes(joined));
            Assert.Contains("PartsTaken zones P1 [zones P1/2 Length t |30]", Notes(joined));
        }

        // What the third reads found.
        [Theory]
        [InlineData("P1 1 10; P1 1 25", "25")]
        [InlineData("P1 1 15; P1 1 20", "15")]
        public void A_length_typed_beside_a_repeated_number_under_a_column_that_is_gone_is_told(string here, string typed)
        {
            IReadOnlyList<TableContent> there = Project("P1 600 1", "", "").Select(t => t.TableId == "zones" ? Table("zones", "P1 1; P1 1", "Type", "No.") : t).ToArray();
            Joined joined = Join(Project("P1 600 1", here, ""), there, before: Project("P1 600 1", "P1 1 10; P1 1 20", ""));
            Assert.Equal(("P1 1; P1 1", "ColumnGone zones P1/1 [zones P1/1 Length ht " + typed + "|]"), (Rows(joined, "zones"), Notes(joined)));
        }

        [Fact]
        public void A_level_typed_beside_a_repeated_mark_under_a_column_that_is_gone_is_told()
        {
            IReadOnlyList<TableContent> there = Project("P1 600 1", "", "").Select(t => t.TableId == "piles" ? Table("piles", "K1 P1; K1 P1", "Mark", "Type") : t).ToArray();
            Joined joined = Join(Project("P1 600 1", "", "K1 P1 -1; K1 P1 -9"), there, before: Project("P1 600 1", "", "K1 P1 -1; K1 P1 -2"));
            Assert.Equal(("K1 P1; K1 P1", "ColumnGone piles K1 [piles K1 Level ht -9|]"), (Rows(joined, "piles"), Notes(joined)));
        }

        // Of piles that share a mark, or have none, nobody can say which was which. Where it is in doubt whether a level under a column that is gone was
        // typed, it is told: two that were swapped, and one that another pile had.
        [Theory]
        [InlineData("K1 P1 -1; K1 P2 -2", "K1 P1 -2; K1 P2 -1", "K1 P1; K1 P2", "K1", "-2 -1")]
        [InlineData("_ P1 -1; _ P2 -2", "_ P1 -2; _ P2 -3", "_ P1; _ P2", "", "-2 -3")]
        public void A_level_under_a_column_that_is_gone_is_told_where_it_may_have_been_typed(string before, string here, string there, string name, string told)
        {
            const string types = "P1 600 1; P2 700 1";
            Joined joined = Join(Project(types, "", here), Project(types, "", "").Select(t => t.TableId == "piles" ? Table("piles", there, "Mark", "Type") : t).ToArray(), before: Project(types, "", before));
            Assert.Equal((there, string.Join("\n", told.Split(' ').Select(l => "ColumnGone piles " + name + " [piles " + name + " Level ht " + l + "|]"))), (Rows(joined, "piles"), Notes(joined)));
        }

        // Excel copies a pile and leaves its mark, or puts two in the place of one.
        [Theory]
        [InlineData("K1 P1 -9", "K1 P1 -1; K1 P1 -2", "K1 P1 -9; K1 P1 -2", "NameTwice piles K1")]
        [InlineData("K1 P1 -9", "K1 P1 -1; K1 P1 -1", "K1 P1 -9; K1 P1 -1", "NameTwice piles K1")]
        [InlineData("", "K1 P1 -2; K1 P1 -3", "K1 P1 -2; K1 P1 -3", "NameTwice piles K1")]
        [InlineData("K1 P1 -1; K1 P1 -2", "K1 P1 -1; K1 P1 -2", "K1 P1 -1; K1 P1 -2", "")]
        [InlineData("K1 P1 -1", "K1 P1 -1; K1 P1 -2", "K1 P1 -1; K1 P1 -2", "")]
        public void A_mark_that_one_side_gave_twice_is_told_where_the_other_changed_its_pile_too(string here, string there, string piles, string told)
        {
            Joined joined = Join(Project("P1 600 1", "", here), Project("P1 600 1", "", there), before: Project("P1 600 1", "", "K1 P1 -1"));
            Assert.Equal((piles, told), (Rows(joined, "piles"), Notes(joined)));
        }

        // A pile with no mark gets one here, or one of two that share a mark gets its own or goes, and Excel changes that same pile. Nobody can say that
        // the two are one, so both stand, and it is told.
        [Theory]
        [InlineData("_ P1 -7", "K9 P1 -7", "_ P1 -8", "K9 P1 -7; _ P1 -8", "")]
        [InlineData("_ P1 -7", "_ P1 -8", "K9 P1 -7", "K9 P1 -7; _ P1 -8", "")]
        [InlineData("K1 P1 -1; K1 P1 -2", "K1 P1 -1; K2 P1 -2", "K1 P1 -1; K1 P1 -8", "K1 P1 -1; K1 P1 -8; K2 P1 -2", "K1")]
        [InlineData("K1 P1 -1; K1 P1 -2", "K1 P1 -1", "K1 P1 -1; K1 P1 -8", "K1 P1 -1; K1 P1 -8", "K1")]
        public void A_mark_put_right_on_one_side_while_the_other_changes_its_pile_is_told(string before, string here, string there, string piles, string name)
        {
            Joined joined = Join(Project("P1 600 1", "", here), Project("P1 600 1", "", there), before: Project("P1 600 1", "", before));
            Assert.Equal(piles, string.Join("; ", Rows(joined, "piles").Split(new[] { "; " }, StringSplitOptions.None).OrderBy(r => r, StringComparer.Ordinal)));
            Assert.Equal(new[] { (JoinNoteKind.NameTwice, "piles", name) }, joined.Notes.Select(n => (n.Kind, n.TableId, n.Key)));
        }

        // The piles are put in another order there, and one with no mark is changed here.
        [Fact]
        public void Another_order_of_rows_that_share_a_name_is_no_change_of_theirs()
        {
            IReadOnlyList<TableContent> before = Project("P1 600 1", "", "_ P1 -7; _ P1 -8"), turned = Project("P1 600 1", "", "_ P1 -8; _ P1 -7"), changed = Project("P1 600 1", "", "_ P1 -7; _ P1 -9");
            foreach (Joined joined in new[] { Join(changed, turned, before: before), Join(turned, changed, before: before) })
            {
                Assert.Equal(new[] { "_ P1 -7", "_ P1 -9" }, Rows(joined, "piles").Split(new[] { "; " }, StringSplitOptions.None).OrderBy(r => r, StringComparer.Ordinal));
                Assert.Equal("", Notes(joined));
            }
        }

        // Zones in another order on one side, and a pile of their type changed on the other.
        [Fact]
        public void Zones_put_in_another_order_are_a_change_of_their_type()
        {
            const string turned = "P1 2 20; P1 1 10";
            IReadOnlyList<TableContent> Of(string zones, string piles) => Project("P1 600 1; P2 700 1", zones, piles);
            IReadOnlyList<TableContent> before = Of("P1 1 10; P1 2 20", "K1 P1 -1; K2 P2 -2");
            Joined joined = Join(Of(turned, "K1 P1 -1; K2 P2 -2"), Of("P1 1 10; P1 2 20", "K1 P1 -9; K2 P2 -2"), before: before);
            Assert.Equal((turned, "K1 P1 -9; K2 P2 -2", "ChangedTwice types P1 [zones P1/2 No. h 2|2] [piles K1 Level t -1|-9]"), (Rows(joined, "zones"), Rows(joined, "piles"), Notes(joined)));
            joined = Join(Of("P1 1 10; P1 2 20", "K1 P1 -1; K2 P1 -2"), Of(turned, "K1 P1 -1; K2 P2 -2"), before: before);
            Assert.Equal((turned, "K1 P1 -1; K2 P1 -2", "ChangedTwice types P1 [piles K2 Type h P1|P2] [zones P1/2 No. t 2|2]"), (Rows(joined, "zones"), Rows(joined, "piles"), Notes(joined)));

            // Both put them so, and each changed a pile: that changes no type.
            joined = Join(Of(turned, "K1 P1 -8; K2 P2 -2"), Of(turned, "K1 P1 -1; K2 P1 -2"), before: before);
            Assert.Equal(("K1 P1 -8; K2 P1 -2", ""), (Rows(joined, "piles"), Notes(joined)));
        }

        // A name's letter case tells no rows apart, and stays as it was typed.
        [Fact]
        public void A_name_in_other_letters_is_the_same_name()
        {
            Joined joined = Join(Project(types: "p1 600 160; P2 700 200; P3 800 250"), Project(types: "P1 610 150; P2 700 200; P3 800 250", piles: "K1 p1 -1; K2 P1 -2; K3 P2 -3"));
            Assert.StartsWith("p1 610 160", Rows(joined, "types"));
            Assert.Equal(1, joined.Tables[0].Rows.Count(r => r[0].Text == "p1"));
            Assert.Equal(Piles, Rows(joined, "piles"));
        }

        [Fact]
        public void A_link_leads_to_a_table_with_a_name_of_one_column()
        {
            KeyLink[] wrong = { new KeyLink("piles", "Type", "zones") };
            Assert.Throws<ArgumentException>(() => ProjectJoin.Of(new[] { Joins.Types, Joins.Zones, Joins.Piles }, wrong, Project(), Project(), Project(), _ => new Dictionary<string, string>()));
            Assert.Throws<ArgumentException>(() => ProjectJoin.Of(new[] { Joins.Types }, new[] { new KeyLink("types", "Pitch", "elsewhere") }, Project(), Project(), Project(), _ => new Dictionary<string, string>()));
            Assert.Throws<ArgumentNullException>(() => new KeyLink("piles", "Type", null));
        }
    }
}

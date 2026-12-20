using System.Collections.Generic;
using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// The status line under a library menu. Owner, 2026-12-17: shown on every library menu, however
    /// small (the old rule hid it at 5 documents or fewer), and worded by its numbers.
    /// </summary>
    public class LibraryMenuFooterTests
    {
        [Theory]
        [InlineData(1, 0, "1 document")]
        [InlineData(3, 0, "3 documents")]
        [InlineData(3, 1, "3 documents in 1 folder")]
        [InlineData(63, 10, "63 documents in 10 folders")]
        [InlineData(1240, 2, "1,240 documents in 2 folders")]
        public void Text_IsWordedByItsNumbers(int documents, int folders, string expected)
            => Assert.Equal(expected, LibraryMenuFooter.Text(documents, folders));

        [Theory]
        [InlineData(0, 0)]
        [InlineData(0, 3)]
        public void Text_IsNull_WhenTheMenuHoldsNoDocument(int documents, int folders)
            => Assert.Null(LibraryMenuFooter.Text(documents, folders));

        [Fact]
        public void Text_ForATree_CountsEveryLeaf_AndOnlyTopLevelFolders()
        {
            // AASHTO's shape: one folder holding a sub-folder of three editions, and a loose file beside it.
            var tree = new List<MenuNode>
            {
                Folder("LRFD Bridge Design Specifications",
                    Folder("Bridges", Leaf("2024"), Leaf("2020"), Leaf("2007"))),
                Leaf("Loose file"),
            };

            Assert.Equal("4 documents in 1 folder", LibraryMenuFooter.Text(tree));
        }

        [Fact]
        public void Text_ForAFewDocuments_IsStillShown()
        {
            // The old rule returned nothing at 5 or fewer; a three-edition menu must now say so.
            var tree = new List<MenuNode> { Folder("Series", Leaf("a"), Leaf("b"), Leaf("c")) };
            Assert.Equal("3 documents in 1 folder", LibraryMenuFooter.Text(tree));
        }

        [Fact]
        public void Text_ForNoTree_IsNull()
        {
            Assert.Null(LibraryMenuFooter.Text((IReadOnlyList<MenuNode>)null));
            Assert.Null(LibraryMenuFooter.Text(new List<MenuNode>()));
        }

        // ── The source and latest-edition lines (#707, owner 2026-12-19: «Two lines, auto mark») ──

        private static readonly List<MenuNode> Three =
            new List<MenuNode> { Folder("LRFD", Leaf("2024"), Leaf("2020"), Leaf("2007")) };

        [Fact]
        public void Lines_are_the_count_then_the_source_then_the_latest_edition()
        {
            var cells = new LibraryFooterCells("AASHTO", "10th Edition", "2024");

            Assert.Equal(new[] { "3 documents in 1 folder", "Source: AASHTO", "Latest edition: 10th Edition (2024)" },
                         LibraryMenuFooter.Lines(Three, cells, newestInLibrary: 2024));
        }

        [Fact]
        public void A_latest_year_newer_than_every_edition_in_the_menu_is_marked()
        {
            var cells = new LibraryFooterCells("CEN", "Second-generation Eurocodes", "2023");

            Assert.Equal("Latest edition: Second-generation Eurocodes (2023) · not in this library",
                         LibraryMenuFooter.Lines(Three, cells, newestInLibrary: 2007)[2]);
        }

        [Theory]
        [InlineData("2024", 2024)]   // the library holds it
        [InlineData("2020", 2024)]   // the library is ahead of the cell
        [InlineData("2024", null)]   // the year column is not tagged: never marked
        [InlineData("soon", 2007)]   // a year that does not read: never marked
        public void The_mark_needs_a_year_that_is_newer_than_a_known_newest(string latestYear, int? newest)
            => Assert.DoesNotContain(LibraryMenuFooter.NotInLibrary,
                                     LibraryMenuFooter.LatestEditionLine("Edition", latestYear, newest));

        [Theory]
        [InlineData("10th Edition", null, "Latest edition: 10th Edition")]
        [InlineData(null, "2024", "Latest edition: 2024")]
        [InlineData(" SBC 2024 ", " 2024 ", "Latest edition: SBC 2024 (2024)")]
        public void The_latest_line_shows_what_the_row_gives(string name, string year, string expected)
            => Assert.Equal(expected, LibraryMenuFooter.LatestEditionLine(name, year, null));

        [Fact]
        public void Blank_cells_draw_no_line_and_no_documents_draw_nothing()
        {
            Assert.Equal(new[] { "3 documents in 1 folder" },
                         LibraryMenuFooter.Lines(Three, new LibraryFooterCells(" ", null, ""), 2024));
            Assert.Equal(new[] { "3 documents in 1 folder" }, LibraryMenuFooter.Lines(Three, null, null));
            Assert.Empty(LibraryMenuFooter.Lines(new List<MenuNode>(),
                                                 new LibraryFooterCells("CEN", "X", "2030"), 2000));
        }

        [Theory]
        [InlineData("2024", 2024)]
        [InlineData(" 2004 ", 2004)]
        [InlineData("2004.0", 2004)]
        [InlineData("EN 1992-1-1:2004", 1992)]
        [InlineData("12345", null)]
        [InlineData("\u0662\u0660\u0662\u0664", null)]   // Arabic-Indic digits: no year, and no throw (#939 review)
        [InlineData("", null)]
        [InlineData(null, null)]
        public void Year_reads_the_first_four_digit_run(string cell, int? expected)
            => Assert.Equal(expected, LibraryMenuFooter.Year(cell));

        [Fact]
        public void NewestYear_of_rows_reads_the_tagged_column_of_every_row()
        {
            var rows = new List<IReadOnlyDictionary<string, string>>
            {
                new Dictionary<string, string> { ["EditionYear"] = "2004", ["Other"] = "2099" },
                new Dictionary<string, string> { ["EditionYear"] = "2023" },
                new Dictionary<string, string> { ["Other"] = "2050" },
                null,
            };

            Assert.Equal(2023, LibraryMenuFooter.NewestYear(rows, "EditionYear"));
            Assert.Null(LibraryMenuFooter.NewestYear(rows, null));        // no MENU_EDITION_YEAR column
            Assert.Null(LibraryMenuFooter.NewestYear(rows, "Missing"));
            Assert.Null(LibraryMenuFooter.NewestYear((IEnumerable<IReadOnlyDictionary<string, string>>)null, "EditionYear"));
        }

        [Fact]
        public void NewestYear_is_the_largest_year_that_reads()
        {
            Assert.Equal(2024, LibraryMenuFooter.NewestYear(new[] { "2007", null, "x", "2024", "2020" }));
            Assert.Null(LibraryMenuFooter.NewestYear(new[] { "", null, "n/a" }));
            Assert.Null(LibraryMenuFooter.NewestYear(null));
        }

        // ── Each book's latest edition (#707, owner 2026-12-19: «Foot of book's menu») ──
        //
        // A book is one value of the FIRST grouping column. Its line is LatestEditionLine's, read from the
        // row of the book that carries the newest LatestYear, and its mark is judged against the newest
        // EditionYear among the book's own rows.

        // The roles, unless a case says otherwise: one grouping column and the three year columns.
        private static LibraryRoleMap Roles(string editionYearCol = "EditionYear") => new LibraryRoleMap
        {
            GroupCols = new[] { "Series" },
            EditionYearCol = editionYearCol,
            LatestEditionCol = "LatestEdition",
            LatestYearCol = "LatestYear"
        };

        // A library row: its book, its edition year, and the latest edition's name and year. Part is a second
        // grouping column, for the case that must not take it for a book.
        private static Dictionary<string, string> Row(string book, string editionYear, string latestEdition,
            string latestYear, string part = null)
        {
            var row = new Dictionary<string, string>
            {
                ["Series"] = book,
                ["EditionYear"] = editionYear,
                ["LatestEdition"] = latestEdition,
                ["LatestYear"] = latestYear
            };
            if (part != null) row["Part"] = part;
            return row;
        }

        [Fact]
        public void Each_book_takes_its_own_newest_latest_year()
        {
            var rows = new List<IReadOnlyDictionary<string, string>>
            {
                Row("Eurocode 2", "2004", "", ""),
                Row("Eurocode 2", "2004", "Second generation", "2023"),
                Row("SBC 301", "2024", "SBC 2024", "2024"),
                Row("SBC 301", "2018", "SBC 2018", "2018"),
            };

            var lines = LibraryMenuFooter.BookLines(rows, Roles());

            Assert.Equal(2, lines.Count);
            Assert.Equal("Latest edition: Second generation (2023)" + LibraryMenuFooter.NotInLibrary, lines["Eurocode 2"]);
            Assert.Equal("Latest edition: SBC 2024 (2024)", lines["SBC 301"]);
        }

        [Fact]
        public void The_mark_is_judged_per_book()
        {
            // Both books are told the latest edition is 2020. A holds it; B, at 2007, does not.
            var rows = new List<IReadOnlyDictionary<string, string>>
            {
                Row("A", "2024", "X", "2020"),
                Row("B", "2007", "Y", "2020"),
            };

            var lines = LibraryMenuFooter.BookLines(rows, Roles());

            Assert.Equal("Latest edition: X (2020)", lines["A"]);
            Assert.Equal("Latest edition: Y (2020)" + LibraryMenuFooter.NotInLibrary, lines["B"]);
        }

        [Fact]
        public void A_tie_on_the_year_takes_the_first_row()
        {
            var rows = new List<IReadOnlyDictionary<string, string>>
            {
                Row("A", "2024", "First", "2024"),
                Row("A", "2024", "Second", "2024"),
            };

            Assert.Equal("Latest edition: First (2024)", LibraryMenuFooter.BookLines(rows, Roles())["A"]);
        }

        [Fact]
        public void With_no_readable_year_the_first_row_with_a_cell_is_taken()
        {
            var rows = new List<IReadOnlyDictionary<string, string>>
            {
                Row("A", "2004", "", ""),
                Row("A", "2004", "10th Edition", ""),
                Row("A", "2004", "11th Edition", ""),
            };

            Assert.Equal("Latest edition: 10th Edition", LibraryMenuFooter.BookLines(rows, Roles())["A"]);
        }

        [Fact]
        public void A_latest_year_that_does_not_read_is_shown_as_written()
        {
            var rows = new List<IReadOnlyDictionary<string, string>> { Row("A", "2004", "10th Edition", "soon") };

            // No year reads, so the row is the first with a cell; the cell is no year, so there is no mark.
            Assert.Equal("Latest edition: 10th Edition (soon)", LibraryMenuFooter.BookLines(rows, Roles())["A"]);
        }

        [Fact]
        public void A_book_with_no_readable_edition_year_is_never_marked()
        {
            // The menu's own footer's rule, for one book: a library whose years are unknown is never behind.
            var rows = new List<IReadOnlyDictionary<string, string>>
            {
                Row("A", "", "X", "2030"),
                Row("A", "n/a", "X", "2030"),
            };

            Assert.Equal("Latest edition: X (2030)", LibraryMenuFooter.BookLines(rows, Roles())["A"]);
        }

        [Fact]
        public void A_book_with_nothing_written_gets_no_line()
        {
            var rows = new List<IReadOnlyDictionary<string, string>>
            {
                Row("A", "2004", "", ""),
                Row("A", "2004", "  ", "  "),
                new Dictionary<string, string> { ["Series"] = "A", ["EditionYear"] = "2004" },   // no latest columns at all
                Row("B", "2004", "X", "2010"),
            };

            Assert.Equal(new[] { "B" }, LibraryMenuFooter.BookLines(rows, Roles()).Keys);
        }

        [Fact]
        public void Rows_without_a_book_and_null_rows_are_skipped()
        {
            // Each of the first three would be marked, if it belonged to a book.
            var rows = new List<IReadOnlyDictionary<string, string>>
            {
                Row("", "2004", "Z", "2030"),
                Row("   ", "2004", "Z", "2030"),
                new Dictionary<string, string> { ["EditionYear"] = "2004", ["LatestEdition"] = "Z", ["LatestYear"] = "2030" },
                null,
                Row("A", "2004", "X", "2010"),
            };

            Assert.Equal(new[] { "A" }, LibraryMenuFooter.BookLines(rows, Roles()).Keys);
        }

        [Fact]
        public void Books_group_case_insensitively_and_look_up_case_insensitively()
        {
            var rows = new List<IReadOnlyDictionary<string, string>>
            {
                Row("Eurocode 2", "2004", "Old", "2004"),
                Row(" eurocode 2 ", "2004", "New", "2023"),
            };

            var lines = LibraryMenuFooter.BookLines(rows, Roles());

            Assert.Equal(new[] { "Eurocode 2" }, lines.Keys);   // one book, spelled as its first row spells it
            Assert.Equal("Latest edition: New (2023)" + LibraryMenuFooter.NotInLibrary, lines["EUROCODE 2"]);
        }

        [Fact]
        public void A_book_spelled_two_ways_is_judged_against_all_its_rows()
        {
            // One book in the tree (it groups ignoring case). The 2024 edition is held by the row spelled
            // "Eurocode 2", so the book holds its latest edition: no mark. Grouped by exact spelling, the
            // "eurocode 2" rows would look behind (2004 < 2023).
            var rows = new List<IReadOnlyDictionary<string, string>>
            {
                Row("Eurocode 2", "2024", "", ""),
                Row("eurocode 2", "2004", "New", "2023"),
            };

            var lines = LibraryMenuFooter.BookLines(rows, Roles());

            Assert.Equal(new[] { "Eurocode 2" }, lines.Keys);
            Assert.Equal("Latest edition: New (2023)", lines["Eurocode 2"]);
        }

        [Fact]
        public void A_book_is_the_first_grouping_level_only()
        {
            // Two parts of one book. The parts are not books, and the 2024 edition in the second part counts
            // for the book: it holds its latest edition.
            var rows = new List<IReadOnlyDictionary<string, string>>
            {
                Row("LRFD", "2020", "10th Edition", "2024", part: "Bridges"),
                Row("LRFD", "2024", "", "", part: "Seismic"),
            };
            var roles = Roles();
            roles.GroupCols = new[] { "Series", "Part" };

            var lines = LibraryMenuFooter.BookLines(rows, roles);

            Assert.Equal(new[] { "LRFD" }, lines.Keys);
            Assert.Equal("Latest edition: 10th Edition (2024)", lines["LRFD"]);
        }

        [Fact]
        public void Without_an_edition_year_column_the_line_is_never_marked()
        {
            var rows = new List<IReadOnlyDictionary<string, string>> { Row("A", "2004", "X", "2030") };

            Assert.Equal("Latest edition: X (2030)", LibraryMenuFooter.BookLines(rows, Roles(editionYearCol: null))["A"]);
        }

        [Fact]
        public void One_latest_column_is_enough()
        {
            // Only the year is tagged: the name beside it is an untagged cell, and the year stands alone.
            var yearOnly = Roles();
            yearOnly.LatestEditionCol = null;
            Assert.Equal("Latest edition: 2030" + LibraryMenuFooter.NotInLibrary,
                         LibraryMenuFooter.BookLines(
                             new List<IReadOnlyDictionary<string, string>> { Row("A", "2004", "ignored", "2030") },
                             yearOnly)["A"]);

            // Only the name is tagged: the line has no year, so it can carry no mark.
            var nameOnly = Roles();
            nameOnly.LatestYearCol = null;
            Assert.Equal("Latest edition: X",
                         LibraryMenuFooter.BookLines(
                             new List<IReadOnlyDictionary<string, string>> { Row("A", "2004", "X", "2030") },
                             nameOnly)["A"]);
        }

        [Fact]
        public void Untagged_or_missing_input_gives_no_lines()
        {
            var rows = new List<IReadOnlyDictionary<string, string>> { Row("A", "2004", "X", "2030") };
            var noGroups = Roles();
            noGroups.GroupCols = new string[0];
            var noGroupList = Roles();
            noGroupList.GroupCols = null;
            var noLatest = Roles();
            noLatest.LatestEditionCol = null;
            noLatest.LatestYearCol = null;

            // Assert.Empty fails on null as well as on a book: each result is a dictionary with no entry.
            Assert.Empty(LibraryMenuFooter.BookLines(null, Roles()));          // no rows
            Assert.Empty(LibraryMenuFooter.BookLines(new List<IReadOnlyDictionary<string, string>>(), Roles()));
            Assert.Empty(LibraryMenuFooter.BookLines(rows, null));             // no roles
            Assert.Empty(LibraryMenuFooter.BookLines(rows, noGroups));         // no grouping column
            Assert.Empty(LibraryMenuFooter.BookLines(rows, noGroupList));
            Assert.Empty(LibraryMenuFooter.BookLines(rows, noLatest));         // neither latest column tagged
        }

        private static MenuNode Leaf(string label) => new MenuNode { Label = label, IsLeaf = true };

        private static MenuNode Folder(string label, params MenuNode[] children)
            => new MenuNode { Label = label, IsLeaf = false, Children = children };
    }
}

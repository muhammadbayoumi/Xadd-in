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

        private static MenuNode Leaf(string label) => new MenuNode { Label = label, IsLeaf = true };

        private static MenuNode Folder(string label, params MenuNode[] children)
            => new MenuNode { Label = label, IsLeaf = false, Children = children };
    }
}

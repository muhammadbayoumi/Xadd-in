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

        private static MenuNode Leaf(string label) => new MenuNode { Label = label, IsLeaf = true };

        private static MenuNode Folder(string label, params MenuNode[] children)
            => new MenuNode { Label = label, IsLeaf = false, Children = children };
    }
}

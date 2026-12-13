using System;
using mbi.platform;
using mbi.platform.editing;
using Xunit;

namespace Platform.Tests
{
    /// <summary>EntityRef (design-shell.md 7.6): what a finding, a row or a drawn shape is about.</summary>
    public class EntityRefTests
    {
        [Fact]
        public void A_reference_keeps_its_kind_and_key()
        {
            var pile = new EntityRef("pile", "P-01");

            Assert.Equal("pile", pile.Kind);
            Assert.Equal("P-01", pile.Key);
            Assert.False(pile.IsEmpty);
            Assert.Equal("pile:P-01", pile.ToString());
        }

        [Fact]
        public void The_default_reference_is_empty_and_equals_only_another_empty_one()
        {
            EntityRef none = default(EntityRef);

            Assert.True(none.IsEmpty);
            Assert.Null(none.Kind);
            Assert.Null(none.Key);
            Assert.Equal("(none)", none.ToString());
            Assert.True(none == default(EntityRef));
            Assert.Equal(0, none.GetHashCode());
            Assert.NotEqual(none, new EntityRef("pile", "P-01"));
        }

        [Theory]
        [InlineData("pile", "P-01", "pile", "P-01", true)]
        [InlineData("pile", "P-01", "pile", "p-01", true)]
        [InlineData("row", "supports/A1", "row", "SUPPORTS/a1", true)]
        [InlineData("pile", "P-01", "pile", "P-02", false)]
        [InlineData("pile", "P-01", "pile", "P-01 ", false)]
        [InlineData("pile", "P-01", "Pile", "P-01", false)]
        [InlineData("pile", "P-01", "bar", "P-01", false)]
        public void References_compare_their_kind_as_exact_text_and_their_key_as_row_keys_do(string kind1, string key1, string kind2, string key2, bool equal)
        {
            var left = new EntityRef(kind1, key1);
            var right = new EntityRef(kind2, key2);

            Assert.Equal(equal, left.Equals(right));
            Assert.Equal(equal, left == right);
            Assert.Equal(!equal, left != right);
            Assert.Equal(equal, left.Equals((object)right));
            if (equal)
                Assert.Equal(left.GetHashCode(), right.GetHashCode());
        }

        // The key has one rule, the table reader's: a finding about a row and the shape drawn for it must meet whenever
        // the reader takes their keys for one row.
        [Theory]
        [InlineData("A1", "a1")]
        [InlineData("SEC06/38", "sec06/38")]
        [InlineData("A1", "A2")]
        [InlineData("A1", " A1")]
        [InlineData("\u0130", "i")]
        public void Keys_compare_as_the_table_reader_compares_row_keys(string key1, string key2)
        {
            bool sameRow = TableReading.KeyComparer.Equals(key1, key2);

            Assert.Equal(sameRow, new EntityRef("row", key1) == new EntityRef("row", key2));
            if (sameRow)
                Assert.Equal(new EntityRef("row", key1).GetHashCode(), new EntityRef("row", key2).GetHashCode());
        }

        [Fact]
        public void A_kind_and_key_that_could_join_the_same_way_stay_apart()
        {
            Assert.NotEqual(new EntityRef("a", "b:c"), new EntityRef("a:b", "c"));
        }

        [Theory]
        [InlineData(null, "P-01", "kind")]
        [InlineData("", "P-01", "kind")]
        [InlineData("  ", "P-01", "kind")]
        [InlineData("pile", null, "key")]
        [InlineData("pile", "", "key")]
        [InlineData("pile", "\t", "key")]
        public void A_reference_names_both_its_kind_and_its_key(string kind, string key, string parameter)
        {
            var thrown = Assert.Throws<ArgumentException>(() => new EntityRef(kind, key));

            Assert.Equal(parameter, thrown.ParamName);
        }
    }
}

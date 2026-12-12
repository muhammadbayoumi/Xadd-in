using System;
using mbi.platform;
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
        [InlineData("pile", "P-01", "pile", "p-01", false)]
        [InlineData("pile", "P-01", "Pile", "P-01", false)]
        [InlineData("pile", "P-01", "bar", "P-01", false)]
        [InlineData("row", "supports/A1", "row", "supports/A1", true)]
        public void References_compare_their_kind_and_key_as_exact_text(string kind1, string key1, string kind2, string key2, bool equal)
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

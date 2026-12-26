using System;
using System.Collections.Generic;
using System.Globalization;
using mbi.window.web;
using Xunit;

namespace Window.Web.Tests
{
    public class JsonTextTests
    {
        [Fact]
        public void A_list_of_whole_numbers_is_written_as_it_is()
        {
            Assert.Equal(@"{""a"":[4,1,-3],""b"":[]}", new JsonText().Add("a", new[] { 4, 1, -3 }).Add("b", new int[0]).ToString());
            Assert.Throws<ArgumentNullException>(() => new JsonText().Add("a", (IEnumerable<int>)null));
        }

        [Fact]
        public void The_fields_are_written_in_the_order_they_are_added()
        {
            var text = new JsonText().Add("a", "x").Add("b", true).Add("c", false).Add("d", -12)
                .Add("e", new JsonText().Add("f", "")).Add("g", new JsonText());
            Assert.Equal("{\"a\":\"x\",\"b\":true,\"c\":false,\"d\":-12,\"e\":{\"f\":\"\"},\"g\":{}}", text.ToString());
        }

        [Fact]
        public void An_object_is_written_as_it_is_when_it_is_added()
        {
            var inner = new JsonText().Add("f", "");
            var outer = new JsonText().Add("e", inner);
            inner.Add("z", 1);
            Assert.Equal("{\"e\":{\"f\":\"\"}}", outer.ToString());
        }

        [Fact]
        public void A_number_does_not_follow_the_users_region()
        {
            CultureInfo before = CultureInfo.CurrentCulture;
            try
            {
                var region = (CultureInfo)CultureInfo.InvariantCulture.Clone();
                region.NumberFormat.NegativeSign = "~";
                CultureInfo.CurrentCulture = region;
                Assert.Equal("{\"d\":-12}", new JsonText().Add("d", -12).ToString());
            }
            finally
            {
                CultureInfo.CurrentCulture = before;
            }
        }

        [Theory]
        [InlineData("a\"b", "a\\\"b")]
        [InlineData("a\\b", "a\\\\b")]
        [InlineData("a\r\n\tb", "a\\u000d\\u000a\\u0009b")]
        [InlineData("\0", "\\u0000")]
        [InlineData("\u001f ", "\\u001f ")]
        [InlineData("</svg>", "</svg>")]
        [InlineData("\u00d8\u2028", "\u00d8\u2028")]
        [InlineData("\ud83d\ude00", "\ud83d\ude00")]
        public void Text_is_escaped_only_where_JSON_needs_it(string text, string escaped)
        {
            Assert.Equal("{\"n\":\"" + escaped + "\"}", new JsonText().Add("n", text).ToString());
            Assert.Equal("{\"" + escaped + "\":1}", new JsonText().Add(text, 1).ToString());
        }

        [Fact]
        public void Half_of_a_surrogate_pair_becomes_the_replacement_character()
        {
            string high = ((char)0xd83d).ToString();
            string low = ((char)0xde00).ToString();
            Assert.Equal("{\"n\":\"\ufffdx\"}", new JsonText().Add("n", high + "x").ToString());
            Assert.Equal("{\"n\":\"\ufffd\"}", new JsonText().Add("n", high).ToString());
            Assert.Equal("{\"n\":\"\ufffd\ufffd\"}", new JsonText().Add("n", low + high).ToString());
        }

        [Fact]
        public void Nothing_and_lists_are_written()
        {
            var text = new JsonText().AddNull("a").Add("b", new[] { "x\"", "y" }).Add("c", new JsonText[0])
                .Add("d", new[] { new JsonText().Add("e", 1), new JsonText() });
            Assert.Equal("{\"a\":null,\"b\":[\"x\\\"\",\"y\"],\"c\":[],\"d\":[{\"e\":1},{}]}", text.ToString());
        }

        [Fact]
        public void A_refused_list_leaves_the_object_as_it_was()
        {
            var text = new JsonText().Add("a", 1);
            Assert.Throws<ArgumentNullException>(() => text.Add("b", (string[])null));
            Assert.Throws<ArgumentNullException>(() => text.Add("b", (JsonText[])null));
            Assert.Equal(typeof(ArgumentException), Assert.ThrowsAny<ArgumentException>(() => text.Add("b", new[] { "x", null })).GetType());
            Assert.Equal(typeof(ArgumentException), Assert.ThrowsAny<ArgumentException>(() => text.Add("b", new[] { new JsonText(), null })).GetType());
            Assert.Equal("{\"a\":1,\"b\":2}", text.Add("b", 2).ToString());
        }

        [Fact]
        public void A_name_is_used_once_and_nothing_is_null()
        {
            var text = new JsonText().Add("a", 1);
            var error = Assert.Throws<ArgumentException>(() => text.Add("a", 2));
            Assert.StartsWith("The object already has a field named \"a\".", error.Message);
            Assert.Throws<ArgumentNullException>(() => text.Add(null, 1));
            Assert.Throws<ArgumentNullException>(() => text.Add("b", (string)null));
            Assert.Throws<ArgumentNullException>(() => text.Add("b", (JsonText)null));
            Assert.Equal("{\"a\":1}", text.ToString());
            Assert.Equal("{\"a\":1,\"b\":2,\"A\":3}", text.Add("b", 2).Add("A", 3).ToString());
        }
    }
}

using System;
using System.Globalization;
using System.Linq;
using mbi.window.web;
using Xunit;

namespace Window.Web.Tests
{
    public class PageMessageTests
    {
        private static string Refusal(Action read) => Assert.Throws<PageMessageException>(read).Message;

        [Fact]
        public void A_message_gives_its_name_and_its_fields()
        {
            PageMessage ready = PageMessage.Read("{\"t\":\"ready\",\"v\":1,\"protocol\":1}");
            Assert.Equal("ready", ready.Name);
            Assert.Equal(1, ready.Number("protocol"));

            PageMessage failed = PageMessage.Read(" {\"at\":\"main.js:12\",\"v\":1,\"text\":\"a \\\"b\\\"\\n\\u0661\",\"t\":\"failed\"} ");
            Assert.Equal("a \"b\"\n\u0661", failed.Text("text"));
            Assert.Equal("main.js:12", failed.Text("at"));

            Assert.Equal("", PageMessage.Read("{\"t\":\"picked\",\"v\":1,\"entity\":\"\"}").Text("entity"));
        }

        [Fact]
        public void A_name_and_fields_this_window_does_not_know_are_read()
        {
            PageMessage message = PageMessage.Read("{\"t\":\"later\",\"v\":1,\"a b\":\"x\",\"c d\":null,\"e\":true,\"f\":1.5,\"T\":2}");

            Assert.Equal("later", message.Name);
            Assert.Equal("x", message.Text("a b"));
            Assert.Equal(2, message.Number("T"));
        }

        [Fact]
        public void Every_character_comes_back_from_the_reader_as_it_was()
        {
            string all = new string(Enumerable.Range(0, 0xfffe).Select(c => (char)c).Where(c => !char.IsSurrogate(c)).ToArray()) + "\ud83d\ude00" + (char)0xd83d;

            string json = new JsonText().Add("t", "failed").Add("v", 1).Add("text", all).ToString();

            Assert.Equal(all, PageMessage.Read(json).Text("text"));
        }

        [Fact]
        public void A_number_does_not_follow_the_users_region()
        {
            CultureInfo before = CultureInfo.CurrentCulture;
            var region = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            region.NumberFormat.NegativeSign = "~";
            try
            {
                CultureInfo.CurrentCulture = region;
                Assert.Equal(-3, PageMessage.Read("{\"t\":\"ready\",\"v\":1,\"m\":-3}").Number("m"));
            }
            finally
            {
                CultureInfo.CurrentCulture = before;
            }
        }

        [Theory]
        [InlineData("")]
        [InlineData("[]")]
        [InlineData("{")]
        [InlineData("\"{}\"")]
        [InlineData("1")]
        [InlineData("null")]
        [InlineData("{\"t\":\"ready\",\"v\":1")]
        public void What_is_not_an_object_is_refused(string json)
            => Assert.Equal("The page's message is not a JSON object.", Refusal(() => PageMessage.Read(json)));

        [Theory]
        [InlineData("{t:\"ready\",\"v\":1}")]
        [InlineData("{\"t\":\"ready\",\"v\":1} {}x}")]
        [InlineData("{\"t\":\"a\nb\",\"v\":1}")]
        [InlineData("{\"t\":\"ready\",\"v\":1,]1entity\":\"\"}")]
        public void What_is_not_JSON_is_refused(string json)
        {
            var refusal = Assert.Throws<PageMessageException>(() => PageMessage.Read(json));

            Assert.Equal("The page's message is not JSON text.", refusal.Message);
            Assert.NotNull(refusal.InnerException);
        }

        [Theory]
        [InlineData("{}")]
        [InlineData("{\"v\":1}")]
        [InlineData("{\"t\":\"\",\"v\":1}")]
        [InlineData("{\"t\":1,\"v\":1}")]
        [InlineData("{\"t\":null,\"v\":1}")]
        public void A_message_without_a_name_is_refused(string json)
            => Assert.Equal("The page's message has no name in \"t\".", Refusal(() => PageMessage.Read(json)));

        [Theory]
        [InlineData("{\"t\":\"ready\",\"v\":2}", "The page's message \"ready\" is of protocol 2, not 1.")]
        [InlineData("{\"t\":\"ready\"}", "The page's message \"ready\" has no whole number in \"v\".")]
        [InlineData("{\"t\":\"ready\",\"v\":\"1\"}", "The page's message \"ready\" has no whole number in \"v\".")]
        public void Another_protocol_is_refused(string json, string words) => Assert.Equal(words, Refusal(() => PageMessage.Read(json)));

        [Theory]
        [InlineData("{\"t\":\"ready\",\"v\":1,\"x\":{}}", "The field \"x\" of the page's message holds an object or a list, not one value.")]
        [InlineData("{\"t\":\"ready\",\"v\":1,\"x y\":[1]}", "The field \"x y\" of the page's message holds an object or a list, not one value.")]
        [InlineData("{\"t\":\"ready\",\"v\":1}{\"t\":\"picked\",\"v\":1}", "The page's message has two fields named \"t\".")]
        public void A_nested_or_repeated_field_is_refused(string json, string words) => Assert.Equal(words, Refusal(() => PageMessage.Read(json)));

        [Fact]
        public void A_field_that_is_missing_or_of_another_kind_is_refused_when_it_is_asked_for()
        {
            PageMessage message = PageMessage.Read("{\"t\":\"ready\",\"v\":1,\"n\":1.5,\"s\":\"1\",\"b\":true,\"z\":null,\"m\":-3,\"w\":1.0}");

            Assert.Equal(-3, message.Number("m"));
            foreach (string field in new[] { "none", "n", "b", "z" })
                Assert.Equal("The page's message \"ready\" has no text in \"" + field + "\".", Refusal(() => message.Text(field)));
            foreach (string field in new[] { "none", "n", "s", "b", "z", "w" })
                Assert.Equal("The page's message \"ready\" has no whole number in \"" + field + "\".", Refusal(() => message.Number(field)));
        }

        [Fact]
        public void The_longest_message_is_read_and_one_character_more_is_refused()
        {
            string json = "{\"t\":\"failed\",\"v\":1,\"text\":\"\"}";
            string longest = json.Insert(json.Length - 2, new string('x', PageMessage.MaximumLength - json.Length));

            Assert.Equal(PageMessage.MaximumLength - json.Length, PageMessage.Read(longest).Text("text").Length);
            Assert.Equal("The page's message is 100001 characters long; 100000 is the most.", Refusal(() => PageMessage.Read(longest + " ")));
            Assert.Throws<ArgumentNullException>(() => PageMessage.Read(null));
        }
    }
}

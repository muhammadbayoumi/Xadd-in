using System;
using System.Globalization;
using System.Text;
using mbi.window.web;
using Xunit;

namespace Window.Web.Tests
{
    public class PageMessageTests
    {
        [Fact]
        public void A_message_gives_its_name_and_its_fields()
        {
            var ready = PageMessage.Read("""{"t":"ready","v":1,"protocol":1}""");
            Assert.Equal("ready", ready.Name);
            Assert.Equal(1, ready.Number("protocol"));

            var failed = PageMessage.Read(""" {"at":"main.js:12","v":1,"text":"a \"b\"\n\u0661","t":"failed"} """);
            Assert.Equal("failed", failed.Name);
            Assert.Equal("a \"b\"\n\u0661", failed.Text("text"));
            Assert.Equal("main.js:12", failed.Text("at"));

            var picked = PageMessage.Read("""{"t":"picked","v":1,"entity":""}""");
            Assert.Equal("picked", picked.Name);
            Assert.Equal("", picked.Text("entity"));
        }

        [Fact]
        public void A_flag_is_true_or_false_and_nothing_else()
        {
            var press = PageMessage.Read("""{"t":"press","v":1,"a":true,"b":false,"c":1,"d":"true","e":null}""");
            Assert.True(press.Flag("a"));
            Assert.False(press.Flag("b"));
            foreach (string field in new[] { "c", "d", "e", "f" })
                Assert.Equal($"The page's message \"press\" has no true or false in \"{field}\".",
                    Assert.Throws<PageMessageException>(() => press.Flag(field)).Message);
        }

        [Fact]
        public void A_name_and_fields_this_window_does_not_know_are_read()
        {
            var message = PageMessage.Read("""{"t":"later","v":1,"a b":"x","c d":null,"e":true,"f":1.5,"T":2}""");
            Assert.Equal("later", message.Name);
            Assert.Equal("x", message.Text("a b"));
            Assert.Equal(2, message.Number("T"));
        }

        [Fact]
        public void Every_character_comes_back_from_the_reader_as_it_was()
        {
            var characters = new StringBuilder();
            for (int i = 0; i <= 0xfffd; i++)
                if (!char.IsSurrogate((char)i)) characters.Append((char)i);
            characters.Append((char)0xd83d).Append((char)0xde00);
            string text = characters.ToString();
            var json = new JsonText().Add("t", "failed").Add("v", 1).Add("text", text);
            Assert.Equal(text, PageMessage.Read(json.ToString()).Text("text"));

            // Half of a pair, which JsonText never writes, as JSON text by hand.
            string half = PageMessage.Read("{\"t\":\"failed\",\"v\":1,\"text\":\"\\ud83d\"}").Text("text");
            Assert.Equal(((char)0xd83d).ToString(), half);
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
                Assert.Equal(-3, PageMessage.Read("""{"t":"ready","v":1,"m":-3}""").Number("m"));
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
        [InlineData("""{"t":"ready","v":1""")]
        public void What_is_not_an_object_is_refused(string json)
        {
            Refused(json, "The page's message is not a JSON object.");
        }

        [Theory]
        [InlineData("""{t:"ready","v":1}""")]
        [InlineData("""{"t":"ready","v":1} {}x}""")]
        [InlineData("""{"t":"ready","v":1,]1entity":""}""")]
        [InlineData("{\"t\":\"a\nb\",\"v\":1}")]
        public void What_is_not_JSON_is_refused(string json)
        {
            Assert.NotNull(Refused(json, "The page's message is not JSON text.").InnerException);
        }

        [Theory]
        [InlineData("{}")]
        [InlineData("""{"v":1}""")]
        [InlineData("""{"t":"","v":1}""")]
        [InlineData("""{"t":1,"v":1}""")]
        [InlineData("""{"t":null,"v":1}""")]
        public void A_message_without_a_name_is_refused(string json)
        {
            Refused(json, "The page's message has no name in \"t\".");
        }

        [Theory]
        [InlineData("""{"t":"ready","v":2}""", "The page's message \"ready\" is of protocol 2, not 1.")]
        [InlineData("""{"t":"ready"}""", "The page's message \"ready\" has no whole number in \"v\".")]
        [InlineData("""{"t":"ready","v":"1"}""", "The page's message \"ready\" has no whole number in \"v\".")]
        public void Another_protocol_is_refused(string json, string expected)
        {
            Refused(json, expected);
        }

        [Theory]
        [InlineData("""{"t":"ready","v":1,"x":{}}""", "The field \"x\" of the page's message holds an object or a list, not one value.")]
        [InlineData("""{"t":"ready","v":1,"x y":[1]}""", "The field \"x y\" of the page's message holds an object or a list, not one value.")]
        [InlineData("""{"t":"ready","v":1}{"t":"picked","v":1}""", "The page's message has two fields named \"t\".")]
        public void A_nested_or_repeated_field_is_refused(string json, string expected)
        {
            Refused(json, expected);
        }

        [Fact]
        public void A_field_that_is_missing_or_of_another_kind_is_refused_when_it_is_asked_for()
        {
            var message = PageMessage.Read("""{"t":"ready","v":1,"n":1.5,"s":"1","b":true,"z":null,"m":-3,"w":1.0}""");
            Assert.Equal(-3, message.Number("m"));
            foreach (string field in new[] { "none", "n", "b", "z" })
            {
                var error = Assert.Throws<PageMessageException>(() => message.Text(field));
                Assert.Equal($"The page's message \"ready\" has no text in \"{field}\".", error.Message);
            }
            foreach (string field in new[] { "none", "n", "s", "b", "z", "w" })
            {
                var error = Assert.Throws<PageMessageException>(() => message.Number(field));
                Assert.Equal($"The page's message \"ready\" has no whole number in \"{field}\".", error.Message);
            }
        }

        [Fact]
        public void The_longest_message_is_read_and_one_character_more_is_refused()
        {
            const string start = "{\"t\":\"failed\",\"v\":1,\"text\":\"";
            const string end = "\"}";
            int length = PageMessage.MaximumLength - start.Length - end.Length;
            string json = start + new string('x', length) + end;
            Assert.Equal(length, PageMessage.Read(json).Text("text").Length);
            Refused(json + " ", "The page's message is 100001 characters long; 100000 is the most.");
            Assert.Throws<ArgumentNullException>(() => PageMessage.Read(null));
        }

        private static PageMessageException Refused(string json, string expected)
        {
            var error = Assert.Throws<PageMessageException>(() => PageMessage.Read(json));
            Assert.Equal(expected, error.Message);
            return error;
        }
    }
}

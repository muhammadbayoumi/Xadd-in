using System;
using System.Collections.Generic;
using mbi.window.web;
using Xunit;

namespace Window.Web.Tests
{
    public class WebMessagesTests
    {
        [Fact]
        public void The_protocol_and_the_names_of_each_way_are_the_ones_the_page_holds()
        {
            Assert.Equal(1, WebMessages.Protocol);
            Assert.Equal(new[]
            {
                "ready", "failed", "picked",
                "press", "open", "topic", "drag", "setting", "select", "draft", "typed", "switch", "add", "delete", "paste", "fill", "clear", "undo", "redo", "choose", "finished", "detach", "pin", "itemCommand", "projectSetup"
            }, WebMessages.ToWindow);
            Assert.Equal(new[]
            {
                "theme", "drawing", "words",
                "frame", "widths", "settings", "record", "topic", "table", "rows", "answer", "go", "pane", "marked", "caption", "finish", "findings", "facts", "pressed", "standalone", "pageBar", "sketch", "itemList"
            }, WebMessages.ToPage);
        }

        [Fact]
        public void A_drawing_can_supply_its_own_count()
        {
            Assert.Equal("""{"t":"drawing","v":1,"room":"side","parts":[{"caption":"Plan","svg":"<svg/>","height":0,"hidden":"{shown}/{all}"}]}""",
                WebMessages.DrawingText("Plan", "<svg/>", "{shown}/{all}"));
        }

        [Fact]
        public void Each_message_to_the_page_is_its_name_the_protocol_and_its_fields()
        {
            var values = new[]
            {
                new KeyValuePair<string, string>("--color-ring", "#faf9f5b3"),
                new KeyValuePair<string, string>("--color-background", "#262624")
            };
            Assert.Equal("""{"t":"theme","v":1,"id":"clay.dark","dark":true,"contrast":false,"values":{"--color-ring":"#faf9f5b3","--color-background":"#262624"}}""",
                WebMessages.ThemeText("clay.dark", true, false, values));
            Assert.Equal("""{"t":"drawing","v":1,"room":"side","parts":[{"caption":"Pile P1","svg":"<svg id=\"a\"/>","height":0,"hidden":""}]}""",
                WebMessages.DrawingText("Pile P1", "<svg id=\"a\"/>"));
            Assert.Equal("""{"t":"words","v":1,"text":"No piles yet."}""", WebMessages.WordsText("No piles yet."));
            Assert.Equal("""{"t":"caption","v":1,"over":"maximize","held":true,"active":false,"maximized":true}""",
                WebMessages.CaptionText("maximize", true, false, true));
            Assert.Throws<ArgumentNullException>(() => WebMessages.ThemeText("clay.dark", true, false, null));
        }
    }
}

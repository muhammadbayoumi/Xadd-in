using System;
using System.Collections.Generic;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.window.pages;
using Xunit;

namespace Window.Pages.Tests
{
    public class RecordChoicesTests
    {
        private static readonly CellValue Cell = CellValue.FromText("  quiet  ");
        private static readonly RecordChoiceWords Words = new RecordChoiceWords(
            "Alert", "Play", "Suggested", "sound", "All groups", "Choose which sounds play.");
        private static readonly RecordChoice Start = Sound("A", "Timers");
        private static readonly RecordChoice End = new RecordChoice("a", "Timers", "End", "The timer ends.",
            new[] { "Silent", "Soft", "Loud" }, 1, "Preview");
        private static readonly RecordChoice Ring = RecordChoice.Always("B", "Alarms", "Ring", "An alarm rings.", "Always on");

        private static RecordChoice Sound(string id, string group) =>
            new RecordChoice(id, group, "Start", "The timer starts.", new[] { "Off", "On" }, 0);

        private static RecordChoices ListOf(IEnumerable<RecordChoice> items = null,
            Func<CellValue, string, int> chosen = null, Func<CellValue, string, int, string> with = null) =>
            new RecordChoices("Sounds", Words, items ?? new[] { Start, End, Ring },
                chosen ?? ((c, id) => 0), with ?? ((c, id, i) => ""), c => c.Equals(Cell) ? "One quiet timer" : "");

        [Fact]
        public void Items_and_options_are_copied_in_order_and_read_only()
        {
            var options = new[] { "Off", "On" };
            var first = new RecordChoice("A", "Timers", "Start", "The timer starts.", options, 0);
            var items = new[] { first, End, Ring };
            var list = ListOf(items);
            items[0] = Ring;
            options[0] = "Changed";
            Assert.Equal(new[] { first, End, Ring }, list.Items);
            Assert.Equal(new[] { "Off", "On" }, first.Options);
            Assert.Equal(new[] { "Silent", "Soft", "Loud" }, End.Options);
            Assert.Empty(Ring.Options);
            Assert.Equal((0, 1, -1), (first.Usual, End.Usual, Ring.Usual));
            Assert.Equal("Preview", End.Note);
            Assert.Equal("Always on", Ring.AlwaysText);
            Assert.Null(End.AlwaysText);
            Assert.Throws<NotSupportedException>(() => ((IList<string>)first.Options)[0] = "");
            Assert.Throws<NotSupportedException>(() => ((IList<RecordChoice>)list.Items)[0] = Ring);
            Assert.Same(Words, list.Words);
            Assert.Equal("Sounds", list.Header);
            Assert.Equal("One quiet timer", list.Line(Cell));
        }

        [Fact]
        public void Only_editable_choices_ask_the_product_for_the_current_option()
        {
            var calls = new List<string>();
            var list = ListOf(chosen: (cell, id) => { Assert.Equal(Cell, cell); calls.Add(id); return id == "A" ? 1 : 2; });
            Assert.Equal(1, list.Chosen(Cell, "A"));
            Assert.Equal(2, list.Chosen(Cell, "a"));
            Assert.Equal(-1, list.Chosen(Cell, "B"));
            Assert.Equal(new[] { "A", "a" }, calls);
        }

        [Theory]
        [InlineData(2)]
        [InlineData(-1)]
        public void Chosen_must_be_in_range(int answer) =>
            Assert.Throws<InvalidOperationException>(() => ListOf(chosen: (c, id) => answer).Chosen(Cell, "A"));

        [Fact]
        public void With_passes_the_original_cell_and_returns_the_products_text()
        {
            var list = ListOf(with: (cell, id, option) =>
            {
                Assert.Equal((Cell, "a", 2), (cell, id, option));
                return "loud";
            });
            Assert.Equal("loud", list.With(Cell, "a", 2));
            Assert.Equal("", ListOf(with: (c, id, i) => null).With(Cell, "A", 0));
        }

        [Theory]
        [InlineData("B", 0)]
        [InlineData("b", 0)]
        [InlineData("A", -1)]
        [InlineData("A", 2)]
        public void Invalid_edits_never_reach_the_product(string id, int option)
        {
            var list = ListOf(with: (c, key, i) => throw new InvalidOperationException());
            Assert.Throws<ArgumentException>(() => list.With(Cell, id, option));
        }

        [Fact]
        public void Items_need_unique_ids_and_contiguous_groups_with_ordinal_comparison()
        {
            Assert.Throws<ArgumentException>(() => ListOf(Array.Empty<RecordChoice>()));
            Assert.Throws<ArgumentException>(() => ListOf(new[] { Start, Sound("A", "Other") }));
            Assert.Throws<ArgumentException>(() => ListOf(new[] { Start, Sound("C", "timers"), End }));
            Assert.Equal(2, ListOf(new[] { Start, Sound("C", "timers") }).Items.Count);
            Assert.Equal("", new RecordChoices("Sounds", Words, new[] { Start }, (c, id) => 0, (c, id, i) => "", c => null).Line(Cell));
        }

        [Theory]
        [InlineData(0, "On")]
        [InlineData(0, "On", "On")]
        [InlineData(0, "On", " ")]
        [InlineData(-1, "On", "Off")]
        [InlineData(2, "On", "Off")]
        public void Options_must_be_distinct_nonblank_and_include_the_recommendation(int usual, params string[] options) =>
            Assert.Throws<ArgumentException>(() => new RecordChoice("A", "Timers", "Start", "The timer starts.", options, usual));

        [Fact]
        public void Every_label_is_required()
        {
            for (int i = 0; i < 6; i++)
            {
                var labels = new[] { "Alert", "Play", "Suggested", "sound", "All groups", "Choose sounds." };
                labels[i] = " ";
                Assert.Throws<ArgumentException>(() => new RecordChoiceWords(
                    labels[0], labels[1], labels[2], labels[3], labels[4], labels[5]));
            }
        }

        [Fact]
        public void A_topic_of_choices_has_no_rows_and_a_topic_of_rows_has_no_choices()
        {
            var list = ListOf();
            var topic = new RecordTopic("sounds", "General", "Sounds", new[] { "circle 12 12 1" }, list);
            Assert.Same(list, topic.Choices);
            Assert.Empty(topic.Settings);
            Assert.Equal(("sounds", "General", "Sounds"), (topic.Id, topic.Group, topic.Title));
            Assert.Null(new RecordTopic("a", "General", "A", new[] { "circle 12 12 1" },
                new[] { new RecordSetting(RecordRow.Fixed("Volume", "5", null, "")) }).Choices);
        }

        [Theory]
        [InlineData(" ", "General", "Sounds", "circle 12 12 1", "id")]
        [InlineData("sounds", " ", "Sounds", "circle 12 12 1", "group")]
        [InlineData("sounds", "General", " ", "circle 12 12 1", "title")]
        [InlineData("sounds", "General", "Sounds", " ", "icon")]
        public void A_topic_of_choices_refuses_what_a_topic_of_rows_refuses(string id, string group, string title, string shape, string name) =>
            Assert.Equal(name, Assert.Throws<ArgumentException>(() => new RecordTopic(id, group, title, new[] { shape }, ListOf())).ParamName);

        [Fact]
        public void A_topic_of_choices_needs_them() =>
            Assert.Equal("choices", Assert.Throws<ArgumentException>(() =>
                new RecordTopic("sounds", "General", "Sounds", new[] { "circle 12 12 1" }, (RecordChoices)null)).ParamName);
    }
}

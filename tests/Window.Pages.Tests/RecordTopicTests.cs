using System;
using System.Collections.Generic;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.window.pages;
using Xunit;

namespace Window.Pages.Tests
{
    public class RecordTopicTests
    {
        private static readonly RecordRow Density = RecordRow.Column("Air density", "Typed or usual");
        private static readonly RecordRow Fixed = RecordRow.Fixed("Width", "75", "mm", null);
        private static readonly RecordSetting Setting = new RecordSetting(Density);
        private static readonly string[] Icon = { "path M3 6h18", "circle 12 12 1" };

        [Fact]
        public void A_topic_keeps_the_shapes_and_rows_in_order_even_if_the_original_lists_change()
        {
            var shapes = new List<string>(Icon);
            var rows = new List<RecordSetting> { Setting, new RecordSetting(Fixed) };
            var topic = new RecordTopic("ducts", "Project", "Ducts", shapes, rows);
            shapes.Clear();
            rows.Clear();

            Assert.Equal("ducts", topic.Id);
            Assert.Equal("Project", topic.Group);
            Assert.Equal("Ducts", topic.Title);
            Assert.Equal(Icon, topic.Icon);
            Assert.Collection(topic.Settings,
                first => { Assert.Same(Density, first.Row); Assert.Equal("Air density", first.Id); },
                second => { Assert.Same(Fixed, second.Row); Assert.Equal("Width", second.Id); });
            Assert.True(Assert.IsAssignableFrom<IList<string>>(topic.Icon).IsReadOnly);
            Assert.True(Assert.IsAssignableFrom<IList<RecordSetting>>(topic.Settings).IsReadOnly);
        }

        [Fact]
        public void A_blank_can_have_a_value_or_words_or_both()
        {
            var number = CellValue.FromNumber(75);
            var width = new RecordBlank(number);
            Assert.Equal(number, width.Value);
            Assert.Null(width.Words);
            var words = new RecordBlank(CellValue.Empty, "By size");
            Assert.Equal(CellValue.Empty, words.Value);
            Assert.Equal("By size", words.Words);
            var both = new RecordBlank(number, "Usual width");
            Assert.Equal(number, both.Value);
            Assert.Equal("Usual width", both.Words);
            Assert.Throws<ArgumentException>("words", () => new RecordBlank(number, "  "));
        }

        [Fact]
        public void A_blank_reads_the_current_value_of_another_column_each_time()
        {
            var row = new RecordSetting(Density, read => new RecordBlank(read("Project name")));
            CellValue Read(string header)
            {
                Assert.Equal("Project name", header);
                return CellValue.FromText("Ducts");
            }

            Assert.Equal(CellValue.FromText("Ducts"), row.BlankOf(Read).Value);
            Assert.Equal(CellValue.Empty, row.BlankOf(_ => CellValue.Empty).Value);
        }

        [Fact]
        public void No_function_or_no_answer_gives_nothing()
        {
            Assert.Equal(CellValue.Empty, RecordBlank.Nothing.Value);
            Assert.Null(RecordBlank.Nothing.Words);
            Assert.Same(RecordBlank.Nothing, Setting.BlankOf(_ => CellValue.Empty));
            Assert.Same(RecordBlank.Nothing, new RecordSetting(Density, _ => null).BlankOf(_ => CellValue.Empty));
            Assert.Same(RecordBlank.Nothing, new RecordSetting(Fixed).BlankOf(_ => CellValue.Empty));
        }

        [Fact]
        public void A_setting_requires_a_row_and_a_fixed_row_refuses_a_blank_rule()
        {
            Assert.Throws<ArgumentNullException>("row", () => new RecordSetting(null));
            Assert.Throws<ArgumentException>("blank", () => new RecordSetting(Fixed, _ => RecordBlank.Nothing));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("  ")]
        public void A_topic_names_the_missing_text(string missing)
        {
            var rows = new[] { Setting };
            Assert.Throws<ArgumentException>("id", () => new RecordTopic(missing, "Project", "Ducts", Icon, rows));
            Assert.Throws<ArgumentException>("group", () => new RecordTopic("d", missing, "Ducts", Icon, rows));
            Assert.Throws<ArgumentException>("title", () => new RecordTopic("d", "Project", missing, Icon, rows));
            Assert.Throws<ArgumentException>("icon", () => new RecordTopic("d", "Project", "Ducts", new[] { Icon[0], missing }, rows));
        }

        [Fact]
        public void A_topic_needs_shapes_and_distinct_non_null_rows()
        {
            RecordTopic Make(string[] icon, params RecordSetting[] rows) => new RecordTopic("d", "Project", "Ducts", icon, rows);
            Assert.Throws<ArgumentException>("icon", () => Make(null, Setting));
            Assert.Throws<ArgumentException>("icon", () => Make(Array.Empty<string>(), Setting));
            Assert.Throws<ArgumentException>("settings", () => Make(Icon, null));
            Assert.Throws<ArgumentException>("settings", () => Make(Icon));
            Assert.Throws<ArgumentException>("settings", () => Make(Icon, Setting, null));
            var duplicate = new RecordSetting(RecordRow.Column("air density", null));
            Assert.Throws<ArgumentException>("settings", () => Make(Icon, Setting, duplicate));
        }
    }
}

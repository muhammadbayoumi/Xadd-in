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
        private static readonly string[] Icon = { "path M3 6h18", "circle 12 12 1" };
        private static readonly RecordRow Density = RecordRow.Column("Air density", "Typed or usual");
        private static readonly RecordRow Width = RecordRow.Fixed("Width", "400", "mm", null);

        [Fact]
        public void A_topic_keeps_column_and_fixed_rows_in_order_with_their_ids()
        {
            var topic = new RecordTopic("ducts", "Project", "Ducts", Icon,
                new[] { new RecordSetting(Density), new RecordSetting(Width) });

            Assert.Equal("ducts", topic.Id);
            Assert.Equal("Project", topic.Group);
            Assert.Equal("Ducts", topic.Title);
            Assert.Collection(topic.Settings,
                first => { Assert.Same(Density, first.Row); Assert.Equal("Air density", first.Id); },
                second => { Assert.Same(Width, second.Row); Assert.Equal("Width", second.Id); });
        }

        [Fact]
        public void A_blank_can_follow_another_header()
        {
            var answer = new RecordBlank(CellValue.FromNumber(75));
            Func<string, CellValue> values = header => header == "Width" ? answer.Value : CellValue.Empty;
            var height = new RecordSetting(RecordRow.Column("Height", null), read =>
            {
                Assert.Same(values, read);
                return read("Width").Equals(answer.Value) ? answer : null;
            });

            Assert.Same(answer, height.BlankOf(values));
        }

        [Fact]
        public void A_missing_function_or_null_answer_gives_nothing()
        {
            Assert.Same(RecordBlank.Nothing, new RecordSetting(Density).BlankOf(_ => CellValue.Empty));
            Assert.Same(RecordBlank.Nothing, new RecordSetting(Density, _ => null).BlankOf(_ => CellValue.Empty));
            Assert.Equal(CellValue.Empty, RecordBlank.Nothing.Value);
            Assert.Null(RecordBlank.Nothing.Words);
        }

        [Fact]
        public void A_blank_can_give_one_number()
        {
            var blank = new RecordBlank(CellValue.FromNumber(75));
            Assert.Equal(CellValue.FromNumber(75), blank.Value);
            Assert.Null(blank.Words);
        }

        [Fact]
        public void A_blank_can_give_words_without_a_value()
        {
            var blank = new RecordBlank(CellValue.Empty, "Typed or usual");
            Assert.Equal(CellValue.Empty, blank.Value);
            Assert.Equal("Typed or usual", blank.Words);
        }

        [Fact]
        public void Words_cannot_be_spaces() =>
            Assert.Throws<ArgumentException>("words", () => new RecordBlank(CellValue.Empty, "   "));

        [Fact]
        public void A_setting_needs_a_row() =>
            Assert.Throws<ArgumentNullException>("row", () => new RecordSetting(null));

        [Fact]
        public void A_fixed_row_cannot_have_a_blank_function() =>
            Assert.Throws<ArgumentException>("blank", () => new RecordSetting(Width, _ => null));

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("  ")]
        public void Each_topic_text_and_shape_is_required(string missing)
        {
            var rows = new[] { new RecordSetting(Density) };
            Assert.Throws<ArgumentException>("id", () => new RecordTopic(missing, "Project", "Ducts", Icon, rows));
            Assert.Throws<ArgumentException>("group", () => new RecordTopic("ducts", missing, "Ducts", Icon, rows));
            Assert.Throws<ArgumentException>("title", () => new RecordTopic("ducts", "Project", missing, Icon, rows));
            Assert.Throws<ArgumentException>("icon", () => new RecordTopic("ducts", "Project", "Ducts", new[] { Icon[0], missing }, rows));
        }

        [Fact]
        public void A_topic_needs_shapes_and_settings()
        {
            var rows = new[] { new RecordSetting(Density) };
            Assert.Throws<ArgumentException>("icon", () => new RecordTopic("ducts", "Project", "Ducts", null, rows));
            Assert.Throws<ArgumentException>("icon", () => new RecordTopic("ducts", "Project", "Ducts", Array.Empty<string>(), rows));
            Assert.Throws<ArgumentException>("settings", () => new RecordTopic("ducts", "Project", "Ducts", Icon, (IEnumerable<RecordSetting>)null));
            Assert.Throws<ArgumentException>("settings", () => new RecordTopic("ducts", "Project", "Ducts", Icon, Array.Empty<RecordSetting>()));
            Assert.Throws<ArgumentException>("settings", () => new RecordTopic("ducts", "Project", "Ducts", Icon, new[] { rows[0], null }));
        }

        [Fact]
        public void Setting_ids_are_unique_ignoring_case()
        {
            var rows = new[] { new RecordSetting(Density), new RecordSetting(RecordRow.Column("air density", null)) };
            Assert.Throws<ArgumentException>("settings", () => new RecordTopic("ducts", "Project", "Ducts", Icon, rows));
        }

        [Fact]
        public void Both_lists_are_read_only_copies()
        {
            var shapes = new List<string>(Icon);
            var setting = new RecordSetting(Density);
            var rows = new List<RecordSetting> { setting };
            var topic = new RecordTopic("ducts", "Project", "Ducts", shapes, rows);
            shapes.Clear();
            rows.Clear();

            Assert.Equal(Icon, topic.Icon);
            Assert.Same(setting, Assert.Single(topic.Settings));
            Assert.True(Assert.IsAssignableFrom<IList<string>>(topic.Icon).IsReadOnly);
            Assert.True(Assert.IsAssignableFrom<IList<RecordSetting>>(topic.Settings).IsReadOnly);
        }
    }
}

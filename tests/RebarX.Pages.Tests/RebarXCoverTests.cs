using System.Globalization;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using mbi.rebarx.core;
using mbi.rebarx.pages;
using Xunit;

namespace RebarX.Pages.Tests
{
    public class RebarXCoverTests
    {
        [Theory]
        [InlineData(1, "M")]
        [InlineData(2, "MB")]
        [InlineData(3, "MBI")]
        public void DetailMarksInOneDrawing(int count, string expected)
        {
            Assert.Equal(expected, string.Concat(Enumerable.Range(0, count).Select(RebarXCover.DetailMark)));
            Assert.Equal("M", RebarXCover.DetailMark(0));
        }

        [Fact]
        public void Only_the_complete_cover_topic_in_drawing_order_gets_the_guide()
        {
            var topics = RebarXSettingsTopics.Of();
            var topic = Assert.Single(topics, t => t.Cover != null);
            Assert.Equal("cover", topic.Id);
            Assert.Equal(new[] { "Cover", "Bottom cover", "Minimum clear spacing", "Lap clear spacing" },
                topic.Settings.Select(s => s.Row.Header));
            Assert.Equal("Side cover", topic.Settings[0].Name);
            Assert.Null(RebarXCover.For(topic.Settings.Take(3).ToArray()));
            Assert.Null(RebarXCover.For(topic.Settings.Reverse().ToArray()));
            var changed = topic.Settings.ToArray();
            changed[3] = topics.Single(t => t.Id == "laps").Settings[0];
            Assert.Null(RebarXCover.For(changed));
        }

        [Fact]
        public void Case_16_keeps_the_projected_steel_and_the_source_end_of_the_cage()
        {
            var guide = RebarXSettingsTopics.Of().Single(t => t.Id == "cover").Cover;
            Assert.Equal(1000, guide.Side.Diameter);
            Assert.Equal(13, guide.Side.Count);
            Assert.Equal(new[] { "13 H32 bars", "H12 spiral", "H20 ring" }, guide.Side.Steel);
            Assert.Equal("M", guide.Side.Mark);
            Assert.Equal(33, guide.Toe.Count);
            Assert.Equal(9, guide.Toe.Count(p => p.Dash == "1.588 1.058"));
            Assert.EndsWith("L544.628 147.376", guide.Toe[18].Data);
            Assert.Equal("M508.128 124.876L542.128 124.876", guide.Toe[19].Data);
            var bars = guide.Toe.Skip(20).ToArray();
            Assert.Equal(guide.Side.Count, bars.Length);
            Assert.All(bars, bar =>
            {
                Assert.Equal(".62", bar.Width);
                Assert.EndsWith(" 147.376", bar.Data);
            });
        }
    }

    public sealed partial class RebarXProductPagesTests
    {
        [Theory]
        [InlineData(".", ",")]
        [InlineData(",", ".")]
        public void Cover_uses_the_windows_number_format_and_live_settings_rows(string point, string group)
        {
            Open();
            var format = new NumberFormatInfo { NumberDecimalSeparator = point, NumberGroupSeparator = group };
            using var talk = SettingsWindow(out var sent, out _, separators: format);
            var message = sent.Last(m => m.StartsWith("{\"t\":\"record\""));
            using var reader = JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(message), XmlDictionaryReaderQuotas.Max);
            var record = XElement.Load(reader);
            Assert.Null(record.Element("preview"));
            Assert.Null(record.Element("cover"));
            var topic = Assert.Single(record.Element("topics").Elements(), t => t.Element("cover") != null);
            Assert.Equal("cover", (string)topic.Element("id"));
            var cover = topic.Element("cover");
            Assert.Null(cover.Element("topic"));
            Assert.Null(cover.Element("columns"));
            Assert.Equal(point, (string)cover.Element("side").Element("decimal"));
            Assert.Equal((int)PilePreferences.DefaultBottomCover, (int)cover.Element("bottomDefault"));
            Assert.Equal("Detail M · Bottom cover", (string)cover.Element("bottom").Element("title"));
            Assert.Equal(33, cover.Element("toe").Elements().Count());
            var rows = topic.Element("rows").Elements().ToArray();
            Assert.Equal("Cover", (string)rows[0].Element("column"));
            Assert.Equal("Side cover", (string)rows[0].Element("name"));
            Assert.All(rows.Take(3), row => Assert.Equal("mm", (string)row.Element("unit")));
            Assert.Equal("list", (string)rows[3].Element("control"));
        }
    }
}

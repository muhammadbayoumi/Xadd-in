using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.pages;
using mbi.rebarx.ui;
using mbi.window.pages;
using Xunit;

namespace RebarX.Pages.Tests
{
    public class RebarXHeadTests
    {
        [Fact]
        public void Only_the_complete_head_topic_with_the_projection_unit_gets_the_elevation()
        {
            var topic = Assert.Single(RebarXSettingsTopics.Of(), t => t.Head != null);
            Assert.Equal("head", topic.Id);
            Assert.Null(topic.Cover);
            Assert.Null(topic.Laps);
            Assert.Equal(new[] { "Bar projection", "Embedment", "Spiral and rings 75 mm from head",
                "Spiral into the pile cap", "Spiral height in the pile cap" }, topic.Settings.Select(s => s.Id));
            Assert.Equal(new[] { "Bar projection", "Embedment", "First spiral and ring",
                "Extend spiral into cap", "Spiral height in cap" }, topic.Settings.Select(s => s.Name));
            Assert.Equal("Bar projection unit", topic.Settings[0].Row.UnitHeader);
            Assert.Null(RebarXHead.For(topic.Settings.Take(4).ToArray()));
            var changed = topic.Settings.ToArray();
            (changed[2], changed[3]) = (changed[3], changed[2]);
            Assert.Null(RebarXHead.For(changed));
            changed = topic.Settings.ToArray();
            changed[0] = new RecordSetting(RecordRow.Column("Bar projection", null));
            Assert.Null(RebarXHead.For(changed));
        }

        [Fact]
        public void Starting_values_and_blank_rules_remain_distinct()
        {
            var topic = RebarXSettingsTopics.Of().Single(t => t.Id == "head");
            var start = RebarXTables.StartingSettingsRow();
            var rows = topic.Settings;
            Assert.Equal(PilePreferences.DefaultProjection, start[rows[0].Id].Number);
            Assert.Equal("d", start[rows[0].Row.UnitHeader].Text);
            Assert.Equal(PilePreferences.DefaultEmbedment, start[rows[1].Id].Number);
            Assert.Equal(PilePreferences.DefaultTransverseBelowHead, start[rows[2].Id].Boolean);
            Assert.False(start[rows[3].Id].Boolean);
            Assert.True(start[rows[4].Id].IsBlank);
            var blanks = rows.Select(s => s.BlankOf(_ => CellValue.Empty)).ToArray();
            Assert.Equal("Development length (Ld)", blanks[0].Words);
            Assert.Equal(CellValue.FromNumber(0), blanks[1].Value);
            Assert.Equal(start[rows[2].Id], blanks[2].Value);
            Assert.Equal(start[rows[3].Id], blanks[3].Value);
            Assert.Equal((int)PilePreferences.FirstTransverseBelowHead, topic.Head.Setback);
            Assert.Equal(topic.Head.Setback + " mm below bar ends", blanks[4].Words);
        }
    }

    public sealed partial class RebarXProductPagesTests
    {
        [Fact]
        public void Head_elevation_follows_the_live_unit_and_preserves_height_while_the_extension_is_off()
        {
            Open(null);
            var pending = new Queue<Action>();
            var format = new NumberFormatInfo { NumberDecimalSeparator = ",", NumberGroupSeparator = "." };
            using var talk = SettingsWindow(out var sent, out _, pending, format);
            XElement[] ReadRows()
            {
                while (pending.Count > 0) pending.Dequeue()();
                string message = sent.Last(m => m.StartsWith("{\"t\":\"record\""));
                using var reader = JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(message), XmlDictionaryReaderQuotas.Max);
                var record = XElement.Load(reader);
                Assert.Null(record.Element("head"));
                var topic = Assert.Single(record.Element("topics").Elements(), t => t.Element("head") != null);
                Assert.Equal("head", (string)topic.Element("id"));
                var guide = topic.Element("head");
                Assert.Null(guide.Element("mark"));
                Assert.Equal(",", (string)guide.Element("decimal"));
                Assert.Equal(75, (int)guide.Element("setback"));
                Assert.Equal(new[] { "d", "mm" }, guide.Element("units").Elements().Select(u => u.Value));
                Assert.Equal(new[] { "Diameters", "Millimetres" }, guide.Element("unitNames").Elements().Select(u => u.Value));
                Assert.Equal(25, (int)guide.Element("exampleDiameter"));
                Assert.Contains("{d}", guide.Element("example").Value);
                Assert.Equal("No projection", guide.Element("flush").Value);
                Assert.Equal(new[] { "Projection & embedment", "Spiral & rings" }, guide.Element("headings").Elements().Select(t => t.Value));
                return topic.Element("rows").Elements().ToArray();
            }

            var rows = ReadRows();
            Assert.Equal(new[] { "text", "text", "box", "box", "text" }, rows.Select(r => (string)r.Element("control")));
            Assert.Equal(new[] { "d", "mm", null, null, "mm" }, rows.Select(r => (string)r.Element("unit")));
            Assert.Equal(new[] { "Development length (Ld)", "0 mm", "On", "Off", "75 mm below bar ends" },
                rows.Select(r => (string)r.Element("blank")));
            Assert.Equal("Bar projection unit", (string)rows[0].Element("unitColumn"));

            Change("Settings", "Bar projection unit", CellValue.FromText("mm"));
            Change("Settings", "Bar projection", CellValue.FromNumber(900));
            Change("Settings", "Spiral into the pile cap", CellValue.FromBoolean(true));
            Change("Settings", "Spiral height in the pile cap", CellValue.FromNumber(650.5));
            var enabled = ReadRows();
            Assert.Equal("mm", (string)enabled[0].Element("unit"));
            Assert.True((bool)enabled[3].Element("own"));
            Assert.True((bool)enabled[4].Element("own"));

            Change("Settings", "Spiral into the pile cap", CellValue.FromBoolean(false));
            Change("Settings", "Bar projection", CellValue.Empty);
            Change("Settings", "Bar projection unit", CellValue.Empty);
            var cleared = ReadRows();
            Assert.Equal("d", (string)cleared[0].Element("unit"));
            Assert.False((bool)cleared[0].Element("own"));
            Assert.False((bool)cleared[3].Element("own"));
            Assert.Equal(CellValue.FromNumber(650.5), _project.Edits.Current.Tables["Settings"].Rows.Single()["Spiral height in the pile cap"]);
        }
    }
}

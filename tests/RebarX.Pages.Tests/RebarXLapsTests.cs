using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.pages;
using mbi.rebarx.ui;
using Xunit;

namespace RebarX.Pages.Tests
{
    public class RebarXLapsTests
    {
        [Fact]
        public void Guide_requires_the_three_laps_stagger_and_fixed_minimum_in_order()
        {
            var topics = RebarXSettingsTopics.Of();
            var topic = Assert.Single(topics, t => t.Laps != null);
            Assert.Equal("laps", topic.Id);
            Assert.Null(topic.Cover);
            Assert.Equal(new[] { "Longitudinal lap", "Spiral lap", "Ring lap", "Stagger of the laps in a bundle", "Minimum lap" },
                topic.Settings.Select(s => s.Id));
            Assert.Equal("Bundle lap stagger", topic.Settings[3].Name);
            Assert.Equal(new[] { "1.3 laps", "One lap" }, topic.Laps.Stagger);
            Assert.Equal(topic.Laps.Stagger[0], topic.Settings[3].BlankOf(_ => CellValue.Empty).Value.Text);
            Assert.Equal((int)PilePreferences.LargeBarFrom, topic.Laps.Threshold);
            Assert.Equal("M", topic.Laps.Mark);
            Assert.Null(RebarXLaps.For(topic.Settings.Take(4).ToArray()));
            var wrong = topic.Settings.ToArray();
            (wrong[0], wrong[1]) = (wrong[1], wrong[0]);
            Assert.Null(RebarXLaps.For(wrong));
            wrong = topic.Settings.ToArray();
            wrong[4] = topics.Single(t => t.Id == "materials").Settings.First(s => s.Row.IsFixed);
            Assert.Null(RebarXLaps.For(wrong));
        }

        [Theory]
        [InlineData("B500B", null)]
        [InlineData(null, null)]
        [InlineData("420", "C60/75")]
        [InlineData("B500C", "C40")]
        [InlineData("unknown", "unread")]
        public void Guide_reads_the_same_grade_rules_as_the_three_blank_rows(string steel, string concrete)
        {
            var topic = RebarXSettingsTopics.Of().Single(t => t.Id == "laps");
            CellValue Cell(string header)
            {
                string text = header == "Steel grade" ? steel : header == "Concrete grade" ? concrete : null;
                return text == null ? CellValue.Empty : CellValue.FromText(text);
            }

            var grades = new LapGrades(steel, concrete);
            var defaults = topic.Laps.DefaultsOf(Cell, NumberFormatInfo.InvariantInfo);
            var roles = new[] { BarRole.Longitudinal, BarRole.Spiral, BarRole.Ring };
            for (int i = 0; i < roles.Length; i++)
            {
                var range = defaults.Lengths[i];
                Assert.Equal(grades.LapInBars(roles[i], topic.Laps.Threshold - 1), (double)range.Small);
                if (roles[i] == BarRole.Ring) Assert.Null(range.Large);
                else Assert.Equal(grades.LapInBars(roles[i], topic.Laps.Threshold), (double)range.Large.Value);
                string blank = topic.Settings[i].BlankOf(Cell).Words;
                Assert.Contains(range.Small + "d", blank);
                if (range.Large.HasValue) Assert.Contains(range.Large.Value + "d", blank);
            }
        }
    }

    public sealed partial class RebarXProductPagesTests
    {
        [Fact]
        public void Laps_keep_the_typed_override_while_the_grade_defaults_change_then_clear_to_the_new_values()
        {
            Open(null);
            var pending = new Queue<Action>();
            var format = new NumberFormatInfo { NumberDecimalSeparator = ",", NumberGroupSeparator = "." };
            using var talk = SettingsWindow(out var sent, out _, pending, format);
            XElement ReadTopic()
            {
                while (pending.Count > 0) pending.Dequeue()();
                string message = sent.Last(m => m.StartsWith("{\"t\":\"record\""));
                using var reader = JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(message), XmlDictionaryReaderQuotas.Max);
                var record = XElement.Load(reader);
                Assert.Null(record.Element("laps"));
                return Assert.Single(record.Element("topics").Elements(), t => t.Element("laps") != null);
            }

            var initial = ReadTopic();
            Assert.Equal("laps", (string)initial.Element("id"));
            var guide = initial.Element("laps");
            Assert.Equal(",", (string)guide.Element("decimal"));
            Assert.Equal("Concrete 30 MPa · Steel 500 MPa", (string)guide.Element("materials"));
            Assert.Equal(20, (int)guide.Element("threshold"));
            var defaults = guide.Element("defaults").Elements().ToArray();
            Assert.Equal(new[] { 65, 65, 65 }, defaults.Select(d => (int)d.Element("small")));
            Assert.Equal(new int?[] { 81, 81, null }, defaults.Select(d => (int?)d.Element("large")));
            var rows = initial.Element("rows").Elements().ToArray();
            Assert.All(rows.Take(3), row =>
            {
                Assert.Equal("d", (string)row.Element("unit"));
                Assert.Equal("text", (string)row.Element("control"));
                Assert.False((bool)row.Element("own"));
            });
            Assert.Equal("list", (string)rows[3].Element("control"));
            Assert.Equal("Stagger of the laps in a bundle", (string)rows[3].Element("column"));
            Assert.Equal("Bundle lap stagger", (string)rows[3].Element("name"));
            Assert.Equal("1.3 laps", (string)rows[3].Element("blank"));
            Assert.Equal("words", (string)rows[4].Element("control"));
            Assert.Null(rows[4].Element("column"));
            Assert.Equal("300", (string)rows[4].Element("value"));
            Assert.Equal("mm", (string)rows[4].Element("unit"));

            Change("Settings", "Longitudinal lap", CellValue.FromNumber(54.5));
            Change("Settings", "Steel grade", CellValue.Empty);
            Change("Settings", "Concrete grade", CellValue.FromText("C40/50"));
            var changed = ReadTopic();
            Assert.Equal("Concrete 40 MPa · Steel 420 MPa", (string)changed.Element("laps").Element("materials"));
            var automatic = changed.Element("laps").Element("defaults").Elements().First();
            Assert.Equal(42, (int)automatic.Element("small"));
            Assert.Equal(51, (int)automatic.Element("large"));
            var first = changed.Element("rows").Elements().First();
            Assert.True((bool)first.Element("own"));
            Assert.Equal("42d to 19 mm, 51d from 20 mm", (string)first.Element("blank"));
            CellValue Stored() => _project.Edits.Current.Tables[RebarXTables.Settings.TableId].Rows.Single()["Longitudinal lap"];
            Assert.Equal(CellValue.FromNumber(54.5), Stored());

            Change("Settings", "Longitudinal lap", CellValue.Empty);
            var cleared = ReadTopic().Element("rows").Elements().First();
            Assert.False((bool)cleared.Element("own"));
            Assert.Equal((string)first.Element("blank"), (string)cleared.Element("blank"));
            Assert.True(Stored().IsBlank);
        }
    }
}

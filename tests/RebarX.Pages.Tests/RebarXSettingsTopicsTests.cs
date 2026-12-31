using System;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.pages;
using mbi.rebarx.ui;
using mbi.window.pages;
using Xunit;
using static mbi.rebarx.core.PileTables;
using static mbi.rebarx.pages.RebarXSettingsTopics;
using static mbi.rebarx.ui.RebarXSettings;

namespace RebarX.Pages.Tests
{
    public class RebarXSettingsTopicsTests
    {
        private static string Header(string column) => RebarXTables.HeaderOf(Settings, column);

        [Fact]
        public void Every_column_once_including_the_projection_unit()
        {
            var topics = Of();
            var rows = topics.SelectMany(t => t.Settings).Select(s => s.Row).ToArray();
            var headers = rows.SelectMany(r => new[] { r.Header, r.UnitHeader })
                .Concat(topics.Select(t => t.Choices?.Header));
            string[] hidden = { "Drawing number prefix", "Document type", "Drawing title", "Scale" };
            Assert.All(hidden, h => Assert.NotNull(RebarXTables.Settings.FindColumn(h)));
            Assert.Equal(RebarXTables.Settings.Columns.Select(c => c.Header).Except(hidden).OrderBy(h => h),
                headers.Where(h => h != null).OrderBy(h => h));
            Assert.Equal(Header(ProjectionUnit), rows.Single(r => r.Header == Header(Projection)).UnitHeader);
        }

        [Fact]
        public void Fixed_rows_belong_to_materials_and_laps()
        {
            Assert.Equal(new[] { ("materials", DensityLabel), ("materials", MassLabel), ("laps", MinimumLapLabel) },
                Of().SelectMany(t => t.Settings.Where(s => s.Row.IsFixed).Select(s => (t.Id, s.Id))));
        }

        [Fact]
        public void Each_section_row_is_shown_once()
        {
            var rows = Of().SelectMany(t => t.Settings).Select(s => s.Row).ToArray();
            foreach (var row in Sections.SelectMany(section => section.Rows))
                Assert.Single(rows, r => (r.Header ?? r.Label) == (row.Header ?? row.Label) && r.Source == row.Source);
            Assert.Null(Assert.Single(rows, r => r.Header == RebarXTables.LegalOwnerSpec.Header).Source);
        }

        [Fact]
        public void Groups_topics_and_rows_follow_the_design()
        {
            var topics = Of();
            var groups = topics.Select(t => t.Group).Distinct().ToList();
            Assert.Equal(4, groups.Count);
            int index = 0;
            void Check(int group, string id, params string[] columns)
            {
                var headers = columns.Where(c => !RebarXTables.IsLeftOut(Settings, c)).Select(Header).ToArray();
                if (headers.Length == 0) return;
                var topic = topics[index++];
                Assert.Equal(groups[group], topic.Group);
                Assert.Equal(id, topic.Id);
                Assert.Equal(headers, topic.Settings.Take(headers.Length).Select(s => s.Row.Header));
                Assert.All(topic.Settings.Skip(headers.Length), s => Assert.True(s.Row.IsFixed));
            }

            Check(0, "codes", DetailingReference, BarShapeReference, RoundAsCode);
            Check(0, "materials", ConcreteGrade, SteelGrade, RebarXTables.BarSizes, MaxAggregateSize);
            var warnings = topics[index++];
            Assert.Equal("warnings", warnings.Id);
            Assert.Equal(groups[0], warnings.Group);
            Assert.Equal(Header(RebarXTables.WarningChoices), warnings.Choices.Header);
            Assert.Empty(warnings.Settings);
            Check(1, "cover", Cover, BottomCover, MinClearSpacing, LapClearSpacing);
            Check(1, "laps", LapLongitudinal, LapSpiral, LapRing, BundleLapStagger);
            Check(1, "head", Projection, Embedment, TransverseBelowHead, SpiralIntoCap, SpiralIntoCapLength);
            Check(1, "concrete", Slump, ConcreteMethod, ConcreteTests, OverCasting, PositionTolerance,
                VerticalityTolerance, CslTubeDiameter, CslAboveCutOff);
            Check(2, "zones", BarPastSizeChange, AddedBarsStart, BarsPastZoneChange, BarsPastZoneChangeLength);
            Check(2, "ties", SpiralEndTurns, RingDistribution, SpacerFewest, SpacerSpacing);
            Check(2, "joints", SpiralAtCageJoint, MaxLiftedCageLength);
            Check(2, "stock", StockLength, FullStockBars);
            Check(3, "title", RebarXTables.ProjectName, RebarXTables.LegalOwner, RebarXTables.DrawnBy,
                RebarXTables.CheckedBy, RebarXTables.ApprovedBy);
            Check(3, "notes", KeyPlanPiles, CageSections, LapSections, ZoneLengths, VaryingLevels, TestPileTitle,
                SettingOutPiles, CoordinateGrid, RebarXTables.Notes);
            Assert.Equal(topics.Count, index);
        }

        [Fact]
        public void Each_icon_is_one_path()
        {
            var topics = Of();
            Assert.Equal(13, topics.Count);
            Assert.All(topics, t => Assert.StartsWith("path M", Assert.Single(t.Icon)));
        }

        [Fact]
        public void Settings_use_their_blank_rules()
        {
            var settings = Of().SelectMany(t => t.Settings).ToArray();
            Assert.NotEmpty(settings);
            foreach (var setting in settings)
            {
                var expected = RebarXSettingsBlanks.Of(setting.Row.Header)?.Invoke(_ => CellValue.Empty) ?? RecordBlank.Nothing;
                var actual = setting.BlankOf(_ => CellValue.Empty);
                Assert.Equal(expected.Value, actual.Value);
                Assert.Equal(expected.Words, actual.Words);
            }
        }

#if NETFRAMEWORK
        [Fact]
        public void Release_omits_empty_topics_and_unread_rows()
        {
            var domain = AppDomain.CreateDomain("Release topics", null, AppDomain.CurrentDomain.SetupInformation);
            try { domain.DoCallBack(Release); }
            finally { AppDomain.Unload(domain); }
        }

        private static void Release()
        {
            AppContext.SetSwitch(RebarXTables.UnreadInputsSwitch, false);
            var topics = Of();
            Assert.DoesNotContain(topics, t => t.Id == "concrete");
            Assert.Equal(new[] { "Key plan piles", "Cage sections", "Lap sections", "Zone lengths", "Levels where cut-offs differ", "Project notes" },
                topics.Single(t => t.Id == "notes").Settings.Select(s => s.Row.Header));
            Assert.Equal(2, topics.Single(t => t.Id == "ties").Settings.Count);
            var tests = new RebarXSettingsTopicsTests();
            tests.Every_column_once_including_the_projection_unit();
            tests.Groups_topics_and_rows_follow_the_design();
            tests.Each_section_row_is_shown_once();
        }
#endif
    }
}

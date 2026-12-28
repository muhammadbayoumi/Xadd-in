using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using mbi.rebarx.core;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// The names and numbers that leave the core (#298 item 10). These are the tables and columns that the workbook
    /// holds and that every issue cites, each option's numbers, and each rule's id. Each is pinned to its value on main
    /// 15fb382, the value the records on #231 use. RebarX's table definitions (#310, R1) and its BBS sheet (R3) are built
    /// on them, so a change fails here first. Otherwise it would rename a header in a user's workbook, move a blank option
    /// cell to another choice, or give an issue another rule's id.
    /// </summary>
    public class ContractTests
    {
        [Fact]
        public void Every_table_and_column_name_is_pinned()
        {
            var pinned = new Dictionary<string, string>
            {
                { "Settings", "Settings" },
                { "Types", "PileTypes" },
                { "Longitudinal", "LongitudinalZones" },
                { "Spiral", "SpiralZones" },
                { "Rings", "RingZones" },
                { "Piles", "Piles" },
                { "Caps", "PileCaps" },
                { "StockLength", "StockLength" },
                { "LapLongitudinal", "LapLongitudinal" },
                { "LapSpiral", "LapSpiral" },
                { "LapRing", "LapRing" },
                { "MinClearSpacing", "MinClearSpacing" },
                { "MaxAggregateSize", "MaxAggregateSize" },
                { "ShowLapSections", "ShowLapSections" },
                { "SectionProfile", "SectionProfile" },
                { "SectionPileDiameter", "SectionPileDiameter" },
                { "SectionCover", "SectionCover" },
                { "SectionCounts", "SectionCounts" },
                { "SectionMainLeader", "SectionMainLeader" },
                { "SectionSpiralLeader", "SectionSpiralLeader" },
                { "SectionRingLeader", "SectionRingLeader" },
                { "SectionSpiralDetail", "SectionSpiralDetail" },
                { "SectionSpiralDiameter", "SectionSpiralDiameter" },
                { "SectionPitch", "SectionPitch" },
                { "SectionStock", "SectionStock" },
                { "SectionLap", "SectionLap" },
                { "SectionCuts", "SectionCuts" },
                { "SectionEndTurns", "SectionEndTurns" },
                { "SectionRingDetail", "SectionRingDetail" },
                { "SectionRingDimensions", "SectionRingDimensions" },
                { "SectionRingText", "SectionRingText" },
                { "ElevationProfile", "ElevationProfile" },
                { "RingLabels", "RingLabels" },
                { "ElevationMainLeader", "ElevationMainLeader" },
                { "ElevationBundles", "ElevationBundles" },
                { "ElevationSpiralLeader", "ElevationSpiralLeader" },
                { "ElevationRingLeader", "ElevationRingLeader" },
                { "BarPastSizeChange", "BarPastSizeChange" },
                { "AddedBarsStart", "AddedBarsStart" },
                { "BarsPastZoneChange", "BarsPastZoneChange" },
                { "BarsPastZoneChangeLength", "BarsPastZoneChangeLength" },
                { "BundleLapStagger", "BundleLapStagger" },
                { "MaxLiftedCageLength", "MaxLiftedCageLength" },
                { "SpiralAtCageJoint", "SpiralAtCageJoint" },
                { "FullStockBars", "FullStockBars" },
                { "DetailingReference", "DetailingReference" },
                { "LapClearSpacing", "LapClearSpacing" },
                { "RingDistribution", "RingDistribution" },
                { "SpiralEndTurns", "SpiralEndTurns" },
                { "TransverseBelowHead", "TransverseBelowHead" },
                { "RoundAsCode", "RoundAsCode" },
                { "BarShapeReference", "BarShapeReference" },
                { "KeyPlanPiles", "KeyPlanPiles" },
                { "Type", "Type" },
                { "Diameter", "Diameter" },
                { "Cover", "Cover" },
                { "BottomCover", "BottomCover" },
                { "CageLength", "CageLength" },
                { "PileCount", "PileCount" },
                { "From", "From" },
                { "To", "To" },
                { "Count", "Count" },
                { "BarsPerBundle", "BarsPerBundle" },
                { "Bar", "Bar" },
                { "Pitch", "Pitch" },
                { "SpiralIntoCap", "SpiralIntoCap" },
                { "SpiralIntoCapLength", "SpiralIntoCapLength" },
                { "Projection", "Projection" },
                { "ProjectionUnit", "ProjectionUnit" },
                { "Spacing", "Spacing" },
                { "Pile", "Pile" },
                { "X", "X" },
                { "Y", "Y" },
                { "CutOff", "CutOff" },
                { "Toe", "Toe" },
                { "OnKeyPlan", "OnKeyPlan" },
                { "Cap", "Cap" },
                { "Thickness", "Thickness" },
                { "Embedment", "Embedment" },
                { "CslTubeDiameter", "CslTubeDiameter" },
                { "CslAboveCutOff", "CslAboveCutOff" },
                { "SpacerFewest", "SpacerFewest" },
                { "SpacerSpacing", "SpacerSpacing" },
                { "OverCasting", "OverCasting" },
                { "PositionTolerance", "PositionTolerance" },
                { "VerticalityTolerance", "VerticalityTolerance" },
                { "ConcreteGrade", "ConcreteGrade" },
                { "Slump", "Slump" },
                { "ConcreteMethod", "ConcreteMethod" },
                { "ConcreteTests", "ConcreteTests" },
                { "SteelGrade", "SteelGrade" },
                { "ProjectName", "Project" },
                { "TestPileTitle", "TestPileTitle" },
                { "SettingOutPiles", "SettingOutPiles" },
                { "CoordinateGrid", "CoordinateGrid" },
                { "CslTubes", "CslTubes" },
                { "TestPile", "TestPile" },
                { "Platform", "Platform" },
                { "Parties", "Parties" },
                { "Revisions", "Revisions" },
                { "References", "References" },
                { "Role", "Role" },
                { "Name", "Name" },
                { "ArabicName", "ArabicName" },
                { "Address", "Address" },
                { "Rev", "Rev" },
                { "Date", "Date" },
                { "Description", "Description" },
                { "By", "By" },
                { "Checked", "Checked" },
                { "Approved", "Approved" },
                { "Document", "Document" },
            };

            Assert.Equal(Show(pinned), Show(Constants(typeof(PileTables))));
        }

        [Fact]
        public void Every_rule_id_is_pinned()
        {
            var pinned = new Dictionary<string, string>
            {
                { "ValueImpossible", "V-01" },
                { "TypeWithoutMark", "V-02" },
                { "TypeMarkRepeated", "V-03" },
                { "UnknownType", "V-04" },
                { "TypeMarkTooLong", "V-05" },
                { "ZonesDoNotCover", "Z-01" },
                { "NoZones", "Z-02" },
                { "BundleChange", "Z-03" },
                { "BarsContinue", "Z-04" },
                { "EmptyRingZone", "Z-05" },
                { "TransverseAboveToe", "Z-06" },
                { "SpiralPitchRounded", "Z-07" },
                { "TransverseAtHead", "Z-11" },
                { "EmptySpiralZone", "Z-08" },
                { "RingGapsDiffer", "Z-09" },
                { "BarsOutsideZone", "Z-10" },
                { "RingLapRounded", "K-17" },
                { "NoRoom", "F-01" },
                { "LapTooLong", "K-01" },
                { "RingLongerThanStock", "K-02" },
                { "LapTooShort", "K-03" },
                { "LastBarHalfLap", "K-04" },
                { "LapOnLap", "K-05" },
                { "RunOverStock", "K-06" },
                { "SteelGradeUnknown", "K-07" },
                { "ConcreteGradeUnusable", "K-08" },
                { "ConcreteGradeAsCube", "K-09" },
                { "BundleLapShort", "K-10" },
                { "CageSplitByStock", "K-11" },
                { "CageOverLimit", "K-12" },
                { "AutomaticProjection", "K-13" },
                { "BundleStaggerShort", "K-14" },
                { "BundleLapsLevel", "K-15" },
                { "SpiralLapPastJoint", "K-16" },
                { "CageShorterThanDiameter", "V-06" },
                { "ProjectNameTooLong", "V-07" },
                { "ClearSpacing", "S-01" },
                { "DetailingBarCount", "D-01" },
                { "DetailingLeastSteel", "D-02" },
                { "DetailingTopLength", "D-03" },
                { "DetailingTieSize", "D-04" },
                { "DetailingEndTurns", "D-05" },
                { "DetailingTieLap", "D-06" },
                { "DetailingCover", "D-07" },
                { "DetailingPitch", "D-08" },
                { "PileMarkRepeated", "P-01" },
                { "PileWithoutMark", "P-02" },
                { "TypeWithoutPiles", "P-03" },
                { "PileCountDiffers", "P-04" },
                { "LevelsDoNotHoldCage", "P-05" },
                { "TypedCountDiffers", "P-06" },
                { "PileLengthsDiffer", "P-07" },
                { "CountedAsTyped", "P-08" },
                { "MissingPileLevels", "P-09" },
                { "CapWithoutName", "C-01" },
                { "CapNameRepeated", "C-02" },
                { "UnknownCap", "C-03" },
                { "CapThicknessesDiffer", "C-04" },
                { "CapTies", "C-06" },
                { "BarsPassCap", "C-05" },
            };

            Assert.Equal(Show(pinned), Show(Constants(typeof(PileRules))));
            Assert.Equal(pinned.Count, new HashSet<string>(pinned.Values).Count);
        }

        /// <summary>
        /// Every option the preferences take, found from <see cref="PilePreferences"/>'s constructor so that a new one is pinned
        /// too, with its choices' numbers. The default is 0: the choice the owner made (#231 issuecomment-7517656844 and
        /// issuecomment-7550283817), which a blank cell takes. The constructor's default is that 0 too, so a project built
        /// in code agrees with one whose option cells are left blank.
        /// </summary>
        [Fact]
        public void Every_option_keeps_its_numbers_and_its_default_at_0()
        {
            var pinned = new Dictionary<string, string>
            {
                { "BarPastSizeChange", "Larger=0, Smaller=1" },
                { "AddedBarsStart", "AtZoneTop=0, OneLapAbove=1, AtLowerCageStart=2" },
                { "BarsPastZoneChange", "None=0, OneLap=1, TypedLength=2" },
                { "BundleLapStagger", "OnePointThreeLaps=0, OneLap=1" },
                { "LapClearSpacing", "PairAsOneBar=0, EachBarAlone=1" },
                { "ProjectionUnit", "BarDiameters=0, Millimetres=1" },
                { "RingDistribution", "FromTopWithBottomRing=0, EvenWithBothEnds=1, FromTop=2" },
                { "SpiralEndTurns", "OneAndAHalf=0, None=1" },
                { "BarShapeReference", "Bs8666Of2020=0, Bs8666Of2005=1" },     // 2020 a new project's (#1555 -7963703376)
                { "KeyPlanPiles", "Type=0, Project=1, ChosenPiles=2" },
                { "TestPileTitle", "TestPileType=0, PileTypeTestPile=1" },
                { "SettingOutPiles", "KeyPlanPiles=0, Project=1, Type=2" },
                { "CoordinateGrid", "Wgs84UtmZone38N=0" },
                { "SpiralAtCageJoint", "Lap=0, ClosingTurns=1, LapAndClosingTurns=2" },
                { "FullStockBars", "FromTop=0, FromBottom=1" },
                { "DetailingReference", "Aci318Of2025=0" },
            };

            List<ParameterInfo> options = typeof(PilePreferences).GetConstructors().Single().GetParameters()
                .Where(p => p.ParameterType.IsEnum).ToList();
            Assert.Equal(Show(pinned), Show(options.ToDictionary(p => p.ParameterType.Name, p => Choices(p.ParameterType))));
            foreach (ParameterInfo option in options)
            {
                Assert.True(option.HasDefaultValue, option.Name + " has no default.");
                Assert.Equal(0, Convert.ToInt32(option.DefaultValue, CultureInfo.InvariantCulture));
            }

            // The options of a table's row, not of Settings: a blank cell takes No, 0.
            Assert.Equal("No=0, Yes=1", Choices(typeof(TestPile)));
            Assert.Equal("Standard=0, Minimal=1, Detailed=2, Custom=3", Choices(typeof(SectionProfile)));
            Assert.Equal("Standard=0, Minimal=1, Detailed=2, Custom=3", Choices(typeof(ElevationProfile)));
            Assert.Equal("Grouped=0, PerZone=1, Table=2", Choices(typeof(RingLabelMode)));
        }

        /// <summary>A class's public string constants, by name.</summary>
        private static Dictionary<string, string> Constants(Type type)
        {
            return type.GetFields(BindingFlags.Public | BindingFlags.Static)
                       .Where(f => f.IsLiteral && f.FieldType == typeof(string))
                       .ToDictionary(f => f.Name, f => (string)f.GetRawConstantValue());
        }

        /// <summary>An enum's choices with their numbers, in the order of the numbers.</summary>
        private static string Choices(Type option)
        {
            return string.Join(", ", Enum.GetValues(option).Cast<object>()
                .Select(v => Enum.GetName(option, v) + "=" + Convert.ToInt32(v, CultureInfo.InvariantCulture)));
        }

        private static string Show(Dictionary<string, string> values)
        {
            return string.Join("\n", values.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + " = " + p.Value));
        }

        /// <summary>
        /// How a mark is matched leaves the core once, for the reading to use too (#512 quality 2): trimmed, ignoring case.
        /// </summary>
        [Fact]
        public void A_mark_is_matched_trimmed_and_ignoring_case()
        {
            Assert.Equal("p1", PileMarks.Normalize(" p1 "));
            Assert.Equal(string.Empty, PileMarks.Normalize(null));
            Assert.True(PileMarks.Comparer.Equals(PileMarks.Normalize(" p1 "), PileMarks.Normalize("P1")));
            Assert.False(PileMarks.Comparer.Equals("P1", "P 1"));
        }

        /// <summary>The longest cage, and the lowest zone end, the core accepts, mm: one number the reading uses too.</summary>
        [Fact]
        public void The_cage_limit_is_pinned()
        {
            Assert.Equal(200000.0, PileTables.MaxCageLength);
        }
    }
}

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
                { "Preferences", "Preferences" },
                { "Types", "PileTypes" },
                { "Longitudinal", "LongitudinalZones" },
                { "Spiral", "SpiralZones" },
                { "Rings", "RingZones" },
                { "Piles", "Piles" },
                { "StockLength", "StockLength" },
                { "LapLongitudinal", "LapLongitudinal" },
                { "LapSpiral", "LapSpiral" },
                { "LapRing", "LapRing" },
                { "MinClearSpacing", "MinClearSpacing" },
                { "SizeChangeLapBar", "SizeChangeLapBar" },
                { "SizeChangeLapPosition", "SizeChangeLapPosition" },
                { "AddedBarsStart", "AddedBarsStart" },
                { "LapClearSpacing", "LapClearSpacing" },
                { "RingDistribution", "RingDistribution" },
                { "SpiralEndTurns", "SpiralEndTurns" },
                { "Type", "Type" },
                { "Diameter", "Diameter" },
                { "Cover", "Cover" },
                { "CageLength", "CageLength" },
                { "PileCount", "PileCount" },
                { "From", "From" },
                { "To", "To" },
                { "Count", "Count" },
                { "Bar", "Bar" },
                { "Pitch", "Pitch" },
                { "Spacing", "Spacing" },
                { "Pile", "Pile" },
                { "X", "X" },
                { "Y", "Y" },
                { "CutOff", "CutOff" },
                { "Toe", "Toe" },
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
                { "ZonesDoNotCover", "Z-01" },
                { "NoZones", "Z-02" },
                { "NoRoom", "F-01" },
                { "LapTooLong", "K-01" },
                { "RingLongerThanStock", "K-02" },
                { "LapTooShort", "K-03" },
                { "ClearSpacing", "S-01" },
                { "PileMarkRepeated", "P-01" },
                { "PileWithoutMark", "P-02" },
                { "TypeWithoutPiles", "P-03" },
                { "PileCountDiffers", "P-04" },
                { "LevelsDoNotHoldCage", "P-05" },
            };

            Assert.Equal(Show(pinned), Show(Constants(typeof(PileRules))));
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
                { "SizeChangeLapBar", "Larger=0, Smaller=1" },
                { "SizeChangeLapPosition", "UpperBarsRunDown=0, LowerBarsRunUp=1" },
                { "AddedBarsStart", "OneLapAbove=0, AtZoneTop=1" },
                { "LapClearSpacing", "PairAsOneBar=0, EachBarAlone=1" },
                { "RingDistribution", "FromTopWithBottomRing=0, EvenWithBothEnds=1, FromTop=2" },
                { "SpiralEndTurns", "OneAndAHalf=0, None=1" },
            };

            List<ParameterInfo> options = typeof(PilePreferences).GetConstructors().Single().GetParameters()
                .Where(p => p.ParameterType.IsEnum).ToList();
            Assert.Equal(Show(pinned), Show(options.ToDictionary(p => p.ParameterType.Name, p => Choices(p.ParameterType))));
            foreach (ParameterInfo option in options)
            {
                Assert.True(option.HasDefaultValue, option.Name + " has no default.");
                Assert.Equal(0, Convert.ToInt32(option.DefaultValue, CultureInfo.InvariantCulture));
            }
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
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using mbi.stationx.core;
using Xunit;
using static StationX.Core.Tests.Support.Make;

namespace StationX.Core.Tests
{
    /// <summary>
    /// A fix as data (design 4.4.4; SX-3 part 1): what a change may hold, and which kinds of fix carry changes. The
    /// reader that creates fixes is a later piece; until then a builder's issue carries none.
    /// </summary>
    public class FixTests
    {
        private static readonly SourceRef Cell = new SourceRef("StationX_Alignment", 3, "Length");
        private static readonly SourceRef OtherCell = new SourceRef("StationX_Alignment", 4, "Length");

        private static CellChange Change(double value = 12.5)
        {
            return new CellChange(Cell, value);
        }

        [Fact]
        public void Every_suggestion_kind_has_its_value()
        {
            var kinds = (SuggestionKind[])Enum.GetValues(typeof(SuggestionKind));

            Assert.Equal(new[]
                         {
                             "SetCells", "Renumber", "ConvertToValues", "RenameTable", "RenameHeader", "RestoreTable",
                             "UpgradeLayout", "FinishCreating", "GoToCell", "AddColumn",
                         },
                         Enum.GetNames(typeof(SuggestionKind)));
            Assert.Equal(new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 }, kinds.Select(kind => (int)kind).ToArray());
        }

        [Theory]
        [InlineData(12.5)]
        [InlineData("Arc")]
        [InlineData(null)]
        public void A_cell_change_keeps_its_cell_and_value(object value)
        {
            var change = new CellChange(new SourceRef("StationX_Alignment", 3, "Length"), value);

            Assert.Equal(new SourceRef("StationX_Alignment", 3, "Length"), change.Cell);
            Assert.Equal(value, change.Value);
        }

        [Theory]
        [InlineData(null, 3, "Length")]
        [InlineData("", 3, "Length")]
        [InlineData("StationX_Alignment", -1, "Length")]
        [InlineData("StationX_Alignment", 3, null)]
        [InlineData("StationX_Alignment", 3, "")]
        public void A_cell_change_refuses_what_is_not_a_cell(string table, int row, string column)
        {
            Assert.Throws<ArgumentException>(() => new CellChange(new SourceRef(table, row, column), 12.5));
        }

        [Theory]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData(double.NegativeInfinity)]
        [InlineData(5)]
        [InlineData(true)]
        public void A_cell_change_refuses_a_value_it_cannot_write(object value)
        {
            Assert.Throws<ArgumentException>(() => new CellChange(Cell, value));
        }

        [Theory]
        [InlineData(SuggestionKind.SetCells)]
        [InlineData(SuggestionKind.Renumber)]
        [InlineData(SuggestionKind.ConvertToValues)]
        public void The_three_writing_kinds_need_a_change(SuggestionKind kind)
        {
            Assert.Throws<ArgumentException>(() => new FixSuggestion(kind, null, null));
            Assert.Throws<ArgumentException>(() => new FixSuggestion(kind, new CellChange[0], null));

            var offered = new FixSuggestion(kind, new[] { Change() }, null);

            Assert.Equal(kind, offered.Kind);
            CellChange change = Assert.Single(offered.Changes);
            Assert.Equal(12.5, change.Value);
        }

        [Theory]
        [InlineData(SuggestionKind.RenameTable)]
        [InlineData(SuggestionKind.RenameHeader)]
        [InlineData(SuggestionKind.RestoreTable)]
        [InlineData(SuggestionKind.UpgradeLayout)]
        [InlineData(SuggestionKind.FinishCreating)]
        [InlineData(SuggestionKind.GoToCell)]
        [InlineData(SuggestionKind.AddColumn)]
        public void The_other_kinds_take_no_change(SuggestionKind kind)
        {
            Assert.Throws<ArgumentException>(() => new FixSuggestion(kind, new[] { Change() }, null));

            var offered = new FixSuggestion(kind, null, null);

            Assert.Equal(kind, offered.Kind);
            Assert.Empty(offered.Changes);
        }

        [Fact]
        public void A_suggestion_refuses_a_null_change()
        {
            var onlyNull = new CellChange[] { null };
            var nullBesideAChange = new CellChange[] { Change(), null };

            // A change beside the null does not make the list whole.
            Assert.Throws<ArgumentException>(() => new FixSuggestion(SuggestionKind.SetCells, onlyNull, null));
            Assert.Throws<ArgumentException>(() => new FixSuggestion(SuggestionKind.SetCells, nullBesideAChange, null));
        }

        [Fact]
        public void A_suggestion_keeps_its_data()
        {
            var offered = new FixSuggestion(SuggestionKind.SetCells, new[] { Change() },
                                            new[] { new KeyValuePair<string, string>("label", "Change to 12.5") });

            Assert.Equal("Change to 12.5", offered.Data["label"]);
            Assert.Throws<ArgumentException>(() => new FixSuggestion(SuggestionKind.SetCells, new[] { Change() }, new[]
            {
                new KeyValuePair<string, string>("label", "Change to 12.5"),
                new KeyValuePair<string, string>("label", "Clear"),
            }));
        }

        [Fact]
        public void A_suggestion_copies_its_inputs()
        {
            var changes = new List<CellChange> { Change() };
            var data = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("label", "Change to 12.5"),
            };
            var offered = new FixSuggestion(SuggestionKind.SetCells, changes, data);

            changes[0] = new CellChange(OtherCell, 7.0);
            changes.Add(Change(0.0));
            data[0] = new KeyValuePair<string, string>("label", "Clear");
            data.Add(new KeyValuePair<string, string>("other", "7"));

            CellChange kept = Assert.Single(offered.Changes);
            Assert.Equal(Cell, kept.Cell);
            Assert.Equal(12.5, kept.Value);
            Assert.Equal("Change to 12.5", Assert.Single(offered.Data).Value);
        }

        [Fact]
        public void Builder_issues_carry_no_fixes()
        {
            // H-03, as AlignmentTests builds it.
            var zero = new HorizontalElement(ElementKind.Straight, 0.0, 0.0, 0.0,
                                             new SourceRef(StationXLayout.AlignmentTable, 1, "Length"));

            var built = BuildRoad(Straight(100.0), zero);

            Issue issue = Assert.Single(built.Issues);
            Assert.Equal("H-03", issue.RuleId);
            Assert.NotNull(issue.Fixes);
            Assert.Empty(issue.Fixes);
        }
    }
}

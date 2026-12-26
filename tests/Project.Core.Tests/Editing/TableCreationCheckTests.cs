using System;
using mbi.platform.editing;
using Xunit;

namespace Platform.Tests.Editing
{
    public class TableCreationCheckTests
    {
        private static readonly TableSchema A = Schema("a", "Mod_A", "Mod A");

        // Nothing in the way: the table is to be created.
        private static readonly TableCreationPlan Free =
            Plan(new WorkbookNames(new[] { "Sheet1" }, new WorkbookTable[0], new string[0]));

        // A sheet already has the table's sheet name.
        private static readonly TableCreationPlan Taken =
            Plan(new WorkbookNames(new[] { "Mod A" }, new WorkbookTable[0], new string[0]));

        // The table is already in the workbook, so nothing is to be created.
        private static readonly TableCreationPlan Done =
            Plan(new WorkbookNames(new[] { "Mod A" }, new[] { new WorkbookTable("Mod_A", "Mod A") }, new string[0]));

        // A table with the one column "Mark", which is also its key, on the sheet given.
        private static TableSchema Schema(string id, string name, string sheet) =>
            new TableSchema(id, name, new[] { "Mark" }, new[] { new ColumnSpec("Mark", ColumnType.Text, required: true) },
                            new TableSheetLayout(sheet));

        private static TableCreationPlan Plan(WorkbookNames workbook) => TableCreationPlanner.Plan(new[] { A }, workbook);

        [Fact]
        public void The_plans_are_what_the_tests_assume()
        {
            Assert.True(Free.CanCreate);
            Assert.Same(A, Assert.Single(Free.ToCreate));
            Assert.False(Taken.CanCreate);
            Assert.True(Done.CanCreate);
            Assert.Empty(Done.ToCreate);
        }

        [Fact]
        public void A_free_workbook_is_not_blocked() =>
            Assert.Equal(TableCreationBlock.None, TableCreationCheck.Check(false, false, false, Free));

        [Fact]
        public void Protected_view_blocks() =>
            Assert.Equal(TableCreationBlock.ProtectedView, TableCreationCheck.Check(true, false, false, Free));

        [Fact]
        public void A_shared_workbook_blocks() =>
            Assert.Equal(TableCreationBlock.SharedWorkbook, TableCreationCheck.Check(false, true, false, Free));

        [Fact]
        public void A_protected_structure_blocks() =>
            Assert.Equal(TableCreationBlock.StructureProtected, TableCreationCheck.Check(false, false, true, Free));

        [Fact]
        public void A_taken_name_blocks() =>
            Assert.Equal(TableCreationBlock.NamesTaken, TableCreationCheck.Check(false, false, false, Taken));

        [Fact]
        public void Protected_view_comes_before_every_other_block() =>
            Assert.Equal(TableCreationBlock.ProtectedView, TableCreationCheck.Check(true, true, true, Taken));

        [Fact]
        public void A_shared_workbook_comes_before_structure_and_names() =>
            Assert.Equal(TableCreationBlock.SharedWorkbook, TableCreationCheck.Check(false, true, true, Taken));

        [Fact]
        public void A_protected_structure_comes_before_names() =>
            Assert.Equal(TableCreationBlock.StructureProtected, TableCreationCheck.Check(false, false, true, Taken));

        [Fact]
        public void Nothing_to_create_is_not_blocked() =>
            Assert.Equal(TableCreationBlock.None, TableCreationCheck.Check(false, false, false, Done));

        [Fact]
        public void Nothing_to_create_still_reports_a_protected_workbook()
        {
            Assert.Equal(TableCreationBlock.StructureProtected, TableCreationCheck.Check(false, false, true, Done));
            Assert.Equal(TableCreationBlock.ProtectedView, TableCreationCheck.Check(true, false, false, Done));
            Assert.Equal(TableCreationBlock.SharedWorkbook, TableCreationCheck.Check(false, true, false, Done));
        }

        [Fact]
        public void Check_refuses_a_missing_plan()
        {
            Assert.Equal("plan",
                         Assert.Throws<ArgumentNullException>(() => TableCreationCheck.Check(false, false, false, null)).ParamName);
            Assert.Equal("plan",
                         Assert.Throws<ArgumentNullException>(() => TableCreationCheck.Check(true, true, true, null)).ParamName);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using Xunit;

namespace Platform.Tests.Editing
{
    public class TableCreationPlanTests
    {
        // A module's three tables, each (id, table name, sheet name): the first is ("a", "Mod_A", "Mod A"), and so on.
        private static readonly TableSchema A = Schema("a", "Mod_A", "Mod A");
        private static readonly TableSchema B = Schema("b", "Mod_B", "Mod B");
        private static readonly TableSchema C = Schema("c", "Mod_C", "Mod C");

        // A table with the one column "Mark", which is also its key, on the sheet given.
        private static TableSchema Schema(string id, string name, string sheet) =>
            new TableSchema(id, name, new[] { "Mark" }, new[] { new ColumnSpec("Mark", ColumnType.Text, required: true) },
                            new TableSheetLayout(sheet));

        [Fact]
        public void An_empty_workbook_creates_every_table_in_the_schemas_order()
        {
            var workbook = new WorkbookNames(new[] { "Sheet1" }, new WorkbookTable[0], new string[0]);

            TableCreationPlan plan = TableCreationPlanner.Plan(new[] { A, B, C }, workbook);

            Assert.Equal(new[] { "a", "b", "c" }, plan.ToCreate.Select(s => s.TableId));
            Assert.Same(A, plan.ToCreate[0]);
            Assert.Same(B, plan.ToCreate[1]);
            Assert.Same(C, plan.ToCreate[2]);
            Assert.Empty(plan.Present);
            Assert.Empty(plan.SheetsTaken);
            Assert.Empty(plan.NamesTaken);
            Assert.True(plan.CanCreate);
        }

        [Fact]
        public void The_order_given_is_the_order_created()
        {
            var workbook = new WorkbookNames(new[] { "Sheet1" }, new WorkbookTable[0], new string[0]);

            Assert.Equal(new[] { "c", "a", "b" }, TableCreationPlanner.Plan(new[] { C, A, B }, workbook).ToCreate.Select(s => s.TableId));
        }

        [Fact]
        public void A_second_press_creates_only_what_is_missing()
        {
            // The workbook holds the second table under its name in another case.
            var workbook = new WorkbookNames(new[] { "Mod B" }, new[] { new WorkbookTable("mod_b", "Mod B") }, new string[0]);

            TableCreationPlan plan = TableCreationPlanner.Plan(new[] { A, B, C }, workbook);

            Assert.Equal(new[] { "a", "c" }, plan.ToCreate.Select(s => s.TableId));
            Assert.Equal(new[] { "b" }, plan.Present.Select(s => s.TableId));
            Assert.Empty(plan.SheetsTaken);
            Assert.Empty(plan.NamesTaken);
            Assert.True(plan.CanCreate);
        }

        [Fact]
        public void A_present_table_on_another_sheet_is_still_present()
        {
            // The user moved the table to a sheet of their own: it is found by its name, on any sheet.
            var workbook = new WorkbookNames(new[] { "Elsewhere" }, new[] { new WorkbookTable("Mod_B", "Elsewhere") }, new string[0]);

            TableCreationPlan plan = TableCreationPlanner.Plan(new[] { A, B, C }, workbook);

            Assert.Equal(new[] { "a", "c" }, plan.ToCreate.Select(s => s.TableId));
            Assert.Equal(new[] { "b" }, plan.Present.Select(s => s.TableId));
            Assert.Empty(plan.SheetsTaken);
            Assert.Empty(plan.NamesTaken);
            Assert.True(plan.CanCreate);
        }

        [Fact]
        public void A_present_tables_own_sheet_is_not_in_the_way()
        {
            // The sheet the module gave its table is still there and holds it: only a table to create has its sheet looked at.
            var workbook = new WorkbookNames(new[] { "Mod B" }, new[] { new WorkbookTable("Mod_B", "Mod B") }, new string[0]);

            TableCreationPlan plan = TableCreationPlanner.Plan(new[] { A, B, C }, workbook);

            Assert.Equal(new[] { "a", "c" }, plan.ToCreate.Select(s => s.TableId));
            Assert.Empty(plan.SheetsTaken);
            Assert.Empty(plan.NamesTaken);
            Assert.True(plan.CanCreate);
        }

        [Fact]
        public void Every_table_present_creates_nothing()
        {
            var workbook = new WorkbookNames(new[] { "Mod A", "Mod B", "Mod C" },
                new[] { new WorkbookTable("Mod_A", "Mod A"), new WorkbookTable("Mod_B", "Mod B"), new WorkbookTable("Mod_C", "Mod C") },
                new string[0]);

            TableCreationPlan plan = TableCreationPlanner.Plan(new[] { A, B, C }, workbook);

            Assert.Empty(plan.ToCreate);
            Assert.Equal(new[] { "a", "b", "c" }, plan.Present.Select(s => s.TableId));
            Assert.Same(B, plan.Present[1]);
            Assert.Empty(plan.SheetsTaken);
            Assert.Empty(plan.NamesTaken);
            Assert.True(plan.CanCreate);
        }

        [Fact]
        public void A_sheet_with_a_missing_tables_sheet_name_stops_creation()
        {
            // A sheet named as the first table's sheet, in another case.
            var workbook = new WorkbookNames(new[] { "MOD A" }, new WorkbookTable[0], new string[0]);

            TableCreationPlan plan = TableCreationPlanner.Plan(new[] { A, B, C }, workbook);

            Assert.Equal(new[] { "MOD A" }, plan.SheetsTaken);
            Assert.Empty(plan.NamesTaken);
            Assert.False(plan.CanCreate);
            Assert.Equal(new[] { "a", "b", "c" }, plan.ToCreate.Select(s => s.TableId));
        }

        [Fact]
        public void A_defined_name_with_a_missing_tables_name_stops_creation()
        {
            // A defined name spelled as the third table's name, in another case.
            var workbook = new WorkbookNames(new[] { "Sheet1" }, new WorkbookTable[0], new[] { "mod_c" });

            TableCreationPlan plan = TableCreationPlanner.Plan(new[] { A, B, C }, workbook);

            Assert.Equal(new[] { "mod_c" }, plan.NamesTaken);
            Assert.Empty(plan.SheetsTaken);
            Assert.False(plan.CanCreate);
            Assert.Equal(new[] { "a", "b", "c" }, plan.ToCreate.Select(s => s.TableId));
        }

        [Fact]
        public void Every_obstacle_is_reported_at_once_in_the_schemas_order()
        {
            // Two sheets and two defined names are in the way, and the workbook lists them in another order than the tables.
            var workbook = new WorkbookNames(new[] { "Mod C", "Mod A" }, new WorkbookTable[0], new[] { "Mod_B", "Mod_A" });

            TableCreationPlan plan = TableCreationPlanner.Plan(new[] { A, B, C }, workbook);

            Assert.Equal(new[] { "Mod A", "Mod C" }, plan.SheetsTaken);
            Assert.Equal(new[] { "Mod_A", "Mod_B" }, plan.NamesTaken);
            Assert.False(plan.CanCreate);
            Assert.Equal(new[] { "a", "b", "c" }, plan.ToCreate.Select(s => s.TableId));
        }

        [Fact]
        public void A_present_tables_name_is_not_checked_against_defined_names()
        {
            // Excel itself never lets a table and a defined name share a name; the rule only looks at tables to create.
            var workbook = new WorkbookNames(new[] { "Mod A" }, new[] { new WorkbookTable("Mod_A", "Mod A") }, new[] { "Mod_A" });

            TableCreationPlan plan = TableCreationPlanner.Plan(new[] { A, B, C }, workbook);

            Assert.Equal(new[] { "b", "c" }, plan.ToCreate.Select(s => s.TableId));
            Assert.Equal(new[] { "a" }, plan.Present.Select(s => s.TableId));
            Assert.Empty(plan.NamesTaken);
            Assert.Empty(plan.SheetsTaken);
            Assert.True(plan.CanCreate);
        }

        [Fact]
        public void A_sheet_named_like_a_table_is_not_in_the_way()
        {
            // The sheet's name is that of a table to create, not of the sheet the table would be given.
            var workbook = new WorkbookNames(new[] { "Mod_A" }, new WorkbookTable[0], new string[0]);

            TableCreationPlan plan = TableCreationPlanner.Plan(new[] { A, B, C }, workbook);

            Assert.Empty(plan.SheetsTaken);
            Assert.Empty(plan.NamesTaken);
            Assert.True(plan.CanCreate);
            Assert.Equal(new[] { "a", "b", "c" }, plan.ToCreate.Select(s => s.TableId));
        }

        [Fact]
        public void A_defined_name_like_a_sheet_is_not_in_the_way()
        {
            // A defined name cannot hold a space, so this table's sheet is "ModD": a defined name is compared with the
            // name a table would take, never with the sheet it would be given.
            TableSchema d = Schema("d", "Mod_D", "ModD");
            var workbook = new WorkbookNames(new[] { "Sheet1" }, new WorkbookTable[0], new[] { "ModD" });

            TableCreationPlan plan = TableCreationPlanner.Plan(new[] { d }, workbook);

            Assert.Equal(new[] { "d" }, plan.ToCreate.Select(s => s.TableId));
            Assert.Empty(plan.NamesTaken);
            Assert.Empty(plan.SheetsTaken);
            Assert.True(plan.CanCreate);
        }

        [Fact]
        public void The_plans_lists_are_copies()
        {
            var schemas = new List<TableSchema> { A, B, C };
            var workbook = new WorkbookNames(new[] { "Sheet1" }, new WorkbookTable[0], new string[0]);

            // The plan keeps its own copy of what it was told, so emptying the list afterwards changes nothing in it.
            TableCreationPlan plan = TableCreationPlanner.Plan(schemas, workbook);
            schemas.Clear();

            Assert.Equal(new[] { "a", "b", "c" }, plan.ToCreate.Select(s => s.TableId));
            Assert.True(plan.CanCreate);

            // Each list of the plan is read-only, the empty ones too.
            Assert.Throws<NotSupportedException>(() => ((IList<TableSchema>)plan.ToCreate).Clear());
            Assert.Throws<NotSupportedException>(() => ((IList<TableSchema>)plan.Present).Add(A));
            Assert.Throws<NotSupportedException>(() => ((IList<string>)plan.SheetsTaken).Add("Mod A"));
            Assert.Throws<NotSupportedException>(() => ((IList<string>)plan.NamesTaken).Add("Mod_A"));
        }

        [Fact]
        public void Plan_refuses_bad_arguments()
        {
            var workbook = new WorkbookNames(new[] { "Sheet1" }, new WorkbookTable[0], new string[0]);

            // What an exception says ends with the parameter's name, so a message is checked by how it starts.
            Assert.Equal("schemas", Assert.Throws<ArgumentNullException>(() => TableCreationPlanner.Plan(null, workbook)).ParamName);
            Assert.Equal("workbook", Assert.Throws<ArgumentNullException>(() => TableCreationPlanner.Plan(new[] { A }, null)).ParamName);
            ArgumentException empty = Assert.Throws<ArgumentException>("schemas", () => TableCreationPlanner.Plan(new TableSchema[0], workbook));
            Assert.StartsWith("At least one table is required.", empty.Message);
            ArgumentException missing = Assert.Throws<ArgumentException>("schemas", () => TableCreationPlanner.Plan(new[] { A, null }, workbook));
            Assert.StartsWith("A table is missing.", missing.Message);

            ArgumentException twice = Assert.Throws<ArgumentException>("schemas", () =>
                TableCreationPlanner.Plan(new[] { Schema("a", "Mod_A", "Mod A"), Schema("a", "Mod_X", "Mod X") }, workbook));
            Assert.StartsWith("Two tables have the id 'a'.", twice.Message);
            // An id is compared as written, so two can differ in case alone.
            Assert.Equal(new[] { "a", "A" }, TableCreationPlanner.Plan(
                new[] { Schema("a", "Mod_A", "Mod A"), Schema("A", "Mod_X", "Mod X") }, workbook).ToCreate.Select(s => s.TableId));

            // A name and a sheet are compared ignoring case, and the message names the second of the two tables.
            ArgumentException named = Assert.Throws<ArgumentException>("schemas", () =>
                TableCreationPlanner.Plan(new[] { Schema("a", "Mod_A", "Mod A"), Schema("x", "MOD_A", "Mod X") }, workbook));
            Assert.StartsWith("Two tables are named 'MOD_A'.", named.Message);
            ArgumentException shared = Assert.Throws<ArgumentException>("schemas", () =>
                TableCreationPlanner.Plan(new[] { Schema("a", "Mod_A", "Mod A"), Schema("x", "Mod_X", "mod a") }, workbook));
            Assert.StartsWith("Two tables share the sheet 'mod a'; each table has a sheet of its own.", shared.Message);
        }

        // One row of the one column "Mark".
        private static IReadOnlyDictionary<string, CellValue> Row(string mark) =>
            new Dictionary<string, CellValue> { { "Mark", CellValue.FromText(mark) } };

        private static Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, CellValue>>> RowsOf(
            params (string Id, IReadOnlyDictionary<string, CellValue>[] Rows)[] tables) =>
            tables.ToDictionary(t => t.Id, t => (IReadOnlyList<IReadOnlyDictionary<string, CellValue>>)t.Rows.ToList());

        private static readonly WorkbookNames Empty = new WorkbookNames(new[] { "Sheet1" }, new WorkbookTable[0], new string[0]);

        [Fact]
        public void Starting_rows_are_kept_for_their_table_and_none_for_the_others()
        {
            TableCreationPlan plan = TableCreationPlanner.Plan(new[] { A, B, C }, Empty, RowsOf(("b", new[] { Row("B1"), Row("B2") })));

            Assert.Equal(new[] { "B1", "B2" }, plan.RowsFor(B).Select(r => r["Mark"].Text));
            Assert.Empty(plan.RowsFor(A));
            Assert.Empty(plan.RowsFor(C));
            Assert.Empty(plan.RowsNotWritten);
            Assert.Equal("schema", Assert.Throws<ArgumentNullException>(() => plan.RowsFor(null)).ParamName);
        }

        [Fact]
        public void No_starting_rows_and_empty_starting_rows_give_every_table_none()
        {
            foreach (TableCreationPlan plan in new[]
            {
                TableCreationPlanner.Plan(new[] { A, B }, Empty),
                TableCreationPlanner.Plan(new[] { A, B }, Empty, null),
                TableCreationPlanner.Plan(new[] { A, B }, Empty, RowsOf()),
            })
            {
                Assert.Empty(plan.RowsFor(A));
                Assert.Empty(plan.RowsFor(B));
                Assert.Empty(plan.RowsNotWritten);
            }
        }

        [Fact]
        public void A_present_table_given_rows_is_listed_as_rows_not_written()
        {
            // B and C are present; A is missing. A and B are given rows, C is not.
            var workbook = new WorkbookNames(new[] { "Mod B", "Mod C" },
                                             new[] { new WorkbookTable("Mod_B", "Mod B"), new WorkbookTable("Mod_C", "Mod C") }, new string[0]);

            TableCreationPlan plan = TableCreationPlanner.Plan(new[] { A, B, C }, workbook,
                                                               RowsOf(("a", new[] { Row("A1") }), ("b", new[] { Row("B1") })));

            Assert.Equal(new[] { "b" }, plan.RowsNotWritten.Select(s => s.TableId));
            Assert.Equal(new[] { "A1" }, plan.RowsFor(A).Select(r => r["Mark"].Text));
        }

        [Fact]
        public void A_present_table_given_an_empty_row_list_is_not_listed_as_rows_not_written()
        {
            var workbook = new WorkbookNames(new[] { "Mod B" }, new[] { new WorkbookTable("Mod_B", "Mod B") }, new string[0]);

            TableCreationPlan plan = TableCreationPlanner.Plan(new[] { A, B }, workbook,
                                                               RowsOf(("b", new IReadOnlyDictionary<string, CellValue>[0])));

            Assert.Empty(plan.RowsNotWritten);
        }

        [Fact]
        public void Starting_rows_for_an_unknown_table_are_refused()
        {
            ArgumentException ex = Assert.Throws<ArgumentException>("startingRows", () =>
                TableCreationPlanner.Plan(new[] { A, B }, Empty, RowsOf(("z", new[] { Row("Z1") }))));
            Assert.StartsWith("Starting rows are given for 'z', which is not one of the tables.", ex.Message);
            // A table id is compared as written.
            Assert.Throws<ArgumentException>("startingRows", () =>
                TableCreationPlanner.Plan(new[] { A, B }, Empty, RowsOf(("A", new[] { Row("A1") }))));
        }

        [Fact]
        public void A_null_row_list_a_null_row_and_an_unknown_header_are_refused()
        {
            var nullList = new Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, CellValue>>> { { "a", null } };
            ArgumentException list = Assert.Throws<ArgumentException>("startingRows", () => TableCreationPlanner.Plan(new[] { A }, Empty, nullList));
            Assert.StartsWith("The starting rows of 'a' are missing.", list.Message);

            ArgumentException row = Assert.Throws<ArgumentException>("startingRows", () =>
                TableCreationPlanner.Plan(new[] { A }, Empty, RowsOf(("a", new[] { Row("A1"), null }))));
            Assert.StartsWith("A starting row of 'a' is missing.", row.Message);

            var unknown = new Dictionary<string, CellValue> { { "mark", CellValue.FromText("A1") } };
            ArgumentException header = Assert.Throws<ArgumentException>("startingRows", () =>
                TableCreationPlanner.Plan(new[] { A }, Empty, RowsOf(("a", new IReadOnlyDictionary<string, CellValue>[] { unknown }))));
            Assert.StartsWith("A starting row of 'a' names 'mark', which is not one of its columns.", header.Message);
        }

        [Fact]
        public void The_plan_copies_the_starting_rows()
        {
            var list = new List<IReadOnlyDictionary<string, CellValue>> { Row("A1") };
            var cells = new Dictionary<string, CellValue> { { "Mark", CellValue.FromText("A2") } };
            list.Add(cells);
            var rows = new Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, CellValue>>> { { "a", list } };

            TableCreationPlan plan = TableCreationPlanner.Plan(new[] { A, B }, Empty, rows);
            list.Add(Row("A3"));
            cells["Mark"] = CellValue.FromText("changed");
            rows.Add("b", new[] { Row("B1") });

            Assert.Equal(new[] { "A1", "A2" }, plan.RowsFor(A).Select(r => r["Mark"].Text));
            Assert.Empty(plan.RowsFor(B));
        }

        [Fact]
        public void A_schema_fault_is_still_reported_before_a_rows_fault()
        {
            ArgumentException ex = Assert.Throws<ArgumentException>("schemas", () =>
                TableCreationPlanner.Plan(new[] { Schema("a", "Mod_A", "Mod A"), Schema("a", "Mod_X", "Mod X") }, Empty,
                                          RowsOf(("z", new[] { Row("Z1") }))));
            Assert.StartsWith("Two tables have the id 'a'.", ex.Message);
        }
    }
}

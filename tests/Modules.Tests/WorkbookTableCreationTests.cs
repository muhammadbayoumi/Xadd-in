using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.modules;
using Xunit;

namespace Modules.Tests
{
    /// <summary>
    /// The service through which a module creates its tables with their starting rows (#1220): how a module reaches it through
    /// its host, and what each ending of a creation carries.
    /// </summary>
    public class WorkbookTableCreationTests
    {
        private static readonly WorkbookRef Piles = new WorkbookRef("wb-1", "Piles.xlsx");

        private static readonly TableSchema Settings =
            new TableSchema("settings", "RebarX_Settings", new[] { "Mark" }, new[] { new ColumnSpec("Mark", ColumnType.Text, required: true) },
                            new TableSheetLayout("RebarX Settings"));

        // ---- Reaching the service ----

        [Fact]
        public void A_module_reaches_the_service_through_its_host_and_creates_in_the_presss_workbook()
        {
            var service = new RecordingTableCreation(TableCreationResult.Created(new[] { "RebarX_Settings" }, new[] { "RebarX_Settings" }, null, null, null));
            var host = new ServiceHost();
            host.Add<IWorkbookTableCreation>(service);
            IReadOnlyList<TableSchema> schemas = new[] { Settings };
            var rows = new Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, CellValue>>>
            {
                { "settings", new[] { (IReadOnlyDictionary<string, CellValue>)new Dictionary<string, CellValue> { { "Mark", CellValue.FromText("S") } } } },
            };

            Assert.True(host.TryGetService(out IWorkbookTableCreation found));
            TableCreationResult result = found.Create(Piles, schemas, rows);

            Assert.Equal(TableCreationStatus.Created, result.Status);
            (WorkbookRef workbook, IReadOnlyList<TableSchema> given, IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyDictionary<string, CellValue>>> startingRows) =
                Assert.Single(service.Calls);
            Assert.Same(Piles, workbook);
            Assert.Same(schemas, given);
            Assert.Same(rows, startingRows);
        }

        [Fact]
        public void A_host_without_the_service_answers_false_and_null()
        {
            Assert.False(new FakeHost().TryGetService(out IWorkbookTableCreation service));
            Assert.Null(service);
        }

        [Fact]
        public void The_service_takes_no_com_object_and_gives_none_back()
        {
            // The module never sees a COM object: every parameter and every member of the result is a platform or
            // base-library type, and none is object or an interop type.
            Type[] parameters = typeof(IWorkbookTableCreation).GetMethods().SelectMany(m => m.GetParameters()).Select(p => p.ParameterType).ToArray();
            Type[] members = typeof(TableCreationResult).GetProperties().Select(p => p.PropertyType).ToArray();
            // The platform's two assemblies: its own and the project core's, where the tables are (#1956 task 1).
            Assembly[] platform = { typeof(IModuleHost).Assembly, typeof(TableSchema).Assembly };
            foreach (Type type in parameters.Concat(members).SelectMany(Unfold))
            {
                Assert.NotEqual(typeof(object), type);
                Assert.False(type.IsImport, type.FullName);
                Assert.True(platform.Contains(type.Assembly) || type.Assembly == typeof(string).Assembly, type.FullName);
            }
        }

        // A type and every type argument inside it, however deep.
        private static IEnumerable<Type> Unfold(Type type) => new[] { type }.Concat(type.GetGenericArguments().SelectMany(Unfold));

        // ---- Created ----

        [Fact]
        public void Created_keeps_its_lists_and_has_no_block_error_or_taken_names()
        {
            TableCreationResult result = TableCreationResult.Created(new[] { "A", "C" }, new[] { "C" }, new[] { "B" }, new[] { "B" }, new[] { "A[Turn]" });

            Assert.Equal(TableCreationStatus.Created, result.Status);
            Assert.Equal(TableCreationBlock.None, result.Block);
            Assert.Equal(new[] { "A", "C" }, result.CreatedTables);
            Assert.Equal(new[] { "C" }, result.RowsWritten);
            Assert.Equal(new[] { "B" }, result.PresentTables);
            Assert.Equal(new[] { "B" }, result.RowsNotWritten);
            Assert.Equal(new[] { "A[Turn]" }, result.ChoiceListsLeftOut);
            Assert.Empty(result.SheetsTaken);
            Assert.Empty(result.NamesTaken);
            Assert.Empty(result.SheetsLeft);
            Assert.Null(result.Error);

            TableCreationResult nothing = TableCreationResult.Created(null, null, null, null, null);
            Assert.Empty(nothing.CreatedTables);
            Assert.Empty(nothing.RowsWritten);
            Assert.Empty(nothing.PresentTables);
            Assert.Empty(nothing.RowsNotWritten);
            Assert.Empty(nothing.ChoiceListsLeftOut);
        }

        [Fact]
        public void Rows_written_must_be_created_tables_and_rows_not_written_present_ones()
        {
            Assert.Throws<ArgumentException>("rowsWritten", () => TableCreationResult.Created(new[] { "A" }, new[] { "B" }, null, null, null));
            Assert.Throws<ArgumentException>("rowsNotWritten", () => TableCreationResult.Created(new[] { "A" }, null, new[] { "B" }, new[] { "A" }, null));
            Assert.Throws<ArgumentException>("rowsNotWritten", () => TableCreationResult.Blocked(TableCreationBlock.ProtectedView, new[] { "B" }, new[] { "C" }));
            Assert.Throws<ArgumentException>("rowsNotWritten", () => TableCreationResult.Failed(new InvalidOperationException("x"), null, null, new[] { "B" }));
            // A name is compared as written.
            Assert.Throws<ArgumentException>("rowsWritten", () => TableCreationResult.Created(new[] { "A" }, new[] { "a" }, null, null, null));
        }

        // ---- Blocked ----

        [Fact]
        public void Blocked_refuses_None()
        {
            Assert.Equal("block", Assert.Throws<ArgumentOutOfRangeException>(() => TableCreationResult.Blocked(TableCreationBlock.None)).ParamName);
            Assert.Equal("block", Assert.Throws<ArgumentOutOfRangeException>(() => TableCreationResult.Blocked((TableCreationBlock)99)).ParamName);
        }

        [Fact]
        public void Blocked_by_names_needs_a_taken_name()
        {
            Assert.Throws<ArgumentException>("sheetsTaken", () => TableCreationResult.Blocked(TableCreationBlock.NamesTaken));

            TableCreationResult bySheet = TableCreationResult.Blocked(TableCreationBlock.NamesTaken, sheetsTaken: new[] { "Mod A" });
            TableCreationResult byName = TableCreationResult.Blocked(TableCreationBlock.NamesTaken, new[] { "B" }, null, null, new[] { "Mod_A" });

            Assert.Equal(TableCreationStatus.Blocked, bySheet.Status);
            Assert.Equal(new[] { "Mod A" }, bySheet.SheetsTaken);
            Assert.Empty(bySheet.NamesTaken);
            Assert.Equal(new[] { "Mod_A" }, byName.NamesTaken);
            Assert.Equal(new[] { "B" }, byName.PresentTables);
            Assert.Empty(byName.CreatedTables);
            Assert.Null(byName.Error);
        }

        [Theory]
        [InlineData(TableCreationBlock.ProtectedView)]
        [InlineData(TableCreationBlock.SharedWorkbook)]
        [InlineData(TableCreationBlock.StructureProtected)]
        [InlineData(TableCreationBlock.WorkbookClosed)]
        public void Blocked_by_another_reason_takes_no_taken_names(TableCreationBlock block)
        {
            Assert.Throws<ArgumentException>("sheetsTaken", () => TableCreationResult.Blocked(block, sheetsTaken: new[] { "Mod A" }));
            Assert.Throws<ArgumentException>("sheetsTaken", () => TableCreationResult.Blocked(block, namesTaken: new[] { "Mod_A" }));

            TableCreationResult result = TableCreationResult.Blocked(block);
            Assert.Equal(block, result.Block);
            Assert.Empty(result.SheetsTaken);
            Assert.Empty(result.NamesTaken);
        }

        [Fact]
        public void Blocked_workbook_closed_names_no_present_table()
        {
            Assert.Throws<ArgumentException>("present", () => TableCreationResult.Blocked(TableCreationBlock.WorkbookClosed, new[] { "B" }));
            Assert.Throws<ArgumentException>("present", () => TableCreationResult.Blocked(TableCreationBlock.WorkbookClosed, null, new[] { "B" }));

            TableCreationResult closed = TableCreationResult.Blocked(TableCreationBlock.WorkbookClosed);
            Assert.Empty(closed.PresentTables);
            Assert.Empty(closed.RowsNotWritten);
            // Another block of the whole workbook had a plan, so it names the present tables.
            Assert.Equal(new[] { "B" }, TableCreationResult.Blocked(TableCreationBlock.ProtectedView, new[] { "B" }, new[] { "B" }).RowsNotWritten);
        }

        [Fact]
        public void WorkbookClosed_is_the_last_block_and_Check_never_gives_it()
        {
            Assert.Equal(TableCreationBlock.WorkbookClosed, Enum.GetValues(typeof(TableCreationBlock)).Cast<TableCreationBlock>().Max());

            var free = new WorkbookNames(new[] { "Sheet1" }, new WorkbookTable[0], new string[0]);
            var taken = new WorkbookNames(new[] { "RebarX Settings" }, new WorkbookTable[0], new string[0]);
            TableCreationPlan canCreate = TableCreationPlanner.Plan(new[] { Settings }, free);
            TableCreationPlan cannot = TableCreationPlanner.Plan(new[] { Settings }, taken);
            Assert.True(canCreate.CanCreate);
            Assert.False(cannot.CanCreate);

            foreach (TableCreationPlan plan in new[] { canCreate, cannot })
                foreach (bool protectedView in new[] { false, true })
                    foreach (bool shared in new[] { false, true })
                        foreach (bool structure in new[] { false, true })
                            Assert.NotEqual(TableCreationBlock.WorkbookClosed, TableCreationCheck.Check(protectedView, shared, structure, plan));
        }

        // ---- Failed ----

        [Fact]
        public void Failed_refuses_a_null_error()
        {
            Assert.Equal("error", Assert.Throws<ArgumentNullException>(() => TableCreationResult.Failed(null, null, null, null)).ParamName);

            var error = new InvalidOperationException("x");
            TableCreationResult result = TableCreationResult.Failed(error, new[] { "Mod A" }, new[] { "B" }, null);
            Assert.Equal(TableCreationStatus.Failed, result.Status);
            Assert.Equal(TableCreationBlock.None, result.Block);
            Assert.Same(error, result.Error);
            Assert.Equal(new[] { "Mod A" }, result.SheetsLeft);
            Assert.Equal(new[] { "B" }, result.PresentTables);
            Assert.Empty(result.CreatedTables);
            Assert.Empty(result.RowsWritten);
            Assert.Empty(result.ChoiceListsLeftOut);
        }

        // ---- Every factory ----

        public static IEnumerable<object[]> BlankNames() => new[] { new object[] { "" }, new object[] { " " }, new object[] { null } };

        [Theory]
        [MemberData(nameof(BlankNames))]
        public void A_factory_refuses_a_blank_name_in_any_list(string blank)
        {
            string[] bad = { "A", blank };
            var error = new InvalidOperationException("x");

            Assert.Throws<ArgumentException>("created", () => TableCreationResult.Created(bad, null, null, null, null));
            Assert.Throws<ArgumentException>("rowsWritten", () => TableCreationResult.Created(new[] { "A" }, bad, null, null, null));
            Assert.Throws<ArgumentException>("present", () => TableCreationResult.Created(null, null, bad, null, null));
            Assert.Throws<ArgumentException>("rowsNotWritten", () => TableCreationResult.Created(null, null, new[] { "A" }, bad, null));
            Assert.Throws<ArgumentException>("choiceListsLeftOut", () => TableCreationResult.Created(null, null, null, null, bad));

            Assert.Throws<ArgumentException>("present", () => TableCreationResult.Blocked(TableCreationBlock.ProtectedView, bad));
            Assert.Throws<ArgumentException>("rowsNotWritten", () => TableCreationResult.Blocked(TableCreationBlock.ProtectedView, new[] { "A" }, bad));
            Assert.Throws<ArgumentException>("sheetsTaken", () => TableCreationResult.Blocked(TableCreationBlock.NamesTaken, sheetsTaken: bad));
            Assert.Throws<ArgumentException>("namesTaken", () => TableCreationResult.Blocked(TableCreationBlock.NamesTaken, namesTaken: bad));

            Assert.Throws<ArgumentException>("sheetsLeft", () => TableCreationResult.Failed(error, bad, null, null));
            Assert.Throws<ArgumentException>("present", () => TableCreationResult.Failed(error, null, bad, null));
            Assert.Throws<ArgumentException>("rowsNotWritten", () => TableCreationResult.Failed(error, null, new[] { "A" }, bad));
        }

        [Fact]
        public void A_factory_copies_its_lists()
        {
            var created = new List<string> { "A" };
            var present = new List<string> { "B" };
            var taken = new List<string> { "Mod A" };
            var left = new List<string> { "Mod C" };

            TableCreationResult made = TableCreationResult.Created(created, created, present, present, created);
            TableCreationResult blocked = TableCreationResult.Blocked(TableCreationBlock.NamesTaken, present, present, taken, taken);
            TableCreationResult failed = TableCreationResult.Failed(new InvalidOperationException("x"), left, present, present);
            created.Add("X");
            present.Add("Y");
            taken.Add("Z");
            left.Add("W");

            Assert.Equal(new[] { "A" }, made.CreatedTables);
            Assert.Equal(new[] { "A" }, made.RowsWritten);
            Assert.Equal(new[] { "A" }, made.ChoiceListsLeftOut);
            Assert.Equal(new[] { "B" }, made.PresentTables);
            Assert.Equal(new[] { "B" }, made.RowsNotWritten);
            Assert.Equal(new[] { "B" }, blocked.PresentTables);
            Assert.Equal(new[] { "B" }, blocked.RowsNotWritten);
            Assert.Equal(new[] { "B" }, failed.PresentTables);
            Assert.Equal(new[] { "Mod A" }, blocked.SheetsTaken);
            Assert.Equal(new[] { "Mod A" }, blocked.NamesTaken);
            Assert.Equal(new[] { "Mod C" }, failed.SheetsLeft);
            Assert.Equal(new[] { "B" }, failed.RowsNotWritten);
        }

        /// <summary>A host that answers <see cref="IModuleHost.TryGetService{T}"/> from the services a test adds.</summary>
        private sealed class ServiceHost : IModuleHost
        {
            private readonly Dictionary<Type, object> _services = new Dictionary<Type, object>();

            public void Add<T>(T service) where T : class => _services[typeof(T)] = service;

            public IModuleLog Log { get; } = new RecordingLog();
            public IDialogs Dialogs => null;
            public IUiDispatcher Ui => null;
            public CancellationToken ShutdownToken => CancellationToken.None;
            public Version HostVersion { get; } = new Version(1, 0, 1, 87);
            public mbi.platform.hosting.IShell Shell => null;

            public bool TryGetService<T>(out T service) where T : class
            {
                service = _services.TryGetValue(typeof(T), out object found) ? found as T : null;
                return service != null;
            }
        }

        /// <summary>An <see cref="IWorkbookTableCreation"/> that records each call and answers with one result.</summary>
        private sealed class RecordingTableCreation : IWorkbookTableCreation
        {
            private readonly TableCreationResult _answer;

            public RecordingTableCreation(TableCreationResult answer) { _answer = answer; }

            public List<(WorkbookRef, IReadOnlyList<TableSchema>, IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyDictionary<string, CellValue>>>)> Calls { get; } =
                new List<(WorkbookRef, IReadOnlyList<TableSchema>, IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyDictionary<string, CellValue>>>)>();

            public TableCreationResult Create(WorkbookRef workbook, IReadOnlyList<TableSchema> schemas,
                                              IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyDictionary<string, CellValue>>> startingRows)
            {
                Calls.Add((workbook, schemas, startingRows));
                return _answer;
            }
        }
    }
}

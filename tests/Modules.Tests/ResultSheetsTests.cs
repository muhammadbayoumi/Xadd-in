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
    /// The service through which a module writes its result sheet set (#638): how a module reaches it through its host,
    /// what each ending of a write carries, and the words after a write cut off midway (#533 item 1).
    /// </summary>
    public class ResultSheetsTests
    {
        private static readonly string Input = new string('a', 64);
        private static readonly WorkbookRef Piles = new WorkbookRef("wb-1", "Piles.xlsx");

        private static ResultSheetSet Set()
        {
            var stamp = new ResultStamp("RebarX results", new DateTimeOffset(2026, 12, 16, 9, 0, 0, TimeSpan.FromHours(2)), "0.1.0", 1,
                                        "Piles.xlsx", "Written by RebarX and rewritten whole at each press. Edits here are lost.");
            var columns = new[] { new ResultColumn("Member", ResultColumnKind.Text), new ResultColumn("Mass", ResultColumnKind.Number, "0.0") };
            var table = new ResultTable("RebarX_BBS", columns, new IReadOnlyList<CellValue>[] { new[] { CellValue.FromText("P1"), CellValue.FromNumber(10.5) } });
            return new ResultSheetSet(stamp, new[] { new ResultSheet("RebarX BBS", new[] { new ResultBlock("Bar bending schedule", null, table) }) });
        }

        // A refusal as the planner gives it: the schedule's table sits on a sheet the user renamed.
        private static ResultSheetRefusal TablesElsewhere()
        {
            ResultSheetSet set = Set();
            var names = new WorkbookNames(new[] { "Mine" }, new[] { new WorkbookTable("RebarX_BBS", "Mine") }, new string[0]);
            ResultSheetPlan plan = ResultSheetPlanner.Plan(set.Stamp, set.Sheets[0], names, _ => throw new InvalidOperationException("not asked"));
            Assert.Equal(ResultSheetRefusalKind.TablesElsewhere, plan.Refusal.Kind);
            return plan.Refusal;
        }

        private static WrittenResultSheet Sheet(string name = "RebarX BBS") =>
            new WrittenResultSheet(name, created: true, isDiverted: false, outputFingerprint: new string('b', 64),
                                   droppedTables: null, changedTables: null, pageSetupApplied: true);

        // ---- Reaching the service ----

        [Fact]
        public void A_module_reaches_the_service_through_its_host_and_writes_into_the_presss_workbook()
        {
            var service = new RecordingResultSheets(ResultSheetsWrite.Written(new[] { Sheet() }));
            var host = new ServiceHost();
            host.Add<IResultSheets>(service);
            ResultSheetSet set = Set();

            Assert.True(host.TryGetService(out IResultSheets found));
            ResultSheetsWrite result = found.Write(Piles, set, Input, ResultSheetAgreements.RecreateChangedTables);

            Assert.Equal(ResultSheetsWriteStatus.Written, result.Status);
            (WorkbookRef workbook, ResultSheetSet written, string input, ResultSheetAgreements agreed) = Assert.Single(service.Calls);
            Assert.Same(Piles, workbook);
            Assert.Same(set, written);
            Assert.Equal(Input, input);
            Assert.Equal(ResultSheetAgreements.RecreateChangedTables, agreed);
        }

        [Fact]
        public void A_host_without_the_service_answers_false_and_null()
        {
            Assert.False(new FakeHost().TryGetService(out IResultSheets service));
            Assert.Null(service);
        }

        [Fact]
        public void The_service_takes_no_com_object_and_gives_none_back()
        {
            // The module never sees a COM object (#638 part 1): every parameter and every member of the result is a platform
            // or base-library type, and none is object or an interop type.
            Type[] parameters = typeof(IResultSheets).GetMethods().SelectMany(m => m.GetParameters()).Select(p => p.ParameterType).ToArray();
            Type[] members = typeof(ResultSheetsWrite).GetProperties().Concat(typeof(WrittenResultSheet).GetProperties()).Select(p => p.PropertyType).ToArray();
            // The platform's two assemblies: its own and the project core's, where the tables are (#1956 task 1).
            Assembly[] platform = { typeof(IModuleHost).Assembly, typeof(TableSchema).Assembly };
            foreach (Type type in parameters.Concat(members).SelectMany(t => new[] { t }.Concat(t.GetGenericArguments())))
            {
                Assert.NotEqual(typeof(object), type);
                Assert.False(type.IsImport, type.FullName);
                Assert.True(platform.Contains(type.Assembly) || type.Assembly == typeof(string).Assembly, type.FullName);
            }
        }

        // ---- Written ----

        [Fact]
        public void Written_names_every_sheet_in_the_sets_order_and_nothing_else()
        {
            ResultSheetsWrite result = ResultSheetsWrite.Written(new[] { Sheet("A"), Sheet("B") });

            Assert.Equal(ResultSheetsWriteStatus.Written, result.Status);
            Assert.Equal(new[] { "A", "B" }, result.Sheets.Select(s => s.SheetName));
            Assert.Null(result.SheetName);
            Assert.Null(result.Refusal);
            Assert.Equal(ResultSheetsBlock.None, result.Block);
            Assert.Empty(result.Tables);
            Assert.Null(result.Error);
            Assert.Null(result.LeftSheet);
            Assert.Null(result.CutOffSheet);

            Assert.Throws<ArgumentException>(() => ResultSheetsWrite.Written(new WrittenResultSheet[0]));
            Assert.Throws<ArgumentNullException>(() => ResultSheetsWrite.Written(null));
            Assert.Throws<ArgumentException>(() => ResultSheetsWrite.Written(new WrittenResultSheet[] { null }));
        }

        [Fact]
        public void A_written_sheet_keeps_what_the_user_is_told()
        {
            var sheet = new WrittenResultSheet("RebarX BBS (2)", created: false, isDiverted: true, outputFingerprint: new string('c', 64),
                                               droppedTables: new[] { "RebarX_Old" }, changedTables: new[] { "RebarX_BBS" }, pageSetupApplied: false);

            Assert.Equal("RebarX BBS (2)", sheet.SheetName);
            Assert.False(sheet.Created);
            Assert.True(sheet.IsDiverted);
            Assert.Equal(new string('c', 64), sheet.OutputFingerprint);
            Assert.Equal(new[] { "RebarX_Old" }, sheet.DroppedTables);
            Assert.Equal(new[] { "RebarX_BBS" }, sheet.ChangedTables);
            Assert.False(sheet.PageSetupApplied);

            Assert.Empty(Sheet().DroppedTables);
            Assert.Empty(Sheet().ChangedTables);
            Assert.Throws<ArgumentException>(() => Sheet(" "));
            Assert.Throws<ArgumentException>(() => new WrittenResultSheet("S", true, false, "not a fingerprint", null, null, true));
        }

        // ---- Refused ----

        [Fact]
        public void Refused_carries_the_plans_refusal_and_the_sheet_and_writes_nothing()
        {
            ResultSheetRefusal refusal = TablesElsewhere();
            ResultSheetsWrite result = ResultSheetsWrite.Refused("RebarX BBS", refusal);

            Assert.Equal(ResultSheetsWriteStatus.Refused, result.Status);
            Assert.Same(refusal, result.Refusal);
            Assert.Equal("RebarX BBS", result.SheetName);
            Assert.Empty(result.Sheets);
            Assert.Equal(ResultSheetsBlock.None, result.Block);
            Assert.Null(result.CutOffSheet);

            Assert.Throws<ArgumentNullException>(() => ResultSheetsWrite.Refused("RebarX BBS", null));
            Assert.Throws<ArgumentException>(() => ResultSheetsWrite.Refused(null, refusal));
            Assert.Throws<ArgumentException>(() => ResultSheetsWrite.Refused(" ", refusal));
        }

        // ---- Blocked ----

        [Theory]
        [InlineData(ResultSheetsBlock.WorkbookClosed)]
        [InlineData(ResultSheetsBlock.ProtectedView)]
        [InlineData(ResultSheetsBlock.SharedWorkbook)]
        public void A_workbook_that_cannot_be_written_blocks_with_no_sheet(ResultSheetsBlock block)
        {
            ResultSheetsWrite result = ResultSheetsWrite.Blocked(block);

            Assert.Equal(ResultSheetsWriteStatus.Blocked, result.Status);
            Assert.Equal(block, result.Block);
            Assert.Null(result.SheetName);
            Assert.Empty(result.Sheets);
            Assert.Empty(result.Tables);
            Assert.Throws<ArgumentException>(() => ResultSheetsWrite.Blocked(block, "RebarX BBS"));
            Assert.Throws<ArgumentException>(() => ResultSheetsWrite.Blocked(block, ""));
        }

        [Theory]
        [InlineData(ResultSheetsBlock.StructureProtected)]
        [InlineData(ResultSheetsBlock.RowsDoNotFit)]
        public void A_sheet_that_cannot_be_written_blocks_under_its_name(ResultSheetsBlock block)
        {
            ResultSheetsWrite result = ResultSheetsWrite.Blocked(block, "RebarX BBS");

            Assert.Equal(ResultSheetsWriteStatus.Blocked, result.Status);
            Assert.Equal(block, result.Block);
            Assert.Equal("RebarX BBS", result.SheetName);
            Assert.Empty(result.Tables);
            Assert.Throws<ArgumentException>(() => ResultSheetsWrite.Blocked(block));
            Assert.Throws<ArgumentException>(() => ResultSheetsWrite.Blocked(block, "RebarX BBS", new[] { "RebarX_BBS" }));
        }

        [Fact]
        public void A_hidden_header_row_blocks_under_the_sheet_and_names_its_tables()
        {
            ResultSheetsWrite result = ResultSheetsWrite.Blocked(ResultSheetsBlock.HeaderRowHidden, "RebarX BBS", new[] { "RebarX_BBS", "RebarX_MassBySize" });

            Assert.Equal(ResultSheetsBlock.HeaderRowHidden, result.Block);
            Assert.Equal("RebarX BBS", result.SheetName);
            Assert.Equal(new[] { "RebarX_BBS", "RebarX_MassBySize" }, result.Tables);
            Assert.Throws<ArgumentException>(() => ResultSheetsWrite.Blocked(ResultSheetsBlock.HeaderRowHidden, "RebarX BBS"));
            Assert.Throws<ArgumentException>(() => ResultSheetsWrite.Blocked(ResultSheetsBlock.HeaderRowHidden, "RebarX BBS", new string[0]));
            Assert.Throws<ArgumentException>(() => ResultSheetsWrite.Blocked(ResultSheetsBlock.HeaderRowHidden, "RebarX BBS", new[] { "RebarX_BBS", " " }));
        }

        [Fact]
        public void None_and_a_block_outside_the_enum_are_not_blocks()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => ResultSheetsWrite.Blocked(ResultSheetsBlock.None, "RebarX BBS"));
            Assert.Throws<ArgumentOutOfRangeException>(() => ResultSheetsWrite.Blocked((ResultSheetsBlock)99, "RebarX BBS"));
        }

        // ---- Failed ----

        [Fact]
        public void A_failure_on_a_sheet_rewritten_in_place_names_it_cut_off()
        {
            var error = new InvalidOperationException("Excel refused the insert.");
            ResultSheetsWrite result = ResultSheetsWrite.Failed(new[] { Sheet("A") }, "RebarX BBS", cutOff: true, leftSheet: null, error: error,
                                                                possiblyDroppedTables: new[] { "RebarX_Old" });

            Assert.Equal(ResultSheetsWriteStatus.Failed, result.Status);
            Assert.Equal(new[] { "A" }, result.Sheets.Select(s => s.SheetName));
            Assert.Equal("RebarX BBS", result.SheetName);
            Assert.Equal("RebarX BBS", result.CutOffSheet);
            Assert.Equal(new[] { "RebarX_Old" }, result.PossiblyDroppedTables);
            Assert.Null(result.LeftSheet);
            Assert.Same(error, result.Error);
            Assert.Empty(ResultSheetsWrite.Failed(null, "RebarX BBS", cutOff: true, leftSheet: null, error: error).PossiblyDroppedTables);
            Assert.Throws<ArgumentException>(() => ResultSheetsWrite.Failed(null, "RebarX BBS", true, null, error, new[] { "RebarX_Old", " " }));
        }

        [Fact]
        public void A_failure_on_an_in_place_sheet_already_gone_cuts_nothing_off_and_loses_no_table()
        {
            // Open throws when the plan's sheet is no longer in the workbook (#642 quality S1): there is no sheet to name.
            var error = new InvalidOperationException("The workbook has no sheet named 'RebarX BBS'.");
            ResultSheetsWrite result = ResultSheetsWrite.Failed(null, "RebarX BBS", cutOff: false, leftSheet: null, error: error);

            Assert.Equal("RebarX BBS", result.SheetName);
            Assert.Null(result.CutOffSheet);
            Assert.Null(result.LeftSheet);
            Assert.Empty(result.PossiblyDroppedTables);
            Assert.Throws<ArgumentException>(() => ResultSheetsWrite.Failed(null, "RebarX BBS", false, null, error, new[] { "RebarX_Old" }));
        }

        [Fact]
        public void A_failure_on_a_sheet_added_cuts_nothing_off_and_names_the_sheet_Excel_would_not_delete()
        {
            var error = new InvalidOperationException("x");
            ResultSheetsWrite deleted = ResultSheetsWrite.Failed(null, "RebarX BBS", cutOff: false, leftSheet: null, error: error);
            ResultSheetsWrite left = ResultSheetsWrite.Failed(null, "RebarX BBS", cutOff: false, leftSheet: "RebarX BBS", error: error);

            Assert.Null(deleted.CutOffSheet);
            Assert.Null(deleted.LeftSheet);
            Assert.Empty(deleted.Sheets);
            Assert.Null(left.CutOffSheet);
            Assert.Equal("RebarX BBS", left.LeftSheet);

            // Only a sheet this write added is left; a sheet rewritten in place is cut off, never left.
            Assert.Throws<ArgumentException>(() => ResultSheetsWrite.Failed(null, "RebarX BBS", true, "RebarX BBS", error));
            Assert.Throws<ArgumentException>(() => ResultSheetsWrite.Failed(null, "RebarX BBS", false, "Other", error));
            Assert.Throws<ArgumentNullException>(() => ResultSheetsWrite.Failed(null, "RebarX BBS", true, null, null));
            Assert.Throws<ArgumentException>(() => ResultSheetsWrite.Failed(null, "", true, null, error));
            Assert.Throws<ArgumentException>(() => ResultSheetsWrite.Failed(new WrittenResultSheet[] { null }, "RebarX BBS", false, null, error));
        }

        // ---- #533 item 1: the words after a write cut off ----

        [Fact]
        public void The_words_after_a_cut_off_write_name_the_sheet_and_say_what_to_do()
        {
            Assert.Equal("RebarX couldn't finish the results", ResultSheetsCopy.CutOffTitle("RebarX"));
            Assert.Equal(
                "Writing stopped partway through the sheet 'RebarX BBS', so it may hold only part of the new results. Calculate again. " +
                "If RebarX then refuses the sheet, delete it or put its tables back as RebarX wrote them.",
                ResultSheetsCopy.CutOffBody("RebarX", "RebarX BBS"));

            Assert.Throws<ArgumentNullException>(() => ResultSheetsCopy.CutOffTitle(null));
            Assert.Throws<ArgumentNullException>(() => ResultSheetsCopy.CutOffBody(null, "RebarX BBS"));
            Assert.Throws<ArgumentNullException>(() => ResultSheetsCopy.CutOffBody("RebarX", null));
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

        /// <summary>An <see cref="IResultSheets"/> that records each call and answers with one result.</summary>
        private sealed class RecordingResultSheets : IResultSheets
        {
            private readonly ResultSheetsWrite _answer;

            public RecordingResultSheets(ResultSheetsWrite answer) { _answer = answer; }

            public List<(WorkbookRef, ResultSheetSet, string, ResultSheetAgreements)> Calls { get; } =
                new List<(WorkbookRef, ResultSheetSet, string, ResultSheetAgreements)>();

            public ResultSheetsWrite Write(WorkbookRef workbook, ResultSheetSet set, string inputFingerprint, ResultSheetAgreements agreed)
            {
                Calls.Add((workbook, set, inputFingerprint, agreed));
                return _answer;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbiXaddin.PlatformBridge;
using Xunit;

namespace Modules.Tests
{
    /// <summary>Exercises the writer's real decisions with no workbook.</summary>
    public class PrintedWriteTests
    {
        private static readonly string Retry = PrintedSheetMark.Text("Owner", "Form", new string('0', 64));

        private sealed class Hash : IContentHasher
        {
            string IContentHasher.Sha256Hex(string text) => new string('a', 64);
        }

        private static PrintedSheetPlan Plan(PrintedSheetAction action)
        {
            var form = new PrintedSheet("Form", "Arial", new[] { 20d, 20d }, new[] { 6d, 6d },
                new[] {
                    new PrintedCell(new SheetRange(1, 1, 1, 2), CellValue.FromText("'A"), 10, bottom: PrintedBorder.Thick),
                    new PrintedCell(new SheetRange(2, 2, 1, 1), CellValue.FromNumber(2), 10, top: PrintedBorder.Thin),
                    new PrintedCell(new SheetRange(2, 2, 2, 2), CellValue.FromText("B"), 10, top: PrintedBorder.Thin)
                }, new[] { 1, 1 });
            var found = action == PrintedSheetAction.Create ? Array.Empty<FoundPrintedSheet>() :
                new[] { new FoundPrintedSheet("Form", action == PrintedSheetAction.Keep ?
                    PrintedSheetMark.Text("Owner", "Form", form.Fingerprint(new Hash())) : Retry, form.Values) };
            return PrintedSheetPlanner.Plan("Owner", new[] { form }, found, found.Select(f => f.Name).ToArray(), new Hash()).Plans.Single();
        }

        private sealed class Steps : IPrintedSteps
        {
            internal readonly List<string> Calls = new List<string>();
            internal string Fail, Mark;
            internal bool RefuseDelete;
            internal object[,] Block;
            private void Call(string step)
            {
                Calls.Add(step);
                if (Fail == step || (RefuseDelete && step == "delete")) throw new InvalidOperationException(step);
            }

            void IPrintedSteps.Open(string name, bool create) { Call(create ? "add" : "open"); _added = create ? name : null; }
            private string _added;
            string IPrintedSteps.Added => _added;
            string IPrintedSteps.RemoveMark() { Call("remove"); return PrintedSheetMark.Text("Owner", "Form", new string('b', 64)); }
            void IPrintedSteps.FilterOff() => Call("filter");
            void IPrintedSteps.Clear() => Call("clear");
            void IPrintedSteps.ResetBreaks() => Call("reset");
            void IPrintedSteps.Formats() => Call("formats");
            void IPrintedSteps.Values(object[,] values) { Call("values"); Block = values; }
            void IPrintedSteps.Sizes() => Call("sizes");
            void IPrintedSteps.Merges() => Call("merges");
            void IPrintedSteps.Looks() => Call("looks");
            string IPrintedSteps.Address(SheetRange range) => range.FirstRow + "." + range.FirstColumn;
            void IPrintedSteps.Line(string address, PrintedSide side, PrintedBorder weight) => Call(weight + "-" + side + "-" + address);
            void IPrintedSteps.Page() => Call("page");
            void IPrintedSteps.Breaks() => Call("breaks");
            void IPrintedSteps.SetMark(string mark) { Call(mark == Retry ? "retry" : "mark"); Mark = mark; }
            void IPrintedSteps.Delete() => Call("delete");
            void IDisposable.Dispose() => Call("release");
        }

        private static ExcelResultWriteResult Run(Steps steps, PrintedSheetAction action, params string[] obsolete) =>
            PrintedWrite.Apply(new[] { Plan(action) }, obsolete, new List<ExcelResultSheetWritten> {
                new ExcelResultSheetWritten("Results", false, false, new string('a', 64), null, null, null) }, _ => steps);

        /// <summary>Keep never opens the sheet.</summary>
        [Fact]
        public void Keep_does_nothing()
        {
            var steps = new Steps();
            Assert.Equal(ExcelResultWriteStatus.Written, Run(steps, PrintedSheetAction.Keep).Status);
            Assert.Empty(steps.Calls);
        }

        /// <summary>Shared edges receive thin batches before thick ones.</summary>
        [Fact]
        public void Rewrite_orders_steps_and_escapes_only_the_write_block()
        {
            var steps = new Steps();
            Assert.Equal(ExcelResultWriteStatus.Written, Run(steps, PrintedSheetAction.Rewrite).Status);
            Assert.Equal("open remove filter clear reset formats values sizes merges looks Thin-Top-2.1,2.2 Thick-Bottom-1.1 page breaks mark release",
                string.Join(" ", steps.Calls));
            Assert.Equal("''A", steps.Block[0, 0]);
            Assert.Equal(2d, steps.Block[1, 0]);
            Assert.Equal("B", steps.Block[1, 1]);
            Assert.Equal(Plan(PrintedSheetAction.Rewrite).Mark, steps.Mark);
        }

        /// <summary>Failures after opening clean up a new sheet or preserve ownership for a retry.</summary>
        [Theory]
        [InlineData("formats")]
        [InlineData("values")]
        [InlineData("sizes")]
        [InlineData("merges")]
        [InlineData("looks")]
        [InlineData("Thin-Top-2.1,2.2")]
        [InlineData("Thick-Bottom-1.1")]
        [InlineData("mark")]
        public void Failed_write_recovers_by_action(string step)
        {
            var added = new Steps { Fail = step };
            var result = Run(added, PrintedSheetAction.Create);
            Assert.False(result.PrintedRewrite);
            Assert.Contains("delete", added.Calls);
            Assert.Contains("Form could not be added", ResultSheetsCopy.WhyNot(ResultSheetsMap.From(result, _ => true)));
            AssertRewriteFailure(step);
        }

        /// <summary>Clear and filter failures also need a retry mark.</summary>
        [Theory]
        [InlineData("filter")]
        [InlineData("clear")]
        public void CheckRewriteFailure(string step) => AssertRewriteFailure(step);

        private static void AssertRewriteFailure(string step)
        {
            var steps = new Steps { Fail = step };
            var result = Run(steps, PrintedSheetAction.Rewrite);
            Assert.True(result.PrintedRewrite);
            Assert.Equal(Retry, steps.Mark);
            Assert.Equal("Form", ResultSheetsMap.From(result, _ => true).CutOffSheet);
            Assert.DoesNotContain("delete", steps.Calls);
        }

        /// <summary>No cleanup of a sheet we never acquired, and a refused cleanup is reported.</summary>
        [Fact]
        public void Opening_and_cleanup_failures()
        {
            foreach (string failure in new[] { "open", "remove", "add" })
            {
                var steps = new Steps { Fail = failure };
                Assert.Equal(ExcelResultWriteStatus.Failed, Run(steps, failure == "add" ? PrintedSheetAction.Create : PrintedSheetAction.Rewrite).Status);
                Assert.Null(steps.Mark);
                Assert.DoesNotContain("delete", steps.Calls);
            }
            Assert.Equal("Form", Run(new Steps { Fail = "values", RefuseDelete = true }, PrintedSheetAction.Create).LeftSheet);
        }

        /// <summary>Page failures leave a written sheet that the planner will retry.</summary>
        [Theory]
        [InlineData("reset", false)]
        [InlineData("page", false)]
        [InlineData("breaks", false)]
        [InlineData("page", true)]
        [InlineData("breaks", true)]
        public void Page_errors_are_nonfatal(string step, bool create)
        {
            var steps = new Steps { Fail = step };
            var result = Run(steps, create ? PrintedSheetAction.Create : PrintedSheetAction.Rewrite);
            Assert.Equal(ExcelResultWriteStatus.Written, result.Status);
            Assert.Equal(step, result.Sheets.Last().PageSetupError.Message);
            Assert.Contains("breaks", steps.Calls);
            Assert.Equal(Retry, steps.Mark);
            Assert.Equal(new string('0', 64), result.Sheets.Last().OutputFingerprint);
        }

        /// <summary>Deletion is reported even if a later operation fails.</summary>
        [Fact]
        public void Deletions_and_protection()
        {
            var names = new[] { "Old", "More" };
            var plans = Array.Empty<PrintedSheetPlan>();
            var blocked = PrintedWrite.Check(null, plans, names, () => true, _ => false);
            Assert.Equal(ExcelResultWriteStatus.StructureProtected, blocked.Status);
            Assert.Contains("Old can't be deleted", ResultSheetsCopy.WhyNot(ResultSheetsMap.From(blocked, _ => true)));
            var success = Run(new Steps(), PrintedSheetAction.Keep, names);
            Assert.Equal(names, ResultSheetsMap.From(success, _ => true).DeletedSheets);
            int count = 0;
            var partial = PrintedWrite.Apply(plans, names, new List<ExcelResultSheetWritten>(),
                _ => new Steps { RefuseDelete = ++count == 2 });
            var mapped = ResultSheetsMap.From(partial, _ => true);
            Assert.Equal("Old", Assert.Single(mapped.DeletedSheets));
            Assert.Contains("More could not be deleted", ResultSheetsCopy.WhyNot(mapped));
        }

        /// <summary>Protection is checked before writing starts and only for rewrites.</summary>
        [Fact]
        public void Protected_form_keeps_its_mark()
        {
            var result = PrintedWrite.Check(null, new[] { Plan(PrintedSheetAction.Rewrite) }, Array.Empty<string>(), () => false, n => n == "Form");
            Assert.Contains("Unprotect", ResultSheetsCopy.WhyNot(ResultSheetsMap.From(result, _ => true)));
            Assert.Null(PrintedWrite.Check(null, new[] { Plan(PrintedSheetAction.Keep) }, Array.Empty<string>(), () => true, _ => true));
        }

        /// <summary>Every address fits and all cells survive splitting.</summary>
        [Fact]
        public void Batches_fit()
        {
            var cells = Enumerable.Range(1, 500).Select(i => "A" + i).ToArray();
            var batches = PrintedWrite.Batch(cells).ToArray();
            Assert.All(batches, b => Assert.InRange(b.Length, 1, 255));
            Assert.Equal(cells, batches.SelectMany(b => b.Split(',')));
        }

        /// <summary>Only discrepancies over half a pixel merit another assignment.</summary>
        [Fact]
        public void Width_correction()
        {
            Assert.Null(PrintedWrite.Correction(10, 60, 60.375));
            Assert.Null(PrintedWrite.Correction(10, 60, 0));
            Assert.Equal(8d, PrintedWrite.Correction(10, 60, 75));
        }
    }
}

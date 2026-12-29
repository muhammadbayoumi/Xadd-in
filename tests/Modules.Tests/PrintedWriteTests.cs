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
            void IPrintedSteps.PrintSize() => Call("size");
            void IPrintedSteps.Breaks() => Call("breaks");
            void IPrintedSteps.SetMark(string mark) { Call(mark == Retry ? "retry" : "mark"); Mark = mark; }
            void IPrintedSteps.Delete() => Call("delete");
            void IDisposable.Dispose() => Call("release");
        }

        private static ExcelResultWriteResult Run(Steps steps, PrintedSheetAction action, params string[] obsolete) =>
            PrintedWrite.Apply(new[] { Plan(action) }, obsolete, new List<ExcelResultSheetWritten> {
                new ExcelResultSheetWritten("Results", false, false, new string('a', 64), null, null, null) }, _ => steps);

        /// <summary>A form nearly as wide as A4 that is kept gets its size on paper, and nothing else of it is touched or told (#2936); a refusal leaves it for the next time.</summary>
        [Theory]
        [InlineData(null, "open size release")]
        [InlineData("open", "open release")]
        [InlineData("size", "open size release")]
        public void Keep_gives_a_wide_form_its_size_on_paper_and_no_more(string refused, string calls)
        {
            var form = new PrintedSheet("Form", "Arial", new[] { 199d }, new[] { 6d }, new[] { new PrintedCell(new SheetRange(1, 1, 1, 1), CellValue.FromText("A"), 10) }, new[] { 1 }, 5);
            var found = new[] { new FoundPrintedSheet("Form", PrintedSheetMark.Text("Owner", "Form", form.Fingerprint(new Hash())), form.Values) };
            var plan = PrintedSheetPlanner.Plan("Owner", new[] { form }, found, new[] { "Form" }, new Hash()).Plans.Single();
            Assert.Equal(PrintedSheetAction.Keep, plan.Action);
            var steps = new Steps { Fail = refused };
            var written = new List<ExcelResultSheetWritten>();

            var result = PrintedWrite.Apply(new[] { plan }, Array.Empty<string>(), written, _ => steps);

            Assert.Equal(calls, string.Join(" ", steps.Calls));
            Assert.Equal(ExcelResultWriteStatus.Written, result.Status);
            Assert.Empty(written);
        }

        /// <summary>Keep never opens a sheet that is printed at its full size.</summary>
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

        /// <summary>A form to add is stopped by the same protection, and before one to delete is named.</summary>
        [Fact]
        public void A_form_to_add_needs_the_structure()
        {
            var add = new[] { Plan(PrintedSheetAction.Create) };
            var blocked = PrintedWrite.Check(null, add, new[] { "Old" }, () => true, _ => false);
            Assert.Equal((ExcelResultWriteStatus.StructureProtected, "Form", false), (blocked.Status, blocked.SheetName, blocked.Deleting));
            Assert.Contains("Form can't be added", ResultSheetsCopy.WhyNot(ResultSheetsMap.From(blocked, _ => true)));
            Assert.Null(PrintedWrite.Check(null, add, new[] { "Old" }, () => false, _ => false));
        }

        /// <summary>Excel would delete it all the same, with no question.</summary>
        [Fact]
        public void A_protected_form_of_a_type_that_is_gone_is_not_deleted()
        {
            var blocked = PrintedWrite.Check(null, Array.Empty<PrintedSheetPlan>(), new[] { "Old", "More" }, () => false, n => n == "More");
            Assert.Equal((ExcelResultWriteStatus.SheetProtected, "More"), (blocked.Status, blocked.SheetName));
        }

        /// <summary>Each side's line goes to its own side.</summary>
        [Fact]
        public void Lines_go_to_their_own_side()
        {
            var form = new PrintedSheet("Form", "Arial", new[] { 20d, 20d }, new[] { 6d, 6d }, new[]
            {
                new PrintedCell(new SheetRange(1, 1, 1, 1), CellValue.Empty, 10, left: PrintedBorder.Thin), new PrintedCell(new SheetRange(1, 1, 2, 2), CellValue.Empty, 10, right: PrintedBorder.Thin),
                new PrintedCell(new SheetRange(2, 2, 1, 1), CellValue.Empty, 10, top: PrintedBorder.Thick), new PrintedCell(new SheetRange(2, 2, 2, 2), CellValue.Empty, 10, bottom: PrintedBorder.Thick),
            }, new[] { 2 });
            var steps = new Steps();
            var plan = PrintedSheetPlanner.Plan("Owner", new[] { form }, Array.Empty<FoundPrintedSheet>(), Array.Empty<string>(), new Hash()).Plans;
            PrintedWrite.Apply(plan, Array.Empty<string>(), new List<ExcelResultSheetWritten>(), _ => steps);
            Assert.Equal("Thin-Left-1.1 Thin-Right-1.2 Thick-Top-2.1 Thick-Bottom-2.2", string.Join(" ", steps.Calls.Where(c => c.StartsWith("Thi"))));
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

        /// <summary>
        /// As Excel makes a width of digits: whole pixels, of digits as wide as the workbook's own font has them, and a margin beside them. Whatever the font, the form
        /// ends as wide as it is meant, within a pixel.
        /// </summary>
        [Theory]
        [InlineData(7, 5, 1)]
        [InlineData(8, 5, 4)]
        [InlineData(9, 7, 4)]
        [InlineData(12, 7, 4)]
        public void A_width_fits_under_another_font(int digit, int margin, int most)
        {
            foreach (int pixels in new[] { 23, 38, 76, 189 })
            {
                int times = 0;
                double last = 0, wanted = pixels * 0.75;
                PrintedWrite.FitWidth((pixels - 5) / 7.0, wanted, width =>
                {
                    times++;
                    return last = (Math.Floor(width * digit + 0.5) + margin) * 0.75;
                });
                Assert.InRange(times, 1, most);
                Assert.InRange(Math.Abs(last - wanted), 0, 0.75);
            }
        }

        /// <summary>One that never comes out as meant, as where a sheet's columns are held, does not keep Excel busy for good.</summary>
        [Fact]
        public void A_width_that_never_fits_is_given_up()
        {
            int times = 0;
            PrintedWrite.FitWidth(5, 30, _ => ++times > 9 ? 30 : 60);
            Assert.Equal(4, times);
        }

        /// <summary>One that Excel cannot measure is set once.</summary>
        [Fact]
        public void A_width_that_is_not_told_is_left()
        {
            int times = 0;
            PrintedWrite.FitWidth(5, 30, _ => { times++; return 0; });
            Assert.Equal(1, times);
        }
    }
}

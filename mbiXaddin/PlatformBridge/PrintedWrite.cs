// PrintedWrite.cs: which steps write, rewrite and delete the printed sheets of a workbook (#2641), and what a failure at each leaves. COM-free, so Modules.Tests
// runs it on steps that stand in for Excel's (ExcelPrintedSheets.ExcelPrintedSteps).

using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;

namespace mbiXaddin.PlatformBridge
{
    internal enum PrintedSide { Left, Top, Right, Bottom }

    // One disposable worksheet handle. The caller owns the workbook.
    internal interface IPrintedSteps : IDisposable
    {
        void Open(string name, bool create);
        string Added { get; }
        string RemoveMark();
        void FilterOff();
        void Clear();
        void ResetBreaks();
        void Formats();
        void Values(object[,] values);
        void Sizes();
        void Merges();
        void Looks();
        string Address(SheetRange range);
        void Line(string address, PrintedSide side, PrintedBorder weight);
        void Page();
        void PrintSize();
        void Breaks();
        void SetMark(string mark);
        void Delete();
    }

    /// <summary>Applies the core's printed plans inside the writer's fast-write scope.</summary>
    internal static class PrintedWrite
    {
        internal static ExcelResultWriteResult Check(string resultToAdd, IReadOnlyList<PrintedSheetPlan> plans,
            IReadOnlyList<string> obsolete, Func<bool> structureProtected, Func<string, bool> sheetProtected)
        {
            string add = resultToAdd ?? plans.FirstOrDefault(p => p.Action == PrintedSheetAction.Create)?.SheetName;
            string change = add ?? obsolete.FirstOrDefault();
            if (change != null && structureProtected())
                return new ExcelResultWriteResult(ExcelResultWriteStatus.StructureProtected, sheetName: change, deleting: add == null);

            // Excel deletes a protected sheet without a word, and the user protected this one for a reason.
            string locked = plans.Where(p => p.Action == PrintedSheetAction.Rewrite).Select(p => p.SheetName).Concat(obsolete).FirstOrDefault(sheetProtected);
            return locked == null ? null : new ExcelResultWriteResult(ExcelResultWriteStatus.SheetProtected, sheetName: locked);
        }

        internal static ExcelResultWriteResult Apply(IReadOnlyList<PrintedSheetPlan> plans, IReadOnlyList<string> obsolete,
            List<ExcelResultSheetWritten> written, Func<PrintedSheet, IPrintedSteps> steps)
        {
            foreach (var plan in plans)
            {
                if (plan.Action == PrintedSheetAction.Keep)
                {
                    PrintSize(plan, steps);
                    continue;
                }
                bool create = plan.Action == PrintedSheetAction.Create;
                using (var sheet = steps(plan.Sheet))
                {
                    string old = null;
                    Exception pageError = null;
                    void TryPage(Action apply)
                    {
                        try { apply(); }
                        catch (Exception ex) { pageError = pageError ?? ex; }
                    }

                    try
                    {
                        sheet.Open(plan.SheetName, create);
                        if (!create)
                        {
                            old = sheet.RemoveMark();
                            if (old == null) throw new InvalidOperationException("The printed sheet mark is missing.");
                            sheet.FilterOff();
                            sheet.Clear();
                            TryPage(sheet.ResetBreaks);
                        }
                        sheet.Formats();
                        object[,] values = plan.Sheet.Values();
                        foreach (var cell in plan.Sheet.Cells)
                        {
                            int row = cell.Range.FirstRow - 1, column = cell.Range.FirstColumn - 1;
                            if (values[row, column] is string text && text.StartsWith("'", StringComparison.Ordinal))
                                values[row, column] = "'" + text;
                        }
                        sheet.Values(values);
                        sheet.Sizes();
                        sheet.Merges();
                        sheet.Looks();
                        Lines(sheet, plan.Sheet.Cells, PrintedBorder.Thin);
                        Lines(sheet, plan.Sheet.Cells, PrintedBorder.Thick);
                        TryPage(sheet.Page);
                        TryPage(sheet.Breaks);
                        string mark = pageError == null ? plan.Mark : Retry(plan.Mark);
                        sheet.SetMark(mark);
                        PrintedSheetMark.TryRead(mark, out _, out _, out string hash);
                        written.Add(new ExcelResultSheetWritten(plan.SheetName, create,
                            !string.Equals(plan.SheetName, plan.Sheet.Name, StringComparison.OrdinalIgnoreCase), hash, null, null, pageError));
                    }
                    catch (Exception ex)
                    {
                        string left = null;
                        if (create && sheet.Added != null)
                        {
                            try { sheet.Delete(); }
                            catch (Exception) { left = sheet.Added; }
                        }
                        else if (old != null)
                        {
                            try { sheet.SetMark(Retry(old)); }
                            catch (Exception) { /* Preserve the original failure. */ }
                        }
                        return new ExcelResultWriteResult(ExcelResultWriteStatus.Failed, written, left ?? plan.SheetName,
                            error: ex, leftSheet: left, printedRewrite: !create);
                    }
                }
            }

            var deleted = new List<string>();
            foreach (string name in obsolete)
            {
                using (var sheet = steps(null))
                {
                    try
                    {
                        sheet.Open(name, false);
                        sheet.Delete();
                        deleted.Add(name);
                    }
                    catch (Exception ex)
                    {
                        return new ExcelResultWriteResult(ExcelResultWriteStatus.Failed, written, name, error: ex,
                            deleting: true, deletedSheets: deleted);
                    }
                }
            }
            return new ExcelResultWriteResult(ExcelResultWriteStatus.Written, written, deletedSheets: deleted);
        }

        // A form from before the size (#2936) is printed at 100%, its last columns on a page of their own. It gets the size, and nothing else of it changes: what the user
        // added to it stays. Where Excel refuses, as on a protected sheet, it stays as it was, and the next calculation looks again.
        private static void PrintSize(PrintedSheetPlan plan, Func<PrintedSheet, IPrintedSteps> steps)
        {
            if (plan.Sheet.PrintPercent == 100) return;
            try
            {
                using (var sheet = steps(plan.Sheet))
                {
                    sheet.Open(plan.SheetName, false);
                    sheet.PrintSize();
                }
            }
            catch (Exception) { }
        }

        private static string Retry(string mark)
        {
            PrintedSheetMark.TryRead(mark, out string owner, out string name, out _);
            return PrintedSheetMark.Text(owner, name, new string('0', 64));
        }

        private static void Lines(IPrintedSteps sheet, IEnumerable<PrintedCell> cells, PrintedBorder weight)
        {
            void Side(PrintedSide side, Func<PrintedCell, PrintedBorder> border)
            {
                foreach (string batch in Batch(cells.Where(c => border(c) == weight).Select(c => sheet.Address(c.Range))))
                    sheet.Line(batch, side, weight);
            }
            Side(PrintedSide.Left, c => c.Left);
            Side(PrintedSide.Top, c => c.Top);
            Side(PrintedSide.Right, c => c.Right);
            Side(PrintedSide.Bottom, c => c.Bottom);
        }

        internal static IEnumerable<string> Batch(IEnumerable<string> addresses)
        {
            string batch = "";
            foreach (string address in addresses)
            {
                if (address.Length > 255) throw new ArgumentException("Range address too long.", nameof(addresses));
                if (batch.Length != 0 && batch.Length + address.Length + 1 > 255)
                {
                    yield return batch;
                    batch = "";
                }
                batch = batch.Length == 0 ? address : batch + "," + address;
            }
            if (batch.Length != 0) yield return batch;
        }

        /// <summary>
        /// Gives a column its width where the workbook's own font has other digits than Calibri 11. Excel counts a width in digits, and puts a margin beside them
        /// that does not grow with it, so one correction is not enough: it is measured again, at most three times.
        /// </summary>
        /// <param name="width">The width in digits of Calibri 11.</param>
        /// <param name="wanted">The width in points.</param>
        /// <param name="set">Sets a width in digits, and says how many points came of it.</param>
        internal static void FitWidth(double width, double wanted, Func<double, double> set)
        {
            for (int left = 3; ; left--)
            {
                double actual = set(width);
                if (left == 0 || !(actual > 0) || Math.Abs(actual - wanted) <= 0.375) return;
                width = Math.Min(255, width * wanted / actual);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.hosting;

namespace mbi.platform.editing
{
    /// <summary>The hidden, sheet-scoped name that identifies a printed sheet.</summary>
    public static class PrintedSheetMark
    {
        /// <summary>The local defined name.</summary>
        public const string Name = "mbi.PrintedSheet";

        /// <summary>Records the stamp title, actual destination and printed content fingerprint.</summary>
        public static string Text(string owner, string sheetName, string fingerprint) =>
            owner + "|" + sheetName + "|" + fingerprint;

        /// <summary>Reads the outside fields first because the sheet name can contain a vertical bar.</summary>
        public static bool TryRead(string text, out string owner, out string sheetName, out string fingerprint)
        {
            owner = sheetName = fingerprint = null;
            if (string.IsNullOrEmpty(text)) return false;
            int first = text.IndexOf('|'), last = text.LastIndexOf('|');
            if (first <= 0 || last <= first + 1) return false;
            string hash = text.Substring(last + 1);
            if (!ResultSheetWrite.IsFingerprint(hash)) return false;
            owner = text.Substring(0, first);
            sheetName = text.Substring(first + 1, last - first - 1);
            fingerprint = hash;
            return true;
        }
    }

    /// <summary>A workbook sheet whose values the host can supply on demand.</summary>
    public sealed class FoundPrintedSheet
    {
        /// <summary>Captures the current name and local mark without reading cells.</summary>
        public FoundPrintedSheet(string name, string mark, Func<object[,]> values)
        {
            Name = name;
            Mark = mark;
            Values = values;
        }

        /// <summary>The current sheet name.</summary>
        public string Name { get; }
        /// <summary>The local mark text, or null when absent.</summary>
        public string Mark { get; }
        /// <summary>Reads the printed rectangle.</summary>
        public Func<object[,]> Values { get; }
    }

    /// <summary>What the host should do with a wanted sheet.</summary>
    public enum PrintedSheetAction
    {
        /// <summary>Write a new sheet.</summary>
        Create,
        /// <summary>Replace changed content on an owned sheet.</summary>
        Rewrite,
        /// <summary>Leave matching content in place.</summary>
        Keep
    }

    /// <summary>The destination and action for one printed sheet.</summary>
    public sealed class PrintedSheetPlan
    {
        internal PrintedSheetPlan(PrintedSheet sheet, string sheetName, PrintedSheetAction action, string mark)
        {
            Sheet = sheet;
            SheetName = sheetName;
            Action = action;
            Mark = mark;
        }

        /// <summary>The requested content.</summary>
        public PrintedSheet Sheet { get; }
        /// <summary>The actual destination name.</summary>
        public string SheetName { get; }
        /// <summary>The action for this destination.</summary>
        public PrintedSheetAction Action { get; }
        /// <summary>The mark for the destination after writing.</summary>
        public string Mark { get; }
    }

    /// <summary>Allocates printed sheets and identifies obsolete sheets of the same owner.</summary>
    public static class PrintedSheetPlanner
    {
        /// <summary>Returns plans in request order and the names of unclaimed owned sheets.</summary>
        public static (IReadOnlyList<PrintedSheetPlan> Plans, IReadOnlyList<string> ToDelete) Plan(
            string owner, IReadOnlyList<PrintedSheet> wanted, IReadOnlyList<FoundPrintedSheet> found,
            IReadOnlyCollection<string> sheetNames, IContentHasher hasher)
        {
            if (wanted == null) throw new ArgumentNullException(nameof(wanted));
            var ours = new Dictionary<string, (FoundPrintedSheet Sheet, string Hash)>(ExcelNames.Comparer);
            foreach (var sheet in found)
                if (PrintedSheetMark.TryRead(sheet.Mark, out var title, out var name, out var hash)
                    && title == owner && ExcelNames.Comparer.Equals(name, sheet.Name))
                    ours.Add(sheet.Name, (sheet, hash));

            var plans = new PrintedSheetPlan[wanted.Count];
            bool Take(int index, string candidate)
            {
                if (!ours.TryGetValue(candidate, out var old)) return false;
                ours.Remove(candidate);
                var sheet = wanted[index];
                string fingerprint = sheet.Fingerprint(hasher);
                bool keep = old.Hash == fingerprint && SameValues(sheet.Values(), old.Sheet.Values());
                plans[index] = new PrintedSheetPlan(sheet, old.Sheet.Name,
                    keep ? PrintedSheetAction.Keep : PrintedSheetAction.Rewrite,
                    PrintedSheetMark.Text(owner, old.Sheet.Name, fingerprint));
                return true;
            }

            // Reserve all exact matches before a numbered match can take another sheet's name.
            for (int i = 0; i < wanted.Count; i++) Take(i, wanted[i].Name);
            for (int i = 0; i < wanted.Count && ours.Count > 0; i++)
                if (plans[i] == null)
                    for (int n = 2; n <= ResultSheetPlanner.LastNumber; n++)
                        if (Take(i, ExcelNames.NumberedSheetName(wanted[i].Name, n))) break;

            var occupied = new HashSet<string>(sheetNames, ExcelNames.Comparer);
            for (int i = 0; i < wanted.Count; i++)
            {
                if (plans[i] != null) continue;
                var sheet = wanted[i];
                string destination = sheet.Name;
                for (int n = 2; !occupied.Add(destination); n++)
                {
                    if (n > ResultSheetPlanner.LastNumber) throw new InvalidOperationException("No free printed sheet name.");
                    destination = ExcelNames.NumberedSheetName(sheet.Name, n);
                }
                plans[i] = new PrintedSheetPlan(sheet, destination, PrintedSheetAction.Create,
                    PrintedSheetMark.Text(owner, destination, sheet.Fingerprint(hasher)));
            }
            return (plans, ours.Keys.ToArray());
        }

        private static bool SameValues(object[,] expected, object[,] actual)
        {
            if (actual == null || expected.GetLength(0) != actual.GetLength(0)
                || expected.GetLength(1) != actual.GetLength(1)) return false;
            int top = actual.GetLowerBound(0), left = actual.GetLowerBound(1);
            for (int r = 0; r < expected.GetLength(0); r++)
                for (int c = 0; c < expected.GetLength(1); c++)
                    if (!Equals(expected[r, c] ?? "", actual[top + r, left + c] ?? "")) return false;
            return true;
        }
    }
}

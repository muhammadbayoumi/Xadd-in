using System;
using System.Linq;
using mbi.platform.editing;
using Xunit;
using static Platform.Tests.Editing.Bbs;

namespace Platform.Tests.Editing
{
    /// <summary>Ownership, name allocation and value checks for printed sheets.</summary>
    public class PrintedSheetPlanTests
    {
        private const string Name = "P1 bar schedule";
        private static readonly string Owner = Stamp().Title;
        private static readonly string OtherHash = new string('a', 64);
        private static PrintedSheet Form(string name = Name) =>
            new PrintedSheet(name, "Arial", new[] { 20.0, 20.0, 20.0 }, new[] { 6.0 },
                new[] { new PrintedCell(new SheetRange(1, 1, 1, 1), N(2), 10),
                        new PrintedCell(new SheetRange(1, 1, 2, 2), T(""), 10) }, new[] { 1 });

        private static string Hash(PrintedSheet sheet) => sheet.Fingerprint(Sha256Hasher.Instance);
        private static object[,] Unread() => throw new InvalidOperationException("Unexpected value read");
        private static FoundPrintedSheet Ours(PrintedSheet sheet, string name, Func<object[,]> read = null) =>
            new FoundPrintedSheet(name, PrintedSheetMark.Text(Owner, name, Hash(sheet)), read ?? sheet.Values);

        private static (System.Collections.Generic.IReadOnlyList<PrintedSheetPlan> Plans,
                        System.Collections.Generic.IReadOnlyList<string> ToDelete)
            Plan(PrintedSheet[] wanted, params FoundPrintedSheet[] found) =>
                PrintedSheetPlanner.Plan(Owner, wanted, found, found.Select(s => s.Name).ToArray(), Sha256Hasher.Instance);

        /// <summary>Only the outside separators delimit the sheet name.</summary>
        [Fact]
        public void Mark_round_trips_punctuation()
        {
            const string name = "P|1's \"sheet\"";
            Assert.Equal("mbi.PrintedSheet", PrintedSheetMark.Name);
            string text = PrintedSheetMark.Text(Owner, name, OtherHash);
            Assert.Equal(Owner + "|" + name + "|" + OtherHash, text);
            Assert.True(PrintedSheetMark.TryRead(text, out var owner, out var sheet, out var hash));
            Assert.Equal((Owner, name, OtherHash), (owner, sheet, hash));
        }

        /// <summary>Partial marks give no ownership.</summary>
        [Fact]
        public void Bad_marks_are_refused()
        {
            foreach (string text in new[] { null, "", "|", "A|B", "A|B|", "A|B|" + new string('1', 63), "A|B|" + new string('z', 64) })
                Assert.False(PrintedSheetMark.TryRead(text, out _, out _, out _));
        }

        /// <summary>A changed fingerprint alone requires a rewrite.</summary>
        [Fact]
        public void Different_hash_skips_values()
        {
            var sheet = Form();
            var old = new FoundPrintedSheet(Name, PrintedSheetMark.Text(Owner, Name, OtherHash), Unread);
            var plan = Assert.Single(Plan(new[] { sheet }, old).Plans);
            Assert.Equal(PrintedSheetAction.Rewrite, plan.Action);
            Assert.Equal(PrintedSheetMark.Text(Owner, Name, Hash(sheet)), plan.Mark);
        }

        /// <summary>Check written cells and gaps, allowing Excel to return null for empty text.</summary>
        [Theory]
        [InlineData(0, 2.0, PrintedSheetAction.Keep)]
        [InlineData(0, 3.0, PrintedSheetAction.Rewrite)]
        [InlineData(1, null, PrintedSheetAction.Keep)]
        [InlineData(2, "added", PrintedSheetAction.Rewrite)]
        public void Matching_hash_still_checks_values(int column, object value, PrintedSheetAction expected)
        {
            var sheet = Form();
            var values = sheet.Values();
            Assert.Equal("", values[0, 1]);
            values[0, column] = value;
            var plan = Assert.Single(Plan(new[] { sheet }, Ours(sheet, Name.ToLowerInvariant(), () => values)).Plans);
            Assert.Equal(expected, plan.Action);
            Assert.Equal(Name.ToLowerInvariant(), plan.SheetName);
        }

        /// <summary>Unmarked, foreign, copied and renamed sheets remain untouched.</summary>
        [Fact]
        public void User_sheets_are_neither_taken_nor_deleted()
        {
            var sheet = Form();
            string mark = PrintedSheetMark.Text(Owner, Name, Hash(sheet));
            var found = new[] { new FoundPrintedSheet(Name.ToLowerInvariant(), null, Unread),
                new FoundPrintedSheet(Name + " (2)", mark, Unread),
                new FoundPrintedSheet(Name + " (3)", PrintedSheetMark.Text("Other", Name + " (3)", Hash(sheet)), Unread),
                new FoundPrintedSheet("Renamed", mark, Unread) };
            var result = Plan(new[] { sheet }, found);
            Assert.Empty(result.ToDelete);
            var plan = Assert.Single(result.Plans);
            Assert.Equal(PrintedSheetAction.Create, plan.Action);
            Assert.Equal(Name + " (4)", plan.SheetName);
            Assert.Empty(Plan(Array.Empty<PrintedSheet>(), found).ToDelete);
        }

        /// <summary>A diverted sheet is marked with its destination and reused on the next save.</summary>
        [Theory]
        [InlineData(2)]
        [InlineData(3)]
        public void Next_save_keeps_numbered_sheet(int number)
        {
            var sheet = Form();
            var found = new[] { new FoundPrintedSheet(Name, null, Unread), new FoundPrintedSheet(Name + " (2)", null, Unread) }
                .Take(number - 1).ToList();
            var first = Assert.Single(Plan(new[] { sheet }, found.ToArray()).Plans);
            Assert.Equal(Name + " (" + number + ")", first.SheetName);
            Assert.Equal(PrintedSheetAction.Create, first.Action);
            found.Add(new FoundPrintedSheet(first.SheetName, first.Mark, sheet.Values));
            var next = Assert.Single(Plan(new[] { sheet }, found.ToArray()).Plans);
            Assert.Equal(first.SheetName, next.SheetName);
            Assert.Equal(PrintedSheetAction.Keep, next.Action);
        }

        /// <summary>Each exact name wins before numbered matches, even if only the second exists.</summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Exact_names_win(bool both)
        {
            var wanted = new[] { Form("P1"), Form("P1 (2)") };
            var found = wanted.Skip(both ? 0 : 1).Select(s => Ours(s, s.Name)).ToArray();
            var plans = Plan(wanted, found).Plans;
            Assert.Equal(wanted, plans.Select(p => p.Sheet));
            Assert.Equal(wanted.Select(s => s.Name), plans.Select(p => p.SheetName));
            Assert.Equal(both ? PrintedSheetAction.Keep : PrintedSheetAction.Create, plans[0].Action);
            Assert.Equal(PrintedSheetAction.Keep, plans[1].Action);
        }

        /// <summary>Only unclaimed owned sheets go, even when none are wanted.</summary>
        [Fact]
        public void Lowest_number_wins_and_obsolete_sheets_go()
        {
            var sheet = Form();
            var found = new[] { Ours(sheet, Name + " (3)", Unread), Ours(sheet, Name + " (2)"),
                                Ours(sheet, "Gone", Unread), new FoundPrintedSheet("User", null, Unread) };
            var result = Plan(new[] { sheet }, found);
            Assert.Equal(Name + " (2)", Assert.Single(result.Plans).SheetName);
            Assert.Equal(new[] { Name + " (3)", "Gone" }, result.ToDelete);
            Assert.Equal(found.Take(3).Select(s => s.Name), Plan(Array.Empty<PrintedSheet>(), found).ToDelete);
            Assert.Throws<ArgumentNullException>(() => Plan(null, found));
        }

        /// <summary>Reserve pending names and avoid collisions after truncation.</summary>
        [Fact]
        public void Long_names_share_a_numbering_sequence()
        {
            string stem = new string('x', 27);
            var names = new[] { stem + "1234", stem + "5678" };
            var result = PrintedSheetPlanner.Plan(Owner, names.Select(Form).ToArray(), Array.Empty<FoundPrintedSheet>(), names, Sha256Hasher.Instance);
            Assert.Equal(new[] { stem + " (2)", stem + " (3)" }, result.Plans.Select(p => p.SheetName));
        }

        /// <summary>Number 1000 is the last available destination.</summary>
        [Fact]
        public void Numbering_is_bounded()
        {
            var names = Enumerable.Range(2, 999).Select(n => Name + " (" + n + ")").Append(Name).ToArray();
            Assert.Throws<InvalidOperationException>(() =>
                PrintedSheetPlanner.Plan(Owner, new[] { Form() }, Array.Empty<FoundPrintedSheet>(), names, Sha256Hasher.Instance));
        }
    }
}

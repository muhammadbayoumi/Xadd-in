using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.platform.window;

namespace mbi.window.pages
{
    /// <summary>A value of the other side that stands where the user had typed another one.</summary>
    internal sealed class TakenValue
    {
        internal TakenValue(string tableId, string row, string header, CellValue here, CellValue there)
        {
            TableId = tableId;
            Row = row;
            Header = header;
            Here = here;
            There = there;
        }

        internal string TableId { get; }

        /// <summary>The name its row has now.</summary>
        internal string Row { get; }

        internal string Header { get; }

        /// <summary>What was typed here.</summary>
        internal CellValue Here { get; }

        /// <summary>What stands now, with the names of this window: a pile whose type was renamed here names it by the new name.</summary>
        internal CellValue There { get; }
    }

    /// <summary>
    /// What a window says of a join of a project with what another program made of its file (#1956, section 4.1, pictures 09, 10, 21 and 23).
    /// No value changes silently (#1839): each sentence names the row, and what became of it.
    /// </summary>
    internal sealed class JoinWords
    {
        // As many are named, and the rest counted.
        private const int Few = 3;

        private readonly IProduct _product;
        private readonly string _there;

        /// <summary>The words for one product's projects.</summary>
        /// <param name="product">The product.</param>
        /// <param name="there">The other side, as a sentence names it: "the file", or "Excel".</param>
        internal JoinWords(IProduct product, string there)
        {
            _product = product;
            _there = there;
        }

        /// <summary>"P1, P2 and P3".</summary>
        internal static string All(IReadOnlyList<string> names) =>
            names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[names.Count - 1];

        private static string Some(IReadOnlyList<string> names, string between) =>
            string.Join(between, names.Take(Few)) + (names.Count > Few ? " and " + Counts.Number(names.Count - Few) + " more" : "");

        // A row of two keys, such as a zone, is "P1 / 2".
        private static string Row(string key) => string.IsNullOrEmpty(key) ? "A row with no name" : string.Join(" / ", key.Split('\u001F'));

        // The one row of a table with no key, such as the settings, goes by its table's name.
        private string Row(string tableId, string key) => _product.Format.Tables.First(t => t.TableId == tableId).KeyHeaders.Count == 0 ? Table(tableId) : Row(key);

        // Its sheet's name, without the product's, which every sheet of it begins with.
        private string Table(string tableId)
        {
            string name = _product.Format.Tables.First(t => t.TableId == tableId).Layout.SheetName, before = _product.Name + " ";
            return name.StartsWith(before, StringComparison.Ordinal) ? name.Substring(before.Length) : name;
        }

        private string Value(string tableId, string header, CellValue value) => value.IsBlank ? "a blank"
            : new TableCells(_product.Format.Tables.First(t => t.TableId == tableId), NumberFormatInfo.InvariantInfo).Shown(header, value);

        private static string Upper(string text) => char.ToUpperInvariant(text[0]) + text.Substring(1);

        /// <summary>"Read from the file: 2 rows added and 1 deleted in Piles, 5 values changed in Pile types."</summary>
        internal string News(IEnumerable<JoinArrival> arrivals) => "Read from " + _there + ": " + string.Join(", ", arrivals.Select(a =>
        {
            var parts = new List<string>();
            if (a.Added > 0) parts.Add(Counts.Of(a.Added, "row") + " added");
            if (a.Deleted > 0) parts.Add((a.Added > 0 ? Counts.Number(a.Deleted) : Counts.Of(a.Deleted, "row")) + " deleted");
            if (a.Changed > 0) parts.Add(Counts.Of(a.Changed, "value") + " changed");
            return All(parts) + " in " + Table(a.TableId);
        })) + ".";

        // The two values as the column shows them, or with as many digits as it takes to tell them apart: 1.231 and 1.234, and not 1.23 twice.
        private (string There, string Here) Both(TakenValue value) => Both(value.TableId, value.Header, value.There, value.Here);

        private (string There, string Here) Both(string tableId, string header, CellValue one, CellValue other)
        {
            string there = Value(tableId, header, one), here = Value(tableId, header, other);
            if (there == here && one.Kind == CellKind.Number && other.Kind == CellKind.Number)
            {
                foreach (string digits in new[] { "G15", "G17" })
                {
                    there = one.Number.ToString(digits, CultureInfo.InvariantCulture);
                    here = other.Number.ToString(digits, CultureInfo.InvariantCulture);
                    if (there != here) break;
                }
            }
            return (there, here);
        }

        /// <summary>"P2, Diameter: 900 from the file replaced 1000 typed here."</summary>
        internal string Taken(IReadOnlyList<TakenValue> values)
        {
            string Place(TakenValue value) => Row(value.TableId, value.Row) + ", " + value.Header;
            if (values.Count == 1) return Place(values[0]) + ": " + Both(values[0]).There + " from " + _there + " replaced " + Both(values[0]).Here + " typed here.";
            string places = values.Count > Few ? Some(values.Select(Place).ToList(), "; ") : string.Join("; ", values.Select(v => Place(v) + ", " + Both(v).There + " for " + Both(v).Here));
            return Counts.Number(values.Count) + " values from " + _there + " replaced values typed here: " + places + ".";
        }

        /// <summary>"Use 1000": the button that puts what was typed back.</summary>
        internal string Use(IReadOnlyList<TakenValue> values)
        {
            if (values.Count > 1) return "Use the typed values";
            string here = Both(values[0]).Here;
            return values[0].Here.IsBlank || here.Length > 20 ? "Use the typed value" : "Use " + here;
        }

        /// <summary>One banner for all the notes of a kind.</summary>
        internal string Note(IReadOnlyList<JoinNote> notes)
        {
            JoinNote one = notes[0];
            if (one.Kind == JoinNoteKind.DataTaken)
                return "Another copy of this project has different " + _product.Format.DataName + ". " + _product.Name +
                    " kept the ones from that copy. Check them, or add yours again.";
            bool isOne = notes.Count == 1;
            string InTable(string tableId, IEnumerable<string> keys)
            {
                string all = All(keys.Select(k => Row(tableId, k)).Distinct().ToList()), table = Table(tableId);
                return all == table ? table : all + " in " + table;
            }
            string name = Row(one.TableId, one.Key), rows = string.Join("; ", notes.GroupBy(n => n.TableId).Select(t => InTable(t.Key, t.Select(n => n.Key))));
            string Cells(IEnumerable<JoinCell> cells) => Some(cells.Select(c => (c.TableId == one.TableId ? "" : InTable(c.TableId, new[] { c.Key }) + ", ") + c.Header).Distinct().ToList(), "; ");
            string Typed(IEnumerable<JoinCell> cells, Func<JoinCell, CellValue> value) => Some(cells.Select(c => Row(c.TableId, c.Key) + ", " + c.Header + " " + Value(c.TableId, c.Header, value(c))).ToList(), "; ");
            switch (one.Kind)
            {
                case JoinNoteKind.ChangedTwice:
                    return isOne ? name + " was changed in both places: " + Cells(one.Cells.Where(c => c.ChangedThere)) + " in " + _there + ", " + Cells(one.Cells.Where(c => c.ChangedHere)) + " here. Check it."
                        : Counts.Of(notes.Count, "row") + " were changed in both places, here and in " + _there + ": " + rows + ". Check them.";
                case JoinNoteKind.KeptGoneThere:
                    return rows + (isOne ? " is" : " are") + " gone from " + _there + ". You changed " + (isOne ? "it" : "them") + " here, so " + (isOne ? "it was" : "they were") + " kept.";
                case JoinNoteKind.KeptGoneHere:
                    return rows + (isOne ? " was" : " were") + " deleted here and changed in " + _there + ", so " + (isOne ? "it was" : "they were") + " kept.";
                case JoinNoteKind.PartsTaken:
                {
                    // The cells are what the other side had typed, and lost.
                    List<JoinCell> lost = notes.SelectMany(n => n.Cells).ToList(), mine = lost.Where(c => c.ChangedHere).ToList(), theirs = lost.Except(mine).ToList();
                    return "The rows of " + rows + " were changed in both places, and a row's number can be another one there. So they are as one side has them. Check them."
                        + (mine.Count == 0 ? "" : " Typed here and not kept: " + Typed(mine, c => c.Here) + ".")
                        + (theirs.Count == 0 ? "" : " Changed in " + _there + " and not taken: " + Typed(theirs, c => c.There) + ".");
                }
                case JoinNoteKind.NamesTakenBack:
                    return "The names in " + _there + " changed too, so " + All(notes.SelectMany(n => n.Cells).Select(c => Value(c.TableId, c.Header, c.Here) + " is " + Value(c.TableId, c.Header, c.There) + " again").ToList()) + " here.";
                case JoinNoteKind.NameTwice:
                    return notes.All(n => !string.IsNullOrEmpty(n.Key)) ? "More than one row has the same name now: " + rows + ". Give each a name of its own."
                        : "Rows with no name, or with one name, were changed in both places in " + All(notes.Select(n => Table(n.TableId)).Distinct().ToList()) + ". Both sides' rows are there now. Check them.";
                case JoinNoteKind.TableGone:
                    return Upper(_there) + " has no " + All(notes.Select(n => Table(n.TableId)).Distinct().ToList()) + " any more, so " + (isOne ? "it is" : "they are") + " kept as here.";
                case JoinNoteKind.FormulaStands:
                {
                    // There is no button to put the typed one back: the formula would replace it each time. Of one cell the last is told, and each of the rows
                    // that have no name.
                    bool HasNoName(JoinCell cell) => string.IsNullOrEmpty(cell.Key) && _product.Format.Tables.First(t => t.TableId == cell.TableId).KeyHeaders.Count > 0;
                    List<JoinCell> cells = notes.SelectMany(n => n.Cells).Select((cell, i) => (Cell: cell, Own: HasNoName(cell) ? i : -1)).GroupBy(c => (c.Cell.TableId, c.Cell.Key, c.Cell.Header, c.Own)).Select(g => g.Last().Cell).ToList();
                    string Place(JoinCell cell) => Row(cell.TableId, cell.Key) + ", " + cell.Header;
                    string Told(JoinCell cell) => Both(cell.TableId, cell.Header, cell.There, cell.Here).There + " and not " + Both(cell.TableId, cell.Header, cell.There, cell.Here).Here;
                    return cells.Count == 1 ? Place(cells[0]) + ": a formula in " + _there + " gives " + Told(cells[0]) + ". It was left as it is, and stands here too."
                        : "Formulas in " + _there + " give " + Counts.Of(cells.Count, "value") + " other than here: " + Some(cells.Select(c => Place(c) + " " + Told(c)).ToList(), "; ") + ". They were left as they are, and stand here too.";
                }
                case JoinNoteKind.ColumnGone:
                    return Upper(_there) + " has no longer every column that you typed in. Not kept: " + Typed(notes.SelectMany(n => n.Cells), c => c.Here) + ".";
                default:
                    throw new ArgumentOutOfRangeException(nameof(notes), one.Kind, "A kind of note with no words.");
            }
        }

        /// <summary>A row that is gone there and was changed here: what stands now, and what the user may do.</summary>
        internal string Question(ProjectQuestion question)
        {
            string name = Row(question.Key), counts = _product.ResultsName == null ? null : " can count in " + _product.ResultsName + ".";
            int news = question.News.Count;
            if (news == 0) return name + " is gone from " + _there + ". You changed it here, so it was kept." + (counts == null ? "" : " It can still" + counts.Substring(4));
            return Upper(_there) + " has no " + name + " any more, and " + All(question.News.Select(Row).ToList()) + (news == 1 ? " is" : " are") + " new there. You changed " + name + " here, so " + (news == 1 ? "both" : "all")
                + " are kept." + (counts == null ? "" : (news == 1 ? " Both" : " All") + counts) + (question.CanRename ? "" : " If one of them replaces " + name + ", delete " + name + ".");
        }

        /// <summary>"Keep P1", "Keep both" or "Keep all".</summary>
        internal static string Keep(ProjectQuestion question) => "Keep " + (question.News.Count == 0 ? Row(question.Key) : question.News.Count == 1 ? "both" : "all");

        /// <summary>
        /// Why the spreadsheet program did not do what it was asked for a project, and what helps: "Excel is busy. Finish the cell that is being edited there,
        /// or close its dialog."
        /// </summary>
        /// <param name="answer">Where it stopped.</param>
        /// <param name="file">The name of the project's file.</param>
        internal string WhyNot(BookAnswer answer, string file)
        {
            if (answer.IsFileUnseen) return "The file " + file + " can't be reached, so nothing was written into its workbook. Check its folder or the network, or use Save as.";
            string table = answer.TableId == null ? null : Table(answer.TableId);
            switch (answer.Outcome)
            {
                case WriteOutcome.Busy:
                    return _there + " is busy. Finish the cell that is being edited there, or close its dialog.";
                case WriteOutcome.Locked:
                    return (table == null ? file + " is protected in " + _there + ". Unprotect it." : "The sheet " + _product.Format.Tables.First(t => t.TableId == answer.TableId).Layout.SheetName + " is protected in " + _there + ". Unprotect it.");
                case WriteOutcome.ReadOnly:
                    // A program that opened it read-only keeps it so until it is closed there, also once the file is writable.
                    return file + " is read-only, so " + _there + " can't save it. Make the file writable, then close it in " + _there + " and open it again. Or use Save as.";
                case WriteOutcome.NoColumn:
                    return _there + " could not add a column to " + (table ?? file) + ". Make room to the right of the table, or finish the cell that is being edited there.";
                case WriteOutcome.RowsHidden:
                    return (table ?? file) + (table == null ? " has hidden rows on a filtered sheet in " + _there : " has rows that are hidden in " + _there + " while its sheet is filtered") + ", so not all of it could be written there. Clear the filters on that sheet.";
                case WriteOutcome.Moved:
                case WriteOutcome.Conflict:
                    return _there + " changed " + (table ?? file) + " just now.";
                case WriteOutcome.Missing:
                    return table == null ? file + " has none of the tables of " + _product.Name + " in " + _there + " any more. The project keeps them." : file + " has no " + table + " in " + _there + " any more, so what the project has there cannot go into it.";
                default:
                    return _there + " refused it" + (table == null ? "" : " in " + table) + ". The reason is in the Log Viewer.";
            }
        }

        /// <summary>"P9 is P1 renamed".</summary>
        internal static string Renamed(ProjectQuestion question) => Row(question.News[0]) + " is " + Row(question.Key) + " renamed";
    }
}

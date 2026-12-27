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
        /// <param name="there">The other side, as a sentence names it: "the file".</param>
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

        /// <summary>"P2, Diameter: 900 from the file replaced 1000 typed here."</summary>
        /// <param name="cells">Each with the name its row has now.</param>
        internal string Taken(IReadOnlyList<KeyValuePair<string, JoinCell>> cells)
        {
            string Place(KeyValuePair<string, JoinCell> cell) => Row(cell.Key) + ", " + cell.Value.Header;
            string Of(JoinCell cell, CellValue value) => Value(cell.TableId, cell.Header, value);
            if (cells.Count == 1) return Place(cells[0]) + ": " + Of(cells[0].Value, cells[0].Value.There) + " from " + _there + " replaced " + Of(cells[0].Value, cells[0].Value.Here) + " typed here.";
            string places = cells.Count > Few ? Some(cells.Select(Place).ToList(), "; ")
                : string.Join("; ", cells.Select(c => Place(c) + ", " + Of(c.Value, c.Value.There) + " for " + Of(c.Value, c.Value.Here)));
            return Counts.Number(cells.Count) + " values from " + _there + " replaced values typed here: " + places + ".";
        }

        /// <summary>"Use 1000": the button that puts what was typed back.</summary>
        internal string Use(IReadOnlyList<KeyValuePair<string, JoinCell>> cells)
        {
            if (cells.Count > 1) return "Use the typed values";
            JoinCell cell = cells[0].Value;
            string value = Value(cell.TableId, cell.Header, cell.Here);
            return cell.Here.IsBlank || value.Length > 20 ? "Use the typed value" : "Use " + value;
        }

        /// <summary>One banner for all the notes of a kind.</summary>
        internal string Note(IReadOnlyList<JoinNote> notes)
        {
            JoinNote one = notes[0];
            bool isOne = notes.Count == 1;
            string table = Table(one.TableId), name = Row(one.Key), rows = string.Join("; ", notes.GroupBy(n => n.TableId).Select(t => All(t.Select(n => Row(n.Key)).Distinct().ToList()) + " in " + Table(t.Key)));
            string Cells(IEnumerable<JoinCell> cells) => Some(cells.Select(c => (c.TableId == one.TableId ? "" : Row(c.Key) + " in " + Table(c.TableId) + ", ") + c.Header).Distinct().ToList(), "; ");
            string Typed(IEnumerable<JoinCell> cells, Func<JoinCell, CellValue> value) => Some(cells.Select(c => Row(c.Key) + ", " + c.Header + " " + Value(c.TableId, c.Header, value(c))).ToList(), "; ");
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
                    return notes.All(n => !string.IsNullOrEmpty(n.Key)) ? "Two rows have one name now: " + rows + ". Give one of them another name."
                        : "Rows with no name, or with one name, were changed in both places in " + All(notes.Select(n => Table(n.TableId)).Distinct().ToList()) + ". Both sides' rows are there now. Check them.";
                case JoinNoteKind.TableGone:
                    return Upper(_there) + " has no " + All(notes.Select(n => Table(n.TableId)).Distinct().ToList()) + " any more, so " + (isOne ? "it is" : "they are") + " kept as here.";
                default:
                    return Upper(_there) + " has no longer every column that you typed in. Not kept: " + Typed(notes.SelectMany(n => n.Cells), c => c.Here) + ".";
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

        /// <summary>"P9 is P1 renamed".</summary>
        internal static string Renamed(ProjectQuestion question) => Row(question.News[0]) + " is " + Row(question.Key) + " renamed";
    }
}

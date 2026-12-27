using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>The lists shared by the drawing sheets and their full copy on the last sheet (#2403).</summary>
    internal sealed class RebarXListsSheet
    {
        private PileTypeSchedule type;
        private IReadOnlyList<string> allNotes;
        private IReadOnlyList<Reference> allReferences;
        private IReadOnlyList<Revision> revisions;
        private IReadOnlyList<KeyPlanPile> keyPlan;
        private int[] starts;       // where each project note starts among the notes' lines

        private RebarXListsSheet() { }

        internal IReadOnlyList<string> Notes { get; private set; }
        internal IReadOnlyList<Reference> References { get; private set; }
        internal int DocumentsLeft { get; private set; }
        internal int ProjectNotesLeft { get; private set; }
        internal int Sheets { get; private set; }

        internal static RebarXListsSheet Fit(PileTypeSchedule type, IReadOnlyList<string> notes, IReadOnlyList<string> own,
                                              IReadOnlyList<Revision> revisions, IReadOnlyList<Reference> references,
                                              IReadOnlyList<KeyPlanPile> keyPlan)
        {
            bool Fits(int lines, int rows)
            {
                RebarXSheet2.Column(lines, revisions, rows, keyPlan, out double over);
                return over == 0;
            }

            var fit = new RebarXListsSheet
            {
                type = type, allNotes = notes, allReferences = references, revisions = revisions, keyPlan = keyPlan,
                Notes = notes, References = references, Sheets = RebarXSheet3.SheetsOf(type),
                // SheetNotes prefixes project lines with one space, under a heading. A note is cut only where it starts.
                starts = Enumerable.Range(own.Count + 1, Math.Max(0, notes.Count - own.Count - 1))
                    .Where(i => !notes[i].StartsWith("  ", StringComparison.Ordinal)).ToArray()
            };
            if (Fits(notes.Count, references.Count)) return fit;

            fit.Sheets++;
            string see = "SEE SHEET " + Number(fit.Sheets);
            // A pointer takes the same space as a single document.
            if (references.Count > 1)
            {
                int keep = Most(references.Count - 1, n => Fits(notes.Count, n + 1));
                fit.DocumentsLeft = references.Count - keep;
                var row = new Reference(keep, Summary(keep, fit.DocumentsLeft) + " DOCUMENTS", see);
                fit.References = references.Take(keep).Concat(new[] { row }).ToArray();
            }
            if (fit.starts.Length > 0 && !Fits(notes.Count, fit.References.Count))
                (fit.Notes, fit.ProjectNotesLeft) = fit.CutNotes(n => Fits(n, fit.References.Count), see);
            return fit;
        }

        /// <summary>The notes whose lines fit, then a line that counts the project notes left out and says what to do.</summary>
        private (IReadOnlyList<string> Notes, int Left) CutNotes(Func<int, bool> fits, string then)
        {
            int keep = Most(starts.Length - 1, n => fits(starts[n] + 1)), left = starts.Length - keep;
            string line = " " + Summary(keep, left) + " PROJECT NOTE" + (left == 1 ? "" : "S") + ": " + then + ".";
            return (allNotes.Take(starts[keep]).Concat(new[] { line }).ToArray(), left);
        }

        private static string Number(int n) => n.ToString(CultureInfo.InvariantCulture);

        private static string Summary(int keep, int left)
            => keep == 0 ? "ALL " + Number(left) : "AND " + Number(left) + " MORE";

        // Largest prefix that fits, or zero when even the summary needs room from the other list.
        private static int Most(int count, Func<int, bool> fits)
        {
            int low = 0;
            while (low < count)
            {
                int mid = low + (count - low + 1) / 2;
                if (fits(mid)) low = mid;
                else count = mid - 1;
            }
            return low;
        }

        /// <summary>
        /// The sheet, and how many documents and project notes even it has no room for: its lists then end with a line that
        /// counts them, since no list stops a drawing (#1839).
        /// </summary>
        internal static (Sheet Sheet, int Unprinted, int UnprintedNotes) Of(RebarXListsSheet fit, TitleBlock titleBlock, IReadOnlyList<Party> parties,
                                                       string version, Func<string, double> projectWidth = null)
        {
            if (fit.DocumentsLeft == 0 && fit.ProjectNotesLeft == 0)
                throw new ArgumentException("The lists fit the drawing sheets.", nameof(fit));

            var size = RebarXSheet2.Size;
            var heading = new RebarXSheet2.SheetTitle("PILE TYPE " + fit.type.Mark + ": NOTES AND REFERENCES", "NOTES AND REFERENCES", fit.Sheets);
            var paper = RebarXSheet2.Paper(fit.type, heading, titleBlock, fit.Notes, parties, fit.revisions, fit.References,
                                           fit.keyPlan, fit.Sheets, version, size, projectWidth);
            var layers = paper.Layers.ToList();
            var boxes = new List<(SheetBlock, Bounds)>();
            Bounds room = RebarXSheet3.Room;
            const double gap = 14, width = RebarXSheet2.ColumnWidthMm;
            double top = room.MaxY - gap, height = room.Height - 2 * gap;
            int columns = (int)((room.Width - gap) / (width + gap));

            Bounds Next(string id, double h)
            {
                double x = room.MinX + gap + boxes.Count * (width + gap);
                var box = new Bounds(x, top - h, x + width, top);
                boxes.Add((new SheetBlock(id, RebarXSheet2.Labels[id], h), box));
                return box;
            }

            int lines = Most(fit.allNotes.Count, n => SheetBlockContent.NotesHeightMm(n) <= height);
            // The documents keep a column of their own.
            int most = lines * (fit.allReferences.Count > 0 ? columns - 1 : columns), unprintedNotes = 0;
            IReadOnlyList<string> notes = fit.allNotes;
            if (notes.Count > most) (notes, unprintedNotes) = fit.CutNotes(n => n <= most, "SHORTEN PROJECT NOTES IN SETTINGS");
            for (int i = 0; i < notes.Count; i += lines)
            {
                var part = notes.Skip(i).Take(lines).ToArray();
                var box = Next("notes", SheetBlockContent.NotesHeightMm(part.Length));
                layers.Add(new Layer("lists.notes." + Number(i), SheetRoles.Text, SheetBlockContent.Notes(box, part), 0));
            }

            int rows = Most(fit.allReferences.Count, n => SheetBlockContent.ReferencesHeightMm(n) <= height);
            int unprinted = 0;
            for (int i = 0; i < fit.allReferences.Count; i += rows)
            {
                var part = fit.allReferences.Skip(i).Take(rows).Select(r => (r.Type, r.Document)).ToArray();
                var box = Next("references", SheetBlockContent.ReferencesHeightMm(part.Length));
                if (boxes.Count == columns && i + rows < fit.allReferences.Count)
                {
                    unprinted = fit.allReferences.Count - i - rows + 1;
                    part[rows - 1] = ("AND " + Number(unprinted) + " MORE DOCUMENTS", "SHORTEN THE REFERENCES TABLE");
                }
                layers.Add(new Layer("lists.references." + Number(i), SheetRoles.Text, SheetBlockContent.References(box, part), 0));
                if (unprinted > 0) break;
            }
            layers.Add(SheetBlocks.Frames("lists.frames", boxes));
            var scene = new Scene(paper.LocalOrigin, layers, 1, version);
            return (new Sheet(size, new[] { Viewport.PaperSpace(RebarXSheet2.PaperId, scene, size) }), unprinted, unprintedNotes);
        }
    }
}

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
    public sealed class RebarXListsSheet
    {
        private PileTypeSchedule type;
        private IReadOnlyList<string> allNotes;
        private IReadOnlyList<Reference> allReferences;
        private IReadOnlyList<Revision> revisions;
        private IReadOnlyList<KeyPlanPile> keyPlan;
        private int[] starts;       // where each project note starts among the notes' lines

        private RebarXListsSheet() { }

        /// <summary>The lines of notes that go on the drawing sheets.</summary>
        public IReadOnlyList<string> Notes { get; private set; }
        internal IReadOnlyList<Reference> References { get; private set; }
        internal int DocumentsLeft { get; private set; }
        internal int ProjectNotesLeft { get; private set; }
        internal int Sheets { get; private set; }

        /// <summary>Fits the lists for a drawing composed with the given font.</summary>
        public static RebarXListsSheet Fit(SheetSize size, PileTypeSchedule type, PileSchedule schedule, PileInput input, mbi.platform.drawing.pdf.TrueTypeFont font)
        {
            return ForProject(input.Paper(size), type, schedule, input, SheetFont.Width(font), 1, 1);
        }

        /// <summary>Number of the elevation.</summary>
        public int First { get; private set; }
        /// <summary>Number of the bar schedule.</summary>
        public int Schedule { get; private set; }
        /// <summary>Number of the sheet showing the sections.</summary>
        public int Sections => Math.Min(First + 1, Schedule - 1);

        internal static RebarXListsSheet ForProject(SheetSize size, PileTypeSchedule type, PileSchedule schedule, PileInput input,
            Func<string, double> width, int first, int digits)
        {
            return Measure(size, type, schedule, input, width, first, digits, ProjectSheets.ScheduleOf(size, type, first), schedule.KeyPlan(type));
        }

        internal static RebarXListsSheet Measure(SheetSize size, PileTypeSchedule type, PileSchedule schedule, PileInput input,
            Func<string, double> width, int first, int digits, int number, IReadOnlyList<KeyPlanPile> plan)
        {
            var own = SheetNotes.Lines(type, schedule.Preferences, Array.Empty<string>(), number, first, input.NoteChoices.IsOn);
            var notes = input.ProjectNotes.Count == 0 ? own : SheetNotes.Lines(type, schedule.Preferences, input.ProjectNotes, number, first, input.NoteChoices.IsOn);
            return Fit(size, type, notes, own, input.Revisions, input.References, plan, width, first, digits, number);
        }

        internal static RebarXListsSheet Fit(SheetSize size, PileTypeSchedule type, IReadOnlyList<string> notes, IReadOnlyList<string> own,
                                              IReadOnlyList<Revision> revisions, IReadOnlyList<Reference> references,
                                              IReadOnlyList<KeyPlanPile> keyPlan, Func<string, double> widthAtOne = null, int first = 1, int digits = 1, int? number = null)
        {
            if (widthAtOne != null)
            {
                int heading = own.Count;
                // Reserve the maximum digit count only in generated notes. Keep the actual words.
                string widest = new string('8', digits);
                own = Wrap(size.TitleColumnWidth, own, 0, "", text => widthAtOne(System.Text.RegularExpressions.Regex.Replace(text,
                    @"(?<=SHEET )\d+|^\d+(?= DRAWS)", widest)));
                notes = notes.Count == heading ? own : own.Concat(new[] { notes[heading] })
                    .Concat(Wrap(size.TitleColumnWidth, notes, heading + 1, " ", widthAtOne)).ToArray();
            }

            bool Fits(int lines, int rows)
            {
                RebarXSheet2.Column(size, lines, revisions, rows, keyPlan, out double over);
                return over == 0;
            }

            var fit = new RebarXListsSheet
            {
                type = type, allNotes = notes, allReferences = references, revisions = revisions, keyPlan = keyPlan,
                Notes = notes, References = references, First = first,
                Schedule = number ?? ProjectSheets.ScheduleOf(size, type, first),
                // SheetNotes prefixes project lines with one space, under a heading. A note is cut only where it starts.
                starts = Enumerable.Range(own.Count + 1, Math.Max(0, notes.Count - own.Count - 1))
                    .Where(i => !notes[i].StartsWith("  ", StringComparison.Ordinal)).ToArray()
            };
            fit.Sheets = fit.Schedule;
            if (Fits(notes.Count, references.Count)) return fit;

            string see = "SEE SHEET " + Number(fit.Schedule + 1);
            // A pointer takes the same space as a single document.
            if (references.Count > 1)
            {
                int keep = Most(references.Count - 1, n => Fits(notes.Count, n + 1));
                fit.DocumentsLeft = references.Count - keep;
                var row = new Reference(keep, DocumentSummary(keep, fit.DocumentsLeft), see);
                fit.References = references.Take(keep).Concat(new[] { row }).ToArray();
            }
            if (fit.starts.Length > 0 && !Fits(notes.Count, fit.References.Count))
                (fit.Notes, fit.ProjectNotesLeft) = fit.CutNotes(n => Fits(n, fit.References.Count), see);
            if (fit.DocumentsLeft > 0 || fit.ProjectNotesLeft > 0) fit.Sheets++;
            return fit;
        }

        private static IReadOnlyList<string> Wrap(double columnWidth, IReadOnlyList<string> lines, int start, string prefix, Func<string, double> widthAtOne)
        {
            var result = new List<string>();
            string continuation = prefix + " ";
            for (int i = start; i < lines.Count;)
            {
                string note = lines[i++].TrimStart(' ');
                while (i < lines.Count && lines[i].StartsWith(continuation, StringComparison.Ordinal))
                    note += " " + lines[i++].TrimStart(' ');
                var wrapped = SheetBlockContent.NoteLines(note, columnWidth, widthAtOne);
                result.AddRange(wrapped.Select((s, n) => (n == 0 ? prefix : continuation) + s));
            }
            return result;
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

        internal static string DocumentSummary(int keep, int left)
            => Summary(keep, left) + (left == 1 ? " DOCUMENT" : " DOCUMENTS");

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
        internal static (Sheet Sheet, int Unprinted, int UnprintedNotes) Of(SheetSize size, RebarXListsSheet fit, TitleBlock titleBlock, IReadOnlyList<Party> parties,
                                                       string version, Action<IReadOnlyList<string>> leftOut, Func<string, double> projectWidth = null, int? total = null, Action<SheetColumnLayout> column = null)
        {
            if (leftOut == null) throw new ArgumentNullException(nameof(leftOut));
            if (fit.DocumentsLeft == 0 && fit.ProjectNotesLeft == 0)
                throw new ArgumentException("The lists fit the drawing sheets.", nameof(fit));

            var heading = new RebarXSheet2.SheetTitle("NOTES AND REFERENCES", fit.Sheets);
            var paper = RebarXSheet2.Paper(fit.type, heading, titleBlock, fit.Notes, parties, fit.revisions, fit.References,
                                           fit.keyPlan, total ?? fit.Sheets, version, size, projectWidth, Array.Empty<Scene>(), leftOut, column);
            var layers = paper.Layers.ToList();
            var left = fit.Extra(size, layers, projectWidth);
            var scene = new Scene(paper.LocalOrigin, layers, 1, version);
            return (RebarXPrint.Sheet(size, new[] { Viewport.PaperSpace(RebarXSheet2.PaperId, scene, size) }), left.Documents, left.Notes);
        }

        // Measure the same list breaks for validation without creating paper or drawing layers.
        internal (int Documents, int Notes) Extra(SheetSize size, List<Layer> layers = null, Func<string, double> projectWidth = null)
        {
            var boxes = new List<(SheetBlock, Bounds)>();
            Bounds room = RebarXSheet3.Room(size);
            const double gap = 14;
            double width = size.TitleColumnWidth;
            double top = room.MaxY - gap, height = room.Height - 2 * gap;
            int columns = (int)((room.Width - gap) / (width + gap));

            bool shared = columns == 1 && allReferences.Count > 0;

            Bounds Next(string id, double h)
            {
                double x = room.MinX + gap + (shared ? 0 : boxes.Count) * (width + gap);
                var box = new Bounds(x, top - h, x + width, top);
                boxes.Add((new SheetBlock(id, RebarXSheet2.Labels[id], h), box));
                return box;
            }

            // With room for just one column, put the documents below the notes.
            double noteHeight = shared ? height - gap - SheetBlockContent.ReferencesHeightMm(1) : height;
            int lines = Most(allNotes.Count, n => SheetBlockContent.NotesHeightMm(n) <= noteHeight);
            // On wider sheets the documents keep a column of their own.
            int most = lines * (allReferences.Count > 0 && !shared ? columns - 1 : columns), unprintedNotes = 0;
            IReadOnlyList<string> notes = allNotes;
            if (notes.Count > most) (notes, unprintedNotes) = CutNotes(n => n <= most, "SHORTEN PROJECT NOTES IN SETTINGS");
            for (int i = 0; i < notes.Count; i += lines)
            {
                var part = notes.Skip(i).Take(lines).ToArray();
                var box = Next("notes", SheetBlockContent.NotesHeightMm(part.Length));
                layers?.Add(new Layer("lists.notes." + Number(i), SheetRoles.Text, SheetBlockContent.Notes(box, part), 0));
            }

            if (shared && boxes.Count > 0)
            {
                top = boxes.Single().Item2.MinY - gap;
                height = top - room.MinY - gap;
            }
            int rows = Most(allReferences.Count, n => SheetBlockContent.ReferencesHeightMm(n) <= height);
            int unprinted = 0;
            for (int i = 0; i < allReferences.Count; i += rows)
            {
                var part = allReferences.Skip(i).Take(rows).Select(r => (r.Type, r.Document)).ToArray();
                var box = Next("references", SheetBlockContent.ReferencesHeightMm(part.Length));
                if ((shared || boxes.Count == columns) && i + rows < allReferences.Count)
                {
                    unprinted = allReferences.Count - i - rows + 1;
                    part[rows - 1] = (DocumentSummary(i + rows - 1, unprinted), "SHORTEN THE REFERENCES TABLE");
                }
                layers?.Add(new Layer("lists.references." + Number(i), SheetRoles.Text, SheetBlockContent.References(box, part, projectWidth), 0));
                if (unprinted > 0) break;
            }
            layers?.Add(SheetBlocks.Frames("lists.frames", boxes));
            return (unprinted, unprintedNotes);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace mbi.platform.drawing
{
    /// <summary>The person columns a revision table shows after REV, DATE and DESCRIPTION (#1263).</summary>
    [Flags]
    public enum RevisionColumns
    {
        /// <summary>No person column.</summary>
        None = 0,

        /// <summary>BY: who made the revision.</summary>
        By = 1,

        /// <summary>CHK: who checked it.</summary>
        Checked = 2,

        /// <summary>APP: who approved it.</summary>
        Approved = 4,

        /// <summary>BY, CHK and APP, as the example shows.</summary>
        All = By | Checked | Approved,
    }

    /// <summary>
    /// What each block of a sheet's right-hand column holds, in paper millimetres, x right and y up (#1263, #1106 T5a).
    /// Each builder takes the block's box and returns the primitives inside it, under the block's label band
    /// (<see cref="SheetBlocks.LabelBandMm"/>), which <see cref="SheetBlocks.Frames"/> draws. Each has a matching
    /// height function that gives the block's default height from its content. Every number is the agreed example's
    /// (#1106 -7891703007, docs/rebarx/pages/2026-12-21-a1-sheet-blocks/build.py), where a line's offset is to its text's
    /// foot. Text is taken as given: a null, empty or white-space value draws nothing. Text uses
    /// <see cref="SheetRoles.Text"/>, a cell's small name <see cref="SheetRoles.BlockLabel"/>, and lines
    /// <see cref="SheetRoles.TableRule"/>, as <see cref="SheetTable"/> does.
    /// </summary>
    public static class SheetBlockContent
    {
        /// <summary>A party's logo's height, in millimetres (the example).</summary>
        public const double LogoHeightMm = 9;

        /// <summary>A party's logo's width, in millimetres (the example).</summary>
        public const double LogoWidthMm = 34;

        /// <summary>The gap between two of a party's logos, in millimetres (the example).</summary>
        public const double LogoGapMm = 5;

        // Capital heights by role, ISO 3098's sizes, as the owner chose on 2026-12-22 (#1469 -7951549115).
        private const double NameCapMm = SheetBlocks.LabelCapMm, ValueCapMm = 2.5, TitleCapMm = 3.5, ProjectCapMm = 5;
        private const double SecondLineCapMm = NameCapMm, NumberCapMm = TitleCapMm;

        private const double Band = SheetBlocks.LabelBandMm;
        private const double RevisionRowMm = 6, RevisionMm = 12, DateMm = 20, PersonMm = 15;
        private const double ReferenceRowMm = 5.5, ReferenceTypeShare = 0.62;
        private const double NotePitchMm = 4.4, NoteTextMm = ValueCapMm / Label.CapHeightPerEm, NoteNumberInsetMm = 3, NoteTextInsetMm = 9;

        private static readonly StrokeStyle Rule = new StrokeStyle(SheetRoles.TableRule, LineKind.Solid, 0.25, SizeUnit.Paper);

        // ---- party -------------------------------------------------------------------------------------------

        /// <summary>A party block's height: the label band, the logos' 10 mm, three lines 3.6 apart and 1.5 below.</summary>
        public static double PartyHeightMm() => Band + 10 + 3 * 3.6 + 1.5;

        /// <summary>
        /// A party's block: a reserved band for its logos under the label band, then
        /// its English name, its Arabic name and its address, each centred, 13, 16.6 and 20.2 mm below the label band, at
        /// capital heights of 2.5, 2.5 and 1.8 mm. A blank line is left out.
        /// </summary>
        /// <exception cref="ArgumentException">The box is empty, lower than <see cref="PartyHeightMm"/>, or narrower than the logos.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="logoCount"/> is negative.</exception>
        public static IReadOnlyList<Primitive> Party(Bounds box, string englishName, string arabicName, string address, int logoCount,
                                                      Func<string, double> widthAtOne = null)
            => Party(box, englishName, arabicName, address, PartyLogoSlots(box, logoCount), null, widthAtOne);

        /// <summary>Draws the supplied logos in order above the party's names and address.</summary>
        public static IReadOnlyList<Primitive> Party(Bounds box, string englishName, string arabicName, string address,
                                                      IReadOnlyList<ImageData> logos, Func<string, double> widthAtOne = null)
        {
            logos = Require.Items(logos, nameof(logos));
            return Party(box, englishName, arabicName, address, PartyLogoSlots(box, logos.Count), logos, widthAtOne);
        }

        private static IReadOnlyList<Primitive> Party(Bounds box, string englishName, string arabicName, string address,
            IReadOnlyList<Bounds> slots, IReadOnlyList<ImageData> logos, Func<string, double> widthAtOne)
        {
            double top = box.MaxY - Band, cx = box.Centre.X;
            var primitives = new List<Primitive>();
            if (logos != null)
                for (int i = 0; i < logos.Count; i++) primitives.Add(new SceneImage(slots[i], logos[i]));
            SingleLine(primitives, new Point2(cx, top - 13), englishName, ValueCapMm, box.Width - 6, widthAtOne);
            AddText(primitives, cx, top - 16.6, arabicName, ValueCapMm / Label.CapHeightPerEm, LabelAlignment.BottomCentre, SheetRoles.Text);
            SingleLine(primitives, new Point2(cx, top - 20.2), address, NameCapMm, box.Width - 6, widthAtOne);
            return primitives.AsReadOnly();
        }

        /// <summary>
        /// Where a party's logos go: <paramref name="logoCount"/> boxes <see cref="LogoWidthMm"/> by
        /// <see cref="LogoHeightMm"/>, <see cref="LogoGapMm"/> apart, centred under the label band, left to right.
        /// Each picture fits inside its own slot.
        /// </summary>
        /// <exception cref="ArgumentException">The box is empty, lower than <see cref="PartyHeightMm"/>, or narrower than the logos.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="logoCount"/> is negative.</exception>
        public static IReadOnlyList<Bounds> PartyLogoSlots(Bounds box, int logoCount)
        {
            Fits(box, PartyHeightMm());
            if (logoCount < 0) throw new ArgumentOutOfRangeException(nameof(logoCount), logoCount, "The number of logos is 0 or more.");
            double width = logoCount * LogoWidthMm + Math.Max(0, logoCount - 1) * LogoGapMm;
            if (width > box.Width)
                throw new ArgumentException(string.Format(CultureInfo.InvariantCulture, "{0} logos need {1:0.##} mm and the block is {2:0.##} mm wide.",
                                                          logoCount, width, box.Width), nameof(logoCount));
            double top = box.MaxY - Band, left = box.Centre.X - width / 2;
            var slots = new List<Bounds>(logoCount);
            for (int i = 0; i < logoCount; i++)
            {
                double x = left + i * (LogoWidthMm + LogoGapMm);
                slots.Add(new Bounds(x, top - LogoHeightMm, x + LogoWidthMm, top));
            }
            return slots.AsReadOnly();
        }

        // ---- project -----------------------------------------------------------------------------------------

        /// <summary>The project block's height: 22 mm, the example's.</summary>
        public static double ProjectHeightMm() => Band + 18;

        private const double ProjectPitch = 1.33;

        private static (double Em, string[] Lines, bool Fits) FitProjectName(string name, Func<string, double> widthAtOne, double width)
            => widthAtOne == null ? (ProjectCapMm / Label.CapHeightPerEm, new[] { name }, true)
                : NameFit.Of(name, width - 6, 15, ProjectCapMm / Label.CapHeightPerEm, NameCapMm / Label.CapHeightPerEm, 3, ProjectPitch, widthAtOne);

        /// <summary>Whether a name alone fits the project block. Without font measurements assume it fits.</summary>
        public static bool ProjectNameFits(string name, Func<string, double> widthAtOne, double? width = null)
            => widthAtOne == null || FitProjectName(name, widthAtOne, width ?? SheetSize.A1.TitleColumnWidth).Fits;

        /// <summary>The project's block: three centred fields, or up to three fitted lines for the project name alone.</summary>
        /// <exception cref="ArgumentException">The box is empty or lower than <see cref="ProjectHeightMm"/>.</exception>
        public static IReadOnlyList<Primitive> Project(Bounds box, string englishName, string arabicName, string line,
                                                       Func<string, double> widthAtOne = null)
        {
            Fits(box, ProjectHeightMm());
            double top = box.MaxY - Band, cx = box.Centre.X;
            var primitives = new List<Primitive>();
            if (string.IsNullOrWhiteSpace(arabicName) && string.IsNullOrWhiteSpace(line))
            {
                var fit = FitProjectName(englishName, widthAtOne, box.Width);
                int count = fit.Lines.Length;
                double first = top - 8 + (count - 2) * ProjectPitch * fit.Em / 2;
                for (int i = 0; i < count; i++)
                    AddText(primitives, cx, first - i * ProjectPitch * fit.Em, fit.Lines[i], fit.Em, LabelAlignment.BottomCentre, SheetRoles.Text);
                return primitives.AsReadOnly();
            }
            AddText(primitives, cx, top - 5.5, englishName, TitleCapMm / Label.CapHeightPerEm, LabelAlignment.BottomCentre, SheetRoles.Text);
            AddText(primitives, cx, top - 11, arabicName, ValueCapMm / Label.CapHeightPerEm, LabelAlignment.BottomCentre, SheetRoles.Text);
            AddText(primitives, cx, top - 15.8, line, NameCapMm / Label.CapHeightPerEm, LabelAlignment.BottomCentre, SheetRoles.Text);
            return primitives.AsReadOnly();
        }

        // ---- revisions ---------------------------------------------------------------------------------------

        /// <summary>The revision block's height: the label band and one 6 mm row for the header and each of the larger of <paramref name="rows"/> and <paramref name="revisions"/>.</summary>
        /// <exception cref="ArgumentOutOfRangeException">A count is negative.</exception>
        public static double RevisionsHeightMm(int rows, int revisions)
        {
            if (rows < 0) throw new ArgumentOutOfRangeException(nameof(rows), rows, "The number of rows is 0 or more.");
            if (revisions < 0) throw new ArgumentOutOfRangeException(nameof(revisions), revisions, "The number of revisions is 0 or more.");
            return Band + (Math.Max(rows, revisions) + 1) * RevisionRowMm;
        }

        /// <summary>
        /// The revision table, built with <see cref="SheetTable.Build"/>, its bottom on the box's bottom. The header row
        /// (REV, DATE, DESCRIPTION, then BY, CHK and APP as <paramref name="columns"/> chooses) is the bottom row. The
        /// first revision sits right above it and each later one above the one before, so the newest is the highest
        /// and the table grows upward, as the owner agreed (#1106 -7891703007); blank rows fill the top. Each row is
        /// 6 mm tall; REV is 12 mm wide, DATE 20 and each person column 15, and DESCRIPTION takes the rest. The text is
        /// 2.5 mm in capitals, the header's 1.8.
        /// </summary>
        /// <param name="box">The block's box.</param>
        /// <param name="oldestFirst">The revisions, oldest first.</param>
        /// <param name="columns">The person columns shown.</param>
        /// <param name="rows">The rows under the header: 0 or more; the table has more when there are more revisions.</param>
        /// <param name="widthAtOne">Width at one em for fitting each cell, if available.</param>
        /// <exception cref="ArgumentNullException"><paramref name="oldestFirst"/> is null.</exception>
        /// <exception cref="ArgumentException">A revision is null, the box is empty or lower than <see cref="RevisionsHeightMm"/>, or it leaves DESCRIPTION no width.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="rows"/> is negative, or <paramref name="columns"/> names a column it does not know.</exception>
        public static IReadOnlyList<Primitive> Revisions(Bounds box, IReadOnlyList<SheetRevision> oldestFirst, RevisionColumns columns, int rows,
                                                          Func<string, double> widthAtOne = null)
        {
            oldestFirst = Require.Items(oldestFirst, nameof(oldestFirst));
            if ((columns & ~RevisionColumns.All) != 0)
                throw new ArgumentOutOfRangeException(nameof(columns), columns, "The columns are BY, CHK and APP.");
            Fits(box, RevisionsHeightMm(rows, oldestFirst.Count));

            var widths = new List<double> { RevisionMm, DateMm, 0 };
            var header = new List<string> { "REV", "DATE", "DESCRIPTION" };
            var fields = new List<Func<SheetRevision, string>> { r => r.Rev, r => r.Date, r => r.Description };
            if ((columns & RevisionColumns.By) != 0) { widths.Add(PersonMm); header.Add("BY"); fields.Add(r => r.By); }
            if ((columns & RevisionColumns.Checked) != 0) { widths.Add(PersonMm); header.Add("CHK"); fields.Add(r => r.Checked); }
            if ((columns & RevisionColumns.Approved) != 0) { widths.Add(PersonMm); header.Add("APP"); fields.Add(r => r.Approved); }
            double description = box.Width - widths.Sum();
            if (!(description > 0))
                throw new ArgumentException(string.Format(CultureInfo.InvariantCulture, "The revision table needs more than {0:0.##} mm and the block is {1:0.##} mm wide.",
                                                          widths.Sum(), box.Width), nameof(box));
            widths[2] = description;

            int count = Math.Max(rows, oldestFirst.Count);
            var tableRows = new List<SheetTableRow>(count + 1);
            for (int i = 0; i < count; i++)
            {
                // Top to bottom: the row i places above the header holds the revision at index count - 1 - i, if any.
                int index = count - 1 - i;
                SheetRevision revision = index < oldestFirst.Count ? oldestFirst[index] : null;
                tableRows.Add(Row(RevisionRowMm, widths, c => revision == null ? null : fields[c](revision)));
            }
            tableRows.Add(Row(RevisionRowMm, widths, c => header[c]));

            double height = (count + 1) * RevisionRowMm;
            return Table(new Point2(box.MinX, box.MinY + height), tableRows, count, widthAtOne);
        }

        // ---- references --------------------------------------------------------------------------------------

        /// <summary>The reference block's height: the label band and one 5.5 mm row for the header and each document.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is negative.</exception>
        public static double ReferencesHeightMm(int count)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count), count, "The number of documents is 0 or more.");
            return Band + (count + 1) * ReferenceRowMm;
        }

        /// <summary>
        /// The reference table, built with <see cref="SheetTable.Build"/>, its top under the label band: the header row
        /// (TYPE, DOCUMENT NO.) on top, then a row for each document. The columns take 62% and 38% of the width; each row
        /// is 5.5 mm tall. The text is 2.5 mm in capitals, the header's 1.8.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="documents"/> is null.</exception>
        /// <exception cref="ArgumentException">The box is empty or lower than <see cref="ReferencesHeightMm"/>.</exception>
        public static IReadOnlyList<Primitive> References(Bounds box, IReadOnlyList<(string Type, string Number)> documents,
                                                           Func<string, double> widthAtOne = null)
        {
            if (documents == null) throw new ArgumentNullException(nameof(documents));
            Fits(box, ReferencesHeightMm(documents.Count));
            double typeWidth = box.Width * ReferenceTypeShare;
            var widths = new[] { typeWidth, box.Width - typeWidth };
            var tableRows = new List<SheetTableRow> { Row(ReferenceRowMm, widths, c => c == 0 ? "TYPE" : "DOCUMENT NO.") };
            foreach ((string type, string number) in documents)
                tableRows.Add(Row(ReferenceRowMm, widths, c => c == 0 ? type : number));
            double top = box.MaxY - Band;
            return Table(new Point2(box.MinX, top), tableRows, 0, widthAtOne);
        }

        // ---- notes -------------------------------------------------------------------------------------------

        /// <summary>Wraps one note to its block, keeping measurements together even when wider than a line.</summary>
        /// <exception cref="ArgumentNullException">The text or its width measure is null.</exception>
        public static IReadOnlyList<string> NoteLines(string text, double boxWidth, Func<string, double> widthAtOne)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            if (widthAtOne == null) throw new ArgumentNullException(nameof(widthAtOne));
            double room = boxWidth - NoteTextInsetMm - 1.5;
            bool FitsLine(string value) => widthAtOne(value) * NoteTextMm <= room;
            if (FitsLine(text)) return new[] { text };

            bool Joined(string before, string word) => before.EndsWith("=", StringComparison.Ordinal)
                || word[0] == '=' || word[0] == '('
                || (word.StartsWith("mm", StringComparison.Ordinal) && (word.Length == 2 || !char.IsLetterOrDigit(word[2])));

            var words = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var lines = new List<string>();
            string line = null;
            for (int i = 0; i < words.Length;)
            {
                int start = i++;
                while (i < words.Length && Joined(words[i - 1], words[i])) i++;
                string group = string.Join(" ", words, start, i - start);
                if (line != null && !FitsLine(line + " " + group))
                {
                    lines.Add(line);
                    line = null;
                }
                line = line == null ? group : line + " " + group;
            }
            if (line != null) lines.Add(line);
            return lines;
        }

        /// <summary>The notes block's height: the label band, 3 mm, and 4.4 mm for each line.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is negative.</exception>
        public static double NotesHeightMm(int count)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count), count, "The number of lines is 0 or more.");
            return Band + 3 + count * NotePitchMm;
        }

        /// <summary>
        /// The notes, one line each 4.4 mm apart from 4 mm below the label band, at 2.5 mm in capitals and aligned left: a number
        /// ("1.", "2.", …) 3 mm in and the text 9 mm in. A line that starts with a space continues the one before: it takes
        /// no number, and its text is trimmed. A blank line keeps its place and takes no number.
        /// Use <see cref="NoteLines"/> to break a long note before laying out the block.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="lines"/> is null.</exception>
        /// <exception cref="ArgumentException">The box is empty or lower than <see cref="NotesHeightMm"/>.</exception>
        public static IReadOnlyList<Primitive> Notes(Bounds box, IReadOnlyList<string> lines)
        {
            if (lines == null) throw new ArgumentNullException(nameof(lines));
            Fits(box, NotesHeightMm(lines.Count));
            var primitives = new List<Primitive>();
            double y = FirstNoteBaseline(box);
            int number = 0;
            foreach (string line in lines)
            {
                if (!string.IsNullOrWhiteSpace(line))
                {
                    if (!line.StartsWith(" ", StringComparison.Ordinal))
                    {
                        number++;
                        AddText(primitives, box.MinX + NoteNumberInsetMm, y, number.ToString(CultureInfo.InvariantCulture) + ".",
                                NoteTextMm, LabelAlignment.BottomLeft, SheetRoles.Text);
                    }
                    AddText(primitives, box.MinX + NoteTextInsetMm, y, line.Trim(), NoteTextMm, LabelAlignment.BottomLeft, SheetRoles.Text);
                }
                y -= NotePitchMm;
            }
            return primitives.AsReadOnly();
        }

        private static double FirstNoteBaseline(Bounds box) => box.MaxY - Band - 4;

        /// <summary>The legend uses the same line spacing and margins as the notes.</summary>
        public static double LegendHeightMm(int entries)
        {
            if (entries < 1) throw new ArgumentOutOfRangeException(nameof(entries));
            return NotesHeightMm(entries);
        }

        private const double MeaningInsetMm = 26;

        /// <summary>Lines of a legend explanation at the same printed height as the notes.</summary>
        public static IReadOnlyList<string> LegendLines(string meaning, double width, Func<string, double> widthAtOne)
            => widthAtOne == null ? new[] { meaning } : NoteLines(meaning, width - MeaningInsetMm + NoteTextInsetMm, widthAtOne);

        /// <summary>Draws the symbols and their meanings below the legend band.</summary>
        public static IReadOnlyList<Primitive> Legend(Bounds box, IReadOnlyList<SheetLegendEntry> entries, Func<string, double> widthAtOne = null)
        {
            if (entries == null) throw new ArgumentNullException(nameof(entries));
            Fits(box, LegendHeightMm(entries.Sum(e => LegendLines(e.Meaning, box.Width, widthAtOne).Count)));
            var primitives = new List<Primitive>();
            double x = box.MinX, y = FirstNoteBaseline(box);
            foreach (var entry in entries)
            {
                if (entry.Level)
                {
                    // y is the foot of the text's box: the mark's point stands on the capitals' baseline above it.
                    double foot = y + Label.DescentPerEm * NoteTextMm;
                    primitives.Add(new Polyline(default(EntityRef), new[] { new Point2(x + 4.1, foot),
                        new Point2(x + NoteNumberInsetMm, foot + 2), new Point2(x + 5.2, foot + 2) }, true, Rule));
                }
                AddText(primitives, x + (entry.Level ? 7 : NoteNumberInsetMm), y, entry.Symbol,
                        NoteTextMm, LabelAlignment.BottomLeft, SheetRoles.Text);
                foreach (string line in LegendLines(entry.Meaning, box.Width, widthAtOne))
                {
                    AddText(primitives, x + MeaningInsetMm, y, line, NoteTextMm, LabelAlignment.BottomLeft, SheetRoles.Text);
                    y -= NotePitchMm;
                }
            }
            return primitives.AsReadOnly();
        }

        // ---- code --------------------------------------------------------------------------------------------

        /// <summary>The drawing number code block's height: 16 mm, the example's.</summary>
        public static double CodeHeightMm() => Band + 12;

        /// <summary>
        /// The drawing number's fields in equal columns under the label band: each its name at 1.8 mm, 3.2 mm under the
        /// band, and its value at 2.5 mm, 9 mm under it, both centred; a rule under the band and rules between the columns.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="fields"/> is null.</exception>
        /// <exception cref="ArgumentException">The box is empty or lower than <see cref="CodeHeightMm"/>.</exception>
        public static IReadOnlyList<Primitive> Code(Bounds box, IReadOnlyList<(string Label, string Value)> fields)
        {
            if (fields == null) throw new ArgumentNullException(nameof(fields));
            Fits(box, CodeHeightMm());
            var primitives = new List<Primitive>();
            if (fields.Count == 0) return primitives.AsReadOnly();
            double top = box.MaxY - Band, width = box.Width / fields.Count;
            primitives.Add(Segment(box.MinX, top, box.MaxX, top));
            for (int i = 1; i < fields.Count; i++)
                primitives.Add(Segment(box.MinX + i * width, top, box.MinX + i * width, box.MinY));
            for (int i = 0; i < fields.Count; i++)
            {
                double cx = box.MinX + (i + 0.5) * width;
                AddText(primitives, cx, top - 3.2, fields[i].Label, NameCapMm / Label.CapHeightPerEm, LabelAlignment.BottomCentre, SheetRoles.BlockLabel);
                AddText(primitives, cx, top - 9, fields[i].Value, ValueCapMm / Label.CapHeightPerEm, LabelAlignment.BottomCentre, SheetRoles.Text);
            }
            return primitives.AsReadOnly();
        }

        // ---- title block, five rows (#1557) ------------------------------------------------------------------


        /// <summary>The five-row title block's height: 60 mm, its rows 10, 16, 10, 10 and 14 mm (#1557 -7971087046).</summary>
        public static double IsoTitleBlockHeightMm() => 10 + 16 + 10 + 10 + 14;

        /// <summary>
        /// The title block with ISO 7200's fields, as the owner agreed on 2026-12-23 (#1557 -7971087046), with no block
        /// label. From the box's top:
        /// LEGAL OWNER and DOCUMENT TYPE, half the width each, 10 mm;
        /// DRAWING TITLE, the title over the supplementary title, 16 mm;
        /// DRAWN, REVIEWED and APPROVED, a third each, 10 mm;
        /// SCALE, SHEET SIZE, UNITS and SHEET, a quarter each, 10 mm;
        /// DRAWING NO. on a half, REV. on an eighth and DATE on the rest, 14 mm.
        /// Each cell has its name small and gray at its top left and its value centred near its foot. The capitals are
        /// 1.8 mm high in the names and the supplementary title, 2.5 in the values, and 3.5 in the title, the drawing
        /// number and the revision (#1469). Blank values leave their cells empty. With widths, values shrink on their baseline
        /// and only a legal owner still too wide is shortened with an ellipsis. The drawing number can shrink below
        /// the usual minimum to keep the full identifier.
        /// </summary>
        /// <exception cref="ArgumentException">The box is empty or lower than <see cref="IsoTitleBlockHeightMm"/>.</exception>
        public static IReadOnlyList<Primitive> IsoTitleBlock(Bounds box, string legalOwner, string documentType, string title,
                                                             string supplementaryTitle, string drawn, string reviewed, string approved,
                                                             string scale, string sheetSize, string units, string sheet,
                                                             string number, string revision, string date, Func<string, double> widthAtOne = null)
        {
            Fits(box, IsoTitleBlockHeightMm());
            var primitives = new List<Primitive>();
            double titles = box.MaxY - 10, people = titles - 16, technical = people - 10, identity = technical - 10;

            if (string.IsNullOrWhiteSpace(legalOwner))
                IsoRow(primitives, box, widthAtOne, box.MaxY, 10, 2, ("DOCUMENT TYPE", documentType, 1, ValueCapMm));
            else
                IsoRow(primitives, box, widthAtOne, box.MaxY, 10, 2, ("LEGAL OWNER", legalOwner, 1.0 / 2, ValueCapMm), ("DOCUMENT TYPE", documentType, 1.0 / 2, ValueCapMm));

            primitives.Add(Segment(box.MinX, titles, box.MaxX, titles));
            IsoName(primitives, box.MinX, titles, "DRAWING TITLE");
            CapText(primitives, box.Centre.X, titles - 9.7, title, TitleCapMm, box.Width, widthAtOne);
            CapText(primitives, box.Centre.X, titles - 13.4, supplementaryTitle, SecondLineCapMm, box.Width, widthAtOne);

            primitives.Add(Segment(box.MinX, people, box.MaxX, people));
            IsoRow(primitives, box, widthAtOne, people, 10, 2, ("DRAWN", drawn, 1.0 / 3, ValueCapMm), ("REVIEWED", reviewed, 1.0 / 3, ValueCapMm),
                   ("APPROVED", approved, 1.0 / 3, ValueCapMm));

            primitives.Add(Segment(box.MinX, technical, box.MaxX, technical));
            IsoRow(primitives, box, widthAtOne, technical, 10, 2, ("SCALE", scale, 1.0 / 4, ValueCapMm), ("SHEET SIZE", sheetSize, 1.0 / 4, ValueCapMm),
                   ("UNITS", units, 1.0 / 4, ValueCapMm), ("SHEET", sheet, 1.0 / 4, ValueCapMm));

            primitives.Add(Segment(box.MinX, identity, box.MaxX, identity));
            IsoRow(primitives, box, widthAtOne, identity, 14, 3.5, ("DRAWING NO.", number, 1.0 / 2, NumberCapMm), ("REV.", revision, 1.0 / 8, NumberCapMm),
                   ("DATE", date, 3.0 / 8, ValueCapMm));
            return primitives.AsReadOnly();
        }

        // One row's cells, a rule between each two, their values on one baseline this far above the row's foot.
        private static void IsoRow(List<Primitive> primitives, Bounds box, Func<string, double> widthAtOne, double top, double height, double baseline,
                                   params (string Name, string Value, double Share, double Cap)[] cells)
        {
            double x = box.MinX;
            for (int i = 0; i < cells.Length; i++)
            {
                double width = box.Width * cells[i].Share;
                if (i > 0) primitives.Add(Segment(x, top, x, top - height));
                IsoName(primitives, x, top, cells[i].Name);
                CapText(primitives, x + width / 2, top - height + baseline, cells[i].Value, cells[i].Cap,
                        width, widthAtOne, cells[i].Name == "LEGAL OWNER", cells[i].Name == "DRAWING NO.");
                x += width;
            }
        }

        // A cell's name: its box 0.6 mm under the cell's top, which puts its capitals 1.6 mm under it, as #1469's page does.
        private static void IsoName(List<Primitive> primitives, double x, double top, string name)
            => AddText(primitives, x + SheetBlocks.LabelInsetMm, top - 0.6, name, NameCapMm / Label.CapHeightPerEm, LabelAlignment.TopLeft, SheetRoles.BlockLabel);

        // A centred text by its baseline and its capitals' height.
        private static void CapText(List<Primitive> primitives, double x, double baseline, string text, double cap,
                                    double width, Func<string, double> widthAtOne, bool shorten = false, bool keepNumber = false)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            double em = cap / Label.CapHeightPerEm;
            if (widthAtOne != null)
            {
                double room = width - 2 * SheetBlocks.LabelInsetMm;
                (text, em) = FitLine(text, cap, room, widthAtOne);
                if (keepNumber && room > 0 && widthAtOne(text) * em > room) em = room / widthAtOne(text);
                if (shorten && widthAtOne(text) * em > room)
                {
                    int low = 0, high = text.Length;
                    while (high - low > 1)
                    {
                        int mid = (low + high) / 2;
                        if (widthAtOne(text.Substring(0, mid) + "\u2026") * em <= room) low = mid;
                        else high = mid;
                    }
                    if (low > 0 && char.IsHighSurrogate(text[low - 1])) low--;
                    text = text.Substring(0, low) + "\u2026";
                }
            }
            AddText(primitives, x, baseline - Label.DescentPerEm * em, text, em, LabelAlignment.BottomCentre, SheetRoles.Text);
        }

        // ---- helpers -----------------------------------------------------------------------------------------

        private static void Fits(Bounds box, double height)
        {
            if (box.IsEmpty || !(box.Width > 0)) throw new ArgumentException("The block's box has a width and a height.", nameof(box));
            if (box.Height + 1e-9 < height)
                throw new ArgumentException(string.Format(CultureInfo.InvariantCulture, "The block needs {0:0.##} mm and its box has {1:0.##} mm.",
                                                          height, box.Height), nameof(box));
        }

        // Keep the whole field, even when the smallest ISO size still overflows.
        private static void SingleLine(List<Primitive> primitives, Point2 anchor, string text, double cap, double room,
                                       Func<string, double> widthAtOne, LabelAlignment alignment = LabelAlignment.BottomCentre)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            var line = FitLine(text, cap, room, widthAtOne);
            AddText(primitives, anchor.X, anchor.Y, line.Text, line.Em, alignment, SheetRoles.Text);
        }

        private static (string Text, double Em) FitLine(string text, double cap, double room, Func<string, double> widthAtOne)
        {
            text = text.Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ');
            double em = cap / Label.CapHeightPerEm;
            if (widthAtOne != null)
            {
                // Only one line is allowed. Measure it whole so NameFit's word splitting cannot lose spaces.
                double width = widthAtOne(text);
                em = NameFit.Of(text, room, cap, em, NameCapMm / Label.CapHeightPerEm, 1, 1, _ => width).Em;
            }
            return (text, em);
        }

        private static void AddText(List<Primitive> primitives, double x, double y, string text, double em, LabelAlignment alignment, string role)
        {
            if (!string.IsNullOrWhiteSpace(text))
                primitives.Add(new Label(default(EntityRef), new Point2(x, y), text, em * Label.CapHeightPerEm, SizeUnit.Paper, alignment, 0, role));
        }

        private static Polyline Segment(double x1, double y1, double x2, double y2)
            => new Polyline(default(EntityRef), new[] { new Point2(x1, y1), new Point2(x2, y2) }, false, Rule);

        private static SheetTableRow Row(double height, IReadOnlyList<double> widths, Func<int, string> text)
            => new SheetTableRow(height, widths.Select((width, c) => new SheetCell(width, text(c), LabelAlignment.Centre)).ToList());

        private static IReadOnlyList<Primitive> Table(Point2 topLeft, IReadOnlyList<SheetTableRow> rows, int header,
                                                       Func<string, double> widthAtOne)
        {
            Layer table = SheetTable.Build("table", topLeft, rows, ValueCapMm);
            // SheetTable emits one centred label per nonblank cell in row order.
            var cells = new Queue<SheetCell>(rows.SelectMany(row => row.Cells).Where(cell => cell.HasText));
            var result = new List<Primitive>();
            foreach (var part in table.Primitives)
            {
                if (part is Label label)
                {
                    var cell = cells.Dequeue();
                    double cap = rows[header].Cells.Contains(cell) ? NameCapMm : ValueCapMm;
                    SingleLine(result, label.Anchor, label.Text, cap, cell.Width - 1.5, widthAtOne, label.Alignment);
                }
                else result.Add(part);
            }
            return result.AsReadOnly();
        }
    }
}

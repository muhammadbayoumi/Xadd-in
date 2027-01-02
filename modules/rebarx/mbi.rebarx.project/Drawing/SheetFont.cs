using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>
    /// The font a sheet is composed and exported with, so that both take the same advances. It is Windows' own Segoe UI, a file, so the host reads it and
    /// gives it as it makes RebarX (<see cref="mbi.rebarx.project.RebarXProduct"/>, #2486). Public as the sheets' composers are: whoever composes one gives its font.
    /// </summary>
    public static class SheetFont
    {
        private static readonly object Gate = new object();
        private static Func<byte[]> _file;
        private static TrueTypeFont _font;

        /// <summary>Takes what reads the font's file. It is read when a sheet first needs it. Two hosts in one process give the same file, and the first one's stays.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="file"/> is null.</exception>
        public static void From(Func<byte[]> file)
        {
            if (file == null) throw new ArgumentNullException(nameof(file));
            lock (Gate) _file = _file ?? file;
        }

        /// <summary>The font, or null and why it could not be read.</summary>
        /// <exception cref="InvalidOperationException">No host has given it. Without it a sheet would be measured otherwise and nobody told.</exception>
        internal static TrueTypeFont Read(out Exception error)
        {
            lock (Gate)
            {
                if (_file == null) throw new InvalidOperationException("The host has not given the sheets' font.");
                error = null;
                try { return _font ?? (_font = new TrueTypeFont(_file())); }
                catch (Exception ex)
                {
                    error = ex;
                    return null;
                }
            }
        }

        internal static bool HasMissing(IEnumerable<string> texts)
        {
            var font = Read(out _);
            return font != null && texts.Any(text => font.MissingCharacters(text).Length != 0);
        }

        // The ISO block stops shrinking at the label height. The drawing number alone can shrink further.
        internal static bool Fits(string text, Func<string, double> width, int columns, double columnWidth)
            => width == null || width(text) * (SheetBlocks.LabelCapMm / Label.CapHeightPerEm)
                <= columnWidth / columns - 2 * SheetBlocks.LabelInsetMm;

        internal static Func<string, (string Text, bool Shortened)> Titles(TitleBlock title, Func<string, double> width, double columnWidth)
            => title.FitTitles(width, (columnWidth - 2 * SheetBlocks.LabelInsetMm) * Label.CapHeightPerEm / SheetBlocks.LabelCapMm);

        internal static Func<IEnumerable<PileTypeSchedule>, IEnumerable<(SourceRef Cell, string Printed)>> TitleOverflows(
            TitleBlock title, IEnumerable<PileTypeRow> types, IReadOnlyList<Party> parties, PartyRole? owner, double columnWidth)
        {
            bool showOwner = title.LegalOwner.Length > 0 && !SameContractor(title, parties);
            var measured = Measure().ToArray();
            if (measured.Length == 0) return null;
            return schedules =>
            {
                var drawn = new HashSet<string>(schedules.Where(t => t.Zones.Count != 0 && PileScenes.Refusal(t) == null)
                    .Select(t => t.Mark), PileMarks.Comparer);
                return measured.Where(m => drawn.Count != 0 && (m.Mark == null || drawn.Contains(m.Mark)))
                    .Select(m => (m.Cell, m.Printed));
            };

            IEnumerable<(SourceRef Cell, string Printed, string Mark)> Measure()
            {
                if (parties.Count == 0 && title.DrawnBy.Length == 0 && title.CheckedBy.Length == 0 && title.ApprovedBy.Length == 0
                    && title.DocumentType == TitleBlock.DefaultDocumentType && title.Scale == TitleBlock.DefaultScale
                    && title.UsesDefaultTitle) yield break;

                if (!types.Any()) yield break;
                var font = Read(out _);
                if (font == null) yield break;
                var width = Width(font);
                SourceRef Setting(string column) => new SourceRef(PileTables.Settings, 0, column);
                if (!Fits(title.DocumentType, width, showOwner ? 2 : 1, columnWidth)) yield return (Setting(RebarXTables.DocumentType), null, null);
                if (!Fits(title.DrawnBy, width, 3, columnWidth)) yield return (Setting(RebarXTables.DrawnBy), null, null);
                if (!Fits(title.CheckedBy, width, 3, columnWidth)) yield return (Setting(RebarXTables.CheckedBy), null, null);
                if (!Fits(title.ApprovedBy, width, 3, columnWidth)) yield return (Setting(RebarXTables.ApprovedBy), null, null);
                if (!Fits(title.Scale, width, 4, columnWidth)) yield return (Setting(RebarXTables.Scale), null, null);
                if (!title.UsesDefaultTitle)
                {
                    var fit = Titles(title, width, columnWidth);
                    foreach (var row in types.OrderBy(t => t.Mark, PileMarks.Comparer))
                    {
                        string mark = PileMarks.Normalize(row.Mark);
                        if (mark.Length == 0) continue;
                        var printed = fit(mark);
                        if (!printed.Shortened) continue;
                        var source = printed.Text == mark ? new SourceRef(PileTables.Types, row.Row, PileTables.Type)
                            : Setting(RebarXTables.DrawingTitle);
                        yield return (source, printed.Text, mark);
                    }
                }
                foreach (var party in parties.GroupBy(p => p.Role).Select(g => g.First()))
                {
                    var cell = new SourceRef(PileTables.Parties, party.Row, PileTables.Name);
                    if (showOwner && party.Role == owner && !Fits(party.Name, width, 2, columnWidth))
                        yield return (cell, title.PrintedOwner(text => Fits(text, width, 2, columnWidth)), null);
                    if (width(party.Name) * (SheetBlocks.LabelCapMm / Label.CapHeightPerEm) > columnWidth - 6)
                        yield return (cell, null, null);
                    // The second name is printed at a fixed capital height.
                    if (width(party.ArabicName) * (2.5 / Label.CapHeightPerEm) > columnWidth - 6)
                        yield return (new SourceRef(PileTables.Parties, party.Row, PileTables.ArabicName), null, null);
                }
            }
        }

        internal static bool SameContractor(TitleBlock title, IReadOnlyList<Party> parties)
            => string.Equals(title.LegalOwner, parties.FirstOrDefault(p => p.Role == PartyRole.Contractor)?.Name.Trim(),
                StringComparison.OrdinalIgnoreCase);

        internal static bool ProjectNameFits(string name, double columnWidth)
        {
            if (string.IsNullOrWhiteSpace(name)) return true;
            var font = Read(out _);
            return SheetBlockContent.ProjectNameFits(name, font == null ? null : Width(font), columnWidth);
        }

        /// <summary>The width of a text's longest line at the sheets' text height, mm of paper; estimated where the font could not be read.</summary>
        internal static double PrintedMm(string text)
        {
            var font = Read(out _);
            return font == null ? DetailParts.Width(text) : text.Split('\n').Max(Width(font)) * RebarXSheet2.TextMm / Label.CapHeightPerEm;
        }

        internal static Func<string, double> Width(TrueTypeFont font) => text =>
        {
            double units = 0;
            for (int i = 0; i < text.Length; i++)
            {
                int point = char.IsSurrogatePair(text, i) ? char.ConvertToUtf32(text, i++) : text[i];
                units += font.Advance(font.GlyphOf(point));
            }
            return units / font.UnitsPerEm;
        };
    }
}

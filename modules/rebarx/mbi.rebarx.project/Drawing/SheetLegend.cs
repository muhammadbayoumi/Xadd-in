using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using mbi.platform.drawing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>The symbols used on one sheet, in reading order for the legend.</summary>
    internal static class SheetLegend
    {
        internal const int Most = 13;

        internal static IReadOnlyList<SheetLegendEntry> Of(PileTypeSchedule type, IEnumerable<Scene> views, IReadOnlyList<string> notes)
        {
            var texts = views.SelectMany(v => v.Layers).SelectMany(l => l.Primitives).OfType<Label>().Select(l => l.Text).ToList();
            var entries = new List<SheetLegendEntry>();
            const RegexOptions options = RegexOptions.CultureInvariant;
            Match First(string pattern, IEnumerable<string> source = null)
            {
                var regex = new Regex(pattern, options);
                return (source ?? texts).Select(s => regex.Match(s)).FirstOrDefault(m => m.Success);
            }

            void Bars(string pattern, string meaning)
            {
                var bars = First(pattern);
                if (bars == null) return;
                string prefix = bars.Value.First(char.IsLetter) + ": ";
                int number = 0;
                foreach (string line in notes)
                {
                    if (string.IsNullOrWhiteSpace(line) || line.StartsWith(" ", StringComparison.Ordinal)) continue;
                    number++;
                    if (!line.StartsWith(prefix, StringComparison.Ordinal)) continue;
                    meaning += " (NOTE " + number.ToString(CultureInfo.InvariantCulture) + ")";
                    break;
                }
                entries.Add(new SheetLegendEntry(bars.Value, meaning + ", SIZE mm"));
            }

            Bars(@"(?<![\w.])\d+ [A-Z]\d+\b", "BARS: NUMBER, STEEL");
            Bars(@"\d+\u00D7\d+[A-Z]\d+\b", "BUNDLES \u00D7 BARS IN EACH, STEEL");
            if (First("@") != null) entries.Add(new SheetLegendEntry("@", "SPACING OR PITCH, CENTRES, mm"));
            var lapWords = views.SelectMany(v => v.Layers).SelectMany(l => l.Primitives).OfType<Dimension>().Select(d => d.Text);
            var lap = First(@"(\d+(?:\.\d+)?)d\b", texts.Concat(lapWords).Concat(notes.Where(n => n != null)));
            if (lap != null) entries.Add(new SheetLegendEntry(lap.Value, lap.Groups[1].Value + " \u00D7 NOMINAL BAR SIZE d (BS 8666)"));
            if (First(@"\bL = \d") != null) entries.Add(new SheetLegendEntry("L", "CUT LENGTH, mm"));
            var dimensions = new Regex(@"\b([A-E]) = \d", options);
            var letters = texts.SelectMany(s => dimensions.Matches(s).Cast<Match>()).Select(m => m.Groups[1].Value)
                .Distinct().OrderBy(s => s, StringComparer.Ordinal);
            string symbols = string.Join(", ", letters);
            if (symbols.Length > 0) entries.Add(new SheetLegendEntry(symbols, "SHAPE DIMENSIONS (BS 8666), mm"));
            var mark = First(@"^\((\d+)");
            if (mark != null) entries.Add(new SheetLegendEntry(mark.Value + ")", "BAR MARK"));
            // Not where some of the figures are depths (#1739): each says so itself.
            if (type.CutOff.HasValue || (ElevationScene.Way(type) ?? VaryingLevels.CutOffAndToe) != VaryingLevels.CutOffAndToe)
            {
                var level = First(@"(?<![\w.])[\u2212\u00B1+-]?\d+\.\d{3}\b");
                if (level != null) entries.Add(new SheetLegendEntry(level.Value, "LEVEL, m", true));
            }
            entries.Add(new SheetLegendEntry("NTS", "NOT TO SCALE"));
            entries.Add(new SheetLegendEntry("REV", "REVISION"));
            entries.Add(new SheetLegendEntry("CHK", "CHECKED"));
            entries.Add(new SheetLegendEntry("APP", "APPROVED"));
            entries.Add(new SheetLegendEntry("NO.", "NUMBER"));
            return entries.AsReadOnly();
        }
    }
}

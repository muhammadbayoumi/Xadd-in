using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using mbi.platform.drawing;
using mbi.platform.drawing.svg;
using mbi.rebarx.ui.drawing;
using Xunit;

namespace RebarX.UI.Tests.Drawing
{
    public class SheetWordsTests
    {
        private static void Clear(string key, Viewport view, List<string> problems)
        {
            var items = view.Scene.Layers.SelectMany(l => l.Primitives)
                .SelectMany(p => p is Dimension d ? d.Parts(view.Transform.View) : new[] { p }).ToList();
            var words = new List<(string Text, Bounds Box)>();
            var lines = items.OfType<Polyline>().SelectMany(p => p.Points.Zip(
                p.Points.Skip(1).Concat(p.Points.Take(p.Closed ? 1 : 0)),
                (a, b) => (A: view.Transform.ToPaper(a), B: view.Transform.ToPaper(b)))).ToList();
            foreach (var label in items.OfType<Label>())
            {
                var box = RebarXSheet2Tests.OnPaper(view, label, ZoneChainsTests.Font);
                double descent = Label.DescentPerEm * label.Em;
                box = label.Angle == 0 ? new Bounds(box.MinX, box.MinY + descent, box.MaxX, box.MaxY)
                    : new Bounds(box.MinX, box.MinY, box.MaxX - descent, box.MaxY);
                string where = key + " " + view.Id + " " + label.Text;
                if (!view.Paper.Contains(box)) problems.Add(where + " outside " + box);
                foreach (var prior in words)
                    if (box.Intersects(prior.Box)) problems.Add(where + " meets " + prior.Text);
                words.Add((label.Text, box));
                if (!label.Halo && lines.Any(line => Hits(box, line.A, line.B))) problems.Add(where + " crosses a line");
            }
        }

        // Clip a segment to the horizontal and vertical ranges of the printed capitals.
        private static bool Hits(Bounds box, Point2 a, Point2 b)
        {
            double lower = 0, upper = 1;
            bool Clip(double from, double to, double min, double max)
            {
                if (from == to) return min <= from && from <= max;
                double start = (min - from) / (to - from), end = (max - from) / (to - from);
                lower = Math.Max(lower, Math.Min(start, end));
                upper = Math.Min(upper, Math.Max(start, end));
                return lower <= upper;
            }
            return Clip(a.X, b.X, box.MinX, box.MaxX) && Clip(a.Y, b.Y, box.MinY, box.MaxY);
        }

        // Sheet 2 at ab12fc7ce355ec389b3dcffa650968be2bd97b23. Each | separates
        // printed labels or dimensions. Minus and plus rows are the agreed changes
        // to that viewport, retaining duplicate words and the other views intact.
        [Fact]
        public void CompareCases()
        {
            string folder = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../Drawing"));
            var baseline = File.ReadLines(Path.Combine(folder, "Sheet2Words.txt"))
                .Select(line => line.Split('|')).GroupBy(row => row[0].Split(' ')[0]).ToDictionary(g => g.Key);
            var remaining = new HashSet<string>(baseline.Keys);
            var problems = new List<string>();
            for (int n = 1; n <= 27; n++)
            foreach (var type in ZoneChainsTests.Types(n))
            {
                string key = n.ToString("00", CultureInfo.InvariantCulture) + "-" + type.Mark;
                Assert.True(remaining.Remove(key), key);
                var rows = baseline[key].ToList();
                if (n == 13 || n == 18)
                {
                    Assert.Equal(key + " refused", Assert.Single(rows)[0]);
                    Assert.Throws<InvalidOperationException>(() => PileBottomTests.Sheet(type));
                    continue;
                }

                var sheet = PileBottomTests.Sheet(type);
                Assert.Equal(rows.Select(row => row[0].Split(' ')[1]).Distinct().OrderBy(id => id),
                    sheet.Viewports.Select(v => v.Id).OrderBy(id => id));
                if (n == 1)
                {
                    var head = sheet.Find(RebarXSheet2.HeadDetailSlot);
                    var names = head.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>()
                        .Where(l => l.Text.StartsWith("(", StringComparison.Ordinal)).OrderByDescending(l => l.Anchor.Y);
                    Assert.Equal(new[] { "(01) · 12 H25", "(02) · H12 @150 +1.5 TURNS", "(04) · 6 H20 @2000" },
                        names.Select(l => l.Text));
                }
                foreach (var view in sheet.Viewports)
                {
                    string id = key + " " + view.Id + " ";
                    Clear(key, view, problems);
                    var changes = rows.Where(r => r[0].StartsWith(id, StringComparison.Ordinal)).ToList();
                    var original = changes.First();
                    double ratio = double.Parse(original[0].Substring(id.Length), CultureInfo.InvariantCulture);
                    Assert.True(view.Transform.Ratio <= ratio + 1e-9, id + view.Transform.Ratio);
                    var expected = original.Skip(1).ToList();
                    foreach (var change in changes.Skip(1))
                    foreach (string word in change.Skip(1))
                        if (change[0] == id + "+") expected.Add(word);
                        else
                        {
                            Assert.Equal(id + "-", change[0]);
                            Assert.True(expected.Remove(word), id + word);
                        }

                    var words = view.Scene.Layers.SelectMany(l => l.Primitives)
                        .Select(p => p is Label l ? l.Text : p is Dimension d ? d.Text : null)
                        .Where(w => w != null).Select(w => w.Replace("\n", "/")).OrderBy(w => w, StringComparer.Ordinal);
                    if (!expected.OrderBy(w => w, StringComparer.Ordinal).SequenceEqual(words))
                        problems.Add(id + string.Join("|", words));
                }
                if (new[] { 1, 2, 4, 7, 12, 16, 21 }.Contains(n))
                {
                    string pictures = Directory.CreateDirectory(Path.Combine(folder, "../bin/3139/pictures")).FullName;
                    File.WriteAllText(Path.Combine(pictures, key + "-this.svg"),
                        SheetSvg.Write(sheet, SheetFont.Read(out _), "case" + key)
                            .Replace("var(--drawing-ink)", "#000").Replace("var(--drawing-paper)", "#fff"));
                }
            }
            Assert.Empty(remaining);
            Assert.True(problems.Count == 0, string.Join("\n", problems));
        }
    }
}


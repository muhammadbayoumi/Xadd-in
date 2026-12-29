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
                .SelectMany(p => p is Dimension d ? d.Parts(view.Transform.View) : p is ArcDimension arc ? arc.Parts(view.Transform.View) : new[] { p }).ToList();
            var words = new List<(string Text, Bounds Box)>();
            var lines = new List<(int Order, Point2 A, Point2 B)>();
            for (int i = 0; i < items.Count; i++)
            {
                void Trace(IReadOnlyList<Point2> points, bool closed)
                {
                    for (int j = 1; j < points.Count + (closed ? 1 : 0); j++)
                        lines.Add((i, view.Transform.ToPaper(points[j - 1]), view.Transform.ToPaper(points[j % points.Count])));
                }
                if (items[i] is Polyline p) Trace(p.Points, p.Closed);
                if (items[i] is Polygon polygon && polygon.Stroke.HasValue)
                {
                    Trace(polygon.Outer, true);
                    foreach (var hole in polygon.Holes) Trace(hole, true);
                }
                if (items[i] is Arc a)
                    Trace(Flattening.Arc(a.Centre, a.Radius, a.StartAngle, a.SweepAngle, view.Transform.View, a.Bounds, 0.01), false);
                if (items[i] is Marker m && m.Kind == MarkerKind.Ring)
                {
                    var centre = view.Transform.ToPaper(m.Point);
                    double r = view.Transform.PaperLength(m.Size, m.Unit) / 2;
                    Point2 At(int j) => new Point2(centre.X + r * Math.Cos(j * Math.PI / 64), centre.Y + r * Math.Sin(j * Math.PI / 64));
                    for (int j = 0; j < 128; j++) lines.Add((i, At(j), At(j + 1)));
                }
            }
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
                // SheetPdf paints in primitive order. A white ground erases only
                // earlier strokes. A later stroke still prints through the letters.
                int ground = label.Halo ? items.IndexOf(label) : -1;
                if (lines.Any(line => line.Order > ground && Hits(box, line.A, line.B))) problems.Add(where + " crosses a line");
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

        // Check the actual replacement independently of the editable +/- rows.
        private static void Replacements(mbi.platform.drawing.Sheet sheet, string[] removed)
        {
            IEnumerable<Primitive> Items(string id) => sheet.Find(id).Scene.Layers.SelectMany(l => l.Primitives);
            string[] Names(string id) => Items(id).OfType<Label>().Select(l => l.Text.Replace('\n', ' ')).ToArray();
            var head = Names(RebarXSheet2.HeadDetailSlot);
            var toe = Names(RebarXSheet2.ToeDetailSlot);
            var elevation = Names(RebarXSheet2.ElevationId);
            var ends = head.Concat(toe).ToArray();
            var levels = removed.Where(w => w.StartsWith("−")).ToList();
            foreach (string word in removed)
            {
                if (word.StartsWith("−")) continue;
                if (word.StartsWith("COVER ") || word.StartsWith("BOTTOM COVER "))
                {
                    bool side = word.StartsWith("COVER ");
                    string figure = word.Split(' ').Last();
                    var dimensions = Items(RebarXSheet2.ToeDetailSlot).OfType<Dimension>();
                    if (side) Assert.Contains(dimensions, d => d.From.Y == d.To.Y && d.Text == figure &&
                        Math.Abs(1000 * (d.To.X - d.From.X) - double.Parse(figure, CultureInfo.InvariantCulture)) < 1e-6);
                    else Assert.Contains(dimensions, d => d.From.X == d.To.X && d.Text == figure &&
                        toe.Any(t => t.StartsWith("CAGE BOTTOM ")) && Math.Abs(1000 * (d.From.Y - d.To.Y) - double.Parse(figure, CultureInfo.InvariantCulture)) < 1e-6);
                }
                else if (word.StartsWith("LAST ")) Assert.Contains(word, ends);
                else if (word.EndsWith(","))
                {
                    Assert.Contains(word.TrimEnd(','), elevation);
                    Assert.Contains(word.TrimEnd(','), ends);
                }
                else if (word.StartsWith("+"))
                {
                    string count = word.Split(new[] { " AT " }, StringSplitOptions.None)[0];
                    if (!word.EndsWith(" AT TOE")) Assert.Contains(head, w => w.EndsWith(" " + count));
                    if (!word.EndsWith(" AT TOP")) Assert.Contains(toe, w => w.EndsWith(" " + count));
                }
                else if (word == "AT TOP AND TOE") Assert.Contains(removed, w => w.StartsWith("+") && w.EndsWith(" TURNS"));
                else if (word.StartsWith("CUT-OFF ")) Assert.Contains(word, head);
                else
                {
                    Assert.Contains(word, new[] { "CAP TOP", "CUT-OFF", "TOE" });
                    // A coincident toe and cage bottom share one level in the toe detail.
                    var source = word == "TOE" ? toe : head;
                    string prefix = word == "TOE" && !toe.Any(t => t.StartsWith("TOE ")) ? "CAGE BOTTOM " : word + " ";
                    string value = Assert.Single(source, t => t.StartsWith(prefix)).Substring(prefix.Length);
                    Assert.True(levels.Remove(value), word + " " + value);
                    if (word != "CUT-OFF") Assert.Contains(word + " " + value, elevation);
                }
            }
            Assert.Empty(levels);
        }

        [Fact]
        public void Pane_names_both_spiral_marks()
        {
            var type = ZoneChainsTests.Types(1).Single();
            var pane = ElevationScene.Draw(type, "pane");
            Assert.Contains(pane.Layers.SelectMany(l => l.Primitives).OfType<Label>(), l => l.Text == "(02, 03) · H12@150");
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
                    if (view.Id == RebarXSheet2.ElevationId)
                        Replacements(sheet, changes.Where(r => r[0] == id + "-").SelectMany(r => r.Skip(1)).ToArray());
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
                        .Select(p => p is Label l ? l.Text : p is Dimension d ? d.Text : p is ArcDimension arc ? arc.Text : null)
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

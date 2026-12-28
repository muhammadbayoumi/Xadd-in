using System;
using System.IO;
using System.Linq;
using System.Text;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.stationx.core;
using mbi.stationx.ui;
using Xunit;

namespace StationX.Pages.Tests
{
    public class StationSheetTests
    {
        private static readonly byte[] Font = File.ReadAllBytes(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));

        private static ProjectRead Read(object[,] elements, string title = "West link", double azimuth = 0)
        {
            var settings = new InputTable(StationXLayout.ProjectTable, new[] { "Setting", "Value" }, new object[,] {
                { "Table layout version", 1d }, { "Project name", title }, { "Alignment name", "Ramp A" },
                { "Coordinate system", "Local grid" }, { "Alignment start station", 1000d },
                { "Alignment start E", 500000d }, { "Alignment start N", 2500000d }, { "Alignment start azimuth", azimuth }
            }, false);
            var table = new InputTable(StationXLayout.AlignmentTable,
                new[] { "No.", "Type", "Length", "Start radius", "End radius", "Turn" }, elements, false);
            return ProjectReader.Read(new[] { settings, table });
        }

        private static void CheckFit(Sheet sheet)
        {
            var font = new TrueTypeFont(Font);
            var paper = sheet.Find("paper");
            var plan = sheet.Find("plan");
            Assert.True(plan.Transform.VisibleWorld(0).Contains(plan.Scene.Extents));
            var labels = paper.Scene.Layers.SelectMany(l => l.Primitives.OfType<Label>()).ToArray();
            var boxes = labels.Select(l => FontMeasure.OnPaper(l, paper.Transform, font)).ToArray();
            for (int i = 0; i < labels.Length; i++)
            {
                Assert.True(sheet.Size.Paper.Contains(boxes[i]), labels[i].Text);
                for (int j = 0; j < i; j++)
                    Assert.False(boxes[i].Intersects(boxes[j]), labels[i].Text + " overlaps " + labels[j].Text);
            }
        }

        [Fact]
        public void Plan_and_report_chainage_agree_with_unsorted_inputs_and_print_on_A3()
        {
            var read = Read(new object[,] {
                { 2d, "Arc", 50d, 300d, null, "Right" },
                { 1d, "Straight", 100d, null, null, null },
                { 3d, "Clothoid", 60d, 300d, null, "Right" }
            });
            var sheet = StationSheet.Build(read, Font);
            Assert.Same(SheetSize.A3, sheet.Size);
            CheckFit(sheet);
            var plan = sheet.Find("plan");
            Assert.Equal(new Point2(500000, 2500000), plan.Scene.LocalOrigin);
            var geometry = Assert.Single(plan.Scene.Layers).Primitives;
            Assert.Equal(3, geometry.Count);
            Assert.Equal(2, Assert.IsType<Polyline>(geometry[0]).Points.Count);
            var arc = Assert.IsType<Arc>(geometry[1]);
            Assert.Equal(new Point2(300, 100), arc.Centre);
            Assert.Equal(-50d / 300, arc.SweepAngle, 10);
            var spiral = Assert.IsType<Polyline>(geometry[2]);
            Assert.True(spiral.Points.Count > 2);
            Assert.Equal(18.024, spiral.Points.Last().X, 3);
            Assert.Equal(208.117, spiral.Points.Last().Y, 3);
            string labels = SheetPdf.TextOf(sheet);
            foreach (string name in new[] { "West link", "Ramp A", "Local grid", "500000.000", "2500208.117",
                "Start 1+000.000", "End 1+210.000", "210.000 m", "NTS", "Clothoid" })
                Assert.Contains(name, labels);
            var bytes = SheetPdf.Write(sheet, new TrueTypeFont(Font));
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
        }

        [Fact]
        public void Example_shows_all_five_station_labels_with_the_plan_transition_codes()
        {
            var sheet = StationSheet.Build(Read(new object[,] {
                { 1d, "Straight", 80d, null, null, null },
                { 2d, "Clothoid", 80d, null, 120d, "Right" },
                { 3d, "Arc", 120d, 120d, null, "Right" },
                { 4d, "Clothoid", 80d, 120d, null, "Right" }
            }), Font);
            CheckFit(sheet);
            var text = SheetPdf.TextOf(sheet);
            foreach (string label in new[] { "Start 1+000.000", "TS 1+080.000", "SC 1+160.000", "CS 1+280.000", "End 1+360.000" })
                Assert.Contains(label, text);
        }

        [Fact]
        public void Full_circle_retains_both_chainages_and_keeps_the_long_title_inside_the_block()
        {
            var read = Read(new object[,] { { 1d, "Arc", 200 * Math.PI, 100d, null, "Left" } },
                string.Concat(Enumerable.Repeat("المحور الشمالي ", 18)));
            var sheet = StationSheet.Build(read, Font);
            CheckFit(sheet);
            var labels = SheetPdf.TextOf(sheet);
            Assert.Contains("Start 1+000.000", labels);
            Assert.Contains("End 1+628.319", labels);
            Assert.Contains("…", labels);
        }

        [Fact]
        public void Dense_horizontal_alignment_shows_warnings_and_refers_to_the_full_schedule()
        {
            var rows = new object[80, 6];
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                rows[i, 0] = i + 1d;
                rows[i, 1] = "Straight";
                rows[i, 2] = 3d;
            }
            rows[2, 3] = 100d;
            var sheet = StationSheet.Build(Read(rows, azimuth: 90), Font);
            CheckFit(sheet);
            var labels = SheetPdf.TextOf(sheet);
            Assert.Contains("See Report", labels);
            Assert.Contains("See Issues", labels);
            Assert.Contains("500240.000", labels);
        }

        [Fact]
        public void Missing_geometry_cannot_be_exported_as_an_empty_plan()
        {
            var invalid = Read(new object[,] { { 1d, "Arc", 70d, null, null, "Left" } });
            Assert.Throws<ArgumentException>(() => StationSheet.Build(invalid, Font));
        }
    }
}

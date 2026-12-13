using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Xml;
using mbi.platform;
using mbi.platform.drawing;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// Views of the test scenes drawn through part 2's pieces (Drawing/Pictures, view-*.svg), kept as fixtures like the
    /// scene pictures: zoomed in on piles built from grid coordinates, deep on a pile's edge, and on the lap of a pile's
    /// elevation drawn at 0.3. Every kind of primitive is drawn through both picture writers.
    /// </summary>
    public class ViewPictureTests
    {
        public static TheoryData<string> Names => new TheoryData<string>
        {
            "view-piles-zoomed", "view-pile-edge-deep", "view-elevation-lap",
        };

        [Theory]
        [MemberData(nameof(Names))]
        public void Each_test_view_draws_as_its_committed_picture(string name)
        {
            (Scene scene, ViewTransform view, double margin, string caption) = View(name);
            string drawn = ViewPicture.Draw(scene, view, margin, caption);
            new XmlDocument().LoadXml(drawn);

            ScenePictureTests.WriteOrCompare(name, drawn);
        }

        [Fact]
        public void Every_kind_of_primitive_has_a_sample_so_each_consumer_is_tried_with_each_kind()
        {
            List<string> kinds = typeof(Primitive).Assembly.GetTypes()
                .Where(t => t.IsSubclassOf(typeof(Primitive)) && !t.IsAbstract).Select(t => t.Name).OrderBy(n => n).ToList();

            List<string> sampled = KindSamples.All(SizeUnit.World, new Point2(0, 0)).Select(p => p.GetType().Name).OrderBy(n => n).ToList();

            Assert.Equal(kinds, sampled);
        }

        [Theory]
        [InlineData(SizeUnit.Device, 1)]
        [InlineData(SizeUnit.Paper, 2)]
        [InlineData(SizeUnit.World, 0.3)]
        public void Every_kind_draws_through_both_picture_writers_and_a_view(SizeUnit unit, double ve)
        {
            IReadOnlyList<Primitive> samples = KindSamples.All(unit, new Point2(0, 0));
            var scene = new Scene(new Point2(0, 0), new[] { new Layer("all", "drawing.structure", samples, 0) }, ve, "kinds");
            ViewTransform view = ViewTransform.Fit(scene.Extents, new Size(320, 240), 96, 16, ve);

            string whole = SvgPicture.Draw(scene, 40, "every kind");
            string through = ViewPicture.Draw(scene, view, 8, "every kind");

            new XmlDocument().LoadXml(whole);
            new XmlDocument().LoadXml(through);
            foreach (string key in new[] { "polyline", "polygon", "arc", "marker", "label", "symbol" })
            {
                Assert.Contains("sample:" + key, whole);
                Assert.Contains("sample:" + key, through);
            }
        }

        private static (Scene, ViewTransform, double, string) View(string name)
        {
            switch (name)
            {
                case "view-piles-zoomed":
                {
                    Scene scene = ScenePictureTests.PilesOnGrid();
                    ViewTransform fit = ViewTransform.Fit(scene.Extents, new Size(480, 320), 96, 16, 1);
                    Point2 p1 = new Point2(2_700_100.125, 1_234_050.25).RelativeTo(scene.LocalOrigin);
                    return (scene, fit.ZoomAt(fit.ToDevice(p1), 2.5), 12,
                        "Piles on grid coordinates, zoomed 2.5 times at P1: lines, circles and discs are cut at the margin, "
                        + "outside the device, and what falls past it is culled");
                }

                case "view-pile-edge-deep":
                {
                    Scene scene = ScenePictureTests.PilesOnGrid();
                    Point2 p4 = new Point2(2_700_103.125, 1_234_053.25).RelativeTo(scene.LocalOrigin);
                    var edge = new Point2(p4.X + 0.5 * Math.Cos(Math.PI / 4), p4.Y + 0.5 * Math.Sin(Math.PI / 4));
                    return (scene, new ViewTransform(20_000, 1, edge, new Size(480, 320), 96), 12,
                        "The edge of pile P4's 1 m circle at 20,000 px/m, a turn of 62,832 px: its arc, and its disc "
                        + "sized in metres, are halved only where they show and cut at the margin");
                }

                case "view-elevation-lap":
                {
                    Scene scene = ScenePictureTests.PileElevation();
                    return (scene, new ViewTransform(220, scene.VerticalExaggeration, new Point2(0.35, -6.5), new Size(480, 300), 96), 12,
                        "Pile P1's lap at exaggeration 0.3, zoomed: the bars are cut at the margin, and the lap's label, "
                        + "sized in metres, keeps its shape");
                }

                default:
                    throw new ArgumentOutOfRangeException(nameof(name), name, "No such view.");
            }
        }
    }
}

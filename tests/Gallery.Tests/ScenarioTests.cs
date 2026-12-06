using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbi.gallery;
using Xunit;

namespace Gallery.Tests
{
    /// <summary>Every scenario in the catalogue opens, settles, renders and closes (#142).</summary>
    public class ScenarioTests
    {
        /// <summary>Far off every display, so a test run does not draw over the desktop.</summary>
        private static readonly Point OffScreen = new Point(-20000, -20000);

        /// <summary>
        /// A surface with text on it has dozens of colours once its text is anti-aliased; a surface that painted
        /// nothing has one or two.
        /// </summary>
        private const int MinimumDistinctColours = 16;

        public static IEnumerable<object[]> Ids() => ScenarioCatalog.All.Select(s => new object[] { s.Id });

        private static Scenario Find(string id) => ScenarioCatalog.All.Single(s => s.Id == id);

        [Fact]
        public void The_catalogue_has_scenarios_and_each_id_once()
        {
            Assert.NotEmpty(ScenarioCatalog.All);
            var repeated = ScenarioCatalog.All.GroupBy(s => s.Id).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            Assert.Empty(repeated);
        }

        [Theory]
        [MemberData(nameof(Ids))]
        public void Every_scenario_opens_settles_and_closes_at_every_size(string id)
        {
            Scenario scenario = Find(id);
            foreach (ScenarioSize size in scenario.Sizes)
            {
                Sta.Run(() =>
                {
                    Form form = ScenarioHost.Build(scenario, size);
                    try
                    {
                        ScenarioHost.ShowAt(form, OffScreen, null);
                        Assert.True(form.Visible, $"{id} at {size}: the surface is not visible after Show.");
                        Assert.True(ScenarioHost.Settle(scenario, form, ScenarioHost.SettleBound),
                            $"{id} at {size}: it did not settle within {ScenarioHost.SettleBound.TotalSeconds} s.");
                        Assert.True(scenario.IsSettled(form),
                            $"{id} at {size}: Settle reported settled, but the scenario's own predicate says it is not.");
                    }
                    finally
                    {
                        ScenarioHost.Close(form);
                    }
                    Assert.True(form.IsDisposed, $"{id} at {size}: the surface was not disposed by Close.");
                });
            }
        }

        [Theory]
        [MemberData(nameof(Ids))]
        public void Every_scenario_renders_a_client_area_that_is_not_blank(string id)
        {
            Scenario scenario = Find(id);
            foreach (ScenarioSize size in scenario.Sizes)
            {
                Sta.Run(() =>
                {
                    Form form = ScenarioHost.Build(scenario, size);
                    try
                    {
                        ScenarioHost.ShowAt(form, OffScreen, null);
                        ScenarioHost.Settle(scenario, form, ScenarioHost.SettleBound);

                        int colours = DistinctColoursInClientArea(form);
                        Assert.True(colours >= MinimumDistinctColours,
                            $"{id} at {size}: the client area has {colours} distinct colour(s); a rendered surface has at least {MinimumDistinctColours}.");
                    }
                    finally
                    {
                        ScenarioHost.Close(form);
                    }
                });
            }
        }

        [Theory]
        [MemberData(nameof(Ids))]
        public void Every_marker_names_a_control_of_its_own_surface(string id)
        {
            Scenario scenario = Find(id);
            Sta.Run(() =>
            {
                Form form = ScenarioHost.Build(scenario, scenario.Sizes[0]);
                try
                {
                    IReadOnlyList<Marker> markers = scenario.Markers(form);
                    Assert.NotEmpty(markers);
                    foreach (Marker marker in markers)
                    {
                        Assert.True(marker.Control == form || form.Contains(marker.Control),
                            $"{id}: marker '{marker.Element}' points at a control outside the surface.");
                    }
                }
                finally
                {
                    ScenarioHost.Close(form);
                }
            });
        }

        /// <summary>
        /// Renders the window headless (DrawToBitmap, harness-study 3.3: good for "it rendered, it is not blank")
        /// and counts the colours inside its client area.
        /// </summary>
        private static int DistinctColoursInClientArea(Form form)
        {
            using (var window = new Bitmap(form.Width, form.Height, PixelFormat.Format32bppArgb))
            {
                form.DrawToBitmap(window, new Rectangle(Point.Empty, form.Size));

                Point clientOrigin = form.PointToScreen(Point.Empty);
                var client = new Rectangle(clientOrigin.X - form.Left, clientOrigin.Y - form.Top,
                    form.ClientSize.Width, form.ClientSize.Height);
                client.Intersect(new Rectangle(Point.Empty, window.Size));
                Assert.False(client.IsEmpty, "The surface has no client area to render.");

                BitmapData data = window.LockBits(client, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try
                {
                    var row = new int[client.Width];
                    var seen = new HashSet<int>();
                    for (int y = 0; y < client.Height; y++)
                    {
                        Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, client.Width);
                        foreach (int argb in row) seen.Add(argb);
                    }
                    return seen.Count;
                }
                finally
                {
                    window.UnlockBits(data);
                }
            }
        }
    }
}

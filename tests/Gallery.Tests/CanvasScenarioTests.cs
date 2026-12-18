using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.gallery;
using mbi.platform.drawing;
using Xunit;

namespace Gallery.Tests
{
    /// <summary>Each canvas scenario shows its own state (#149, C4), checked without showing a window.</summary>
    public class CanvasScenarioTests
    {
        [Theory]
        [InlineData("rebarx-elevation", null)]
        [InlineData("rebarx-section", null)]
        [InlineData("piles-on-grid", null)]
        [InlineData("empty", DrawingCanvas.EmptyText)]
        [InlineData("failed", DrawingCanvas.FailureText)]
        public void Each_scenario_draws_its_scene_or_says_its_message_in_both_themes(string drawing, string message)
        {
            foreach (string theme in new[] { "clay-light", "clay-dark" })
            {
                Scenario scenario = ScenarioCatalog.All.Single(s => s.Id == CanvasScenarios.Surface + " / " + drawing + ", " + theme);
                Sta.Run(() =>
                {
                    using (Form form = scenario.Open())
                    using (var picture = new Bitmap(320, 240))
                    {
                        form.ClientSize = new Size(320, 240);
                        DrawingCanvas canvas = CanvasScenarios.CanvasOf(form);
                        canvas.DrawToBitmap(picture, new Rectangle(0, 0, 320, 240));

                        Assert.False(form.Visible, "The check shows no window.");
                        Assert.Equal(message, canvas.Message);
                        Assert.Equal(message == null, canvas.HasBuffer);
                        Assert.Equal(theme == "clay-dark", canvas.Palette.Background.GetBrightness() < 0.5f);
                    }
                });
            }
        }
    }
}

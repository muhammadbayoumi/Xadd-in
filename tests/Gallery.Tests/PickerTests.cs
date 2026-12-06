using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using mbi.gallery;
using Xunit;

namespace Gallery.Tests
{
    /// <summary>The picker lists what the catalogue holds, and nothing it does not.</summary>
    public class PickerTests
    {
        [Fact]
        public void The_picker_lists_every_scenario_at_every_size_under_its_surface()
        {
            Sta.Run(() =>
            {
                using (var picker = new PickerForm(ScenarioCatalog.All))
                {
                    TreeView tree = picker.Controls.OfType<TreeView>().Single();

                    IEnumerable<string> listed = tree.Nodes.Cast<TreeNode>()
                        .SelectMany(surface => surface.Nodes.Cast<TreeNode>().Select(state => surface.Text + " / " + state.Text));
                    IEnumerable<string> expected = ScenarioCatalog.All
                        .SelectMany(s => s.Sizes.Select(size => s.Sizes.Count > 1 ? $"{s.Id}, {size}" : s.Id));

                    Assert.Equal(expected, listed);
                }
            });
        }

        [Fact]
        public void The_picker_offers_open_and_capture_as_native_buttons()
        {
            Sta.Run(() =>
            {
                using (var picker = new PickerForm(ScenarioCatalog.All))
                {
                    List<Button> buttons = Descendants(picker).OfType<Button>().ToList();

                    Assert.Equal(new[] { "Capture all…", "Open" }, buttons.Select(b => b.Text));
                    Assert.All(buttons, b => Assert.Equal(FlatStyle.System, b.FlatStyle));
                }
            });
        }

        private static IEnumerable<Control> Descendants(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                yield return child;
                foreach (Control grandchild in Descendants(child)) yield return grandchild;
            }
        }
    }
}

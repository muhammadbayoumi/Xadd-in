using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using System.Xml.Linq;
using mbi.platform.window;
using mbi.rebarx.ui;
using mbi.window.core;
using Xunit;

namespace RebarX.UI.Tests
{
    public class JointChoiceTests
    {
        private static ApprovedField Joint => ApprovedField.Load().Single(f => f.Id == "joint");

        [Theory]
        [InlineData(WindowLook.Clay, WindowThemeChoice.Light, 520, 216)]
        [InlineData(WindowLook.Mint, WindowThemeChoice.Light, 320, 165)]
        [InlineData(WindowLook.Clay, WindowThemeChoice.Dark, 320, 165)]
        [InlineData(WindowLook.Mint, WindowThemeChoice.Dark, 520, 216)]
        public void NoSelectionUntilPickedAndEveryOptionDrawsItsOwnDetail(
            WindowLook look, WindowThemeChoice mode, int width, int height)
        {
            var field = Joint;
            var theme = WindowTheme.ForSettings(look, mode, false, null, true);
            using (var picker = new JointChoice(field, theme) { Size = new Size(width, height) })
            {
                picker.CreateControl();
                var box = Assert.Single(picker.Controls.OfType<ComboBox>());
                Assert.Equal(ComboBoxStyle.DropDownList, box.DropDownStyle);
                Assert.Equal(field.Label, box.AccessibleName);
                Assert.Equal(field.Options.Count + 1, box.Items.Count);
                Assert.Null(picker.Selected);
                Assert.Equal(theme.Page.Card, picker.BackColor);
                var changed = new List<string>();
                picker.SelectionChanged += (sender, args) => changed.Add(picker.Selected?.Id);
                int bottom = box.Top - picker.Font.Height * 2;
                Assert.True(bottom > 0);
                var drawings = new List<int[]> { Drawing(picker, bottom) };
                for (int i = 0; i < field.Options.Count; i++)
                {
                    box.SelectedIndex = i + 1;
                    var option = field.Options[i];
                    Assert.Same(option, picker.Selected);
                    Assert.Contains(option.Label, box.Text);
                    Assert.Equal(option.Conditional, box.Text.Contains("check applicability"));
                    var pixels = Drawing(picker, bottom);
                    if (option.Id == "mechanical" || option.Id == "welded")
                    {
                        // The sleeve has a hollow center. The weld has a solid cross there in both views.
                        // Sample the core of the stroke, away from its antialiased edges.
                        float scale = System.Math.Min(width / 220f, bottom / 100f);
                        foreach (int side in new[] { -1, 1 })
                        {
                            int x = (int)System.Math.Round(width / 2f + side * 54 * scale);
                            int center = pixels[(bottom / 2) * width + x];
                            Color expected = option.Id == "mechanical" ? theme.Page.Card : theme.Focus;
                            Assert.Equal(expected.ToArgb(), center);
                        }
                    }
                    // Either view could keep drawing the unresolved marker while the other changes.
                    foreach (var old in drawings)
                    {
                        Assert.True(Different(old, pixels, width, 0));
                        Assert.True(Different(old, pixels, width, width / 2));
                    }
                    drawings.Add(pixels);
                }
                Assert.Equal(field.Options.Select(o => o.Id), changed);
                var last = picker.Selected;
                picker.ApplyTheme(WindowTheme.Contrast());
                Assert.Same(last, picker.Selected);
                Assert.Equal(WindowTheme.Contrast().Page.Card, picker.BackColor);
                box.SelectedIndex = 0;
                Assert.Null(picker.Selected);
                Assert.Null(changed.Last());
            }
        }

        [Fact]
        public void DiagramFollowsTheOptionIdEvenWhenTheReviewRenamesAndReordersTheList()
        {
            var current = Joint;
            var revised = ApprovedField.Read(XElement.Parse(
                "<settings version='1'><field id='joint' status='approved' decision='example' " +
                "label='Detail' help='Pick' source='Test' ifBlank='Blank'>" +
                "<option id='turns' label='Revised wording' applicability='supported'/>" +
                "<option id='future' label='New option' applicability='conditional'/></field></settings>")).Single();
            using (var first = new JointChoice(current, WindowTheme.Contrast()))
            using (var next = new JointChoice(revised, WindowTheme.Contrast()))
            {
                first.CreateControl();
                next.CreateControl();
                var original = first.Controls.OfType<ComboBox>().Single();
                var second = next.Controls.OfType<ComboBox>().Single();
                int bottom = original.Top - 2 * first.Font.Height;
                Assert.True(bottom > 0);
                var unresolved = Drawing(first, bottom);
                original.SelectedIndex = 2;
                second.SelectedIndex = 1;
                Assert.Equal("Revised wording", second.Text);
                Assert.Equal(Drawing(first, bottom), Drawing(next, bottom));
                second.SelectedIndex = 2;
                Assert.Equal(unresolved, Drawing(next, bottom));
            }
        }

        [Fact]
        public void WheelOnClosedListIsHandledAndForwardedWithoutChangingTheSelection()
        {
            using (var picker = new JointChoice(Joint, WindowTheme.Contrast()))
            {
                picker.CreateControl();
                var box = picker.Controls.OfType<ComboBox>().Single();
                box.SelectedIndex = 2;
                int wheel = 0;
                picker.MouseWheel += (_, e) => wheel += e.Delta;
                var turn = new HandledMouseEventArgs(MouseButtons.None, 0, 5, 5, 120);
                typeof(ComboBox).GetMethod("OnMouseWheel", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(box, new object[] { turn });
                Assert.True(turn.Handled);
                Assert.Equal(120, wheel);
                Assert.Equal(2, box.SelectedIndex);
            }
        }

        private static bool Different(int[] first, int[] second, int width, int offset)
        {
            for (int row = offset; row < first.Length; row += width)
                for (int i = row; i < row + width / 2; i++)
                    if (first[i] != second[i]) return true;
            return false;
        }

        // Read only the illustration. A different caption or list label cannot make this check pass.
        private static int[] Drawing(JointChoice picker, int bottom)
        {
            using (var image = new Bitmap(picker.Width, picker.Height))
            {
                picker.DrawToBitmap(image, picker.ClientRectangle);
                var pixels = new int[bottom * image.Width];
                for (int y = 0; y < bottom; y++)
                    for (int x = 0; x < image.Width; x++)
                        pixels[y * image.Width + x] = image.GetPixel(x, y).ToArgb();
                return pixels;
            }
        }
    }
}

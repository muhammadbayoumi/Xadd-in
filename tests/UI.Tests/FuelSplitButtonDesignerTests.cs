using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// Fuel on the RateX tab is a split button, <c>splitFuel</c>, bound from its ViewList row by
    /// <c>BindSplitButton</c> (#973). It starts hidden with five hidden menu buttons and two separators, so it
    /// stays out of sight until a _SYS_RIBBON_CONTROLS row names it; the binding, not the designer, gives it
    /// its click and tags.
    /// </summary>
    public class FuelSplitButtonDesignerTests
    {
        private static string Root()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "mbiXaddin.slnx"))) dir = dir.Parent;
            Assert.True(dir != null, "Could not locate the repository root (mbiXaddin.slnx).");
            return dir.FullName;
        }

        private static string Read(params string[] parts)
            => File.ReadAllText(Path.Combine(new[] { Root() }.Concat(parts).ToArray())).Replace("\r", string.Empty);

        private static string Designer() => Read("mbiXaddin", "mbiXRibbon.Designer.cs");

        private static string Ribbon() => Read("mbiXaddin", "mbiXRibbon.cs");

        private static string Dense(string text) => Regex.Replace(text, @"\s+", "");

        [Fact]
        public void Fuel_is_a_large_split_button()
        {
            string designer = Designer();

            Assert.Contains("internal Microsoft.Office.Tools.Ribbon.RibbonSplitButton splitFuel;", designer, StringComparison.Ordinal);
            Assert.Contains("this.splitFuel = this.Factory.CreateRibbonSplitButton();", designer, StringComparison.Ordinal);
            Assert.Contains("this.splitFuel.Label = \"Fuel\";", designer, StringComparison.Ordinal);
            Assert.Contains("this.splitFuel.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;",
                designer, StringComparison.Ordinal);
        }

        [Fact]
        public void Fuel_and_its_view_buttons_start_hidden()
        {
            string designer = Designer();

            Assert.Contains("this.splitFuel.Visible = false;", designer, StringComparison.Ordinal);
            for (int n = 1; n <= 5; n++)
            {
                Assert.Contains("this.splitFuelView" + n + ".Visible = false;", designer, StringComparison.Ordinal);
                Assert.Contains("this.splitFuelView" + n + ".Label = \"View " + n + "\";", designer, StringComparison.Ordinal);
                Assert.Contains("this.splitFuelView" + n + ".ShowImage = true;", designer, StringComparison.Ordinal);
                Assert.Contains("internal Microsoft.Office.Tools.Ribbon.RibbonButton splitFuelView" + n + ";",
                    designer, StringComparison.Ordinal);
            }
        }

        [Fact]
        public void The_menu_holds_its_views_and_separators_in_order()
        {
            string designer = Designer();

            string[] items =
            {
                "splitFuelView1",
                "splitFuelSeparator1",
                "splitFuelView2",
                "splitFuelView3",
                "splitFuelSeparator2",
                "splitFuelView4",
                "splitFuelView5",
            };

            int previous = -1;
            foreach (string item in items)
            {
                string line = "this.splitFuel.Items.Add(this." + item + ");";
                Assert.Contains(line, designer, StringComparison.Ordinal);
                int at = designer.IndexOf(line, StringComparison.Ordinal);
                Assert.True(at > previous, item + " is added out of order.");
                previous = at;
            }

            for (int n = 1; n <= 2; n++)
            {
                Assert.Contains("this.splitFuelSeparator" + n + " = this.Factory.CreateRibbonSeparator();",
                    designer, StringComparison.Ordinal);
                Assert.Contains("this.splitFuelSeparator" + n + ".Name = \"splitFuelSeparator" + n + "\";",
                    designer, StringComparison.Ordinal);
                Assert.Contains("internal Microsoft.Office.Tools.Ribbon.RibbonSeparator splitFuelSeparator" + n + ";",
                    designer, StringComparison.Ordinal);
            }
        }

        [Fact]
        public void The_designer_leaves_click_and_tag_to_the_binding()
        {
            string designer = Designer();

            Assert.DoesNotContain("splitFuel.Click", designer, StringComparison.Ordinal);
            Assert.DoesNotContain("splitFuel.Tag", designer, StringComparison.Ordinal);
            for (int n = 1; n <= 5; n++)
            {
                Assert.DoesNotContain("splitFuelView" + n + ".Click", designer, StringComparison.Ordinal);
                Assert.DoesNotContain("splitFuelView" + n + ".Tag", designer, StringComparison.Ordinal);
            }
        }

        [Fact]
        public void The_empty_Fuel_menu_is_gone()
        {
            Assert.DoesNotContain("mnuFuel", Designer(), StringComparison.Ordinal);
            Assert.DoesNotContain("mnuFuel", Ribbon(), StringComparison.Ordinal);
        }

        [Fact]
        public void The_ribbon_binds_Fuel_with_its_five_view_buttons()
        {
            Assert.Contains(
                "_ribbon.BindSplitButton(this.splitFuel,new[]{this.splitFuelView1,this.splitFuelView2,this.splitFuelView3,this.splitFuelView4,this.splitFuelView5});",
                Dense(Ribbon()), StringComparison.Ordinal);
        }

        [Fact]
        public void The_update_lock_knows_Fuels_owner()
        {
            Assert.Contains("||item==this.splitFuel", Dense(Ribbon()), StringComparison.Ordinal);
        }

        [Fact]
        public void Fuel_keeps_its_icon_and_older_versions_keep_theirs()
        {
            var icons = JObject.Parse(Read("Icons", "icons_map.json"))["Icons"].Children<JObject>().ToList();
            var menu = icons.Where(o => (string)o["ControlName"] == "mnuFuel").ToList();
            var split = icons.Where(o => (string)o["ControlName"] == "splitFuel").ToList();

            Assert.Single(menu);
            Assert.Single(split);
            Assert.Equal((string)menu[0]["FileName"], (string)split[0]["FileName"]);
        }
    }
}

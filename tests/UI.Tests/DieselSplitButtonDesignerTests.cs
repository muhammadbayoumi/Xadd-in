using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// Diesel on the RateX tab is a split button, <c>splitDiesel</c>, bound from its ViewList row by
    /// <c>BindSplitButton</c> (#836, #864). It starts hidden with five hidden menu buttons, so it stays out of
    /// sight until a _SYS_RIBBON_CONTROLS row names it; the binding, not the designer, gives it its click and tags.
    /// </summary>
    public class DieselSplitButtonDesignerTests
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
        public void Diesel_is_a_large_split_button()
        {
            string designer = Designer();

            Assert.Contains("internal Microsoft.Office.Tools.Ribbon.RibbonSplitButton splitDiesel;", designer, StringComparison.Ordinal);
            Assert.Contains("this.splitDiesel = this.Factory.CreateRibbonSplitButton();", designer, StringComparison.Ordinal);
            Assert.Contains("this.splitDiesel.Label = \"Diesel\";", designer, StringComparison.Ordinal);
            Assert.Contains("this.splitDiesel.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;",
                designer, StringComparison.Ordinal);
        }

        [Fact]
        public void Diesel_sits_where_the_plain_button_was()
        {
            Assert.Contains(
                "this.group5.Items.Add(this.btnLiquidBitumen);\n            this.group5.Items.Add(this.splitDiesel);\n            this.group5.Items.Add(this.splitFuel);",
                Designer(), StringComparison.Ordinal);
        }

        [Fact]
        public void The_menu_holds_five_view_buttons_in_order()
        {
            string designer = Designer();
            int previous = -1;
            for (int n = 1; n <= 5; n++)
            {
                string line = "this.splitDiesel.Items.Add(this.splitDieselView" + n + ");";
                Assert.Contains(line, designer, StringComparison.Ordinal);
                int at = designer.IndexOf(line, StringComparison.Ordinal);
                Assert.True(at > previous, "splitDieselView" + n + " is added out of order.");
                previous = at;
            }
        }

        [Fact]
        public void Diesel_and_its_view_buttons_start_hidden()
        {
            string designer = Designer();

            Assert.Contains("this.splitDiesel.Visible = false;", designer, StringComparison.Ordinal);
            for (int n = 1; n <= 5; n++)
            {
                Assert.Contains("this.splitDieselView" + n + ".Visible = false;", designer, StringComparison.Ordinal);
                Assert.Contains("internal Microsoft.Office.Tools.Ribbon.RibbonButton splitDieselView" + n + ";",
                    designer, StringComparison.Ordinal);
            }
        }

        [Fact]
        public void The_designer_leaves_click_and_tag_to_the_binding()
        {
            string designer = Designer();

            Assert.DoesNotContain("splitDiesel.Click", designer, StringComparison.Ordinal);
            Assert.DoesNotContain("splitDiesel.Tag", designer, StringComparison.Ordinal);
            for (int n = 1; n <= 5; n++)
            {
                Assert.DoesNotContain("splitDieselView" + n + ".Click", designer, StringComparison.Ordinal);
                Assert.DoesNotContain("splitDieselView" + n + ".Tag", designer, StringComparison.Ordinal);
            }
        }

        [Fact]
        public void The_plain_Diesel_button_is_gone()
        {
            Assert.DoesNotContain("btnDiesel", Designer(), StringComparison.Ordinal);
            Assert.DoesNotContain("btnDiesel", Ribbon(), StringComparison.Ordinal);
        }

        [Fact]
        public void The_ribbon_binds_Diesel_with_its_five_view_buttons()
        {
            Assert.Contains(
                "_ribbon.BindSplitButton(this.splitDiesel,new[]{this.splitDieselView1,this.splitDieselView2,this.splitDieselView3,this.splitDieselView4,this.splitDieselView5});",
                Dense(Ribbon()), StringComparison.Ordinal);
        }

        [Fact]
        public void The_update_lock_knows_Diesels_owner()
        {
            Assert.Contains("||item==this.splitDiesel", Dense(Ribbon()), StringComparison.Ordinal);
        }

        [Fact]
        public void Diesel_keeps_its_icon_and_older_versions_keep_theirs()
        {
            var icons = JObject.Parse(Read("Icons", "icons_map.json"))["Icons"].Children<JObject>().ToList();
            var plain = icons.Where(o => (string)o["ControlName"] == "btnDiesel").ToList();
            var split = icons.Where(o => (string)o["ControlName"] == "splitDiesel").ToList();

            Assert.Single(plain);
            Assert.Single(split);
            Assert.Equal((string)plain[0]["FileName"], (string)split[0]["FileName"]);
        }
    }
}

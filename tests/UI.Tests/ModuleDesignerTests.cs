using System;
using System.IO;
using mbiXaddin.Core.Modules;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// Guard G4's designer half (design 2.5.1, 2.5.5 and 2.9): every control the catalogue names is declared in the
    /// ribbon designer with its kind, each module group sits in the Module tab and each entry button in its module's
    /// group, the tab is hidden and placed beside Repository, and the Module toggle follows the Repository toggle. The
    /// ribbon finds a module's controls by these names, so a name the designer lacks would leave a module with no button.
    /// </summary>
    public class ModuleDesignerTests
    {
        private static string Designer()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "mbiXaddin.slnx"))) dir = dir.Parent;
            Assert.True(dir != null, "Could not locate the repository root (mbiXaddin.slnx).");
            string path = Path.Combine(dir.FullName, "mbiXaddin", "mbiXRibbon.Designer.cs");
            return File.ReadAllText(path).Replace("\r", string.Empty);
        }

        private static void AssertDeclared(string designer, string kind, string name)
            => Assert.Contains("internal Microsoft.Office.Tools.Ribbon." + kind + " " + name + ";", designer, StringComparison.Ordinal);

        [Fact]
        public void The_Module_tab_is_declared_hidden_beside_Repository()
        {
            string designer = Designer();
            string tab = ModuleCatalog.TabControl;

            AssertDeclared(designer, "RibbonTab", tab);
            Assert.Contains("this." + tab + ".Visible = false;", designer, StringComparison.Ordinal);
            Assert.Contains("this." + tab + ".Position = this.Factory.RibbonPosition.BeforeOfficeId(\"TabInsert\");",
                designer, StringComparison.Ordinal);
            Assert.Contains("this.Tabs.Add(this.tabRepository);\n            this.Tabs.Add(this." + tab + ");",
                designer, StringComparison.Ordinal);
        }

        [Fact]
        public void The_Module_toggle_follows_the_Repository_toggle_and_has_its_handler()
        {
            string designer = Designer();

            AssertDeclared(designer, "RibbonToggleButton", "tglShowTabModule");
            Assert.Contains(
                "this.group1.Items.Add(this.tglShowTabRepository);\n            this.group1.Items.Add(this.tglShowTabModule);",
                designer, StringComparison.Ordinal);
            Assert.Contains(
                "this.tglShowTabModule.Click += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.tglShowTabModule_Click);",
                designer, StringComparison.Ordinal);
        }

        [Fact]
        public void Every_module_group_is_declared_hidden_in_the_Module_tab()
        {
            string designer = Designer();
            foreach (ModuleDescriptor module in ModuleCatalog.All)
            {
                AssertDeclared(designer, "RibbonGroup", module.GroupControl);
                Assert.Contains("this." + ModuleCatalog.TabControl + ".Groups.Add(this." + module.GroupControl + ");",
                    designer, StringComparison.Ordinal);
                Assert.Contains("this." + module.GroupControl + ".Visible = false;", designer, StringComparison.Ordinal);
            }
        }

        [Fact]
        public void Every_entry_button_is_declared_in_its_group_with_no_designer_click()
        {
            string designer = Designer();
            foreach (ModuleDescriptor module in ModuleCatalog.All)
            foreach (EntryCommandDescriptor command in module.Commands)
            {
                AssertDeclared(designer, "RibbonButton", command.ButtonControl);
                Assert.Contains("this." + module.GroupControl + ".Items.Add(this." + command.ButtonControl + ");",
                    designer, StringComparison.Ordinal);

                // The module's command attaches its own Click (design 2.5.1; AssetCommand's pattern).
                Assert.DoesNotContain("this." + command.ButtonControl + ".Click +=", designer, StringComparison.Ordinal);
            }
        }
    }
}

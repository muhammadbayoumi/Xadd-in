using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;
using Xunit.Sdk;

namespace Sync.Tests
{
    /// <summary>
    /// The ribbon's module wiring (part (b4) of M1, #127; design 2.5.2, 2.5.3, 2.5.5 and 2.9). The ribbon file compiles in
    /// no test project, so its calls are held against the scrubbed source:
    /// <list type="bullet">
    /// <item>G5's wiring half: both optional-tab toggles go through <c>ApplyOptionalTabToggle</c>, the region policy
    /// through <c>SetTabShown</c>, and no tab's <c>Visible</c> is written anywhere else.</item>
    /// <item>G4's wiring half: <c>HasOwner</c> asks <c>ModuleCatalog.OwnsControl</c>; no host file but the designer names
    /// a module's own control, so only <c>ModuleCommand</c>, which receives them, writes them.</item>
    /// <item>G15's wiring half: the first-run loop skips a tab <c>ShouldReduceTab</c> refuses.</item>
    /// <item>The module commands are made with the others, and drawn after the update latch has seen the notification
    /// (design 2.4.3), then the toggle follows the groups (D-M2).</item>
    /// </list>
    /// Each check takes the text it reads, so its self-test feeds it a planted copy and watches it fail.
    /// </summary>
    public class ModuleTabWiringGuardTests
    {
        private static readonly string[] OptionalTabs = { "tabRepository", "tabModule", "tabEgypt", "tabGCC" };

        private static string Ribbon()
            => SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed("mbiXaddin", "mbiXRibbon.cs"));

        /// <summary>A member's body: an expression body as "=>...;", else the braces-and-all block.</summary>
        private static string MemberBody(string dense, string signature)
        {
            int at = dense.IndexOf(signature, StringComparison.Ordinal);
            Assert.True(at >= 0, $"No method '{signature}' - re-anchor this guard.");
            int after = at + signature.Length;
            if (string.CompareOrdinal(dense, after, "=>", 0, 2) != 0) return SourceTextGuard.Body(dense, signature);
            Assert.True(dense.IndexOf(signature, at + 1, StringComparison.Ordinal) < 0, $"'{signature}' is not unique.");
            return dense.Substring(after, dense.IndexOf(';', after) - after + 1);
        }

        // ── G5 ──────────────────────────────────────────────────────────────────────────────────────────────────────

        private static void AssertToggles(string ribbon)
        {
            Assert.Equal("=>ApplyOptionalTabToggle(this.tglShowTabRepository,this.tabRepository);",
                MemberBody(ribbon, "privatevoidtglShowTabRepository_Click(objectsender,RibbonControlEventArgse)"));
            Assert.Equal("=>ApplyOptionalTabToggle(this.tglShowTabModule,this.tabModule);",
                MemberBody(ribbon, "privatevoidtglShowTabModule_Click(objectsender,RibbonControlEventArgse)"));

            string apply = SourceTextGuard.Body(ribbon, "privatevoidApplyOptionalTabToggle(RibbonToggleButtontoggle,RibbonTabtab)");
            Assert.Contains("SetTabShown(tab,toggle.Checked,activateOnShow:true);", apply, StringComparison.Ordinal);
        }

        private static void AssertRegionPolicy(string ribbon)
        {
            string body = SourceTextGuard.Body(ribbon, "privatevoidApplyRegionTabPolicy(stringregionCode)");
            Assert.Contains("SetTabShown(this.tabEgypt,showEgypt,activateOnShow:false);", body, StringComparison.Ordinal);
            Assert.Contains("SetTabShown(this.tabGCC,showGcc,activateOnShow:false);", body, StringComparison.Ordinal);
            Assert.DoesNotContain("ActivateTabSafely(", body, StringComparison.Ordinal);
        }

        /// <summary>A tab's Visible is written only by SetTabShown, from the one rule.</summary>
        private static void AssertOneTabWriter(string ribbon)
        {
            foreach (string tab in OptionalTabs)
                Assert.False(Regex.IsMatch(ribbon, @"\b" + tab + @"\.Visible=(?!=)"), $"'{tab}.Visible' is written outside SetTabShown.");

            string helper = SourceTextGuard.Body(ribbon, "privatevoidSetTabShown(RibbonTabtab,boolshow,boolactivateOnShow)");
            Assert.Contains("varsteps=OptionalTabRule.Decide(show,tab.Visible,activateOnShow);", helper, StringComparison.Ordinal);
            Assert.Contains("if(steps.LeaveFirst)ActivateTabSafely(this.tabRateX);", helper, StringComparison.Ordinal);
            Assert.Contains("if(tab.Visible!=steps.NewVisible)tab.Visible=steps.NewVisible;", helper, StringComparison.Ordinal);
            Assert.Contains("if(steps.ActivateAfter)ActivateTabSafely(tab);", helper, StringComparison.Ordinal);

            string withoutHelper = ribbon.Replace(helper, string.Empty);
            Assert.False(Regex.IsMatch(withoutHelper, @"\btab\.Visible=(?!=)"), "A tab's Visible is written outside SetTabShown.");
        }

        [Fact]
        public void G5_both_toggles_go_through_the_one_helper() => AssertToggles(Ribbon());

        [Fact]
        public void G5_the_region_policy_goes_through_SetTabShown_and_never_activates() => AssertRegionPolicy(Ribbon());

        [Fact]
        public void G5_only_SetTabShown_writes_a_tabs_Visible() => AssertOneTabWriter(Ribbon());

        [Fact]
        public void G5_self_test_catches_a_copied_handler()
        {
            string planted =
                "privatevoidtglShowTabRepository_Click(objectsender,RibbonControlEventArgse)=>ApplyOptionalTabToggle(this.tglShowTabRepository,this.tabRepository);" +
                "privatevoidtglShowTabModule_Click(objectsender,RibbonControlEventArgse){if(!tglShowTabModule.Checked)ActivateTabSafely(this.tabRateX);}" +
                "privatevoidApplyOptionalTabToggle(RibbonToggleButtontoggle,RibbonTabtab){SetTabShown(tab,toggle.Checked,activateOnShow:true);}";
            Assert.ThrowsAny<XunitException>(() => AssertToggles(planted));
        }

        [Fact]
        public void G5_self_test_catches_a_direct_tab_write()
        {
            string helper =
                "privatevoidSetTabShown(RibbonTabtab,boolshow,boolactivateOnShow){varsteps=OptionalTabRule.Decide(show,tab.Visible,activateOnShow);" +
                "if(steps.LeaveFirst)ActivateTabSafely(this.tabRateX);if(tab.Visible!=steps.NewVisible)tab.Visible=steps.NewVisible;" +
                "if(steps.ActivateAfter)ActivateTabSafely(tab);}";
            AssertOneTabWriter(helper + "if(this.tabModule.Visible!=x){}");
            Assert.ThrowsAny<XunitException>(() => AssertOneTabWriter(helper + "this.tabModule.Visible=true;"));
        }

        // ── G4 ──────────────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Every control a module owns, read from the catalogue's source (UI.Tests ties the same names to the designer).</summary>
        private static IReadOnlyList<string> OwnedControls()
        {
            string catalogue = File.ReadAllText(Path.Combine(SourceTextGuard.RepoRoot(), "mbiXaddin", "Core", "Modules", "ModuleCatalog.cs"));
            var names = Regex.Matches(catalogue, @"groupControl:\s*""(\w+)""").Cast<Match>().Select(m => m.Groups[1].Value)
                .Concat(Regex.Matches(catalogue, @"new EntryCommandDescriptor\(""\w+"",\s*""(\w+)""").Cast<Match>().Select(m => m.Groups[1].Value))
                .ToList();
            Assert.True(names.Count >= 2, "The catalogue's owned controls could not be read - re-anchor this guard.");
            return names;
        }

        private static void AssertNoHostFileNames(string relativePath, string scrubbed, IEnumerable<string> owned)
        {
            foreach (string name in owned)
                Assert.False(Regex.IsMatch(scrubbed, @"\b" + name + @"\b"), $"{relativePath} names the module's own control '{name}'.");
        }

        [Fact]
        public void G4_HasOwner_asks_the_catalogue()
        {
            string body = MemberBody(Ribbon(), "privateboolHasOwner(RibbonComponentitem)");
            Assert.Contains("||ModuleCatalog.OwnsControl(item.Name)", body, StringComparison.Ordinal);
        }

        [Fact]
        public void G4_no_host_file_but_the_designer_names_a_modules_own_control()
        {
            IReadOnlyList<string> owned = OwnedControls();
            string root = Path.Combine(SourceTextGuard.RepoRoot(), "mbiXaddin");
            int scanned = 0;
            foreach (string path in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                string relative = path.Substring(root.Length + 1);
                if (relative.StartsWith("bin", StringComparison.OrdinalIgnoreCase) || relative.StartsWith("obj", StringComparison.OrdinalIgnoreCase)) continue;
                if (string.Equals(relative, "mbiXRibbon.Designer.cs", StringComparison.OrdinalIgnoreCase)) continue;
                AssertNoHostFileNames(relative, SourceTextGuard.Scrub(File.ReadAllText(path)), owned);
                scanned++;
            }

            Assert.True(scanned > 100, $"Only {scanned} host files were scanned.");
        }

        [Fact]
        public void G4_self_test_catches_a_direct_write_to_a_modules_group()
        {
            Assert.ThrowsAny<XunitException>(() =>
                AssertNoHostFileNames("mbiXRibbon.cs", "this.grpStationX.Visible = true;", OwnedControls()));
            AssertNoHostFileNames("mbiXRibbon.cs", "var groupControl = module.GroupControl;", OwnedControls());
        }

        // ── G15 ─────────────────────────────────────────────────────────────────────────────────────────────────────

        private const string ReducedLoop =
            "foreach(vartabinthis.Tabs){if(!FirstRunSetupView.ShouldReduceTab(tab.Name))continue;foreach(vargroupintab.Groups)";

        private static void AssertReductionSkipsTheModuleTab(string ribbon)
            => Assert.Contains(ReducedLoop,
                SourceTextGuard.Body(ribbon, "privatevoidEnterSetupPresentationIfNeeded()"), StringComparison.Ordinal);

        [Fact]
        public void G15_the_first_run_loop_asks_ShouldReduceTab() => AssertReductionSkipsTheModuleTab(Ribbon());

        [Fact]
        public void G15_self_test_catches_the_loop_without_the_call()
        {
            Assert.ThrowsAny<XunitException>(() => AssertReductionSkipsTheModuleTab(
                "privatevoidEnterSetupPresentationIfNeeded(){foreach(vartabinthis.Tabs)foreach(vargroupintab.Groups){}}"));
        }

        // ── The module commands ─────────────────────────────────────────────────────────────────────────────────────

        private static void AssertModulesDrawnAfterTheLatch(string ribbon)
        {
            string body = SourceTextGuard.Body(ribbon, "privatevoidApplyStateToControls(AddinSnapshotsnap)");
            int latch = body.IndexOf("boollockRibbon=_requiredUpdateLock.Observe(blocked,snap.UpdateState);", StringComparison.Ordinal);
            int draw = body.IndexOf("RenderModules(snap,lockRibbon);", StringComparison.Ordinal);
            Assert.True(latch >= 0, "ApplyStateToControls no longer observes the latch - re-anchor this guard.");
            Assert.True(draw > latch, "The module commands must be drawn after the update latch has seen the notification.");
        }

        [Fact]
        public void The_module_commands_are_made_with_the_other_commands()
        {
            string body = SourceTextGuard.Body(Ribbon(), "privatevoidInitializeCommands()");
            Assert.Contains("CreateModuleCommands();", body, StringComparison.Ordinal);
        }

        [Fact]
        public void The_module_commands_are_drawn_after_the_latch() => AssertModulesDrawnAfterTheLatch(Ribbon());

        [Fact]
        public void Self_test_catches_the_modules_drawn_before_the_latch()
        {
            Assert.ThrowsAny<XunitException>(() => AssertModulesDrawnAfterTheLatch(
                "privatevoidApplyStateToControls(AddinSnapshotsnap){RenderModules(snap,lockRibbon);" +
                "boollockRibbon=_requiredUpdateLock.Observe(blocked,snap.UpdateState);}"));
        }

        private static void AssertToggleFollowsTheGroups(string ribbon)
        {
            string body = SourceTextGuard.Body(ribbon, "privatevoidRenderModules(AddinSnapshotsnap,boolblocked)");
            // The latch's answer itself, never a constant: the draw must see the block the latch holds.
            int draw = body.IndexOf("command.Render(snap,blocked);", StringComparison.Ordinal);
            int policy = body.IndexOf("ApplyModuleTabPolicy();", StringComparison.Ordinal);
            Assert.True(draw >= 0 && policy > draw, "ApplyModuleTabPolicy must run after every module command has drawn with the latch's answer.");
        }

        [Fact]
        public void The_toggle_follows_the_groups_after_they_are_drawn() => AssertToggleFollowsTheGroups(Ribbon());

        [Fact]
        public void Self_test_catches_a_draw_that_drops_the_latch()
        {
            Assert.ThrowsAny<XunitException>(() => AssertToggleFollowsTheGroups(
                "privatevoidRenderModules(AddinSnapshotsnap,boolblocked){foreach(ModuleCommandcommandin_moduleCommands)command.Render(snap,false);ApplyModuleTabPolicy();}"));
        }

        // ── D-M2 and design 2.5.3: the ribbon applies ModuleTabRule's verdict as it stands ─────────────────────────

        private static void AssertTabPolicyApplied(string ribbon)
        {
            string policy = SourceTextGuard.Body(ribbon, "privatevoidApplyModuleTabPolicy()");
            Assert.Contains("boolanyGroupVisible=_moduleCommands.Any(c=>c.GroupVisible);", policy, StringComparison.Ordinal);
            Assert.Contains("varsteps=ModuleTabRule.Decide(anyGroupVisible,this.tglShowTabModule.Checked,this.tabModule.Visible);", policy, StringComparison.Ordinal);
            Assert.Contains("if(steps.Collapse)CollapseModuleTabIfEmpty();", policy, StringComparison.Ordinal);
            Assert.Contains("this.tglShowTabModule.Visible=steps.ToggleVisible;", policy, StringComparison.Ordinal);

            string collapse = SourceTextGuard.Body(ribbon, "privatevoidCollapseModuleTabIfEmpty()");
            Assert.Contains("this.tglShowTabModule.Checked=false;", collapse, StringComparison.Ordinal);
            Assert.Contains("SetTabShown(this.tabModule,false,activateOnShow:false);", collapse, StringComparison.Ordinal);
        }

        private const string PlantedPolicy =
            "privatevoidApplyModuleTabPolicy(){try{boolanyGroupVisible=_moduleCommands.Any(c=>c.GroupVisible);" +
            "varsteps=ModuleTabRule.Decide(anyGroupVisible,this.tglShowTabModule.Checked,this.tabModule.Visible);" +
            "if(steps.Collapse)CollapseModuleTabIfEmpty();" +
            "if(this.tglShowTabModule.Visible!=steps.ToggleVisible)this.tglShowTabModule.Visible=steps.ToggleVisible;}catch(Exceptionex){}}";

        private const string PlantedCollapse =
            "privatevoidCollapseModuleTabIfEmpty(){if(this.tglShowTabModule.Checked)this.tglShowTabModule.Checked=false;" +
            "SetTabShown(this.tabModule,false,activateOnShow:false);}";

        [Fact]
        public void The_ribbon_applies_the_Module_tab_rule() => AssertTabPolicyApplied(Ribbon());

        [Fact]
        public void Self_test_the_planted_policy_passes() => AssertTabPolicyApplied(PlantedPolicy + PlantedCollapse);

        [Theory]
        [InlineData("if(steps.Collapse)CollapseModuleTabIfEmpty();", "")]
        [InlineData("this.tglShowTabModule.Visible=steps.ToggleVisible;", "this.tglShowTabModule.Visible=!steps.ToggleVisible;")]
        [InlineData("this.tglShowTabModule.Checked=false;", "this.tglShowTabModule.Checked=true;")]
        [InlineData("SetTabShown(this.tabModule,false,activateOnShow:false);", "")]
        public void Self_test_catches_a_policy_that_ignores_the_rule(string find, string replace)
        {
            string planted = (PlantedPolicy + PlantedCollapse).Replace(find, replace);
            Assert.ThrowsAny<XunitException>(() => AssertTabPolicyApplied(planted));
        }

        // ── ModuleCommand: the decisions left in a file no test compiles ────────────────────────────────────────

        private static string Command()
            => SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed("mbiXaddin", "UI", "Commands", "ModuleCommand.cs"));

        private const string CtorSignature =
            "publicModuleCommand(ModuleDescriptormodule,RibbonGroupgroup,RibbonButtonbutton,IAddinStatestate,IIconServiceicons,ILoggerServicelogger,ITelemetryServicetelemetry=null)";

        private static void AssertCommandWiring(string command)
        {
            string ctor = SourceTextGuard.Body(command, CtorSignature);
            // A Dark module shows only in a Developer build (design 2.5.6); a constant here shows it to every user.
            Assert.Contains("_developerBuild=LogMode.Current==RuntimeMode.Developer;", ctor, StringComparison.Ordinal);
            Assert.Contains("_button.Click+=OnClick;", ctor, StringComparison.Ordinal);

            string render = SourceTextGuard.Body(command, "publicvoidRender(AddinSnapshotsnap,boolblocked)");
            Assert.Contains("ModuleRibbonViewview=Decide(snap,blocked);", render, StringComparison.Ordinal);
            Assert.Contains("_group.Visible=view.GroupVisible;", render, StringComparison.Ordinal);

            string press = SourceTextGuard.Body(command, "publicasyncTaskExecuteAsync()");
            Assert.Contains("ModuleRibbonViewview=Decide(snap,ModuleButtonView.PressBlocked(_blocked,snap.IsBlockedByRequiredUpdate));", press, StringComparison.Ordinal);
            Assert.Contains("ModuleClickActionaction=ModuleButtonView.ClickActionFor(view.State);", press, StringComparison.Ordinal);
            int refuse = press.IndexOf("if(action!=ModuleClickAction.Open)", StringComparison.Ordinal);
            int returns = refuse < 0 ? -1 : press.IndexOf("return;", refuse, StringComparison.Ordinal);
            int open = press.IndexOf("ModuleSession.OpenAsync(", StringComparison.Ordinal);
            Assert.True(refuse >= 0 && returns > refuse && open > returns,
                "A press must return before ModuleSession.OpenAsync unless ClickActionFor says Open.");
        }

        private const string PlantedCommand =
            CtorSignature + "{_developerBuild=LogMode.Current==RuntimeMode.Developer;_button.Click+=OnClick;}" +
            "publicvoidRender(AddinSnapshotsnap,boolblocked){ModuleRibbonViewview=Decide(snap,blocked);" +
            "if(_group.Visible!=view.GroupVisible)_group.Visible=view.GroupVisible;}" +
            "publicasyncTaskExecuteAsync(){ModuleRibbonViewview=Decide(snap,ModuleButtonView.PressBlocked(_blocked,snap.IsBlockedByRequiredUpdate));" +
            "ModuleClickActionaction=ModuleButtonView.ClickActionFor(view.State);" +
            "if(action!=ModuleClickAction.Open){return;}awaitModuleSession.OpenAsync(_module.Id,_entry.CommandId,OwnerWindow());}";

        [Fact]
        public void The_module_command_keeps_its_decisions() => AssertCommandWiring(Command());

        [Fact]
        public void Self_test_the_planted_command_passes() => AssertCommandWiring(PlantedCommand);

        [Theory]
        [InlineData("_developerBuild=LogMode.Current==RuntimeMode.Developer;", "_developerBuild=true;")]
        [InlineData("_button.Click+=OnClick;", "")]
        [InlineData("_group.Visible=view.GroupVisible;", "")]
        [InlineData("PressBlocked(_blocked,snap.IsBlockedByRequiredUpdate)", "PressBlocked(_blocked,false)")]
        [InlineData("if(action!=ModuleClickAction.Open)", "if(action==ModuleClickAction.ShowLocked)")]
        public void Self_test_catches_a_command_that_drops_a_decision(string find, string replace)
        {
            Assert.ThrowsAny<XunitException>(() => AssertCommandWiring(PlantedCommand.Replace(find, replace)));
        }
    }
}

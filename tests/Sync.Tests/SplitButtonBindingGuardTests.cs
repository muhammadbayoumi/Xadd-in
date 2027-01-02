using System;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// ViewSplitPlanTests proves what a split button shows. This proves RibbonControlService binds a split
    /// button with that plan and routes its clicks through the shared handler (#836, #863).
    /// RibbonControlService and ViewListMenuBuilder carry VSTO and cannot be file-linked into net8, so the
    /// wiring is asserted against the source text. Nothing here clicks a ribbon button: the split button's
    /// behaviour in Excel is the owner's check once #864 puts Diesel on it.
    /// </summary>
    public class SplitButtonBindingGuardTests
    {
        private static string Service()
            => SourceTextGuard.Dense(
                SourceTextGuard.ReadScrubbed("mbiXaddin", "UI", "Commands", "RibbonControlService.cs"));

        private static string ViewList()
            => SourceTextGuard.Dense(
                SourceTextGuard.ReadScrubbed("mbiXaddin", "UI", "Commands", "ViewListMenuBuilder.cs"));

        private const string ApplySignature =
            "privatevoidApplyRowToSplitButton(RibbonSplitButtonsplit,IReadOnlyList<RibbonButton>slots)";

        private static int Count(string text, string token)
        {
            int n = 0;
            for (int at = text.IndexOf(token, StringComparison.Ordinal); at >= 0;
                 at = text.IndexOf(token, at + token.Length, StringComparison.Ordinal))
                n++;
            return n;
        }

        [Fact]
        public void The_click_handler_reads_the_tag_of_any_ribbon_control()
        {
            string body = SourceTextGuard.Body(Service(),
                "privatevoidOnDynamicButtonClick(objectsender,RibbonControlEventArgse)");
            Assert.Contains("(senderasRibbonComponent)?.Tag", body, StringComparison.Ordinal);
            Assert.DoesNotContain("senderasRibbonButton", body, StringComparison.Ordinal);
        }

        [Fact]
        public void A_split_button_is_remembered_for_rebinding()
        {
            string body = SourceTextGuard.Body(Service(),
                "publicvoidBindSplitButton(RibbonSplitButtonsplit,IReadOnlyList<RibbonButton>slots)");
            Assert.Contains("_boundSplits[split.Name]=newBoundSplit{Split=split,Slots=slots};", body, StringComparison.Ordinal);
            Assert.Contains("ApplyRowToSplitButton(split,slots);", body, StringComparison.Ordinal);
        }

        [Fact]
        public void Only_ViewList_rows_bind_a_split_button()
        {
            string body = SourceTextGuard.Body(Service(), ApplySignature);
            Assert.Contains("IsViewListNode", body, StringComparison.Ordinal);
            Assert.Contains("PickRowForCurrentRegion(candidates,split.Name)", body, StringComparison.Ordinal);
            Assert.Contains("ViewSplitPlanner.Plan(views,slots.Count)", body, StringComparison.Ordinal);
        }

        [Fact]
        public void A_split_button_shows_only_the_views_its_row_names()
        {
            string body = SourceTextGuard.Body(Service(), ApplySignature);
            int pick = body.IndexOf("ViewSplitPlanner.Pick(all,pick.SplitViewNames(),outvarmissing)", StringComparison.Ordinal);
            int plan = body.IndexOf("ViewSplitPlanner.Plan(views,slots.Count)", StringComparison.Ordinal);

            Assert.True(pick >= 0, "ApplyRowToSplitButton does not call ViewSplitPlanner.Pick with the row's Views.");
            Assert.True(plan > pick, "ViewSplitPlanner.Pick must run before ViewSplitPlanner.Plan.");
            Assert.Contains("varviews=ViewSplitPlanner.Pick(", body, StringComparison.Ordinal);
            Assert.Equal(1, Count(body, "views="));
        }

        [Fact]
        public void The_press_and_the_menu_open_the_planned_views()
        {
            string body = SourceTextGuard.Body(Service(), ApplySignature);

            Assert.EndsWith("plan.ClickView.ViewKey", TagOf(body, "split.Tag="), StringComparison.Ordinal);
            Assert.EndsWith("+v.ViewKey", TagOf(body, "slot.Tag="), StringComparison.Ordinal);
            Assert.Contains("varv=plan.MenuViews[i];", body, StringComparison.Ordinal);
        }

        /// <summary>What the one statement that starts with <paramref name="start"/> assigns.</summary>
        private static string TagOf(string body, string start)
        {
            Assert.Equal(1, Count(body, start));
            int at = body.IndexOf(start, StringComparison.Ordinal);
            return body.Substring(at, body.IndexOf(';', at) - at);
        }

        [Fact]
        public void The_click_and_the_menu_route_through_the_shared_handler()
        {
            string body = SourceTextGuard.Body(Service(), ApplySignature);
            Assert.Contains("split.Click-=OnDynamicButtonClick;", body, StringComparison.Ordinal);
            Assert.Contains("split.Click+=OnDynamicButtonClick;", body, StringComparison.Ordinal);
            Assert.True(Count(body, "-=OnDynamicButtonClick;") >= 2, "a menu button does not detach the shared handler");
            Assert.True(Count(body, "+=OnDynamicButtonClick;") >= 2, "a menu button does not attach the shared handler");
        }

        [Fact]
        public void The_menu_buttons_take_a_view_by_the_view_list_rule()
            => Assert.Contains("ViewListMenuBuilder.ApplyView(",
                SourceTextGuard.Body(Service(), ApplySignature), StringComparison.Ordinal);

        [Fact]
        public void A_reused_menu_button_drops_the_last_views_icon()
        {
            string body = SourceTextGuard.Body(Service(), ApplySignature);
            int clear = body.IndexOf("slot.Image=null;slot.OfficeImageId=string.Empty;slot.ShowImage=false;", StringComparison.Ordinal);
            Assert.True(clear >= 0, "a menu button keeps the icon of the view it showed before");
            Assert.True(clear < body.IndexOf("ViewListMenuBuilder.ApplyView(", StringComparison.Ordinal),
                "the icon is cleared after the view is applied");
        }

        [Fact]
        public void Rebinding_reapplies_split_buttons()
            => Assert.Contains("ApplyRowToSplitButton(",
                SourceTextGuard.Body(Service(), "publicvoidRebindAllButtons()"), StringComparison.Ordinal);

        [Fact]
        public void The_view_list_and_the_split_share_one_view_rule()
        {
            string code = ViewList();
            Assert.Contains("internalstaticViewMenuItemMap(ExportViewEntityv)", code, StringComparison.Ordinal);
            Assert.Contains(
                "internalstaticvoidApplyView(RibbonButtonbtn,ViewMenuItemv,stringentityKey,IIconServiceicons,boolisLarge)",
                code, StringComparison.Ordinal);
            Assert.Contains("ApplyView(btn,v,entityKey,icons,isLarge);",
                SourceTextGuard.Body(code,
                    "privatestaticRibbonButtonLeaf(RibbonFactoryfactory,ViewMenuItemv,stringentityKey,Action<string>exportView,IIconServiceicons,boolisLarge)"),
                StringComparison.Ordinal);
        }
    }
}

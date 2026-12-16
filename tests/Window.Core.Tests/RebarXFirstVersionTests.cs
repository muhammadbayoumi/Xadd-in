using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using mbi.window.core;
using Xunit;

namespace Window.Core.Tests
{
    /// <summary>
    /// RebarX's first version goes through the core as data, and each item comes out where the approved roles put it
    /// (muhammadbayoumi/oxygen#5, issuecomment-7507608871): plan #306, step 3's Done when, task 6e3 (#506). The test may
    /// name RebarX; the core does not. It names no RebarX table, since the R1 amendment renames them (#310).
    /// </summary>
    public class RebarXFirstVersionTests
    {
        // The one module these tests carry, as a product hands it to the window.
        private sealed class RebarX
        {
            public readonly TaskCompletionSource<bool> Writing = new TaskCompletionSource<bool>();
            public readonly WindowContent Content;
            public readonly WindowPage Schedule;
            public readonly WindowPage Inputs;
            public readonly StatusItem IssueCount;
            public readonly PageAction Recognize;

            public RebarX(int issues = 3)
            {
                // Writing the bar schedule is background work: it ends when the test completes it.
                var write = new PageAction("rebarx.write-schedule", "Write schedule", null,
                    new ButtonAction((token, progress) => Writing.Task, emphasis: ButtonEmphasis.Primary));
                var check = Other("rebarx.check", "Check the inputs");
                var export = Other("rebarx.export", "Export the schedule");
                Recognize = Other("rebarx.recognize", "Recognize this workbook");
                var choose = new PageChoice("rebarx.choose-element", "Choose element", null, new[]
                {
                    Other("rebarx.element.pile", "Pile"),
                    Other("rebarx.element.footing", "Footing"),
                });

                Schedule = new WindowPage("rebarx.schedule", "Bar schedule",
                    actions: new[] { check, write, export }, opensWithTab: "rebarx.issues",
                    emptyAction: Recognize, emptyChoice: choose);
                Schedule.Count = issues;
                Inputs = new WindowPage("rebarx.inputs", "Inputs", actions: new[] { check });

                var piles = new PageElement("rebarx.piles", "Piles", new[] { Schedule, Inputs });
                var group = new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[] { piles });

                var issuesTab = new SideTab("rebarx.issues", "Issues", new[]
                {
                    Other("rebarx.issues.refresh", "Check again"),
                    new PageAction("rebarx.issues.go-to", "Go to the cell", null,
                        new ButtonAction(() => { }, emphasis: ButtonEmphasis.Primary)),
                });
                var details = new SideTab("rebarx.details", "Details");
                var help = new SideTab("rebarx.help", "Help");
                var drawing = new SideTab("rebarx.drawing", "Drawing", inactive: InactiveReason.NotDecided);

                IssueCount = new StatusItem("rebarx.issue-count", Issues(issues), StatusTone.Warning,
                    opensTab: "rebarx.issues");

                Content = new WindowContent(new[] { group }, new[] { issuesTab, details, help, drawing },
                    new[] { IssueCount });
            }

            public static string Issues(int count)
            {
                return count + " issues";
            }
        }

        private sealed class Window
        {
            public readonly ButtonPart A2 = new ButtonPart("A2", id => null);
            public readonly ButtonPart D2 = new ButtonPart("D2", id => null);
            public readonly ActivityList D5 = new ActivityList();
            public readonly PageOpener Opener;

            public Window()
            {
                Opener = new PageOpener(A2, D2);
            }

            public ButtonSlot MainPlace
            {
                get { return A2.PlaceOf(A2.Rows.Single(row => row.Code == "A2.2")); }
            }

            public static string[] Own(ButtonPart part)
            {
                return part.Places.Where(place => place.Label != null).Select(place => place.Id).ToArray();
            }
        }

        private static PageAction Other(string id, string label)
        {
            return new PageAction(id, label, null, new ButtonAction(() => { }));
        }

        [Fact]
        public void B1b_holds_the_RebarX_group_with_Piles_and_its_pages()
        {
            var rebarx = new RebarX();

            PageGroup group = Assert.Single(rebarx.Content.Groups);
            Assert.Equal("RebarX", group.Title);
            Assert.Equal(PageGroupKind.Module, group.Kind);
            PageElement piles = Assert.Single(group.Elements);
            Assert.Equal("Piles", piles.Title);
            Assert.Equal(new[] { rebarx.Schedule, rebarx.Inputs }, piles.Pages);
            Assert.Same(group, rebarx.Content.GroupOf("rebarx.schedule"));
            Assert.Same(piles, group.ElementOf("rebarx.schedule"));
        }

        [Fact]
        public void A2_holds_Write_schedule_as_the_page_s_main_action()
        {
            var rebarx = new RebarX();
            var window = new Window();

            window.Opener.Open(rebarx.Content, "rebarx.schedule");

            Assert.Equal("Write schedule", rebarx.Schedule.MainAction.Label);
            Assert.Equal("rebarx.write-schedule", window.MainPlace.Id);
            Assert.Equal("Write schedule", window.MainPlace.Label);
            Assert.Equal(ButtonEmphasis.Primary, window.MainPlace.Emphasis);
            Assert.Equal(ButtonState.Active, window.MainPlace.State);
            Assert.True(window.MainPlace.Action.RunsInBackground);
        }

        [Fact]
        public void More_holds_the_other_actions_and_not_Recognize()
        {
            var rebarx = new RebarX();
            var window = new Window();

            window.Opener.Open(rebarx.Content, "rebarx.schedule");

            // A page's other actions are in ⋯ More (A2.5), not G1 (#526). Recognize stays in the empty state (#306
            // -7747888077, #413 item 37); «Recognize again» joins More with the rest of 6e3 at R4 (#508).
            string[] more = window.Opener.MoreActions.Select(action => action.Id).ToArray();
            Assert.Equal(new[] { "rebarx.check", "rebarx.export" }, more);
            Assert.DoesNotContain(rebarx.Recognize.Id, more);
        }

        [Fact]
        public void D_holds_Issues_Details_and_Help_with_Drawing_inactive()
        {
            var rebarx = new RebarX();

            Assert.Equal(new[] { "Issues", "Details", "Help", "Drawing" }, rebarx.Content.Tabs.Select(tab => tab.Title));
            Assert.All(rebarx.Content.Tabs.Take(3), tab => Assert.True(tab.IsActive));
            SideTab drawing = rebarx.Content.Tab("rebarx.drawing");
            Assert.False(drawing.IsActive);
            Assert.Equal(InactiveReason.NotDecided, drawing.Reason);
        }

        [Fact]
        public void The_schedule_opens_with_Issues_and_D2_holds_its_main_button()
        {
            var rebarx = new RebarX();
            var window = new Window();

            window.Opener.Open(rebarx.Content, "rebarx.schedule");

            Assert.Equal("rebarx.issues", window.Opener.Tab.Id);
            Assert.Equal(new[] { "rebarx.issues.go-to" }, Window.Own(window.D2));
            Assert.Equal(new[] { "rebarx.issues.refresh" }, window.Opener.Tab.OtherButtons.Select(button => button.Id));
        }

        [Fact]
        public void Drawing_shows_inactive_and_fills_D2_with_nothing()
        {
            var rebarx = new RebarX();
            var window = new Window();
            window.Opener.Open(rebarx.Content, "rebarx.schedule");

            window.Opener.ShowTab("rebarx.drawing");

            Assert.Equal("rebarx.drawing", window.Opener.Tab.Id);
            Assert.False(window.Opener.Tab.IsActive);
            Assert.Empty(Window.Own(window.D2));
        }

        [Fact]
        public void The_count_of_issues_is_on_the_row_and_in_E2()
        {
            var rebarx = new RebarX(issues: 3);
            var window = new Window();

            window.Opener.Open(rebarx.Content, "rebarx.schedule");

            Assert.Equal(3, rebarx.Content.Page("rebarx.schedule").Count);
            StatusItem item = Assert.Single(window.Opener.StatusItems);
            Assert.Equal("3 issues", item.Text);
            Assert.True(item.Opens);
            Assert.Equal("rebarx.issues", item.OpensTab);

            // The window opens the tab the item names when it is pressed.
            window.Opener.ShowTab(item.OpensTab);
            Assert.Equal("rebarx.issues", window.Opener.Tab.Id);
        }

        [Fact]
        public void A_new_count_is_read_back_on_the_row_and_in_E2()
        {
            var rebarx = new RebarX(issues: 3);
            var window = new Window();
            window.Opener.Open(rebarx.Content, "rebarx.schedule");

            rebarx.Schedule.Count = 0;
            rebarx.IssueCount.Text = RebarX.Issues(0);

            Assert.Equal(0, window.Opener.Page.Count);
            Assert.Equal("0 issues", Assert.Single(window.Opener.StatusItems).Text);
        }

        [Fact]
        public void Writing_the_bar_schedule_runs_in_D5()
        {
            var rebarx = new RebarX();
            var window = new Window();
            window.Opener.Open(rebarx.Content, "rebarx.schedule");

            Assert.True(window.MainPlace.Press());
            ActivityRun entry = window.D5.Hold(window.MainPlace.Label, window.MainPlace.Running);

            Assert.Equal("Write schedule", entry.Label);
            Assert.Equal(RunOutcome.Running, entry.Outcome);
            Assert.True(window.D5.IsRunning);

            rebarx.Writing.SetResult(true);

            Assert.True(window.D5.Refresh());
            Assert.Equal(RunOutcome.Done, entry.Outcome);
            Assert.False(window.D5.IsRunning);
        }

        [Fact]
        public void Closing_the_window_cancels_the_write()
        {
            var rebarx = new RebarX();
            var window = new Window();
            CancellationToken seen = default(CancellationToken);
            var write = new PageAction("rebarx.write-schedule", "Write schedule", null,
                new ButtonAction((token, progress) => { seen = token; return rebarx.Writing.Task; },
                    emphasis: ButtonEmphasis.Primary));
            var page = new WindowPage("rebarx.schedule", "Bar schedule", actions: new[] { write });
            var content = new WindowContent(new[]
            {
                new PageGroup("rebarx", "RebarX", PageGroupKind.Module,
                    new[] { new PageElement("rebarx.piles", "Piles", new[] { page }) }),
            });
            window.Opener.Open(content, "rebarx.schedule");
            Assert.True(window.MainPlace.Press());
            window.D5.Hold("Write schedule", window.MainPlace.Running);

            window.D5.CancelAll();

            Assert.True(seen.IsCancellationRequested);
        }

        [Fact]
        public void A_RebarX_page_with_a_second_main_action_is_refused()
        {
            // The general case: WindowPageTests.A_page_with_two_main_actions_is_refused.
            var write = new PageAction("rebarx.write-schedule", "Write schedule", null,
                new ButtonAction(() => { }, emphasis: ButtonEmphasis.Primary));
            var export = new PageAction("rebarx.export", "Export the schedule", null,
                new ButtonAction(() => { }, emphasis: ButtonEmphasis.Primary));

            Assert.Throws<ArgumentException>(
                () => new WindowPage("rebarx.schedule", "Bar schedule", actions: new[] { write, export }));
        }

        [Fact]
        public void A_RebarX_page_that_opens_with_a_tab_not_supplied_is_refused()
        {
            // The general case: WindowContentTests.A_page_that_opens_with_a_tab_not_supplied_is_refused.
            var page = new WindowPage("rebarx.schedule", "Bar schedule", opensWithTab: "rebarx.issues");
            var group = new PageGroup("rebarx", "RebarX", PageGroupKind.Module,
                new[] { new PageElement("rebarx.piles", "Piles", new[] { page }) });

            Assert.Equal("tabs", Assert.Throws<ArgumentException>(() => new WindowContent(new[] { group },
                new[] { new SideTab("rebarx.details", "Details") })).ParamName);
        }

        [Fact]
        public void The_empty_state_offers_Choose_element_with_Pile_first_then_Recognize()
        {
            var rebarx = new RebarX();

            PageChoice choice = rebarx.Schedule.EmptyChoice;
            Assert.Equal("Choose element", choice.Label);
            Assert.Equal("Pile", choice.Items.First().Label);
            Assert.Equal("Recognize this workbook", rebarx.Schedule.EmptyAction.Label);
            Assert.Same(rebarx.Recognize, rebarx.Schedule.EmptyAction);
        }

        [Fact]
        public void The_core_names_no_module()
        {
            // Guard G7, the base class library only, is CoreRuleGuardTests.The_core_references_the_base_class_library_only.
            // This one reads the names the core makes public: its types, their members and its enum values.
            string[] modules = { "RebarX", "StationX", "ScrapeX", "RateX" };
            Assembly core = typeof(WindowContent).Assembly;
            const BindingFlags Public = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static
                | BindingFlags.DeclaredOnly;

            var names = core.GetExportedTypes()
                .SelectMany(type => new[] { type.FullName }
                    .Concat(type.GetMembers(Public).Select(member => type.Name + "." + member.Name)))
                .ToArray();

            Assert.NotEmpty(names);
            Assert.All(names, name => Assert.DoesNotContain(modules,
                module => name.IndexOf(module, StringComparison.OrdinalIgnoreCase) >= 0));
        }
    }
}

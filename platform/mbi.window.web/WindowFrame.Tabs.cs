using System;
using System.Collections.Generic;
using System.Linq;
using mbi.window.core;

namespace mbi.window.web
{
    internal sealed partial class WindowFrame
    {
        // A tab belongs to a project, including when two open workbooks have identical tab ids.
        private readonly Dictionary<FrameProject, List<string>> pins = new Dictionary<FrameProject, List<string>>();
        private readonly Dictionary<(FrameProject Owner, string Id), DetachedTab> floating =
            new Dictionary<(FrameProject, string), DetachedTab>();
        private string titleTab;
        private bool paneBeforeTitle;
        internal bool TitleActive => titleTab != null;

        internal bool InSight(string id) => tab == id || floating.ContainsKey((current, id));

        private bool Pinned(string id) => current != null && pins.TryGetValue(current, out var list) && list.Contains(id);

        private bool Docked(string id) => Active(id) && !Pinned(id) && !floating.ContainsKey((current, id));

        private SideTab[] Titles() => current != null && pins.TryGetValue(current, out var list)
            ? list.Select(id => current.Pages.Content.Tab(id)).ToArray() : null;

        private bool Pin(PageMessage message)
        {
            if (!BringUpToDate() || current == null || message.Text("project") != ProjectKey) return false;
            string id = message.Text("tab");
            switch (message.Text("action"))
            {
                case "page" when id.Length == 0 && titleTab != null:
                    LeaveTitle();
                    Changed();
                    return true;
                case "show" when Active(id) && (Pinned(id) || (regions.SidePaneOpen && Docked(id))):
                    if (!pins.TryGetValue(current, out var items)) pins.Add(current, items = new List<string>());
                    if (!items.Contains(id)) items.Add(id);
                    return ShowTitle(id);
                case "return" when Pinned(id):
                    pins[current].Remove(id);
                    if (titleTab == id || titleTab == null) return ShowTab(id);
                    Changed();
                    return true;
                default:
                    return false;
            }
        }

        private bool ShowTitle(string id)
        {
            if (titleTab == null) paneBeforeTitle = regions.SidePaneOpen;
            titleTab = id;
            restorePane = false;
            regions.Change(share =>
            {
                if (share.SidebarOverPage) share.ToggleSidebar();
                share.OpenFullPane();
            });
            Changed();
            return true;
        }

        private void LeaveTitle()
        {
            if (titleTab == null) return;
            titleTab = null;
            regions.Change(share =>
            {
                if (share.Expanded) share.ToggleExpand();
                if (!paneBeforeTitle || share.Expanded) share.CloseSidePane();
            });
        }

        internal void Detach(PageMessage message, Func<FrameProject, string, DetachedTab> create, Action<DetachedTab> open)
        {
            if (!BringUpToDate() || current == null || message.Text("project") != ProjectKey) return;
            string id = message.Text("tab");
            if (!Active(id)) return;
            var owner = current;
            if (floating.TryGetValue((owner, id), out var existing))
            {
                existing.Activate();
                return;
            }
            if (!Pinned(id) && !regions.SidePaneOpen) return;
            var child = create(owner, id);
            floating.Add((owner, id), child);
            if (titleTab == id) LeaveTitle();
            if (pins.TryGetValue(owner, out var list)) list.Remove(id);
            child.Closed += () =>
            {
                if (!floating.Remove((owner, id)) || disposed || current != owner) return;
                if (titleTab == null && Active(id)) ShowTab(id);
                else Changed();
            };
            Changed();
            try { open(child); }
            catch
            {
                child.Dispose();
                throw;
            }
        }

        private void ForgetTabs(FrameProject project)
        {
            pins.Remove(project);
            foreach (var key in floating.Keys.Where(k => k.Owner == project).ToArray())
            {
                var child = floating[key];
                floating.Remove(key);
                child.Dispose();
            }
        }
    }
}

using System;
using mbi.window.core;

namespace mbi.window.web
{
    /// <summary>
    /// The regions of one window, used only on its thread. Send Message() on each ready and Changed.
    /// Pass DpiScale.ToLogical(ClientSize.Width, Dpi) at startup and on resize. Skip Resize while
    /// minimized because the zero client width would hide every part until the window returns.
    /// </summary>
    public sealed class WindowRegions
    {
        private readonly WidthShare _share;
        private readonly Action<Func<KeptParts, KeptParts>> _keep;
        // Leave room for either the tab strip and tools, or the page's actions, table and status.
        private const int Shortest = 160;
        private int _height;
        private int? _paneHeight;

        /// <summary>Starts with the kept widths and pane side, with the pane closed.</summary>
        public WindowRegions(int width, bool sidebarOn, KeptParts kept, Action<Func<KeptParts, KeptParts>> keep,
                             int height = WindowSizes.MinimumHeight)
        {
            if (kept == null) throw new ArgumentNullException(nameof(kept));
            _keep = keep ?? throw new ArgumentNullException(nameof(keep));

            // Below the threshold a toggle opens an overlay instead of turning the sidebar off.
            _share = WidthShare.WithDraggedEdges(WindowSizes.SidebarHiddenUpTo + 1, kept.SidebarWidth, kept.SidePaneWidth);
            if (!sidebarOn) _share.ToggleSidebar();
            _share.PlacePane(kept.Dock);
            _height = Math.Max(0, height);
            _paneHeight = kept.SidePaneHeight;
            _share.Resize(width);
        }

        internal bool SidebarOpen => _share.SidebarOpen;
        internal bool SidebarOverPage => _share.SidebarOverPage;
        internal bool SidePaneOpen => _share.SidePaneOpen;
        internal bool Expanded => _share.Expanded;
        internal int PageWidth => _share.PageWidth;
        internal int SidePaneWidth => _share.SidePaneWidth;
        internal bool PaneOnLeft => _share.PaneOnLeft;
        internal PaneDock Dock => _share.Dock;

        // A small screen can give us less than the usual smallest window. Then both rows share what is left.
        private int Available => Math.Max(0, _height - WindowSizes.TopRowHeight);
        private int HeightLimit => Math.Max(Available / 2, Available - Shortest);
        private int ClampHeight(int height) => Math.Min(HeightLimit, Math.Max(Shortest, height));
        internal int SidePaneHeight => !SidePaneOpen ? 0 : !_share.Stacked || Expanded ? Available
            : ClampHeight(_paneHeight ?? Available / 2);
        internal int PageHeight => Expanded ? 0 : _share.Stacked ? Available - SidePaneHeight : Available;

        /// <summary>Raised when the message for the page changes.</summary>
        public event Action Changed;

        /// <summary>Returns the widths, placement and movable edges for the page.</summary>
        public string Message()
        {
            var sidebar = new JsonText().Add("width", _share.SidebarWidth).Add("over", _share.SidebarOverPage);
            AddEdge(sidebar, _share.SidebarOpen && !_share.SidebarOverPage,
                WindowSizes.SidebarNarrowest, _share.SidebarDragLimit);

            var pane = new JsonText().Add("width", _share.SidePaneWidth)
                .Add("left", _share.PaneOnLeft).Add("expanded", _share.Expanded);
            bool movable = SidePaneOpen && !Expanded;
            if (_share.Stacked)
            {
                pane.Add("dock", Dock == PaneDock.Top ? "top" : "bottom").Add("height", SidePaneHeight);
                AddEdge(pane, movable, Shortest, HeightLimit);
            }
            else
                AddEdge(pane, movable, WindowSizes.DraggedSidePaneNarrowest, _share.SidePaneDragLimit);

            return WebMessages.Message(WebMessages.Widths).Add("sidebar", sidebar).Add("pane", pane).ToString();
        }

        private static void AddEdge(JsonText part, bool movable, int least, int most)
        {
            if (movable && most > least)
                part.Add("edge", new JsonText().Add("least", least).Add("most", most));
            else
                part.AddNull("edge");
        }

        /// <summary>Sets the inside width in logical pixels.</summary>
        public void Resize(int width) => Change(share => share.Resize(width));

        /// <summary>Sets both inside dimensions when the window is resized.</summary>
        public void Resize(int width, int height) => Change(share =>
        {
            share.Resize(width);
            _height = Math.Max(0, height);
        });

        /// <summary>Applies one window action and keeps any change of pane side.</summary>
        public void Change(Action<WidthShare> change)
        {
            if (change == null) throw new ArgumentNullException(nameof(change));
            string before = Message();
            PaneDock beforeDock = Dock;
            change(_share);
            PaneDock dock = Dock;
            if (dock != beforeDock)
                _keep(kept => new KeptParts(kept.SidebarWidth, kept.SidePaneWidth, dock, kept.SidePaneHeight));
            if (before != Message()) Changed?.Invoke();
        }

        // Kept even when nothing moves here: another window may have kept other parts since.
        internal void Reset()
        {
            string before = Message();
            _share.PlacePane(KeptParts.Install.Dock);
            _paneHeight = null;
            _share.RestoreSidebarWidth();
            _share.RestoreSidePaneWidth();
            _keep(kept => KeptParts.Install);
            if (before != Message()) Changed?.Invoke();
        }

        /// <summary>Moves or restores an edge and keeps both widths when the drag finishes.</summary>
        public void Drag(PageMessage message)
        {
            if (message == null) throw new ArgumentNullException(nameof(message));
            string edge = message.Text("edge");
            if (edge != "sidebar" && edge != "pane" && edge != "pane-height")
                throw new PageMessageException($"The page's message \"{message.Name}\" has no edge named \"{edge}\".");

            string state = message.Text("state");
            if (state != "moving" && state != "done" && state != "restored")
                throw new PageMessageException($"The page's message \"{message.Name}\" has no state named \"{state}\".");

            string before = Message();
            // A pointer release can arrive after a move to a different edge.
            if (edge == "pane-height")
            {
                if (!_share.Stacked || !SidePaneOpen || Expanded) return;
                if (state == "restored") _paneHeight = null;
                else if (HeightLimit > Shortest) _paneHeight = ClampHeight(message.Number("height"));
                if (state != "moving")
                {
                    int? height = _paneHeight;
                    _keep(kept => new KeptParts(kept.SidebarWidth, kept.SidePaneWidth, kept.Dock, height));
                }
                if (before != Message()) Changed?.Invoke();
                return;
            }
            if (edge == "pane" && _share.Stacked) return;
            if (state == "restored")
            {
                if (edge == "sidebar") _share.RestoreSidebarWidth();
                else _share.RestoreSidePaneWidth();
            }
            else
            {
                int width = message.Number("width");
                if (edge == "sidebar") _share.DragSidebar(width);
                else _share.DragSidePane(width);
            }

            if (state != "moving")
            {
                int? sidebar = _share.KeptSidebarWidth;
                int? pane = _share.KeptSidePaneWidth;
                _keep(kept => new KeptParts(sidebar, pane, kept.Dock, kept.SidePaneHeight));
            }
            if (before != Message()) Changed?.Invoke();
        }
    }
}

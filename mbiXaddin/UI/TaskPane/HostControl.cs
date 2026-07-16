/* ========================================================================================================
 * FILE: HostControl.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane
 * --------------------------------------------------------------------------------------------------------
 * Smart container for the VSTO Custom Task Pane.
 * Manages a cache of views (UserControls) and switches between them in O(1).
 *
 * DESIGN:
 *   - Each view is identified by a unique string key ("admin", "help", etc.).
 *   - Views are created lazily via factory delegates and cached for reuse.
 *   - Only one view is visible at a time — switching hides the old, shows the new.
 *   - No coupling between views — each is a standalone UserControl.
 *   - Thread-safe: all operations marshal to UI thread via InvokeRequired.
 * ======================================================================================================== */

using mbiXaddin.UI.TaskPane.Views;
using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace mbiXaddin.UI.TaskPane
{
    public partial class HostControl : UserControl
    {
        private readonly Dictionary<string, UserControl> _viewCache;
        private UserControl _activeView;
        private string _activeKey;

        public HostControl()
        {
            InitializeComponent();

            _viewCache = new Dictionary<string, UserControl>(StringComparer.OrdinalIgnoreCase);

            // Double buffering to prevent flickering during view switches
            SetStyle(
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw, true);
            UpdateStyles();
        }

        /// <summary>
        /// The key of the currently active view (null if none).
        /// </summary>
        public string ActiveViewKey => _activeKey;

        // ============================================================
        // NAVIGATE — switch to a view (create if needed)
        // ============================================================

        /// <summary>
        /// Switches to the specified view. Creates it via factory if not cached.
        /// Returns the active UserControl.
        /// </summary>
        public UserControl Navigate(string key, Func<UserControl> viewFactory)
        {
            // [Guard clause] Prevents the error when Excel is currently closing the window
            if (IsDisposed) return null;

            if (InvokeRequired)
                return (UserControl)Invoke(new Func<UserControl>(() => Navigate(key, viewFactory)));

            if (string.IsNullOrWhiteSpace(key))
                throw new ArgumentNullException(nameof(key));
            if (viewFactory == null)
                throw new ArgumentNullException(nameof(viewFactory));

            // Already showing this view — no-op
            if (_activeView != null && string.Equals(_activeKey, key, StringComparison.OrdinalIgnoreCase))
                return _activeView;

            SuspendLayout();
            try
            {
                // 1. Hide current view
                if (_activeView != null)
                    _activeView.Visible = false;

                // 2. Get or create the target view
                if (!_viewCache.TryGetValue(key, out var targetView))
                {
                    targetView = viewFactory();
                    targetView.Dock = DockStyle.Fill;
                    targetView.Visible = false;

                    _viewCache[key] = targetView;
                    Controls.Add(targetView);
                }

                // 3. Show target view
                targetView.Visible = true;
                targetView.BringToFront();

                _activeView = targetView;
                _activeKey = key;

                // 4. Notify if IActivatable  ← add this
                if (targetView is IActivatable activatable)
                    activatable.OnActivated();
            }
            finally
            {
                ResumeLayout(true);
            }

            return _activeView;
        }

        // ============================================================
        // REMOVE — destroy a specific cached view
        // ============================================================

        /// <summary>
        /// Removes and disposes a cached view. Useful for freeing memory
        /// after heavy views (reports, data grids) are no longer needed.
        /// </summary>
        public void RemoveView(string key)
        {
            // [Guard clause]
            if (IsDisposed) return;

            if (InvokeRequired) { Invoke(new Action(() => RemoveView(key))); return; }

            if (!_viewCache.TryGetValue(key, out var view)) return;

            if (_activeView == view)
            {
                _activeView = null;
                _activeKey = null;
            }

            Controls.Remove(view);
            view.Dispose();
            _viewCache.Remove(key);
        }

        // ============================================================
        // CLEAR — destroy all cached views
        // ============================================================

        public void ClearAll()
        {
            if (InvokeRequired) { Invoke(new Action(ClearAll)); return; }

            SuspendLayout();
            try
            {
                _activeView = null;
                _activeKey = null;

                foreach (var view in _viewCache.Values)
                {
                    if (view != null && !view.IsDisposed)
                        view.Dispose();
                }

                _viewCache.Clear();
                Controls.Clear();
            }
            finally
            {
                ResumeLayout(false);
            }
        }

        // ============================================================
        // DISPOSE
        // ============================================================

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_viewCache != null)
                {
                    foreach (var view in _viewCache.Values)
                    {
                        if (view != null && !view.IsDisposed)
                            view.Dispose();
                    }
                    _viewCache.Clear();
                }

                components?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
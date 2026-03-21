/* ========================================================================================================
 * FILE: TaskPaneManager.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane
 * --------------------------------------------------------------------------------------------------------
 * Lazy TaskPane manager — creates the VSTO CustomTaskPane only on first use.
 * Owns the HostControl lifetime and delegates view switching to it.
 *
 * USAGE (from any Ribbon button):
 *   _taskPaneManager.Show("admin", () => new AdminPanelView());
 *   _taskPaneManager.Show("help",  () => new HelpView());
 *   _taskPaneManager.Toggle();
 *
 * DESIGN:
 *   - One VSTO CustomTaskPane for the entire add-in lifetime.
 *   - HostControl switches between Views (admin, help, etc.) via cache.
 *   - Each View is a standalone UserControl — no coupling between views.
 *   - Lazy initialization: no COM calls at startup.
 * ======================================================================================================== */

using mbiXaddin.Infrastructure.Logging;
using Microsoft.Office.Tools;
using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace mbiXaddin.UI.TaskPane
{
    // ============================================================
    // INTERFACE
    // ============================================================

    public interface ITaskPaneManager : IDisposable
    {
        /// <summary>True if the TaskPane is currently visible in Excel.</summary>
        bool IsVisible { get; }

        /// <summary>
        /// Shows the TaskPane and navigates to the specified view.
        /// Creates the VSTO pane on first call (lazy).
        /// </summary>
        /// <param name="viewKey">Unique key for the view (e.g. "admin", "help").</param>
        /// <param name="viewFactory">Factory that creates the UserControl if not cached.</param>
        /// <param name="width">Optional pane width override.</param>
        void Show(string viewKey, Func<UserControl> viewFactory, int? width = null);

        /// <summary>
        /// Toggles TaskPane visibility. If a viewKey is provided and the pane
        /// is currently showing a different view, it switches instead of hiding.
        /// </summary>
        void Toggle(string viewKey = null, Func<UserControl> viewFactory = null);

        /// <summary>Hides the TaskPane without destroying it.</summary>
        void Hide();

        /// <summary>
        /// Provides the CustomTaskPaneCollection from ThisAddIn.
        /// Must be called once during startup (before any Show/Toggle).
        /// </summary>
        void Attach(CustomTaskPaneCollection paneCollection);
    }

    // ============================================================
    // IMPLEMENTATION
    // ============================================================

    public sealed class TaskPaneManager : ITaskPaneManager
    {
        private const string SourceName = "TaskPaneManager";
        private const string PaneTitle = "MBI";
        private const int DefaultWidth = 420;

        private readonly ILoggerService _logger;

        // VSTO objects — created lazily on first Show()
        private CustomTaskPaneCollection _paneCollection;
        private CustomTaskPane _pane;
        private HostControl _host;

        // Track which view is active (to avoid unnecessary switches)
        private string _activeViewKey;

        public TaskPaneManager(ILoggerService logger)
        {
            _logger = logger;
        }

        public bool IsVisible
        {
            get
            {
                try { return _pane?.Visible ?? false; }
                catch (COMException) { return false; }
            }
        }

        // ============================================================
        // ATTACH (called once from ThisAddIn_Startup)
        // ============================================================

        public void Attach(CustomTaskPaneCollection paneCollection)
        {
            _paneCollection = paneCollection ?? throw new ArgumentNullException(nameof(paneCollection));
            _logger?.LogDebug("TaskPaneManager attached to CustomTaskPaneCollection.", SourceName);
        }

        // ============================================================
        // SHOW
        // ============================================================

        public void Show(string viewKey, Func<UserControl> viewFactory, int? width = null)
        {
            if (string.IsNullOrWhiteSpace(viewKey))
                throw new ArgumentNullException(nameof(viewKey));
            if (viewFactory == null)
                throw new ArgumentNullException(nameof(viewFactory));

            try
            {
                EnsurePaneCreated();

                // Navigate to the requested view
                _host.Navigate(viewKey, viewFactory);
                _activeViewKey = viewKey;

                // Set width if specified
                if (width.HasValue && width.Value > 0)
                    _pane.Width = width.Value;

                // Show if hidden
                if (!_pane.Visible)
                    _pane.Visible = true;

                _logger?.LogDebug($"TaskPane shown → view '{viewKey}'.", SourceName);
            }
            catch (COMException ex)
            {
                _logger?.LogWarning($"TaskPane Show failed (Excel busy): {ex.Message}", SourceName);
            }
            catch (Exception ex)
            {
                _logger?.LogError("TaskPane Show failed.", ex, SourceName);
            }
        }

        // ============================================================
        // TOGGLE
        // ============================================================

        public void Toggle(string viewKey = null, Func<UserControl> viewFactory = null)
        {
            try
            {
                // If pane doesn't exist yet and we have a view to show → create and show
                if (_pane == null && viewKey != null && viewFactory != null)
                {
                    Show(viewKey, viewFactory);
                    return;
                }

                if (_pane == null) return;

                // If visible and showing same view → hide
                if (_pane.Visible && (viewKey == null || viewKey == _activeViewKey))
                {
                    _pane.Visible = false;
                    _logger?.LogDebug("TaskPane hidden.", SourceName);
                    return;
                }

                // If visible but different view requested → switch view
                if (_pane.Visible && viewKey != null && viewFactory != null)
                {
                    _host.Navigate(viewKey, viewFactory);
                    _activeViewKey = viewKey;
                    _logger?.LogDebug($"TaskPane switched → view '{viewKey}'.", SourceName);
                    return;
                }

                // If hidden → show
                if (viewKey != null && viewFactory != null)
                {
                    Show(viewKey, viewFactory);
                }
                else
                {
                    _pane.Visible = true;
                    _logger?.LogDebug("TaskPane shown (last view).", SourceName);
                }
            }
            catch (COMException ex)
            {
                _logger?.LogWarning($"TaskPane Toggle failed (Excel busy): {ex.Message}", SourceName);
            }
        }

        // ============================================================
        // HIDE
        // ============================================================

        public void Hide()
        {
            try
            {
                if (_pane != null && _pane.Visible)
                {
                    _pane.Visible = false;
                    _logger?.LogDebug("TaskPane hidden.", SourceName);
                }
            }
            catch (COMException ex)
            {
                _logger?.LogWarning($"TaskPane Hide failed (Excel busy): {ex.Message}", SourceName);
            }
        }

        // ============================================================
        // LAZY INITIALIZATION
        // ============================================================

        private void EnsurePaneCreated()
        {
            if (_pane != null) return;

            if (_paneCollection == null)
                throw new InvalidOperationException(
                    "TaskPaneManager.Attach() must be called before Show(). " +
                    "Ensure ThisAddIn_Startup calls Attach(this.CustomTaskPanes).");

            // Create the host control (empty container)
            _host = new HostControl();

            // Register with VSTO — this is the only COM call
            _pane = _paneCollection.Add(_host, PaneTitle);
            _pane.Width = DefaultWidth;
            _pane.DockPosition = Microsoft.Office.Core.MsoCTPDockPosition.msoCTPDockPositionRight;
            _pane.Visible = false;

            _logger?.LogInfo("TaskPane created (lazy initialization).", SourceName);
        }

        // ============================================================
        // DISPOSE
        // ============================================================

        public void Dispose()
        {
            try
            {
                _host?.Dispose();
            }
            catch { }

            _pane = null;
            _host = null;
            _paneCollection = null;
            _activeViewKey = null;
        }
    }
}
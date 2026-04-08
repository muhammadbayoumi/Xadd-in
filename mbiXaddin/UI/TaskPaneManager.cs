/* ========================================================================================================
 * FILE: TaskPaneManager.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane
 * --------------------------------------------------------------------------------------------------------
 * Per-window TaskPane manager — creates a VSTO CustomTaskPane for each Excel window (SDI support).
 * Owns the HostControl lifetime and delegates view switching to it.
 *
 * USAGE (from any Ribbon button):
 *   _taskPaneManager.Show("admin", () => new AdminPanelView());
 *   _taskPaneManager.Show("help",  () => new HelpView());
 *   _taskPaneManager.Toggle();
 *
 * DESIGN:
 *   - One VSTO CustomTaskPane per Excel window (SDI-aware).
 *   - HostControl switches between Views (admin, help, etc.) via cache.
 *   - Each View is a standalone UserControl — no coupling between views.
 *   - Lazy initialization: pane is created on first Show() per window.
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
        /// <summary>True if the TaskPane is currently visible in the active Excel window.</summary>
        bool IsVisible { get; }

        /// <summary>
        /// Shows the TaskPane in the active Excel window and navigates to the specified view.
        /// Creates the VSTO pane on first call per window (lazy).
        /// </summary>
        /// <param name="viewKey">Unique key for the view (e.g. "admin", "help").</param>
        /// <param name="viewFactory">Factory that creates the UserControl if not cached.</param>
        /// <param name="width">Optional pane width override.</param>
        void Show(string viewKey, Func<UserControl> viewFactory, int? width = null);

        /// <summary>
        /// Toggles TaskPane visibility in the active window.
        /// If a viewKey is provided and the pane is currently showing a different view,
        /// it switches instead of hiding.
        /// </summary>
        void Toggle(string viewKey = null, Func<UserControl> viewFactory = null);

        /// <summary>Hides the TaskPane in the active window without destroying it.</summary>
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

        // VSTO pane collection — each window gets its own pane
        private CustomTaskPaneCollection _paneCollection;

        public TaskPaneManager(ILoggerService logger)
        {
            _logger = logger;
        }

        public bool IsVisible
        {
            get
            {
                try
                {
                    var pane = GetActiveTaskPane();
                    return pane?.Visible ?? false;
                }
                catch (COMException) { return false; }
                catch (ObjectDisposedException) { return false; }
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
                var pane = GetOrCreateTaskPaneForActiveWindow();
                var host = (HostControl)pane.Control;

                // Navigate to the requested view
                host.Navigate(viewKey, viewFactory);
                host.Tag = viewKey;

                // Set width if specified
                if (width.HasValue && width.Value > 0)
                    pane.Width = width.Value;

                // Show if hidden
                if (!pane.Visible)
                    pane.Visible = true;

                _logger?.LogDebug($"TaskPane shown → view '{viewKey}' in active window.", SourceName);
            }
            catch (ObjectDisposedException ex)
            {
                _logger?.LogWarning($"TaskPane Show: disposed pane detected, recreating. {ex.Message}", SourceName);
                RemoveDeadPanes();
                // Retry once after cleanup
                try
                {
                    var pane = GetOrCreateTaskPaneForActiveWindow();
                    var host = (HostControl)pane.Control;
                    host.Navigate(viewKey, viewFactory);
                    host.Tag = viewKey;
                    if (width.HasValue && width.Value > 0)
                        pane.Width = width.Value;
                    if (!pane.Visible)
                        pane.Visible = true;
                }
                catch (Exception retryEx)
                {
                    _logger?.LogError("TaskPane Show retry failed.", retryEx, SourceName);
                }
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
                var pane = GetActiveTaskPane();

                // If pane doesn't exist for this window → create and show
                if (pane == null)
                {
                    if (viewKey != null && viewFactory != null)
                        Show(viewKey, viewFactory);
                    return;
                }

                var host = (HostControl)pane.Control;
                var activeViewKey = host.Tag as string;

                // If visible and showing same view → hide
                if (pane.Visible && (viewKey == null || viewKey == activeViewKey))
                {
                    pane.Visible = false;
                    _logger?.LogDebug("TaskPane hidden in active window.", SourceName);
                    return;
                }

                // If visible but different view requested → switch view
                if (pane.Visible && viewKey != null && viewFactory != null)
                {
                    host.Navigate(viewKey, viewFactory);
                    host.Tag = viewKey;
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
                    pane.Visible = true;
                    _logger?.LogDebug("TaskPane shown (last view) in active window.", SourceName);
                }
            }
            catch (ObjectDisposedException ex)
            {
                _logger?.LogWarning($"TaskPane Toggle: disposed pane, cleaning up. {ex.Message}", SourceName);
                RemoveDeadPanes();
                // Retry: create fresh pane
                if (viewKey != null && viewFactory != null)
                    Show(viewKey, viewFactory);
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
                var pane = GetActiveTaskPane();
                if (pane != null && pane.Visible)
                {
                    pane.Visible = false;
                    _logger?.LogDebug("TaskPane hidden in active window.", SourceName);
                }
            }
            catch (ObjectDisposedException)
            {
                RemoveDeadPanes();
            }
            catch (COMException ex)
            {
                _logger?.LogWarning($"TaskPane Hide failed (Excel busy): {ex.Message}", SourceName);
            }
        }

        // ============================================================
        // PER-WINDOW PANE MANAGEMENT (SDI)
        // ============================================================

        /// <summary>
        /// Finds the CustomTaskPane bound to the currently active Excel window.
        /// Returns null if no pane exists for that window yet.
        /// Automatically removes disposed/dead panes from the collection.
        /// </summary>
        private CustomTaskPane GetActiveTaskPane()
        {
            if (_paneCollection == null) return null;

            try
            {
                var activeWindow = Globals.ThisAddIn.Application.ActiveWindow;
                if (activeWindow == null) return null;

                for (int i = _paneCollection.Count - 1; i >= 0; i--)
                {
                    try
                    {
                        var pane = _paneCollection[i];
                        if (pane.Window == activeWindow)
                            return pane;
                    }
                    catch (ObjectDisposedException)
                    {
                        // Pane's control/window was disposed — remove the dead pane
                        SafeRemovePaneAt(i);
                        _logger?.LogDebug("Removed disposed TaskPane from collection.", SourceName);
                    }
                }
            }
            catch (COMException ex)
            {
                _logger?.LogWarning($"GetActiveTaskPane failed: {ex.Message}", SourceName);
            }

            return null;
        }

        /// <summary>
        /// Returns the existing pane for the active window, or creates a new one
        /// with its own HostControl bound to that specific window.
        /// </summary>
        private CustomTaskPane GetOrCreateTaskPaneForActiveWindow()
        {
            if (_paneCollection == null)
                throw new InvalidOperationException(
                    "TaskPaneManager.Attach() must be called before Show(). " +
                    "Ensure ThisAddIn_Startup calls Attach(this.CustomTaskPanes).");

            var existingPane = GetActiveTaskPane();
            if (existingPane != null) return existingPane;

            // Create a new HostControl + pane bound to the active window
            var host = new HostControl();
            var activeWindow = Globals.ThisAddIn.Application.ActiveWindow;

            // Passing the window object binds this pane to that specific window
            var newPane = _paneCollection.Add(host, PaneTitle, activeWindow);
            newPane.Width = DefaultWidth;
            newPane.DockPosition = Microsoft.Office.Core.MsoCTPDockPosition.msoCTPDockPositionRight;
            newPane.Visible = false;

            _logger?.LogInfo("TaskPane created for a new Excel window.", SourceName);
            return newPane;
        }

        // ============================================================
        // CLEANUP HELPERS
        // ============================================================

        /// <summary>
        /// Scans the entire pane collection and removes any disposed/dead panes.
        /// </summary>
        private void RemoveDeadPanes()
        {
            if (_paneCollection == null) return;

            for (int i = _paneCollection.Count - 1; i >= 0; i--)
            {
                try
                {
                    // Try to access the pane — if disposed, catch and remove
                    var pane = _paneCollection[i];
                    var _ = pane.Window; // Force access to detect disposed state
                }
                catch (ObjectDisposedException)
                {
                    SafeRemovePaneAt(i);
                }
                catch (COMException)
                {
                    SafeRemovePaneAt(i);
                }
            }
        }

        /// <summary>
        /// Safely removes a pane at the given index, disposing its control.
        /// </summary>
        private void SafeRemovePaneAt(int index)
        {
            try
            {
                var pane = _paneCollection[index];
                try { pane.Control?.Dispose(); } catch { }
                _paneCollection.Remove(pane);
            }
            catch { /* best-effort */ }
        }

        // ============================================================
        // DISPOSE
        // ============================================================

        public void Dispose()
        {
            try
            {
                if (_paneCollection != null)
                {
                    for (int i = _paneCollection.Count; i > 0; i--)
                    {
                        try
                        {
                            var pane = _paneCollection[i - 1];
                            try { pane.Control?.Dispose(); } catch { }
                            _paneCollection.Remove(pane);
                        }
                        catch { }
                    }
                }
            }
            catch (ObjectDisposedException) { /* Collection already disposed by Excel */ }
            catch { }

            _paneCollection = null;
        }
    }
}
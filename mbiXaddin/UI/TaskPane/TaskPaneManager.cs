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
 *   - Tracks panes internally by HWND — avoids unreliable COM object comparison.
 * ======================================================================================================== */

using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Interop;
using mbiXaddin.Core.Logging;
using Microsoft.Office.Tools;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace mbiXaddin.UI.TaskPane
{
    // ============================================================
    // INTERFACE
    // ============================================================

    public interface ITaskPaneManager : IDisposable
    {
        bool IsVisible { get; }

        /// <summary>
        /// Shows <paramref name="viewKey"/>, optionally under its own pane <paramref name="title"/>.
        /// Passing a title that differs from the current one silently recreates the pane — see
        /// <c>TaskPaneManager.RecreateWithTitle</c> for why that is the only way.
        /// </summary>
        void Show(string viewKey, Func<UserControl> viewFactory, int? width = null, string title = null);

        void Toggle(string viewKey = null, Func<UserControl> viewFactory = null, string title = null);
        void Hide();
        void Attach(CustomTaskPaneCollection paneCollection);
    }

    // ============================================================
    // IMPLEMENTATION
    // ============================================================

    public sealed class TaskPaneManager : ITaskPaneManager
    {
        private const string SourceName = "TaskPaneManager";
        private const string PaneTitle = Identity.Product;
        private const int DefaultWidth = 420;

        private readonly ILoggerService _logger;

        private CustomTaskPaneCollection _paneCollection;

        // ── Track panes by window HWND (avoids COM object comparison) ──
        private readonly Dictionary<int, CustomTaskPane> _panesByHwnd
            = new Dictionary<int, CustomTaskPane>();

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
                catch { return false; }
            }
        }

        // ============================================================
        // ATTACH
        // ============================================================

        public void Attach(CustomTaskPaneCollection paneCollection)
        {
            _paneCollection = paneCollection ?? throw new ArgumentNullException(nameof(paneCollection));
            _logger?.LogDebug("TaskPaneManager attached to CustomTaskPaneCollection.", SourceName);
        }

        // ============================================================
        // SHOW
        // ============================================================

        public void Show(string viewKey, Func<UserControl> viewFactory, int? width = null, string title = null)
        {
            if (string.IsNullOrWhiteSpace(viewKey))
                throw new ArgumentNullException(nameof(viewKey));
            if (viewFactory == null)
                throw new ArgumentNullException(nameof(viewFactory));

            try
            {
                var pane = GetOrCreateTaskPaneForActiveWindow(title);
                if (pane == null) return;

                pane = RecreateWithTitle(pane, ComposeTitle(title));
                if (pane == null) return;

                var host = (HostControl)pane.Control;
                host.Navigate(viewKey, viewFactory);
                host.Tag = viewKey;

                if (width.HasValue && width.Value > 0)
                    pane.Width = width.Value;

                if (!pane.Visible)
                    pane.Visible = true;

                _logger?.LogDebug($"TaskPane shown → view '{viewKey}'.", SourceName);
            }
            catch (COMException ex)
            {
                _logger?.LogWarning($"TaskPane Show failed (COM): {ex.Message}", SourceName);
            }
            catch (ObjectDisposedException ex)
            {
                _logger?.LogWarning($"TaskPane Show: disposed pane. {ex.Message}", SourceName);
                HandleDisposedPane();
            }
            catch (Exception ex)
            {
                _logger?.LogError("TaskPane Show failed.", ex, SourceName);
            }
        }

        // ============================================================
        // TOGGLE
        // ============================================================

        public void Toggle(string viewKey = null, Func<UserControl> viewFactory = null, string title = null)
        {
            try
            {
                var pane = GetActiveTaskPane();

                if (pane == null)
                {
                    if (viewKey != null && viewFactory != null)
                        Show(viewKey, viewFactory, null, title);
                    return;
                }

                var host = (HostControl)pane.Control;
                var activeViewKey = host.Tag as string;

                if (pane.Visible && (viewKey == null || viewKey == activeViewKey))
                {
                    pane.Visible = false;
                    _logger?.LogDebug("TaskPane hidden.", SourceName);
                    return;
                }

                // Switching views goes through Show so the title follows the view. Navigating in place
                // would keep whatever title the pane was created with.
                if (pane.Visible && viewKey != null && viewFactory != null)
                {
                    Show(viewKey, viewFactory, null, title);
                    return;
                }

                if (viewKey != null && viewFactory != null)
                    Show(viewKey, viewFactory, null, title);
                else
                {
                    pane.Visible = true;
                    _logger?.LogDebug("TaskPane shown (last view).", SourceName);
                }
            }
            catch (ObjectDisposedException)
            {
                HandleDisposedPane();
                if (viewKey != null && viewFactory != null)
                    Show(viewKey, viewFactory, null, title);
            }
            catch (COMException ex)
            {
                _logger?.LogWarning($"TaskPane Toggle failed (COM): {ex.Message}", SourceName);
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
                    _logger?.LogDebug("TaskPane hidden.", SourceName);
                }
            }
            catch (ObjectDisposedException) { HandleDisposedPane(); }
            catch (COMException ex)
            {
                _logger?.LogWarning($"TaskPane Hide failed (COM): {ex.Message}", SourceName);
            }
        }

        // ============================================================
        // PER-WINDOW PANE MANAGEMENT — HWND-based tracking
        // ============================================================

        private int GetActiveWindowHwnd()
        {
            object win = null;
            try
            {
                win = Globals.ThisAddIn.Application.ActiveWindow;
                return ((dynamic)win)?.Hwnd ?? 0;
            }
            catch { return 0; }
            finally
            {
                // Release the RCW — every ActiveWindow access creates a new wrapper.
                ComInterop.Release(win);
            }
        }

        private CustomTaskPane GetActiveTaskPane()
        {
            if (_paneCollection == null) return null;

            var hwnd = GetActiveWindowHwnd();
            if (hwnd == 0) return null;

            if (!_panesByHwnd.TryGetValue(hwnd, out var pane))
                return null;

            try
            {
                // 1. Ensure the COM object is still alive
                var _ = pane.Visible;

                // 2. [Most important fix] Ensure the WinForms Control was not destroyed when the window was closed
                if (pane.Control == null || pane.Control.IsDisposed)
                {
                    _panesByHwnd.Remove(hwnd);
                    _logger?.LogDebug($"Removed pane with disposed control for HWND {hwnd}.", SourceName);

                    // Attempt to clean up the dead object from the VSTO collection
                    try { _paneCollection.Remove(pane); }
                    catch (Exception ex)
                    {
                        // [CLEANUP] VSTO pane collection may reject removal of already-disposed panes — non-fatal.
                        _logger?.LogDebug($"Failed to remove disposed pane for HWND {hwnd}: {ex.Message}", SourceName);
                    }

                    return null; // Returning Null forces the program to create a fresh clean window
                }

                return pane;
            }
            catch (ObjectDisposedException)
            {
                _panesByHwnd.Remove(hwnd);
                _logger?.LogDebug($"Removed dead pane for HWND {hwnd}.", SourceName);
                return null;
            }
            catch (COMException)
            {
                _panesByHwnd.Remove(hwnd);
                return null;
            }
        }

        // ============================================================
        // PER-VIEW TITLE
        // ============================================================

        /// <summary>The pane caption for a view, falling back to the product name.</summary>
        private static string ComposeTitle(string title)
            => string.IsNullOrWhiteSpace(title) ? PaneTitle : title;

        /// <summary>
        /// Gives the pane a different caption, by replacing it.
        /// <para>
        /// <c>CustomTaskPane.Title</c> is read-only — verified against the shipping assembly, not
        /// assumed — so the caption is fixed at <c>Add()</c> time and the only way to change it is to
        /// remove the pane and add another. Every ordering rule below is load-bearing:
        /// </para>
        /// <list type="bullet">
        /// <item>The HostControl is captured BEFORE Remove(). <c>CustomTaskPaneImpl.get_Control</c>
        /// throws ObjectDisposedException once the pane is removed, so afterwards you can no longer
        /// reach your own control through it.</item>
        /// <item>Width, dock position and visibility are snapshotted first for the same reason — every
        /// accessor on a removed pane throws.</item>
        /// <item>The SAME HostControl is re-hosted rather than rebuilt. VSTO's Remove() disposes the
        /// COM pane but never touches the control, so its view cache survives; building a fresh host
        /// would throw away every view the user has already opened.</item>
        /// <item>Visible is restored LAST, so Office lays the pane out once instead of flickering.</item>
        /// </list>
        /// Returns the existing pane unchanged when the caption already matches, and null only if the
        /// replacement could not be created.
        /// </summary>
        private CustomTaskPane RecreateWithTitle(CustomTaskPane pane, string title)
        {
            if (pane == null) return null;

            try
            {
                if (string.Equals(pane.Title, title, StringComparison.Ordinal))
                    return pane;
            }
            catch (Exception ex)
            {
                _logger?.LogDebug($"Could not read pane title: {ex.Message}", SourceName);
                return pane;
            }

            var hwnd = GetActiveWindowHwnd();
            if (hwnd == 0) return pane;

            // ── snapshot everything BEFORE the pane dies ──
            HostControl host;
            int width;
            Microsoft.Office.Core.MsoCTPDockPosition dock;
            bool wasVisible;
            try
            {
                host = pane.Control as HostControl;
                width = pane.Width;
                dock = pane.DockPosition;
                wasVisible = pane.Visible;
            }
            catch (Exception ex)
            {
                _logger?.LogWarning($"Pane state unreadable, keeping current title: {ex.Message}", SourceName);
                return pane;
            }

            object activeWindow = null;
            try
            {
                _panesByHwnd.Remove(hwnd);
                try { _paneCollection.Remove(pane); }
                catch (Exception ex) { _logger?.LogDebug($"Old pane removal: {ex.Message}", SourceName); }

                // The control outlives the pane, but a disposed one cannot be re-hosted.
                if (host == null || host.IsDisposed) host = new HostControl();

                activeWindow = Globals.ThisAddIn.Application.ActiveWindow;
                if (activeWindow == null)
                {
                    _logger?.LogWarning("Cannot retitle pane: ActiveWindow is not ready.", SourceName);
                    return null;
                }

                var fresh = _paneCollection.Add(host, title, activeWindow);
                fresh.Visible = false;
                fresh.Width = width;
                fresh.DockPosition = dock;
                fresh.Visible = wasVisible;

                _panesByHwnd[hwnd] = fresh;
                _logger?.LogDebug($"TaskPane retitled → '{title}'.", SourceName);
                return fresh;
            }
            catch (Exception ex)
            {
                _logger?.LogError("Failed to retitle TaskPane.", ex, SourceName);
                return null;
            }
            finally
            {
                ComInterop.Release(activeWindow);
            }
        }

        private CustomTaskPane GetOrCreateTaskPaneForActiveWindow(string title = null)
        {
            if (_paneCollection == null)
                throw new InvalidOperationException(
                    "TaskPaneManager.Attach() must be called before Show().");

            var existing = GetActiveTaskPane();
            if (existing != null) return existing;

            var hwnd = GetActiveWindowHwnd();
            if (hwnd == 0) return null;

            object activeWindow = null;
            try
            {
                activeWindow = Globals.ThisAddIn.Application.ActiveWindow;
                // ── Guard condition ──
                if (activeWindow == null)
                {
                    _logger?.LogWarning("Cannot create TaskPane: ActiveWindow is not ready yet.", SourceName);
                    return null;
                }

                var host = new HostControl();
                var newPane = _paneCollection.Add(host, ComposeTitle(title), activeWindow);
                newPane.Width = DefaultWidth;
                newPane.DockPosition = Microsoft.Office.Core.MsoCTPDockPosition.msoCTPDockPositionRight;
                newPane.Visible = false;

                _panesByHwnd[hwnd] = newPane;

                _logger?.LogInfo($"TaskPane created for HWND {hwnd}.", SourceName);
                return newPane;
            }
            finally
            {
                // Release the RCW after use — prevents COM wrapper accumulation.
                ComInterop.Release(activeWindow);
            }
        }

        // ============================================================
        // CLEANUP
        // ============================================================

        private void HandleDisposedPane()
        {
            var deadKeys = new List<int>();

            foreach (var kvp in _panesByHwnd)
            {
                try { var _ = kvp.Value.Visible; }
                catch { deadKeys.Add(kvp.Key); }
            }

            foreach (var key in deadKeys)
            {
                var pane = _panesByHwnd[key];
                _panesByHwnd.Remove(key);
                try { pane.Control?.Dispose(); }
                catch (Exception ex) { /* [CLEANUP] Control dispose errors are routine during abrupt shutdown. */ _logger?.LogDebug($"Dispose control failed for HWND {key}: {ex.Message}", SourceName); }
                try { _paneCollection?.Remove(pane); }
                catch (Exception ex) { /* [CLEANUP] Pane collection removal may race with VSTO teardown. */ _logger?.LogDebug($"Remove pane failed for HWND {key}: {ex.Message}", SourceName); }
                _logger?.LogDebug($"Cleaned up dead pane HWND {key}.", SourceName);
            }
        }

        // ============================================================
        // DISPOSE
        // ============================================================

        public void Dispose()
        {
            try
            {
                foreach (var kvp in _panesByHwnd)
                {
                    try
                    {
                        kvp.Value.Control?.Dispose();
                        _paneCollection?.Remove(kvp.Value);
                    }
                    catch (Exception ex)
                    {
                        // [CLEANUP] Individual pane disposal failure during shutdown — continue with others.
                        _logger?.LogDebug($"Dispose pane HWND {kvp.Key} failed: {ex.Message}", SourceName);
                    }
                }
            }
            catch { /* [CLEANUP] Dispose must never throw. */ }

            _panesByHwnd.Clear();
            _paneCollection = null;
        }
    }
}
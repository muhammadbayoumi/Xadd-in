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

using mbiXaddin.Infrastructure.Logging;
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
        void Show(string viewKey, Func<UserControl> viewFactory, int? width = null);
        void Toggle(string viewKey = null, Func<UserControl> viewFactory = null);
        void Hide();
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

        public void Show(string viewKey, Func<UserControl> viewFactory, int? width = null)
        {
            if (string.IsNullOrWhiteSpace(viewKey))
                throw new ArgumentNullException(nameof(viewKey));
            if (viewFactory == null)
                throw new ArgumentNullException(nameof(viewFactory));

            try
            {
                var pane = GetOrCreateTaskPaneForActiveWindow();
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

        public void Toggle(string viewKey = null, Func<UserControl> viewFactory = null)
        {
            try
            {
                var pane = GetActiveTaskPane();

                if (pane == null)
                {
                    if (viewKey != null && viewFactory != null)
                        Show(viewKey, viewFactory);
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

                if (pane.Visible && viewKey != null && viewFactory != null)
                {
                    host.Navigate(viewKey, viewFactory);
                    host.Tag = viewKey;
                    _logger?.LogDebug($"TaskPane switched → view '{viewKey}'.", SourceName);
                    return;
                }

                if (viewKey != null && viewFactory != null)
                    Show(viewKey, viewFactory);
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
                    Show(viewKey, viewFactory);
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
                // تحرير RCW — كل استدعاء لـ ActiveWindow ينشئ wrapper جديد
                if (win != null && Marshal.IsComObject(win))
                    Marshal.ReleaseComObject(win);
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
                // 1. التأكد من أن كائن الـ COM ما زال يعمل
                var _ = pane.Visible;

                // 2. [التعديل الأهم] التأكد من أن الـ WinForms Control لم يتم تدميره عند إغلاق النافذة
                if (pane.Control == null || pane.Control.IsDisposed)
                {
                    _panesByHwnd.Remove(hwnd);
                    _logger?.LogDebug($"Removed pane with disposed control for HWND {hwnd}.", SourceName);

                    // محاولة تنظيف الكائن الميت من مجموعة VSTO
                    try { _paneCollection.Remove(pane); }
                    catch (Exception ex)
                    {
                        // [CLEANUP] VSTO pane collection may reject removal of already-disposed panes — non-fatal.
                        _logger?.LogDebug($"Failed to remove disposed pane for HWND {hwnd}: {ex.Message}", SourceName);
                    }

                    return null; // إرجاع Null يجبر البرنامج على إنشاء نافذة جديدة نظيفة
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

        private CustomTaskPane GetOrCreateTaskPaneForActiveWindow()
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
                // ── شرط الحماية ──
                if (activeWindow == null)
                {
                    _logger?.LogWarning("Cannot create TaskPane: ActiveWindow is not ready yet.", SourceName);
                    return null;
                }

                var host = new HostControl();
                var newPane = _paneCollection.Add(host, PaneTitle, activeWindow);
                newPane.Width = DefaultWidth;
                newPane.DockPosition = Microsoft.Office.Core.MsoCTPDockPosition.msoCTPDockPositionRight;
                newPane.Visible = false;

                _panesByHwnd[hwnd] = newPane;

                _logger?.LogInfo($"TaskPane created for HWND {hwnd}.", SourceName);
                return newPane;
            }
            finally
            {
                // تحرير RCW بعد الاستخدام — يمنع تراكم COM wrappers
                if (activeWindow != null && Marshal.IsComObject(activeWindow))
                    Marshal.ReleaseComObject(activeWindow);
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
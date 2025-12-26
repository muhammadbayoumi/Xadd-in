/* ========================================================================================================
 * CLASS: StatusBarService (Infrastructure.UI)
 * --------------------------------------------------------------------------------------------------------
 * RESPONSIBILITY:
 *   - Safe wrapper around Excel.Application.StatusBar with scoped contexts.
 *   - Thread-safe UI marshalling (SynchronizationContext).
 *   - DOES NOT show UI for background operations (based on AddinState).
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.Core;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.Infrastructure.UI
{
    public interface IStatusBarService
    {
        bool IsSilent { get; set; }

        void SetMessage(string message);
        void SetProgress(int percent, string message = null);
        void Clear();

        IStatusScope BeginScope(string contextName);
    }

    public interface IStatusScope : IDisposable
    {
        void Update(string message);
        void ReportProgress(int percent, string message = null);
        void Complete(string successMessage = null);
    }

    public sealed class StatusBarService : IStatusBarService
    {
        private readonly Excel.Application _excelApp;
        private readonly SynchronizationContext _uiContext;

        private readonly Stack<string> _contextStack = new Stack<string>();
        private readonly object _lock = new object();

        private string _cachedRootContext = string.Empty;
        private string _dashboardPrefix = string.Empty;

        private Guid _currentOperationToken;

        private DateTime _lastUpdateTimestamp = DateTime.MinValue;
        private const int MinUpdateIntervalMs = 30;   // ~30 FPS
        private const int AutoClearDelayMs = 5000;    // default

        private volatile bool _isSilent;

        public bool IsSilent
        {
            get => _isSilent;
            set
            {
                bool wasSilent = _isSilent;
                _isSilent = value;

                // Immediate cleanup if switching TO silent mode
                if (_isSilent && !wasSilent) Clear();
            }
        }

        public StatusBarService(Excel.Application excelApp)
        {
            _excelApp = excelApp ?? throw new ArgumentNullException(nameof(excelApp));

            // Capture UI context (important for VSTO/Excel)
            _uiContext = SynchronizationContext.Current
                         ?? new System.Windows.Forms.WindowsFormsSynchronizationContext();
        }

        // ------------------------------------------------------------------------------------------------
        // PUBLIC API
        // ------------------------------------------------------------------------------------------------

        public void SetMessage(string message)
        {
            if (ShouldSkip()) return;
            MarshalToUI(() => PerformUpdate(message));
        }

        public void SetProgress(int percent, string message = null)
        {
            if (ShouldSkip()) return;

            percent = Math.Max(0, Math.Min(100, percent));

            int bars = percent / 10;
            string barStr = $"[{new string('■', bars)}{new string('□', 10 - bars)}]";
            string text = $"{barStr} {percent}% {message ?? string.Empty}";

            bool force = (percent == 0 || percent == 100);
            MarshalToUI(() => PerformUpdate(text, force));
        }

        public void Clear()
        {
            MarshalToUI(() =>
            {
                lock (_lock)
                {
                    _contextStack.Clear();
                    _cachedRootContext = string.Empty;
                    _dashboardPrefix = string.Empty;
                    SafeResetExcel();
                }
            });
        }

        public IStatusScope BeginScope(string contextName)
        {
            if (ShouldSkip()) return SilentScope.Instance;

            MarshalToUI(() =>
            {
                lock (_lock)
                {
                    if (_contextStack.Count == 0)
                        _cachedRootContext = contextName ?? string.Empty;

                    _contextStack.Push(contextName ?? string.Empty);
                    RebuildDashboardPrefix();
                    PerformUpdate("Initializing...", force: true);
                }
            });

            return new StatusScope(this);
        }

        // ------------------------------------------------------------------------------------------------
        // INTERNAL
        // ------------------------------------------------------------------------------------------------

        internal void EndScope(string closingMessage = null)
        {
            MarshalToUI(() =>
            {
                lock (_lock)
                {
                    if (_contextStack.Count > 0)
                    {
                        _contextStack.Pop();
                        if (_contextStack.Count == 0) _cachedRootContext = string.Empty;
                        RebuildDashboardPrefix();
                    }

                    if (_contextStack.Count == 0)
                    {
                        if (!string.IsNullOrEmpty(closingMessage))
                        {
                            PerformUpdate(closingMessage, force: true);
                            ScheduleAutoClear();
                        }
                        else
                        {
                            SafeResetExcel();
                        }
                    }
                    else
                    {
                        PerformUpdate("Resuming...", force: false);
                    }
                }
            });
        }

        internal void UpdateFromScope(string message)
        {
            if (ShouldSkip()) return;
            MarshalToUI(() => PerformUpdate(message));
        }

        private void RebuildDashboardPrefix()
        {
            if (_contextStack.Count == 0)
            {
                _dashboardPrefix = string.Empty;
                return;
            }

            string current = _contextStack.Peek();

            if (_contextStack.Count == 1)
                _dashboardPrefix = $"{_cachedRootContext} : ";
            else
                _dashboardPrefix = $"{_cachedRootContext} | {current} : ";
        }

        private void ScheduleAutoClear()
        {
            _currentOperationToken = Guid.NewGuid();
            var token = _currentOperationToken;

            Task.Delay(AutoClearDelayMs).ContinueWith(_ =>
            {
                MarshalToUI(() =>
                {
                    lock (_lock)
                    {
                        if (token == _currentOperationToken && _contextStack.Count == 0)
                            SafeResetExcel();
                    }
                });
            }, TaskScheduler.Default);
        }

        // ------------------------------------------------------------------------------------------------
        // THREADING & EXCEL INTEROP
        // ------------------------------------------------------------------------------------------------

        private void MarshalToUI(Action action)
        {
            if (_uiContext != null && SynchronizationContext.Current != _uiContext)
                _uiContext.Post(_ => SafeExecute(action), null);
            else
                SafeExecute(action);
        }

        private static void SafeExecute(Action action)
        {
            try { action(); } catch { }
        }

        private void PerformUpdate(string leafMessage, bool force = false)
        {
            var now = DateTime.Now;
            if (!force && (now - _lastUpdateTimestamp).TotalMilliseconds < MinUpdateIntervalMs)
                return;

            _lastUpdateTimestamp = now;

            string fullText = _dashboardPrefix + (leafMessage ?? string.Empty);

            if (fullText.Length > 250)
                fullText = fullText.Substring(0, 247) + "...";

            try
            {
                if (!_excelApp.DisplayStatusBar) _excelApp.DisplayStatusBar = true;
                _excelApp.StatusBar = fullText;
            }
            catch
            {
                // Excel busy / COM transient -> ignore this frame
            }
        }

        private void SafeResetExcel()
        {
            try
            {
                _excelApp.StatusBar = false;
            }
            catch { }
        }

        private bool ShouldSkip()
        {
            // ✅ القرار الأساسي: لا StatusBar إلا أثناء UserAction
            return _excelApp == null || _isSilent || !AddinState.IsUserAction;
        }

        // ------------------------------------------------------------------------------------------------
        // Helper classes
        // ------------------------------------------------------------------------------------------------

        private sealed class StatusScope : IStatusScope
        {
            private readonly StatusBarService _svc;
            private bool _disposed;
            private string _closingMessage;

            public StatusScope(StatusBarService svc) => _svc = svc;

            public void Update(string m) => _svc.UpdateFromScope(m);
            public void ReportProgress(int p, string m = null) => _svc.SetProgress(p, m);
            public void Complete(string m = null) => _closingMessage = m;

            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                _svc.EndScope(_closingMessage);
            }
        }

        private sealed class SilentScope : IStatusScope
        {
            public static readonly SilentScope Instance = new SilentScope();
            private SilentScope() { }

            public void Update(string m) { }
            public void ReportProgress(int p, string m = null) { }
            public void Complete(string m = null) { }
            public void Dispose() { }
        }
    }
}

/* ========================================================================================================
 * CLASS: StatusBarService (Infrastructure.UI)
 * ======================================================================================================== */

using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Logging;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.Infrastructure.UI
{
    public interface IStatusBarService
    {
        bool IsSilent { get; set; }
        void SetMessage(string service, string detail = null);
        void SetProgress(int percent, string service, string detail = null);
        void Clear();
        IStatusScope BeginScope(string buttonName);
    }

    public interface IStatusScope : IDisposable
    {
        void Update(string service, string detail = null);
        void ReportProgress(int percent, string service, string detail = null);
        void Complete(string successMessage = null);
    }

    public sealed class StatusBarService : IStatusBarService, IDisposable
    {
        private const string TraceSource = "UI.StatusBar";
        private readonly Excel.Application _excelApp;
        private readonly SynchronizationContext _uiContext;
        private readonly IAddinState _state;
        private readonly ILoggerService _logger;

        private readonly Stack<string> _scopeStack = new Stack<string>();
        private readonly object _lock = new object();

        private string _currentService = string.Empty;
        private string _currentDetail = string.Empty;
        private string _lastRenderedText = string.Empty;
        private int _currentPercent = -1;
        private Guid _operationToken = Guid.Empty;

        private bool _isShowingDoneState = false;
        private string _cachedSuccessMessage = string.Empty;

        private bool _isDisposed;
        private DateTime _lastUpdate = DateTime.MinValue;
        private const int ThrottleMs = 50;

        public bool IsSilent { get; set; }

        public StatusBarService(Excel.Application excelApp, IAddinState state, ILoggerService logger)
        {
            _excelApp = excelApp ?? throw new ArgumentNullException(nameof(excelApp));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _logger = logger;
            _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        }

        public void SetMessage(string service, string detail = null)
        {
            if (ShouldDiscardRequest(service)) return;
            lock (_lock) { _currentService = service; _currentDetail = detail; _currentPercent = -1; }
            Refresh();
        }

        public void SetProgress(int percent, string service, string detail = null)
        {
            if (ShouldDiscardRequest(service)) return;
            lock (_lock) { _currentPercent = Math.Max(0, Math.Min(100, percent)); _currentService = service; _currentDetail = detail; }
            Refresh(_currentPercent == 0 || _currentPercent == 100);
        }

        public IStatusScope BeginScope(string buttonName)
        {
            if (_excelApp == null || _isDisposed || IsSilent) return SilentScope.Instance;
            lock (_lock)
            {
                if (_scopeStack.Count > 0 && _scopeStack.Peek() == buttonName) return new StatusScope(this);
                _scopeStack.Push(buttonName ?? "Action");
                _operationToken = Guid.NewGuid();
                _isShowingDoneState = false;
                _cachedSuccessMessage = string.Empty;
                _logger?.LogDebug("Scope Started: " + buttonName, TraceSource);
            }
            return new StatusScope(this);
        }

        public void Clear()
        {
            if (_isDisposed) return;

            lock (_lock)
            {
                // إذا كان الشريط فارغاً بالفعل، لا ترهق النظام
                if (_scopeStack.Count == 0 && string.IsNullOrEmpty(_currentService) && !_isShowingDoneState) return;

                _scopeStack.Clear();
                _currentService = _currentDetail = _lastRenderedText = _cachedSuccessMessage = string.Empty;
                _currentPercent = -1;
                _isShowingDoneState = false;
                _operationToken = Guid.NewGuid();
            }

            _logger?.LogDebug("StatusBar Reset.", TraceSource);

            MarshalToUI(new Action(() => {
                try { if (!_isDisposed) _excelApp.StatusBar = false; } catch { }
            }));
        }

        private void Refresh(bool force = false)
        {
            if (_isDisposed) return;
            var now = DateTime.Now;

            string finalMessage = BuildFinalStringInternal();
            if (finalMessage == null) return;

            lock (_lock)
            {
                if (finalMessage == _lastRenderedText) return;

                bool isCritical = force || _currentService != _lastRenderedService();
                if (!isCritical && (now - _lastUpdate).TotalMilliseconds < ThrottleMs) return;

                _lastRenderedText = finalMessage;
                _lastUpdate = now;
            }

            _logger?.LogDebug("Rendered | " + finalMessage, TraceSource);

            var capturedToken = _operationToken;
            MarshalToUI(new Action(() => {
                try
                {
                    if (_isDisposed || _operationToken != capturedToken) return;
                    if (!_excelApp.DisplayStatusBar) _excelApp.DisplayStatusBar = true;
                    _excelApp.StatusBar = finalMessage;
                }
                catch { }
            }));
        }

        // دالة مساعدة داخلية للتحقق من النص الأخير
        private string _lastRenderedService() => _lastRenderedText.Contains("|") ? _lastRenderedText.Split('|')[1].Trim() : "";

        private string BuildFinalStringInternal()
        {
            lock (_lock)
            {
                if (_scopeStack.Count == 0 && !_isShowingDoneState) return null;

                string root = Identity.ToolName;
                string full;

                if (_isShowingDoneState && _currentService == "System")
                {
                    full = root + " | DONE | " + _cachedSuccessMessage + " (Check Prompt)";
                }
                else
                {
                    string scope = (_scopeStack.Count > 0) ? " > " + _scopeStack.Peek() : "";
                    string svc = !string.IsNullOrEmpty(_currentService) ? " | " + _currentService : "";
                    string progress = "";
                    if (_currentPercent >= 0)
                    {
                        int bars = Math.Max(0, Math.Min(10, _currentPercent / 10));
                        progress = " | [" + new string('■', bars) + new string('□', 10 - bars) + "] " + _currentPercent + "%";
                    }
                    string detail = !string.IsNullOrEmpty(_currentDetail) ? " | " + _currentDetail : "";
                    full = root + scope + svc + progress + detail;
                }

                return full;
            }
        }

        private bool ShouldDiscardRequest(string service)
        {
            if (_excelApp == null || _isDisposed) return true;
            if (service == "DONE" || service == "System") return false;
            if (IsSilent) return true;
            if (service != null && service.StartsWith("0.00")) return true;
            lock (_lock) { if (_scopeStack.Count > 0) return false; }
            return _state.Snapshot.Origin == AddinOrigin.Background;
        }

        private void MarshalToUI(Action action)
        {
            if (_isDisposed) return;
            if (SynchronizationContext.Current == _uiContext) action();
            else _uiContext.Post(new SendOrPostCallback(_ => action()), null);
        }

        internal void EndScope(string msg)
        {
            if (_isDisposed) return;

            bool isLast; string popped = null;
            lock (_lock) { if (_scopeStack.Count > 0) popped = _scopeStack.Pop(); isLast = (_scopeStack.Count == 0); }

            if (popped != null) _logger?.LogDebug("Scope Ended: " + popped, TraceSource);

            if (isLast && !string.IsNullOrEmpty(msg))
            {
                lock (_lock) { _isShowingDoneState = true; _cachedSuccessMessage = msg; }
                SetMessage("DONE", msg);

                var token = _operationToken;
                Task.Delay(3000).ContinueWith(t => {
                    lock (_lock) { if (token == _operationToken && !_isDisposed) Clear(); }
                });
            }
            else if (isLast) { Clear(); }
            else { Refresh(true); }
        }

        public void Dispose() { _isDisposed = true; Clear(); }

        private sealed class StatusScope : IStatusScope
        {
            private readonly StatusBarService _svc; private int _s = 0;
            public StatusScope(StatusBarService svc) => _svc = svc;
            public void Update(string s, string d = null) { if (_s == 0) _svc.SetMessage(s, d); }
            public void ReportProgress(int p, string s, string d = null) { if (_s == 0) _svc.SetProgress(p, s, d); }
            public void Complete(string m = null) { if (Interlocked.Exchange(ref _s, 1) == 0) _svc.EndScope(m); }
            public void Dispose() { if (Interlocked.Exchange(ref _s, 1) == 0) _svc.EndScope(null); }
        }

        private sealed class SilentScope : IStatusScope
        {
            public static readonly SilentScope Instance = new SilentScope();
            public void Update(string s, string d = null) { }
            public void ReportProgress(int p, string s, string d = null) { }
            public void Complete(string m = null) { }
            public void Dispose() { }
        }
    }
}
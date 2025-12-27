using mbiXaddin.Core;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Excel = Microsoft.Office.Interop.Excel;
using mbiXaddin.Infrastructure.Logging;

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

    public sealed class StatusBarService : IStatusBarService, IDisposable
    {
        private readonly Excel.Application _excelApp;
        private readonly SynchronizationContext _uiContext;
        private readonly IAddinState _state;

        private readonly Stack<string> _contextStack = new Stack<string>();
        private readonly object _lock = new object();

        private string _cachedRootContext = string.Empty;
        private string _dashboardPrefix = string.Empty;
        private Guid _currentOperationToken;

        private DateTime _lastUpdateTimestamp = DateTime.MinValue;
        private const int MinUpdateIntervalMs = 35;
        private const int AutoClearDelayMs = 4000;

        private volatile bool _isSilent;

        public bool IsSilent { get => _isSilent; set { _isSilent = value; if (value) Clear(); } }

        public StatusBarService(Excel.Application excelApp, IAddinState state)
        {
            _excelApp = excelApp ?? throw new ArgumentNullException(nameof(excelApp));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        }

        public void SetMessage(string message)
        {
            if (ShouldSkip()) return;

            // Log the message for diagnostic purposes
             //_logger?.LogDebug($"Status Message: {message}", SourceName);

            MarshalToUI(() => PerformUpdate(message, false));
        }
        public void SetProgress(int percent, string message = null)
        {
            if (ShouldSkip()) return;
            percent = Math.Max(0, Math.Min(100, percent));

            int bars = percent / 10;
            string barStr = $"[{new string('■', bars)}{new string('□', 10 - bars)}]";
            string text = $"{barStr} {percent}% {message ?? ""}";

            MarshalToUI(() => PerformUpdate(text, percent == 0 || percent == 100));
        }

        public void Clear()
        {
            MarshalToUI(() =>
            {
                lock (_lock)
                {
                    _contextStack.Clear();
                    _cachedRootContext = _dashboardPrefix = string.Empty;
                    ResetExcelStatus();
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
                    if (_contextStack.Count == 0) _cachedRootContext = contextName ?? "";
                    _contextStack.Push(contextName ?? "");
                    UpdatePrefix();
                    PerformUpdate("Initializing...", true);
                }
            });
            return new StatusScope(this);
        }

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
                        UpdatePrefix();
                    }

                    if (_contextStack.Count == 0)
                    {
                        if (!string.IsNullOrEmpty(closingMessage))
                        {
                            PerformUpdate($"DONE: {closingMessage}", true);
                            AutoClearAfterDelay();
                        }
                        else ResetExcelStatus();
                    }
                    else PerformUpdate("Continuing...", false);
                }
            });
        }

        private void UpdatePrefix()
        {
            if (_contextStack.Count == 0) { _dashboardPrefix = ""; return; }
            string current = _contextStack.Peek();
            _dashboardPrefix = _contextStack.Count == 1 ? $"{current} > " : $"{_cachedRootContext} | {current} > ";
        }

        private void AutoClearAfterDelay()
        {
            var token = _currentOperationToken = Guid.NewGuid();
            Task.Delay(AutoClearDelayMs).ContinueWith(_ =>
            {
                MarshalToUI(() => { lock (_lock) { if (token == _currentOperationToken && _contextStack.Count == 0) ResetExcelStatus(); } });
            });
        }

        private void MarshalToUI(Action action)
        {
            if (SynchronizationContext.Current == _uiContext) action();
            else _uiContext.Post(_ => { try { action(); } catch { } }, null);
        }

        private void PerformUpdate(string leafMessage, bool force)
        {
            var now = DateTime.Now;
            if (!force && (now - _lastUpdateTimestamp).TotalMilliseconds < MinUpdateIntervalMs) return;

            _lastUpdateTimestamp = now;
            string fullText = _dashboardPrefix + (leafMessage ?? "");
            if (fullText.Length > 250) fullText = fullText.Substring(0, 247) + "...";

            try
            {
                if (!_excelApp.DisplayStatusBar) _excelApp.DisplayStatusBar = true;
                _excelApp.StatusBar = fullText;
            }
            catch { }
        }

        private void ResetExcelStatus() { try { _excelApp.StatusBar = false; } catch { } }

        private bool ShouldSkip() => _excelApp == null || _isSilent || _state.Snapshot.Origin != AddinOrigin.UserAction;

        public void Dispose() => Clear();

        private sealed class StatusScope : IStatusScope
        {
            private readonly StatusBarService _svc;
            private bool _disposed;
            private string _msg;
            public StatusScope(StatusBarService svc) => _svc = svc;
            public void Update(string m) => _svc.SetMessage(m);
            public void ReportProgress(int p, string m = null) => _svc.SetProgress(p, m);
            public void Complete(string m = null) => _msg = m;
            public void Dispose() { if (!_disposed) { _disposed = true; _svc.EndScope(_msg); } }
        }

        private sealed class SilentScope : IStatusScope
        {
            public static readonly SilentScope Instance = new SilentScope();
            public void Update(string m) { }
            public void ReportProgress(int p, string m = null) { }
            public void Complete(string m = null) { }
            public void Dispose() { }
        }
    }
}
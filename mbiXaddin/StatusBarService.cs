using mbiXaddin.Core;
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
        private readonly Excel.Application _excelApp;
        private readonly SynchronizationContext _uiContext;
        private readonly IAddinState _state;

        private readonly Stack<string> _scopeStack = new Stack<string>();
        private readonly object _lock = new object();

        private string _currentService = string.Empty;
        private string _currentDetail = string.Empty;
        private int _currentPercent = -1; // -1 means no progress bar
        private Guid _operationToken;

        private DateTime _lastUpdate = DateTime.MinValue;
        private const int ThrottleMs = 50;

        public bool IsSilent { get; set; }

        public StatusBarService(Excel.Application excelApp, IAddinState state)
        {
            _excelApp = excelApp ?? throw new ArgumentNullException(nameof(excelApp));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        }

        // --------------------------------------------------------------------------------
        // PUBLIC API
        // --------------------------------------------------------------------------------

        public void SetMessage(string service, string detail = null)
        {
            if (ShouldSkip()) return;
            lock (_lock)
            {
                _currentService = service;
                _currentDetail = detail;
                _currentPercent = -1; // Hide progress bar
            }
            Refresh();
        }

        public void SetProgress(int percent, string service, string detail = null)
        {
            if (ShouldSkip()) return;
            lock (_lock)
            {
                _currentPercent = Math.Max(0, Math.Min(100, percent));
                _currentService = service;
                _currentDetail = detail;
            }
            // Force update on start/end of progress
            Refresh(_currentPercent == 0 || _currentPercent == 100);
        }

        public IStatusScope BeginScope(string buttonName)
        {
            if (ShouldSkip()) return SilentScope.Instance;
            lock (_lock)
            {
                _scopeStack.Push(buttonName ?? "Action");
            }
            SetMessage("Initializing...");
            return new StatusScope(this);
        }

        public void Clear()
        {
            lock (_lock)
            {
                _scopeStack.Clear();
                _currentService = _currentDetail = string.Empty;
                _currentPercent = -1;
            }
            MarshalToUI(() => { try { _excelApp.StatusBar = false; } catch { } });
        }

        // --------------------------------------------------------------------------------
        // CORE RENDERING LOGIC
        // --------------------------------------------------------------------------------

        private void Refresh(bool force = false)
        {
            var now = DateTime.Now;
            if (!force && (now - _lastUpdate).TotalMilliseconds < ThrottleMs) return;
            _lastUpdate = now;

            string finalMessage = BuildFinalString();
            MarshalToUI(() => {
                try
                {
                    if (!_excelApp.DisplayStatusBar) _excelApp.DisplayStatusBar = true;
                    _excelApp.StatusBar = finalMessage;
                }
                catch { }
            });
        }

        private string BuildFinalString()
        {
            lock (_lock)
            {
                // 1. Prefix: MBI Add-in
                string root = Identity.ToolName;

                // 2. Button Scope: > main button
                string scope = _scopeStack.Count > 0 ? $" > {_scopeStack.Peek()}" : "";

                // 3. Service: | service
                string svc = !string.IsNullOrEmpty(_currentService) ? $" | {_currentService}" : "";

                // 4. Progress Bar: | [■■■□□] 30% (Conditional)
                string progress = "";
                if (_currentPercent >= 0)
                {
                    int bars = _currentPercent / 10;
                    progress = $" | [{new string('■', bars)}{new string('□', 10 - bars)}] {_currentPercent}%";
                }

                // 5. Details: | detail
                string detail = !string.IsNullOrEmpty(_currentDetail) ? $" | {_currentDetail}" : "";

                string full = $"{root}{scope}{svc}{progress}{detail}";
                return full.Length > 250 ? full.Substring(0, 247) + "..." : full;
            }
        }

        private void MarshalToUI(Action action)
        {
            if (SynchronizationContext.Current == _uiContext) action();
            else _uiContext.Post(_ => action(), null);
        }

        private bool ShouldSkip() => _excelApp == null || IsSilent || _state.Snapshot.Origin != AddinOrigin.UserAction;

        internal void EndScope(string msg)
        {
            lock (_lock) { if (_scopeStack.Count > 0) _scopeStack.Pop(); }
            if (_scopeStack.Count == 0 && !string.IsNullOrEmpty(msg))
            {
                SetMessage("DONE", msg);
                _operationToken = Guid.NewGuid();
                var token = _operationToken;
                Task.Delay(3000).ContinueWith(_ => { if (token == _operationToken) Clear(); });
            }
            else if (_scopeStack.Count == 0) Clear();
            else Refresh(true);
        }

        public void Dispose() => Clear();

        // --------------------------------------------------------------------------------
        // NESTED HELPER CLASSES
        // --------------------------------------------------------------------------------

        private sealed class StatusScope : IStatusScope
        {
            private readonly StatusBarService _svc;
            private bool _done;
            private string _finalMsg;
            public StatusScope(StatusBarService svc) => _svc = svc;
            public void Update(string s, string d = null) => _svc.SetMessage(s, d);
            public void ReportProgress(int p, string s, string d = null) => _svc.SetProgress(p, s, d);
            public void Complete(string m = null) => _finalMsg = m;
            public void Dispose() { if (!_done) { _done = true; _svc.EndScope(_finalMsg); } }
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
/* ========================================================================================================
 * CLASS: StatusBarService (Infrastructure.UI)
 * --------------------------------------------------------------------------------------------------------
 * Updated design philosophy:
 * 1. Clean UI: Remove redundant text such as "DONE" and "Check Prompt".
 * 2. Visual Hierarchy: Unify the formatting to become [Tool > Scope | Service | Detail].
 * 3. Debug Traceability: Log all skipped requests (Skipped) in the logs to ensure system traceability.
 * 4. Resource Efficiency: Reduce interaction with the Excel API by checking for the actual text change.
 * ======================================================================================================== */

using mbiXaddin.Core;
using mbiXaddin.Core.Logging;
using mbiXaddin.Core.UI;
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
        private const string TraceSource = "StatusBarService";
        private readonly Excel.Application _excelApp;
        private readonly SynchronizationContext _uiContext;
        private readonly IAddinState _state;
        private readonly ILoggerService _logger;

        private readonly Stack<string> _scopeStack = new Stack<string>();
        private readonly object _lock = new object();

        private string _currentService = string.Empty;
        private string _currentDetail = string.Empty;
        private string _lastRenderedText = string.Empty;
        private string _lastPoppedScope = string.Empty; // To preserve the Scope name in the success state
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
            if (ShouldDiscardRequest(service, detail)) return;

            lock (_lock)
            {
                _currentService = service;
                _currentDetail = detail;
                _currentPercent = -1;
            }
            Refresh();
        }

        public void SetProgress(int percent, string service, string detail = null)
        {
            if (ShouldDiscardRequest(service, detail, percent)) return;

            lock (_lock)
            {
                _currentPercent = Math.Max(0, Math.Min(100, percent));
                _currentService = service;
                _currentDetail = detail;
            }
            Refresh(_currentPercent == 0 || _currentPercent == 100);
        }

        public IStatusScope BeginScope(string buttonName)
        {
            // Background (non-user) operations must NEVER show the status bar (architecture invariant).
            // A user action opens its scope inside BeginUserAction() (Origin=UserAction), so it still
            // gets a real scope. Returning SilentScope for Background also keeps it OFF _scopeStack, so
            // ShouldDiscardRequest then falls through to the Origin==Background discard for any stray
            // message — this closes the network-recovery leak where a background "Sync" scope, opened
            // after boot cleared IsSilent, made the bar visible despite being a background op.
            bool background = _state != null && _state.Snapshot.Origin == AddinOrigin.Background;
            if (_excelApp == null || _isDisposed || IsSilent || background)
            {
                _logger?.LogDebug(
                    $"Scope Request Rejected | Reason: {(IsSilent ? "Silent Mode" : background ? "Background Origin" : "System Disposed")}",
                    TraceSource);
                return SilentScope.Instance;
            }

            lock (_lock)
            {
                // Prevent duplicating the same Scope at the top. The caller JOINS the frame already on
                // the stack rather than pushing a second one — and, crucially, does not own it.
                //
                // owns:false is the whole fix. This scope used to be indistinguishable from a real one,
                // so the joiner's Complete/Dispose popped a frame it never pushed. That is not
                // theoretical: DataCommand opens "Sync" and calls SyncManager, which opens "Sync" again;
                // SyncManager's Complete popped DataCommand's frame, and DataCommand then completed on
                // an empty stack — which is why a sync visibly printed its summary twice, in two
                // different words. The same collision exists on "Subscription" (SubscriptionCommand vs
                // LicenseService) and on "Connectivity" (IconCommand vs NetworkMonitor).
                if (_scopeStack.Count > 0 && _scopeStack.Peek() == buttonName)
                {
                    _logger?.LogDebug($"Scope Joined (not owned): {buttonName}", TraceSource);
                    return new StatusScope(this, owns: false);
                }

                _scopeStack.Push(buttonName ?? "Action");
                _operationToken = Guid.NewGuid();
                _isShowingDoneState = false;
                _cachedSuccessMessage = string.Empty;
                _lastPoppedScope = string.Empty;

                _logger?.LogDebug("Scope Started: " + buttonName, TraceSource);
            }
            return new StatusScope(this, owns: true);
        }

        public void Clear()
        {
            if (_isDisposed) return;

            lock (_lock)
            {
                // If the bar is already empty, don't burden the system with COM calls
                if (_scopeStack.Count == 0 && string.IsNullOrEmpty(_currentService) && !_isShowingDoneState) return;

                _scopeStack.Clear();
                _currentService = string.Empty;
                _currentDetail = string.Empty;
                _lastRenderedText = string.Empty;
                _cachedSuccessMessage = string.Empty;
                _lastPoppedScope = string.Empty;
                _currentPercent = -1;
                _isShowingDoneState = false;
                _operationToken = Guid.NewGuid();
            }

            _logger?.LogDebug("StatusBar Reset.", TraceSource);

            MarshalToUI(new Action(() => {
                try { if (!_isDisposed) _excelApp.StatusBar = false; } catch { /* [EXPECTED] Excel COM may reject UI updates while busy — status bar will clear on next tick. */ }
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
                // Prevent the update if the text is identical (performance optimization)
                if (finalMessage == _lastRenderedText) return;

                // Apply ThrottleMs for very fast operations except in critical cases
                if (!force && (now - _lastUpdate).TotalMilliseconds < ThrottleMs) return;

                _lastRenderedText = finalMessage;
                _lastUpdate = now;
            }

            _logger?.LogDebug("Rendered | " + finalMessage, TraceSource);

            var capturedToken = _operationToken;
            MarshalToUI(new Action(() => {
                try
                {
                    if (_isDisposed || _operationToken != capturedToken) return;

                    // Activate the status bar if it is hidden
                    if (!_excelApp.DisplayStatusBar) _excelApp.DisplayStatusBar = true;

                    _excelApp.StatusBar = finalMessage;
                }
                catch { /* [EXPECTED] Excel COM may reject status-bar writes during modal dialogs or ribbon rebuilds — will retry on next Refresh. */ }
            }));
        }

        private string BuildFinalStringInternal()
        {
            lock (_lock)
            {
                // Don't display anything if there is no active Scope or completion state
                if (_scopeStack.Count == 0 && !_isShowingDoneState) return null;

                string root = Identity.Product;

                // 1. Determine the Scope name (the current one or the one saved from the completion state)
                string activeScope = string.Empty;
                if (_scopeStack.Count > 0)
                    activeScope = _scopeStack.Peek();
                else if (_isShowingDoneState && !string.IsNullOrEmpty(_lastPoppedScope))
                    activeScope = _lastPoppedScope;

                string scopePart = !string.IsNullOrEmpty(activeScope) ? " > " + activeScope : "";

                // 2. Determine the service (the primary message)
                string displayService = _isShowingDoneState ? _cachedSuccessMessage : _currentService;
                string svcPart = !string.IsNullOrEmpty(displayService) ? " | " + displayService : "";

                // 3. Progress bar (if any)
                string progressPart = "";
                if (!_isShowingDoneState && _currentPercent >= 0)
                {
                    // The shared renderer (Core/UI). It also clamps the NUMBER, which this line did not:
                    // a stale total could print "137%" beside a bar that had been full for a while.
                    progressPart = " | " + ProgressBarText.Bracketed(_currentPercent);
                }

                // 4. Additional details
                string detailPart = (!_isShowingDoneState && !string.IsNullOrEmpty(_currentDetail)) ? " | " + _currentDetail : "";

                return root + scopePart + svcPart + progressPart + detailPart;
            }
        }

        private bool ShouldDiscardRequest(string service, string detail, int percent = -1)
        {
            if (_excelApp == null || _isDisposed) return true;

            // Silent mode
            if (IsSilent)
            {
                _logger?.LogDebug($"StatusBar Skip | Reason: Silent Mode | Svc: {service}", TraceSource);
                return true;
            }

            // Exclude repeated numeric messages (such as very fast row counters)
            if (service != null && service.StartsWith("0.00")) return true;

            lock (_lock)
            {
                // If there is a manual Scope open, it is not discarded (highest priority)
                if (_scopeStack.Count > 0) return false;
            }

            // If the request comes from a background operation (Background) and there is no manual Scope, it is discarded
            if (_state.Snapshot.Origin == AddinOrigin.Background)
            {
                _logger?.LogDebug($"StatusBar Skip | Reason: Background Origin | Svc: {service} | Detail: {detail}", TraceSource);
                return true;
            }

            return false;
        }

        private void MarshalToUI(Action action)
        {
            if (_isDisposed) return;

            Action safeAction = () =>
            {
                try
                {
                    if (_excelApp == null || !_excelApp.Ready) return;
                    action();
                }
                catch (Exception ex)
                {
                    // [CLEANUP] UI marshaling catch-all — prevents COM errors from crashing the ribbon.
                    _logger?.LogDebug($"MarshalToUI action failed: {ex.Message}", TraceSource);
                }
            };

            if (SynchronizationContext.Current == _uiContext)
                safeAction();
            else
                _uiContext.Post(_ => safeAction(), null);
        }
        internal void EndScope(string successMsg)
        {
            if (_isDisposed) return;

            bool isLast;
            string poppedName = null;

            lock (_lock)
            {
                if (_scopeStack.Count > 0)
                {
                    poppedName = _scopeStack.Pop();
                }
                isLast = (_scopeStack.Count == 0);
            }

            if (poppedName != null)
                _logger?.LogDebug("Scope Ended: " + poppedName, TraceSource);

            // Success state for the last Scope
            if (isLast && !string.IsNullOrEmpty(successMsg))
            {
                lock (_lock)
                {
                    _isShowingDoneState = true;
                    _cachedSuccessMessage = successMsg;
                    _lastPoppedScope = poppedName; // Save the name to display it in the final formatting
                    _currentService = string.Empty;
                    _currentDetail = string.Empty;
                    _currentPercent = -1;
                }

                Refresh(true);

                // Auto-hide timer (3 seconds)
                var token = _operationToken;
                Task.Delay(3000).ContinueWith(t => {
                    bool shouldClear;
                    lock (_lock)
                    {
                        shouldClear = (token == _operationToken && !_isDisposed);
                    }
                    if (shouldClear) Clear(); // ← Calling Clear() outside the lock
                });
            }
            else if (isLast)
            {
                Clear();
            }
            else
            {
                // Update the bar for the Scope that has now become the top
                Refresh(true);
            }
        }

        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;
            // Reset the bar directly on the disposing (UI) thread. Routing through Clear() would be a
            // guaranteed no-op — Clear() early-returns on _isDisposed — and MarshalToUI's Post can be
            // dropped once the shutdown message pump is gone.
            try { _excelApp.StatusBar = false; }
            catch { /* [EXPECTED] Excel may already be tearing down. */ }
        }

        // --- Scope Objects (Scope Objects) ---

        private sealed class StatusScope : IStatusScope
        {
            private readonly StatusBarService _svc;
            private readonly bool _owns;
            private int _isCompleted = 0;

            /// <param name="owns">
            /// False when this scope JOINED a frame someone else pushed (same name already on top).
            /// A joiner may still write progress — it is doing the work the user is watching — but it
            /// must never pop, because the frame belongs to its caller and popping it early leaves the
            /// owner completing onto an empty stack.
            /// </param>
            public StatusScope(StatusBarService svc, bool owns)
            {
                _svc = svc;
                _owns = owns;
            }

            public void Update(string s, string d = null)
            {
                if (Interlocked.CompareExchange(ref _isCompleted, 0, 0) == 0)
                    _svc.SetMessage(s, d);
            }

            public void ReportProgress(int p, string s, string d = null)
            {
                if (Interlocked.CompareExchange(ref _isCompleted, 0, 0) == 0)
                    _svc.SetProgress(p, s, d);
            }

            public void Complete(string m = null)
            {
                if (Interlocked.Exchange(ref _isCompleted, 1) != 0) return;

                // A joiner's terminal message was being thrown away anyway (EndScope only renders it on
                // the LAST frame), so it never reached the user — it just popped the owner's frame on
                // the way past. Write it as a normal update instead: the owner's own Complete still has
                // the last word.
                if (_owns) _svc.EndScope(m);
                else if (!string.IsNullOrEmpty(m)) _svc.SetMessage(m);
            }

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _isCompleted, 1) == 0 && _owns)
                    _svc.EndScope(null);
            }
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
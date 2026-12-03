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
using System.Diagnostics;   // Stopwatch — the throttle measures an interval, not a date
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
        private string _lastPoppedScope = string.Empty; // To preserve the Scope name in the success state
        private int _currentPercent = -1;
        private Guid _operationToken = Guid.Empty;

        private bool _isShowingDoneState = false;
        private string _cachedSuccessMessage = string.Empty;

        // Volatile: written on the UI thread by Dispose, read from thread-pool threads by Refresh, Clear,
        // MarshalToUI, EndScope and both timers below. Every other mutable field here is accessed inside
        // _lock; this one was the exception, with no barrier to make the write promptly visible.
        private volatile bool _isDisposed;

        // MONOTONIC. This measures an elapsed interval, and the wall clock is not an interval source — it
        // is adjusted by DST, by NTP and by hand. With DateTime.Now a backwards step made the elapsed
        // value negative, `< ThrottleMs` was then always true, and EVERY render was dropped until
        // wall-clock time caught up: a status bar frozen for up to an hour. Stopwatch is what the rest of
        // this project already uses for durations (Bootstrapper, DownloadEngine, HttpClientService, …).
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private const int ThrottleMs = 50;

        // ── Write pipeline ──
        // _lastQueuedText is what was last SENT to Excel; _pendingText is a message the throttle held
        // back and still owes the user. Separating them is what makes the trailing edge possible: the
        // throttle used to simply DROP a message, so the last update of a burst never arrived and the bar
        // sat on a stale value until something else happened to write.
        private string _lastQueuedText = string.Empty;
        private string _pendingText;

        // Write ORDER, held as a number rather than as a property of the delivery route. _writeSeq is
        // stamped under _lock when a write is decided; _renderedSeq is the newest one Excel has actually
        // been given. A write that arrives with an older sequence is stale and is dropped. This is what
        // lets the inline fast path coexist with the queued one: whichever runs second checks first.
        private long _writeSeq;
        private long _renderedSeq;
        private long _lastQueuedAtMs = long.MinValue / 2;   // halved: leaves room to subtract without overflow

        // A pending flush (the trailing edge) and a retry after a rejected COM write share one timer —
        // both mean "there is a message Excel has not got yet, try again shortly".
        private System.Threading.Timer _flushTimer;

        // ── The retry BUDGET ──
        // COM retry is not this class's decision to make. MessageFilter, registered once in
        // ThisAddIn_Startup, owns it for the whole add-in and has ALREADY retried a rejected call for up
        // to MaxRetryMs (3 s) with an escalating 100/200/300 ms delay. So a failure that reaches us means
        // Excel refused for longer than that, and retrying without a bound would be a second, UNBOUNDED
        // layer stacked on a bounded one — a status-bar line is not worth that. Two more attempts,
        // then give up and say so once.
        private const int MaxWriteRetries = 2;
        private string _retryingText;
        private int _retryCount;

        // The 3-second auto-hide. Was Task.Delay(...).ContinueWith(...): untracked, uncancellable, and its
        // faults unobserved. Held so Dispose can stop it.
        private System.Threading.Timer _autoHideTimer;

        // WHICH operation the armed auto-hide belongs to. It used to be captured in the timer's callback
        // closure, which is created ONCE — and Change() moves a deadline without replacing a callback.
        // So every later operation re-armed a timer still carrying operation #1's token, the comparison
        // in AutoHide could never match again, and only the FIRST success message ever self-cleared: every
        // one after it stayed on Excel's status bar for the rest of the session. The identity has to move
        // with the deadline, so it lives in state beside it — the same reason FlushPending reads
        // _pendingText from a field and captures nothing.
        private Guid _autoHideToken;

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
                _cachedSuccessMessage = string.Empty;
                _lastPoppedScope = string.Empty;
                _currentPercent = -1;
                _isShowingDoneState = false;
                _operationToken = Guid.NewGuid();

                // A held-back message must not survive a Clear: the bar is being emptied, so delivering
                // it a moment later would put text back on a bar nobody asked to fill.
                _pendingText = null;
                _lastQueuedText = string.Empty;
                _retryingText = null;
                _retryCount = 0;
                _autoHideToken = Guid.Empty;
            }

            _logger?.LogDebug("StatusBar Reset.", TraceSource);

            MarshalToUI(new Action(() => {
                try { if (!_isDisposed) _excelApp.StatusBar = false; } catch { /* [EXPECTED] Excel COM may reject UI updates while busy — status bar will clear on next tick. */ }
            }));
        }

        private void Refresh(bool force = false)
        {
            if (_isDisposed) return;

            string message;
            Guid token;
            long seq;

            // ONE lock acquisition: build the message, decide on it, and commit the decision together.
            // It used to be two — BuildFinalStringInternal took and released the lock, then Refresh took
            // it again to commit — and in the gap another thread could do the same. Thread A built
            // "Validating…", thread B built "Done", B committed, then A committed, and the bar showed
            // "Validating…" although "Done" was newer. That is one of the two causes of the interleaved
            // messages this class's own Debug trail was added to chase.
            lock (_lock)
            {
                message = BuildMessageLocked();
                if (message == null) return;

                // Nothing to do if Excel already has this exact text. Keyed on what was last QUEUED, and
                // cleared when a write fails — see OnWriteFailed, which is what makes a retry possible.
                if (message == _lastQueuedText) return;

                long nowMs = _clock.ElapsedMilliseconds;
                if (!force && nowMs - _lastQueuedAtMs < ThrottleMs)
                {
                    // THE TRAILING EDGE. The throttle used to `return` here and lose the message for
                    // good, so the last update of a burst — "40 of 40" — never arrived and the bar stayed
                    // on an earlier count. Hold it and flush when the window closes.
                    _pendingText = message;
                    ArmFlushLocked(ThrottleMs);
                    return;
                }

                _pendingText = null;
                _lastQueuedText = message;
                _lastQueuedAtMs = nowMs;
                token = _operationToken;
                seq = ++_writeSeq;
            }

            _logger?.LogDebug("Queued | " + message, TraceSource);
            PostWrite(message, token, seq);
        }

        /// <summary>
        /// Hands one message to Excel on the UI thread. Always via Post, never inline — see MarshalToUI.
        /// </summary>
        private void PostWrite(string message, Guid token, long seq)
        {
            MarshalToUI(() =>
            {
                // STALE? Another write was rendered after this one was decided, so this text is older
                // than what Excel already has. Dropping it is what keeps the two delivery routes in
                // order without forcing every write through the slower one.
                lock (_lock)
                {
                    if (seq <= _renderedSeq) return;
                    _renderedSeq = seq;
                }

                // A scope change since this was queued makes the text stale; _operationToken is bumped by
                // BeginScope and Clear for exactly that.
                if (_isDisposed || _operationToken != token) return;

                try
                {
                    if (!_excelApp.DisplayStatusBar) _excelApp.DisplayStatusBar = true;
                    _excelApp.StatusBar = message;

                    // Excel took it: the retry budget belongs to a message, so it resets with the message.
                    lock (_lock)
                    {
                        if (_retryingText != null)
                        {
                            _retryingText = null;
                            _retryCount = 0;
                        }
                    }
                }
                catch (Exception ex)
                {
                    // Excel rejects status-bar writes while it is busy, mid-ribbon-rebuild, or showing a
                    // modal dialog. The old comment here promised "will retry on next Refresh" — and that
                    // retry was IMPOSSIBLE, because the dedupe above had already recorded this text as
                    // sent, so an identical message returned early for the rest of the operation and the
                    // bar stayed blank. Now the failure undoes the record and arms a retry.
                    OnWriteFailed(message, ex);
                }
            },
            onFailed: ex => OnWriteFailed(message, ex));
        }

        /// <summary>
        /// A rejected write: forget that this text was sent, and try again — at most
        /// <see cref="MaxWriteRetries"/> times for one message, because MessageFilter has already spent
        /// its own 3 s budget on the same call. See the note on the retry fields.
        /// <para>
        /// A retry is logged at Debug: it is expected and self-correcting, and LoggerService keeps Debug in
        /// the breadcrumb ring in both runtime modes, so it reaches a developer attached to any real error.
        /// GIVING UP is logged at Warning — at that point the bar is wrong and will stay wrong until
        /// something else writes, which is a fact worth having in the user's own log.
        /// </para>
        /// </summary>
        private void OnWriteFailed(string message, Exception ex)
        {
            if (_isDisposed) return;

            bool superseded = false;
            bool givingUp = false;
            int attempt = 0;

            lock (_lock)
            {
                // Only act if this text is still the one we are trying to show — a newer message may
                // have been queued since, and it owns the pipeline now.
                if (_lastQueuedText != message)
                {
                    superseded = true;
                }
                else
                {
                    // The budget is per MESSAGE, so a different text starts a fresh one.
                    if (!string.Equals(_retryingText, message, StringComparison.Ordinal))
                    {
                        _retryingText = message;
                        _retryCount = 0;
                    }

                    if (_retryCount >= MaxWriteRetries)
                    {
                        givingUp = true;
                        _retryingText = null;
                        _retryCount = 0;
                        _pendingText = null;
                        // _lastQueuedText stays as it is: we are NOT claiming Excel has this text, but we
                        // are no longer chasing it either. The next genuinely new message goes through.
                    }
                    else
                    {
                        attempt = ++_retryCount;
                        _lastQueuedText = string.Empty;
                        _pendingText = message;
                        ArmFlushLocked(ThrottleMs * 2);
                    }
                }
            }

            if (superseded) return;

            if (givingUp)
                _logger?.LogWarning(
                    $"Excel refused the status bar {MaxWriteRetries + 1} times " +
                    $"({ex.GetType().Name}: {ex.Message}) — giving up on this message.", TraceSource);
            else
                _logger?.LogDebug(
                    $"Excel refused the status bar ({ex.GetType().Name}: {ex.Message}) — " +
                    $"retry {attempt} of {MaxWriteRetries}.", TraceSource);
        }

        /// <summary>
        /// Arms the one-shot flush that delivers a held-back or retried message. Call with _lock held.
        /// Re-arming an existing timer just moves its deadline, so a burst of updates schedules one flush.
        /// </summary>
        private void ArmFlushLocked(int dueMs)
        {
            if (_isDisposed) return;

            if (_flushTimer == null)
                _flushTimer = new System.Threading.Timer(OnFlushTick, null, dueMs, Timeout.Infinite);
            else
                try { _flushTimer.Change(dueMs, Timeout.Infinite); }
                catch (ObjectDisposedException) { /* teardown raced us; nothing left to flush to */ }
        }

        // ── Timer boundaries ──
        // Both callbacks are CONTAINED here, and the reason is specific to this project: ThisAddIn
        // registers TaskScheduler.UnobservedTaskException with args.SetObserved(), commented "critical:
        // prevents a full process crash" — and that net covered the Task.Delay().ContinueWith() this
        // class used to use. A System.Threading.Timer callback is NOT a Task, so it is not covered: an
        // escape reaches AppDomain.UnhandledException, which logs and lets the process die, and Rule 6
        // records what Excel does next — it disables the add-in permanently. _uiContext.Post itself
        // throws once the marshalling control's handle is gone, which is exactly the teardown window
        // these timers can be armed into.
        //
        // Named methods rather than lambdas so a guard has a signature to anchor on.

        private void OnFlushTick(object _)
        {
            try { FlushPending(); }
            catch (Exception ex) { _logger?.LogDebug($"Status-bar flush failed: {ex.Message}", TraceSource); }
        }

        private void OnAutoHideTick(object _)
        {
            try { AutoHide(); }
            catch (Exception ex) { _logger?.LogDebug($"Status-bar auto-hide failed: {ex.Message}", TraceSource); }
        }

        /// <summary>Delivers whatever the throttle held back, if it is still the current message.</summary>
        private void FlushPending()
        {
            if (_isDisposed) return;

            string message;
            Guid token;
            long seq;

            lock (_lock)
            {
                if (_pendingText == null) return;

                // Rebuild rather than trusting the held string: state may have moved on while it waited,
                // and the freshest text is the one worth sending.
                //
                // A null rebuild means "there is nothing to display" — no scope open and no done-state —
                // and that is an ANSWER, not a gap to fill. `?? _pendingText` treated it as a gap and
                // resent the stale line, putting text back on a bar that had gone quiet. Raised in review.
                string current = BuildMessageLocked();
                _pendingText = null;

                if (current == null) return;
                if (current == _lastQueuedText) return;

                message = current;
                _lastQueuedText = current;
                _lastQueuedAtMs = _clock.ElapsedMilliseconds;
                token = _operationToken;
                seq = ++_writeSeq;
            }

            _logger?.LogDebug("Queued (flush) | " + message, TraceSource);
            PostWrite(message, token, seq);
        }

        /// <summary>
        /// Builds the bar's text from the current state. <b>Call with _lock held</b> — it used to take the
        /// lock itself, which forced Refresh into two separate acquisitions with a race in the gap.
        /// </summary>
        private string BuildMessageLocked()
        {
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
            // Ordinal: a culture-sensitive StartsWith has no business deciding this, and this product
            // has an ar-SA path. (The filter itself is a patch over a caller that passes a number
            // where a service name belongs — tracked separately.)
            if (service != null && service.StartsWith("0.00", StringComparison.Ordinal)) return true;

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

        private void MarshalToUI(Action action, Action<Exception> onFailed = null)
        {
            if (_isDisposed) return;

            Action safeAction = () =>
            {
                try
                {
                    // NOT READY is a refusal, not an absence. Excel reports !Ready while it is busy,
                    // mid-rebuild, or showing a modal dialog — exactly the conditions the retry exists
                    // for. Returning silently here meant the write never threw, OnWriteFailed never ran,
                    // and the retry could not fire on the one path its own comment named. Raised in
                    // review: the fix did not fix the case it was written for.
                    if (_excelApp == null) return;
                    if (!_excelApp.Ready) throw new InvalidOperationException("Excel is not ready.");

                    action();
                }
                catch (Exception ex)
                {
                    // [CLEANUP] UI marshaling catch-all — prevents COM errors from crashing the ribbon.
                    _logger?.LogDebug($"MarshalToUI action failed: {ex.Message}", TraceSource);
                    onFailed?.Invoke(ex);
                }
            };

            // INLINE when already on the UI thread, queued otherwise.
            //
            // A draft of this file made every write Post, to give them one FIFO queue and so a total
            // order. Review found what that costs: UpdateCommand.HandleExcelRestart runs on the UI
            // thread with NO await, writes "Saving workbooks and forcing restart...", then saves every
            // workbook and calls Process.Kill() without ever returning to the message pump. A queued
            // write cannot render there, so the user watches the add-in force-save their workbooks and
            // kill Excel with a blank status bar — a symptom UpdateCommand's own comment says was
            // already fixed once. Always-Post regressed it.
            //
            // So the two routes stay, and ORDER is kept the way it should have been in the first place:
            // every write carries a sequence number taken under _lock, and a write whose sequence is
            // older than the last one rendered is dropped in Render. An inline write cannot be overtaken
            // by a queued one issued before it, because the queued one checks and gives up.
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

                // Auto-hide after 3s. Was Task.Delay(...).ContinueWith(...): untracked, so Dispose could
                // not cancel it and its faults went unobserved. A held one-shot Timer instead.
                lock (_lock)
                {
                    if (!_isDisposed)
                    {
                        _autoHideToken = _operationToken;

                        if (_autoHideTimer == null)
                            _autoHideTimer = new System.Threading.Timer(OnAutoHideTick, null, 3000, Timeout.Infinite);
                        else
                            try { _autoHideTimer.Change(3000, Timeout.Infinite); }
                            catch (ObjectDisposedException) { /* tearing down; nothing to hide */ }
                    }
                }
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

        /// <summary>
        /// Clears the bar 3s after a success message, unless the operation moved on. Was a ContinueWith;
        /// the token check is what stops a stale timer wiping a NEWER scope's text.
        /// </summary>
        private void AutoHide()
        {
            bool shouldClear;
            lock (_lock)
            {
                shouldClear = !_isDisposed && _autoHideToken == _operationToken;
            }

            if (shouldClear) Clear();   // outside the lock: Clear marshals to the UI thread
        }

        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;

            // Both timers die with the service. Neither could be reached before: the auto-hide was an
            // orphan ContinueWith, and the flush timer is new. A one-shot Timer left armed holds this
            // object — and Excel's COM proxies through it — past the add-in's teardown.
            System.Threading.Timer flush, autoHide;
            lock (_lock)
            {
                flush = _flushTimer; _flushTimer = null;
                autoHide = _autoHideTimer; _autoHideTimer = null;
                _pendingText = null;
                _retryingText = null;
                _retryCount = 0;
                _autoHideToken = Guid.Empty;
            }
            try { flush?.Dispose(); } catch { /* teardown — unreachable either way */ }
            try { autoHide?.Dispose(); } catch { /* teardown — unreachable either way */ }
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
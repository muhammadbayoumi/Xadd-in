/* ========================================================================================================
 * CLASS: StatusBarService (Infrastructure.UI)
 * --------------------------------------------------------------------------------------------------------
 * المعايير العالمية المتبعة:
 * 1. Scoped Feedback: دعم العمليات المتداخلة باستخدام Stack.
 * 2. UI Throttling: حماية إكسل من التجميد الناتج عن كثرة تحديثات الـ COM.
 * 3. Thread-Safe Marshalling: ضمان تنفيذ عمليات الواجهة على الخيط الرئيسي حصراً.
 * 4. Silent Background Policy: عدم إزعاج المستخدم بعمليات الخلفية الصامتة.
 * ======================================================================================================== */

using mbiXaddin.Core;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.Infrastructure.UI
{
    // الواجهة البرمجية للخدمة
    public interface IStatusBarService
    {
        bool IsSilent { get; set; }
        void SetMessage(string message);
        void SetProgress(int percent, string message = null);
        void Clear();
        IStatusScope BeginScope(string contextName);
    }

    // الواجهة البرمجية للنطاق (لضمان التنظيف التلقائي عبر using)
    public interface IStatusScope : IDisposable
    {
        void Update(string message);
        void ReportProgress(int percent, string message = null);
        void Complete(string successMessage = null);
    }

    public sealed class StatusBarService : IStatusBarService, IDisposable
    {
        private const string SourceName = "StatusBar";
        private readonly Excel.Application _excelApp;
        private readonly SynchronizationContext _uiContext;
        private readonly IAddinState _state; // الاعتماد على حالة الأداة

        private readonly Stack<string> _contextStack = new Stack<string>();
        private readonly object _lock = new object();

        private string _cachedRootContext = string.Empty;
        private string _dashboardPrefix = string.Empty;
        private Guid _currentOperationToken;

        private DateTime _lastUpdateTimestamp = DateTime.MinValue;
        private const int MinUpdateIntervalMs = 30; // 30ms لضمان سلاسة الواجهة
        private const int AutoClearDelayMs = 5000;  // مسح الرسالة بعد 5 ثوانٍ من النجاح

        private volatile bool _isSilent;

        public bool IsSilent
        {
            get => _isSilent;
            set
            {
                _isSilent = value;
                if (_isSilent) Clear();
            }
        }

        public StatusBarService(Excel.Application excelApp, IAddinState state)
        {
            _excelApp = excelApp ?? throw new ArgumentNullException(nameof(excelApp));
            _state = state ?? throw new ArgumentNullException(nameof(state));

            // التقاط سياق الواجهة (Main UI Thread)
            _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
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

            // رسم شريط تقدم نصي احترافي
            int bars = percent / 10;
            string barStr = $"[{new string('■', bars)}{new string('□', 10 - bars)}]";
            string text = $"{barStr} {percent}% {message ?? string.Empty}";

            // إجبار التحديث في البداية والنهاية (Force update)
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
            // إذا كانت الأداة تعمل في الخلفية، نعود بنطاق "صامت" لا يفعل شيئاً
            if (ShouldSkip()) return SilentScope.Instance;

            MarshalToUI(() =>
            {
                lock (_lock)
                {
                    if (_contextStack.Count == 0)
                        _cachedRootContext = contextName ?? string.Empty;

                    _contextStack.Push(contextName ?? string.Empty);
                    RebuildDashboardPrefix();
                    PerformUpdate("Started...", force: true);
                }
            });

            return new StatusScope(this);
        }

        // ------------------------------------------------------------------------------------------------
        // INTERNAL LOGIC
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
                            PerformUpdate($"DONE: {closingMessage}", force: true);
                            ScheduleAutoClear();
                        }
                        else
                        {
                            SafeResetExcel();
                        }
                    }
                    else
                    {
                        PerformUpdate("Processing...", force: false);
                    }
                }
            });
        }

        private void RebuildDashboardPrefix()
        {
            if (_contextStack.Count == 0)
            {
                _dashboardPrefix = string.Empty;
                return;
            }

            string current = _contextStack.Peek();
            _dashboardPrefix = _contextStack.Count == 1
                ? $"{_cachedRootContext} > "
                : $"{_cachedRootContext} | {current} > ";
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
                        // لا تمسح إذا بدأت عملية جديدة في هذه الأثناء
                        if (token == _currentOperationToken && _contextStack.Count == 0)
                            SafeResetExcel();
                    }
                });
            }, TaskScheduler.Default);
        }

        private void MarshalToUI(Action action)
        {
            if (SynchronizationContext.Current == _uiContext)
                SafeExecute(action);
            else
                _uiContext.Post(_ => SafeExecute(action), null);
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

            // إكسل لا يقبل أكثر من 255 حرفاً في الـ StatusBar
            if (fullText.Length > 250) fullText = fullText.Substring(0, 247) + "...";

            try
            {
                if (!_excelApp.DisplayStatusBar) _excelApp.DisplayStatusBar = true;
                _excelApp.StatusBar = fullText;
            }
            catch { /* Excel is busy (Edit Mode) - Ignore frame */ }
        }

        private void SafeResetExcel()
        {
            try { _excelApp.StatusBar = false; } catch { }
        }

        private bool ShouldSkip()
        {
            // القرار المركزي: لا يظهر الـ UI إلا إذا كانت الأداة في وضع UserAction
            // وأيضاً إذا لم تكن الخدمة في وضع الصمت اليدوي
            return _excelApp == null || _isSilent || _state.Current.Origin != AddinOrigin.UserAction;
        }

        public void Dispose() => Clear();

        // ------------------------------------------------------------------------------------------------
        // NESTED CLASSES
        // ------------------------------------------------------------------------------------------------

        private sealed class StatusScope : IStatusScope
        {
            private readonly StatusBarService _svc;
            private bool _disposed;
            private string _closingMessage;

            public StatusScope(StatusBarService svc) => _svc = svc;
            public void Update(string m) => _svc.SetMessage(m);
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
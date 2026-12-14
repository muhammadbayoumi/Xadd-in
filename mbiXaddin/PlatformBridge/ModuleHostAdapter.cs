// ModuleHostAdapter.cs: host implementation of IModuleHost and IModuleFailureReporter (design 2.2.3, 2.4.2 rule L5, 2.4.4).
// Lives under PlatformBridge/ so no other host folder names mbi.* types (guard G1c).

using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Forms;
using mbi.platform;
using mbi.platform.modules;
using mbiXaddin.Core.Logging;
using mbiXaddin.Infrastructure.UI;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>
    /// Adapts host services to <see cref="IModuleHost"/> and reports <see cref="ModuleRuntime"/> failures
    /// through <see cref="IModuleFailureReporter"/> (design 2.2.3, 2.4.4).
    /// </summary>
    internal sealed class ModuleHostAdapter : IModuleHost, IModuleFailureReporter
    {
        private readonly string _displayName;
        private readonly string _logSource;
        private readonly ILoggerService _logger;
        private readonly HashSet<string> _shownDialogs = new HashSet<string>(StringComparer.Ordinal);
        private ModuleRuntime _runtime;

        public ModuleHostAdapter(
            string moduleId,
            string displayName,
            ILoggerService logger,
            SynchronizationContext uiContext,
            int uiThreadId,
            CancellationToken shutdownToken,
            Version hostVersion)
        {
            if (string.IsNullOrEmpty(moduleId)) throw new ArgumentException("A module id is required.", nameof(moduleId));
            _displayName = string.IsNullOrEmpty(displayName) ? moduleId : displayName;
            _logSource = "Module." + moduleId;
            _logger = logger;

            Log = new ModuleLogAdapter(logger, _logSource);
            Dialogs = new ModuleDialogsAdapter();
            Ui = new UiDispatcherAdapter(uiContext, uiThreadId, logger, _logSource);
            ShutdownToken = shutdownToken;
            HostVersion = hostVersion ?? new Version(0, 0, 0, 0);
        }

        public IModuleLog Log { get; }
        public IDialogs Dialogs { get; }
        public IUiDispatcher Ui { get; }
        public CancellationToken ShutdownToken { get; }
        public Version HostVersion { get; }

        public bool TryGetService<T>(out T service) where T : class
        {
            service = null;
            return false;
        }

        /// <summary>
        /// Links the runtime after construction so the reporter can read <see cref="ModuleRuntime.ModuleVersion"/>
        /// and <see cref="ModuleRuntime.RetryPending"/> without widening <see cref="IModuleFailureReporter"/>.
        /// </summary>
        public void AttachRuntime(ModuleRuntime runtime)
        {
            _runtime = runtime;
        }

        public void Report(string moduleId, string operation, ModuleFailureReason reason, Exception exception)
        {
            string reasonCode = ModuleRuntimeMap.ReasonCode(reason);
            string version = _runtime?.ModuleVersion?.ToString() ?? "unknown";
            string exceptionType = exception != null ? exception.GetType().FullName : "none";

            _logger?.LogError(
                $"Module failure: id={moduleId}, version={version}, operation={operation}, reason={reasonCode}, exception={exceptionType}.",
                exception,
                _logSource);

            string dialogKey = ModuleRuntimeMap.DialogKey(operation, reason, exception);
            if (dialogKey == null) return;

            // First Initialize failure leaves RetryPending true: the next press tries once more with a new instance,
            // and the permanent-failure dialog shows only after the second failure (design 2.4.4).
            if (_runtime != null && _runtime.RetryPending) return;

            if (!_shownDialogs.Add(dialogKey)) return;

            bool isEntryFailure = operation != null &&
                                  operation.StartsWith(ModuleOperations.EntryPrefix, StringComparison.Ordinal);
            string title = _displayName;
            string body = isEntryFailure
                ? $"{_displayName} could not complete that action. You can try again, or restart Excel if the problem persists."
                : $"{_displayName} could not be started in this Excel session. Restart Excel to try again; reinstall the add-in if the problem persists.";

            try
            {
                DialogHelper.ShowError(body, title);
            }
            catch (Exception dialogEx)
            {
                _logger?.LogError("Failed to show module failure dialog.", dialogEx, _logSource);
            }
        }

        private sealed class ModuleLogAdapter : IModuleLog
        {
            private readonly ILoggerService _logger;
            private readonly string _source;

            public ModuleLogAdapter(ILoggerService logger, string source)
            {
                _logger = logger;
                _source = source;
            }

            public void Info(string message) => _logger?.LogInfo(message, _source);
            public void Warning(string message) => _logger?.LogWarning(message, _source);
            public void Error(string message, Exception exception) => _logger?.LogError(message, exception, _source);
        }

        private sealed class ModuleDialogsAdapter : IDialogs
        {
            public void Inform(string title, string message) => DialogHelper.ShowInfo(message, title);
            public void Warn(string title, string message) => DialogHelper.ShowWarning(message, title);
            public void Error(string title, string message) => DialogHelper.ShowError(message, title);
            public bool Confirm(string title, string message, string confirmLabel)
                => DialogHelper.ShowConfirm(message, title) == DialogResult.Yes;
        }

        private sealed class UiDispatcherAdapter : IUiDispatcher
        {
            private readonly SynchronizationContext _uiContext;
            private readonly int _uiThreadId;
            private readonly ILoggerService _logger;
            private readonly string _source;

            public UiDispatcherAdapter(SynchronizationContext uiContext, int uiThreadId, ILoggerService logger, string source)
            {
                _uiContext = uiContext;
                _uiThreadId = uiThreadId;
                _logger = logger;
                _source = source;
            }

            public bool IsUiThread => Thread.CurrentThread.ManagedThreadId == _uiThreadId;

            public void Post(Action action)
            {
                if (action == null) throw new ArgumentNullException(nameof(action));

                if (_uiContext != null)
                {
                    _uiContext.Post(_ => RunSafely(action), null);
                }
                else
                {
                    RunSafely(action);
                }
            }

            private void RunSafely(Action action)
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    _logger?.LogError("Unhandled exception in module UI-dispatched action.", ex, _source);
                }
            }
        }
    }
}

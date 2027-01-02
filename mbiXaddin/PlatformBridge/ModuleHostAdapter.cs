// ModuleHostAdapter.cs: host implementation of IModuleHost and IModuleFailureReporter (design 2.2.3, 2.4.2 rule L5, 2.4.4).
// Lives under PlatformBridge/ so no other host folder names mbi.* types (guard G1c).

using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Forms;
using mbi.platform;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbiXaddin.Core.Logging;
using mbiXaddin.Core.Modules;
using mbiXaddin.Core.UI;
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
        private readonly IReadOnlyDictionary<Type, Func<object>> _services;
        private readonly ModuleFailureDialogGate _dialogs = new ModuleFailureDialogGate();
        private ModuleRuntime _runtime;

        public ModuleHostAdapter(
            string moduleId,
            string displayName,
            ILoggerService logger,
            SynchronizationContext uiContext,
            int uiThreadId,
            CancellationToken shutdownToken,
            Version hostVersion,
            IReadOnlyDictionary<Type, Func<object>> services,
            IShell shell)
        {
            if (string.IsNullOrEmpty(moduleId)) throw new ArgumentException("A module id is required.", nameof(moduleId));
            _displayName = string.IsNullOrEmpty(displayName) ? moduleId : displayName;
            _logSource = "Module." + moduleId;
            _logger = logger;
            _services = services ?? throw new ArgumentNullException(nameof(services));
            Shell = shell ?? throw new ArgumentNullException(nameof(shell));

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

        /// <summary>The module's facade over the one shell host (H1 task 8, #303), named by the catalogue.</summary>
        public IShell Shell { get; }

        /// <summary>
        /// Looks the type up in the map the bridge built (#303). The map is empty in M1, so every call answers false.
        /// </summary>
        public bool TryGetService<T>(out T service) where T : class
        {
            Func<object> factory;
            service = _services.TryGetValue(typeof(T), out factory) ? factory() as T : null;
            return service != null;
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

            // Only the exception's type leaves the machine: its message can hold a path (#127 issuecomment-7541886789).
            _logger?.LogError(
                $"Module failure: id={moduleId}, version={version}, operation={operation}, reason={reasonCode}, exception={exceptionType}.",
                null,
                ModuleRuntimeMap.HostLogSource);

            ModuleFailureDialogKind dialog = _dialogs.Next(operation, _runtime != null && _runtime.RetryPending);
            if (dialog == ModuleFailureDialogKind.None) return;

            ModuleStartFailureCause cause = ModuleRuntimeMap.StartFailureCause(reason);
            try
            {
                DialogHelper.ShowError(
                    ModuleFailureCopy.Body(dialog, cause, _displayName),
                    ModuleFailureCopy.Title(dialog, _displayName));
            }
            catch (Exception dialogEx)
            {
                _logger?.LogError("Failed to show module failure dialog.", dialogEx, ModuleRuntimeMap.HostLogSource);
            }
        }

        internal sealed class ModuleLogAdapter : IModuleLog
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

        internal sealed class ModuleDialogsAdapter : IDialogs
        {
            public void Inform(string title, string message) => DialogHelper.ShowInfo(message, title);
            public void Warn(string title, string message) => DialogHelper.ShowWarning(message, title);
            public void Error(string title, string message) => DialogHelper.ShowError(message, title);
            // The button names the action (SX-367, #778); a bad label throws ArgumentException before any dialog.
            public bool Confirm(string title, string message, string confirmLabel)
                => DialogHelper.ShowConfirmAction(message, title, confirmLabel);
            // Success is the close-only card (#995 part 2e); a destructive confirm reads its action in red (#778 C).
            public void Success(string title, string message) => DialogHelper.ShowSuccess(message, title);
            public bool Confirm(string title, string message, string confirmLabel, mbi.window.core.ButtonEmphasis emphasis)
                => DialogHelper.ShowConfirmAction(message, title, confirmLabel, emphasis == mbi.window.core.ButtonEmphasis.Destructive);

            /// <inheritdoc/>
            public string ChooseFolder(string title) => FolderDialog.Show(title, DialogHelper.GetDialogOwner()?.Handle ?? IntPtr.Zero);

            // The system's save dialog, owned by the window the user pressed in (the mbi window when the press was there),
            // else by Excel (#1315). It asks before it replaces a file; null when cancelled.
            public string SaveFile(string title, string fileName, string filter)
            {
                using (var dialog = new SaveFileDialog
                {
                    Title = title,
                    FileName = fileName,
                    Filter = filter,
                    OverwritePrompt = true,
                    AddExtension = true,
                    RestoreDirectory = true,
                })
                {
                    IWin32Window owner = DialogHelper.GetDialogOwner();
                    DialogResult result = owner == null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
                    return result == DialogResult.OK ? dialog.FileName : null;
                }
            }
        }

        internal sealed class UiDispatcherAdapter : IUiDispatcher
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
                    return;
                }

                // No UI context was captured at start-up, and the bootstrapper logged it.
                // The action runs only on the UI thread.
                bool onUiThread = IsUiThread;
                _logger?.LogError(
                    onUiThread
                        ? "No UI context was captured at start-up; a module's UI action ran at once."
                        : "No UI context was captured at start-up; a module's UI action off the UI thread was dropped.",
                    null,
                    ModuleRuntimeMap.HostLogSource);
                if (onUiThread) RunSafely(action);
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

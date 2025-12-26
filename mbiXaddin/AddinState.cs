using System;
using System.Threading;

namespace mbiXaddin.Core
{
    public enum ExecutionOrigin
    {
        Background = 0,
        UserAction = 1
    }

    /// <summary>
    /// Shared add-in runtime state reference.
    /// Uses AsyncLocal so the origin flows across async/await (and Task.Run via ExecutionContext).
    /// Default is Background to avoid status bar noise during startup/background services.
    /// </summary>
    public static class AddinState
    {
        private static readonly AsyncLocal<ExecutionOrigin> _origin = new AsyncLocal<ExecutionOrigin>();

        /// <summary>Current execution origin for this async flow.</summary>
        public static ExecutionOrigin Origin
        {
            get => _origin.Value == 0 ? ExecutionOrigin.Background : _origin.Value;
            set => _origin.Value = value;
        }

        public static bool IsUserAction => Origin == ExecutionOrigin.UserAction;
        public static bool IsBackground => Origin == ExecutionOrigin.Background;

        public static IDisposable BeginUserAction() => new OriginScope(ExecutionOrigin.UserAction);
        public static IDisposable BeginBackground() => new OriginScope(ExecutionOrigin.Background);

        private sealed class OriginScope : IDisposable
        {
            private readonly ExecutionOrigin _prev;
            private bool _disposed;

            public OriginScope(ExecutionOrigin next)
            {
                _prev = Origin;
                Origin = next;
            }

            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                Origin = _prev;
            }
        }
    }
}

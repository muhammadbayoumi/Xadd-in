// ILoggerService.cs — dependency-light logging contract shared by production and test harnesses.
// Lives in Core.Logging (alongside LogDomain/ILogSink it depends on) so Core consumers depend on a
// Core abstraction, not up into Infrastructure. The concrete LoggerService stays in Infrastructure.

using System;

namespace mbiXaddin.Core.Logging
{
    public interface ILoggerService : IDisposable
    {
        /// <summary>Register an additional destination (e.g. the telemetry funnel). The logger fans
        /// every captured record out to each registered sink. The CALLER owns the sink's lifetime —
        /// pair with <see cref="RemoveSink"/> + Dispose on teardown.</summary>
        void AddSink(ILogSink sink);

        /// <summary>Detach a sink previously added with <see cref="AddSink"/>; no further records
        /// reach it. Does NOT dispose it — the caller does.</summary>
        void RemoveSink(ILogSink sink);

        void LogTrace(string message, string source = null);
        void LogDebug(string message, string source = null);
        void LogInfo(string message, string source = null);
        void LogWarning(string message, string source = null);
        void LogError(string message, Exception ex = null, string source = null);
        void LogCritical(string message, Exception ex = null, string source = null);

        /// <summary>Recent log lines (oldest→newest) to attach as breadcrumbs to an error report.</summary>
        string GetBreadcrumbs();
    }
}

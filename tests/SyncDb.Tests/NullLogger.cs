using System;
using mbiXaddin.Core.Logging;   // ILoggerService + ILogSink now live in Core.Logging

namespace mbiXaddin.SyncDb.Tests
{
    internal sealed class NullLogger : ILoggerService
    {
        public void AddSink(ILogSink sink) { }
        public void RemoveSink(ILogSink sink) { }
        public void LogTrace(string message, string source = null) { }
        public void LogDebug(string message, string source = null) { }
        public void LogInfo(string message, string source = null) { }
        public void LogWarning(string message, string source = null) { }
        public void LogError(string message, Exception ex = null, string source = null) { }
        public void LogCritical(string message, Exception ex = null, string source = null) { }
        public string GetBreadcrumbs() => string.Empty;
        public void Dispose() { }
    }
}

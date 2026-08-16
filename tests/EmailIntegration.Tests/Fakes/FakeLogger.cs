using System;
using System.Collections.Generic;
using mbiXaddin.EmailIntegration.Diagnostics;

namespace EmailIntegration.Tests.Fakes
{
    public sealed class FakeLogger : IEmailIntegrationLogger
    {
        private readonly List<string> _messages = new List<string>();

        public IReadOnlyList<string> Messages => _messages;

        public void LogDebug(string message, string source = null)
            => _messages.Add($"DEBUG|{source}|{message}");

        public void LogInfo(string message, string source = null)
            => _messages.Add($"INFO|{source}|{message}");

        public void LogWarning(string message, string source = null)
            => _messages.Add($"WARN|{source}|{message}");

        public void LogError(string message, Exception ex = null, string source = null)
            => _messages.Add($"ERROR|{source}|{message}|{ex?.Message}");

        public void Flush() { }
    }
}

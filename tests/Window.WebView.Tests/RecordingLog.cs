using System;
using System.Collections.Generic;
using mbi.platform.modules;

namespace Window.WebView.Tests
{
    /// <summary>A log the tests can read.</summary>
    internal sealed class RecordingLog : IModuleLog
    {
        public List<string> Infos { get; } = new List<string>();

        public List<string> Warnings { get; } = new List<string>();

        public List<string> Errors { get; } = new List<string>();

        public void Info(string message) => Infos.Add(message);

        /// <summary>What a warning throws, as a full disk does; null for none.</summary>
        public Exception Refusal { get; set; }

        public void Warning(string message)
        {
            Warnings.Add(message);
            if (Refusal != null) throw Refusal;
        }

        public void Error(string message, Exception exception) => Errors.Add(message + " " + exception.Message);
    }
}

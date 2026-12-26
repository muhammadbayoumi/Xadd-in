using System;
using System.Collections.Generic;
using mbi.platform.modules;

namespace Window.WebView.Tests
{
    internal sealed class RecordingLog : IModuleLog
    {
        public readonly List<string> Infos = new List<string>();
        public readonly List<string> Warnings = new List<string>();
        public readonly List<string> Errors = new List<string>();

        public void Info(string message) => Infos.Add(message);

        public void Warning(string message) => Warnings.Add(message);

        public void Error(string message, Exception exception) => Errors.Add(message + " " + exception.Message);
    }
}

using System;
using System.IO;
using mbi.platform.modules;

namespace mbi.gallery
{
    /// <summary>The web window's log as a text file, one line for each message, for the report of a test that failed.</summary>
    internal sealed class FileLog : IModuleLog
    {
        private readonly string _path;

        public FileLog(string path)
        {
            _path = path;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
        }

        public void Info(string message) => Write("Info", message);

        public void Warning(string message) => Write("Warning", message);

        public void Error(string message, Exception exception) => Write("Error", message + " " + exception);

        private void Write(string kind, string message) =>
            File.AppendAllText(_path, DateTime.Now.ToString("s") + " " + kind + ": " + message + Environment.NewLine);
    }
}

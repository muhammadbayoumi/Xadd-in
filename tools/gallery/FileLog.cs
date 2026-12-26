using System;
using System.IO;
using mbi.platform.modules;

namespace mbi.gallery
{
    /// <summary>The web window's log as a text file, one line for each message, for the report of a test that failed. A line that cannot be written is left out: the window goes on.</summary>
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

        private void Write(string kind, string message)
        {
            // An exception's text has a line for each step of its stack; here it is one line with the message.
            string line = DateTime.Now.ToString("s") + " " + kind + ": " + message.Replace("\r\n", " ").Replace('\n', ' ');
            try
            {
                File.AppendAllText(_path, line + Environment.NewLine);
            }
            catch (Exception problem) when (problem is IOException || problem is UnauthorizedAccessException)
            {
                // The page's browser logs before it asks to be brought back, so a log that throws would leave the window empty.
                System.Diagnostics.Trace.WriteLine(line);
            }
        }
    }
}

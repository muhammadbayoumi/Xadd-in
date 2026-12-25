using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;

[assembly: AssemblyTitle("MbiWebWindowTest")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: ComVisible(false)]

namespace MbiWebWindowTest
{
    /// <summary>Test-only: writes what happened, and the window's state, where the driver outside Excel reads it.</summary>
    internal static class TestLog
    {
        internal static readonly string Dir = Path.GetDirectoryName(new Uri(Assembly.GetExecutingAssembly().CodeBase).LocalPath);
        internal static readonly string Out = Path.GetFullPath(Path.Combine(Dir, @"..\..\..\out"));
        private static readonly string Mine = Path.Combine(Out, Process.GetCurrentProcess().Id.ToString());
        internal static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        private static readonly object Gate = new object();

        internal static long Now => Stopwatch.GetTimestamp() * 1000 / Stopwatch.Frequency;

        internal static void Write(string kind, object data = null)
        {
            try
            {
                lock (Gate)
                {
                    Directory.CreateDirectory(Mine);
                    File.AppendAllText(Path.Combine(Mine, "events.log"), Now + "\t" + kind + "\t" + Json.Serialize(data) + "\n", new UTF8Encoding(false));
                }
            }
            catch (IOException) { }
        }

        internal static void State(object state)
        {
            try
            {
                Directory.CreateDirectory(Mine);
                string path = Path.Combine(Mine, "state.json"), temp = path + ".new";
                File.WriteAllText(temp, Json.Serialize(state), new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
            }
            catch (IOException) { }
        }

        /// <summary>Settings the driver leaves for one check, such as the browser arguments of WebView2Feedback #5770.</summary>
        internal static Dictionary<string, object> Hooks()
        {
            try
            {
                string path = Path.Combine(Out, "hooks.json");
                if (File.Exists(path)) return Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(path));
            }
            catch (IOException) { }
            return new Dictionary<string, object>();
        }
    }

    internal static class Native
    {
        internal const int ShowMinNoActive = 7, Restore = 9, ShowNoActivate = 4;
        [DllImport("user32.dll")] internal static extern bool ShowWindow(IntPtr window, int how);
        [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr window);
    }
}

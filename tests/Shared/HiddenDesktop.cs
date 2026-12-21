using System;
using System.Runtime.InteropServices;
using System.Text;

namespace mbi.testing
{
    /// <summary>
    /// The owner's no-window rule (#879, #898, #1316): a run that opens windows (the WinForms test projects, the gallery's
    /// capture and budget) runs on a desktop of its own, never on the interactive one the owner sees. Before #1316 the
    /// hidden desktop was only a habit of the runner script, so a plain <c>dotnet test</c> fell back to the owner's
    /// screen. Now such a run asks <see cref="Refusal(string)"/> first and refuses to start when the answer is not null.
    ///
    /// Linked into the gallery (C# 7.3, its own level) and into each WinForms test project, with
    /// HiddenDesktopFramework.cs; Gallery.Tests checks every WinForms test project carries it.
    /// </summary>
    public static class HiddenDesktop
    {
        /// <summary>The script that starts a program on a desktop of its own, as a path from the repository root.</summary>
        public const string Runner = @"docs\platform\pages\2026-12-18-window-audit\hidden-run.ps1";

        private const string InteractiveStation = "WinSta0";
        private const string InteractiveDesktop = "Default";
        private const int UoiName = 2;

        /// <summary>Null when this process may open windows; otherwise why it may not, and how to run it instead.</summary>
        public static string Refusal(string what)
        {
            return Refusal(what, CurrentStation(), CurrentDesktop(), Environment.GetEnvironmentVariable);
        }

        /// <summary>
        /// The decision, on a window station and desktop name and an environment reader. The owner's screen is
        /// WinSta0\Default; any other desktop of WinSta0 (the runner's mbi-capture-*) or another window station (a
        /// service's) shows nothing there. A GitHub-hosted runner is a machine of its own, so CI is let through, but
        /// only when both GITHUB_ACTIONS and RUNNER_ENVIRONMENT say so: the release runners are self-hosted on the
        /// owner's machines. A name that cannot be read is refused: the guard fails closed.
        /// </summary>
        public static string Refusal(string what, string station, string desktop, Func<string, string> environment)
        {
            if (string.Equals(environment("GITHUB_ACTIONS"), "true", StringComparison.OrdinalIgnoreCase)
                && string.Equals(environment("RUNNER_ENVIRONMENT"), "github-hosted", StringComparison.OrdinalIgnoreCase))
                return null;

            string howTo = $" Run it on a hidden desktop instead: powershell -File {Runner} -Exe <full path of dotnet.exe or mbi.gallery.exe> -Arguments \"<its arguments>\" (#879, #1316).";

            if (string.IsNullOrEmpty(station) || string.IsNullOrEmpty(desktop))
                return $"{what} refused: could not read the desktop this process runs on, so it may be the owner's screen.{howTo}";

            if (string.Equals(station, InteractiveStation, StringComparison.OrdinalIgnoreCase)
                && string.Equals(desktop, InteractiveDesktop, StringComparison.OrdinalIgnoreCase))
                return $"{what} refused: this process runs on the interactive desktop ({InteractiveStation}\\{InteractiveDesktop}), where its windows would show on the owner's screen.{howTo}";

            return null;
        }

        /// <summary>This process's window station, such as WinSta0; null when Windows does not say.</summary>
        public static string CurrentStation()
        {
            return NameOf(GetProcessWindowStation());
        }

        /// <summary>The desktop this thread's windows open on, such as Default; null when Windows does not say.</summary>
        public static string CurrentDesktop()
        {
            return NameOf(GetThreadDesktop(GetCurrentThreadId()));
        }

        private static string NameOf(IntPtr handle)
        {
            if (handle == IntPtr.Zero) return null;
            var buffer = new byte[1024];
            if (!GetUserObjectInformationW(handle, UoiName, buffer, buffer.Length, out int needed)) return null;
            string name = Encoding.Unicode.GetString(buffer, 0, Math.Min(needed, buffer.Length)).TrimEnd('\0');
            return name.Length == 0 ? null : name;
        }

        // The station and desktop handles these return are not to be closed (Windows' documentation of both calls).
        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr GetProcessWindowStation();

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr GetThreadDesktop(uint threadId);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetUserObjectInformationW(IntPtr handle, int index, [Out] byte[] info, int length, out int needed);
    }
}

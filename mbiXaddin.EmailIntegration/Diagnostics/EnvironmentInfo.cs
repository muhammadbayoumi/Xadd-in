using System.Diagnostics;
using System.IO;

namespace mbiXaddin.EmailIntegration.Diagnostics
{
    /// <summary>
    /// Production implementation of <see cref="IEnvironmentInfo"/>.
    /// </summary>
    public sealed class EnvironmentInfo : IEnvironmentInfo
    {
        public int ProcessorCount => System.Environment.ProcessorCount;

        public long SystemDriveTotalSize
        {
            get
            {
                try
                {
                    var drive = new DriveInfo(Path.GetPathRoot(System.Environment.SystemDirectory));
                    return drive.TotalSize;
                }
                catch { return long.MaxValue; }
            }
        }

        public bool IsProcessRunning(string processName)
        {
            try { return Process.GetProcessesByName(processName).Length > 0; }
            catch { return false; }
        }
    }
}

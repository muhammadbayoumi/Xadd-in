using System;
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
                catch (Exception ex)
                {
                    Trace.WriteLine($"[EnvironmentInfo] Failed to read system drive size: {ex}");
                    return long.MaxValue;
                }
            }
        }

        public bool IsProcessRunning(string processName)
        {
            try { return Process.GetProcessesByName(processName).Length > 0; }
            catch (Exception ex)
            {
                Trace.WriteLine($"[EnvironmentInfo] Failed to query process '{processName}': {ex}");
                return false;
            }
        }
    }
}

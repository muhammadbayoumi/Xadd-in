using System.Collections.Generic;
using mbiXaddin.EmailIntegration.Diagnostics;

namespace EmailIntegration.Tests.Fakes
{
    public sealed class FakeEnvironmentInfo : IEnvironmentInfo
    {
        public int ProcessorCount { get; set; } = 8;
        public long SystemDriveTotalSize { get; set; } = long.MaxValue;
        public List<string> RunningProcesses { get; } = new List<string>();

        public bool IsProcessRunning(string processName)
            => RunningProcesses.Contains(processName);
    }
}

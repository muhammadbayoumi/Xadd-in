namespace mbiXaddin.EmailIntegration.Diagnostics
{
    /// <summary>
    /// Abstracts environment facts so the sandbox detector can be tested without touching the
    /// real machine.
    /// </summary>
    public interface IEnvironmentInfo
    {
        int ProcessorCount { get; }
        long SystemDriveTotalSize { get; }
        bool IsProcessRunning(string processName);
    }
}

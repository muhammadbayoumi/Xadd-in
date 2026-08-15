namespace mbiXaddin.EmailIntegration.Worker
{
    /// <summary>
    /// The result returned to the host after the worker process has exited or timed out.
    /// </summary>
    public sealed class WorkerResult
    {
        public string Status { get; set; }
        public int Records { get; set; }
        public string Error { get; set; }
        public bool TimedOut { get; set; }
    }
}

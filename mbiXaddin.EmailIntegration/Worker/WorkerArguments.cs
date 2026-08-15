using System;
using System.IO;

namespace mbiXaddin.EmailIntegration.Worker
{
    /// <summary>
    /// Command-line arguments consumed by the out-of-process EmailIntegration worker.
    /// </summary>
    public sealed class WorkerArguments
    {
        public string DatabasePath { get; set; }
        public string SettingsJson { get; set; }
        public string StatusPath { get; set; }
        public string RouteKey { get; set; }
        public int TimeoutSeconds { get; set; } = 300;

        public static WorkerArguments Parse(string[] args)
        {
            var result = new WorkerArguments();
            for (int i = 0; i < args.Length - 1; i++)
            {
                switch (args[i].ToLowerInvariant())
                {
                    case "--databasepath":
                        result.DatabasePath = args[++i];
                        break;
                    case "--settings":
                        result.SettingsJson = args[++i];
                        break;
                    case "--statuspath":
                        result.StatusPath = args[++i];
                        break;
                    case "--route":
                        result.RouteKey = args[++i];
                        break;
                    case "--timeoutseconds":
                        if (int.TryParse(args[++i], out int timeout))
                            result.TimeoutSeconds = timeout;
                        break;
                }
            }
            return result;
        }

        public bool IsValid()
        {
            return !string.IsNullOrWhiteSpace(DatabasePath) &&
                   !string.IsNullOrWhiteSpace(StatusPath);
        }

        public string GetWorkerLogPath()
        {
            string dir = Path.GetDirectoryName(StatusPath);
            return Path.Combine(dir ?? Path.GetTempPath(), $"worker_{Guid.NewGuid():N}.log");
        }
    }
}

using System;
using System.Diagnostics;
using Newtonsoft.Json;

namespace mbiXaddin.EmailIntegration.Worker
{
    /// <summary>
    /// Final status written by the out-of-process worker to a shared status file.
    /// The host reads this file to determine whether the harvest succeeded, failed, or timed out.
    /// </summary>
    public sealed class WorkerStatus
    {
        [JsonProperty("status")]
        public string Status { get; set; }

        [JsonProperty("records")]
        public int Records { get; set; }

        [JsonProperty("error")]
        public string Error { get; set; }

        public static WorkerStatus Succeeded(int records)
            => new WorkerStatus { Status = "Succeeded", Records = records };

        public static WorkerStatus Failed(string error)
            => new WorkerStatus { Status = "Failed", Error = error };

        public static WorkerStatus TimedOut()
            => new WorkerStatus { Status = "TimedOut", Records = 0 };

        public string ToJson()
            => JsonConvert.SerializeObject(this, Formatting.None);

        public static WorkerStatus FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try { return JsonConvert.DeserializeObject<WorkerStatus>(json); }
            catch (Exception ex)
            {
                Trace.WriteLine($"[WorkerStatus] Failed to parse status JSON: {ex.Message}");
                return null;
            }
        }
    }
}

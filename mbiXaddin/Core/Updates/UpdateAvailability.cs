// UpdateAvailability.cs — immutable carrier for a resolved "update available" result, passed to
// IAddinState.SetUpdateResult so the state is set from named properties instead of a positional
// argument list (review decision 8A — a bool buried among four strings was easy to mis-order).

namespace mbiXaddin.Core.Updates
{
    /// <summary>Immutable description of an available update, handed to the state on a positive check.</summary>
    public sealed class UpdateAvailability
    {
        public string Version { get; }
        public string DownloadUrl { get; }
        public string Notes { get; }
        public string Sha256 { get; }
        public bool IsRequired { get; }

        public UpdateAvailability(string version, string downloadUrl, string notes, string sha256, bool isRequired)
        {
            Version = version;
            DownloadUrl = downloadUrl;
            Notes = notes;
            Sha256 = sha256;
            IsRequired = isRequired;
        }
    }
}

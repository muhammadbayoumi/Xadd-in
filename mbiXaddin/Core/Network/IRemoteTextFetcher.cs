using System.Threading;
using System.Threading.Tasks;

namespace mbiXaddin.Core.Network
{
    /// <summary>
    /// The single network capability Core needs: fetch a URL's response body as text (e.g. the license
    /// plans JSON). A narrow, Core-owned abstraction (ISP) so Core stays free of the Infrastructure HTTP
    /// stack and its UI/status types — this closes the last Core→Infrastructure dependency leak
    /// (LicensePlanCatalog.RefreshFromRemoteAsync). The Infrastructure HttpClientService is the sole
    /// implementation; it maps this onto its full DownloadStringAsync.
    /// </summary>
    public interface IRemoteTextFetcher
    {
        Task<string> DownloadStringAsync(string url, CancellationToken ct = default);
    }
}

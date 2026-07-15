namespace mbiXaddin.Infrastructure.Engines
{
    /// <summary>
    /// The single <see cref="DownloadEngine"/> capability the reconciliation engine needs: delete a
    /// library entity's downloaded files from disk when a license downgrade purges it. Extracted as a
    /// narrow seam (ISP) so the reconciliation engine does not depend on the whole DownloadEngine (HTTP
    /// transport, staging, etc.) and the license-purge path can be verified with a recording double.
    /// DownloadEngine is the sole production implementation.
    /// </summary>
    internal interface ILibraryFileCleaner
    {
        void DeleteLibraryFiles(string libraryDisplayName);
    }
}

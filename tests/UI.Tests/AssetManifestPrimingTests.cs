using mbiXaddin.Core.Assets;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// Priming from disk must never overwrite a manifest that is already live.
    ///
    /// <para>
    /// <c>AssetService.InitializeAsync</c> read the local manifest file and did
    /// <c>lock (_lock) _manifest = parsed;</c> unconditionally. It is called fire-and-forget from the
    /// bootstrapper (the ContinueWith there observes faults; it is not a join), so on a slow disk it can
    /// land AFTER the network sync has already installed a newer manifest — and then quietly replace it.
    /// The user sees a previous version's file list, with nothing logged and nothing failed.
    /// </para>
    /// <para>
    /// The rule is not "install the newer one": <c>Version</c> is a free-form string ("7Aug2026-b")
    /// compared only for equality, so there is no ordering to appeal to, and inventing one would decide
    /// wrongly the first time the format changed. The real invariant is narrower and always true —
    /// priming is what you do when nothing is loaded yet.
    /// </para>
    /// </summary>
    public class AssetManifestPrimingTests
    {
        private static AssetManifest M(string version) => new AssetManifest { Version = version };

        [Fact]
        public void A_manifest_from_disk_is_installed_when_nothing_is_loaded()
        {
            Assert.True(AssetManifestPolicy.ShouldPrimeFromDisk(current: null, fromDisk: M("v1")));
        }

        [Fact]
        public void A_manifest_from_disk_never_replaces_one_already_loaded()
        {
            // The race, stated: the network sync installed v2 while the disk read was still in flight.
            Assert.False(AssetManifestPolicy.ShouldPrimeFromDisk(current: M("v2"), fromDisk: M("v1")));
        }

        [Fact]
        public void Not_even_an_identical_version_is_re_installed()
        {
            // Replacing like with like looks harmless but swaps the object a reader may be holding, for
            // no gain whatsoever. "Already loaded" is the whole test.
            Assert.False(AssetManifestPolicy.ShouldPrimeFromDisk(current: M("v1"), fromDisk: M("v1")));
        }

        [Fact]
        public void A_manifest_that_looks_newer_is_still_refused()
        {
            // The tempting mistake. Version is a free-form string, so "v9" is not knowably newer than
            // "v2" — and even if it were, a file on disk cannot be fresher than what the network just
            // installed AND wrote to that same file.
            Assert.False(AssetManifestPolicy.ShouldPrimeFromDisk(current: M("v2"), fromDisk: M("v9")));
        }

        [Fact]
        public void Nothing_on_disk_is_never_installed()
        {
            Assert.False(AssetManifestPolicy.ShouldPrimeFromDisk(current: null, fromDisk: null));
            Assert.False(AssetManifestPolicy.ShouldPrimeFromDisk(current: M("v1"), fromDisk: null));
        }
    }
}

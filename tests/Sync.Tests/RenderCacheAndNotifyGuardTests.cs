using System;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// Three invariants that live in files no test project compiled when these guards were written —
    /// IconService carries GDI+, and AddinState is the state root — and that every one of them fails
    /// SILENTLY. UI.Tests links AddinState.cs since M1 part (b1), so its guard here could become a
    /// direct test (#305).
    ///
    /// <para>
    /// Silence is why they are guarded at all. A dropped DPI stamp shows nothing at 100% scaling and
    /// inflates every icon at 150%, starting from the SECOND session. A shared temp file costs a render,
    /// never an error. A subscriber list captured too early loses an event with no trace anywhere. None
    /// of the three would fail a build, a test, or a log scan.
    /// </para>
    /// </summary>
    public class RenderCacheAndNotifyGuardTests
    {
        private static string IconService()
            => SourceTextGuard.Dense(
                SourceTextGuard.ReadScrubbed("mbiXaddin", "Infrastructure", "Icon", "IconService.cs"));

        private static string AddinState()
            => SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed("mbiXaddin", "Core", "AddinState.cs"));

        [Fact]
        public void AnAdoptedRenderIsRestampedWithTheDisplayScale()
        {
            // ResizeImage stamps every master with 96 * _dpiScale so a 32px logical icon rendered at 48
            // real pixels still reports 32. PNG round-trips the pixels and not the stamp — GDI+ hands
            // every decode back at 96 dpi — so an adopted master would claim to BE 48 logical px. The
            // ribbon would then draw session one correctly and every later session oversized, on any
            // scaled display. Dormant at 100%, which is exactly how it would ship unnoticed.
            string code = IconService();

            int adopt = code.IndexOf("ImageTryLoadRendered(", StringComparison.Ordinal);
            Assert.True(adopt >= 0, "TryLoadRendered is gone — this guard no longer knows what it protects.");

            // The next SetResolution after that method opens must be inside it: the method is short and
            // nothing else stands between it and its own restamp.
            int restamp = code.IndexOf("master.SetResolution(", adopt, StringComparison.Ordinal);
            Assert.True(restamp >= 0,
                "TryLoadRendered no longer restores the DPI stamp on an adopted render, so every cached " +
                "icon comes back at 96 dpi and is drawn oversized on any display scaled above 100%.");
        }

        [Fact]
        public void TheAdoptedImageIsNotLeaked()
        {
            // The decode used to be `new Bitmap(Image.FromStream(ms))` — the inner Image was never
            // disposed, one leaked GDI+ handle per adopted master, ~123 of them in a warm session.
            Assert.True(
                IconService().IndexOf("newBitmap(Image.FromStream(", StringComparison.Ordinal) < 0,
                "The render-cache decode wraps Image.FromStream directly again, so the intermediate " +
                "Image is never disposed — one leaked GDI+ handle for every icon adopted from disk.");
        }

        [Fact]
        public void TheRenderCacheTempNameIsUniquePerWrite()
        {
            // Two Excel instances warm into the SAME version folder. On one fixed ".tmp" name they write
            // the same file and race the Delete/Move pair, so one saves a half-written PNG over the
            // other's finished one, or throws and loses the render outright. Never a wrong icon — a bad
            // file is discarded on read — but it defeats the cache exactly when two workbooks are open.
            string code = IconService();

            Assert.True(
                code.IndexOf("Guid.NewGuid()", StringComparison.Ordinal) >= 0,
                "TrySaveRendered is back on a fixed temp name, so two Excel instances collide on it.");

            Assert.True(
                code.IndexOf("stringtemp=path+\".tmp\"", StringComparison.Ordinal) < 0,
                "The fixed \".tmp\" name is back.");
        }

        [Fact]
        public void TheStateNotifierReadsItsSubscribersAtDeliveryTime()
        {
            // Notify used to capture `Changed` BEFORE posting to the UI thread, so every subscriber that
            // arrived in the gap was dropped. During startup that gap is real work — the ribbon
            // subscribes partway through its own initialization while the boot lanes are publishing — and
            // a state raised microseconds earlier reached it never, with no replay path.
            string code = AddinState();

            int post = code.IndexOf("_uiContext.Post(", StringComparison.Ordinal);
            Assert.True(post >= 0, "Notify no longer posts to the UI context.");

            int readInside = code.IndexOf("varhandlerNow=Changed", post, StringComparison.Ordinal);
            Assert.True(readInside >= 0,
                "The subscriber list is not read inside the posted callback any more. Captured before " +
                "the Post, it silently drops anyone who subscribes in between — which during startup is " +
                "the ribbon itself.");
        }
    }
}

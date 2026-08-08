using System;
using mbiXaddin.Core.Assets;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// The two dates the reference-files list shows. The whole point of these tests is the ASYMMETRY
    /// between them, which is a truthfulness rule rather than a technical one: one date can be known
    /// for certain and the other cannot.
    /// </summary>
    public class AssetHistoryTests
    {
        private static readonly DateTime Day1 = new DateTime(2026, 08, 01, 10, 0, 0, DateTimeKind.Utc);
        private static readonly DateTime Day2 = new DateTime(2026, 08, 05, 10, 0, 0, DateTimeKind.Utc);
        private static readonly DateTime Day3 = new DateTime(2026, 08, 09, 10, 0, 0, DateTimeKind.Utc);

        [Fact]
        public void A_file_already_on_disk_has_no_first_seen_date()
        {
            // THE rule. A file that was here before this feature shipped was never observed arriving,
            // and neither the manifest nor the filesystem can supply the date: a download overwrites
            // LastWriteTime, and Windows sometimes inherits CreationTime when a file is replaced by the
            // same name — it would report a date that is confidently wrong. A blank that is true beats
            // a number that looks right.
            var h = new AssetHistory();
            h.Record("countries/iso.json", downloaded: false, nowUtc: Day1);

            Assert.Null(h.For("countries/iso.json").FirstSeenUtc);
            Assert.Equal("—", AssetHistory.Format(h.For("countries/iso.json").FirstSeenUtc));
        }

        [Fact]
        public void But_it_is_confirmed_immediately_because_the_check_is_happening_now()
        {
            // "Last confirmed" has no such problem: a check running at this moment is a fact.
            var h = new AssetHistory();
            h.Record("countries/iso.json", downloaded: false, nowUtc: Day1);

            Assert.Equal(Day1, h.For("countries/iso.json").LastConfirmedUtc);
        }

        [Fact]
        public void A_download_records_the_first_arrival()
        {
            var h = new AssetHistory();
            h.Record("countries/iso.json", downloaded: true, nowUtc: Day1);

            Assert.Equal(Day1, h.For("countries/iso.json").FirstSeenUtc);
            Assert.Equal(Day1, h.For("countries/iso.json").LastConfirmedUtc);
        }

        [Fact]
        public void A_later_redownload_is_a_new_version_not_a_new_arrival()
        {
            // Re-downloading is how a file gets a NEW VERSION, not how it first appears. Moving the date
            // would erase the one fact the column exists to carry.
            var h = new AssetHistory();
            h.Record("countries/iso.json", downloaded: true, nowUtc: Day1);
            h.Record("countries/iso.json", downloaded: true, nowUtc: Day3);

            Assert.Equal(Day1, h.For("countries/iso.json").FirstSeenUtc);
            Assert.Equal(Day3, h.For("countries/iso.json").LastConfirmedUtc);
        }

        [Fact]
        public void An_existing_file_gains_a_first_seen_date_the_day_it_is_finally_downloaded()
        {
            // The blank is temporary, not permanent: the column fills itself in as files are refreshed.
            var h = new AssetHistory();
            h.Record("countries/iso.json", downloaded: false, nowUtc: Day1);
            h.Record("countries/iso.json", downloaded: false, nowUtc: Day2);
            h.Record("countries/iso.json", downloaded: true, nowUtc: Day3);

            Assert.Equal(Day3, h.For("countries/iso.json").FirstSeenUtc);
        }

        [Fact]
        public void Every_check_moves_last_confirmed_forward()
        {
            var h = new AssetHistory();
            h.Record("a.json", downloaded: false, nowUtc: Day1);
            h.Record("a.json", downloaded: false, nowUtc: Day2);

            Assert.Equal(Day2, h.For("a.json").LastConfirmedUtc);
        }

        [Fact]
        public void An_unknown_file_reads_as_two_blanks_rather_than_throwing()
        {
            var entry = new AssetHistory().For("never/seen.json");

            Assert.Null(entry.FirstSeenUtc);
            Assert.Null(entry.LastConfirmedUtc);
        }

        [Fact]
        public void File_names_are_matched_case_insensitively()
        {
            var h = new AssetHistory();
            h.Record("Countries/ISO.json", downloaded: true, nowUtc: Day1);

            Assert.Equal(Day1, h.For("countries/iso.json").FirstSeenUtc);
        }

        // ── Pruning ──

        [Fact]
        public void Files_the_manifest_dropped_are_forgotten()
        {
            var h = new AssetHistory();
            h.Record("keep.json", downloaded: true, nowUtc: Day1);
            h.Record("gone.json", downloaded: true, nowUtc: Day1);

            h.Prune(new[] { "keep.json" });

            Assert.True(h.Files.ContainsKey("keep.json"));
            Assert.False(h.Files.ContainsKey("gone.json"));
        }

        [Fact]
        public void An_empty_live_set_prunes_nothing()
        {
            // An empty manifest is a failed read, not an announcement that the product has no assets.
            // Treating it as the latter would erase every date on one bad response.
            var h = new AssetHistory();
            h.Record("keep.json", downloaded: true, nowUtc: Day1);

            h.Prune(new string[0]);
            h.Prune(null);

            Assert.True(h.Files.ContainsKey("keep.json"));
        }

        // ── Display ──

        [Fact]
        public void A_known_date_renders_as_a_local_day()
        {
            Assert.Equal(
                Day1.ToLocalTime().ToString("dd MMM yyyy", System.Globalization.CultureInfo.InvariantCulture),
                AssetHistory.Format(Day1));
        }

        [Fact]
        public void The_month_name_does_not_follow_the_machine_culture()
        {
            // The dialog is English; a machine set to ar-SA must not render "أغسطس" into an otherwise
            // English column. This repo has shipped a culture bug on machine-formatted data before.
            var prev = System.Threading.Thread.CurrentThread.CurrentCulture;
            try
            {
                System.Threading.Thread.CurrentThread.CurrentCulture =
                    new System.Globalization.CultureInfo("ar-SA");

                Assert.Contains("Aug", AssetHistory.Format(Day1));
            }
            finally
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = prev;
            }
        }
    }
}

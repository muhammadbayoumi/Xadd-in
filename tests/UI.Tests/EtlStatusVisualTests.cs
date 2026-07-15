using mbiXaddin.UI.TaskPane.Views.EtlInspector;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// Pins EtlStyles.StatusBadge / EntityStatusDot / EntityStatusIcon (Q2). Three parallel switches over
    /// the sync-status token set were collapsed into one status→visual map; these assertions lock the
    /// output byte-for-byte to the pre-refactor behaviour (badge class+text, dot colour, icon HTML,
    /// case-insensitivity, the null==never-synced rule, and the inactive/unknown fallbacks).
    /// </summary>
    public class EtlStatusVisualTests
    {
        [Theory]
        [InlineData("SYNCED",         "ok",     "SYNCED",  "green")]
        [InlineData("SCHEMA_REBUILT", "warn",   "REBUILT", "gray")]
        [InlineData("SCHEMA_CREATED", "info",   "NEW",     "gray")]
        [InlineData("TEASER",         "teaser", "TEASER",  "gray")]
        [InlineData("NEVER_SYNCED",   "skip",   "NEVER",   "blue")]
        [InlineData("PARTIAL",        "warn",   "PARTIAL", "amber")]
        [InlineData("FAILED",         "err",    "FAILED",  "red")]
        public void KnownStatus_BadgeAndDot_MatchTable(string status, string badgeClass, string badgeText, string dotColor)
        {
            Assert.Equal(EtlStyles.Badge(badgeClass, badgeText), EtlStyles.StatusBadge(status));
            Assert.Equal(EtlStyles.Dot(dotColor), EtlStyles.EntityStatusDot(status, isActive: true));
        }

        [Theory]
        [InlineData("SYNCED",         "<span style='color:#107C10'>&#9679;</span>")]
        [InlineData("PARTIAL",        "<span style='color:#FFB900'>&#9679;</span>")]
        [InlineData("FAILED",         "<span style='color:#D13438'>&#9679;</span>")]
        [InlineData("TEASER",         "<span style='color:#A0A0A0'>&#9679;</span>")]
        [InlineData("NEVER_SYNCED",   "<span style='color:#0078D4'>&#9675;</span>")]
        [InlineData("SCHEMA_REBUILT", "&#9679;")]  // schema states fall to the neutral bullet (as before)
        [InlineData("SCHEMA_CREATED", "&#9679;")]
        public void KnownStatus_Icon_MatchesTable(string status, string expectedIcon)
            => Assert.Equal(expectedIcon, EtlStyles.EntityStatusIcon(status, isActive: true));

        [Fact]
        public void StatusMatch_IsCaseInsensitive()
        {
            Assert.Equal(EtlStyles.StatusBadge("SYNCED"), EtlStyles.StatusBadge("synced"));
            Assert.Equal(EtlStyles.EntityStatusDot("FAILED", true), EtlStyles.EntityStatusDot("failed", true));
        }

        [Fact]
        public void NullStatus_ReadsAsNeverSynced_ForDotAndIcon()
        {
            Assert.Equal(EtlStyles.Dot("blue"), EtlStyles.EntityStatusDot(null, isActive: true));
            Assert.Equal("<span style='color:#0078D4'>&#9675;</span>", EtlStyles.EntityStatusIcon(null, isActive: true));
        }

        [Fact]
        public void NullStatus_Badge_ReadsAsUnknown()
            => Assert.Equal(EtlStyles.Badge("skip", "UNKNOWN"), EtlStyles.StatusBadge(null));

        [Fact]
        public void UnknownStatus_FallsBackToRawTokenBadge_GrayDot_NeutralIcon()
        {
            Assert.Equal(EtlStyles.Badge("skip", "WEIRD"), EtlStyles.StatusBadge("WEIRD"));
            Assert.Equal(EtlStyles.Dot("gray"), EtlStyles.EntityStatusDot("WEIRD", isActive: true));
            Assert.Equal("&#9679;", EtlStyles.EntityStatusIcon("WEIRD", isActive: true));
        }

        [Fact]
        public void Inactive_AlwaysGrayDot_AndHollowIcon_RegardlessOfStatus()
        {
            Assert.Equal(EtlStyles.Dot("gray"), EtlStyles.EntityStatusDot("SYNCED", isActive: false));
            Assert.Equal("&#9675;", EtlStyles.EntityStatusIcon("SYNCED", isActive: false));
        }
    }
}

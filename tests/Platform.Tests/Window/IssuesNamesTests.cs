using System;
using System.Drawing;
using mbi.platform;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.window.core;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// What a screen reader hears of the Issues tab and its rows (#1438, round 1 of its review, -7958330322): the tab's
    /// name says what its number counts, and a row says its kind once.
    /// </summary>
    public class IssuesNamesTests
    {
        private static readonly WindowTheme Light = WindowTheme.From(PackRegistry.ClayLight);

        private static string NameOfTab(string title, int? count, string words)
        {
            using (var font = new Font("Segoe UI", 12, GraphicsUnit.Pixel))
            using (var button = new TabButton(title, count, words, () => Light, () => 96, () => font))
                return button.AccessibleName;
        }

        private static Finding Found(Severity severity, string title) =>
            new Finding("Z-02", severity, title, null, "piles", new[] { TableEntities.Row("piles", "A-01") }, null, null);

        [Fact]
        public void The_tab_says_its_count_in_the_words_it_is_given_else_its_number_and_nothing_without_one()
        {
            Assert.Equal("Issues, 1 error · 2 warnings", NameOfTab("Issues", 3, "1 error · 2 warnings"));
            Assert.Equal("Issues, 3", NameOfTab("Issues", 3, null));
            Assert.Equal("Issues", NameOfTab("Issues", null, null));
        }

        [Fact]
        public void A_row_says_its_kind_once()
        {
            // The checks' own titles name their kind: the title alone.
            Assert.Equal("Z-02 Error (type P4, role longitudinal)", FindingsList.NameOf(Found(Severity.Error, "Z-02 Error (type P4, role longitudinal)")));
            Assert.Equal("P-03 Info (type P4)", FindingsList.NameOf(Found(Severity.Info, "P-03 Info (type P4)")));
            // Words of their own do not: the kind first, as the sign is seen first.
            Assert.Equal("Info: Bar P1-04 adds only 500 mm.", FindingsList.NameOf(Found(Severity.Info, "Bar P1-04 adds only 500 mm.")));
            // A longer word that holds the kind's is not the kind.
            Assert.Equal("Warning: Warnings were found.", FindingsList.NameOf(Found(Severity.Warning, "Warnings were found.")));
        }
    }
}

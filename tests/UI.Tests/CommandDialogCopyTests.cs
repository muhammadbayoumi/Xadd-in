using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// The five commands used to answer the same event five different ways. These pin the shared
    /// vocabulary that replaced that — the copy IS the product here, so it is tested like product code.
    ///
    /// Voice, as the owner specified it: professional, the register Windows Update and Android System
    /// Update use. Short sentence-case titles that state the outcome; factual second-person bodies; no
    /// exclamation marks, no apology, no mention of what the code did.
    /// </summary>
    public class CommandDialogCopyTests
    {
        // ── One event, one answer ────────────────────────────────────────────────────────────────

        [Fact]
        public void Offline_is_the_same_title_and_tone_whatever_the_button()
        {
            // The defect: three yellow warnings titled "Connection Offline" with three different
            // sentences, one RED error titled "Connection Failed", and one button that said nothing.
            var five = new[]
            {
                CommandDialogCopy.Offline("check for updates"),
                CommandDialogCopy.Offline("sync your data", "Your saved data is still available."),
                CommandDialogCopy.Offline("check for new reference files"),
                CommandDialogCopy.Offline("update the icons"),
                CommandDialogCopy.Offline("verify your subscription"),
            };

            foreach (var c in five)
            {
                Assert.Equal("No internet connection", c.Title);
                Assert.Equal(DialogTone.Warning, c.Tone);
                Assert.Contains("try again automatically", c.Body);
            }
        }

        [Fact]
        public void Offline_says_nothing_about_a_fallback_when_there_is_none()
        {
            // Claiming cached data is available on a machine that has none is the same class of lie the
            // Assets tooltip used to tell about "installed files".
            var c = CommandDialogCopy.Offline("check for updates");
            Assert.DoesNotContain("still available", c.Body);
        }

        // ── Nothing to do ────────────────────────────────────────────────────────────────────────

        [Fact]
        public void UpToDate_reports_what_was_actually_checked()
        {
            // The owner's requirement. Without this the message proves only that something returned —
            // not that the check ran — so a user who suspects the button does nothing learns nothing.
            var c = CommandDialogCopy.UpToDate("icons", "12.4", "42 icons");

            Assert.Equal("You're up to date", c.Title);
            Assert.Equal(DialogTone.Info, c.Tone);
            Assert.Contains("version 12.4", c.Body);
            Assert.Contains("Checked: 42 icons.", c.Body);
        }

        [Fact]
        public void UpToDate_omits_a_version_it_does_not_have()
        {
            var c = CommandDialogCopy.UpToDate("reference files");
            Assert.DoesNotContain("version", c.Body);
            Assert.DoesNotContain("Checked:", c.Body);
        }

        // ── Something changed: details, not just done ────────────────────────────────────────────

        [Fact]
        public void Updated_lists_what_changed()
        {
            var c = CommandDialogCopy.Updated(
                "reference files",
                new[]
                {
                    CommandDialogCopy.Detail("Downloaded", 8, "file"),
                    CommandDialogCopy.Detail("Already current", 34, "file"),
                    CommandDialogCopy.Detail("Failed", 0, "file"),
                },
                version: "9Aug2026",
                footer: "The new files are in use immediately.");

            Assert.Equal("Update complete", c.Title);
            Assert.Contains("to version 9Aug2026", c.Body);
            Assert.Contains("Downloaded: 8 files", c.Body);
            Assert.Contains("Already current: 34 files", c.Body);
            Assert.Contains("The new files are in use immediately.", c.Body);
        }

        [Fact]
        public void Updated_drops_the_categories_that_are_zero()
        {
            // Callers pass every category they track; a wall of zeroes would bury the one line that
            // matters.
            var c = CommandDialogCopy.Updated("icons",
                new[] { CommandDialogCopy.Detail("Downloaded", 3, "icon"),
                        CommandDialogCopy.Detail("Failed", 0, "icon") });

            Assert.Contains("Downloaded: 3 icons", c.Body);
            Assert.DoesNotContain("Failed", c.Body);
        }

        [Fact]
        public void Detail_returns_nothing_for_a_zero_or_negative_count()
        {
            Assert.Null(CommandDialogCopy.Detail("Failed", 0, "file"));
            Assert.Null(CommandDialogCopy.Detail("Failed", -1, "file"));
        }

        // ── Failure and refusal ──────────────────────────────────────────────────────────────────

        [Fact]
        public void Failed_puts_the_action_in_the_title_like_a_platform_does()
        {
            var c = CommandDialogCopy.Failed("check for updates", "HTTP 503");

            Assert.Equal("Couldn't check for updates", c.Title);
            Assert.Equal(DialogTone.Error, c.Tone);
            Assert.Contains("HTTP 503", c.Body);
        }

        [Fact]
        public void Partial_is_a_warning_not_an_information_box()
        {
            // The icon command raised this exact class of message through ShowInfo with a warning
            // triangle typed into the body — a dialog contradicting its own icon.
            var c = CommandDialogCopy.Partial(3, "file", "They will be retried automatically.");

            Assert.Equal(DialogTone.Warning, c.Tone);
            Assert.Contains("3 files couldn't be downloaded", c.Body);
            Assert.Contains("left unchanged", c.Body);
        }

        [Fact]
        public void AlreadyRunning_is_distinct_from_having_checked()
        {
            // THE live defect: the service refused the click before publishing Checking, so the button
            // never changed and nothing was said. Reporting it as a completed check is what made the
            // button look dead.
            var refused = CommandDialogCopy.AlreadyRunning("reference files");
            var checkedOk = CommandDialogCopy.UpToDate("reference files");

            Assert.NotEqual(checkedOk.Title, refused.Title);
            Assert.Contains("already checking", refused.Body.ToLowerInvariant());
        }

        // ── Voice ────────────────────────────────────────────────────────────────────────────────

        [Fact]
        public void Every_message_names_the_product_from_the_single_source()
        {
            // UpdateCommand hard-coded "MBI Add-in" — a third spelling matching neither Identity.Product
            // nor the ribbon.
            Assert.Equal(mbiXaddin.Core.Identity.Product, CommandDialogCopy.Product);

            foreach (var c in new[]
            {
                CommandDialogCopy.Offline("check for updates"),
                CommandDialogCopy.Failed("check for updates"),
                CommandDialogCopy.AlreadyRunning("icons"),
            })
                Assert.Contains(CommandDialogCopy.Product, c.Body);
        }

        [Fact]
        public void No_message_shouts_or_apologises()
        {
            var all = new[]
            {
                CommandDialogCopy.Offline("check for updates", "Your saved data is still available."),
                CommandDialogCopy.UpToDate("icons", "12.4", "42 icons"),
                CommandDialogCopy.Updated("icons", new[] { CommandDialogCopy.Detail("Downloaded", 3, "icon") }),
                CommandDialogCopy.Failed("check for updates", "HTTP 503"),
                CommandDialogCopy.Partial(3, "file"),
                CommandDialogCopy.AlreadyRunning("icons"),
            };

            foreach (var c in all)
            {
                Assert.DoesNotContain("!", c.Title + c.Body);
                Assert.DoesNotContain("sorry", (c.Title + c.Body).ToLowerInvariant());
                Assert.DoesNotContain("oops", (c.Title + c.Body).ToLowerInvariant());

                // Titles are short, sentence case, and state the outcome — not the feature.
                Assert.True(c.Title.Length <= 32, $"Title too long for a dialog caption: \"{c.Title}\"");
                Assert.False(string.IsNullOrWhiteSpace(c.Body));
            }
        }

        [Fact]
        public void Count_agrees_with_its_noun()
        {
            Assert.Equal("1 file", CommandDialogCopy.Count(1, "file"));
            Assert.Equal("3 files", CommandDialogCopy.Count(3, "file"));
            Assert.Equal("0 files", CommandDialogCopy.Count(0, "file"));
        }

        // ── Throttled ─────────────────────────────────────────────────────────────────────────────
        // Written by hand in all five commands before this existed, identically except for the phrase —
        // which is how one state acquired five wordings.

        [Fact]
        public void Throttled_is_one_title_and_tone_whatever_the_button()
        {
            var all = new[]
            {
                CommandDialogCopy.Throttled("checked for updates", 2),
                CommandDialogCopy.Throttled("checked your subscription", 2),
                CommandDialogCopy.Throttled("checked for icons", 2),
                CommandDialogCopy.Throttled("synced your data", 2),
                CommandDialogCopy.Throttled("checked your reference files", 2),
            };

            foreach (var c in all)
            {
                Assert.Equal("Just a moment", c.Title);
                Assert.Equal(DialogTone.Info, c.Tone);          // nothing went wrong; it was simply early
                Assert.Contains(CommandDialogCopy.Product, c.Body);
                Assert.Contains("a few seconds ago", c.Body);
            }
        }

        [Theory]
        [InlineData(1, "Try again in 1 second.")]
        [InlineData(2, "Try again in 2 seconds.")]
        [InlineData(3, "Try again in 3 seconds.")]
        public void Throttled_agrees_with_its_number(int waitSeconds, string expectedTail)
        {
            var c = CommandDialogCopy.Throttled("checked for updates", waitSeconds);
            Assert.EndsWith(expectedTail, c.Body);
        }

        [Fact]
        public void Throttled_places_the_phrase_after_the_product_name()
        {
            var c = CommandDialogCopy.Throttled("  synced your data  ", 1);

            // The phrase is trimmed and reads as a sentence, so a caller cannot produce
            // "mbiX add-in  synced your data  a few seconds ago" by passing padding.
            Assert.StartsWith($"{CommandDialogCopy.Product} synced your data a few seconds ago.", c.Body);
        }

        [Fact]
        public void Throttled_survives_a_null_phrase_without_a_malformed_double_space()
        {
            // Trim is null-safe, so this never threw — it just produced "mbiX add-in  a few seconds
            // ago." with two spaces where the phrase should be. ClickThrottle now refuses a null phrase
            // at construction, which is the real guard; this pins the shape of the fallback either way.
            var c = CommandDialogCopy.Throttled(null, 1);

            Assert.DoesNotContain("  ", c.Body);
        }

        // ── UpToDate's verb agrees with its noun ──────────────────────────────────────────────────
        // The template hard-coded "are", which is right for "reference files" and "icons" and wrong for
        // everything else: the update button shipped "Your add-in are current."

        [Fact]
        public void UpToDate_uses_a_plural_verb_for_a_plural_noun()
        {
            var c = CommandDialogCopy.UpToDate("reference files", "12.4", "8 files checked");

            Assert.StartsWith("Your reference files are current", c.Body);
        }

        [Fact]
        public void UpToDate_uses_a_singular_verb_when_the_caller_says_so()
        {
            var c = CommandDialogCopy.UpToDate("add-in", "1.0.1.78", "the published release", plural: false);

            Assert.StartsWith("Your add-in is current (version 1.0.1.78).", c.Body);
            Assert.DoesNotContain("add-in are", c.Body);
        }

        [Fact]
        public void UpToDate_still_defaults_to_plural_so_the_four_plural_callers_are_unchanged()
        {
            Assert.Contains("icons are current", CommandDialogCopy.UpToDate("icons").Body);
        }

        // ── The tone-to-box decision ──────────────────────────────────────────────────────────────
        // Extracted from DialogHelper, which no test project compiles: inverting two cases there would
        // have passed the whole suite and shipped a red cross on a routine answer.

        [Theory]
        [InlineData(DialogTone.Info, DialogSeverity.Info)]
        [InlineData(DialogTone.Warning, DialogSeverity.Warning)]
        [InlineData(DialogTone.Error, DialogSeverity.Error)]
        public void Every_tone_maps_to_its_own_box(DialogTone tone, DialogSeverity expected)
        {
            Assert.Equal(expected, DialogRouting.SeverityFor(tone));
        }

        [Fact]
        public void An_unknown_tone_falls_back_to_Info_rather_than_an_alarm()
        {
            // A tone added later must not be able to put a red cross on a routine answer.
            Assert.Equal(DialogSeverity.Info, DialogRouting.SeverityFor((DialogTone)99));
        }

        [Fact]
        public void The_shared_vocabulary_routes_each_of_its_messages_to_the_right_box()
        {
            // The guarantee PR #29 said the extraction existed for — "a warning can never be raised
            // through an Info box" — asserted against the real copy rather than the enum alone.
            Assert.Equal(DialogSeverity.Info,
                DialogRouting.SeverityFor(CommandDialogCopy.Throttled("synced your data", 2).Tone));
            Assert.Equal(DialogSeverity.Info,
                DialogRouting.SeverityFor(CommandDialogCopy.UpToDate("icons").Tone));
            Assert.Equal(DialogSeverity.Warning,
                DialogRouting.SeverityFor(CommandDialogCopy.Offline("sync your data").Tone));
        }
    }
}

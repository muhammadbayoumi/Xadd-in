using mbiXaddin.Core;
using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    // Guards for the mandatory-update task pane's copy (RequiredUpdateCopy → SimpleUpdateView).
    //
    // Why this file exists: on a required update mbiXRibbon disables EVERY ribbon control except
    // btnCheckUpdates, and this panel is the only thing that tells the user what happened and which
    // control still works. The path has never run for a user — isRequired has been false in every
    // manifest ever published — so nothing but a test can keep it honest.
    //
    // Two real defects it locks down:
    //   1. The instruction named a button that does not exist ("Install Update"; the button reads
    //      "Critical Update"), so the user was sent looking for a control that was never there.
    //   2. The sentence explaining WHY everything is greyed out was the fallback for missing release
    //      notes — and the pipeline always publishes notes, so it would never have been shown.
    public class RequiredUpdateCopyTests
    {
        // ── 1. The instruction must name the button the user can actually still click ──

        [Fact]
        public void Instruction_names_the_ribbon_button_label_verbatim()
        {
            string buttonLabel = UpdateButtonView.From(UpdateButtonPhase.CriticalUpdate, "1.2.3", true).Label;
            Assert.Contains("'" + buttonLabel + "'", RequiredUpdateCopy.Instruction);
        }

        // Renaming the label must not be able to strand the panel again: the sentence has to be
        // composed from the constant, not a copy of its current value. Asserting against the phase's
        // rendered label (above) plus the constant (here) fails the moment someone re-types the words.
        [Fact]
        public void Instruction_is_composed_from_the_label_constant()
            => Assert.Contains(UpdateLabels.Critical, RequiredUpdateCopy.Instruction);

        [Fact]
        public void Instruction_does_not_name_any_other_update_button_state()
        {
            // "Install Update..." was the wording that broke this; the real labels for the other
            // update states must not appear either — only one control is enabled.
            Assert.DoesNotContain("Install Update", RequiredUpdateCopy.Instruction);
            Assert.DoesNotContain(UpdateLabels.Available, RequiredUpdateCopy.Instruction);
            Assert.DoesNotContain(UpdateLabels.RestartExcel, RequiredUpdateCopy.Instruction);
            Assert.DoesNotContain(UpdateLabels.CheckForUpdates, RequiredUpdateCopy.Instruction);
        }

        // ── 2. The lock explanation is unconditional ──

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("- Fixed a crash on startup.")]
        public void Details_always_explains_the_lock(string releaseNotes)
            => Assert.Contains(RequiredUpdateCopy.LockExplanation, RequiredUpdateCopy.Details(releaseNotes));

        [Fact]
        public void Details_appends_the_release_notes_when_the_server_sent_any()
        {
            string details = RequiredUpdateCopy.Details("- Fixed a crash on startup.");
            Assert.Contains("- Fixed a crash on startup.", details);
            // The explanation leads; the notes follow. Order matters — the reason the ribbon is dead
            // must be the first thing read, not something scrolled past.
            Assert.True(details.IndexOf(RequiredUpdateCopy.LockExplanation, System.StringComparison.Ordinal)
                        < details.IndexOf("- Fixed a crash", System.StringComparison.Ordinal));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Details_shows_no_empty_notes_block(string blank)
            => Assert.Equal(RequiredUpdateCopy.LockExplanation, RequiredUpdateCopy.Details(blank));

        // ── 4. One state, one name ──

        // A required update IS the "Critical Update" state — UpdatePhaseResolver maps the flag
        // straight to it. The panel heading and the button label must therefore be the same words.
        [Fact]
        public void Panel_heading_matches_the_button_label()
        {
            var phase = UpdatePhaseResolver.Resolve(
                UpdateStatus.UpdateAvailable, isUpdateReady: true, isOnline: true, isUpdateRequired: true);

            Assert.Equal(UpdateButtonPhase.CriticalUpdate, phase);
            Assert.Equal(UpdateButtonView.From(phase, "1.2.3", true).Label, RequiredUpdateCopy.Title);
        }

        [Fact]
        public void Every_panel_string_is_non_empty()
        {
            Assert.False(string.IsNullOrWhiteSpace(RequiredUpdateCopy.Title));
            Assert.False(string.IsNullOrWhiteSpace(RequiredUpdateCopy.Instruction));
            Assert.False(string.IsNullOrWhiteSpace(RequiredUpdateCopy.LockExplanation));
            Assert.False(string.IsNullOrWhiteSpace(RequiredUpdateCopy.FieldInstalled));
            Assert.False(string.IsNullOrWhiteSpace(RequiredUpdateCopy.FieldAvailable));
            Assert.False(string.IsNullOrWhiteSpace(RequiredUpdateCopy.SectionWhatsNew));
        }

        // ── 5. Notes(), used by the status-sheet layout ──

        // The sheet shows LockExplanation in its own labelled row, so the notes section must NOT
        // repeat it. Details() keeps its old behaviour for anyone still rendering one block.
        [Fact]
        public void Notes_does_not_repeat_the_lock_explanation()
        {
            string notes = RequiredUpdateCopy.Notes("- Fixed a crash on startup.");
            Assert.DoesNotContain(RequiredUpdateCopy.LockExplanation, notes);
            Assert.Contains("- Fixed a crash on startup.", notes);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Notes_is_empty_when_the_server_sent_none(string blank)
        {
            Assert.Equal(string.Empty, RequiredUpdateCopy.Notes(blank));
            Assert.False(RequiredUpdateCopy.HasNotes(blank));
        }

        [Fact]
        public void HasNotes_gates_the_whole_section()
        {
            // The view builds the "WHAT'S NEW" header, its rule and its text only when this is true.
            // If it disagreed with Notes(), the pane would render an empty titled section.
            Assert.True(RequiredUpdateCopy.HasNotes("- Something."));
            Assert.True(RequiredUpdateCopy.Notes("- Something.").Length > 0);
        }

        [Fact]
        public void Section_header_is_stored_uppercase_not_uppercased_at_runtime()
        {
            // ToUpper() at runtime is culture-sensitive; this codebase has a live bug class from that.
            Assert.Equal(RequiredUpdateCopy.SectionWhatsNew, RequiredUpdateCopy.SectionWhatsNew.ToUpperInvariant());
        }

        [Fact]
        public void Details_still_leads_with_the_explanation_for_any_single_block_caller()
        {
            // Notes() is additive - Details() must not have changed shape.
            string d = RequiredUpdateCopy.Details("- A note.");
            Assert.StartsWith(RequiredUpdateCopy.LockExplanation, d);
            Assert.Contains("- A note.", d);
        }
        [Fact]
        public void A_withdrawn_requirement_no_longer_advertises_a_critical_update()
        {
            Assert.Equal(UpdateLabels.Available, RequiredUpdateCopy.OptionalTitle(UpdateStatus.UpdateAvailable));
            Assert.Equal(UpdateLabels.RestartExcel, RequiredUpdateCopy.OptionalTitle(UpdateStatus.RestartRequired));
            Assert.Equal(UpdateLabels.UpToDate, RequiredUpdateCopy.OptionalTitle(UpdateStatus.UpToDate));
        }

        [Theory]
        [InlineData(UpdateStatus.UpdateAvailable)]
        [InlineData(UpdateStatus.Idle)]
        [InlineData(UpdateStatus.Error)]
        public void A_completed_command_can_be_retried_after_cancel_or_failure(UpdateStatus status)
        {
            Assert.False(RequiredUpdateCopy.InstallButton(status, executing: true).Enabled);
            var button = RequiredUpdateCopy.InstallButton(status, executing: false);
            Assert.True(button.Enabled);
            Assert.Equal(RequiredUpdateCopy.ButtonInstall, button.Label);
        }

        [Theory]
        [InlineData(UpdateStatus.Installing)]
        [InlineData(UpdateStatus.Checking)]
        [InlineData(UpdateStatus.RestartRequired)]
        [InlineData(UpdateStatus.BackgroundReady)]
        [InlineData(UpdateStatus.UpToDate)]
        public void The_pane_cannot_repeat_an_active_or_finished_install(UpdateStatus status)
            => Assert.False(RequiredUpdateCopy.InstallButton(status, executing: false).Enabled);
    }
}

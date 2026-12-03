/* ========================================================================================================
 * FILE: CommandDialogCopy.cs
 * NAMESPACE: mbiXaddin.Core.UI
 * --------------------------------------------------------------------------------------------------------
 * The words the five ribbon commands say to the user, in one place.
 *
 * WHY. Each command was written separately and the same event drifted into five answers. Clicking all
 * five buttons with the network down produced three yellow warnings titled "Connection Offline" with
 * three different sentences, one red error titled "Connection Failed", and — from the reference-files
 * button — nothing at all. "Nothing to do" interrupted the user on two buttons, was invisible on two
 * others, and on the Licence button fired on every routine click whether anything had changed or not.
 *
 * VOICE (owner: "professional like Android or Windows"). Short sentence-case titles that state the
 * outcome, not the feature. Factual bodies in the second person. Contractions where a platform would use
 * them ("You're up to date", "Couldn't check"), because that is the register Windows Update and Android
 * System Update actually use. No exclamation marks, no apology, no marketing, and never a word about
 * what the code did — only about what the user now has.
 *
 * OWNER DECISIONS ENCODED HERE (2026-08-08):
 *   1. A successful check that found nothing shows a dialog on ALL FIVE, one template, and it says WHAT
 *      was checked — "42 icons" — not just that nothing happened. A click deserves an answer, and an
 *      answer that proves the check actually ran.
 *   2. Offline is ONE warning on all five: one title, one severity, and a second sentence only where the
 *      consequence genuinely differs. The reference-files button speaks too; its silence read as a dead
 *      click, which is what the owner hit in live testing.
 *   3. The product name comes from Identity.Product and appears in every message. It was hard-coded once
 *      in UpdateCommand as "MBI Add-in" — a THIRD spelling that matched neither Identity.Product nor the
 *      ribbon. One source, one spelling.
 *   4. "Reference files", never "assets": that word is developer vocabulary and the button now says the
 *      same thing the dialog does.
 *
 * It lives in Core/UI because that folder is file-linked into the net8 UI.Tests project — copy placed in
 * Infrastructure/UI would be untestable, and these strings are the product.
 * ======================================================================================================== */

namespace mbiXaddin.Core.UI
{
    /// <summary>How loudly a message should be shown. Mapped to DialogHelper at the call site.</summary>
    public enum DialogTone
    {
        /// <summary>Nothing is wrong. The user asked and this is the answer.</summary>
        Info,
        /// <summary>Something did not happen. Recoverable, and usually the user's next click fixes it.</summary>
        Warning,
        /// <summary>The operation failed and the user needs to know why.</summary>
        Error
    }

    /// <summary>Which kind of box a tone asks for — the icon the user actually sees.</summary>
    public enum DialogSeverity
    {
        /// <summary>An Information box.</summary>
        Info,
        /// <summary>A Warning box.</summary>
        Warning,
        /// <summary>An Error box.</summary>
        Error
    }

    /// <summary>
    /// The tone-to-box decision, as a pure function.
    /// <para>
    /// It is the step PR #29 extracted from five identical copies "so a warning can never be raised
    /// through an Info box" — and then left in <c>DialogHelper</c>, a file no test project compiles,
    /// where inverting two cases would pass every one of the suite's tests and ship. Core.UI authors the
    /// words and now owns the decision about them; Infrastructure keeps only the three-line dispatch.
    /// </para>
    /// </summary>
    public static class DialogRouting
    {
        /// <summary>
        /// The box a tone asks for. An unrecognised tone falls to <see cref="DialogSeverity.Info"/>
        /// deliberately: a new tone must not be able to put a red cross on a routine answer.
        /// </summary>
        public static DialogSeverity SeverityFor(DialogTone tone)
        {
            switch (tone)
            {
                case DialogTone.Error: return DialogSeverity.Error;
                case DialogTone.Warning: return DialogSeverity.Warning;
                default: return DialogSeverity.Info;
            }
        }
    }

    /// <summary>A ready-to-show message: what to say, what to title it, and how loudly.</summary>
    public struct DialogCopy
    {
        public string Title { get; }
        public string Body { get; }
        public DialogTone Tone { get; }

        public DialogCopy(string title, string body, DialogTone tone)
        {
            Title = title;
            Body = body;
            Tone = tone;
        }
    }

    /// <summary>
    /// One vocabulary for the five commands. Every method takes the NOUN or VERB the command is about,
    /// so the sentence stays specific while the shape stays identical.
    /// </summary>
    public static class CommandDialogCopy
    {
        /// <summary>
        /// The user-facing product name, from the single source that also feeds AssemblyProduct.
        /// Exposed as a property rather than inlined so the tests can read the same value the dialogs do.
        /// </summary>
        public static string Product => Identity.Product;

        // ── No connection ────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// The probe came back with no connection.
        /// </summary>
        /// <param name="action">The verb phrase the user was attempting: "check for updates".</param>
        /// <param name="stillWorks">
        /// What remains usable without a connection — "Your saved data is still available." Null when
        /// nothing does, in which case the message does not pretend otherwise.
        /// </param>
        public static DialogCopy Offline(string action, string stillWorks = null)
        {
            string body = $"{Product} needs an internet connection to {Trim(action)}.";

            if (!string.IsNullOrWhiteSpace(stillWorks))
                body += "\n\n" + Trim(stillWorks);

            body += "\n\nIt will try again automatically when you're back online.";

            // Warning on all five, never Error. Being offline is not a failure of the add-in, and the
            // Licence button was the only one calling it one — a red box for the fact its four
            // neighbours reported in yellow.
            return new DialogCopy("No internet connection", body, DialogTone.Warning);
        }

        // ── Nothing to do ────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// The check ran, reached the server, and there was nothing to do.
        /// </summary>
        /// <param name="thing">What was checked, plural and lower case: "icons", "reference files".</param>
        /// <param name="version">The current version, if the thing has one. Omitted when null or blank.</param>
        /// <param name="checkedSummary">
        /// What the check actually covered — "42 icons", "14 tables". The owner asked for this
        /// specifically: without it the message proves only that something returned, not that the check
        /// ran, and a user who suspects the button does nothing is given no evidence either way.
        /// </param>
        /// <param name="plural">
        /// Whether <paramref name="thing"/> takes a plural verb. The template used to hard-code "are",
        /// which is right for "reference files" and "icons" and wrong for everything else: the update
        /// button shipped "Your add-in are current." Stated at the call site rather than guessed from
        /// the noun, because no rule on the string gets "data" and "add-in" both right.
        /// </param>
        public static DialogCopy UpToDate(string thing, string version = null, string checkedSummary = null,
                                          bool plural = true)
        {
            string body = $"Your {Trim(thing)} {(plural ? "are" : "is")} current";
            if (!string.IsNullOrWhiteSpace(version)) body += $" (version {Trim(version)})";
            body += ".";

            if (!string.IsNullOrWhiteSpace(checkedSummary))
                body += $"\n\nChecked: {Trim(checkedSummary)}.";

            return new DialogCopy("You're up to date", body, DialogTone.Info);
        }

        // ── Something changed ────────────────────────────────────────────────────────────────────

        /// <summary>
        /// The check ran and something actually changed — the one outcome the user most wants detail on.
        ///
        /// A bare "done" is the least useful thing to say here: the user clicked, something moved, and
        /// they have no way to tell WHAT. So this template carries a breakdown rather than a sentence.
        /// Blank lines are dropped, so a caller can pass everything it knows and let the outcome decide
        /// how much appears.
        /// </summary>
        /// <param name="thing">What changed, plural and lower case: "icons", "reference files", "data".</param>
        /// <param name="details">
        /// One line per fact, already worded: "Downloaded: 8 icons", "Unchanged: 34". Rendered as a
        /// block under the headline, in the order given.
        /// </param>
        /// <param name="version">The version now installed, if the thing has one.</param>
        /// <param name="footer">What happens next, if anything — "The ribbon will refresh automatically."</param>
        public static DialogCopy Updated(
            string thing,
            System.Collections.Generic.IEnumerable<string> details = null,
            string version = null,
            string footer = null)
        {
            string body = $"Your {Trim(thing)} have been updated";
            if (!string.IsNullOrWhiteSpace(version)) body += $" to version {Trim(version)}";
            body += ".";

            if (details != null)
            {
                var lines = new System.Collections.Generic.List<string>();
                foreach (var d in details)
                    if (!string.IsNullOrWhiteSpace(d)) lines.Add(Trim(d));

                if (lines.Count > 0)
                    body += "\n\n" + string.Join("\n", lines.ToArray());
            }

            if (!string.IsNullOrWhiteSpace(footer))
                body += "\n\n" + Trim(footer);

            return new DialogCopy("Update complete", body, DialogTone.Info);
        }

        /// <summary>
        /// One line of an <see cref="Updated"/> breakdown. Returns null when the count is zero so the
        /// caller can pass every category it tracks and only the non-empty ones appear — otherwise every
        /// dialog carries a wall of zeroes.
        /// </summary>
        public static string Detail(string label, int count, string noun)
            => count <= 0 ? null : $"{Trim(label)}: {Count(count, noun)}";

        // ── It did not work ──────────────────────────────────────────────────────────────────────

        /// <summary>
        /// The check itself could not complete. The TITLE carries the action, the way a platform does
        /// ("Couldn't check for updates"), so the user knows what failed before reading a word of body.
        /// </summary>
        public static DialogCopy Failed(string action, string details = null)
        {
            string body = $"{Product} couldn't {Trim(action)}.";

            if (!string.IsNullOrWhiteSpace(details))
                body += $"\n\n{Trim(details)}";

            body += "\n\nTry again in a moment.";
            return new DialogCopy($"Couldn't {Trim(action)}", body, DialogTone.Error);
        }

        /// <summary>
        /// The pass finished but some items did not. A WARNING, not Info: the icon command raised this
        /// same class of message through an Information box with a warning triangle typed into the body,
        /// which is the dialog equivalent of a label contradicting its own tooltip.
        /// </summary>
        public static DialogCopy Partial(int failed, string noun, string retryPolicy = null)
        {
            string body = $"{Count(failed, noun)} couldn't be downloaded.\n\n" +
                          "Everything already installed was left unchanged.";

            if (!string.IsNullOrWhiteSpace(retryPolicy))
                body += "\n\n" + Trim(retryPolicy);

            return new DialogCopy("Some items didn't download", body, DialogTone.Warning);
        }

        /// <summary>
        /// The click was refused because the same work was already running — usually the startup check.
        /// It has its own message because it is the one outcome where NOTHING happened: reporting it as
        /// a completed check is exactly what made the button look dead in live testing.
        /// </summary>
        public static DialogCopy AlreadyRunning(string thing)
            => new DialogCopy(
                "Already checking",
                $"{Product} is already checking your {Trim(thing)}.\n\n" +
                "Wait for it to finish, then try again.",
                DialogTone.Info);

        /// <summary>
        /// The click arrived inside the throttle window. Sentence case and no scolding, like the rest of
        /// the vocabulary: the button stayed enabled, so it invited the click it is now refusing.
        /// <para>
        /// All five commands wrote this by hand, identically except for <paramref name="what"/> — which is
        /// why it drifted into five wordings for one state. Pass the past-tense phrase for the work that
        /// just ran: "checked for updates", "synced your data", "checked your reference files".
        /// </para>
        /// </summary>
        public static DialogCopy Throttled(string what, int waitSeconds)
        {
            // Trim is null-safe, so a null or blank phrase never threw — it just produced
            // "mbiX add-in  a few seconds ago." with a hole where the phrase should be. ClickThrottle
            // refuses a blank phrase at construction, which is the real guard; this keeps the sentence
            // intact for anyone calling the vocabulary directly.
            string phrase = Trim(what);
            if (phrase.Length == 0) phrase = "ran";

            return new DialogCopy(
                "Just a moment",
                $"{Product} {phrase} a few seconds ago.\n\n" +
                $"Try again in {waitSeconds} second{(waitSeconds == 1 ? "" : "s")}.",
                DialogTone.Info);
        }

        // ── helpers ──

        /// <summary>"1 file" / "3 files" — the count with its noun agreeing.</summary>
        public static string Count(int n, string noun)
            => n == 1 ? "1 " + Trim(noun) : n + " " + Trim(noun) + "s";

        private static string Trim(string s) => (s ?? string.Empty).Trim();
    }
}

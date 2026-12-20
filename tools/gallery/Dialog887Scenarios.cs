using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.platform.window;
using mbi.window.core;
using mbiXaddin.Core.UI;
using mbiXaddin.Infrastructure.UI;
using mbiXaddin.PlatformBridge;
using Oxygen.Tokens;

namespace mbi.gallery
{
    /// <summary>
    /// MOCK (#887, never merges), round 2: the dialog family inside the mbi window. G2 (the window's confirm, #961) first:
    /// Clay as Claude's own confirm (5C, measured), Mint as Supabase's AlertDialog (5A), Fluent for comparison (5B). Then
    /// a ribbon command's message by tone (Q1 split, M1), the in-window tones, and the states round 1 asked for (S6, S7).
    /// The words are the product's (CommandDialogCopy, the Data and Update buttons'), except G2's, a fixture for G1's
    /// Delete, which no product has yet.
    /// </summary>
    public static partial class WindowScenarios
    {
        public const string Surface887 = "Dialog887";

        private const string G2Title = "Delete \u201CBar schedule\u201D?";
        private const string G2Message = "Fixture: The page and its tables are removed from this workbook. This cannot be undone.";
        private const string G2Label = "Delete page";
        private const string G2ArabicTitle = "\u062D\u0630\u0641 \u00AB\u062C\u062F\u0648\u0644 \u0627\u0644\u062A\u0633\u0644\u064A\u062D\u00BB\u061F";
        private const string G2Arabic = "\u0633\u062A\u064F\u062D\u0630\u0641 \u0627\u0644\u0635\u0641\u062D\u0629 \u0648\u062C\u062F\u0627\u0648\u0644\u0647\u0627 \u0645\u0646 \u0647\u0630\u0627 \u0627\u0644\u0645\u0635\u0646\u0641. (Fixture)";
        // M5: the longest label the contract keeps, 32 characters, in real words (round 2, O1).
        private const string G2LongLabel = "Delete page and all its 9 tables";

        // UpdateLabels.Available and .Critical (RibbonButtonView.cs:546-547); the gallery does not link that file.
        private const string UpdateAvailable = "Update Available";
        private const string UpdateCritical = "\U0001F680 Critical Update";

        private static readonly IWindowFrameApi Frame887 = NativeWindowFrameApi.Instance;

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Form, Form> Over887 =
            new System.Runtime.CompilerServices.ConditionalWeakTable<Form, Form>();

        private static Func<WindowTheme> ClayL => () => WindowTheme.From(PackRegistry.ClayLight);
        private static Func<WindowTheme> ClayD => () => WindowTheme.From(PackRegistry.ClayDark);
        private static Func<WindowTheme> MintL => () => WindowTheme.From(PackRegistry.SupabaseLight);
        private static Func<WindowTheme> MintD => () => WindowTheme.From(PackRegistry.SupabaseDark);

        // S4: the Update button's real confirm (UpdateCommand.cs:207-217), with fixture release notes.
        private static string UpdateBody(bool required) =>
            "A new version (1.0.1.88) is available.\n\nWhat's New:\nFixture: The Data button syncs only the sources that changed.\n\n"
            + (required ? "IMPORTANT: This update is mandatory for security and stability." : "Would you like to install it now?");

        public static IEnumerable<Scenario> Mock887()
        {
            ScenarioSize floor = ScenarioSize.Logical(WindowSizes.MinimumWidth, WindowSizes.MinimumHeight);
            ScenarioSize wide = Sizes[2];
            ScenarioSize[] both = { floor, wide };
            ScenarioSize[] only = { wide };

            // 1 · G2, the window's confirm.
            yield return Over("g2-today-clay-light", ClayL, only, (w, t) =>
            {
                Form d = DialogScenarios.Buzzless(new ModernDialog(G2Message, G2Title, G2Label));
                d.StartPosition = FormStartPosition.Manual;
                d.Shown += (s, e) => d.Location = new Point(w.Left + (w.Width - d.Width) / 2, w.Top + (w.Height - d.Height) / 2);
                d.Show(w);
                return d;
            });
            yield return G2("g2-claude-clay-light", ClayL, both, AlertLook.Claude);
            yield return G2("g2-claude-clay-dark", ClayD, both, AlertLook.Claude);
            yield return G2("g2-claude-contrast", WindowTheme.Contrast, only, AlertLook.Claude);
            yield return G2("g2-supabase-mint-light", MintL, both, AlertLook.Supabase);
            yield return G2("g2-supabase-mint-dark", MintD, both, AlertLook.Supabase);
            yield return G2("g2-supabase-clay-light", ClayL, only, AlertLook.Supabase);
            yield return G2("g2-fluent-clay-light", ClayL, only, AlertLook.Fluent);
            yield return G2("g2-fluent-clay-dark", ClayD, only, AlertLook.Fluent);
            // M4: the source's own row beside the approved one, as its own question.
            yield return G2("g2-claude-clay-light-sourcerow", ClayL, only, AlertLook.Claude, AlertRow.Source);
            yield return G2("g2-supabase-mint-light-sourcerow", MintL, only, AlertLook.Supabase, AlertRow.Source);
            // M5: the longest label; S8: an Arabic title and message.
            yield return Over("g2-claude-clay-light-longlabel", ClayL, only,
                (w, t) => AlertCard.ShowOver(w, t, AlertLook.Claude, G2Title, G2Message, AlertAction.Destructive, G2LongLabel, frame: Frame887));
            yield return Over("g2-claude-clay-light-arabic", ClayL, only,
                (w, t) => AlertCard.ShowOver(w, t, AlertLook.Claude, G2ArabicTitle, G2Arabic, AlertAction.Destructive, G2Label, frame: Frame887));
            // S6: the ring on Cancel when the card opens from the keyboard, then on the action after Tab.
            yield return Over("g2-claude-clay-light-focus-cancel", ClayL, only, (w, t) => Focused(w, t, false));
            yield return Over("g2-claude-clay-light-focus-action", ClayL, only, (w, t) => Focused(w, t, true));
            yield return Over("g2-claude-clay-dark-focus-action", ClayD, only, (w, t) => Focused(w, t, true));
            // S7: the Office theme turns dark while the card is open.
            yield return Over("g2-claude-theme-change", ClayD, only, (w, t) =>
            {
                AlertCard c = AlertCard.ShowOver(w, ClayL(), AlertLook.Claude, G2Title, G2Message, AlertAction.Destructive, G2Label, frame: Frame887);
                c.Shown += (s, e) => c.Retheme(t);
                return c;
            });

            // Q10 (round 3, M2): 10B, no X, as Claude's and Supabase's alert dialogs.
            yield return Over("g2-claude-clay-light-nox", ClayL, only, (w, t) =>
            {
                AlertCard.CloseX = false;
                try { return AlertCard.ShowOver(w, t, AlertLook.Claude, G2Title, G2Message, AlertAction.Destructive, G2Label, frame: Frame887); }
                finally { AlertCard.CloseX = true; }
            });

            // 2 · A ribbon command's message with no window open (Q1, split by tone): the product's own words.
            DialogCopy failed = CommandDialogCopy.Failed("sync your data", CommandDialogCopy.Count(3, "table") + " could not be updated.");
            DialogCopy offline = CommandDialogCopy.Offline("sync your data", "Your saved data stays available and fully usable.");
            string[] details = { CommandDialogCopy.Detail("Updated", 4, "source"), CommandDialogCopy.Detail("Unchanged", 9, "source") };
            DialogCopy updated = CommandDialogCopy.Updated("data", details, footer: "The new data is in your sheets immediately.");
            yield return Alone("alone-today-error", () => DialogScenarios.Buzzless(new ModernDialog(failed.Body, failed.Title,
                MessageBoxIcon.Error, MessageBoxButtons.OK, MessageBoxDefaultButton.Button1, false)));
            // Q1 1B (round 3, M1): the window opens on its last page and shows the ribbon's Error card over its dim.
            yield return Over("ribbon-1b-error-clay-light", ClayL, only,
                (w, t) => AlertCard.ShowOver(w, t, AlertLook.Claude, failed.Title, failed.Body, AlertAction.CloseOnly, null, frame: Frame887));
            // Confirm (S4): the Update button's real words, a Confirmation Modal case.
            yield return Alone("alone-claude-clay-light-update-confirm", () => Card(ClayL(), AlertLook.Claude,
                new DialogCopy(UpdateAvailable, UpdateBody(false), DialogTone.Info), AlertAction.Primary, "Install update"));
            yield return Alone("alone-claude-clay-dark-update-confirm", () => Card(ClayD(), AlertLook.Claude,
                new DialogCopy(UpdateAvailable, UpdateBody(false), DialogTone.Info), AlertAction.Primary, "Install update"));
            yield return Alone("alone-claude-clay-light-update-required", () => Card(ClayL(), AlertLook.Claude,
                new DialogCopy(UpdateCritical, UpdateBody(true), DialogTone.Warning), AlertAction.Primary, "Install update"));
            yield return Alone("alone-supabase-mint-light-update-confirm", () => Card(MintL(), AlertLook.Supabase,
                new DialogCopy(UpdateAvailable, UpdateBody(false), DialogTone.Info), AlertAction.Primary, "Install update"));
            // Error and Warning: the card, Close.
            yield return Alone("alone-claude-clay-light-error", () => Card(ClayL(), AlertLook.Claude, failed, AlertAction.CloseOnly, null));
            yield return Alone("alone-claude-clay-dark-error", () => Card(ClayD(), AlertLook.Claude, failed, AlertAction.CloseOnly, null));
            yield return Alone("alone-claude-contrast-error", () => Card(WindowTheme.Contrast(), AlertLook.Claude, failed, AlertAction.CloseOnly, null));
            yield return Alone("alone-claude-clay-light-warning", () => Card(ClayL(), AlertLook.Claude, offline, AlertAction.CloseOnly, null));
            yield return Alone("alone-supabase-mint-light-error", () => Card(MintL(), AlertLook.Supabase, failed, AlertAction.CloseOnly, null));
            yield return Alone("alone-supabase-mint-dark-error", () => Card(MintD(), AlertLook.Supabase, failed, AlertAction.CloseOnly, null));
            yield return Alone("alone-fluent-clay-light-error", () => Card(ClayL(), AlertLook.Fluent, failed, AlertAction.CloseOnly, null));
            // Info and Success with no window: Q1's option for them is the card (today's) or the window opening with a toast.
            yield return Alone("alone-claude-clay-light-updated", () => Card(ClayL(), AlertLook.Claude, updated, AlertAction.CloseOnly, null));
            // S7: a long message scrolls inside the card; round 4, S1: with the body focused (its ring), light and dark.
            yield return Alone("alone-claude-clay-light-long", () => BodyFocused(Card(ClayL(), AlertLook.Claude,
                new DialogCopy(UpdateAvailable, LongNotes(), DialogTone.Info), AlertAction.Primary, "Install update", 0, 520)));
            yield return Alone("alone-claude-clay-dark-long", () => BodyFocused(Card(ClayD(), AlertLook.Claude,
                new DialogCopy(UpdateAvailable, LongNotes(), DialogTone.Info), AlertAction.Primary, "Install update", 0, 520)));

            // Round 4, M3: the family's two confirms with more than "go on or not".
            // "Unsaved Work Detected" (UpdateCommand.cs:367): today Yes stops the update so the user can save, and No goes on.
            // On the card that is Cancel (stop, the safe answer Esc and the X give) and a destructive action.
            DialogCopy unsaved = new DialogCopy("Unsaved Work Detected",
                "Fixture: You have new unsaved workbooks that will be lost if you continue.\n\nCancel, save them, then click Update again.", DialogTone.Warning);
            yield return Alone("alone-claude-clay-light-unsaved", () => Card(ClayL(), AlertLook.Claude, unsaved, AlertAction.Destructive, "Update without saving"));
            // "Excel is Running" (UpdateService.cs:541): three outcomes. Q11 11A: a second answer (Fluent's Secondary).
            DialogCopy running = new DialogCopy("Excel is Running",
                "Fixture: Other Excel windows are open. Closing them gives a clean update, but unsaved work in them may be lost. Updating with them open may fail.", DialogTone.Warning);
            foreach (var k in new[] { ("claude-clay-light", ClayL, AlertLook.Claude), ("supabase-mint-light", MintL, AlertLook.Supabase), ("fluent-clay-light", ClayL, AlertLook.Fluent) })
            {
                var kk = k;
                yield return Alone("alone-" + kk.Item1 + "-three-way", () =>
                {
                    AlertCard.SecondLabel = "Update anyway";
                    try { return Card(kk.Item2(), kk.Item3, running, AlertAction.Destructive, "Close Excel and update"); }
                    finally { AlertCard.SecondLabel = null; }
                });
            }
            // Q4: a tone mark before the title, part 3's banner icon exactly (O3).
            yield return Alone("alone-mark-clay-light-error", () => Card(ClayL(), AlertLook.Claude, failed, AlertAction.CloseOnly, null, 3));
            yield return Alone("alone-mark-clay-light-warning", () => Card(ClayL(), AlertLook.Claude, offline, AlertAction.CloseOnly, null, 2));
            yield return Alone("alone-mark-clay-light-updated", () => Card(ClayL(), AlertLook.Claude, updated, AlertAction.CloseOnly, null, 1));
            yield return Alone("alone-mark-clay-dark-error", () => Card(ClayD(), AlertLook.Claude, failed, AlertAction.CloseOnly, null, 3));

            // 3 · Inside an open window: each tone (Q3) and Success's two options; the product's words (S11).
            // Round 2 S12: the product's own words, unjoined: the copy's title, then its first sentence.
            string first = updated.Body.Split('\n')[0];
            string success = first;
            foreach (var p in new[] { ("clay-light", ClayL), ("clay-dark", ClayD) })
            {
                var theme = p.Item2;
                yield return new Scenario(Surface887, "window-banner-" + p.Item1, only, ShowMode.Modeless,
                    () => Open(theme(), page =>
                    {
                        // Round 2 S10: IDialogs carries no action, so the banner has none; each tone is the copy's own
                        // (Failed: Error → Warning by Q3's contract; Offline: Warning).
                        page.Show(new PageBanner("sync-failed", failed.Body.Replace("\n\n", " "), BannerKind.Warning));
                        page.Show(new PageBanner("offline", offline.Body.Replace("\n\n", " "), BannerKind.Warning));
                        // Round 4, O3: an Info banner beside the two Warnings.
                        page.Show(new PageBanner("already", CommandDialogCopy.AlreadyRunning("data").Body.Replace("\n\n", " "), BannerKind.Info));
                    }, false, SidebarCollapse.Hidden, FixtureAccount), f => f.Visible, Markers, null);
                yield return Over("success-line-" + p.Item1, theme, only, (w, t) =>
                {
                    ((Held)w.Tag).View.ShowLine(new LineMessage(LineState.Ready, success));
                    return null;
                });
                yield return Over("success-toast-" + p.Item1, theme, only,
                    (w, t) => AlertCard.ShowToast(w, t, updated.Title, first));
            }
            // Round 4, M1: Q1 1D for an Info from the ribbon (17 of 1D's sites): the window opens on its last page with the
            // copy's title and first sentence as a toast. Not "ribbon-": a toast has no dim, so the page's buttons stay.
            DialogCopy upToDate = CommandDialogCopy.UpToDate("data", checkedSummary: "12 sources");
            yield return Over("toast-1d-info-clay-light", ClayL, only,
                (w, t) => AlertCard.ShowToast(w, t, upToDate.Title, upToDate.Body.Split('\n')[0]));
        }

        private static string LongNotes()
        {
            var b = new System.Text.StringBuilder("A new version (1.0.1.88) is available.\n\nWhat's New:\n");
            for (int i = 1; i <= 24; i++) b.Append("Fixture: release note line ").Append(i).Append(", long enough to wrap once on the card.\n");
            return b.Append("\nWould you like to install it now?").ToString();
        }

        private static Scenario G2(string state, Func<WindowTheme> theme, ScenarioSize[] sizes, AlertLook look, AlertRow row = AlertRow.Approved) =>
            Over(state, theme, sizes, (w, t) => AlertCard.ShowOver(w, t, look, G2Title, G2Message, AlertAction.Destructive, G2Label, row, Frame887));

        private static AlertCard BodyFocused(AlertCard c)
        {
            c.KeyboardCues = true;
            c.Shown += (s, e) => { c.Activate(); c.Controls["body"].Focus(); c.Invalidate(true); };
            return c;
        }

        private static AlertCard Focused(Form w, WindowTheme t, bool tab)
        {
            AlertCard c = AlertCard.ShowOver(w, t, AlertLook.Claude, G2Title, G2Message, AlertAction.Destructive, G2Label, frame: Frame887);
            c.KeyboardCues = true;
            c.Shown += (s, e) =>
            {
                c.Activate();
                c.Controls[tab ? "action" : "cancel"].Focus();
                foreach (Control k in c.Controls) k.Invalidate();
            };
            return c;
        }

        private static AlertCard Card(WindowTheme theme, AlertLook look, DialogCopy copy, AlertAction action, string label, int mark = 0, int maxHeight = 0) =>
            AlertCard.Alone(theme, look, copy.Title, copy.Body, action, label, mark, frame: Frame887, maxLogicalHeight: maxHeight);

        private static Scenario Alone(string state, Func<Form> open) =>
            new Scenario(Surface887, state, new[] { ScenarioSize.Content }, ShowMode.Modeless, open,
                f => f.Visible && f.Opacity >= 1.0, f => new[] { new Marker("The dialog", f) }, null);

        private static Scenario Over(string state, Func<WindowTheme> theme, ScenarioSize[] sizes, Func<Form, WindowTheme, Form> show)
        {
            bool g2 = (state.StartsWith("g2-", StringComparison.Ordinal) || state.StartsWith("ribbon-", StringComparison.Ordinal)) && state != "g2-today-clay-light";
            WindowTheme made = null;
            return new Scenario(Surface887, state, sizes, ShowMode.Modeless,
                () => Open(made = theme(), null, false, SidebarCollapse.Hidden, FixtureAccount),
                form => (form.Visible || Over887.TryGetValue(form, out _)) && (!Over887.TryGetValue(form, out Form c) || (c.Visible && c.Opacity >= 1.0)),
                form => Markers887(form),
                form =>
                {
                    Action go = () =>
                    {
                        // Capture artefact: on the hidden desktop the composed path draws the page's native choice button
                        // undimmed over the dim (round 1's note; it stays with M7's TopMost gone). It is hidden in these
                        // pictures only (G2's, round 2 S9); on a real screen the dim covers it.
                        if (g2) HideNative(form);
                        Form shown = show(form, made);
                        if (shown != null) Over887.Add(form, shown);
                    };
                    if (form.Visible) form.BeginInvoke(go);
                    else form.Shown += (s, e) => form.BeginInvoke(go);
                });
        }

        private static void HideNative(Control parent)
        {
            foreach (Control k in parent.Controls)
            {
                if (k is ButtonBase b && b.FlatStyle == FlatStyle.System) b.Visible = false;
                else HideNative(k);
            }
        }

        private static IEnumerable<Marker> Markers887(Form form)
        {
            yield return new Marker("The window", form);
            if (Over887.TryGetValue(form, out Form c)) yield return new Marker("The dialog", c);
        }
    }
}

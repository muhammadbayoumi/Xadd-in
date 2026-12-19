using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.platform.window;
using mbi.window.core;
using mbiXaddin.Core.UI;
using mbiXaddin.Infrastructure.UI;
using Oxygen.Tokens;

namespace mbi.gallery
{
    /// <summary>
    /// MOCK (#887, never merges): the dialog family inside the mbi window. G2, the window's confirm (#961), first; then a
    /// ribbon command's message with no window open; then each tone inside the window. The words are the product's
    /// (CommandDialogCopy, the Data button's), except G2's, a fixture for G1's Delete, which no product has yet.
    /// </summary>
    public static partial class WindowScenarios
    {
        public const string Surface887 = "Dialog887";

        private const string G2Title = "Delete \u201CBar schedule\u201D?";
        private const string G2Message = "Fixture: The page and its tables are removed from this workbook. This cannot be undone.";
        private const string G2Label = "Delete page";
        private const string G2Arabic = "\u0633\u062A\u064F\u062D\u0630\u0641 \u0627\u0644\u0635\u0641\u062D\u0629 \u0648\u062C\u062F\u0627\u0648\u0644\u0647\u0627 \u0645\u0646 \u0647\u0630\u0627 \u0627\u0644\u0645\u0635\u0646\u0641. (Fixture)";

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Form, Form> Over887 =
            new System.Runtime.CompilerServices.ConditionalWeakTable<Form, Form>();

        private static IEnumerable<(string, Func<WindowTheme>)> Packs887(bool all)
        {
            yield return ("clay-light", () => WindowTheme.From(PackRegistry.ClayLight));
            yield return ("clay-dark", () => WindowTheme.From(PackRegistry.ClayDark));
            if (!all) yield break;
            yield return ("mint-light", () => WindowTheme.From(PackRegistry.SupabaseLight));
            yield return ("mint-dark", () => WindowTheme.From(PackRegistry.SupabaseDark));
            yield return ("contrast", WindowTheme.Contrast);
        }

        public static IEnumerable<Scenario> Mock887()
        {
            ScenarioSize floor = ScenarioSize.Logical(WindowSizes.MinimumWidth, WindowSizes.MinimumHeight);
            ScenarioSize wide = Sizes[2];
            ScenarioSize[] both = { floor, wide };
            ScenarioSize[] only = { wide };

            // 1 · G2, the window's confirm.
            yield return Over("g2-today-clay-light", () => WindowTheme.From(PackRegistry.ClayLight), only, (w, t) =>
            {
                Form d = DialogScenarios.Buzzless(new ModernDialog(G2Message, G2Title, G2Label));
                d.StartPosition = FormStartPosition.Manual;
                d.Shown += (s, e) => d.Location = new Point(w.Left + (w.Width - d.Width) / 2, w.Top + (w.Height - d.Height) / 2);
                d.Show(w);
                return d;
            });
            foreach (var p in Packs887(true))
                yield return Over("g2-supabase-" + p.Item1, p.Item2, both,
                    (w, t) => AlertCard.ShowOver(w, t, AlertLook.Supabase, G2Title, G2Message, AlertAction.Destructive, G2Label));
            foreach (var p in Packs887(false))
                yield return Over("g2-fluent-" + p.Item1, p.Item2, both,
                    (w, t) => AlertCard.ShowOver(w, t, AlertLook.Fluent, G2Title, G2Message, AlertAction.Destructive, G2Label));
            yield return Over("g2-supabase-clay-light-arabic", () => WindowTheme.From(PackRegistry.ClayLight), only,
                (w, t) => AlertCard.ShowOver(w, t, AlertLook.Supabase, G2Title, G2Arabic, AlertAction.Destructive, G2Label));
            yield return Over("g2-supabase-clay-light-focus", () => WindowTheme.From(PackRegistry.ClayLight), only, (w, t) =>
            {
                AlertCard c = AlertCard.ShowOver(w, t, AlertLook.Supabase, G2Title, G2Message, AlertAction.Destructive, G2Label);
                c.Shown += (s, e) => { c.Activate(); c.Controls["cancel"].Focus(); };
                return c;
            });

            // 2 · A ribbon command's message with no window open: the Data button's own words.
            DialogCopy failed = CommandDialogCopy.Failed("sync your data", CommandDialogCopy.Count(3, "table") + " could not be updated.");
            DialogCopy offline = CommandDialogCopy.Offline("sync your data", "Your saved data stays available and fully usable.");
            DialogCopy updated = CommandDialogCopy.Updated("data", new[]
            {
                CommandDialogCopy.Detail("Updated", 4, "source"), CommandDialogCopy.Detail("Unchanged", 9, "source"),
                CommandDialogCopy.Detail("Tables", 62, "table"),
            }, footer: "The new data is in your sheets immediately.");
            yield return Alone("alone-today-error", () => DialogScenarios.Buzzless(new ModernDialog(failed.Body, failed.Title,
                MessageBoxIcon.Error, MessageBoxButtons.OK, MessageBoxDefaultButton.Button1, false)));
            foreach (var p in Packs887(true))
            {
                var theme = p.Item2;
                yield return Alone("alone-supabase-" + p.Item1 + "-error", () => Card(theme(), AlertLook.Supabase, failed, AlertAction.CloseOnly, null));
                if (p.Item1.StartsWith("clay", StringComparison.Ordinal))
                {
                    yield return Alone("alone-supabase-" + p.Item1 + "-warning", () => Card(theme(), AlertLook.Supabase, offline, AlertAction.CloseOnly, null));
                    yield return Alone("alone-supabase-" + p.Item1 + "-updated", () => Card(theme(), AlertLook.Supabase, updated, AlertAction.CloseOnly, null));
                    // The Update button's confirm (UpdateCommand.cs:223), its words as SX-367 names the action.
                    yield return Alone("alone-supabase-" + p.Item1 + "-confirm", () => Card(theme(), AlertLook.Supabase,
                        new DialogCopy("Install version 1.0.1.88?", "Fixture: A new version (1.0.1.88) is available. Excel restarts to finish installing it.", DialogTone.Info),
                        AlertAction.Primary, "Install update"));
                }
            }
            // Question 4: a tone mark before the title.
            yield return Alone("alone-mark-clay-light-error", () => Card(WindowTheme.From(PackRegistry.ClayLight), AlertLook.Supabase, failed, AlertAction.CloseOnly, null, 3));
            yield return Alone("alone-mark-clay-light-warning", () => Card(WindowTheme.From(PackRegistry.ClayLight), AlertLook.Supabase, offline, AlertAction.CloseOnly, null, 2));
            yield return Alone("alone-mark-clay-light-updated", () => Card(WindowTheme.From(PackRegistry.ClayLight), AlertLook.Supabase, updated, AlertAction.CloseOnly, null, 1));
            yield return Alone("alone-mark-clay-dark-error", () => Card(WindowTheme.From(PackRegistry.ClayDark), AlertLook.Supabase, failed, AlertAction.CloseOnly, null, 3));
            yield return Alone("alone-fluent-clay-light-error", () => Card(WindowTheme.From(PackRegistry.ClayLight), AlertLook.Fluent, failed, AlertAction.CloseOnly, null));

            // 3 · The same message inside an open window: the window opens to show it (Q1's option B), and each tone (Q3).
            foreach (var p in Packs887(false))
            {
                var theme = p.Item2;
                yield return new Scenario(Surface887, "window-banner-" + p.Item1, only, ShowMode.Modeless,
                    () => Open(theme(), page =>
                    {
                        page.Show(new PageBanner("sync-failed", failed.Body.Replace("\n\n", " "), BannerKind.Warning,
                            new[] { new PageAction("sync-again", "Sync again", null, new ButtonAction(() => { })) }));
                        page.Show(new PageBanner("offline", offline.Body.Replace("\n\n", " "), BannerKind.Info));
                    }, false, SidebarCollapse.Hidden, FixtureAccount), f => f.Visible, Markers, null);
                yield return Over("success-line-" + p.Item1, theme, only, (w, t) =>
                {
                    ((Held)w.Tag).View.ShowLine(new LineMessage(LineState.Ready, "Your data have been updated: 4 sources, 62 tables."));
                    return null;
                });
                yield return Over("success-toast-" + p.Item1, theme, only,
                    (w, t) => AlertCard.ShowToast(w, t, "Your data have been updated", "4 sources, 62 tables."));
            }
        }

        private static AlertCard Card(WindowTheme theme, AlertLook look, DialogCopy copy, AlertAction action, string label, int mark = 0) =>
            AlertCard.Alone(theme, look, copy.Title, copy.Body, action, label, mark);

        private static Scenario Alone(string state, Func<Form> open) =>
            new Scenario(Surface887, state, new[] { ScenarioSize.Content }, ShowMode.Modeless, open,
                f => f.Visible && f.Opacity >= 1.0, f => new[] { new Marker("The dialog", f) }, null);

        private static Scenario Over(string state, Func<WindowTheme> theme, ScenarioSize[] sizes, Func<Form, WindowTheme, Form> show)
        {
            WindowTheme made = null;
            return new Scenario(Surface887, state, sizes, ShowMode.Modeless,
                () => Open(made = theme(), null, false, SidebarCollapse.Hidden, FixtureAccount),
                form => form.Visible && (!Over887.TryGetValue(form, out Form c) || (c.Visible && c.Opacity >= 1.0)),
                form => Markers887(form),
                form =>
                {
                    Action go = () =>
                    {
                        Form shown = show(form, made);
                        if (shown != null) Over887.Add(form, shown);
                    };
                    if (form.Visible) form.BeginInvoke(go);
                    else form.Shown += (s, e) => form.BeginInvoke(go);
                });
        }

        private static IEnumerable<Marker> Markers887(Form form)
        {
            yield return new Marker("The window", form);
            if (Over887.TryGetValue(form, out Form c)) yield return new Marker("The dialog", c);
        }
    }
}

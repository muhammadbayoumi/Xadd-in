using mbi.window.core;

namespace mbi.platform.window
{
    /// <summary>
    /// The words the window itself puts on its own buttons, for their tooltips and accessible names: an icon button is
    /// named (titlebar-design; Supabase pairs an icon with words). A product's buttons bring their own label. Claude's words
    /// were not measured, so they come from Fluent where it names the control, as the owner's source rule has it for what
    /// Claude lacks (#306 -7800605080).
    /// </summary>
    internal static class WindowWords
    {
        /// <summary>
        /// The window's words for a button whose use is not decided yet, or that has no action yet, where the core leaves
        /// the reason to the window (<see cref="ButtonSlot.ReasonText"/>). Supabase's copywriting: say what is true, plainly.
        /// </summary>
        public const string NotDecided = "Not available yet";

        /// <summary>The window's name for one of its own buttons, by its id in the button list (#267).</summary>
        /// <param name="id">The button's id.</param>
        /// <param name="open">For the sidebar toggle: whether the sidebar shows open now, so a press closes it.</param>
        public static string Of(string id, bool open = false)
        {
            switch (id)
            {
                case WindowButtons.MenuId: return "Menu";
                // Fluent 2's Nav: "Collapse navigation" and "Expand navigation" (#181's map, row A1, [F-NAV]).
                case WindowButtons.SidebarToggleId: return open ? "Collapse navigation" : "Expand navigation";
                case NavigationButtons.BackId: return "Back";
                case NavigationButtons.ForwardId: return "Forward";
                // B1a's top block: Claude's own sidebar words, as the window study lists them (oxygen#7,
                // drafts/mbi-window/parts/buttons.md, rows B1a).
                case WindowButtons.NewId: return "New";
                case WindowButtons.SearchId: return "Search";
                case WindowButtons.ProjectsId: return "Projects";
                case WindowButtons.ArtifactsId: return "Artifacts";
                case WindowButtons.PluginsId: return "Plugins";
                case WindowButtons.SidebarMoreId: return "More";
                // B2: the account button, as #181's map names the row and Supabase's sidebar footer names its first item
                // (sidebar.mdx@86c813ec:629).
                case WindowButtons.AccountId: return "Account";
                // MOCK (#961): G4's, G1's and A2's words, Claude's as the window study lists them (oxygen#7, buttons.md).
                case "g4.settings": return "Settings";
                case "g4.usage": return "Usage";
                case "g4.language": return "Language";
                case "g4.help": return "Help";
                case "g4.feedback": return "Send feedback";
                case "g4.upgrade": return "Upgrade plan";
                case "g4.get-apps": return "Get apps and extensions";
                case "g4.log-out": return "Log out";
                case "g1.share": return "Share";
                case "g1.export": return "Export";
                case "g1.open-in-web": return "Open in web";
                case "g1.pin": return "Pin";
                case "g1.install-as-app": return "Install as app";
                case "g1.rename": return "Rename";
                case "g1.duplicate": return "Duplicate";
                case "g1.add-to-project": return "Add to project";
                case "g1.refresh": return "Refresh";
                case "g1.details": return "Details";
                case "g1.give-feedback": return "Give feedback";
                case "g1.delete": return "Delete";
                case "a2.more": return "More actions";
                case "a2.share": return "Share";
                case "a2.main": return "Main action";
                case "f1.close": return "Close";
                default: return id;
            }
        }
    }
}

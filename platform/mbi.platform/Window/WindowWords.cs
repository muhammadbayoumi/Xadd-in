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

        /// <summary>F1.1's tooltip, F's × (W-S6 part 5b, #1043): oxygen buttons.md F1; the stage-4 reference sheet, marker 4.</summary>
        public const string CloseSettingsTip = "Close (Esc)";

        /// <summary>A banner's × (W-S6 part 3, #903): Fluent InfoBar's close button, named "Close".</summary>
        public const string CloseBanner = "Close";

        /// <summary>The default action UI Automation names for a drawn button (MSAA's "Press", as a Button reports).</summary>
        public const string Press = "Press";

        /// <summary>
        /// The name of A2.3's chevron, which opens the menu of the page's export's alternatives, and of that menu: the seam
        /// agreed on #1167 (2026-12-20, for #1191).
        /// </summary>
        public const string ExportOptions = "Export options";

        /// <summary>The default action UI Automation names for a drop-down button whose menu is closed (MSAA's "Open").</summary>
        public const string Open = "Open";

        /// <summary>The default action UI Automation names for a drop-down button whose menu is open (MSAA's "Close").</summary>
        public const string Close = "Close";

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
                // D1, A2.4 and the menus G5 and G6 (W-S6 part 4, #900): Claude's own words, as the owner's screenshot shows
                // them (#306 -7749688133) and the study lists them (oxygen#7, buttons.md, rows D1, G5, G6).
                case WindowButtons.ActivityToggleId: return open ? "Hide activity" : "Show activity";
                case WindowButtons.OpenTabId: return "Open a tab";
                case WindowButtons.MoveId: return "Move to";
                case WindowButtons.SidePaneToggleId: return open ? "Hide side pane" : "Show side pane";
                case WindowButtons.TabMenuId: return "Tab menu";
                case WindowButtons.ChangesTabId: return "Changes";
                case WindowButtons.BrowserTabId: return "Browser";
                case WindowButtons.FilesTabId: return "Files";
                case WindowButtons.TerminalTabId: return "Terminal";
                case WindowButtons.SideChatTabId: return "Side chat";
                case WindowButtons.ArtifactsTabId: return "Artifacts";
                case WindowButtons.PaneLeftId: return "Left";
                case WindowButtons.PaneRightId: return "Right";
                case WindowButtons.PaneTopId: return "Top";
                case WindowButtons.PaneBottomId: return "Bottom";
                case WindowButtons.ExpandId: return open ? "Restore" : "Expand";
                case WindowButtons.NewWindowId: return "Move to new window";
                // A2 and the menus G1 and G4 (W-S6 part 5, #961): Claude's own words, as the study lists them (oxygen#7,
                // buttons.md, rows A2, G1, G4).
                case WindowButtons.TitleMenuId: return "Page menu";
                case WindowButtons.MainId: return "Main action";
                case WindowButtons.ShareId: return "Share";
                case WindowButtons.MoreId: return "More actions";
                case WindowButtons.SettingsId: return "Settings";
                case "g4.usage": return "Usage";
                case WindowButtons.LanguageId: return "Language";
                case WindowButtons.HelpId: return "Help";
                case "g4.feedback": return "Send feedback";
                case "g4.log-out": return "Log out";
                case "g1.share": return "Share";
                case "g1.export": return "Export";
                case "g1.pin": return "Pin";
                case "g1.rename": return "Rename";
                case "g1.duplicate": return "Duplicate";
                case WindowButtons.AddToProjectId: return "Add to project";
                case "g1.refresh": return "Refresh";
                case "g1.details": return "Details";
                case "g1.give-feedback": return "Give feedback";
                case WindowButtons.DeleteId: return "Delete";
                // F1.1, F's × (W-S6 part 5b, #1043): Claude's own word, as the study lists it (oxygen#7, buttons.md, row F1.1).
                case "f1.close": return "Close";
                default: return id;
            }
        }
    }
}

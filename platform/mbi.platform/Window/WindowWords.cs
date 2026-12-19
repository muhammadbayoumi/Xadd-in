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

        /// <summary>A banner's × (W-S6 part 3, #903): Fluent InfoBar's close button, named "Close".</summary>
        public const string CloseBanner = "Close";

        /// <summary>The default action UI Automation names for a drawn button (MSAA's "Press", as a Button reports).</summary>
        public const string Press = "Press";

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
                default: return id;
            }
        }
    }
}

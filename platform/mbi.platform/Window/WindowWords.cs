using mbi.window.core;

namespace mbi.platform.window
{
    /// <summary>
    /// The words the window itself puts on its own buttons and states in parts A and E, for their tooltips and
    /// accessible names (an icon button is named: titlebar-design; Supabase pairs an icon with words). A product's
    /// buttons bring their own label. Each source is on W-S6 part 1's reference sheet (#306).
    /// </summary>
    internal static class WindowWords
    {
        /// <summary>The window's name for one of its own buttons, by its id in the button list (#267).</summary>
        public static string Of(string id, bool on = false)
        {
            switch (id)
            {
                case "a1.menu": return "Menu";
                // Supabase Studio's sidebar button: "Collapse sidebar" / "Expand sidebar" (CollapseButton.tsx@86c813ec:20-51).
                case "a1.sidebar-toggle": return on ? "Collapse sidebar" : "Expand sidebar";
                case NavigationButtons.BackId: return "Back";
                case NavigationButtons.ForwardId: return "Forward";
                case "a2.share": return "Share";
                case "a2.activity-toggle": return on ? "Hide activity" : "Show activity";
                case "a2.more": return "More actions";
                case "e1.retry": return "Retry";
                case "e2.action": return "Run";
                default: return id;
            }
        }

        /// <summary>
        /// The window's words for a button whose use is not decided yet, where the core leaves the reason to the window
        /// (ButtonSlot.ReasonText). Supabase's copywriting: say what is true, plainly.
        /// </summary>
        public const string NotDecided = "Not available yet";

        /// <summary>
        /// E1's words for the line's state, then the product's few words after a middle dot. The states' words are the
        /// approved parts page's (oxygen drafts/mbi-window/parts, E1: "Ready, Loading, ... Waiting for Excel").
        /// </summary>
        public static string Line(LineMessage message, string host)
        {
            string state;
            switch (message.State)
            {
                case LineState.Loading: state = "Loading"; break;
                case LineState.Running: state = "Running"; break;
                case LineState.WaitingForHost: state = "Waiting for " + host; break;
                default: state = "Ready"; break;
            }
            return message.Words == null ? state : state + " · " + message.Words;
        }
    }
}

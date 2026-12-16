using System.Drawing;
using mbi.platform.window;
using Oxygen.Tokens;

namespace mbi.gallery
{
    /// <summary>A theme the table editor is drawn in: its name in the scenario, and its colours from Oxygen's tokens.</summary>
    public sealed class EditorTheme
    {
        private EditorTheme(string name, Pack pack, bool nativeHeaders)
        {
            Name = name;
            Pack = pack;
            Tokens = new WinFormsColors(pack.Colors);
            Colours = Build(pack, Tokens, nativeHeaders);
        }

        /// <summary>
        /// Light: Clay's light pack, the headers left to Windows (D16). The window follows Claude's desktop window, so its pack
        /// is Clay (Oxygen's rule <c>app-window-follows-claude</c>, decision 0029; mbi-design-profile.md lines 63-70).
        /// </summary>
        public static readonly EditorTheme Light = new EditorTheme("light", PackRegistry.ClayLight, nativeHeaders: true);

        /// <summary>Dark: Clay's dark pack; Windows' themed headers are light only, so they take the pack's colours.</summary>
        public static readonly EditorTheme Dark = new EditorTheme("dark", PackRegistry.ClayDark, nativeHeaders: false);

        public static readonly EditorTheme[] Both = { Light, Dark };

        public string Name { get; }

        public Pack Pack { get; }

        public WinFormsColors Tokens { get; }

        public TableEditorColours Colours { get; }

        /// <summary>
        /// The owner's colours for a cell, a row added and a row deleted waiting for Excel (#147, after Supabase's
        /// <c>apps/studio/styles/grid.css@86c813ec:48-91</c>), mapped to Clay's tokens of the same names: warning-300 at 0.75
        /// with warning-600 text; brand-200 at 0.3; destructive-300 at 0.3. With the text marks, an added row's text is
        /// brand-link and its edge brand-default; a deleted row's text, strikethrough and edge are destructive-default.
        /// The flat delete button: its × in foreground-muted, accent under the pointer («a hovered row», Oxygen's
        /// contract/roles.json), tertiary pressed (the strongest translucent fill), and tertiary-foreground when off.
        /// The skeleton is <c>bg-muted</c> (<c>packages/ui/src/components/shadcn/ui/skeleton.tsx@86c813ec:4</c>). Every
        /// translucent token is laid over the background, because GDI+ fills a cell opaque.
        /// </summary>
        private static TableEditorColours Build(Pack pack, WinFormsColors t, bool nativeHeaders)
        {
            Color background = t.Background;
            return new TableEditorColours(
                pack.Appearance == "dark",
                background,
                t.Foreground,
                TableEditorColours.Over(background, t.Border, 1),
                nativeHeaders ? (Color?)null : t.Secondary,
                nativeHeaders ? (Color?)null : t.Foreground,
                TableEditorColours.Over(background, t.Warning300, 0.75),
                t.Warning600,
                TableEditorColours.Over(background, t.Brand200, 0.3),
                t.BrandLink,
                t.BrandDefault,
                TableEditorColours.Over(background, t.Destructive300, 0.3),
                t.DestructiveDefault,
                t.DestructiveDefault,
                t.MutedForeground,
                TableEditorColours.Over(background, t.Accent, 1),
                TableEditorColours.Over(background, t.Tertiary, 1),
                t.TertiaryForeground,
                TableEditorColours.Over(background, t.Muted, 1));
        }
    }
}

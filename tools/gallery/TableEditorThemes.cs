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
            Colours = Build(Tokens, nativeHeaders);
        }

        /// <summary>Light: Supabase's light pack, the headers left to Windows (D16).</summary>
        public static readonly EditorTheme Light = new EditorTheme("light", PackRegistry.SupabaseLight, nativeHeaders: true);

        /// <summary>Dark: Supabase's dark pack; Windows' themed headers are light only, so they take the pack's colours.</summary>
        public static readonly EditorTheme Dark = new EditorTheme("dark", PackRegistry.SupabaseDark, nativeHeaders: false);

        public static readonly EditorTheme[] Both = { Light, Dark };

        public string Name { get; }

        public Pack Pack { get; }

        public WinFormsColors Tokens { get; }

        public TableEditorColours Colours { get; }

        /// <summary>
        /// The owner's colours for a cell, a row added and a row deleted waiting for Excel (#147, after Supabase's
        /// <c>apps/studio/styles/grid.css@86c813ec:48-77</c>): warning-300 at 0.75 with warning-600 text; brand-200 at 0.3;
        /// destructive-300 at 0.3. The edge variant's edge is warning-600. The skeleton is Supabase's <c>bg-muted</c>
        /// (<c>packages/ui/src/components/shadcn/ui/skeleton.tsx@86c813ec:4</c>). Every translucent token is laid over the
        /// background, because GDI+ fills a cell opaque.
        /// </summary>
        private static TableEditorColours Build(WinFormsColors t, bool nativeHeaders)
        {
            Color background = t.Background;
            return new TableEditorColours(
                background,
                t.Foreground,
                TableEditorColours.Over(background, t.Border, 1),
                nativeHeaders ? (Color?)null : t.Secondary,
                nativeHeaders ? (Color?)null : t.Foreground,
                TableEditorColours.Over(background, t.Warning300, 0.75),
                t.Warning600,
                t.Warning600,
                TableEditorColours.Over(background, t.Brand200, 0.3),
                TableEditorColours.Over(background, t.Destructive300, 0.3),
                TableEditorColours.Over(background, t.Muted, 1));
        }
    }
}

using System.Drawing;
using mbi.platform.window;
using Oxygen.Tokens;

namespace mbi.gallery
{
    /// <summary>
    /// The owner's choice of how a row is marked in Clay (#147 items 5-8, stage 3 reopened): three mappings, drawn side by
    /// side and not picked. Each keeps a cue that is not colour alone: a deleted row is struck through, an added row has
    /// an edge, a row with a finding has Windows' error glyph.
    /// </summary>
    public enum RowRoles
    {
        /// <summary>
        /// (A) Supabase's tints: an added row info at 0.1 with a border-info edge (Clay has no success role and no
        /// info-200/300); a deleted row destructive at 0.15, three times an error row's; an error row destructive at 0.05
        /// and a warning row warning at 0.05, as UnifiedLogs.utils.ts@86c813ec:93-104 (bg-destructive/5, bg-warning/5).
        /// </summary>
        A,

        /// <summary>
        /// (B) No tints: the text of the row in its role's darkest token (info, which Clay has no -600 of;
        /// destructive-600; warning-600), and a leading edge in the same token.
        /// </summary>
        B,

        /// <summary>
        /// (C) The session's own: no tints and the text kept in foreground; only a leading edge in the role's border token
        /// (border-info, border-destructive, border-warning), the tokens Clay defines for edges.
        /// </summary>
        C,
    }

    /// <summary>A theme the table editor is drawn in: its name in the scenario, and its colours from Oxygen's tokens.</summary>
    public sealed class EditorTheme
    {
        private readonly bool _nativeHeaders;

        private EditorTheme(string name, Pack pack, bool nativeHeaders)
        {
            Name = name;
            Pack = pack;
            _nativeHeaders = nativeHeaders;
            Tokens = new WinFormsColors(pack.Colors);
            Colours = ColoursFor(RowRoles.A);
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

        /// <summary>The colours the states are drawn in: row roles (A), only so that every state has one; the owner picks.</summary>
        public TableEditorColours Colours { get; }

        public EditorTheme Other => this == Light ? Dark : Light;

        /// <summary>
        /// The editor's colours with one of the row-role mappings. The waiting cell is the owner's #147 fill, Supabase's
        /// warning-300 at 0.75 with warning-600 text (grid.css@86c813ec:47-51). The flat delete button: its × in
        /// foreground-muted, accent under the pointer («a hovered row», Oxygen's contract/roles.json), tertiary pressed,
        /// tertiary-foreground when off. The skeleton is <c>bg-muted</c> (skeleton.tsx@86c813ec:4). The row menu is the
        /// popover, accent on the item under the pointer. Dark headers are secondary, with an edge in input (the role of a
        /// control's border) so they separate from the rows (#147 item 29). Every translucent token is laid over what is
        /// under it, because GDI+ fills a cell opaque.
        /// </summary>
        public TableEditorColours ColoursFor(RowRoles roles)
        {
            WinFormsColors t = Tokens;
            Color bg = t.Background;
            Color popover = TableEditorColours.Over(bg, t.Popover, 1);
            return new TableEditorColours(
                Pack.Appearance == "dark",
                bg,
                t.Foreground,
                TableEditorColours.Over(bg, t.Border, 1),
                _nativeHeaders ? (Color?)null : t.Secondary,
                _nativeHeaders ? (Color?)null : t.Foreground,
                _nativeHeaders ? (Color?)null : TableEditorColours.Over(t.Secondary, t.Input, 1),
                TableEditorColours.Over(bg, t.Warning300, 0.75),
                t.Warning600,
                Added(roles), Deleted(roles), Error(roles), Warning(roles),
                t.MutedForeground,
                TableEditorColours.Over(bg, t.Accent, 1),
                TableEditorColours.Over(bg, t.Tertiary, 1),
                t.TertiaryForeground,
                TableEditorColours.Over(bg, t.Muted, 1),
                popover,
                t.Foreground,
                TableEditorColours.Over(popover, t.Accent, 1),
                TableEditorColours.Over(popover, t.Border, 1),
                t.TertiaryForeground);
        }

        private RowRole Added(RowRoles roles)
        {
            WinFormsColors t = Tokens;
            switch (roles)
            {
                case RowRoles.A: return new RowRole(TableEditorColours.Over(t.Background, t.Info, 0.1), t.Foreground, t.BorderInfo);
                case RowRoles.B: return new RowRole(t.Background, t.Info, t.Info);
                default: return new RowRole(t.Background, t.Foreground, t.BorderInfo);
            }
        }

        private RowRole Deleted(RowRoles roles)
        {
            WinFormsColors t = Tokens;
            switch (roles)
            {
                case RowRoles.A: return new RowRole(TableEditorColours.Over(t.Background, t.Destructive, 0.15), t.Foreground, null);
                case RowRoles.B: return new RowRole(t.Background, t.Destructive600, t.Destructive600);
                default: return new RowRole(t.Background, t.Foreground, t.BorderDestructive);
            }
        }

        private RowRole Error(RowRoles roles)
        {
            WinFormsColors t = Tokens;
            switch (roles)
            {
                case RowRoles.A: return new RowRole(TableEditorColours.Over(t.Background, t.Destructive, 0.05), t.Foreground, null);
                case RowRoles.B: return new RowRole(t.Background, t.Destructive600, t.Destructive600);
                default: return new RowRole(t.Background, t.Foreground, t.BorderDestructive);
            }
        }

        private RowRole Warning(RowRoles roles)
        {
            WinFormsColors t = Tokens;
            switch (roles)
            {
                case RowRoles.A: return new RowRole(TableEditorColours.Over(t.Background, t.Warning, 0.05), t.Foreground, null);
                case RowRoles.B: return new RowRole(t.Background, t.Warning600, t.Warning600);
                default: return new RowRole(t.Background, t.Foreground, t.BorderWarning);
            }
        }
    }
}

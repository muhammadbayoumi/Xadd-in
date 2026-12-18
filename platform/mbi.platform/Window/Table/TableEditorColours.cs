using System;
using System.Drawing;
using mbi.platform.designsystem;
using Oxygen.Tokens;

namespace mbi.platform.window
{
    /// <summary>
    /// The colours a <see cref="TableEditor"/> draws in (W-S7, #147): one Oxygen pack's roles (oxygen.json, v0.1.0, #626),
    /// each translucent role laid over what is under it, because GDI+ fills a cell opaque. Windows draws the rest of the
    /// grid natively (D16). A Windows contrast theme takes Windows' own colours instead; the editor decides that itself.
    /// Which role each part takes is on W-S7's reference sheet (docs/platform/pages/2026-12-16-ws7-stage6/SHEET.md).
    /// </summary>
    public sealed class TableEditorColours
    {
        private TableEditorColours(string name, bool dark, Color background, Color foreground, Color gridLine,
            Color? headerBack, Color? headerFore, Color? headerEdge,
            Color deleteFore, Color deleteHover, Color deletePressed, Color deleteOff, Color skeleton)
        {
            Name = name;
            Dark = dark;
            Background = background;
            Foreground = foreground;
            GridLine = gridLine;
            HeaderBack = headerBack;
            HeaderFore = headerFore;
            HeaderEdge = headerEdge;
            DeleteFore = deleteFore;
            DeleteHover = deleteHover;
            DeletePressed = deletePressed;
            DeleteOff = deleteOff;
            Skeleton = skeleton;
        }

        /// <summary>
        /// Makes the editor's colours from one of Oxygen's packs. A light pack leaves the headers to Windows (D16); Windows'
        /// themed headers are light only, so a dark pack draws them in <c>secondary</c>, with an edge in <c>input</c> under
        /// them, the role of a control's border, so they part from the rows (#147 item 29).
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="pack"/> is null.</exception>
        public static TableEditorColours From(Pack pack)
        {
            if (pack == null) throw new ArgumentNullException(nameof(pack));
            var t = new WinFormsColors(pack.Colors);
            bool dark = pack.Appearance == "dark";
            Color bg = t.Background;
            Color secondary = Over(bg, t.Secondary);
            return new TableEditorColours(
                pack.Id,
                dark,
                bg,
                Over(bg, t.Foreground),
                Over(bg, t.Border),
                dark ? secondary : (Color?)null,
                dark ? Over(secondary, t.Foreground) : (Color?)null,
                dark ? Over(secondary, t.Input) : (Color?)null,
                // The flat × (Oxygen rule app-window-table-delete-flat, decision 0036; the owner's «(b) Flat, in Clay
                // colours», #147 -7768873517): foreground-muted at rest, accent under the pointer («a hovered row»,
                // Oxygen's contract/roles.json), tertiary pressed, tertiary-foreground when a rule turns it off.
                Over(bg, t.MutedForeground),
                Over(bg, t.Accent),
                Over(bg, t.Tertiary),
                Over(bg, t.TertiaryForeground),
                // The skeleton is bg-muted (skeleton.tsx@86c813ec:4; W-S5, #181).
                Over(bg, t.Muted));
        }

        /// <summary>The pack's id ("clay.light").</summary>
        public string Name { get; }

        /// <summary>Whether the pack is dark: Windows' own parts of the grid are then asked for their dark look.</summary>
        public bool Dark { get; }

        /// <summary><c>background</c>: the cells' and the empty area's fill.</summary>
        public Color Background { get; }

        /// <summary><c>foreground</c>: the cells' text.</summary>
        public Color Foreground { get; }

        /// <summary><c>border</c>: the lines between cells.</summary>
        public Color GridLine { get; }

        /// <summary>The headers' fill, or <c>null</c> when Windows draws the headers.</summary>
        public Color? HeaderBack { get; }

        /// <summary>The headers' text, or <c>null</c> when Windows draws the headers.</summary>
        public Color? HeaderFore { get; }

        /// <summary>The line under the column headers when the pack draws them, or <c>null</c>.</summary>
        public Color? HeaderEdge { get; }

        /// <summary><c>foreground-muted</c>: the flat ×.</summary>
        public Color DeleteFore { get; }

        /// <summary><c>accent</c>: the flat ×'s block under the pointer.</summary>
        public Color DeleteHover { get; }

        /// <summary><c>tertiary</c>: the flat ×'s block while it is pressed.</summary>
        public Color DeletePressed { get; }

        /// <summary><c>tertiary-foreground</c>: the flat × when a rule turns it off.</summary>
        public Color DeleteOff { get; }

        /// <summary><c>muted</c>: the loading skeleton's blocks.</summary>
        public Color Skeleton { get; }

        private static Color Over(Color under, Color over) => PackColours.Over(under, over);
    }
}

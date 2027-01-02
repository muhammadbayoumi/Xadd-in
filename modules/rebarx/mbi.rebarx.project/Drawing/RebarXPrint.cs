using System.Collections.Generic;
using mbi.platform.drawing;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>
    /// The CAD names and paper widths shared by the sheets and standalone reports. The reinforcement prints thick and the
    /// concrete outline thin, as ISO 3766 draws them, at ISO 128-20 line group 0.5's two weights: the owner's choice (#1106
    /// issuecomment-7886138002, Q1). The spiral prints at its own width wherever its drawing sizes it (#1518
    /// issuecomment-7963469031, choice D).
    /// </summary>
    internal static class RebarXPrint
    {
        internal static readonly PrintPalette Palette = new PrintPalette("RX-",
            new[] { "drawing.bar", "drawing.bar.1", "drawing.bar.2", "drawing.bar.3", "drawing.bar.4",
                PileRoles.Ring, PileRoles.Spiral }, new[] { PileRoles.Spiral, PileRoles.Ring });

        internal static Sheet Sheet(SheetSize size, IReadOnlyList<Viewport> viewports)
            => new Sheet(size, viewports, Palette);

        internal static readonly double BorderMm = Palette.WeightMm(SheetRoles.TableBorder);
        internal static readonly double RuleMm = Palette.WeightMm(SheetRoles.TableRule);

        // The warnings report uses a finer divider than a drawing's table rules.
        internal const double WarningRuleMm = 0.13;
    }
}

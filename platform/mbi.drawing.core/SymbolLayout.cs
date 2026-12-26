using System;
using System.Globalization;

namespace mbi.platform.drawing
{
    /// <summary>
    /// A symbol's proportions, as shares of its size, with y up, and a scale bar's text: the one source the screen
    /// (<c>SceneRenderer</c>), the PDF writer (<see cref="pdf.SheetPdf"/>, #1257) and the CAD writer (mbi.cad's
    /// SheetCad, #1200) all draw a north arrow and a scale bar from.
    /// </summary>
    internal static class SymbolLayout
    {
        /// <summary>
        /// A north arrow's filled head, as (across, up) shares of the size about the anchor: its tip, its right barb, the
        /// notch and its left barb.
        /// </summary>
        internal static readonly (double Across, double Up)[] NorthArrowHead =
        {
            (0, 0.5), (0.25, -0.5), (0, -0.25), (-0.25, -0.5),
        };

        /// <summary>A north arrow's N: its em as a share of the size; its bottom centre sits on the head's tip.</summary>
        internal const double NorthEm = 0.4;

        /// <summary>How far a scale bar's end ticks reach each way from its line, as a share of its size (its length).</summary>
        internal const double ScaleBarTick = 1.0 / 6;

        /// <summary>A scale bar's text: its em as a share of the size.</summary>
        internal const double ScaleBarEm = 1.0 / 3;

        /// <summary>How far above the line a scale bar's text has its bottom centre, as a share of the size.</summary>
        internal const double ScaleBarTextLift = 1.0 / 6;

        /// <summary>What a scale bar <paramref name="metres"/> long says: its length in metres, to the millimetre.</summary>
        internal static string ScaleBarText(double metres)
            => Math.Round(metres, 3, MidpointRounding.AwayFromZero).ToString("0.###", CultureInfo.InvariantCulture) + " m";

        /// <summary>What a scale bar <paramref name="pixels"/> long in <paramref name="view"/> says.</summary>
        internal static string ScaleBarText(ViewTransform view, double pixels) => ScaleBarText(view.DeviceToWorldLength(pixels));
    }
}

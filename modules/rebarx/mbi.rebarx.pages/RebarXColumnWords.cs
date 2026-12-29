using System.Globalization;
using mbi.rebarx.core;

namespace mbi.rebarx.ui
{
    /// <summary>Where the italic values in RebarX's tables and Cage's type line come from.</summary>
    internal static class RebarXColumnWords
    {
        internal const string Cover = "The Cover in Settings, as this pile type gives none of its own.";
        internal static readonly string BottomCover = "The Bottom cover in Settings, or "
            + PilePreferences.DefaultBottomCover.ToString(CultureInfo.InvariantCulture) + " mm where that is blank too.";
        internal const string PileCount = "Counted from Piles: one for each pile of this type.";
        internal const string CslTubes = "One tube for each 300 mm of the Diameter or part of it, at least 4 and at most 8.";
        internal const string MassPerPile = "The mass of one pile's bars, as the bar schedule lists them, laps included.";
        internal const string Mass = "The mass of the bars in all the piles of this type, as the bar schedule lists them.";
        internal const string Checks = "How many errors and warnings this pile type has. The Issues tab lists them.";
        internal const string Span = "Where the zone starts and ends, measured down from the top of the cage.";
        internal const string ClearSpacing = "The smallest clear distance between neighbouring bars or bundles in this zone, laps not counted.";
        internal const string Turns = "The spiral's turns in this zone, with any end turns and any lap with the zone or cage above or below.";
        internal const string SpiralLength = "The length of these turns along the bar, without the laps that join one stock bar to the next.";
        internal const string Bars = "The spiral bars this zone takes in one pile. In brackets, the last bar's length in each cage, in mm.";
        internal const string Rings = "The rings this zone takes in one pile. A ring where two zones meet is counted in the upper one.";
        internal const string CutLength = "The length of the bar for one ring, lap included. More than one where the longitudinal bars change size.";
        internal const string SettingsChoice = "Left blank, so RebarX takes this choice.";
    }
}

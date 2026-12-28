using System;
using System.Globalization;

namespace mbi.stationx.ui
{
    /// <summary>Read-only chainages. Inputs and the saved model remain numbers in metres.</summary>
    internal static class StationDisplay
    {
        internal static string FormatStation(double station)
        {
            if (double.IsNaN(station) || double.IsInfinity(station)) return "—";
            // Format once before splitting to carry a rounded 999.9999 to the next kilometre.
            string metres = Math.Abs(station).ToString("0000.000", CultureInfo.InvariantCulture);
            int split = metres.Length - 7;
            return (station < 0 && metres != "0000.000" ? "-" : "") + metres.Insert(split, "+");
        }
    }
}

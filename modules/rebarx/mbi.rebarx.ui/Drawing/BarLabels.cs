using System;
using System.Collections.Generic;
using System.Globalization;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>
    /// The words a bar of sheet 2 is labelled with, in the owner's one label form (#1230 -7905884133, round 2, note 4):
    /// «04 · 10 H25 · L = 12,000» (H since #1386). A bar's mark's number comes first, then its count and bar, then its length. A callout may
    /// leave an end off, never change the order (s2:384-387, label()). "s2" is
    /// docs/rebarx/pages/2026-12-21-sheet-2-content/build.py (rev 7).
    /// </summary>
    internal static class BarLabels
    {
        /// <summary>What joins a label's parts: a space, a middle dot, a space.</summary>
        private const string Dot = " \u00B7 ";

        /// <summary>
        /// A mark's number: the part after its last dash, as the sheet writes a mark on its own (s2:271, num()). "P1-04"
        /// gives "04"; a mark with no dash is returned whole.
        /// </summary>
        /// <param name="mark">The bar's mark, such as "P1-04".</param>
        /// <exception cref="ArgumentNullException"><paramref name="mark"/> is null.</exception>
        internal static string Number(string mark)
        {
            if (mark == null) throw new ArgumentNullException(nameof(mark));
            return mark.Substring(mark.LastIndexOf('-') + 1);
        }

        /// <summary>
        /// A bar's label in the one form: the mark's number, then <paramref name="countAndBar"/> where it is given (such as
        /// "10 H25" or "1 H12 @2000"), then "L = " and the length where it is given, a comma for its thousands. A null or
        /// empty part is left out and the others keep their order. Every number is written in the invariant culture.
        /// </summary>
        /// <param name="mark">The bar's mark, such as "P1-04".</param>
        /// <param name="countAndBar">How many of the bar a pile takes and its size; null or empty to leave it out.</param>
        /// <param name="length">The bar's cut length, mm; null to leave it out.</param>
        /// <exception cref="ArgumentNullException"><paramref name="mark"/> is null.</exception>
        internal static string Of(string mark, string countAndBar, int? length)
        {
            var parts = new List<string> { Number(mark) };
            if (!string.IsNullOrEmpty(countAndBar)) parts.Add(countAndBar);
            if (length.HasValue) parts.Add("L = " + length.Value.ToString("#,0", CultureInfo.InvariantCulture));
            return string.Join(Dot, parts);
        }

        /// <summary>
        /// A bar's size as the sheet writes it: the reference's steel letter (<see cref="BarShapes.SteelLetter"/>, H in BS
        /// 8666:2005) and the size, H25 or H12, in the invariant culture. The owner chose H everywhere (#1386), in place of
        /// the s2 page's T.
        /// </summary>
        /// <param name="bar">The bar's diameter, mm.</param>
        /// <param name="reference">The project's bar-shapes reference, which gives the letter.</param>
        internal static string Bar(double bar, BarShapeReference reference)
        {
            return BarShapes.SteelLetter(reference) + bar.ToString("g", CultureInfo.InvariantCulture);
        }
    }
}

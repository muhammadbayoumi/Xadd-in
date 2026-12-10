using System;

namespace mbi.platform.editing
{
    /// <summary>
    /// The one rule for matching a header (design 3.6.3): trimmed at both ends, then compared ordinally and ignoring
    /// case; a space inside a header is part of it. A column's header, a key header, a header read from the sheet and a
    /// header asked of a row all go through it, so no two places can come to disagree about which column a header names.
    /// </summary>
    internal static class TableHeaders
    {
        /// <summary>Compares two headers that are already normalised.</summary>
        internal static readonly StringComparer Comparer = StringComparer.OrdinalIgnoreCase;

        /// <summary>A header as it is compared: without the white space at its ends. <c>null</c> stays <c>null</c>.</summary>
        internal static string Normalize(string header)
        {
            return header?.Trim();
        }
    }
}

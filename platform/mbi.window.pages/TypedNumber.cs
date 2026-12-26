using System;
using System.Globalization;
using System.Linq;

namespace mbi.platform.window
{
    /// <summary>
    /// Reads a number the user typed or pasted, in every window (#2059). A group separator counts only where it parts the groups
    /// of the user's format, so a comma in the wrong place is no number, never another one: with an English format
    /// "512343,80" is not 51234380. It guesses no decimal sign either, as only the user knows what "1,5" meant.
    /// </summary>
    public static class TypedNumber
    {
        /// <summary>Whether a text is a number in this format, and which.</summary>
        /// <param name="text">The text, with spaces round it or not.</param>
        /// <param name="format">The user's separators, signs and group sizes.</param>
        /// <param name="number">The number, or 0.</param>
        /// <exception cref="ArgumentNullException"><paramref name="format"/> is null.</exception>
        public static bool TryRead(string text, NumberFormatInfo format, out double number)
        {
            if (format == null) throw new ArgumentNullException(nameof(format));
            return TryParse(text, format, out number) || TryParse(WithoutGroups(text, format), format, out number);
        }

        // .NET Framework refuses a number too large for a double; .NET reads it as infinity.
        private static bool TryParse(string text, NumberFormatInfo format, out double number)
        {
            if (double.TryParse(text, NumberStyles.Float, format, out number) && !double.IsNaN(number) && !double.IsInfinity(number)) return true;
            number = 0;
            return false;
        }

        // The text without its group separators, or null where one stands in the wrong place or none stands at all.
        private static string WithoutGroups(string text, NumberFormatInfo format)
        {
            string group = format.NumberGroupSeparator, point = format.NumberDecimalSeparator;
            if (text == null || group.Length == 0 || group == point) return null;
            text = text.Trim();
            // A no-break space (U+00A0, U+202F) is typed as a plain one.
            if (group.Length == 1 && (group[0] == 0xA0 || group[0] == 0x202F)) text = text.Replace(' ', group[0]);

            string sign = new[] { format.NegativeSign, format.PositiveSign, "-", "+" }
                .FirstOrDefault(s => s.Length > 0 && text.StartsWith(s, StringComparison.Ordinal)) ?? string.Empty;
            string rest = text.Substring(sign.Length);
            int end = new[] { rest.IndexOf(point, StringComparison.Ordinal), rest.IndexOfAny(new[] { 'e', 'E' }), rest.Length }.Where(at => at >= 0).Min();
            string after = rest.Substring(end);
            string[] groups = rest.Substring(0, end).Split(new[] { group }, StringSplitOptions.None);
            return groups.Length > 1 && after.IndexOf(group, StringComparison.Ordinal) < 0 && AreWhole(groups, format.NumberGroupSizes)
                ? sign + string.Concat(groups) + after
                : null;
        }

        // Whether the groups have the format's sizes, which are given from the last group back: the last size goes on for the
        // groups before it, and 0 leaves all that is before in one group. The first group may be shorter, never empty.
        private static bool AreWhole(string[] groups, int[] sizes)
        {
            for (int back = 0; back < groups.Length; back++)
            {
                string digits = groups[groups.Length - 1 - back];
                int size = sizes.Length == 0 ? 0 : sizes[Math.Min(back, sizes.Length - 1)];
                bool first = back == groups.Length - 1;
                if (digits.Length == 0 || !digits.All(c => c >= '0' && c <= '9')) return false;
                if (size == 0 ? !first || back == 0 : first ? digits.Length > size : digits.Length != size) return false;
            }
            return true;
        }
    }
}

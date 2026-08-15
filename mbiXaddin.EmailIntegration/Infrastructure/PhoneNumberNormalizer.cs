using System.Linq;
using System.Text;

namespace mbiXaddin.EmailIntegration.Infrastructure
{
    /// <summary>
    /// Normalizes and validates phone numbers harvested by the EmailIntegration providers.
    /// Centralizing these helpers avoids duplicating the same normalization logic across routes
    /// and keeps the public surface area of each route small.
    /// </summary>
    internal static class PhoneNumberNormalizer
    {
        /// <summary>
        /// Keeps only digits and the leading plus sign.
        /// </summary>
        public static string Normalize(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return raw;

            var builder = new StringBuilder();
            foreach (char c in raw)
            {
                if (char.IsDigit(c) || c == '+')
                    builder.Append(c);
            }
            return builder.ToString();
        }

        /// <summary>
        /// Returns only the digits of a phone number.
        /// </summary>
        public static string DigitsOnly(string phone)
        {
            if (string.IsNullOrWhiteSpace(phone))
                return phone;

            var builder = new StringBuilder();
            foreach (char c in phone)
            {
                if (char.IsDigit(c))
                    builder.Append(c);
            }
            return builder.ToString();
        }

        /// <summary>
        /// Returns true for strings that look like real phone numbers and not timestamps,
        /// device IDs, or numeric counters commonly found in browser databases.
        /// </summary>
        public static bool IsPlausible(string normalized)
        {
            if (string.IsNullOrWhiteSpace(normalized))
                return false;

            string digits = DigitsOnly(normalized);

            // Real international phone numbers fall inside this range.
            if (digits.Length < 7 || digits.Length > 15)
                return false;

            // Reject clearly synthetic sequences such as 000000124.
            if (digits.StartsWith("000"))
                return false;

            // Reject repeated digits such as 1111111.
            if (digits.All(c => c == digits[0]))
                return false;

            return true;
        }
    }
}

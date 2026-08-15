using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace mbiXaddin.EmailIntegration.Models
{
    /// <summary>
    /// Shared email regex and domain classification helpers.
    /// </summary>
    public static class EmailPatterns
    {
        private static readonly HashSet<string> PublicDomains =
            new HashSet<string>(System.StringComparer.OrdinalIgnoreCase)
            {
                "gmail", "yahoo", "hotmail", "outlook", "live", "icloud", "me", "msn"
            };

        // Global email pattern (covers most common TLD lengths).
        // Uses an atomic group and bounded quantifiers to prevent catastrophic backtracking
        // when scanning large or minified JSON/binary-derived text strings.
        public static readonly Regex Email = new Regex(
            @"(?i)(?<=[^a-z0-9]|^)(?>[a-z0-9._%+-]{1,64}@[a-z0-9.-]{1,255}\.[a-z]{2,15}(?:\.[a-z]{2,10})?)\b",
            RegexOptions.None);

        // Permissive international phone pattern used by phone-number harvesting routes.
        // Uses atomic groups to prevent catastrophic backtracking on long numeric strings.
        public static readonly Regex Phone = new Regex(
            @"(?<![0-9])(?>\+[0-9]{1,3}[\.\s\-]?)?(?>\([0-9]{1,4}\)[\.\s\-]?)?[0-9]{1,4}(?>[\.\s\-]?[0-9]{1,4}){1,4}(?![0-9])",
            RegexOptions.None);

        public static bool IsPublicDomain(string email)
        {
            if (string.IsNullOrWhiteSpace(email)) return false;
            int at = email.LastIndexOf('@');
            if (at < 0 || at >= email.Length - 1) return false;
            string domain = email.Substring(at + 1);
            int dot = domain.IndexOf('.');
            string tld = dot >= 0 ? domain.Substring(0, dot) : domain;
            return PublicDomains.Contains(tld);
        }
    }
}

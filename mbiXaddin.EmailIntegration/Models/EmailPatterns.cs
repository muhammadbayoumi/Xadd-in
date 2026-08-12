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
        public static readonly Regex Email = new Regex(
            @"(?i)(?<=[^a-z0-9]|^)[a-z0-9._%+-]+@[a-z0-9.-]+\.[a-z]{2,15}(?:\.[a-z]{2,10})?\b",
            RegexOptions.Compiled);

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

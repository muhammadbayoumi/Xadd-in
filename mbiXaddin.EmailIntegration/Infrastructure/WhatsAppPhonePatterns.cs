using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace mbiXaddin.EmailIntegration.Infrastructure
{
    /// <summary>
    /// Strict WhatsApp click-to-chat phone patterns. Only numbers that appear in
    /// WhatsApp-owned URLs are trusted, which eliminates nearly all false positives
    /// from browser caches, IndexedDB noise, and unrelated numeric IDs.
    /// </summary>
    internal static class WhatsAppPhonePatterns
    {
        // https://wa.me/1234567890 or https://wa.me/+1234567890 or https://wa.me/%2B1234567890
        public static readonly Regex WaMe = new Regex(
            @"(?<![0-9])wa\.me/(?:%2B|\+)?([0-9]{7,20})\b",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        // https://wa.me/c/201009267537 (country-code catalog variant used by WhatsApp)
        public static readonly Regex WaMeC = new Regex(
            @"(?<![0-9])wa\.me/c/(?:%2B|\+)?([0-9]{10,15})\b",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        // https://api.whatsapp.com/send?phone=1234567890
        // https://web.whatsapp.com/send?phone=%2B1234567890
        public static readonly Regex WhatsAppSendPhone = new Regex(
            @"(?<![0-9])(?:api|web)\.whatsapp\.com/send/?\?phone=(?:%2B|\+)?([0-9]{7,20})\b",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        // Phone JIDs inside WhatsApp's OWN storage (IndexedDB keys/values): the digits before
        // @c.us / @s.whatsapp.net are real phone numbers with country codes. @lid (privacy
        // identity) and @g.us (groups) are deliberately NOT matched. Minimum 10 digits: a
        // country-coded WhatsApp number is never shorter; shorter fragments are leveldb noise.
        public static readonly Regex JidPhone = new Regex(
            @"(?<![0-9])([0-9]{10,15})@(?:c\.us|s\.whatsapp\.net)\b",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <summary>
        /// Extracts raw phone numbers from any WhatsApp URL found in <paramref name="text"/>.
        /// Decodes URL-escaping first so numbers preceded by %2B are handled correctly.
        /// </summary>
        public static IEnumerable<string> ExtractPhones(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                yield break;

            string decoded;
            try
            {
                decoded = Uri.UnescapeDataString(text);
            }
            catch (UriFormatException)
            {
                decoded = text;
            }

            foreach (Match m in WaMe.Matches(decoded))
                yield return m.Groups[1].Value;

            foreach (Match m in WaMeC.Matches(decoded))
                yield return m.Groups[1].Value;

            foreach (Match m in WhatsAppSendPhone.Matches(decoded))
                yield return m.Groups[1].Value;
        }

        /// <summary>
        /// Extracts phone numbers from WhatsApp JIDs (<c>number@c.us</c>, <c>number@s.whatsapp.net</c>).
        /// Call this ONLY for text coming from WhatsApp-owned storage (its IndexedDB/blob leveldb
        /// files or the WhatsApp Desktop databases) — there the JID domain proves the number is a
        /// real chat counterparty. Never apply it to arbitrary page text.
        /// </summary>
        public static IEnumerable<string> ExtractJidPhones(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                yield break;

            foreach (Match m in JidPhone.Matches(text))
                yield return m.Groups[1].Value;
        }
    }
}

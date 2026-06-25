// PiiScrubber.cs — central scrubber that removes PII (the Windows user-profile path) from text before
// it is logged or sent as telemetry. Single source so the file logger and telemetry scrub identically.

using System;
using System.Text.RegularExpressions;

namespace mbiXaddin.Core
{
    /// <summary>
    /// Central scrubber for personally-identifiable information in free text that may be persisted
    /// or transmitted (log files, telemetry payloads). Currently strips the Windows user-profile
    /// path, which embeds the account name. Single source of truth so the local logger and the
    /// telemetry error channel scrub identically (DRY).
    /// </summary>
    public static class PiiScrubber
    {
        private static readonly string UserProfilePath =
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        private static readonly Regex UserProfileRegex =
            string.IsNullOrEmpty(UserProfilePath)
                ? null
                : new Regex(Regex.Escape(UserProfilePath), RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <summary>
        /// Replaces the user-profile path within the text with "%USERPROFILE%". Fast-paths out when
        /// the path is absent so high-volume callers pay only a cheap IndexOf.
        /// </summary>
        public static string Scrub(string text)
        {
            if (string.IsNullOrEmpty(text) || UserProfileRegex == null) return text;
            if (text.IndexOf(UserProfilePath, StringComparison.OrdinalIgnoreCase) < 0) return text;
            return UserProfileRegex.Replace(text, "%USERPROFILE%");
        }
    }
}

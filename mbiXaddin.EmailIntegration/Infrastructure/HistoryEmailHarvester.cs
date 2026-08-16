using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using mbiXaddin.EmailIntegration.Constants;
using mbiXaddin.EmailIntegration.Diagnostics;
using mbiXaddin.EmailIntegration.Models;

namespace mbiXaddin.EmailIntegration.Infrastructure
{
    /// <summary>
    /// Shared browser-history email harvest. Used by the Chrome and Edge history routes, which
    /// differ only in the user-data root and the classification stamped on each entry.
    /// </summary>
    internal static class HistoryEmailHarvester
    {
        /// <summary>
        /// Yields the "Default" profile directory first, then any "Profile N" directories.
        /// </summary>
        public static IEnumerable<string> EnumerateProfiles(string userDataRoot)
        {
            if (!Directory.Exists(userDataRoot)) yield break;

            foreach (var dir in Directory.GetDirectories(userDataRoot, "Default"))
                yield return dir;

            foreach (var dir in Directory.GetDirectories(userDataRoot, "Profile *"))
                yield return dir;
        }

        /// <summary>
        /// Reads the History database of a single profile from a snapshot copy and extracts
        /// every email found in URLs. The caller decides how entries are persisted.
        /// </summary>
        public static List<EmailHarvestEntry> HarvestProfile(
            string profileDir,
            string vendor,
            string app,
            string engine,
            string src,
            IEmailIntegrationLogger logger,
            CancellationToken cancellationToken)
        {
            string db = Path.Combine(profileDir, ProviderPaths.ChromeHistoryFile);
            var entries = new List<EmailHarvestEntry>();

            TempFileProcessor.ProcessCopy(db, temp =>
            {
                using (var conn = SqliteConnectionFactory.CreateReadOnly(temp))
                {
                    conn.Open();
                    using (var cmd = new SQLiteCommand(
                        "SELECT url, title FROM urls WHERE url LIKE '%@%';", conn))
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            cancellationToken.ThrowIfCancellationRequested();
                            foreach (Match m in EmailPatterns.Email.Matches(reader[0].ToString()))
                            {
                                entries.Add(new EmailHarvestEntry
                                {
                                    Email = m.Value,
                                    Vendor = vendor,
                                    App = app,
                                    Engine = engine,
                                    Category = EmailClassification.BehavioralTrace,
                                    Detail = EmailClassification.History,
                                    Scope = EmailClassification.Unclassified,
                                    Path = reader[1].ToString()
                                });
                            }
                        }
                    }
                }
            }, secureDelete: false, logger, src);

            return entries;
        }
    }
}

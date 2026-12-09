using System;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// Holds UpdateService's purge to the rules in PurgeRules (U-1, #134).
    ///
    /// UpdateService reaches the registry and starts processes, so no test project can link it. PurgeRules
    /// decides which Uninstall and VSTA entries the purge deletes, and Update.Tests tests it. These guards hold
    /// the three methods #134 names to it. The targeted checks name what each must say: the delete sits under
    /// its rule with no comparison with Identity beside it, and PurgeSystem runs its five steps once each, in
    /// today's order. They cannot see an edit that leaves their text in place, such as a key opened read-only,
    /// a filter before the rule, a second way to delete or an early return, so each method is also pinned whole.
    ///
    /// Not held here: string literals, which the scrubber blanks (the registry paths walked, the log texts);
    /// PurgeUninstallRegistry, which picks the roots and paths; and RemoveAddinRegistration, whose check stays
    /// in the service because it deletes one key by its exact name, Identity.StorageKey.
    /// </summary>
    public class UpdatePurgeWiringGuardTests
    {
        private static string Service()
            => SourceTextGuard.Dense(
                SourceTextGuard.ReadScrubbed("mbiXaddin", "Infrastructure", "Update", "UpdateService.cs"));

        private static int Count(string text, string token)
        {
            int count = 0;
            for (int at = text.IndexOf(token, StringComparison.Ordinal); at >= 0;
                 at = text.IndexOf(token, at + token.Length, StringComparison.Ordinal))
                count++;
            return count;
        }

        /// <summary>
        /// True when a method body names Identity, as the service's own comparison did before U-1. A comparison
        /// written another way, against a literal or through a using static, does not name it; the whole-method
        /// pin below catches those.
        /// </summary>
        private static bool DecidesBesideTheRules(string body)
            => body.IndexOf("Identity.", StringComparison.Ordinal) >= 0;

        [Fact]
        public void An_uninstall_entry_is_deleted_exactly_when_its_rule_says_so()
        {
            string body = SourceTextGuard.Body(Service(), "privatevoidPurgeMatchingKeys(RegistryKeyroot,stringpath)");

            Assert.True(body.IndexOf("stringdisplay=sub.GetValue(PurgeRules.DisplayNameValue)?.ToString();", StringComparison.Ordinal) >= 0,
                "PurgeMatchingKeys must read the display name from the value PurgeRules names.");
            Assert.True(body.IndexOf("if(PurgeRules.IsOwnUninstallEntry(name,display))baseKey.DeleteSubKeyTree(name,false);", StringComparison.Ordinal) >= 0,
                "An Uninstall entry must be deleted when PurgeRules.IsOwnUninstallEntry says so, and only then.");
            Assert.True(Count(body, "DeleteSubKeyTree(") == 1,
                "PurgeMatchingKeys must delete in one place only, the one its rule guards.");
            Assert.False(DecidesBesideTheRules(body),
                "PurgeMatchingKeys compares names with the add-in's identity itself; that rule belongs in PurgeRules.");
        }

        [Fact]
        public void A_vsta_solution_is_deleted_exactly_when_its_rule_says_so()
        {
            string body = SourceTextGuard.Body(Service(), "privatevoidPurgeVstaSolutions()");

            Assert.True(body.IndexOf("if(PurgeRules.IsOwnVstaSolution(sub?.GetValue(PurgeRules.UrlValue)?.ToString()))root.DeleteSubKeyTree(guid,false);", StringComparison.Ordinal) >= 0,
                "A VSTA solution entry must be deleted when PurgeRules.IsOwnVstaSolution says so, reading the value PurgeRules names, and only then.");
            Assert.True(Count(body, "DeleteSubKeyTree(") == 1,
                "PurgeVstaSolutions must delete in one place only, the one its rule guards.");
            Assert.False(DecidesBesideTheRules(body),
                "PurgeVstaSolutions compares the URL with the add-in's identity itself; that rule belongs in PurgeRules.");
        }

        [Fact]
        public void The_purge_uninstalls_first_and_removes_the_registration_last()
        {
            string body = SourceTextGuard.Body(Service(), "privatevoidPurgeSystem()");

            // UninstallExisting finds the installed manifest through GetCurrentManifestUri, which reads the
            // Excel Addins key that RemoveAddinRegistration deletes. Run the other way round, the uninstall
            // finds no manifest and returns without a word. The three steps between keep today's order.
            Assert.True(body.IndexOf("UninstallExisting();ClearClickOnceCache();PurgeUninstallRegistry();PurgeVstaSolutions();RemoveAddinRegistration();", StringComparison.Ordinal) >= 0,
                "PurgeSystem must run UninstallExisting, ClearClickOnceCache, PurgeUninstallRegistry, PurgeVstaSolutions and RemoveAddinRegistration, in that order.");

            foreach (string step in new[] { "UninstallExisting();", "ClearClickOnceCache();", "PurgeUninstallRegistry();", "PurgeVstaSolutions();", "RemoveAddinRegistration();" })
                Assert.True(Count(body, step) == 1, step + " must run exactly once in PurgeSystem.");
        }

        [Fact]
        public void The_check_for_a_second_rule_sees_the_comparison_it_replaced()
        {
            // The service's own comparison before U-1, as Dense leaves it: the shape the check must still flag.
            const string before =
                "boolmatch=name.IndexOf(Identity.StorageKey,StringComparison.OrdinalIgnoreCase)>=0" +
                "||display.IndexOf(Identity.Product,StringComparison.OrdinalIgnoreCase)>=0;";

            Assert.True(DecidesBesideTheRules(before));
            Assert.False(DecidesBesideTheRules("if(PurgeRules.IsOwnUninstallEntry(name,display))baseKey.DeleteSubKeyTree(name,false);"));
        }

        // ── Each method pinned whole ──
        //
        // Today's code of the three methods, as UpdateService.cs has it. Both sides are scrubbed of comments and
        // literals and stripped of whitespace before they are compared, so a comment, a log text or a registry
        // path may change without tripping the pin, and any change to the code trips it. If the change is
        // deliberate, check it against PurgeRulesTests and the checks above, then paste the new method here.

        private const string PurgeSystemToday = """
            private void PurgeSystem()
            {
                _logger.LogInfo("Starting system purge...", Source);
                UninstallExisting();
                ClearClickOnceCache();
                PurgeUninstallRegistry();
                PurgeVstaSolutions();
                RemoveAddinRegistration();
                _logger.LogInfo("System purge complete.", Source);
            }
            """;

        private const string PurgeMatchingKeysToday = """
            private void PurgeMatchingKeys(RegistryKey root, string path)
            {
                using (var baseKey = root.OpenSubKey(path, true))
                {
                    if (baseKey == null) return;
                    foreach (var name in baseKey.GetSubKeyNames())
                    {
                        try
                        {
                            using (var sub = baseKey.OpenSubKey(name))
                            {
                                if (sub == null) continue;
                                string display = sub.GetValue(PurgeRules.DisplayNameValue)?.ToString();
                                if (PurgeRules.IsOwnUninstallEntry(name, display)) baseKey.DeleteSubKeyTree(name, false);
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.LogDebug($"Purge of subkey '{name}' skipped: {ex.Message}", Source);
                        }
                    }
                }
            }
            """;

        private const string PurgeVstaSolutionsToday = """
            private void PurgeVstaSolutions()
            {
                try
                {
                    using (var root = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\VSTA\Solutions", true))
                    {
                        if (root == null) return;
                        foreach (var guid in root.GetSubKeyNames())
                        {
                            using (var sub = root.OpenSubKey(guid))
                            {
                                if (PurgeRules.IsOwnVstaSolution(sub?.GetValue(PurgeRules.UrlValue)?.ToString()))
                                    root.DeleteSubKeyTree(guid, false);
                            }
                        }
                    }
                }
                catch (Exception ex) { _logger.LogWarning($"VSTA cleanup skipped: {ex.Message}"); }
            }
            """;

        /// <summary>The body of the one method in <paramref name="source"/>, scrubbed and dense as Service() reads it.</summary>
        private static string Pinned(string source, out string signature)
        {
            string dense = SourceTextGuard.Dense(SourceTextGuard.Scrub(source));
            signature = dense.Substring(0, dense.IndexOf('{'));
            return SourceTextGuard.Body(dense, signature);
        }

        private static string Around(string text, int at)
        {
            int from = Math.Max(0, at - 30);
            return text.Substring(from, Math.Min(text.Length, at + 50) - from);
        }

        private static string Edited(string text, string from, string to)
        {
            Assert.Contains(from, text);
            return text.Replace(from, to);
        }

        [Theory]
        [InlineData("PurgeSystem", PurgeSystemToday)]
        [InlineData("PurgeMatchingKeys", PurgeMatchingKeysToday)]
        [InlineData("PurgeVstaSolutions", PurgeVstaSolutionsToday)]
        public void Each_purge_method_is_the_code_these_guards_were_written_against(string method, string today)
        {
            string pinned = Pinned(today, out string signature);
            Assert.StartsWith("privatevoid" + method + "(", signature);
            string now = SourceTextGuard.Body(Service(), signature);

            int at = 0;
            while (at < pinned.Length && at < now.Length && pinned[at] == now[at]) at++;
            Assert.True(now == pinned,
                method + " has changed, and the checks above may not see how. If the change is deliberate, check it " +
                "against PurgeRulesTests, then paste the new method into " + method + "Today. First difference, " +
                "pinned: ..." + Around(pinned, at) + "... now: ..." + Around(now, at) + "...");
        }

        [Fact]
        public void The_pin_sees_a_change_to_the_code_and_not_to_a_comment_or_a_literal()
        {
            // A key opened read-only, which every check above missed in review, changes the pinned body...
            string readOnly = Edited(PurgeMatchingKeysToday, "root.OpenSubKey(path, true)", "root.OpenSubKey(path)");
            Assert.NotEqual(Pinned(PurgeMatchingKeysToday, out _), Pinned(readOnly, out _));

            // ...while a log text, a registry path and a comment leave it as it was.
            string reworded = Edited(PurgeVstaSolutionsToday, "VSTA cleanup skipped", "VSTA solutions left in place");
            reworded = Edited(reworded, @"VSTA\Solutions", @"VSTA\Solution");
            reworded = Edited(reworded, "if (root == null) return;", "if (root == null) return; // nothing installed yet");
            Assert.Equal(Pinned(PurgeVstaSolutionsToday, out _), Pinned(reworded, out _));
        }
    }
}

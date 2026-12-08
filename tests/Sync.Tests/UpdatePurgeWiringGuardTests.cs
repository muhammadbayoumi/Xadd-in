using System;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// Holds UpdateService's purge to the rules in PurgeRules (U-1, #134).
    ///
    /// UpdateService reaches the registry and starts processes, so no test project can link it. PurgeRules
    /// carries the purge's decisions and Update.Tests tests them. These guards hold that the service still
    /// acts on those decisions: each delete happens exactly when its rule says so, no second rule sits
    /// beside it, and PurgeSystem runs its steps in today's order.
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
        /// True when a method body compares names with the add-in's identity itself. Only PurgeRules may: a
        /// comparison in the service is a second rule that no test sees.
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
    }
}

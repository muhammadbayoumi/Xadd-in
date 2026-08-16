using System.Collections.Generic;
using mbiXaddin.EmailIntegration.Constants;
using mbiXaddin.EmailIntegration.Models;

namespace mbiXaddin.EmailIntegration.Infrastructure
{
    /// <summary>
    /// COM-free snapshot of an Outlook item. The route fills this from dynamic COM objects
    /// (where any property may throw RuntimeBinderException for non-mail items), and the pure
    /// extractor below works only on this snapshot, so the extraction rules are unit-testable
    /// without Outlook.
    /// </summary>
    public sealed class OutlookItemSnapshot
    {
        public string SenderEmailAddress { get; set; }
        public string SenderSmtpAddress { get; set; }
        public string Subject { get; set; }
        public List<OutlookRecipientSnapshot> Recipients { get; } = new List<OutlookRecipientSnapshot>();
    }

    public sealed class OutlookRecipientSnapshot
    {
        public string Address { get; set; }
        public string SmtpAddress { get; set; }
    }

    /// <summary>
    /// Pure sender/recipient extraction rules for Outlook items. Exchange (EX) addresses start
    /// with "/" and must fall back to the SMTP address from the MAPI property. Items without a
    /// resolvable address produce no entry.
    /// </summary>
    public static class OutlookPartyExtractor
    {
        public static List<EmailHarvestEntry> Extract(OutlookItemSnapshot item, string store, string engine)
        {
            var entries = new List<EmailHarvestEntry>();
            if (item == null) return entries;

            string path = $"Store:[{store}] -> {item.Subject ?? string.Empty}";

            string sender = ResolveSmtp(item.SenderEmailAddress, item.SenderSmtpAddress);
            if (!string.IsNullOrWhiteSpace(sender))
            {
                entries.Add(new EmailHarvestEntry
                {
                    Email = sender,
                    Vendor = EmailClassification.Microsoft,
                    App = EmailClassification.Outlook,
                    Engine = engine,
                    Category = EmailClassification.ForensicGraph,
                    Detail = EmailClassification.Sender,
                    Scope = EmailClassification.Unclassified,
                    Path = path
                });
            }

            foreach (var recipient in item.Recipients)
            {
                string email = ResolveSmtp(recipient?.Address, recipient?.SmtpAddress);
                if (string.IsNullOrWhiteSpace(email)) continue;

                entries.Add(new EmailHarvestEntry
                {
                    Email = email,
                    Vendor = EmailClassification.Microsoft,
                    App = EmailClassification.Outlook,
                    Engine = engine,
                    Category = EmailClassification.ForensicGraph,
                    Detail = EmailClassification.Recipient,
                    Scope = EmailClassification.Unclassified,
                    Path = path
                });
            }

            return entries;
        }

        /// <summary>
        /// EX addresses ("/o=...") are not usable emails; fall back to the SMTP address.
        /// </summary>
        private static string ResolveSmtp(string primary, string smtpFallback)
        {
            if (!string.IsNullOrWhiteSpace(primary) && !primary.StartsWith("/"))
                return primary;
            return smtpFallback ?? string.Empty;
        }
    }
}

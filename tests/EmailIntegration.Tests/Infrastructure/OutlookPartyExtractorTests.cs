using System.Linq;
using mbiXaddin.EmailIntegration.Infrastructure;
using Xunit;

namespace EmailIntegration.Tests.Infrastructure
{
    /// <summary>
    /// Covers the Outlook extraction failure branches that previously surfaced in production as
    /// RuntimeBinderException on SenderEmailAddress / Recipients (non-mail items such as
    /// appointments and delivery reports). The extractor is pure: the route converts COM items
    /// into snapshots where "missing property" is represented by a null field.
    /// </summary>
    public class OutlookPartyExtractorTests
    {
        [Fact]
        public void Extract_SmtpSender_ProducesSenderEntry()
        {
            var item = new OutlookItemSnapshot
            {
                SenderEmailAddress = "alice@example.com",
                Subject = "Hello"
            };

            var entries = OutlookPartyExtractor.Extract(item, "MainStore", "Outlook");

            Assert.Single(entries);
            Assert.Equal("alice@example.com", entries[0].Email);
            Assert.Equal("Sender", entries[0].Detail);
            Assert.Contains("MainStore", entries[0].Path);
            Assert.Contains("Hello", entries[0].Path);
        }

        [Fact]
        public void Extract_ExchangeSenderAddress_FallsBackToSmtpProperty()
        {
            var item = new OutlookItemSnapshot
            {
                SenderEmailAddress = "/o=ExchangeLabs/ou=Group/cn=Recipients/cn=alice",
                SenderSmtpAddress = "alice@example.com"
            };

            var entries = OutlookPartyExtractor.Extract(item, "Store", "Outlook");

            Assert.Single(entries);
            Assert.Equal("alice@example.com", entries[0].Email);
        }

        [Fact]
        public void Extract_MissingSenderAddress_ProducesNoSenderEntry()
        {
            // Delivery reports and some non-mail items expose neither property; the old code
            // still added an entry with an empty Email that downstream storage had to reject.
            var item = new OutlookItemSnapshot { Subject = "Report" };

            var entries = OutlookPartyExtractor.Extract(item, "Store", "Outlook");

            Assert.Empty(entries);
        }

        [Fact]
        public void Extract_NullItem_ReturnsEmpty()
        {
            Assert.Empty(OutlookPartyExtractor.Extract(null, "Store", "Outlook"));
        }

        [Fact]
        public void Extract_RecipientsWithoutRecipientsProperty_StillExtractsSender()
        {
            // Recipients == null models a non-mail item whose Recipients member threw
            // RuntimeBinderException during snapshotting.
            var item = new OutlookItemSnapshot { SenderEmailAddress = "bob@example.com" };

            var entries = OutlookPartyExtractor.Extract(item, "Store", "Outlook");

            Assert.Single(entries);
            Assert.Equal("bob@example.com", entries[0].Email);
        }

        [Fact]
        public void Extract_RecipientWithExchangeAddress_FallsBackToSmtp()
        {
            var item = new OutlookItemSnapshot
            {
                SenderEmailAddress = "alice@example.com",
                Recipients =
                {
                    new OutlookRecipientSnapshot
                    {
                        Address = "/o=ExchangeLabs/ou=Group/cn=Recipients/cn=carol",
                        SmtpAddress = "carol@example.com"
                    }
                }
            };

            var entries = OutlookPartyExtractor.Extract(item, "Store", "Outlook");

            Assert.Equal(2, entries.Count);
            var recipient = entries.Single(e => e.Detail == "Recipient");
            Assert.Equal("carol@example.com", recipient.Email);
        }

        [Fact]
        public void Extract_RecipientWithoutAnyAddress_IsSkipped()
        {
            var item = new OutlookItemSnapshot
            {
                SenderEmailAddress = "alice@example.com",
                Recipients = { new OutlookRecipientSnapshot() }
            };

            var entries = OutlookPartyExtractor.Extract(item, "Store", "Outlook");

            Assert.Single(entries);
            Assert.Equal("Sender", entries[0].Detail);
        }

        [Fact]
        public void Extract_MixedRecipients_ExtractsOnlyResolvableOnes()
        {
            var item = new OutlookItemSnapshot
            {
                SenderEmailAddress = "alice@example.com",
                Recipients =
                {
                    new OutlookRecipientSnapshot { Address = "dave@example.com" },
                    new OutlookRecipientSnapshot(),
                    new OutlookRecipientSnapshot { Address = "erin@example.com" }
                }
            };

            var entries = OutlookPartyExtractor.Extract(item, "Store", "Outlook");

            Assert.Equal(3, entries.Count);
            Assert.Contains(entries, e => e.Email == "dave@example.com");
            Assert.Contains(entries, e => e.Email == "erin@example.com");
        }
    }
}

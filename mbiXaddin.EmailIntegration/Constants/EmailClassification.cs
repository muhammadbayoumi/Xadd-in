namespace mbiXaddin.EmailIntegration.Constants
{
    /// <summary>
    /// Shared classification constants used across email providers.
    /// Keeps vendor, application, scope, category, and detail labels in one place.
    /// </summary>
    public static class EmailClassification
    {
        // Vendors
        public const string Microsoft = "Microsoft";
        public const string Chromium = "Chromium";
        public const string Windows = "Windows";

        // Applications
        public const string Outlook = "Outlook";
        public const string Chrome = "Chrome";
        public const string Edge = "Edge";
        public const string Office = "Office";
        public const string Teams = "Teams";
        public const string Adobe = "Adobe";
        public const string WindowsApp = "Windows";
        public const string OneDrive = "OneDrive";
        public const string WhatsApp = "WhatsApp";
        public const string Autodesk = "Autodesk";

        // Scopes
        public const string Personal = "Personal";
        public const string Corporate = "Corporate";
        public const string Unclassified = "Unclassified";

        // Categories
        public const string IdentityMapping = "Identity Mapping";
        public const string BehavioralTrace = "Behavioral Trace";
        public const string Autofill = "Autofill";
        public const string InteractionCache = "Interaction Cache";
        public const string CorporateDirectory = "Corporate Directory";
        public const string ForensicGraph = "Forensic Graph";
        public const string Identity = "Identity";
        public const string Registry = "Registry";
        public const string Phone = "Phone";

        // Details
        public const string Vault = "Vault";
        public const string History = "History";
        public const string Extraction = "Extraction";
        public const string CacheScraping = "Cache Scraping";
        public const string GalScraping = "GAL Scraping";
        public const string Sender = "Sender";
        public const string Recipient = "Recipient";
        public const string StaticScan = "Static Scan";
        public const string DeepCrawl = "Deep Crawl";
        public const string RegistryDetail = "Registry";
        public const string Contacts = "Contacts";
        public const string OwaIdentity = "OWA Identity";
    }
}

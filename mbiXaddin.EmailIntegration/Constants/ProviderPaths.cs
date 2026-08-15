namespace mbiXaddin.EmailIntegration.Constants
{
    /// <summary>
    /// File-system and registry paths used by the email providers.
    /// </summary>
    public static class ProviderPaths
    {
        // Chromium
        public const string ChromeUserDataRelative = @"Google\Chrome\User Data";
        public const string EdgeUserDataRelative = @"Microsoft\Edge\User Data";
        public const string ChromeLocalStateFile = "Local State";
        public const string ChromeLoginDataFile = "Login Data";
        public const string ChromeHistoryFile = "History";
        public const string ChromeWebDataFile = "Web Data";

        // Outlook cache
        public const string OutlookRoamCacheRelative = @"Microsoft\Outlook\RoamCache";
        public const string RoamCacheFilePattern = "Stream_*.dat";
        public const string OfflineAddressBooksRelative = @"Microsoft\Outlook\Offline Address Books";
        public const string OabExtension = ".oab";
        public const string DatExtension = ".dat";

        // Registry
        public const string IdentityExtendedProperties = @"Software\Microsoft\IdentityCRL\UserExtendedProperties";
        public const string OfficeIdentity = @"Software\Microsoft\Office\16.0\Common\Identity";
        public const string OneDriveAccounts = @"Software\Microsoft\OneDrive\Accounts";
        public const string OfficeSoftwareKey = @"Software\Microsoft\Office";
        public const string AdobeSoftwareKey = @"Software\Adobe";
        public const string TeamsSoftwareKey = @"Software\Microsoft\Teams";
        public const string AutodeskRegistryKey = @"Software\Autodesk";

        // WhatsApp Desktop
        public const string WhatsAppUwpPackageRelative = "Packages";
        public const string WhatsAppLegacyRelative = "WhatsApp";

        // Autodesk
        public const string AutodeskLocalAppDataRelative = "Autodesk";
        public const string AutodeskRoamingAppDataRelative = "Autodesk";

        // Database defaults
        public const string DefaultDatabaseName = "mbi_email_integration.db";
    }
}

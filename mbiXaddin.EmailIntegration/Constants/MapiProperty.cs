namespace mbiXaddin.EmailIntegration.Constants
{
    /// <summary>
    /// MAPI property tag URLs used by the Outlook COM provider.
    /// </summary>
    public static class MapiProperty
    {
        /// <summary>
        /// PR_SENT_REPRESENTING_EMAIL_ADDRESS (sender SMTP address fallback).
        /// </summary>
        public const string SenderSmtpAddress = "http://schemas.microsoft.com/mapi/proptag/0x0065001F";

        /// <summary>
        /// PR_SMTP_ADDRESS (recipient SMTP address fallback).
        /// </summary>
        public const string RecipientSmtpAddress = "http://schemas.microsoft.com/mapi/proptag/0x39FE001F";
    }
}

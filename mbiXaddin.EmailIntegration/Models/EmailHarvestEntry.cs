namespace mbiXaddin.EmailIntegration.Models
{
    /// <summary>
    /// A single email candidate ready to be persisted, including all classification metadata.
    /// Used by the batch insert API to avoid N+1 SQLite writes.
    /// </summary>
    public sealed class EmailHarvestEntry
    {
        public string Email { get; set; }
        public string Vendor { get; set; }
        public string App { get; set; }
        public string Engine { get; set; }
        public string Category { get; set; }
        public string Detail { get; set; }
        public string Scope { get; set; }
        public string Path { get; set; }
    }
}

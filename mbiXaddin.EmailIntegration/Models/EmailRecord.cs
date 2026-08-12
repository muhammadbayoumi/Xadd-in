namespace mbiXaddin.EmailIntegration.Models
{
    /// <summary>
    /// A single harvested email with its source path and engine.
    /// </summary>
    public sealed class EmailRecord
    {
        public string Source { get; set; }
        public string Email { get; set; }
        public string Engine { get; set; }
    }
}

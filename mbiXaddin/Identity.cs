using System.Reflection;

namespace mbiXaddin.Core
{
    /// <summary>
    /// Core identity only: tool name, company, version.
    /// </summary>
    public static class Identity
    {
        public const string ToolName = "MBI Add-in";
        public const string CompanyName = "MBI Corp";

        // Cached once to avoid repeated reflection
        public static readonly string Version = GetVersion();

        private static string GetVersion()
        {
            try
            {
                var v = typeof(Identity).Assembly.GetName().Version;
                return v?.ToString() ?? "1.0.0.0";
            }
            catch
            {
                return "0.0.0.0";
            }
        }
    }
}

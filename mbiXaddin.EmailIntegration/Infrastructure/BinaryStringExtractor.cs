using System.Text;

namespace mbiXaddin.EmailIntegration.Infrastructure
{
    /// <summary>
    /// Extracts readable strings from binary data (Unicode + UTF-8) for offline scraping.
    /// </summary>
    public static class BinaryStringExtractor
    {
        public static string FromBytes(byte[] data)
        {
            if (data == null || data.Length < 8) return string.Empty;

            string uni = Encoding.Unicode.GetString(data);
            string utf = Encoding.UTF8.GetString(data);
            char[] chars = (uni + " " + utf).ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                if (chars[i] < 32 || chars[i] > 126)
                    chars[i] = ' ';
            }
            return new string(chars);
        }
    }
}

using System;

namespace mbi.window.core
{
    // The core's one rule for a text a caller must give (#410's gate, S1): null is missing, and a text that is empty or
    // only white space is not a name. Each caller keeps its own words for the second refusal.
    internal static class CoreText
    {
        internal static void Require(string text, string name, string blank)
        {
            if (text == null)
                throw new ArgumentNullException(name);
            if (string.IsNullOrWhiteSpace(text))
                throw new ArgumentException(blank, name);
        }
    }
}

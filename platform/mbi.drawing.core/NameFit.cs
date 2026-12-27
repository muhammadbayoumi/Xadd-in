using System;
using System.Collections.Generic;

namespace mbi.platform.drawing
{
    /// <summary>Fits whole words into a rectangle using the caller's text measurements.</summary>
    public static class NameFit
    {
        /// <summary>Largest em first, then fewest lines, then narrowest widest line. Dimensions are millimetres, pitch in ems.</summary>
        public static (double Em, string[] Lines, bool Fits) Of(string text, double width, double height, double full,
            double least, int most, double pitch, Func<string, double> widthAtOne)
        {
            string[] words = (text ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return (full, Array.Empty<string>(), true);

            for (int step = 0; ; step++)
            {
                double em = Math.Max(least, full - step / 10.0);
                int limit = Math.Min(most, words.Length);
                while (limit > 0 && (Label.CapHeightPerEm + (limit - 1) * pitch) * em > height) limit--;

                string[] Greedy(double room)
                {
                    var lines = new List<string>();
                    foreach (string word in words)
                    {
                        int last = lines.Count - 1;
                        if (last >= 0)
                        {
                            string joined = lines[last] + " " + word;
                            if (widthAtOne(joined) * em <= room)
                            {
                                lines[last] = joined;
                                continue;
                            }
                        }
                        if (lines.Count >= limit || widthAtOne(word) * em > room) return null;
                        lines.Add(word);
                    }
                    return lines.ToArray();
                }

                string[] best = Greedy(width);
                if (best != null)
                {
                    // Find the smallest width that still holds the same number of lines.
                    limit = best.Length;
                    double low = 0, high = width;
                    for (int i = 0; limit > 1 && i < 40; i++)
                    {
                        double mid = (low + high) / 2;
                        string[] lines = Greedy(mid);
                        if (lines == null) low = mid;
                        else { high = mid; best = lines; }
                    }
                    return (em, best, true);
                }
                if (em == least) return (least, new[] { text }, false);
            }
        }
    }
}

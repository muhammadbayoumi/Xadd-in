/* ========================================================================================================
 * FILE: TextDistance.cs
 * NAMESPACE: mbiXaddin.Core.Utils
 * --------------------------------------------------------------------------------------------------------
 * Single Levenshtein implementation (two-row, memory-optimized). Extracted because the same algorithm
 * lived twice: ConfigValidator (did-you-mean suggestions) and DataIngestionService.IsFuzzyMatch
 * (MATCH_MODE=Fuzzy header matching). Case-SENSITIVE — callers normalize case to their own rules
 * (the validator lowercases, fuzzy matching uppercases).
 * ======================================================================================================== */

using System;

namespace mbiXaddin.Core.Utils
{
    /// <summary>String edit-distance utilities.</summary>
    public static class TextDistance
    {
        /// <summary>Levenshtein edit distance between two strings (null counts as empty).</summary>
        public static int Levenshtein(string a, string b)
        {
            a = a ?? string.Empty;
            b = b ?? string.Empty;

            var prev = new int[b.Length + 1];
            var cur = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) prev[j] = j;

            for (int i = 1; i <= a.Length; i++)
            {
                cur[0] = i;
                for (int j = 1; j <= b.Length; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    cur[j] = Math.Min(Math.Min(cur[j - 1] + 1, prev[j] + 1), prev[j - 1] + cost);
                }
                var tmp = prev; prev = cur; cur = tmp;
            }
            return prev[b.Length];
        }
    }
}

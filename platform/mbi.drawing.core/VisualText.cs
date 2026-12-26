using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace mbi.platform.drawing
{
    /// <summary>
    /// One line of text as a writer that lays glyphs left to right must write it (#1265): its Arabic letters shaped into
    /// their joined forms, and the line put in display order by a subset of the Unicode Bidirectional Algorithm.
    /// <list type="bullet">
    /// <item>Shaping maps each Arabic letter to its isolated, final, initial or medial form in Unicode's Arabic Presentation
    /// Forms (B, and A for alef wasla, peh, tcheh, jeh, keheh, gaf and farsi yeh), by the joining types of Unicode's
    /// ArabicShaping.txt: a letter joins the one before it when that one joins on both sides or is a tatweel or a zero width
    /// joiner, marks between them being transparent. Lam followed by alef, alef with madda, or alef with hamza above or
    /// below, marks allowed between, becomes the one lam-alef ligature. Alef maksura joins on its right only, as
    /// Presentation Forms-B gives it no initial or medial form.</item>
    /// <item>Ordering follows UAX #9 (Unicode 15.1) for one paragraph with no explicit embedding: P2 and P3 (the first
    /// strong letter sets the line's direction), W1 to W7, N1 and N2, I1 and I2, L1 and L2, and L4 for the paired
    /// brackets, quotation marks and comparison signs of <see cref="Mirrors"/>. Explicit embeddings, overrides and
    /// isolates (X1 to X8) and bracket pairs (N0) are not resolved: their format characters, with the other boundary
    /// neutrals, are removed as X9 says. L3 is not applied: a mark is reversed with the run, so it comes before its letter
    /// in display order, where the font's zero-width marks sit over the letter after them.</item>
    /// </list>
    /// A line with no right-to-left letter and no Arabic digit is given back as it is, the same string.
    /// </summary>
    public static class VisualText
    {
        // Each Arabic letter that has presentation forms: the letter, then its isolated, final, initial and medial forms,
        // 0 where it has none. A letter with an initial form joins on both sides (D); with a final form only, on its right
        // (R); hamza, with neither, does not join (U).
        private static readonly int[,] Forms =
        {
            { 0x0621, 0xFE80, 0, 0, 0 },
            { 0x0622, 0xFE81, 0xFE82, 0, 0 },
            { 0x0623, 0xFE83, 0xFE84, 0, 0 },
            { 0x0624, 0xFE85, 0xFE86, 0, 0 },
            { 0x0625, 0xFE87, 0xFE88, 0, 0 },
            { 0x0626, 0xFE89, 0xFE8A, 0xFE8B, 0xFE8C },
            { 0x0627, 0xFE8D, 0xFE8E, 0, 0 },
            { 0x0628, 0xFE8F, 0xFE90, 0xFE91, 0xFE92 },
            { 0x0629, 0xFE93, 0xFE94, 0, 0 },
            { 0x062A, 0xFE95, 0xFE96, 0xFE97, 0xFE98 },
            { 0x062B, 0xFE99, 0xFE9A, 0xFE9B, 0xFE9C },
            { 0x062C, 0xFE9D, 0xFE9E, 0xFE9F, 0xFEA0 },
            { 0x062D, 0xFEA1, 0xFEA2, 0xFEA3, 0xFEA4 },
            { 0x062E, 0xFEA5, 0xFEA6, 0xFEA7, 0xFEA8 },
            { 0x062F, 0xFEA9, 0xFEAA, 0, 0 },
            { 0x0630, 0xFEAB, 0xFEAC, 0, 0 },
            { 0x0631, 0xFEAD, 0xFEAE, 0, 0 },
            { 0x0632, 0xFEAF, 0xFEB0, 0, 0 },
            { 0x0633, 0xFEB1, 0xFEB2, 0xFEB3, 0xFEB4 },
            { 0x0634, 0xFEB5, 0xFEB6, 0xFEB7, 0xFEB8 },
            { 0x0635, 0xFEB9, 0xFEBA, 0xFEBB, 0xFEBC },
            { 0x0636, 0xFEBD, 0xFEBE, 0xFEBF, 0xFEC0 },
            { 0x0637, 0xFEC1, 0xFEC2, 0xFEC3, 0xFEC4 },
            { 0x0638, 0xFEC5, 0xFEC6, 0xFEC7, 0xFEC8 },
            { 0x0639, 0xFEC9, 0xFECA, 0xFECB, 0xFECC },
            { 0x063A, 0xFECD, 0xFECE, 0xFECF, 0xFED0 },
            { 0x0641, 0xFED1, 0xFED2, 0xFED3, 0xFED4 },
            { 0x0642, 0xFED5, 0xFED6, 0xFED7, 0xFED8 },
            { 0x0643, 0xFED9, 0xFEDA, 0xFEDB, 0xFEDC },
            { 0x0644, 0xFEDD, 0xFEDE, 0xFEDF, 0xFEE0 },
            { 0x0645, 0xFEE1, 0xFEE2, 0xFEE3, 0xFEE4 },
            { 0x0646, 0xFEE5, 0xFEE6, 0xFEE7, 0xFEE8 },
            { 0x0647, 0xFEE9, 0xFEEA, 0xFEEB, 0xFEEC },
            { 0x0648, 0xFEED, 0xFEEE, 0, 0 },
            { 0x0649, 0xFEEF, 0xFEF0, 0, 0 },
            { 0x064A, 0xFEF1, 0xFEF2, 0xFEF3, 0xFEF4 },
            { 0x0671, 0xFB50, 0xFB51, 0, 0 },
            { 0x067E, 0xFB56, 0xFB57, 0xFB58, 0xFB59 },
            { 0x0686, 0xFB7A, 0xFB7B, 0xFB7C, 0xFB7D },
            { 0x0698, 0xFB8A, 0xFB8B, 0, 0 },
            { 0x06A9, 0xFB8E, 0xFB8F, 0xFB90, 0xFB91 },
            { 0x06AF, 0xFB92, 0xFB93, 0xFB94, 0xFB95 },
            { 0x06CC, 0xFBFC, 0xFBFD, 0xFBFE, 0xFBFF },
        };

        // The lam-alef ligatures: the alef, then the ligature's isolated and final forms.
        private static readonly int[,] LamAlef =
        {
            { 0x0622, 0xFEF5, 0xFEF6 },
            { 0x0623, 0xFEF7, 0xFEF8 },
            { 0x0625, 0xFEF9, 0xFEFA },
            { 0x0627, 0xFEFB, 0xFEFC },
        };

        private const int Lam = 0x0644, Tatweel = 0x0640, ZeroWidthJoiner = 0x200D;
        private const int LeftToRightMark = 0x200E, RightToLeftMark = 0x200F, ArabicLetterMark = 0x061C;

        private static readonly Dictionary<int, int[]> FormsOf = new Dictionary<int, int[]>();
        private static readonly Dictionary<int, int[]> LigatureOf = new Dictionary<int, int[]>();
        private static readonly Dictionary<int, string> LettersOf = new Dictionary<int, string>();

        /// <summary>
        /// The characters drawn mirrored in a right-to-left run (L4), each with its mirror: the paired ones of Unicode's
        /// BidiMirroring.txt that a sheet writes.
        /// </summary>
        public static readonly IReadOnlyDictionary<int, int> Mirrors = new Dictionary<int, int>
        {
            { '(', ')' }, { ')', '(' }, { '[', ']' }, { ']', '[' }, { '{', '}' }, { '}', '{' }, { '<', '>' }, { '>', '<' },
            { 0x00AB, 0x00BB }, { 0x00BB, 0x00AB }, { 0x2039, 0x203A }, { 0x203A, 0x2039 },
            { 0x2264, 0x2265 }, { 0x2265, 0x2264 },
        };

        static VisualText()
        {
            for (int i = 0; i < Forms.GetLength(0); i++)
            {
                int[] forms = { Forms[i, 1], Forms[i, 2], Forms[i, 3], Forms[i, 4] };
                FormsOf.Add(Forms[i, 0], forms);
                foreach (int form in forms)
                    if (form != 0) LettersOf.Add(form, char.ConvertFromUtf32(Forms[i, 0]));
            }

            for (int i = 0; i < LamAlef.GetLength(0); i++)
            {
                LigatureOf.Add(LamAlef[i, 0], new[] { LamAlef[i, 1], LamAlef[i, 2] });
                string letters = char.ConvertFromUtf32(Lam) + char.ConvertFromUtf32(LamAlef[i, 0]);
                LettersOf.Add(LamAlef[i, 1], letters);
                LettersOf.Add(LamAlef[i, 2], letters);
            }
        }

        /// <summary>
        /// The line in display order, left to right, its Arabic letters in their presentation forms. A line that holds no
        /// right-to-left letter and no Arabic digit comes back as the same string.
        /// </summary>
        /// <param name="line">One line of text, in logical order.</param>
        /// <exception cref="ArgumentNullException"><paramref name="line"/> is null.</exception>
        public static string Of(string line)
        {
            if (line == null) throw new ArgumentNullException(nameof(line));
            List<int> points = CodePoints(line);
            bool rightToLeft = false;
            foreach (int point in points)
            {
                BidiClass type = ClassOf(point);
                if (type == BidiClass.R || type == BidiClass.AL || type == BidiClass.AN) rightToLeft = true;
            }

            if (!rightToLeft) return line;

            List<int> shaped = Shape(points);
            // X9: the boundary neutrals are removed; the joiners have done their work in Shape.
            shaped.RemoveAll(point => ClassOf(point) == BidiClass.BN);
            int[] levels = Levels(shaped);

            // L4, then L2; the directional marks are invisible and are left out of what is drawn.
            for (int i = 0; i < shaped.Count; i++)
                if ((levels[i] & 1) == 1 && Mirrors.TryGetValue(shaped[i], out int mirror)) shaped[i] = mirror;
            int[] order = Order(levels);
            var visual = new StringBuilder(line.Length);
            foreach (int i in order)
            {
                int point = shaped[i];
                if (point == LeftToRightMark || point == RightToLeftMark || point == ArabicLetterMark) continue;
                visual.Append(Text(point));
            }

            return visual.ToString();
        }

        /// <summary>
        /// The letters a code point of <see cref="Of"/> stands for, as a reader copies it back: an Arabic presentation form
        /// gives its letter, a lam-alef ligature the lam and the alef; any other code point gives itself.
        /// </summary>
        /// <param name="codePoint">A code point.</param>
        public static string LettersFor(int codePoint)
            => LettersOf.TryGetValue(codePoint, out string letters) ? letters : char.ConvertFromUtf32(codePoint);

        // The line's code points, a high and a low surrogate joined into one; a lone surrogate stays as it is.
        private static List<int> CodePoints(string line)
        {
            var points = new List<int>(line.Length);
            for (int i = 0; i < line.Length; i++)
            {
                if (char.IsHighSurrogate(line[i]) && i + 1 < line.Length && char.IsLowSurrogate(line[i + 1]))
                {
                    points.Add(char.ConvertToUtf32(line[i], line[i + 1]));
                    i++;
                }
                else
                {
                    points.Add(line[i]);
                }
            }

            return points;
        }

        // Each Arabic letter in its joined form, and each lam before an alef with the alef as one ligature.
        private static List<int> Shape(List<int> points)
        {
            var shaped = new List<int>(points.Count);
            var skip = new HashSet<int>();
            for (int i = 0; i < points.Count; i++)
            {
                if (skip.Contains(i)) continue;
                int point = points[i];
                if (!FormsOf.TryGetValue(point, out int[] forms))
                {
                    shaped.Add(point);
                    continue;
                }

                int before = Neighbour(points, i, -1), after = Neighbour(points, i, +1);
                bool joinsBefore = forms[1] != 0 && before >= 0 && JoinsForward(points[before]);
                if (point == Lam && after >= 0 && LigatureOf.TryGetValue(points[after], out int[] ligature))
                {
                    shaped.Add(joinsBefore ? ligature[1] : ligature[0]);
                    skip.Add(after);
                    continue;
                }

                bool joinsAfter = forms[2] != 0 && after >= 0 && JoinsBackward(points[after]);
                int form = joinsBefore && joinsAfter ? forms[3] : joinsBefore ? forms[1] : joinsAfter ? forms[2] : forms[0];
                shaped.Add(form);
            }

            return shaped;
        }

        // The index of the nearest code point before (step -1) or after (step +1) i that is not a mark, or -1.
        private static int Neighbour(List<int> points, int i, int step)
        {
            for (int k = i + step; k >= 0 && k < points.Count; k += step)
                if (!IsMark(points[k])) return k;
            return -1;
        }

        // Whether a code point joins the letter after it: a dual-joining letter, a tatweel or a zero width joiner.
        private static bool JoinsForward(int point)
            => point == Tatweel || point == ZeroWidthJoiner || (FormsOf.TryGetValue(point, out int[] forms) && forms[2] != 0);

        // Whether a code point joins the letter before it: a letter with a final form, a tatweel or a zero width joiner.
        private static bool JoinsBackward(int point)
            => point == Tatweel || point == ZeroWidthJoiner || (FormsOf.TryGetValue(point, out int[] forms) && forms[1] != 0);

        private static bool IsMark(int point)
        {
            UnicodeCategory category = Category(point);
            return category == UnicodeCategory.NonSpacingMark || category == UnicodeCategory.EnclosingMark;
        }

        // The bidirectional classes this subset tells apart (UAX #9, table 4).
        internal enum BidiClass { L, R, AL, EN, ES, ET, AN, CS, NSM, BN, S, WS, ON }

        // A code point's bidirectional class, from Unicode's ranges for the scripts and signs a sheet writes; a letter of
        // any other script is L and any other sign ON.
        internal static BidiClass ClassOf(int point)
        {
            if (point == LeftToRightMark) return BidiClass.L;
            if (point == RightToLeftMark) return BidiClass.R;
            if (point == ArabicLetterMark) return BidiClass.AL;
            if (point >= '0' && point <= '9') return BidiClass.EN;
            if (point == 0x00B2 || point == 0x00B3 || point == 0x00B9 || (point >= 0x06F0 && point <= 0x06F9)) return BidiClass.EN;
            // Superscript and subscript digits (mm⁴) and fullwidth digits are EN too (DerivedBidiClass.txt).
            if (point == 0x2070 || (point >= 0x2074 && point <= 0x2079) || (point >= 0x2080 && point <= 0x2089) || (point >= 0xFF10 && point <= 0xFF19))
                return BidiClass.EN;
            if ((point >= 0x0660 && point <= 0x0669) || point == 0x066B || point == 0x066C || (point >= 0x0600 && point <= 0x0605) || point == 0x06DD)
                return BidiClass.AN;
            if (point == '+' || point == '-' || point == 0x2212) return BidiClass.ES;
            if (point == '#' || point == '$' || point == '%' || (point >= 0x00A2 && point <= 0x00A5) || point == 0x00B0 || point == 0x00B1
                || point == 0x0609 || point == 0x060A || point == 0x066A || point == 0x2030 || point == 0x2031 || (point >= 0x2032 && point <= 0x2034)
                || (point >= 0x20A0 && point <= 0x20CF) || point == 0x2213)
                return BidiClass.ET;
            if (point == ',' || point == '.' || point == '/' || point == ':' || point == 0x00A0 || point == 0x060C || point == 0x202F || point == 0x2044)
                return BidiClass.CS;
            if (point == '\t' || point == 0x001F || point == 0x000B) return BidiClass.S;
            if (point == ' ' || point == 0x000C || (point >= 0x2000 && point <= 0x200A) || point == 0x2028 || point == 0x205F || point == 0x3000)
                return BidiClass.WS;
            if ((point >= 0x200B && point <= 0x200D) || (point >= 0x202A && point <= 0x202E) || (point >= 0x2060 && point <= 0x2069)
                || point == 0xFEFF || point == 0x00AD)
                return BidiClass.BN;
            if (IsMark(point)) return BidiClass.NSM;
            if ((point >= 0x0590 && point <= 0x05FF) || (point >= 0x07C0 && point <= 0x085F) || (point >= 0xFB1D && point <= 0xFB4F))
                return BidiClass.R;
            if ((point >= 0x0600 && point <= 0x07BF) || (point >= 0x0860 && point <= 0x08FF) || (point >= 0xFB50 && point <= 0xFDFF)
                || (point >= 0xFE70 && point <= 0xFEFF))
                return BidiClass.AL;
            UnicodeCategory category = Category(point);
            switch (category)
            {
                case UnicodeCategory.UppercaseLetter:
                case UnicodeCategory.LowercaseLetter:
                case UnicodeCategory.TitlecaseLetter:
                case UnicodeCategory.ModifierLetter:
                case UnicodeCategory.OtherLetter:
                case UnicodeCategory.SpacingCombiningMark:
                case UnicodeCategory.DecimalDigitNumber:
                case UnicodeCategory.LetterNumber:
                    return BidiClass.L;
                default:
                    return BidiClass.ON;
            }
        }

        // Each code point's embedding level, by P2 and P3, W1 to W7, N1 and N2, I1 and I2, and L1.
        internal static int[] Levels(IReadOnlyList<int> points)
        {
            int n = points.Count;
            var original = new BidiClass[n];
            for (int i = 0; i < n; i++) original[i] = ClassOf(points[i]);

            // P2, P3: the first strong letter sets the paragraph's level.
            int paragraph = 0;
            foreach (BidiClass type in original)
            {
                if (type == BidiClass.L) break;
                if (type == BidiClass.R || type == BidiClass.AL)
                {
                    paragraph = 1;
                    break;
                }
            }

            BidiClass embedding = paragraph == 1 ? BidiClass.R : BidiClass.L;
            var types = (BidiClass[])original.Clone();

            // W1: a mark takes the class of what is before it, or the start's.
            for (int i = 0; i < n; i++)
                if (types[i] == BidiClass.NSM) types[i] = i == 0 ? embedding : types[i - 1];

            // W2: a European digit after Arabic letters is an Arabic one. W3: an Arabic letter is R.
            BidiClass strong = embedding;
            for (int i = 0; i < n; i++)
            {
                if (types[i] == BidiClass.L || types[i] == BidiClass.R || types[i] == BidiClass.AL) strong = types[i];
                else if (types[i] == BidiClass.EN && strong == BidiClass.AL) types[i] = BidiClass.AN;
            }

            for (int i = 0; i < n; i++)
                if (types[i] == BidiClass.AL) types[i] = BidiClass.R;

            // W4: one separator between two numbers of a kind joins them.
            for (int i = 1; i < n - 1; i++)
            {
                if (types[i] == BidiClass.ES && types[i - 1] == BidiClass.EN && types[i + 1] == BidiClass.EN) types[i] = BidiClass.EN;
                else if (types[i] == BidiClass.CS && types[i - 1] == BidiClass.EN && types[i + 1] == BidiClass.EN) types[i] = BidiClass.EN;
                else if (types[i] == BidiClass.CS && types[i - 1] == BidiClass.AN && types[i + 1] == BidiClass.AN) types[i] = BidiClass.AN;
            }

            // W5: a run of terminators next to a European number is part of it.
            for (int i = 0; i < n; i++)
            {
                if (types[i] != BidiClass.ET) continue;
                int end = i;
                while (end < n && types[end] == BidiClass.ET) end++;
                bool number = (i > 0 && types[i - 1] == BidiClass.EN) || (end < n && types[end] == BidiClass.EN);
                if (number)
                    for (int k = i; k < end; k++) types[k] = BidiClass.EN;
                i = end - 1;
            }

            // W6: the separators and terminators left are other neutrals.
            for (int i = 0; i < n; i++)
                if (types[i] == BidiClass.ES || types[i] == BidiClass.ET || types[i] == BidiClass.CS) types[i] = BidiClass.ON;

            // W7: a European number after left-to-right letters, or at the start of a left-to-right line, is L.
            strong = embedding;
            for (int i = 0; i < n; i++)
            {
                if (types[i] == BidiClass.L || types[i] == BidiClass.R) strong = types[i];
                else if (types[i] == BidiClass.EN && strong == BidiClass.L) types[i] = BidiClass.L;
            }

            // N1, N2: a run of neutrals between two sides of one direction takes it, numbers counting as R; else the
            // paragraph's direction.
            for (int i = 0; i < n; i++)
            {
                if (!IsNeutral(types[i])) continue;
                int end = i;
                while (end < n && IsNeutral(types[end])) end++;
                BidiClass before = i == 0 ? embedding : Direction(types[i - 1]);
                BidiClass after = end == n ? embedding : Direction(types[end]);
                BidiClass resolved = before == after ? before : embedding;
                for (int k = i; k < end; k++) types[k] = resolved;
                i = end - 1;
            }

            // I1, I2.
            var levels = new int[n];
            for (int i = 0; i < n; i++)
            {
                if (paragraph == 0)
                    levels[i] = types[i] == BidiClass.R ? 1 : types[i] == BidiClass.AN || types[i] == BidiClass.EN ? 2 : 0;
                else
                    levels[i] = types[i] == BidiClass.L || types[i] == BidiClass.AN || types[i] == BidiClass.EN ? 2 : 1;
            }

            // L1: a segment separator, the white space before it and the white space at the line's end take the
            // paragraph's level.
            for (int i = n - 1, trailing = 1; i >= 0; i--)
            {
                if (original[i] == BidiClass.S)
                {
                    levels[i] = paragraph;
                    trailing = 1;
                }
                else if (original[i] == BidiClass.WS && trailing == 1)
                {
                    levels[i] = paragraph;
                }
                else
                {
                    trailing = 0;
                }
            }

            return levels;
        }

        // L2: the display order of the code points, from the highest level to the lowest odd one each run at or above it
        // reversed.
        internal static int[] Order(IReadOnlyList<int> levels)
        {
            int n = levels.Count;
            var order = new int[n];
            int highest = 0, lowestOdd = int.MaxValue;
            for (int i = 0; i < n; i++)
            {
                order[i] = i;
                highest = Math.Max(highest, levels[i]);
                if ((levels[i] & 1) == 1) lowestOdd = Math.Min(lowestOdd, levels[i]);
            }

            for (int level = highest; level >= lowestOdd && level > 0; level--)
            {
                for (int i = 0; i < n; i++)
                {
                    if (levels[order[i]] < level) continue;
                    int end = i;
                    while (end < n && levels[order[end]] >= level) end++;
                    Array.Reverse(order, i, end - i);
                    i = end - 1;
                }
            }

            return order;
        }

        // A code point's general category; a lone surrogate's is Surrogate.
        private static UnicodeCategory Category(int point)
            => point < 0x10000 ? CharUnicodeInfo.GetUnicodeCategory((char)point) : CharUnicodeInfo.GetUnicodeCategory(char.ConvertFromUtf32(point), 0);

        // A code point as UTF-16; a lone surrogate as itself, for the writer after to refuse.
        private static string Text(int point) => point < 0x10000 ? ((char)point).ToString() : char.ConvertFromUtf32(point);

        private static bool IsNeutral(BidiClass type)
            => type == BidiClass.WS || type == BidiClass.ON || type == BidiClass.S;

        // A resolved class as N1 sees it: numbers stand for R.
        private static BidiClass Direction(BidiClass type) => type == BidiClass.L ? BidiClass.L : BidiClass.R;
    }
}

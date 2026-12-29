using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Text;

namespace mbi.platform.drawing.pdf
{
    /// <summary>
    /// The glyphs a text uses, cut from a TrueType font for embedding in a PDF: every glyph keeps its number, and the
    /// glyphs the text does not use are left empty (#1106).
    /// </summary>
    /// <remarks>
    /// Immutable once it is built. Its font holds, of the font's own tables, cvt, fpgm, glyf, head, hhea, hmtx, loca,
    /// maxp and prep, in that order; glyf keeps only the kept glyphs' bytes, and loca is written in its long format.
    /// </remarks>
    public sealed class FontSubset
    {
        // The tables the subset is written of, in the ordinal order of their tags ("cvt " ends in a space).
        private static readonly string[] SubsetTags = { "cvt ", "fpgm", "glyf", "head", "hhea", "hmtx", "loca", "maxp", "prep" };

        private readonly byte[] _data;
        private readonly ReadOnlyCollection<int> _codePoints, _glyphs, _missing;
        private readonly ReadOnlyDictionary<int, int> _glyphOf;
        private readonly Dictionary<int, int> _advances;
        private readonly int _unitsPerEm;

        private FontSubset(byte[] data, List<int> codePoints, Dictionary<int, int> glyphOf, List<int> glyphs, List<int> missing,
            Dictionary<int, int> advances, int unitsPerEm)
        {
            _data = data;
            _codePoints = codePoints.AsReadOnly();
            _glyphOf = new ReadOnlyDictionary<int, int>(glyphOf);
            _glyphs = glyphs.AsReadOnly();
            _missing = missing.AsReadOnly();
            _advances = advances;
            _unitsPerEm = unitsPerEm;
        }

        internal static void CheckLicence(TrueTypeFont font)
        {
            int flags = font.EmbeddingFlags;
            if ((flags & 0x000F) == 0x0002 || (flags & 0x0200) != 0)
                throw new InvalidOperationException("The font's licence does not allow embedding its outlines.");
            if ((flags & 0x0100) != 0)
                throw new InvalidOperationException("The font's licence does not allow a subset.");
        }

        /// <summary>
        /// The subset of <paramref name="font"/> that <paramref name="text"/> uses: glyph 0, the glyph of each of its code
        /// points, and every glyph a kept composite glyph names, followed until none is new.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="font"/> or <paramref name="text"/> is null.</exception>
        /// <exception cref="InvalidOperationException">
        /// The font's licence (<see cref="TrueTypeFont.EmbeddingFlags"/>) forbids embedding its outlines, being restricted
        /// or bitmap only, or forbids a subset.
        /// </exception>
        /// <exception cref="ArgumentException"><paramref name="text"/> holds a lone surrogate.</exception>
        public static FontSubset Of(TrueTypeFont font, string text)
        {
            if (font == null) throw new ArgumentNullException(nameof(font));
            if (text == null) throw new ArgumentNullException(nameof(text));

            CheckLicence(font);

            // The distinct code points, in the order first seen, a high and a low surrogate joined into one.
            var codePoints = new List<int>();
            var glyphOf = new Dictionary<int, int>();
            var missing = new List<int>();
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                int codePoint;
                if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                {
                    codePoint = char.ConvertToUtf32(c, text[i + 1]);
                    i++;
                }
                else if (char.IsSurrogate(c))
                {
                    throw new ArgumentException("The text has a lone surrogate at index " + i + ".", nameof(text));
                }
                else
                {
                    codePoint = c;
                }
                if (glyphOf.ContainsKey(codePoint)) continue;
                int glyph = font.GlyphOf(codePoint);
                codePoints.Add(codePoint);
                glyphOf.Add(codePoint, glyph);
                if (glyph == 0) missing.Add(codePoint);
            }

            // Glyph 0, the text's glyphs, and the components of every kept composite glyph, until none is new; a glyph
            // is walked once, so a component cycle ends.
            var kept = new SortedSet<int> { 0 };
            var pending = new Stack<int>();
            pending.Push(0);
            foreach (int glyph in glyphOf.Values)
                if (kept.Add(glyph)) pending.Push(glyph);
            while (pending.Count > 0)
                foreach (int component in font.Components(pending.Pop()))
                    if (kept.Add(component)) pending.Push(component);

            var glyphs = new List<int>(kept);
            var advances = new Dictionary<int, int>();
            foreach (int glyph in glyphs) advances.Add(glyph, font.Advance(glyph));
            return new FontSubset(Write(font, kept), codePoints, glyphOf, glyphs, missing, advances, font.UnitsPerEm);
        }

        /// <summary>A copy of the subset's TrueType font, ready to embed.</summary>
        public byte[] Data => (byte[])_data.Clone();

        /// <summary>The text's distinct code points, in the order each is first seen.</summary>
        public IReadOnlyList<int> CodePoints => _codePoints;

        /// <summary>The glyph the font gives each of <see cref="CodePoints"/>, 0 where it has none.</summary>
        public IReadOnlyDictionary<int, int> GlyphOf => _glyphOf;

        /// <summary>The glyphs the subset keeps, ascending, each once.</summary>
        public IReadOnlyList<int> Glyphs => _glyphs;

        /// <summary>The code points the font has no glyph for, in the order of <see cref="CodePoints"/>.</summary>
        public IReadOnlyList<int> Missing => _missing;

        /// <summary>The em square's side of the font the subset is cut from, in font units.</summary>
        public int UnitsPerEm => _unitsPerEm;

        /// <summary>
        /// A kept glyph's advance in thousandths of an em, rounded half away from zero, as a PDF's <c>/W</c> array takes it.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="glyph"/> is not one of <see cref="Glyphs"/>.</exception>
        public int Width(int glyph)
        {
            int advance;
            if (!_advances.TryGetValue(glyph, out advance))
                throw new ArgumentOutOfRangeException(nameof(glyph), glyph, "The glyph is not one the subset keeps.");
            return (int)Math.Round(advance * 1000.0 / _unitsPerEm, MidpointRounding.AwayFromZero);
        }

        /// <summary>The subset's font file: its directory, then its tables, each at a multiple of 4.</summary>
        private static byte[] Write(TrueTypeFont font, SortedSet<int> kept)
        {
            // glyf holds each kept glyph's bytes padded to a multiple of 4, and loca the long offset of each glyph in it.
            var glyf = new MemoryStream();
            var loca = new byte[4 * (font.GlyphCount + 1)];
            for (int glyph = 0; glyph < font.GlyphCount; glyph++)
            {
                Put32(loca, 4 * glyph, (uint)glyf.Length);
                if (!kept.Contains(glyph)) continue;
                byte[] bytes = font.GlyphData(glyph);
                glyf.Write(bytes, 0, bytes.Length);
                glyf.Write(new byte[Pad(bytes.Length) - bytes.Length], 0, Pad(bytes.Length) - bytes.Length);
            }
            Put32(loca, 4 * font.GlyphCount, (uint)glyf.Length);

            var tags = new List<string>();
            var tables = new List<byte[]>();
            int headAt = -1;
            foreach (string tag in SubsetTags)
            {
                byte[] table;
                if (tag == "glyf") table = glyf.ToArray();
                else if (tag == "loca") table = loca;
                else table = font.Table(tag);
                if (table == null) continue;
                if (tag == "head")
                {
                    // indexToLocFormat is 1, as loca is long, and checkSumAdjustment is 0 until the whole file is summed.
                    table[50] = 0;
                    table[51] = 1;
                    Put32(table, 8, 0);
                    headAt = tables.Count;
                }
                tags.Add(tag);
                tables.Add(table);
            }

            int count = tables.Count, power = 1, log = 0;
            while (power * 2 <= count)
            {
                power *= 2;
                log++;
            }
            int size = 12 + 16 * count;
            foreach (byte[] table in tables) size += Pad(table.Length);

            var data = new byte[size];
            Put32(data, 0, 0x00010000);
            Put16(data, 4, count);
            Put16(data, 6, 16 * power);
            Put16(data, 8, log);
            Put16(data, 10, count * 16 - 16 * power);
            int offset = 12 + 16 * count, headOffset = 0;
            for (int i = 0; i < count; i++)
            {
                int record = 12 + 16 * i;
                Encoding.ASCII.GetBytes(tags[i], 0, 4, data, record);
                Put32(data, record + 4, Checksum(tables[i], 0, tables[i].Length));
                Put32(data, record + 8, (uint)offset);
                Put32(data, record + 12, (uint)tables[i].Length);
                Array.Copy(tables[i], 0, data, offset, tables[i].Length);
                if (i == headAt) headOffset = offset;
                offset += Pad(tables[i].Length);
            }
            if (headAt >= 0) Put32(data, headOffset + 8, unchecked(0xB1B0AFBAu - Checksum(data, 0, data.Length)));
            return data;
        }

        /// <summary>A length rounded up to a multiple of 4.</summary>
        private static int Pad(int length) => (length + 3) & ~3;

        /// <summary>The sum, mod 2^32, of bytes read as big-endian uints, the last padded with zeros.</summary>
        private static uint Checksum(byte[] bytes, int from, int length)
        {
            uint sum = 0;
            for (int i = 0; i < length; i += 4)
            {
                uint word = 0;
                for (int k = 0; k < 4; k++)
                    word = (word << 8) | (i + k < length ? bytes[from + i + k] : 0u);
                unchecked { sum += word; }
            }
            return sum;
        }

        /// <summary>Writes a big-endian ushort.</summary>
        private static void Put16(byte[] bytes, int at, int value)
        {
            bytes[at] = (byte)(value >> 8);
            bytes[at + 1] = (byte)value;
        }

        /// <summary>Writes a big-endian uint.</summary>
        private static void Put32(byte[] bytes, int at, uint value)
        {
            bytes[at] = (byte)(value >> 24);
            bytes[at + 1] = (byte)(value >> 16);
            bytes[at + 2] = (byte)(value >> 8);
            bytes[at + 3] = (byte)value;
        }
    }
}

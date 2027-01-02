using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text;

namespace mbi.platform.drawing.pdf
{
    /// <summary>
    /// A TrueType font read from its bytes: its metrics, the glyph of each character, and each glyph's outline bytes, for
    /// embedding a subset in a PDF (#1106).
    /// </summary>
    /// <remarks>
    /// Immutable once it is built, and every array it gives is a copy. A read that would pass the end of its table refuses
    /// the font as its constructor refuses what is not one TrueType font.
    /// </remarks>
    public sealed class TrueTypeFont
    {
        /// <summary>A table's record in the directory: its tag, and where in the font's bytes its own are.</summary>
        private sealed class FontTable
        {
            public readonly string Tag;
            public readonly int Offset;
            public readonly int Length;

            public FontTable(string tag, int offset, int length)
            {
                Tag = tag;
                Offset = offset;
                Length = length;
            }
        }

        // The first four bytes: a collection of fonts, PostScript outlines, and each signature of a TrueType font.
        private const uint Collection = 0x74746366;    // "ttcf"
        private const uint PostScript = 0x4F54544F;   // "OTTO"
        private const uint VersionOne = 0x00010000;
        private const uint True = 0x74727565;         // "true"

        private readonly byte[] _data;
        private readonly FontTable[] _tables;
        private readonly ReadOnlyCollection<string> _tags;
        private readonly int _unitsPerEm, _locFormat, _xMin, _yMin, _xMax, _yMax, _glyphCount, _ascent, _descent, _capHeight,
            _embeddingFlags, _hMetrics;
        private readonly FontTable _hmtx, _loca, _glyf, _cmap;
        private readonly int _cmapAt, _cmapFormat;

        /// <summary>
        /// The font in <paramref name="data"/>, of which the font's own copy is kept. The bytes are refused, with an
        /// <see cref="ArgumentException"/> naming "data", when they are not one TrueType font: fewer than 12, of another
        /// signature, with a directory or a table that passes the end of the bytes, without one of the six tables the
        /// font is read through, or with an hmtx or a loca too short for the advances and glyphs hhea and maxp count.
        /// Checksums are not checked.
        /// </summary>
        /// <exception cref="NotSupportedException">The bytes are a font collection or a font of PostScript outlines.</exception>
        public TrueTypeFont(byte[] data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (data.Length < 12) throw NotFont();
            uint signature = At32(data, 0);
            if (signature == Collection) throw new NotSupportedException("A font collection is not embedded: give one font of it.");
            if (signature == PostScript) throw new NotSupportedException("Only TrueType outlines are embedded.");
            if (signature != VersionOne && signature != True) throw NotFont();

            _data = (byte[])data.Clone();
            int count = At16(_data, 4);
            if (count > (_data.Length - 12) / 16) throw PastEnd("directory");
            _tables = new FontTable[count];
            for (int i = 0; i < count; i++)
            {
                int record = 12 + 16 * i;
                uint offset = At32(_data, record + 8), length = At32(_data, record + 12);
                if (offset > _data.Length || length > _data.Length - offset) throw PastEnd(Tag(_data, record));
                _tables[i] = new FontTable(Tag(_data, record), (int)offset, (int)length);
            }
            _tags = new ReadOnlyCollection<string>(Array.ConvertAll(_tables, table => table.Tag));

            FontTable head = Need("head"), hhea = Need("hhea"), os2 = Find("OS/2");
            _hmtx = Need("hmtx");
            _loca = Need("loca");
            _glyf = Need("glyf");
            _unitsPerEm = U16(head, 18);
            _locFormat = S16(head, 50);
            _xMin = S16(head, 36);
            _yMin = S16(head, 38);
            _xMax = S16(head, 40);
            _yMax = S16(head, 42);
            _glyphCount = U16(Need("maxp"), 4);
            _ascent = S16(hhea, 4);
            _descent = S16(hhea, 6);
            _hMetrics = U16(hhea, 34);
            _embeddingFlags = os2 == null ? 0 : U16(os2, 8);

            // hmtx and loca are sized here, so that Advance and GlyphData never find them short: hmtx holds an advance
            // and a bearing for each of the numberOfHMetrics, at least one, and loca one entry more than there are glyphs.
            if (_hMetrics == 0) throw new ArgumentException("The font's 'hhea' table counts no advance widths.", "data");
            if (_hmtx.Length < 4 * _hMetrics) throw TooShort(_hmtx);
            if (_loca.Length < (_glyphCount + 1) * (_locFormat == 0 ? 2 : 4)) throw TooShort(_loca);

            // OS/2 holds sCapHeight from version 2 on; before that, and without the table, the ascent stands in.
            _capHeight = os2 != null && U16(os2, 0) >= 2 ? S16(os2, 88) : _ascent;

            // The subtable GlyphOf reads: that for every character Windows names (platform 3, encoding 10) where it is
            // format 12, else that for the Basic Multilingual Plane (platform 3, encoding 1) in format 4, else platform
            // 0's, in format 12 and then in format 4. Without one of them, the font maps every character to .notdef.
            FontTable cmap = Find("cmap");
            if (cmap != null)
            {
                int at = Subtable(cmap, 3, 10, 12);
                if (at < 0) at = Subtable(cmap, 3, 1, 4);
                if (at < 0) at = Subtable(cmap, 0, -1, 12);
                if (at < 0) at = Subtable(cmap, 0, -1, 4);
                if (at >= 0)
                {
                    _cmap = cmap;
                    _cmapAt = at;
                    _cmapFormat = U16(cmap, at);
                }
            }
        }

        /// <summary>The em square's side, in font units (<c>head.unitsPerEm</c>).</summary>
        public int UnitsPerEm => _unitsPerEm;

        /// <summary>How loca holds its offsets, 0 for short ones, each half an offset, and 1 for long (<c>head.indexToLocFormat</c>).</summary>
        public int IndexToLocFormat => _locFormat;

        /// <summary>The least x of the font's glyphs, in font units (<c>head.xMin</c>).</summary>
        public int XMin => _xMin;

        /// <summary>The least y of the font's glyphs, in font units (<c>head.yMin</c>).</summary>
        public int YMin => _yMin;

        /// <summary>The greatest x of the font's glyphs, in font units (<c>head.xMax</c>).</summary>
        public int XMax => _xMax;

        /// <summary>The greatest y of the font's glyphs, in font units (<c>head.yMax</c>).</summary>
        public int YMax => _yMax;

        /// <summary>The glyphs the font holds, <c>.notdef</c> the first of them (<c>maxp.numGlyphs</c>).</summary>
        public int GlyphCount => _glyphCount;

        /// <summary>The ascent, in font units (<c>hhea.ascender</c>).</summary>
        public int Ascent => _ascent;

        /// <summary>The descent, in font units, 0 or below (<c>hhea.descender</c>).</summary>
        public int Descent => _descent;

        /// <summary>
        /// The cap height, in font units: <c>OS/2.sCapHeight</c> where the table is there at version 2 or later, else
        /// <see cref="Ascent"/>.
        /// </summary>
        public int CapHeight => _capHeight;

        /// <summary>The embedding permissions, the bits of <c>OS/2.fsType</c>, or 0 where the font has no <c>OS/2</c> table.</summary>
        public int EmbeddingFlags => _embeddingFlags;

        /// <summary>The tags of the font's tables, in the order its directory lists them.</summary>
        public IReadOnlyList<string> Tags => _tags;

        /// <summary>A copy of the bytes of the table of a tag, or null when the font has none.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="tag"/> is null.</exception>
        public byte[] Table(string tag)
        {
            if (tag == null) throw new ArgumentNullException(nameof(tag));
            FontTable table = Find(tag);
            if (table == null) return null;
            var bytes = new byte[table.Length];
            Array.Copy(_data, table.Offset, bytes, 0, bytes.Length);
            return bytes;
        }

        /// <summary>
        /// The glyph the font gives a Unicode code point, read from its cmap; 0, <c>.notdef</c>, when the font has none
        /// for it, no cmap to read, or a glyph that is not one of its <see cref="GlyphCount"/>.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="codePoint"/> is below 0 or above 0x10FFFF.</exception>
        /// <exception cref="ArgumentException">The font's cmap subtable passes the end of its table.</exception>
        public int GlyphOf(int codePoint)
        {
            if (codePoint < 0 || codePoint > 0x10FFFF)
                throw new ArgumentOutOfRangeException(nameof(codePoint), codePoint, "A Unicode code point is from 0 to 0x10FFFF.");
            if (_cmap == null) return 0;
            long glyph = _cmapFormat == 12 ? OfGroup(codePoint) : OfSegment(codePoint);
            return glyph >= 0 && glyph < _glyphCount ? (int)glyph : 0;
        }

        /// <summary>
        /// The distinct Unicode points that would use glyph zero, in text order. Ignore line breaks, tabs and
        /// no-break spaces. Without a usable character map there is no coverage to check.
        /// </summary>
        public int[] MissingCharacters(string text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            if (_cmap == null) return Array.Empty<int>();
            var seen = new HashSet<int>();
            var missing = new List<int>();
            for (int i = 0; i < text.Length; i++)
            {
                int point = char.IsSurrogatePair(text, i) ? char.ConvertToUtf32(text, i++) : text[i];
                if (point == '\r' || point == '\n' || point == '\t' || point == '\u00A0') continue;
                if (seen.Add(point) && GlyphOf(point) == 0) missing.Add(point);
            }
            return missing.ToArray();
        }

        /// <summary>
        /// The advance width of a glyph, in font units: its own in hmtx, and for a glyph at or past the table's count of
        /// them (<c>hhea.numberOfHMetrics</c>) the last one in the table.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="glyph"/> is below 0 or at <see cref="GlyphCount"/>.</exception>
        public int Advance(int glyph)
        {
            CheckGlyph(glyph);
            return U16(_hmtx, 4 * Math.Min(glyph, _hMetrics - 1));
        }

        /// <summary>
        /// A copy of the glyph's bytes in glyf, from where loca says the glyph starts to where it says the next one does,
        /// and so empty for a glyph with no outline.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="glyph"/> is below 0 or at <see cref="GlyphCount"/>.</exception>
        /// <exception cref="ArgumentException">loca gives the glyph a range that runs backwards or passes the end of glyf.</exception>
        public byte[] GlyphData(int glyph)
        {
            CheckGlyph(glyph);
            uint from = Loca(glyph), to = Loca(glyph + 1);
            if (from > to || to > (uint)_glyf.Length) throw TooShort(_glyf);
            var bytes = new byte[to - from];
            Array.Copy(_data, _glyf.Offset + (int)from, bytes, 0, bytes.Length);
            return bytes;
        }

        /// <summary>
        /// The lowest and the highest point of a glyph's outline, in font units above the baseline, so that a letter that
        /// goes below it has a lowest point under 0: yMin and yMax of the glyph's header in glyf. Null for a glyph with no
        /// outline, such as a space's: no bytes, or a header of no contours.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="glyph"/> is below 0 or at <see cref="GlyphCount"/>.</exception>
        /// <exception cref="ArgumentException">loca gives the glyph a range that runs backwards or passes the end of glyf.</exception>
        public (int Lowest, int Highest)? VerticalExtent(int glyph)
        {
            // The header is ten bytes: numberOfContours, below 0 for a composite, then xMin, yMin, xMax and yMax.
            byte[] bytes = GlyphData(glyph);
            if (bytes.Length < 10 || At16(bytes, 0) == 0) return null;
            return (unchecked((short)At16(bytes, 4)), unchecked((short)At16(bytes, 8)));
        }

        /// <summary>
        /// The glyph index of each component of a composite glyph, in the glyph's order; empty for a glyph that is not
        /// composite. A component may name any of the font's glyphs, the glyph itself included, so a caller that walks
        /// the components of components must guard against a cycle.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="glyph"/> is below 0 or at <see cref="GlyphCount"/>.</exception>
        /// <exception cref="ArgumentException">
        /// The glyph's bytes are malformed: its range in loca, a component that runs past its end, or a component that
        /// names a glyph past <see cref="GlyphCount"/>.
        /// </exception>
        public IReadOnlyList<int> Components(int glyph)
        {
            CheckGlyph(glyph);
            var components = new List<int>();
            byte[] bytes = GlyphData(glyph);
            if (bytes.Length < 10 || unchecked((short)At16(bytes, 0)) >= 0) return components;
            for (int at = 10; ; )
            {
                // The components follow numberOfContours and the bounding box: flags, the glyph index, then the arguments
                // (two words where flag 0x0001 is set, else two bytes) and a transform, by flags 0x0008, 0x0040 and 0x0080.
                if (at + 4 > bytes.Length) throw TooShort(_glyf);
                int flags = At16(bytes, at), component = At16(bytes, at + 2);
                if (component >= _glyphCount)
                    throw new ArgumentException("A composite glyph in the font's 'glyf' table names a glyph the font does not have.", "data");
                components.Add(component);
                if ((flags & 0x0020) == 0) return components;
                at += 4 + ((flags & 0x0001) != 0 ? 4 : 2) + ((flags & 0x0008) != 0 ? 2 : 0)
                    + ((flags & 0x0040) != 0 ? 4 : 0) + ((flags & 0x0080) != 0 ? 8 : 0);
            }
        }

        /// <summary>Refuses a glyph that is not one of the font's.</summary>
        private void CheckGlyph(int glyph)
        {
            if (glyph < 0 || glyph >= _glyphCount)
                throw new ArgumentOutOfRangeException(nameof(glyph), glyph, "The glyph is one of the font's " + _glyphCount + ".");
        }

        /// <summary>
        /// Where a glyph's bytes start in glyf: its entry in loca, doubled where the entries are short, kept unsigned so
        /// that a long entry of 0x80000000 or more is never a negative offset.
        /// </summary>
        private uint Loca(int glyph) => _locFormat == 0 ? 2u * U16(_loca, 2 * glyph) : U32(_loca, 4 * glyph);

        /// <summary>
        /// Where in the cmap table the subtable for a platform and an encoding starts, where its format is the one given;
        /// an encoding below 0 is any of them, and below 0 is returned when the font has none.
        /// </summary>
        private int Subtable(FontTable cmap, int platform, int encoding, int format)
        {
            for (int i = 0; 12 + 8 * i <= cmap.Length && i < U16(cmap, 2); i++)
            {
                if (U16(cmap, 4 + 8 * i) != platform || (encoding >= 0 && U16(cmap, 6 + 8 * i) != encoding)) continue;
                int at = (int)U32(cmap, 8 + 8 * i);
                if (at >= 0 && at <= cmap.Length - 2 && U16(cmap, at) == format) return at;
            }
            return -1;
        }

        /// <summary>
        /// A format 12 subtable's glyph: the startGlyphID of the group holding the code point, moved on by the code
        /// point's distance from the group's start, as a long so that no startGlyphID wraps; 0 when no group holds it.
        /// </summary>
        private long OfGroup(int codePoint)
        {
            uint groups = U32(_cmap, _cmapAt + 12);
            for (uint group = 0; group < groups; group++)
            {
                int at = _cmapAt + 16 + (int)(12L * group);
                uint start = U32(_cmap, at), end = U32(_cmap, at + 4);
                if ((uint)codePoint >= start && (uint)codePoint <= end)
                    return (long)U32(_cmap, at + 8) + codePoint - start;
            }
            return 0;
        }

        /// <summary>
        /// A format 4 subtable's glyph: the first segment whose endCode reaches the code point gives it by idDelta, or by
        /// what idRangeOffset leads to and then by idDelta, a 0 staying 0; 0 when no segment holds it.
        /// </summary>
        private int OfSegment(int codePoint)
        {
            int segments = U16(_cmap, _cmapAt + 6) / 2;
            for (int i = 0; i < segments; i++)
            {
                if (U16(_cmap, _cmapAt + 14 + 2 * i) < codePoint) continue;
                int start = U16(_cmap, _cmapAt + 16 + 2 * segments + 2 * i);
                if (start > codePoint) return 0;
                int delta = S16(_cmap, _cmapAt + 16 + 4 * segments + 2 * i);
                int range = U16(_cmap, _cmapAt + 16 + 6 * segments + 2 * i);
                if (range == 0) return (codePoint + delta) & 0xFFFF;

                // From idRangeOffset's own bytes, as the specification says: that many bytes on, then one entry for
                // each code point from startCode.
                int glyph = U16(_cmap, _cmapAt + 16 + 6 * segments + 2 * i + range + 2 * (codePoint - start));
                return glyph == 0 ? 0 : (glyph + delta) & 0xFFFF;
            }
            return 0;
        }

        /// <summary>The table of a tag, the first the directory lists; null when the font has none.</summary>
        private FontTable Find(string tag)
        {
            foreach (FontTable table in _tables)
                if (table.Tag == tag) return table;
            return null;
        }

        /// <summary>A table the font is read through, refused when it is not there.</summary>
        private FontTable Need(string tag)
        {
            FontTable table = Find(tag);
            if (table == null) throw new ArgumentException("The font has no '" + tag + "' table.", "data");
            return table;
        }

        /// <summary>The big-endian ushort at a table's byte <paramref name="at"/>, counted from the table's first.</summary>
        private ushort U16(FontTable table, int at)
        {
            if (at < 0 || at > table.Length - 2) throw TooShort(table);
            return At16(_data, table.Offset + at);
        }

        /// <summary>The big-endian int16 at a table's byte <paramref name="at"/>, counted from the table's first.</summary>
        private short S16(FontTable table, int at) => unchecked((short)U16(table, at));

        /// <summary>The big-endian uint at a table's byte <paramref name="at"/>, counted from the table's first.</summary>
        private uint U32(FontTable table, int at)
        {
            if (at < 0 || at > table.Length - 4) throw TooShort(table);
            return At32(_data, table.Offset + at);
        }

        /// <summary>The big-endian ushort at a byte of the font, with no check.</summary>
        private static ushort At16(byte[] bytes, int at) => (ushort)((bytes[at] << 8) | bytes[at + 1]);

        /// <summary>The big-endian uint at a byte of the font, with no check.</summary>
        private static uint At32(byte[] bytes, int at) => ((uint)At16(bytes, at) << 16) | At16(bytes, at + 2);

        /// <summary>The four bytes of a directory record, read as a tag.</summary>
        private static string Tag(byte[] bytes, int record) => Encoding.ASCII.GetString(bytes, record, 4);

        private static ArgumentException NotFont() => new ArgumentException("The bytes are not a TrueType font.", "data");

        private static ArgumentException PastEnd(string tag)
            => new ArgumentException("The font's '" + tag + "' table passes the end of its bytes.", "data");

        private static ArgumentException TooShort(FontTable table)
            => new ArgumentException("The font's '" + table.Tag + "' table is too short for what is read from it.", "data");
    }
}

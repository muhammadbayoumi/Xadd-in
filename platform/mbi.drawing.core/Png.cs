using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace mbi.platform.drawing
{
    public sealed partial class ImageData
    {
        private const string BadPng = "Incomplete or damaged PNG.";

        internal static uint Word(byte[] bytes, int p)
            => (uint)(bytes[p] << 24 | bytes[p + 1] << 16 | bytes[p + 2] << 8 | bytes[p + 3]);

        internal static uint Crc(byte[] bytes, int p, int end)
        {
            uint crc = uint.MaxValue;
            for (; p < end; p++)
            {
                crc ^= bytes[p];
                for (int bit = 0; bit < 8; bit++)
                    crc = (crc >> 1) ^ ((crc & 1) == 0 ? 0 : 0xedb88320u);
            }
            return ~crc;
        }

        private void ReadPng()
        {
            byte[] b = Encoded;
            Check(b.Length >= 8 && Word(b, 0) == 0x89504e47 && Word(b, 4) == 0x0d0a1a0a,
                "Expected a complete PNG or JPEG.");
            int type = -1;
            byte[] transparency = null;
            bool started = false, ended = false;
            using (var packed = new MemoryStream())
            {
                for (int start = 8; start <= b.Length - 12;)
                {
                    uint size = Word(b, start);
                    Check(size <= b.Length - start - 12, BadPng);
                    int p = start + 8, n = (int)size, end = p + n;
                    Check(Crc(b, p - 4, end) == Word(b, end), "Damaged PNG chunk checksum.");
                    for (int i = p - 4; i < p; i++)
                        Check(b[i] >= 'A' && b[i] <= 'Z' || b[i] >= 'a' && b[i] <= 'z', BadPng);
                    Check((b[p - 2] & 32) == 0, BadPng);
                    string name = Encoding.ASCII.GetString(b, p - 4, 4);
                    Check(start != 8 || name == "IHDR", BadPng);
                    if (started && name != "IDAT") ended = true;
                    switch (name)
                    {
                        case "IHDR":
                            Check(start == 8 && n == 13, BadPng);
                            Dimensions(Word(b, p), Word(b, p + 4));
                            Bits = b[p + 8];
                            type = b[p + 9];
                            Check(type == 0 || type == 2 || type == 3 || type == 4 || type == 6, BadPng);
                            Check(Bits == 8 || (Bits == 16 && type != 3) ||
                                ((type == 0 || type == 3) && (Bits == 1 || Bits == 2 || Bits == 4)), BadPng);
                            Check(b[p + 10] == 0 && b[p + 11] == 0, BadPng);
                            Check(b[p + 12] == 0, "An interlaced PNG needs Adam7 decoding. Save a non-interlaced PNG.");
                            Colours = type == 2 || type == 6 ? 3 : 1;
                            break;
                        case "PLTE":
                            Check(!started && Palette == null && transparency == null && type != 0 && type != 4 &&
                                n > 0 && n <= 768 && n % 3 == 0 && (type != 3 || n / 3 <= 1 << Bits), BadPng);
                            Palette = new byte[n];
                            Buffer.BlockCopy(b, p, Palette, 0, n);
                            break;
                        case "tRNS":
                            Check(!started && transparency == null &&
                                (type == 3 && Palette != null && n > 0 && n <= Palette.Length / 3 ||
                                 type == 0 && n == 2 || type == 2 && n == 6), BadPng);
                            if (type != 3)
                                for (int i = p; i < end; i += 2) Check(b[i] * 256 + b[i + 1] < (1 << Bits), BadPng);
                            transparency = new byte[n];
                            Buffer.BlockCopy(b, p, transparency, 0, n);
                            break;
                        case "IDAT":
                            Check(!ended && (type != 3 || Palette != null), BadPng);
                            started = true;
                            packed.Write(b, p, n);
                            break;
                        case "IEND":
                            Check(started && n == 0 && end + 4 == b.Length, BadPng);
                            if (type != 3) Palette = null;
                            ReadRows(packed.ToArray(), type == 4 || type == 6, transparency);
                            return;
                        default:
                            Check((b[p - 4] & 32) != 0, "Unsupported critical PNG chunk.");
                            break;
                    }
                    start = end + 4;
                }
            }
            throw new InvalidDataException(BadPng);
        }

        // DeflateStream can silently accept EOF without a final block. Supply the last byte separately
        // to detect trailing data and refuse a request for more input after the declared payload.
        private sealed class Payload : MemoryStream
        {
            internal Payload(byte[] z) : base(z, 2, z.Length - 6, false) { }

            public override int Read(byte[] buffer, int offset, int count)
            {
                int left = (int)(Length - Position);
                Check(left > 0, BadPng);
                return base.Read(buffer, offset, Math.Min(count, Math.Max(1, left - 1)));
            }
        }

        // RFC 1950 wrapper around raw deflate. Read exactly the declared rows, never expand into an unbounded stream.
        private void ReadRows(byte[] z, bool alpha, byte[] key)
        {
            Check(z.Length >= 8 && (z[0] & 15) == 8 && z[0] <= 120 && (z[1] & 32) == 0 &&
                (256 * z[0] + z[1]) % 31 == 0, BadPng);
            int pixelBits = Bits * (Colours + (alpha ? 1 : 0));
            int stride = 1 + (Width * pixelBits + 7) / 8;
            var rows = new byte[stride * Height];
            using (var input = new Payload(z))
            using (var stream = new DeflateStream(input, CompressionMode.Decompress))
            {
                for (int offset = 0; offset < rows.Length;)
                {
                    int count = stream.Read(rows, offset, rows.Length - offset);
                    Check(count > 0, BadPng);
                    offset += count;
                }
                Check(stream.ReadByte() == -1 && input.Position == input.Length, BadPng);
            }
            uint a = 1, b = 0;
            foreach (byte sample in rows) { a = (a + sample) % 65521; b = (b + a) % 65521; }
            Check((b << 16 | a) == Word(z, z.Length - 4), "Damaged PNG pixel checksum.");

            // Opaque data and colour-keyed data keep their original predictor and compression.
            Samples = z;
            int colourBytes = Colours * Bits / 8;
            int colourStride = 1 + Width * colourBytes;
            if (alpha) Samples = new byte[Height * colourStride];
            AlphaBits = alpha ? Bits : 8;
            int maskStride = 1 + Width * (AlphaBits / 8);
            if (alpha || key != null) Alpha = new byte[Height * maskStride];
            for (int y = 0; y < Height; y++)
            {
                int row = y * stride;
                Check(rows[row] <= 4, "Unknown PNG row filter.");
                if (Alpha == null && Palette == null) continue;
                int step = (pixelBits + 7) / 8;
                Unfilter(rows, row, stride, step);
                for (int x = 0; x < Width; x++)
                {
                    int p = row + 1 + x * step, m = y * maskStride + 1 + x * (AlphaBits / 8);
                    if (alpha)
                    {
                        Buffer.BlockCopy(rows, p, Samples, y * colourStride + 1 + x * colourBytes, colourBytes);
                        Buffer.BlockCopy(rows, p + colourBytes, Alpha, m, Bits / 8);
                    }
                    else if (Palette != null || Bits < 8)
                    {
                        int sample = (rows[row + 1 + x * Bits / 8] >> (8 - Bits - x * Bits % 8)) & ((1 << Bits) - 1);
                        if (Palette != null)
                        {
                            Check(sample < Palette.Length / 3, BadPng);
                            if (key != null) Alpha[m] = sample < key.Length ? key[sample] : (byte)255;
                        }
                        else Alpha[m] = (byte)(sample == key[1] ? 0 : 255);
                    }
                    else
                    {
                        for (int c = 0; c < Colours; c++)
                        {
                            int value = Bits == 8 ? rows[p + c] : rows[p + 2 * c] * 256 + rows[p + 2 * c + 1];
                            if (value != key[2 * c] * 256 + key[2 * c + 1]) Alpha[m] = 255;
                        }
                    }
                }
            }
            if (alpha) Samples = pdf.PdfFile.Zlib(Samples);
            if (Alpha != null) Alpha = pdf.PdfFile.Zlib(Alpha);
        }

        // PNG 1.2 section 6. Reconstruct bytes before separating channels, including both bytes of 16-bit samples.
        private static void Unfilter(byte[] rows, int row, int stride, int step)
        {
            int filter = rows[row];
            if (filter == 0) return;
            for (int i = row + 1; i < row + stride; i++)
            {
                int left = i > row + step ? rows[i - step] : 0;
                int up = row > 0 ? rows[i - stride] : 0;
                int corner = row > 0 && i > row + step ? rows[i - stride - step] : 0;
                int prediction = left;
                if (filter == 2) prediction = up;
                if (filter == 3) prediction = (left + up) / 2;
                if (filter == 4)
                {
                    int p = left + up - corner;
                    int a = Math.Abs(p - left), b = Math.Abs(p - up), c = Math.Abs(p - corner);
                    prediction = a <= b && a <= c ? left : b <= c ? up : corner;
                }
                rows[i] = unchecked((byte)(rows[i] + prediction));
            }
        }
    }
}

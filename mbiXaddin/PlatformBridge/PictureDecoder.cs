using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using mbi.platform.drawing;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>WPF's Windows Imaging Component decoder. No stream or source picture is retained.</summary>
    internal sealed class PictureDecoder : IPictureDecoder
    {
        /// <inheritdoc/>
        public byte[] Decode(byte[] bytes, int maxWidth, int maxHeight, int maxPixels, out PictureProblem problem)
        {
            problem = PictureProblem.Format;
            if (bytes == null || bytes.Length < 8 || !Header(bytes, out uint w, out uint h, out int turn)) return null;
            if ((ulong)w * h > (ulong)maxPixels) { problem = PictureProblem.Pixels; return null; }
            problem = PictureProblem.Damaged;
            if (w == 0 || h == 0 || maxWidth <= 0 || maxHeight <= 0) return null;
            if (turn >= 5) { int swap = maxWidth; maxWidth = maxHeight; maxHeight = swap; }
            double scale = Math.Min(1, Math.Min(maxWidth / (double)w, maxHeight / (double)h));
            int width = Math.Max(1, (int)Math.Round(w * scale)), height = Math.Max(1, (int)Math.Round(h * scale));
            try
            {
                using (var input = new MemoryStream(bytes, false))
                using (var output = new MemoryStream())
                {
                    // OnLoad finishes decoding before the stream closes. Leave IgnoreColorProfile off:
                    // BitmapImage uses WIC to convert embedded profiles to sRGB.
                    var image = new BitmapImage();
                    image.BeginInit();
                    image.CacheOption = BitmapCacheOption.OnLoad;
                    image.StreamSource = input;
                    image.DecodePixelWidth = width;
                    image.DecodePixelHeight = height;
                    image.EndInit();
                    image.Freeze();
                    BitmapSource source = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
                    int rotation = new[] { 0, 0, 0, 180, 180, 90, 90, 270, 270 }[turn];
                    var matrix = Matrix.Identity;
                    matrix.Rotate(rotation);
                    if (turn == 2 || turn == 4 || turn == 5 || turn == 7) matrix.Scale(-1, 1);
                    if (!matrix.IsIdentity) source = new TransformedBitmap(source, new MatrixTransform(matrix));
                    var encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(source));
                    encoder.Save(output);
                    problem = PictureProblem.None;
                    return output.ToArray();
                }
            }
            catch (Exception e) when (e is ExternalException || e is ArgumentException || e is OutOfMemoryException ||
                                      e is InvalidOperationException || e is IOException || e is NotSupportedException || e is FormatException)
            { return null; }
        }

        private static bool Header(byte[] b, out uint w, out uint h, out int turn)
        {
            w = h = 0;
            turn = 1;
            int Word(int i) => b[i] * 256 + b[i + 1];
            uint Long(int i) => (uint)(Word(i) << 16 | Word(i + 2));
            if (b.Length >= 24 && Long(0) == 0x89504e47 && Long(4) == 0x0d0a1a0a && Long(12) == 0x49484452)
            {
                w = Long(16);
                h = Long(20);
                for (int i = 8; i <= b.Length - 12 && Long(i) <= b.Length - i - 12; i += (int)Long(i) + 12)
                    if (Long(i + 4) == 0x65584966) turn = Orientation(b, i + 8, (int)Long(i));
                return true;
            }
            if (Word(0) != 0xffd8) return false;
            for (int i = 2; i < b.Length - 3;)
            {
                if (b[i++] != 255) break;
                while (i < b.Length - 2 && b[i] == 255) i++;
                int marker = b[i++];
                if (i > b.Length - 2 || marker == 218) break;
                int length = Word(i);
                if (length < 2 || length > b.Length - i) break;
                if (marker == 225 && length >= 8 && Long(i + 2) == 0x45786966) turn = Orientation(b, i + 8, length - 8);
                if (marker >= 192 && marker <= 195)
                {
                    if (length < 8) return false;
                    h = (uint)Word(i + 3);
                    w = (uint)Word(i + 5);
                    return true;
                }
                i += length;
            }
            return false;
        }

        private static int Orientation(byte[] b, int p, int size)
        {
            if (size < 10) return 1;
            bool little = b[p] == 73;
            int Word(int i) => little ? b[i] + 256 * b[i + 1] : 256 * b[i] + b[i + 1];
            if (Word(p + 2) != 42) return 1;
            int offset = little ? Word(p + 4) | Word(p + 6) << 16 : Word(p + 6) | Word(p + 4) << 16;
            if (offset < 8 || offset > size - 2) return 1;
            int count = Word(p + offset);
            for (int i = p + offset + 2; count-- > 0 && i <= p + size - 12; i += 12)
                if (Word(i) == 274 && Word(i + 2) == 3 && Word(i + 8) <= 8) return Word(i + 8);
            return 1;
        }
    }
}

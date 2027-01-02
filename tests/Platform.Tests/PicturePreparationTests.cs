using System;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using mbi.platform;
using mbi.platform.drawing;
using Xunit;

namespace Platform.Tests
{
    public class PicturePreparationTests
    {
        [Fact]
        public void AMissingDecoderIsTheCallersMistake() =>
            Assert.Throws<ArgumentNullException>(() => PicturePreparation.Prepare(null, new byte[10], 804, 213, out _));

        [Theory]
        [InlineData(1, 1, 1, 1)]
        [InlineData(4000, 100, 804, 20)]
        [InlineData(100, 4000, 5, 213)]
        [InlineData(6000, 4000, 320, 213)]
        public void Fits(int width, int height, int w, int h)
        {
            using var bitmap = new Bitmap(width, height);
            using var stream = new MemoryStream();
            bitmap.Save(stream, width == 6000 ? ImageFormat.Jpeg : ImageFormat.Png);
            var bytes = PicturePreparation.Prepare(new mbiXaddin.PlatformBridge.PictureDecoder(), stream.ToArray(), 804, 213, out string reason);
            Assert.Null(reason);
            var image = new ImageData(bytes);
            Assert.Equal((w, h), (image.Width, image.Height));
            using var result = new Bitmap(new MemoryStream(bytes));
            Assert.Equal(width == 6000 ? 255 : 0, result.GetPixel(0, 0).A);
        }

        private static ImageData Converted(byte[] input)
        {
            byte[] bytes = PicturePreparation.Prepare(new mbiXaddin.PlatformBridge.PictureDecoder(), input, 804, 213, out string reason);
            Assert.Null(reason);
            return new ImageData(bytes);
        }

        [Fact]
        public void CameraOrientationAndEmbeddedProfile()
        {
            using var bitmap = new Bitmap(40, 10);
            using var stream = new MemoryStream();
            bitmap.Save(stream, ImageFormat.Jpeg);
            byte[] exif = { 255,225,0,34,69,120,105,102,0,0,73,73,42,0,8,0,0,0,1,0,18,1,3,0,1,0,0,0,6,0,0,0,0,0,0,0 };
            byte[] profile = File.ReadAllBytes(Path.Combine(Environment.SystemDirectory, "spool", "drivers", "color", "sRGB Color Space Profile.icm"));
            int length = profile.Length + 16;
            byte[] icc = { 255,226,(byte)(length >> 8),(byte)length,73,67,67,95,80,82,79,70,73,76,69,0,1,1 };
            var result = Converted(new byte[] { 255,216 }.Concat(exif).Concat(icc).Concat(profile).Concat(stream.ToArray().Skip(2)).ToArray());
            Assert.Equal((10,40), (result.Width, result.Height));
        }

        // Where the stored top-left and top-right corners of a turned photo stand once it is upright (Exif 2.32, 4.6.4, tag 274).
        [Theory]
        [InlineData(1, "TL", "TR")]
        [InlineData(2, "TR", "TL")]
        [InlineData(3, "BR", "BL")]
        [InlineData(4, "BL", "BR")]
        [InlineData(5, "TL", "BL")]
        [InlineData(6, "TR", "BR")]
        [InlineData(7, "BR", "TR")]
        [InlineData(8, "BL", "TL")]
        public void EveryCameraTurnStandsUpright(byte turn, string red, string blue)
        {
            using var bitmap = new Bitmap(64, 32);
            using (var g = Graphics.FromImage(bitmap))
            {
                g.Clear(Color.White);
                g.FillRectangle(Brushes.Red, 0, 0, 16, 16);
                g.FillRectangle(Brushes.Blue, 48, 0, 16, 16);
            }
            using var stream = new MemoryStream();
            bitmap.Save(stream, ImageFormat.Jpeg);
            byte[] exif = { 255,225,0,34,69,120,105,102,0,0,73,73,42,0,8,0,0,0,1,0,18,1,3,0,1,0,0,0,turn,0,0,0,0,0,0,0 };
            var image = Converted(new byte[] { 255,216 }.Concat(exif).Concat(stream.ToArray().Skip(2)).ToArray());
            Assert.Equal(turn < 5 ? (64, 32) : (32, 64), (image.Width, image.Height));
            using var result = new Bitmap(new MemoryStream(image.Bytes));
            Color At(string corner) => result.GetPixel(corner[1] == 'L' ? 6 : result.Width - 7, corner[0] == 'T' ? 6 : result.Height - 7);
            Assert.True(At(red).R > 200 && At(red).B < 60, At(red).ToString());
            Assert.True(At(blue).B > 200 && At(blue).R < 60, At(blue).ToString());
        }

        [Fact]
        public void AnotherColourProfileBecomesSrgb()
        {
            // The system's sRGB profile with its red and blue primaries exchanged: its stored red is a blue.
            byte[] profile = File.ReadAllBytes(Path.Combine(Environment.SystemDirectory, "spool", "drivers", "color", "sRGB Color Space Profile.icm"));
            for (int i = 132; i < 132 + 12 * profile[131]; i += 12)
            {
                string tag = System.Text.Encoding.ASCII.GetString(profile, i, 4);
                if (tag == "rXYZ") profile[i] = (byte)'b';
                else if (tag == "bXYZ") profile[i] = (byte)'r';
            }
            using var bitmap = new Bitmap(40, 10);
            using (var g = Graphics.FromImage(bitmap)) g.Clear(Color.Red);
            using var stream = new MemoryStream();
            bitmap.Save(stream, ImageFormat.Jpeg);
            int length = profile.Length + 16;
            byte[] icc = { 255,226,(byte)(length >> 8),(byte)length,73,67,67,95,80,82,79,70,73,76,69,0,1,1 };
            using var result = new Bitmap(new MemoryStream(Converted(new byte[] { 255,216 }.Concat(icc).Concat(profile).Concat(stream.ToArray().Skip(2)).ToArray()).Bytes));
            Color seen = result.GetPixel(20, 5);
            Assert.True(seen.B > 200 && seen.R < 60, seen.ToString());
        }

        [Fact]
        public void ShrinkingKeepsTheColourOfASeeThroughEdge()
        {
            // White under full transparency is what many editors save. It must not lighten the red beside it.
            using var bitmap = new Bitmap(1600, 400, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bitmap))
            {
                g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                g.Clear(Color.FromArgb(0, 255, 255, 255));
                g.FillEllipse(Brushes.Red, 401, 3, 393, 391);
            }
            using var stream = new MemoryStream();
            bitmap.Save(stream, ImageFormat.Png);
            using var result = new Bitmap(new MemoryStream(Converted(stream.ToArray()).Bytes));
            int edge = 0, worst = 0;
            for (int y = 0; y < result.Height; y++)
                for (int x = 0; x < result.Width; x++)
                {
                    Color c = result.GetPixel(x, y);
                    if (c.A < 32 || c.A > 223) continue;
                    edge++;
                    worst = Math.Max(worst, c.G);
                }
            Assert.True(edge > 50, edge + " edge pixels");
            Assert.True(worst < 24, "The edge holds " + worst + " of 255 green.");
        }

        [Fact]
        public void InterlacedPng()
        {
            // One sample has the same scanline in Adam7 and ordinary PNG.
            using var bitmap = new Bitmap(1, 1);
            using var stream = new MemoryStream();
            bitmap.Save(stream, ImageFormat.Png);
            var data = stream.ToArray();
            data[28] = 1;
            uint crc = uint.MaxValue;
            foreach (byte b in data.Skip(12).Take(17))
            {
                crc ^= b;
                for (int i = 0; i < 8; i++) crc = (crc & 1) == 0 ? crc >> 1 : (crc >> 1) ^ 0xedb88320;
            }
            for (int i = 0; i < 4; ++i) data[29 + i] = (byte)(~crc >> (24 - i * 8));
            Assert.Equal(1, Converted(data).Width);
        }

        [Fact]
        public void FourComponentJpeg()
        {
            // A single 8 by 8 CMYK block, constant samples, one code each for DC zero and end-of-block.
            var bytes = new System.Collections.Generic.List<byte> { 255,216,255,219,0,67,0 };
            bytes.AddRange(Enumerable.Repeat((byte)1, 64));
            bytes.AddRange(new byte[] { 255,192,0,20,8,0,8,0,8,4,67,17,0,77,17,0,89,17,0,75,17,0 });
            foreach (byte table in new byte[] { 0,16 })
            {
                bytes.AddRange(new byte[] { 255,196,0,20,table,1 });
                bytes.AddRange(new byte[16]);
            }
            bytes.AddRange(new byte[] { 255,218,0,14,4,67,0,77,0,89,0,75,0,0,63,0,0,255,217 });
            Assert.Equal(8, Converted(bytes.ToArray()).Width);
        }

        /// <summary>What a broken download leaves. WPF draws it, black or grey from the damage on.</summary>
        [Fact]
        public void ACutOrChangedPictureIsRefused()
        {
            using var bitmap = new Bitmap(300, 200);
            using (var g = Graphics.FromImage(bitmap))
                for (int i = 0; i < 300; i += 7) g.FillEllipse(i % 2 == 0 ? Brushes.Red : Brushes.Blue, i, i / 2, 40, 30);
            byte[] Saved(ImageFormat format)
            {
                using var stream = new MemoryStream();
                bitmap.Save(stream, format);
                return stream.ToArray();
            }
            byte[] png = Saved(ImageFormat.Png), jpeg = Saved(ImageFormat.Jpeg), changed = (byte[])png.Clone();
            changed[png.Length / 2] ^= 1;
            // A thumbnail in front, with an end marker of its own.
            byte[] thumbnail = new byte[] { 255, 216, 255, 225, 0, 8, 1, 2, 255, 217, 3, 4 }.Concat(jpeg.Skip(2)).ToArray();
            void Refused(byte[] bytes)
            {
                Assert.Null(PicturePreparation.Prepare(new mbiXaddin.PlatformBridge.PictureDecoder(), bytes, 804, 213, out string reason));
                Assert.Equal("The picture could not be read. Save a new PNG copy and try again.", reason);
            }
            foreach (byte[] bad in new[] { png.Take(png.Length / 2).ToArray(), png.Take(png.Length - 12).ToArray(), changed,
                jpeg.Take(jpeg.Length / 2).ToArray(), jpeg.Take(jpeg.Length - 2).ToArray(), thumbnail.Take(thumbnail.Length / 2).ToArray() }) Refused(bad);
            // Cameras and editors add their own bytes after the end.
            foreach (byte[] good in new[] { png, jpeg, thumbnail, jpeg.Concat(new byte[] { 1, 2, 3 }).ToArray() }) Assert.Equal(300, Converted(good).Width);
        }

        [Fact]
        public void RefusesBeforeDecoding()
        {
            string Why(byte[] bytes)
            {
                Assert.Null(PicturePreparation.Prepare(new mbiXaddin.PlatformBridge.PictureDecoder(), bytes, 804, 213, out string reason));
                return reason;
            }
            Assert.Contains("50 MB", Why(new byte[50 * 1024 * 1024 + 1]));
            Assert.Contains("100 megapixels", Why(new byte[] { 137,80,78,71,13,10,26,10,0,0,0,13,73,72,68,82,0,1,0,0,0,1,0,0 }));
            // A second start-of-frame marker must not conceal the original pixel count.
            Assert.Contains("100 megapixels", Why(new byte[] { 255,216,255,192,0,8,8,255,255,255,255,1,255,192,0,8,8,0,1,0,1,1 }));
            foreach (string text in new[] { "<svg/>", "%PDF", "EMF" }) Assert.Contains("PNG", Why(System.Text.Encoding.ASCII.GetBytes(text)));
        }
    }
}

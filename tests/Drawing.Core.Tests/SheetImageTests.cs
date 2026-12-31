using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.drawing.svg;
using UglyToad.PdfPig;
using Xunit;
using static Platform.Tests.Drawing.KindSamples;

namespace Platform.Tests.Drawing
{
    /// <summary>Generated pixels through the title column, scene and both paper writers.</summary>
    public class SheetImageTests
    {
        private static readonly TrueTypeFont Font = new TrueTypeFont(File.ReadAllBytes(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));

        [Fact]
        public void Both_image_corners_obey_the_scene_limit_even_in_unused_space()
        {
            var data = new ImageData(Png(2, 2));
            double m = Scene.MostCoordinate;
            Assert.Throws<ArgumentOutOfRangeException>(() => new SceneImage(new Bounds(0, 0, m + 1, 1), data));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SceneImage(new Bounds(0, -m - 1, 1, 0), data));
        }

        private static byte[] WithExif(bool little, int orientation, int offset = 8, int tag = 274)
        {
            byte[] Short(int n) => little ? new[] { (byte)n, (byte)(n >> 8) } : new[] { (byte)(n >> 8), (byte)n };
            byte[] Long(int n) => little ? Short(n).Concat(Short(n >> 16)).ToArray() : Short(n >> 16).Concat(Short(n)).ToArray();
            var app = new List<byte> { 255, 225, 0, 34, 69, 120, 105, 102, 0, 0 };
            app.AddRange(Short(little ? 0x4949 : 0x4d4d));
            app.AddRange(Short(42));
            app.AddRange(Long(offset));
            app.AddRange(Short(1));
            app.AddRange(Short(tag));
            app.AddRange(Short(3));
            app.AddRange(Long(1));
            app.AddRange(Short(orientation));
            app.AddRange(new byte[6]);
            var file = GreyJpeg();
            file.InsertRange(2, app);
            return file.ToArray();
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Exif_requires_upright_pixels_in_either_byte_order(bool little)
        {
            Assert.True(new ImageData(WithExif(little, 1)).IsJpeg);
            Assert.True(new ImageData(WithExif(little, 6, tag: 256)).IsJpeg);
            for (int value = 2; value <= 8; value++)
            {
                var error = Assert.Throws<InvalidDataException>(() => new ImageData(WithExif(little, value)));
                Assert.Contains("upright", error.Message);
            }
        }

        [Fact]
        public void Exif_directory_cannot_read_past_APP1()
        {
            Assert.Throws<InvalidDataException>(() => new ImageData(WithExif(true, 1, int.MaxValue)));
            var file = WithExif(false, 1);
            file[20] = 255; // Entry count extends beyond APP1.
            Assert.Throws<InvalidDataException>(() => new ImageData(file));
        }

        private static List<byte> GreyJpeg()
        {
            // A single grey 8x8 block, with a one-code DC table (zero) and AC table (end of block).
            var file = new List<byte> { 255, 216, 255, 219, 0, 67, 0 };
            file.AddRange(Enumerable.Repeat((byte)1, 64));
            file.AddRange(new byte[] { 255, 194, 0, 11, 8, 0, 8, 0, 8, 1, 1, 17, 0 });
            foreach (byte table in new byte[] { 0, 16 })
            {
                file.AddRange(new byte[] { 255, 196, 0, 20, table, 1 });
                file.AddRange(new byte[16]);
            }
            file.AddRange(new byte[] { 255, 218, 0, 8, 1, 1, 0, 0, 0, 0, 127 });
            file.AddRange(new byte[] { 255, 218, 0, 8, 1, 1, 0, 1, 63, 0, 127, 255, 217 });
            return file;
        }

        [Fact]
        public void Jpeg_requires_the_end_marker_but_allows_bytes_after_it()
        {
            var file = GreyJpeg();
            Assert.Throws<InvalidDataException>(() => new ImageData(file.Take(file.Count - 2).ToArray()));
            Assert.Throws<InvalidDataException>(() => new ImageData(file.Take(file.Count - 1).ToArray()));
            file.AddRange(new byte[] { 0, 42, 255, 0 });
            Assert.Equal(file, new ImageData(file.ToArray()).Bytes);
        }

        [Fact]
        public void Progressive_grey_jpeg_checks_each_scan_and_keeps_the_original_bytes()
        {
            var file = GreyJpeg();
            var bytes = file.ToArray();
            var data = new ImageData(bytes);
            bytes[0] = 0;
            Assert.Equal(file, data.Bytes);
            Assert.Contains("data:image/jpeg;base64,", SheetSvg.Write(One(data.Bytes), Font, "grey"));
            using var read = PdfDocument.Open(SheetPdf.Write(One(data.Bytes), Font));
            Assert.Equal(file, Assert.Single(read.GetPage(1).GetImages()).RawMemory.ToArray());
            file[file.Count - 3] = 128;
            Assert.Throws<InvalidDataException>(() => new ImageData(file.ToArray()));
        }

#if NET48
        [Fact]
        public void Jpeg_is_copied_and_damaged_scans_are_refused()
        {
            using var pixels = new System.Drawing.Bitmap(40, 20);
            pixels.SetPixel(1, 1, System.Drawing.Color.Red);
            using var stream = new MemoryStream();
            pixels.Save(stream, System.Drawing.Imaging.ImageFormat.Jpeg);
            var jpg = stream.ToArray();
            var pdf = SheetPdf.Write(One(jpg), Font);
            Assert.Contains("/DCTDecode", Encoding.ASCII.GetString(pdf));
            using var read = PdfDocument.Open(pdf);
            Assert.Equal(jpg, Assert.Single(read.GetPage(1).GetImages()).RawMemory.ToArray());
            for (int n = 0; n < jpg.Length; n++)
                Assert.Throws<InvalidDataException>(() => new ImageData(jpg.Take(n).ToArray()));
            Assert.Throws<InvalidDataException>(() => new ImageData(jpg.Take(jpg.Length - 10).Concat(new byte[] { 255, 217 }).ToArray()));
            int frame = Enumerable.Range(1, jpg.Length - 1).First(i => jpg[i - 1] == 255 && jpg[i] == 192);
            jpg[frame + 8] = 4;
            Assert.Contains("CMYK", Assert.Throws<InvalidDataException>(() => new ImageData(jpg)).Message);
        }
#endif

        private static Sheet SheetOf(params Primitive[] parts)
        {
            var scene = new Scene(default, new[] { new Layer("logos", SheetRoles.Text, parts, 0) }, 1, "sample");
            return new Sheet(SheetSize.A1, new[] { Viewport.PaperSpace("page", scene, SheetSize.A1) }, SamplePrint.Palette);
        }

        private static Sheet One(byte[] data) => SheetOf(new SceneImage(new Bounds(10, 20, 44, 29), new ImageData(data)));

        [Fact]
        public void Damaged_files_and_excessive_dimensions_are_refused()
        {
            byte[] png = Png(4, 2);
            for (int n = 0; n < png.Length; n++)
                Assert.Throws<InvalidDataException>(() => new ImageData(png.Take(n).ToArray()));
            png[29] ^= 1; // Only IHDR's CRC is wrong.
            Assert.Throws<InvalidDataException>(() => new ImageData(png));
            png = Png(4, 2);
            png[44] ^= 1;
            Assert.Throws<InvalidDataException>(() => new ImageData(png));
            Assert.Throws<InvalidDataException>(() => new ImageData(Png(2, 1, filter: 5)));
            Assert.Throws<InvalidDataException>(() => new ImageData(Png(2, 1, block: 7)));
            Assert.Contains("interlac", Assert.Throws<InvalidDataException>(() => new ImageData(Png(1, 1, interlace: 1))).Message);
            Assert.Contains("limit", Assert.Throws<InvalidDataException>(() => new ImageData(new byte[ImageData.MaxBytes + 1])).Message);
            Assert.Contains("limit", Assert.Throws<InvalidDataException>(() => new ImageData(Png(65536, 1, 0))).Message);
            Assert.Throws<InvalidDataException>(() => new ImageData(new byte[] { 255, 216, 255, 217 }));
        }

        [Fact]
        public void Image_distance_and_culling_follow_uniform_fit_under_exaggeration()
        {
            var image = new SceneImage(new Bounds(-5, -1, 5, 1), new ImageData(Png(2, 1)));
            var view = new ViewTransform(10, 2, default, new System.Drawing.Size(100, 100), 96);
            Assert.Equal(10, HitTesting.Distance(image, view, new Point2(5, 0), (_, __) => default), 6);
            Assert.True(Culling.Grown(image, view).Contains(new Point2(3.9, 0)));
        }

        [Fact]
        public void Final_deflate_block_is_required_even_with_correct_pixel_checksum()
        {
            Assert.Throws<InvalidDataException>(() => new ImageData(Png(4, 2, block: 0)));
        }

        [Fact]
        public void Palette_index_must_fit_after_unfiltering()
        {
            // Sub reconstructs 0, 1, 1, 2 from 0, 1, 0, 1. Only indices 0 and 1 exist.
            var png = Png(4, 1, type: 3, filter: 1);
            Assert.Throws<InvalidDataException>(() => new ImageData(png));
        }

        [Theory]
        [InlineData(0, new byte[] { 11, 23, 129, 74, 91, 42 }, new byte[] { 81, 240, 37, 16, 128, 255 })] // None
        [InlineData(1, new byte[] { 11, 34, 163, 74, 165, 207 }, new byte[] { 81, 65, 102, 16, 144, 143 })] // Sub
        [InlineData(2, new byte[] { 11, 23, 129, 85, 114, 171 }, new byte[] { 81, 240, 37, 97, 112, 36 })] // Up
        [InlineData(3, new byte[] { 11, 28, 143, 79, 144, 185 }, new byte[] { 81, 24, 49, 56, 168, 107 })] // Average
        [InlineData(4, new byte[] { 11, 34, 163, 85, 176, 218 }, new byte[] { 81, 65, 102, 97, 209, 208 })] // Paeth
        public void Png_filter_reconstructs_first_and_second_rows(int filter, byte[] grey, byte[] alpha)
        {
            // Identical residuals for each filter, three grey/alpha pairs per row.
            var png = Png(3, 2, type: 4, filter: filter, filteredRows: new[]
            {
                new byte[] { 11, 81, 23, 240, 129, 37 },
                new byte[] { 74, 16, 91, 128, 42, 255 },
            });
            using var read = PdfDocument.Open(SheetPdf.Write(One(png), Font));
            var image = Assert.Single(read.GetPage(1).GetImages());
            Assert.True(image.TryGetBytesAsMemory(out var samples));
            Assert.True(image.MaskImage.TryGetBytesAsMemory(out var mask));
            Assert.Equal(grey, samples.ToArray());
            Assert.Equal(alpha, mask.ToArray());
        }

        [Fact]
        public void Colour_key_and_filter_are_decoded_before_separating_alpha()
        {
            using var keyed = PdfDocument.Open(SheetPdf.Write(One(Png(8, 1, 2, key: true)), Font));
            var mask = Assert.Single(keyed.GetPage(1).GetImages()).MaskImage;
            Assert.True(mask.TryGetBytesAsMemory(out var alpha));
            Assert.Equal(new byte[] { 0, 0, 0, 0, 0, 255, 255, 255 }, alpha.ToArray());
            using var sub = PdfDocument.Open(SheetPdf.Write(One(Png(2, 1, filter: 1)), Font));
            var picture = Assert.Single(sub.GetPage(1).GetImages());
            Assert.True(picture.MaskImage.TryGetBytesAsMemory(out var opacity));
            Assert.Equal(new byte[] { 255, 254 }, opacity.ToArray());
            Assert.True(picture.TryGetBytesAsMemory(out var rgb));
            Assert.Equal(new byte[] { 247, 133, 36, 238, 10, 72 }, rgb.ToArray());
        }

        [Fact]
        public void A1_column_centres_whole_images_and_preserves_proportions()
        {
            var wide = new ImageData(Png(120, 20));
            var tall = new ImageData(Png(16, 48));
            var blocks = SheetBlocks.Stack(new Bounds(651, 10, 831, 200),
                new[] { "JOINT", "DESIGNER", "OWNER" }.Select(s => new SheetBlock(s, s, SheetBlockContent.PartyHeightMm())).ToArray(), 1);
            var parts = SheetBlocks.Frames("frame", blocks).Primitives.ToList();
            parts.AddRange(SheetBlockContent.Party(blocks[0].Box, "A + B", "", "", new[] { wide, tall }));
            parts.AddRange(SheetBlockContent.Party(blocks[1].Box, "B", "", "", new[] { tall }));
            parts.AddRange(SheetBlockContent.Party(blocks[2].Box, "A", "", "", new[] { wide }));
            var sheet = SheetOf(parts.ToArray());
            var images = SheetScene.Of(sheet).Layers.SelectMany(l => l.Primitives).OfType<SceneImage>().ToArray();
            Assert.Equal(4, images.Length);
            Assert.Equal(39, images[1].Bounds.Centre.X - images[0].Bounds.Centre.X, 6);
            Assert.Equal(34, images[0].Bounds.Width, 6);
            Assert.Equal(34.0 / 6, images[0].Bounds.Height, 6);
            Assert.Equal(3, images[1].Bounds.Width, 6);
            Assert.Equal(9, images[1].Bounds.Height, 6);
            Assert.Equal(741, images[2].Bounds.Centre.X, 6);
            var svg = SheetSvg.Write(sheet, Font, "sample");
            Assert.Contains("data:image/png;base64," + Convert.ToBase64String(wide.Bytes), svg);
            var pdf = SheetPdf.Write(sheet, Font);
            using var read = PdfDocument.Open(pdf);
            Assert.Equal(4, read.GetPage(1).GetImages().Count());
            string folder = Environment.GetEnvironmentVariable("MBI_WRITE_PICTURES");
            if (!string.IsNullOrEmpty(folder))
            {
                File.WriteAllText(Path.Combine(folder, "logos.svg"), svg);
                File.WriteAllBytes(Path.Combine(folder, "logos.pdf"), pdf);
            }
        }

        [Theory]
        [InlineData(0, 8)]
        [InlineData(0, 16)]
        [InlineData(2, 8)]
        [InlineData(2, 16)]
        [InlineData(3, 8)]
        [InlineData(4, 8)]
        [InlineData(4, 16)]
        [InlineData(6, 8)]
        [InlineData(6, 16)]
        public void Png_colour_depth_and_transparency(int type, int depth)
        {
            var pdf = SheetPdf.Write(One(Png(10, 3, type, depth)), Font);
            string text = Encoding.ASCII.GetString(pdf);
            Assert.Contains("/Predictor 15", text);
            Assert.Equal(type >= 3, text.Contains("/SMask "));
            Assert.Contains(type == 0 || type == 4 ? "/DeviceGray" : "/DeviceRGB", text);
            using var read = PdfDocument.Open(pdf);
            var image = Assert.Single(read.GetPage(1).GetImages());
            Assert.Equal(depth, image.BitsPerComponent);
            Assert.Equal(10, image.WidthInSamples);
        }

        [Fact]
        public void Thirty_sheets_share_one_copy_by_content()
        {
            var pdf = PdfPages.Write(Enumerable.Range(0, 30).Select(_ => SheetPdf.PageOf(One(Png(4, 2, 2)), Font)), Font);
            Assert.Single(System.Text.RegularExpressions.Regex.Matches(Encoding.ASCII.GetString(pdf), "/Subtype /Image").Cast<object>());
            using var read = PdfDocument.Open(pdf);
            Assert.Single(read.GetPage(30).GetImages());
        }
    }
}

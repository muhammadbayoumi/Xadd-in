using System;
using System.IO;
using System.Security.Cryptography;

namespace mbi.platform.drawing
{
    /// <summary>A complete PNG or JPEG, checked once and shared between placements.</summary>
    public sealed partial class ImageData
    {
        // Local budget for the 32-bit host: 32 MiB of samples at PNG's largest pixel (RGBA16).
        // Allow a quarter of that for the original file. Bound each scanline to 64 KiB.
        /// <summary>Maximum encoded length, 8 MiB.</summary>
        public const int MaxBytes = 8 * 1024 * 1024;
        internal const int MaxPixels = 4 * 1024 * 1024;

        /// <summary>Checks the encoded file and retains a private copy.</summary>
        /// <exception cref="InvalidDataException">The image is damaged, unsupported or over budget.</exception>
        public ImageData(byte[] bytes)
        {
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));
            Check(bytes.Length <= MaxBytes, "Image exceeds the 8 MiB file limit.");
            Encoded = (byte[])bytes.Clone();
            if (bytes.Length >= 2 && Encoded[0] == 255 && Encoded[1] == 216)
            {
                IsJpeg = true;
                new JpegReader(this).Read();
            }
            else ReadPng();
            using (var sha = SHA256.Create())
                Key = BitConverter.ToString(sha.ComputeHash(Encoded)).Replace("-", "");
        }

        /// <summary>Original file bytes, copied for the caller.</summary>
        public byte[] Bytes => (byte[])Encoded.Clone();

        /// <summary>Pixel width.</summary>
        public int Width { get; private set; }

        /// <summary>Pixel height.</summary>
        public int Height { get; private set; }

        /// <summary>True for JPEG, false for PNG.</summary>
        public bool IsJpeg { get; }

        internal byte[] Encoded { get; }
        internal string Key { get; }
        internal int Bits { get; private set; }
        internal int Colours { get; private set; }
        internal byte[] Palette { get; private set; }
        internal byte[] Samples { get; private set; }
        internal byte[] Alpha { get; private set; }
        internal int AlphaBits { get; private set; }

        private void Dimensions(uint width, uint height)
        {
            Check(width > 0 && height > 0, "An image needs a positive width and height.");
            Check(width <= 8192 && height <= 8192 && width * height <= MaxPixels,
                "Image exceeds the limit of 8192 pixels per side or 4194304 pixels total.");
            Width = (int)width;
            Height = (int)height;
        }

        private static void Check(bool valid, string reason)
        {
            if (!valid) throw new InvalidDataException(reason);
        }
    }

    /// <summary>An upright image centred inside a scene box. Bounds describe the fitted ink.</summary>
    public sealed class SceneImage : Primitive
    {
        /// <summary>Places the whole image at the largest uniform scale that fits.</summary>
        public SceneImage(Bounds box, ImageData data) : this(CheckedBox(box), data, Fit(box, data)) { }

        private static Bounds CheckedBox(Bounds box)
        {
            if (!box.IsEmpty)
            {
                Require.Point(new Point2(box.MinX, box.MinY), nameof(box));
                Require.Point(new Point2(box.MaxX, box.MaxY), nameof(box));
            }
            return box;
        }

        private SceneImage(Bounds box, ImageData data, Bounds visible) : base(default(EntityRef), visible)
        {
            Box = box;
            Data = data;
        }

        /// <summary>Available space in scene units.</summary>
        public Bounds Box { get; }

        /// <summary>The shared picture.</summary>
        public ImageData Data { get; }

        // Preserve the original fit for drawing. Only the visible rectangle is ink.
        internal Bounds FullBounds => Fit(Box, Data);

        internal SceneImage OnPaper(PaperTransform paper)
        {
            Bounds box = Mapped(paper.ToPaper);
            Bounds fit = Fit(box, Data), clip = paper.Paper;
            double left = Math.Max(fit.MinX, clip.MinX), right = Math.Min(fit.MaxX, clip.MaxX);
            double bottom = Math.Max(fit.MinY, clip.MinY), top = Math.Min(fit.MaxY, clip.MaxY);
            if (left >= right || bottom >= top) return null;
            return new SceneImage(box, Data, new Bounds(left, bottom, right, top));
        }

        internal double PixelScale(ViewTransform view)
            => Math.Min(Box.Width * view.Scale / Data.Width, Box.Height * view.ScaleUp / Data.Height);

        internal override double DeviceReach(ViewTransform view)
        {
            double scale = PixelScale(view);
            return Math.Max(0, Math.Max(scale * Data.Width - Bounds.Width * view.Scale,
                scale * Data.Height - Bounds.Height * view.ScaleUp) / 2);
        }

        internal Bounds Mapped(Func<Point2, Point2> map)
        {
            Point2 a = map(new Point2(Box.MinX, Box.MinY)), b = map(new Point2(Box.MaxX, Box.MaxY));
            return new Bounds(a.X, a.Y, b.X, b.Y);
        }

        internal static Bounds Fit(Bounds box, ImageData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (box.IsEmpty || box.Width <= 0 || box.Height <= 0)
                throw new ArgumentException("The image box needs a positive width and height.", nameof(box));
            double scale = Math.Min(box.Width / data.Width, box.Height / data.Height);
            return Bounds.Of(box.Centre).Inflate(scale * data.Width / 2, scale * data.Height / 2);
        }
    }
}

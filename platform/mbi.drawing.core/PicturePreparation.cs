namespace mbi.platform.drawing
{
    /// <summary>Why a host could not prepare a picture.</summary>
    public enum PictureProblem
    {
        /// <summary>The picture was prepared.</summary>
        None,
        /// <summary>The input is neither PNG nor JPEG.</summary>
        Format,
        /// <summary>The dimensions exceed the pixel budget.</summary>
        Pixels,
        /// <summary>The picture could not be decoded.</summary>
        Damaged,
    }

    /// <summary>The host's colour-managed raster decoder.</summary>
    public interface IPictureDecoder
    {
        /// <summary>Checks dimensions before decoding and fits an upright sRGB PNG without enlargement.</summary>
        byte[] Decode(byte[] bytes, int maxWidth, int maxHeight, int maxPixels, out PictureProblem problem);
    }

    /// <summary>Checks a picture and asks the host for its print copy.</summary>
    public static class PicturePreparation
    {
        /// <summary>Returns a PNG for the requested slot, or null with a reason.</summary>
        public static byte[] Prepare(IPictureDecoder decoder, byte[] bytes, int maxWidth, int maxHeight, out string reason)
        {
            if (decoder == null) throw new System.ArgumentNullException(nameof(decoder));
            reason = "Choose a PNG or JPEG. For a vector picture, save it as PNG first.";
            if (bytes == null || bytes.Length < 8) return null;
            if (bytes.Length > 50 * 1024 * 1024) { reason = "The picture exceeds 50 MB. Save a smaller copy."; return null; }
            byte[] png = decoder.Decode(bytes, maxWidth, maxHeight, 100000000, out PictureProblem problem);
            if (problem == PictureProblem.Format) return null;
            if (problem == PictureProblem.Pixels) { reason = "The picture exceeds 100 megapixels. Save a smaller copy."; return null; }
            if (png != null && !IsWhole(bytes)) png = null;
            reason = png == null ? "The picture could not be read. Save a new PNG copy and try again." : null;
            return png;
        }

        // A decoder draws what a broken download holds and leaves the rest black or grey. Only the file's own marks tell.
        private static bool IsWhole(byte[] b) => b[0] == 0x89 ? IsWholePng(b) : IsWholeJpeg(b);

        // PNG 1.2, section 3: every chunk carries its checksum, and IEND is the last.
        private static bool IsWholePng(byte[] b)
        {
            for (int i = 8; b.Length - i >= 12;)
            {
                uint size = ImageData.Word(b, i);
                if (size > b.Length - i - 12) return false;
                int end = i + 8 + (int)size;
                if (ImageData.Crc(b, i + 4, end) != ImageData.Word(b, end)) return false;
                if (ImageData.Word(b, i + 4) == 0x49454e44) return true;
                i = end + 4;
            }
            return false;
        }

        // ITU-T T.81, annex B: the end marker stands after a scan. Segments are stepped over, since a thumbnail has an end of its own.
        private static bool IsWholeJpeg(byte[] b)
        {
            bool scanned = false;
            for (int i = 2; ;)
            {
                while (i < b.Length && b[i] != 255) i++;
                while (i < b.Length && b[i] == 255) i++;
                if (i >= b.Length) return false;
                int marker = b[i++];
                // A data byte of 255, a marker with no segment, or a restart.
                if (marker <= 1 || (marker >= 208 && marker <= 215)) continue;
                if (marker == 217) return scanned;
                if (i > b.Length - 2) return false;
                i += b[i] * 256 + b[i + 1];
                scanned |= marker == 218;
            }
        }
    }
}

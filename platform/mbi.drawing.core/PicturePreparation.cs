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
            reason = "Picture preparation is unavailable in this host. Open the project in the add-in to add a picture.";
            if (decoder == null) return null;
            reason = "Choose a PNG or JPEG. For a vector picture, save it as PNG first.";
            if (bytes == null || bytes.Length < 8) return null;
            if (bytes.Length > 50 * 1024 * 1024) { reason = "The picture exceeds 50 MB. Save a smaller copy."; return null; }
            byte[] png = decoder.Decode(bytes, maxWidth, maxHeight, 100000000, out PictureProblem problem);
            if (problem == PictureProblem.Format) return null;
            if (problem == PictureProblem.Pixels) { reason = "The picture exceeds 100 megapixels. Save a smaller copy."; return null; }
            reason = png == null ? "The picture could not be read. Save a new PNG copy and try again." : null;
            return png;
        }
    }
}

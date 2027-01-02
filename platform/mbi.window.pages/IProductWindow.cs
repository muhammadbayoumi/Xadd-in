using System;

namespace mbi.window.pages
{
    /// <summary>The host's window on a product's projects, which the product's button opens (#3210). A module asks its host for it.</summary>
    public interface IProductWindow
    {
        /// <summary>
        /// Opens the window on the product's projects, or brings the open one to the front, with the project of the file in front in the host. It reads no file for
        /// the caller and writes to none. Throws where no window could open and the user was not told why. UI thread.
        /// </summary>
        /// <param name="product">The product whose projects it shows.</param>
        /// <param name="from">The host's window that the press came from.</param>
        void Open(IPagedProduct product, IntPtr from);
    }
}

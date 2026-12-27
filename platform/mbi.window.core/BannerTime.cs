namespace mbi.window.core
{
    /// <summary>
    /// How long a banner at the top of a page stays: the Banners row of its Settings sheet (F), F3.6 on the stage-4
    /// reference sheet (W-S6 part 5b, #961). <see cref="WindowSettings"/> keeps the choice. No timer closes a banner
    /// yet, which is a later task's, and the web window does not read it.
    /// </summary>
    public enum BannerTime
    {
        /// <summary>
        /// A banner stays until its × closes it, as it does today (<c>PageArea.CloseBanner</c>). The value at install.
        /// </summary>
        StayUntilClosed,

        /// <summary>
        /// A banner closes by itself after <see cref="WindowSettings.BannerCloseSeconds"/> seconds.
        /// </summary>
        CloseByItself
    }
}

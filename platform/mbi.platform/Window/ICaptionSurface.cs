namespace mbi.platform.window
{
    /// <summary>
    /// What the drawn frame changes on A3 from the non-client messages (#619): maximise's hover and press, since the hit
    /// test answers <c>HTMAXBUTTON</c> over it for Snap layouts, and the window's active state from <c>WM_NCACTIVATE</c>.
    /// </summary>
    internal interface ICaptionSurface
    {
        /// <summary>The button drawn under the pointer.</summary>
        CaptionPart Hover { get; set; }

        /// <summary>The button held down.</summary>
        CaptionPart Pressed { get; set; }

        /// <summary>Whether the window is active.</summary>
        bool WindowActive { get; set; }

        /// <summary>Does what the button does, as a press and release on it.</summary>
        void Press(CaptionPart part);
    }

    /// <summary>The buttons of A3, in their order from the left.</summary>
    internal enum CaptionPart
    {
        None = 0,
        Minimize = 1,
        Maximize = 2,
        Close = 3,
    }
}

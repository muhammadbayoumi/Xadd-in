using System;

namespace mbi.platform.window
{
    /// <summary>
    /// The Windows call that asks a control's native parts, such as a grid's scrollbars and corner, for the dark or the
    /// default look, behind a seam: platform code runs no native code (guard G13, design 2.9), so the host implements it
    /// (<c>mbiXaddin/PlatformBridge/NativeControlThemeApi.cs</c>), as it does <see cref="IWindowFrameApi"/>.
    /// </summary>
    public interface IControlThemeApi
    {
        /// <summary>
        /// Gives a window Explorer's dark theme, or Windows' default again (<c>SetWindowTheme(hwnd, "DarkMode_Explorer",
        /// null)</c>, or a null class name). The class name is the one Explorer's dark mode uses, which Windows does not
        /// document (class N).
        /// </summary>
        void SetDarkParts(IntPtr hwnd, bool dark);

        /// <summary>
        /// Gives a field, such as the choice cell's combo box, the dark face Windows draws for its own dark dialogs, or
        /// Windows' default again (<c>SetWindowTheme(hwnd, "DarkMode_CFD", null)</c>, or a null class name). Explorer's
        /// class leaves a combo box's face light (#974); this one is the class Windows' dark common file dialog gives its
        /// fields, which Windows does not document either (class N).
        /// </summary>
        void SetDarkField(IntPtr hwnd, bool dark);
    }
}

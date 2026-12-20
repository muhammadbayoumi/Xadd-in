namespace mbi.window.core
{
    /// <summary>
    /// Whether the window follows Office's theme or is light or dark of its own: the Theme row of its Settings sheet
    /// (F), F3.1 on the stage-4 reference sheet (W-S6 part 5b, #961). <see cref="WindowSettings"/> keeps the choice.
    /// Nothing draws by it yet, as the theme the settings give is a later task's.
    /// </summary>
    public enum WindowThemeChoice
    {
        /// <summary>
        /// Office's theme decides, as the window opens today (<c>WindowTheme.ForStart</c> in the platform, Oxygen
        /// decision 0027): where Office is set to its system setting, Windows' app mode does. The value at install.
        /// </summary>
        System,

        /// <summary>The window is light, whatever Office's theme is.</summary>
        Light,

        /// <summary>The window is dark, whatever Office's theme is.</summary>
        Dark
    }
}

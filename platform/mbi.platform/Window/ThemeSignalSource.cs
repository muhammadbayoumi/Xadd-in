using System;
using System.Collections.Generic;
using System.IO;
using System.Security;
using mbi.window.core;

namespace mbi.platform.window
{
    /// <summary>
    /// The signals the window's colours start from (design-shell.md, "One signal source"): Office's theme, Windows' app
    /// mode and the contrast flag. The decisions are here and tested, one test per stored value; the host gives only the
    /// read of a value under the user's registry hive and the log (ModuleBridge).
    /// A value that cannot be read counts as none and is logged once per source; any other exception is a bug and is not caught.
    /// </summary>
    public sealed class ThemeSignalSource
    {
        /// <summary>An administrator's Office policy key, read before the user's own (Group Policy wins).</summary>
        public const string OfficePolicyKey = @"Software\Policies\Microsoft\Office\16.0\Common";

        /// <summary>The user's own Office key, where Office keeps <c>UI Theme</c>.</summary>
        public const string OfficeUserKey = @"Software\Microsoft\Office\16.0\Common";

        /// <summary>Windows' personalisation key, which holds <c>AppsUseLightTheme</c>.</summary>
        public const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

        private const string UiTheme = "UI Theme";
        private const string AppsLight = "AppsUseLightTheme";

        private readonly Func<string, string, object> _read;
        private readonly Func<bool> _highContrast;
        private readonly Action<string, Exception> _log;
        private readonly HashSet<string> _warned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Makes the source over the host's reads.</summary>
        /// <param name="readUserValue">
        /// A value under the user's hive (key path, value name), read only; null when the key or the value is missing.
        /// </param>
        /// <param name="highContrast">Whether a Windows contrast theme is on.</param>
        /// <param name="log">Takes a message, which names this type and the exception's type, and the exception.</param>
        /// <exception cref="ArgumentNullException">Any argument is null.</exception>
        public ThemeSignalSource(Func<string, string, object> readUserValue, Func<bool> highContrast, Action<string, Exception> log)
        {
            _read = readUserValue ?? throw new ArgumentNullException(nameof(readUserValue));
            _highContrast = highContrast ?? throw new ArgumentNullException(nameof(highContrast));
            _log = log ?? throw new ArgumentNullException(nameof(log));
        }

        /// <summary>Whether a Windows contrast theme is on.</summary>
        public bool HighContrast() => _highContrast();

        /// <summary>
        /// Office's <c>UI Theme</c>: the policy key's first, then the user's. Only a DWORD (an int) counts; null when
        /// neither key holds one.
        /// </summary>
        public int? OfficeUiTheme()
        {
            foreach (string key in new[] { OfficePolicyKey, OfficeUserKey })
            {
                if (Read(key, UiTheme) is int value) return value;
            }
            return null;
        }

        /// <summary>
        /// Whether Windows gives apps its light mode: <c>AppsUseLightTheme</c> 0 is dark; missing, not a DWORD or
        /// unreadable is light, Windows' default.
        /// </summary>
        public bool AppsUseLightTheme()
        {
            return !(Read(PersonalizeKey, AppsLight) is int value) || value != 0;
        }

        /// <summary>The window's colours when it opens, from the three signals (<see cref="WindowTheme.ForStart"/>).</summary>
        public WindowTheme StartTheme() => WindowTheme.ForStart(HighContrast(), OfficeUiTheme(), AppsUseLightTheme());

        /// <summary>
        /// The window's colours by the user's choices, from the three signals as they are now (<see cref="WindowTheme.ForSettings"/>):
        /// a contrast theme first, then the user's light or dark, then Office's, then Windows'.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="settings"/> is null.</exception>
        public WindowTheme ThemeFor(WindowSettings settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            return WindowTheme.ForSettings(settings.Look, settings.Theme, HighContrast(), OfficeUiTheme(), AppsUseLightTheme());
        }

        private object Read(string key, string name)
        {
            try
            {
                return _read(key, name);
            }
            catch (Exception ex) when (ex is SecurityException || ex is UnauthorizedAccessException || ex is IOException)
            {
                // Keep reading on each change. Only the warning belongs to the window's lifetime.
                if (!_warned.Add(key + "\\" + name)) return null;
                _log($"{nameof(ThemeSignalSource)}: {name} under HKCU\\{key} could not be read ({ex.GetType().Name}); "
                    + "it counts as none.", ex);
                return null;
            }
        }
    }
}

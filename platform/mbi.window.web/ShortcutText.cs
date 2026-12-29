using System;
using mbi.window.core;

namespace mbi.window.web
{
    internal static class ShortcutText
    {
        internal static string Of(ButtonShortcut shortcut)
        {
            var held = shortcut.Modifiers;
            return ((held & ConsoleModifiers.Control) != 0 ? "Ctrl+" : "")
                + ((held & ConsoleModifiers.Shift) != 0 ? "Shift+" : "")
                + ((held & ConsoleModifiers.Alt) != 0 ? "Alt+" : "")
                + Name(shortcut.Key);
        }

        private static string Name(ConsoleKey key)
        {
            if ((key >= ConsoleKey.A && key <= ConsoleKey.Z) ||
                (key >= ConsoleKey.F1 && key <= ConsoleKey.F24) || key == ConsoleKey.Backspace || key == ConsoleKey.Enter)
                return key.ToString();
            if (key >= ConsoleKey.D0 && key <= ConsoleKey.D9) return ((char)key).ToString();
            switch (key)
            {
                case ConsoleKey.OemComma: return ",";
                case ConsoleKey.OemPeriod: return ".";
                case ConsoleKey.Oem5: return "\\";
                case ConsoleKey.LeftArrow: return "ArrowLeft";
                case ConsoleKey.RightArrow: return "ArrowRight";
                default: throw new ArgumentException($"No page can hear the key \"{key}\".");
            }
        }
    }
}

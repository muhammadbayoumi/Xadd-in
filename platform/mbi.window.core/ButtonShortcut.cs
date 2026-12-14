using System;

namespace mbi.window.core
{
    /// <summary>
    /// A key that presses a button, held with Ctrl, Shift or Alt or alone: the one model's shortcut (#262, the owner's
    /// answer of 2026-12-10). The window registers it in its one shortcut map, which refuses a clash
    /// (docs/stationx/design-shell.md 10.1). The key and the modifiers are the base class library's, since the core
    /// references no WinForms. Two shortcuts with the same key and modifiers are equal.
    /// </summary>
    public sealed class ButtonShortcut : IEquatable<ButtonShortcut>
    {
        private const ConsoleModifiers AnyModifier = ConsoleModifiers.Alt | ConsoleModifiers.Shift | ConsoleModifiers.Control;

        /// <summary>Makes a shortcut from a key and the modifiers held with it.</summary>
        /// <param name="key">The key.</param>
        /// <param name="modifiers">Ctrl, Shift and Alt, in any mix, or none.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="key"/> is no key, or <paramref name="modifiers"/> holds more than Ctrl, Shift and Alt.
        /// </exception>
        public ButtonShortcut(ConsoleKey key, ConsoleModifiers modifiers = 0)
        {
            // .NET 8 defines ConsoleKey.None as 0, which .NET Framework lacks, so 0 is refused by its value on both.
            if ((int)key == 0 || !Enum.IsDefined(typeof(ConsoleKey), key))
                throw new ArgumentOutOfRangeException(nameof(key), key, "A shortcut needs a key.");
            if ((modifiers & ~AnyModifier) != 0)
                throw new ArgumentOutOfRangeException(nameof(modifiers), modifiers, "A shortcut's modifiers are Ctrl, Shift and Alt.");
            Key = key;
            Modifiers = modifiers;
        }

        /// <summary>The key.</summary>
        public ConsoleKey Key { get; }

        /// <summary>The modifiers held with it: Ctrl, Shift and Alt, in any mix, or none.</summary>
        public ConsoleModifiers Modifiers { get; }

        /// <summary>Whether two shortcuts have the same key and modifiers.</summary>
        public static bool operator ==(ButtonShortcut left, ButtonShortcut right)
        {
            return ReferenceEquals(left, null) ? ReferenceEquals(right, null) : left.Equals(right);
        }

        /// <summary>Whether two shortcuts differ in their key or their modifiers.</summary>
        public static bool operator !=(ButtonShortcut left, ButtonShortcut right)
        {
            return !(left == right);
        }

        /// <summary>Whether the other shortcut has the same key and modifiers.</summary>
        /// <param name="other">The other shortcut, or null.</param>
        public bool Equals(ButtonShortcut other)
        {
            return !ReferenceEquals(other, null) && Key == other.Key && Modifiers == other.Modifiers;
        }

        /// <summary>Whether the object is a shortcut with the same key and modifiers.</summary>
        /// <param name="obj">The object, or null.</param>
        public override bool Equals(object obj)
        {
            return Equals(obj as ButtonShortcut);
        }

        /// <summary>A hash from the key and the modifiers.</summary>
        public override int GetHashCode()
        {
            return ((int)Key << 3) | (int)Modifiers;
        }
    }
}

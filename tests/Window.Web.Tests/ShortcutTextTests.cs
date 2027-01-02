using System;
using mbi.window.core;
using mbi.window.web;
using Xunit;
using static System.ConsoleModifiers;

namespace Window.Web.Tests
{
    public class ShortcutTextTests
    {
        [Theory]
        [InlineData(ConsoleKey.S, Control, "Ctrl+S")]
        [InlineData(ConsoleKey.Enter, Control, "Ctrl+Enter")]
        [InlineData(ConsoleKey.Oem5, Shift | Control, "Ctrl+Shift+\\")]
        [InlineData(ConsoleKey.LeftArrow, Alt, "Alt+ArrowLeft")]
        [InlineData(ConsoleKey.RightArrow, Alt, "Alt+ArrowRight")]
        [InlineData(ConsoleKey.F5, (ConsoleModifiers)0, "F5")]
        [InlineData(ConsoleKey.F24, Control | Shift | Alt, "Ctrl+Shift+Alt+F24")]
        [InlineData(ConsoleKey.R, (ConsoleModifiers)0, "R")]
        [InlineData(ConsoleKey.Backspace, (ConsoleModifiers)0, "Backspace")]
        [InlineData(ConsoleKey.D7, Alt, "Alt+7")]
        [InlineData(ConsoleKey.OemComma, Control, "Ctrl+,")]
        [InlineData(ConsoleKey.OemPeriod, (ConsoleModifiers)0, ".")]
        public void Text(ConsoleKey key, ConsoleModifiers modifiers, string expected) =>
            Assert.Equal(expected, ShortcutText.Of(new ButtonShortcut(key, modifiers)));

        [Fact]
        public void Unknown_key() =>
            Assert.Equal("No page can hear the key \"Sleep\".", Assert.Throws<ArgumentException>(
                () => ShortcutText.Of(new ButtonShortcut(ConsoleKey.Sleep))).Message);
    }
}

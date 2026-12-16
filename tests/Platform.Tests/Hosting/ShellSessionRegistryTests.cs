using System;
using mbi.platform.hosting;
using mbi.platform.modules;
using Xunit;

namespace Platform.Tests.Hosting
{
    public class ShellSessionRegistryTests
    {
        private sealed class Window
        {
        }

        private static readonly WorkbookRef Book1 = new WorkbookRef("wb-1", "Piles.xlsx");
        private static readonly WorkbookRef Book2 = new WorkbookRef("wb-2", "Station.xlsx");

        [Fact]
        public void An_added_window_is_found_by_module_and_workbook()
        {
            var registry = new ShellSessionRegistry<Window>();
            var window = new Window();
            registry.Add("rebarx", Book1, window);
            Assert.True(registry.TryGet("rebarx", Book1, out var found));
            Assert.Same(window, found);
        }

        [Fact]
        public void Another_workbook_or_module_is_not_found()
        {
            var registry = new ShellSessionRegistry<Window>();
            registry.Add("rebarx", Book1, new Window());
            Assert.False(registry.TryGet("rebarx", Book2, out var a));
            Assert.Null(a);
            Assert.False(registry.TryGet("stationx", Book1, out _));
            Assert.False(registry.TryGet("RebarX", Book1, out _));   // ordinal
        }

        [Fact]
        public void The_same_workbook_key_finds_the_window_whatever_its_display_name()
        {
            var registry = new ShellSessionRegistry<Window>();
            var window = new Window();
            registry.Add("rebarx", Book1, window);
            Assert.True(registry.TryGet("rebarx", new WorkbookRef("wb-1", "Renamed.xlsx"), out var found));
            Assert.Same(window, found);
        }

        [Fact]
        public void Adding_a_held_key_is_refused()
        {
            var registry = new ShellSessionRegistry<Window>();
            registry.Add("rebarx", Book1, new Window());
            Assert.Throws<InvalidOperationException>(() => registry.Add("rebarx", Book1, new Window()));
        }

        [Fact]
        public void Add_refuses_each_null_argument()
        {
            var registry = new ShellSessionRegistry<Window>();
            Assert.Throws<ArgumentNullException>(() => registry.Add(null, Book1, new Window()));
            Assert.Throws<ArgumentNullException>(() => registry.Add("rebarx", null, new Window()));
            Assert.Throws<ArgumentNullException>(() => registry.Add("rebarx", Book1, null));
        }

        [Fact]
        public void Remove_with_the_held_window_removes_it()
        {
            var registry = new ShellSessionRegistry<Window>();
            var window = new Window();
            registry.Add("rebarx", Book1, window);
            Assert.True(registry.Remove("rebarx", Book1, window));
            Assert.False(registry.TryGet("rebarx", Book1, out _));
            Assert.Equal(0, registry.Count);
        }

        [Fact]
        public void Remove_with_another_window_for_the_key_keeps_the_held_one()
        {
            var registry = new ShellSessionRegistry<Window>();
            var replacement = new Window();
            registry.Add("rebarx", Book1, replacement);
            Assert.False(registry.Remove("rebarx", Book1, new Window()));
            Assert.True(registry.TryGet("rebarx", Book1, out var found));
            Assert.Same(replacement, found);
        }

        [Fact]
        public void Remove_of_a_key_not_held_returns_false()
        {
            var registry = new ShellSessionRegistry<Window>();
            Assert.False(registry.Remove("rebarx", Book1, new Window()));
        }

        [Fact]
        public void ForModule_keeps_the_order_added_and_leaves_out_other_modules()
        {
            var registry = new ShellSessionRegistry<Window>();
            var a = new Window();
            var b = new Window();
            registry.Add("rebarx", Book2, a);
            registry.Add("stationx", Book1, new Window());
            registry.Add("rebarx", Book1, b);
            Assert.Equal(new[] { a, b }, registry.ForModule("rebarx"));
            Assert.Empty(registry.ForModule("RebarX"));   // ordinal: CloseAll never reaches another module's windows
        }

        [Fact]
        public void Removing_one_of_several_windows_keeps_the_others()
        {
            var registry = new ShellSessionRegistry<Window>();
            var a = new Window();
            var b = new Window();
            registry.Add("rebarx", Book1, a);
            registry.Add("rebarx", Book2, b);
            Assert.True(registry.Remove("rebarx", Book2, b));
            Assert.Equal(1, registry.Count);
            Assert.True(registry.TryGet("rebarx", Book1, out var kept));
            Assert.Same(a, kept);
            Assert.False(registry.TryGet("rebarx", Book2, out _));
        }

        [Fact]
        public void All_keeps_the_order_added_across_modules()
        {
            var registry = new ShellSessionRegistry<Window>();
            var a = new Window();
            var b = new Window();
            var c = new Window();
            registry.Add("rebarx", Book2, a);
            registry.Add("stationx", Book1, b);
            registry.Add("rebarx", Book1, c);
            Assert.Equal(new[] { a, b, c }, registry.All());
            Assert.Equal(3, registry.Count);
        }

        [Fact]
        public void Windows_can_be_removed_while_walking_a_listing()
        {
            var registry = new ShellSessionRegistry<Window>();
            registry.Add("rebarx", Book1, new Window());
            registry.Add("rebarx", Book2, new Window());
            foreach (var window in registry.ForModule("rebarx"))
            {
                registry.Remove("rebarx", Book1, window);
                registry.Remove("rebarx", Book2, window);
            }
            Assert.Equal(0, registry.Count);
        }
    }
}

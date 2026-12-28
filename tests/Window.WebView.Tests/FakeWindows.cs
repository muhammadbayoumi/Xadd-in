using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using mbi.platform.hosting;

namespace Window.WebView.Tests
{
    /// <summary>Windows as the web window sees it: two screens, and a thread whose DPI context is a number.</summary>
    internal sealed class FakeWindows : IShellWindowApi, IDpiApi
    {
        public static readonly MonitorInfo First = new MonitorInfo(new Rectangle(0, 0, 1920, 1080), new Rectangle(0, 40, 1920, 1040), 96, true);
        public static readonly MonitorInfo Second = new MonitorInfo(new Rectangle(1920, 0, 2560, 1440), new Rectangle(1920, 0, 2560, 1400), 144, false);

        /// <summary>
        /// A small screen, 1366 × 768 with its taskbar of 40. Where Windows' text is big its work area holds less than the
        /// smallest window (#2336).
        /// </summary>
        public static readonly MonitorInfo Small = new MonitorInfo(new Rectangle(0, 0, 1366, 768), new Rectangle(0, 0, 1366, 728), 96, true);
        public static readonly IntPtr Near = new IntPtr(0x1234);

        public int Dpi = 96;

        /// <summary>Windows' text size, in per cent; 100 where the user changed nothing.</summary>
        public int Text = 100;

        /// <summary>The first screen as this computer has it. A test makes it a small one.</summary>
        public MonitorInfo Screen = First;

        /// <summary>The second screen.</summary>
        public MonitorInfo Other = Second;

        /// <summary>The screen Windows says a window is on, where that is not the first.</summary>
        public MonitorInfo? Here;
        public int? DpiOnceMoved;
        public bool Refuses;
        public bool Reads = true;
        public bool Maximized;
        public Action BoundsAsked = () => { };
        public Action<IntPtr> PlacedNow = hwnd => { };
        public Rectangle Normal = new Rectangle(10, 20, 800, 600);
        public DpiAwareness Thread = DpiAwareness.SystemAware;
        public readonly List<string> Outside = new List<string>();
        public readonly List<Rectangle> Placed = new List<Rectangle>();
        public readonly List<Rectangle> Bounds = new List<Rectangle>();

        /// <summary>Remembers who asked while the thread was not in the block.</summary>
        public void Ask([CallerMemberName] string who = null)
        {
            if (Thread != DpiAwareness.PerMonitorV2) Outside.Add(who);
        }

        public IntPtr ContextOf(DpiAwareness awareness) => new IntPtr(1 + (int)awareness);

        public IntPtr SetThreadContext(IntPtr context)
        {
            if (Refuses) return IntPtr.Zero;
            IntPtr old = ContextOf(Thread);
            Thread = (DpiAwareness)(context.ToInt32() - 1);
            return old;
        }

        public int DpiOf(IntPtr hwnd)
        {
            Ask();
            return Dpi;
        }

        public int TextSize() => Text;

        public bool TryGetPlacement(IntPtr hwnd, out Rectangle normal, out bool maximized)
        {
            Ask();
            normal = Normal;
            maximized = Maximized;
            return Reads;
        }

        public bool SetPlacement(IntPtr hwnd, Rectangle normal)
        {
            Ask();
            Placed.Add(normal);
            PlacedNow(hwnd);
            Dpi = DpiOnceMoved ?? Dpi;
            return true;
        }

        public void SetBounds(IntPtr hwnd, Rectangle bounds)
        {
            BoundsAsked();
            Bounds.Add(bounds);
        }

        public IReadOnlyList<MonitorInfo> Monitors()
        {
            Ask();
            return new[] { Screen, Other };
        }

        public MonitorInfo MonitorOf(IntPtr hwnd)
        {
            Ask();
            return hwnd == Near ? Second : Here ?? Screen;
        }

        public Point PrimaryWorkAreaOrigin()
        {
            Ask();
            return Screen.WorkArea.Location;
        }

        public bool IsWindow(IntPtr hwnd) => throw new NotSupportedException();
        public IntPtr Foreground() => throw new NotSupportedException();
        public void Restore(IntPtr hwnd) => ((System.Windows.Forms.Form)System.Windows.Forms.Control.FromHandle(hwnd)).WindowState = System.Windows.Forms.FormWindowState.Normal;
        public void Activate(IntPtr hwnd) => throw new NotSupportedException();
        public IDisposable RouteKeys(Control window) => throw new NotSupportedException();
    }
}

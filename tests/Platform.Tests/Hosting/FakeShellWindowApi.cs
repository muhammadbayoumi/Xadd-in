using System;
using System.Collections.Generic;
using System.Drawing;
using mbi.platform.hosting;

namespace Platform.Tests.Hosting
{
    /// <summary>A recording <see cref="IShellWindowApi"/> for the shell window and host tests.</summary>
    internal sealed class FakeShellWindowApi : IShellWindowApi
    {
        public int Dpi = 96;
        public bool PlacementOk = true;
        public Rectangle PlacementNormal = new Rectangle(10, 20, 800, 600);
        public bool PlacementMaximized;
        public readonly List<Rectangle> Placed = new List<Rectangle>();
        public readonly List<Rectangle> Bounds = new List<Rectangle>();
        public readonly List<IntPtr> Activated = new List<IntPtr>();
        public bool OwnerAlive = true;
        public List<MonitorInfo> MonitorList = new List<MonitorInfo>
        {
            new MonitorInfo(new Rectangle(0, 0, 1920, 1080), new Rectangle(0, 0, 1920, 1040), 96, true),
        };

        public int DpiOf(IntPtr hwnd) => Dpi;

        public bool TryGetPlacement(IntPtr hwnd, out Rectangle normal, out bool maximized)
        {
            normal = PlacementOk ? PlacementNormal : Rectangle.Empty;
            maximized = PlacementOk && PlacementMaximized;
            return PlacementOk;
        }

        /// <summary>The DPI of the screen a placement lands on; null for the window's own.</summary>
        public int? TargetDpi;

        /// <summary>Where the window is after the last placement, as Windows leaves it.</summary>
        public Rectangle Now;

        // Windows scales the size asked for once more while the window changes to a screen of another DPI (#1992, measured).
        public bool SetPlacement(IntPtr hwnd, Rectangle normal)
        {
            Placed.Add(normal);
            int to = TargetDpi ?? Dpi;
            Now = new Rectangle(normal.X, normal.Y, normal.Width * to / Dpi, normal.Height * to / Dpi);
            Dpi = to;
            return true;
        }

        public void SetBounds(IntPtr hwnd, Rectangle bounds) => Bounds.Add(bounds);

        public IReadOnlyList<MonitorInfo> Monitors() => MonitorList;

        public MonitorInfo MonitorOf(IntPtr hwnd)
        {
            MonitorAsked.Add(hwnd);
            return MonitorList[0];
        }

        public Point PrimaryWorkAreaOrigin() => MonitorList[0].WorkArea.Location;

        public bool IsWindow(IntPtr hwnd) => OwnerAlive;

        public IntPtr ForegroundWindow;
        public readonly List<IntPtr> Restored = new List<IntPtr>();
        public readonly List<IntPtr> MonitorAsked = new List<IntPtr>();

        public void Restore(IntPtr hwnd) => Restored.Add(hwnd);

        public IntPtr Foreground() => ForegroundWindow;

        public void Activate(IntPtr hwnd) => Activated.Add(hwnd);

        /// <summary>Each window a key route was asked for, in order.</summary>
        public readonly List<System.Windows.Forms.Control> Routed = new List<System.Windows.Forms.Control>();

        /// <summary>How many routes were disposed.</summary>
        public int RoutesEnded;

        public IDisposable RouteKeys(System.Windows.Forms.Control window)
        {
            Routed.Add(window);
            return new Route(this);
        }

        private sealed class Route : IDisposable
        {
            private FakeShellWindowApi _api;

            public Route(FakeShellWindowApi api) => _api = api;

            public void Dispose()
            {
                if (_api != null) _api.RoutesEnded++;
                _api = null;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using mbi.platform.window;

namespace Window.WebView.Tests
{
    /// <summary>Windows' calls for a frame: a resize edge of 8, corners of 20, and what was asked.</summary>
    internal sealed class FakeFrame : IWindowFrameApi
    {
        public bool Maximized;
        public readonly List<int> Commands = new List<int>();
        public readonly List<IntPtr> Leaves = new List<IntPtr>();
        public readonly List<(IntPtr Window, int Message, int Hit)> Passed = new List<(IntPtr, int, int)>();

        public IntPtr DefWindowProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam)
        {
            Passed.Add((hwnd, msg, (int)wParam));
            return IntPtr.Zero;
        }

        public int ResizeFrameHeight(IntPtr hwnd) => 8;
        public int ResizeFrameWidth(IntPtr hwnd) => 8;
        public int ResizeCornerWidth(IntPtr hwnd) => 20;
        public bool IsMaximized(IntPtr hwnd) => Maximized;
        public void FrameChanged(IntPtr hwnd) => throw new NotSupportedException();
        public bool SetEdgeColour(IntPtr hwnd, Color colour) => throw new NotSupportedException();
        public bool SetCorner(IntPtr hwnd) => throw new NotSupportedException();
        public void SystemCommand(IntPtr hwnd, int command) => Commands.Add(command);
        public void TrackNonClientLeave(IntPtr hwnd) => Leaves.Add(hwnd);
        public void SetExplorerLook(IntPtr hwnd, bool on, bool dark) => throw new NotSupportedException();
        public bool AnimatesClientArea() => throw new NotSupportedException();
    }
}

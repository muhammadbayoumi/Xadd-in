using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbiXaddin.PlatformBridge;
using Xunit;

namespace Window.WebView.Tests
{
    [Collection(ActiveWindowTests.Name)]
    public sealed class TaskbarIdentityTests
    {
        private const string Id = "mbi.window";
        private readonly NativeWindowFrameApi _native = NativeWindowFrameApi.Instance;

        [Fact]
        public void Windows_keeps_the_id_and_prevents_pinning_until_both_are_removed()
        {
            using var form = new Form();
            Assert.True(_native.SetTaskbarIdentity(form.Handle, Id));
            Assert.Equal((31, Id), Read(form.Handle, 5));
            Assert.Equal((11, "-1"), Read(form.Handle, 9));
            Assert.True(_native.SetTaskbarIdentity(form.Handle, null));
            Assert.Equal((0, (string)null), Read(form.Handle, 5));
            Assert.Equal((0, (string)null), Read(form.Handle, 9));
        }

        [Fact]
        public void Clearing_an_untouched_window_succeeds()
        {
            using var form = new Form();
            Assert.True(_native.SetTaskbarIdentity(form.Handle, null));
            Assert.Equal((0, (string)null), Read(form.Handle, 5));
            Assert.Equal((0, (string)null), Read(form.Handle, 9));
        }

        [Fact]
        public void No_handle_means_no_button() => Assert.False(_native.SetTaskbarIdentity(IntPtr.Zero, Id));

        [Fact]
        public void A_new_handle_gets_the_identity_and_loses_it_before_destruction()
        {
            using var window = WebWindowTests.Create(new FakeWindows());
            window.TakeTaskbarIdentity(_native, Id);
            window.Open();
            int created = 0;
            window.HandleCreated += (s, e) => created++;
            window.ShowInTaskbar = false;
            Assert.Equal(1, created);
            Assert.Equal((31, Id), Read(window.Handle, 5));
            Assert.Equal((11, "-1"), Read(window.Handle, 9));
            int type = -1;
            window.HandleDestroyed += (s, e) => type = Read(window.Handle, 5).Type;
            window.Close();
            Assert.Equal(0, type);
        }

        [Fact]
        public void Opening_and_closing_sets_then_clears_the_id()
        {
            var frame = new FakeFrame();
            using var window = WebWindowTests.Create(new FakeWindows());
            window.TakeTaskbarIdentity(frame, Id);
            window.Open();
            window.Close();
            Assert.Equal(new[] { Id, null }, frame.Identities);
        }

        [Fact]
        public void Refusals_warn_only_once_and_leave_the_window_open()
        {
            var log = new RecordingLog();
            var frame = new FakeFrame { TakesIdentity = false };
            using var window = WebWindowTests.Create(new FakeWindows(), log: log);
            window.TakeTaskbarIdentity(frame, Id);
            window.Open();
            window.ShowInTaskbar = false;
            Assert.True(window.Visible);
            Assert.Equal(new[] { Id, null, Id }, frame.Identities);
            Assert.Equal("Windows did not give the window a taskbar button of its own.", Assert.Single(log.Warnings));
        }

        private static (int Type, string Value) Read(IntPtr hwnd, uint number)
        {
            Guid iid = typeof(IPropertyStore).GUID;
            Marshal.ThrowExceptionForHR(SHGetPropertyStoreForWindow(hwnd, ref iid, out var store));
            var key = new Key { Format = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Number = number };
            Variant value = default;
            try
            {
                Marshal.ThrowExceptionForHR(store.GetValue(ref key, out value));
                return (value.Type, value.Type == 31 ? Marshal.PtrToStringUni(value.Data)
                    : value.Type == 11 ? unchecked((short)value.Data.ToInt64()).ToString(System.Globalization.CultureInfo.InvariantCulture) : null);
            }
            finally
            {
                PropVariantClear(ref value);
                Marshal.ReleaseComObject(store);
            }
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        private struct Key { public Guid Format; public uint Number; }
        [StructLayout(LayoutKind.Sequential)]
        private struct Variant { public ushort Type, A, B, C; public IntPtr Data, Extra; }

        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPropertyStore
        {
            void GetCount(out uint count);
            void GetAt(uint index, out Key key);
            [PreserveSig] int GetValue(ref Key key, out Variant value);
        }

        [DllImport("shell32.dll")]
        private static extern int SHGetPropertyStoreForWindow(IntPtr hwnd, ref Guid iid, out IPropertyStore store);
        [DllImport("ole32.dll")]
        private static extern int PropVariantClear(ref Variant value);
    }
}

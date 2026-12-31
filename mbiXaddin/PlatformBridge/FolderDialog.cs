using System;
using System.Runtime.InteropServices;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>The Windows Common Item Dialog in folder selection mode.</summary>
    internal static class FolderDialog
    {
        private const uint PickFolders = 0x20;
        private const uint ForceFileSystem = 0x40;
        private const uint FileSystemPath = 0x80058000; // SIGDN_FILESYSPATH
        private const int Cancelled = unchecked((int)0x800704C7); // HRESULT_FROM_WIN32(ERROR_CANCELLED)

        internal static string Show(string title, IntPtr owner) =>
            Show(title, owner, () => (IFileOpenDialog)new FileOpenDialog(), value => Marshal.ReleaseComObject(value));

        internal static string Show(string title, IntPtr owner, Func<IFileOpenDialog> create, Action<object> release)
        {
            IFileOpenDialog dialog = create();
            try
            {
                dialog.SetOptions(dialog.GetOptions() | PickFolders | ForceFileSystem);
                dialog.SetTitle(title);
                int result = dialog.Show(owner);
                if (result == Cancelled) return null;
                Marshal.ThrowExceptionForHR(result);

                IShellItem item = dialog.GetResult();
                try
                {
                    return item.GetDisplayName(FileSystemPath);
                }
                finally
                {
                    release(item);
                }
            }
            finally
            {
                release(dialog);
            }
        }

        [ComImport, Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")]
        private class FileOpenDialog { }

        // Native vtable order through the last method used. Parameterless placeholders
        // reserve unused slots and must never be called.
        [ComImport, Guid("D57C7288-D4AD-4768-BE02-9D969532D960")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface IFileOpenDialog
        {
            [PreserveSig] int Show(IntPtr owner);
            void SetFileTypes();
            void SetFileTypeIndex();
            void GetFileTypeIndex();
            void Advise();
            void Unadvise();
            void SetOptions(uint options);
            uint GetOptions();
            void SetDefaultFolder();
            void SetFolder();
            void GetFolder();
            void GetCurrentSelection();
            void SetFileName();
            void GetFileName();
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
            void SetOkButtonLabel();
            void SetFileNameLabel();
            IShellItem GetResult();
        }

        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface IShellItem
        {
            void BindToHandler();
            void GetParent();
            [return: MarshalAs(UnmanagedType.LPWStr)]
            string GetDisplayName(uint kind);
        }
    }
}

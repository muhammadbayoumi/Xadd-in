using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using mbiXaddin.PlatformBridge;
using Xunit;

namespace Platform.Tests.Hosting
{
    public class FolderDialogTests
    {
        private readonly Picker _picker = new Picker();
        private readonly List<object> _released = new List<object>();

        private string Choose() => FolderDialog.Show("Choose", new IntPtr(42), () => _picker, _released.Add);

        [Theory]
        [InlineData(@"C:\Output")]
        [InlineData(@"\\server\share\Output")]
        public void PicksFileSystemFoldersWithOwnerAndReleasesBothObjects(string path)
        {
            _picker.Item.Path = path;
            Assert.Equal(path, Choose());
            Assert.Equal(0x800u | 0x20u | 0x40u, _picker.Options);
            Assert.Equal("Choose", _picker.Title);
            Assert.Equal(new IntPtr(42), _picker.Owner);
            Assert.Equal(new object[] { _picker.Item, _picker }, _released);
        }

        [Fact]
        public void CancelReturnsNullAndReleasesOnlyTheDialog()
        {
            _picker.Status = unchecked((int)0x800704C7);
            Assert.Null(Choose());
            Assert.Same(_picker, Assert.Single(_released));
        }

        [Fact]
        public void VirtualFolderFailsAndReleasesBothObjects()
        {
            Assert.Throws<COMException>(() => Choose());
            Assert.Equal(new object[] { _picker.Item, _picker }, _released);
        }

        [Fact]
        public void ShowFailureReachesCallerAndReleasesDialog()
        {
            _picker.Status = unchecked((int)0x80004005);
            Assert.Equal(_picker.Status, Assert.Throws<COMException>(() => Choose()).HResult);
            Assert.Same(_picker, Assert.Single(_released));
        }

        [Fact]
        public void CreationFailureReachesCaller()
        {
            var failure = new COMException();
            Assert.Same(failure, Assert.Throws<COMException>(() =>
                FolderDialog.Show("Choose", IntPtr.Zero, () => throw failure, _released.Add)));
            Assert.Empty(_released);
        }

        private sealed class Item : FolderDialog.IShellItem
        {
            internal string Path;
            public string GetDisplayName(uint kind)
            {
                Assert.Equal(0x80058000u, kind); // SIGDN_FILESYSPATH
                return Path ?? throw new COMException();
            }

            public void BindToHandler() => throw new NotSupportedException();
            public void GetParent() => throw new NotSupportedException();
        }

        private sealed class Picker : FolderDialog.IFileOpenDialog
        {
            internal readonly Item Item = new Item();
            internal IntPtr Owner;
            internal int Status;
            internal string Title;
            internal uint Options = 0x800;
            public int Show(IntPtr owner) { Owner = owner; return Status; }
            public void SetTitle(string title) => Title = title;
            public uint GetOptions() => Options;
            public void SetOptions(uint options) => Options = options;
            public FolderDialog.IShellItem GetResult() => Item;

            public void SetFileTypes() => throw new NotSupportedException();
            public void SetFileTypeIndex() => throw new NotSupportedException();
            public void GetFileTypeIndex() => throw new NotSupportedException();
            public void Advise() => throw new NotSupportedException();
            public void Unadvise() => throw new NotSupportedException();
            public void SetDefaultFolder() => throw new NotSupportedException();
            public void SetFolder() => throw new NotSupportedException();
            public void GetFolder() => throw new NotSupportedException();
            public void GetCurrentSelection() => throw new NotSupportedException();
            public void SetFileName() => throw new NotSupportedException();
            public void GetFileName() => throw new NotSupportedException();
            public void SetOkButtonLabel() => throw new NotSupportedException();
            public void SetFileNameLabel() => throw new NotSupportedException();
        }
    }
}

using System;
using System.IO;
using System.Threading.Tasks;

namespace mbi.project.file
{
    /// <summary>The few things a save asks of a disk, so that a test can make each of them fail.</summary>
    internal interface IProjectDisk
    {
        /// <summary>Whether a file stands there. False too where the disk itself does not answer, so nothing is deleted on its word alone.</summary>
        bool Exists(string path);

        /// <summary>Whether the drive or the network place of a path is there.</summary>
        bool HasRoot(string path);

        /// <summary>Whether the file is marked read-only.</summary>
        bool IsReadOnly(string path);

        /// <summary>A file's bytes, while another program may have it open; null when it is longer than <paramref name="most"/>.</summary>
        byte[] Read(string path, int most);

        /// <summary>Writes a file that is not there yet, down to the disk itself. <paramref name="made"/> is called once it is there, whole or not.</summary>
        void WriteNew(string path, byte[] bytes, Action made);

        /// <summary>Puts a file in another's place, which goes to the backup's name.</summary>
        void Replace(string file, string over, string backup);

        /// <summary>Gives a file another name, where none stands.</summary>
        void Move(string file, string to);

        /// <summary>Deletes a file.</summary>
        void Delete(string path);

        /// <summary>A pause before another try, which holds up no thread.</summary>
        Task Pause(int milliseconds);
    }

    /// <summary>Windows' own files. How each call answers when it is refused was measured (study/save-check.cs, #1956 task 5).</summary>
    internal sealed class WindowsDisk : IProjectDisk
    {
        internal static readonly WindowsDisk Instance = new WindowsDisk();

        private WindowsDisk() { }

        public bool Exists(string path) => File.Exists(path);

        public bool HasRoot(string path) => Directory.Exists(Path.GetPathRoot(path));

        public bool IsReadOnly(string path) => File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0;

        // Excel lets others read a file it has open, but only one who lets it write.
        public byte[] Read(string path, int most)
        {
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (file.Length > most) return null;
                var bytes = new byte[file.Length];
                int read = 0, more;
                while (read < bytes.Length && (more = file.Read(bytes, read, bytes.Length - read)) > 0) read += more;
                Array.Resize(ref bytes, read);
                return bytes;
            }
        }

        public void WriteNew(string path, byte[] bytes, Action made)
        {
            using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                made();
                file.Write(bytes, 0, bytes.Length);
                file.Flush(true);
            }
        }

        // Without the last word Windows asks for the right to change the new file's permissions, which a company's folder often withholds, and
        // refuses a save that it can do (measured by #2044's code reviewer).
        public void Replace(string file, string over, string backup) => File.Replace(file, over, backup, ignoreMetadataErrors: true);

        public void Move(string file, string to) => File.Move(file, to);

        public void Delete(string path) => File.Delete(path);

        public Task Pause(int milliseconds) => Task.Delay(milliseconds);
    }
}

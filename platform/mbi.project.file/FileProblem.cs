using System;
using System.IO;
using System.Linq;

namespace mbi.project.file
{
    /// <summary>Why a project's file was not opened or saved.</summary>
    public enum FileProblem
    {
        /// <summary>Nothing went wrong.</summary>
        None,

        /// <summary>The file was read, and holds no project this version can open (<see cref="ProjectFileRead.Outcome"/>).</summary>
        NotReadable,

        /// <summary>The project holds something no .xlsx file can (<see cref="ProjectFileWriter.Refusal"/>).</summary>
        Content,

        /// <summary>The file must never be saved over: a newer version wrote it.</summary>
        NewerVersion,

        /// <summary>Another program changed the file since the project last read or wrote it.</summary>
        Changed,

        /// <summary>A file of this name is there, and nobody said that it may go.</summary>
        AlreadyThere,

        /// <summary>Another program has the file open.</summary>
        Held,

        /// <summary>The file is marked read-only.</summary>
        ReadOnlyFile,

        /// <summary>The user may not write there.</summary>
        NotAllowed,

        /// <summary>The file is not there.</summary>
        FileGone,

        /// <summary>The folder is not there.</summary>
        FolderGone,

        /// <summary>The path is longer than Windows takes.</summary>
        PathTooLong,

        /// <summary>The drive or the network place does not answer.</summary>
        DriveGone,

        /// <summary>The disk is full.</summary>
        DiskFull,

        /// <summary>The file is kept online only, and could not be fetched.</summary>
        OnlineOnly,

        /// <summary>Anything else.</summary>
        Other,
    }

    /// <summary>What an error of the disk means, and how it is said to the user.</summary>
    internal static class DiskErrors
    {
        // Windows' own codes (winerror.h), as an IOException carries them. Those marked were met in the measurements; the others are from
        // Microsoft's list.
        private static readonly int[] HeldCodes = { 32 /* met */, 33 }, ThereCodes = { 80, 183 /* met */ }, FullCodes = { 39, 112, 1295 }, OnlineCodes = { 362, 388, 389 },
            GoneCodes = { 21, 51, 53, 55, 59, 64, 65, 67, 121, 1201, 1203, 1222, 1231, 1232, 1236 };

        // The longest path .NET Framework takes; it says of a longer one that its folder is gone (met).
        private const int LongestPath = 259;

        internal static bool IsOfTheDisk(Exception error) => error is IOException || error is UnauthorizedAccessException;

        internal static FileProblem Meaning(Exception error, string path, IProjectDisk disk)
        {
            int code = error.HResult & 0xFFFF;
            if (error is PathTooLongException || (error is DirectoryNotFoundException && path.Length > LongestPath)) return FileProblem.PathTooLong;
            if (error is UnauthorizedAccessException) return Asked(() => disk.IsReadOnly(path)) ? FileProblem.ReadOnlyFile : FileProblem.NotAllowed;
            if (error is FileNotFoundException) return FileProblem.FileGone;
            if (error is DirectoryNotFoundException) return Asked(() => disk.HasRoot(path)) ? FileProblem.FolderGone : FileProblem.DriveGone;
            if (HeldCodes.Contains(code)) return FileProblem.Held;
            if (ThereCodes.Contains(code)) return FileProblem.AlreadyThere;
            if (FullCodes.Contains(code)) return FileProblem.DiskFull;
            if (OnlineCodes.Contains(code)) return FileProblem.OnlineOnly;
            return GoneCodes.Contains(code) ? FileProblem.DriveGone : FileProblem.Other;
        }

        /// <summary>The reason in words for the user, and what to do about it.</summary>
        /// <param name="problem">What went wrong.</param>
        /// <param name="path">The project's file.</param>
        /// <param name="saving">Whether it was being saved, and not opened.</param>
        /// <param name="error">What Windows said, or null.</param>
        /// <param name="besideIt">Whether the save had written in the file's folder already, so that only the file itself is closed to it.</param>
        internal static string Said(FileProblem problem, string path, bool saving, Exception error, bool besideIt = false)
        {
            string file = "'" + Path.GetFileName(path) + "'", again = saving ? "save again" : "open it again";
            switch (problem)
            {
                case FileProblem.Held:
                    return file + " is open in another program, such as Excel. Close it there, then " + again + ".";
                case FileProblem.AlreadyThere:
                    return "A file named " + file + " is there already. Choose another name, or say that it may go.";
                case FileProblem.ReadOnlyFile:
                    return file + " is marked read-only. Save the project under another name, or take the mark off in the file's properties.";
                case FileProblem.NotAllowed:
                    if (saving && besideIt) return "You may not change " + file + ". Save the project under another name.";
                    return saving ? "You may not write in the folder of " + file + ". Save the project in another folder." : "You may not read " + file + ". Ask whoever owns it.";
                case FileProblem.FileGone:
                    return file + " is not there any more. It was moved, renamed or deleted." + (saving ? " Save again to write it anew." : "");
                case FileProblem.FolderGone:
                    return "The folder of " + file + " is not there any more." + (saving ? " Save the project in another folder." : "");
                case FileProblem.PathTooLong:
                    return "The path of " + file + " is longer than Windows takes. " +
                           (saving ? "Save the project under a shorter name, or in a folder nearer the top." : "Move the file to a folder nearer the top.");
                case FileProblem.DriveGone:
                    return "The drive or the network place that holds " + file + " does not answer. Check the connection, then " + again + ".";
                case FileProblem.DiskFull:
                    return "The disk that holds " + file + " is full. Free some space, then save again, or save the project on another disk.";
                case FileProblem.OnlineOnly:
                    return file + " is kept online only and could not be fetched. Check that its service, such as OneDrive, is running and connected, then " + again + ".";
                default:
                    return file + " could not be " + (saving ? "saved" : "opened") + ". Windows says: " + (error == null ? "nothing more." : error.Message.Trim());
            }
        }

        // What the disk answers, or no where it cannot.
        private static bool Asked(Func<bool> question)
        {
            try
            {
                return question();
            }
            catch (Exception error) when (IsOfTheDisk(error))
            {
                return false;
            }
        }
    }
}

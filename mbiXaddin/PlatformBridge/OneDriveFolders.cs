using System;
using System.Collections.Generic;
using System.Security;
using Microsoft.Win32;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>The folders that OneDrive keeps on this computer, each with its address on the web, as OneDrive itself notes them for other programs.</summary>
    internal static class OneDriveFolders
    {
        private const string Key = @"Software\SyncEngines\Providers\OneDrive";

        /// <summary>Reads them; none where OneDrive is not set up. Only read, never changed.</summary>
        internal static IReadOnlyList<(string Address, string Folder)> Read()
        {
            var folders = new List<(string, string)>();
            try
            {
                using (RegistryKey all = Registry.CurrentUser.OpenSubKey(Key))
                {
                    if (all == null) return folders;
                    foreach (string name in all.GetSubKeyNames())
                    {
                        using (RegistryKey one = all.OpenSubKey(name)) folders.Add((one?.GetValue("UrlNamespace") as string, one?.GetValue("MountPoint") as string));
                    }
                }
            }
            catch (Exception e) when (e is SecurityException || e is UnauthorizedAccessException || e is System.IO.IOException)
            {
                // Then no address on the web is known to be a file here.
            }
            return folders;
        }
    }
}

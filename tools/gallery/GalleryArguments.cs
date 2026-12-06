using System;

namespace mbi.gallery
{
    /// <summary>What the command line asks for.</summary>
    public enum GalleryCommand
    {
        Picker,
        Capture,
        Usage
    }

    /// <summary>The parsed command line: no argument opens the picker; --capture &lt;folder&gt; captures.</summary>
    public sealed class GalleryArguments
    {
        private GalleryArguments(GalleryCommand command, string folder)
        {
            Command = command;
            Folder = folder;
        }

        public GalleryCommand Command { get; }

        /// <summary>The capture folder; null unless the command is Capture.</summary>
        public string Folder { get; }

        public static GalleryArguments Parse(string[] args)
        {
            throw new NotImplementedException();
        }
    }
}

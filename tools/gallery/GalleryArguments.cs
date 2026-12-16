using System;

namespace mbi.gallery
{
    /// <summary>What the command line asks for.</summary>
    public enum GalleryCommand
    {
        Picker,
        Capture,
        Render,
        Usage
    }

    /// <summary>The parsed command line: no argument opens the picker; --capture &lt;folder&gt; captures.</summary>
    public sealed class GalleryArguments
    {
        public const string Help = "mbi.gallery            opens the picker\nmbi.gallery --capture <folder>   saves every scenario's picture into the folder\nmbi.gallery --render <folder>    draws the canvas mock-up (#149) off-screen into the folder";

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
            if (args == null || args.Length == 0) return new GalleryArguments(GalleryCommand.Picker, null);

            if (args.Length == 2
                && string.Equals(args[0], "--capture", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(args[1]))
                return new GalleryArguments(GalleryCommand.Capture, args[1]);

            if (args.Length == 2
                && string.Equals(args[0], "--render", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(args[1]))
                return new GalleryArguments(GalleryCommand.Render, args[1]);

            return new GalleryArguments(GalleryCommand.Usage, null);
        }
    }
}

using System;

namespace mbi.gallery
{
    /// <summary>What the command line asks for.</summary>
    public enum GalleryCommand
    {
        Picker,
        Capture,
        Budget,
        Usage
    }

    /// <summary>
    /// The parsed command line: no argument opens the picker; --capture &lt;folder&gt; captures; --budget &lt;minutes&gt;
    /// &lt;folder&gt; measures the canvas's SP-S7 budgets (#149, C4).
    /// </summary>
    public sealed class GalleryArguments
    {
        public const string Help = "mbi.gallery            opens the picker\nmbi.gallery --capture <folder>   saves every scenario's picture into the folder\nmbi.gallery --budget <minutes> <folder>   measures the canvas at 4K, then soaks three canvas windows for the minutes; writes budget.json";

        private GalleryArguments(GalleryCommand command, string folder, int minutes = 0)
        {
            Command = command;
            Folder = folder;
            Minutes = minutes;
        }

        public GalleryCommand Command { get; }

        /// <summary>The folder written to; null unless the command is Capture or Budget.</summary>
        public string Folder { get; }

        /// <summary>How long the budget's soak runs, in whole minutes, 1 to 600; 0 unless the command is Budget.</summary>
        public int Minutes { get; }

        public static GalleryArguments Parse(string[] args)
        {
            if (args == null || args.Length == 0) return new GalleryArguments(GalleryCommand.Picker, null);

            if (args.Length == 2
                && string.Equals(args[0], "--capture", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(args[1]))
                return new GalleryArguments(GalleryCommand.Capture, args[1]);

            if (args.Length == 3
                && string.Equals(args[0], "--budget", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(args[1], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int minutes)
                && minutes >= 1 && minutes <= 600
                && !string.IsNullOrWhiteSpace(args[2]))
                return new GalleryArguments(GalleryCommand.Budget, args[2], minutes);

            return new GalleryArguments(GalleryCommand.Usage, null);
        }
    }
}

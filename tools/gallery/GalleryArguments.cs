using System;
using Oxygen.Tokens;

namespace mbi.gallery
{
    /// <summary>What the command line asks for.</summary>
    public enum GalleryCommand
    {
        Picker,
        Capture,
        Budget,
        Web,
        WebPages,
        /// <summary>Open RebarX projects with saving and recovery.</summary>
        WebProjects,
        RateX,
        /// <summary>Measure the time to open the web window.</summary>
        WebStart,
        Usage
    }

    /// <summary>
    /// The parsed command line: no argument opens the picker; --capture &lt;folder&gt; captures; --budget &lt;minutes&gt;
    /// &lt;folder&gt; measures the canvas's SP-S7 budgets (#149, C4); --web [look] [type] opens RebarX's sheets in the web window;
    /// --web-pages [look] opens the samples, or RebarX with a workbook after the look.
    /// </summary>
    public sealed class GalleryArguments
    {
        public const string Help = "mbi.gallery            opens the picker\nmbi.gallery --capture <folder>   saves every scenario's picture into the folder\nmbi.gallery --budget <minutes> <folder>   measures the canvas at 4K, then soaks three canvas windows for the minutes; writes budget.json\nmbi.gallery --web [look] [type]   shows a pile type's sheet in the web window; looks: clay.dark, clay.light, supabase.dark, supabase.light, mbi.dark, mbi.light\nmbi.gallery --web-pages [look] [file.xlsx]   opens DuctX and PumpX, or a copy of a RebarX workbook\nmbi.gallery --ratex   opens Quick Price with the illustrative excavation project\nmbi.gallery --web-projects [look] [file.xlsx]   opens RebarX on real projects, with no Excel: what is saved there is written to its file\nmbi.gallery --web-start <runs> <folder> [file.xlsx]   opens the web window that many times and writes webstart.json; run it on a hidden desktop";

        private GalleryArguments(GalleryCommand command, string folder, int minutes = 0)
        {
            Command = command;
            Folder = folder;
            Minutes = minutes;
        }

        public GalleryCommand Command { get; }

        /// <summary>The folder written to; null unless the command is Capture, Budget or WebStart.</summary>
        public string Folder { get; }

        /// <summary>How long the budget's soak runs, in whole minutes, 1 to 600; 0 unless the command is Budget.</summary>
        public int Minutes { get; }

        /// <summary>WebStart openings, 1 to 20, or zero for other commands.</summary>
        public int Runs { get; private set; }

        /// <summary>The look the web window opens with, as typed; null for WebPages without one, whose window takes the user's choice, and for another command.</summary>
        public string Look { get; private set; }

        /// <summary>The pile type the web window opens with, as typed; null for the first one drawn, or for another command.</summary>
        public string Type { get; private set; }

        /// <summary>The saved workbook for WebPages, WebProjects or WebStart, or null without a workbook.</summary>
        public string File { get; private set; }

        public static GalleryArguments Parse(string[] args)
        {
            if (args == null || args.Length == 0) return new GalleryArguments(GalleryCommand.Picker, null);

            if (args.Length == 1 && string.Equals(args[0], "--ratex", StringComparison.OrdinalIgnoreCase))
                return new GalleryArguments(GalleryCommand.RateX, null);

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

            if (args.Length <= 3
                && string.Equals(args[0], "--web", StringComparison.OrdinalIgnoreCase))
                return new GalleryArguments(GalleryCommand.Web, null) { Look = args.Length > 1 ? args[1] : PackRegistry.All[0].Id, Type = args.Length > 2 ? args[2] : null };

            if (args.Length <= 3
                && string.Equals(args[0], "--web-pages", StringComparison.OrdinalIgnoreCase))
                return new GalleryArguments(GalleryCommand.WebPages, null) { Look = args.Length > 1 ? args[1] : null, File = args.Length > 2 ? args[2] : null };

            if (args.Length <= 3
                && string.Equals(args[0], "--web-projects", StringComparison.OrdinalIgnoreCase))
                return new GalleryArguments(GalleryCommand.WebProjects, null) { Look = args.Length > 1 ? args[1] : null, File = args.Length > 2 ? args[2] : null };

            if ((args.Length == 3 || args.Length == 4)
                && string.Equals(args[0], "--web-start", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(args[1], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int runs)
                && runs >= 1 && runs <= 20 && !string.IsNullOrWhiteSpace(args[2]))
                return new GalleryArguments(GalleryCommand.WebStart, args[2]) { Runs = runs, File = args.Length == 4 ? args[3] : null };

            return new GalleryArguments(GalleryCommand.Usage, null);
        }
    }
}

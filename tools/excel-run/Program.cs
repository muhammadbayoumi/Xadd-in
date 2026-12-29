using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace mbi.excelrun
{
    /// <summary>What ends the run at once, in words for its reader.</summary>
    internal sealed class StopException : Exception
    {
        internal StopException(string why) : base(why) { }
    }

    internal static class Program
    {
        private const string Help =
            "excel-run prepare <repository> <build> [folder]   makes the copies in a new folder with the time in its name, and says where\n"
            + "excel-run check <copies> <build>                  tries all that needs no Excel: the libraries, the add-in's own classes, the copies\n"
            + "excel-run run <step> <copies> <build>             one step: 0 to 7, 23, or probe\n"
            + "excel-run run all <copies> <build>                0 to 7. Step 23 comes last of the whole list, by itself\n"
            + "With --clear-traces at the end, 'run' takes the lines of its own copies, and no other, from Excel's files to recover.\n"
            + "<build> is the folder of mbiXaddin.dll, as mbiXaddin\\bin\\Debug. 'run' belongs on a hidden desktop: see README.md.\n"
            + "The exit code: 0 for as expected, 1 where something is not, 2 for a wrong command, 3 where the run was stopped.";

        internal static string Build { get; private set; }

        /// <summary>Whether the lines of this run's own copies may go from Excel's files to recover (<see cref="Traces"/>).</summary>
        internal static bool MayClear { get; private set; }

        [STAThread]
        private static int Main(string[] args)
        {
            Console.OutputEncoding = new System.Text.UTF8Encoding(false);
            MayClear = args.LastOrDefault() == "--clear-traces";
            if (MayClear) args = args.Take(args.Length - 1).ToArray();
            string command = args.FirstOrDefault()?.ToLowerInvariant();
            if (command == "fake" && args.Length == 2) return Fake(args[1]);
            bool isPrepare = command == "prepare" && (args.Length == 3 || args.Length == 4), isCheck = command == "check" && args.Length == 3,
                 isRun = command == "run" && args.Length == 4;
            if (!isPrepare && !isCheck && !isRun)
            {
                Console.Error.WriteLine(Help);
                return 2;
            }
            Build = Path.GetFullPath(isRun ? args[3] : args[2]);
            if (!File.Exists(Path.Combine(Build, "mbiXaddin.dll")))
            {
                Console.Error.WriteLine("There is no mbiXaddin.dll in " + Build + ".");
                return 2;
            }

            // Every product library comes from the build, and none from beside this program.
            AppDomain.CurrentDomain.AssemblyResolve += (_, asked) =>
            {
                string file = Path.Combine(Build, new AssemblyName(asked.Name).Name + ".dll");
                return File.Exists(file) ? Assembly.LoadFrom(file) : null;
            };
            string beside = Directory.GetFiles(AppDomain.CurrentDomain.BaseDirectory, "mbi*.dll").FirstOrDefault();
            if (beside != null)
            {
                Console.Error.WriteLine(Path.GetFileName(beside) + " stands beside this program, so it is not the build's that would run.");
                return 2;
            }
            try
            {
                return isPrepare ? DoPrepare(args[1], args.Length == 4 ? args[3] : null) : isCheck ? DoCheck(args[1]) : DoRun(args[1].ToLowerInvariant(), args[2]);
            }
            catch (StopException stop)
            {
                Console.Error.WriteLine("STOPPED. " + stop.Message);
                return 3;
            }
        }

        // What the command check starts in Excel's place: a dialog, an end, or neither.
        private static int Fake(string what)
        {
            if (what == "dialog") System.Windows.Forms.MessageBox.Show("A dialog of this program's own, for its check.", "excel-run");
            if (what == "hang") System.Threading.Thread.Sleep(60000);
            return 0;
        }

        // Each by itself, so that no product type is asked for before the lines above.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int DoPrepare(string repository, string folder) => Prepare.Make(Path.GetFullPath(repository), folder);

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int DoCheck(string copies) => Prepare.Check(Path.GetFullPath(copies));

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int DoRun(string step, string copies) => Steps.Run(step, Path.GetFullPath(copies));
    }
}

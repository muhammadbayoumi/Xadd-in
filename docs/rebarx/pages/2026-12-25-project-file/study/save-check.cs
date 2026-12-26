// How Windows answers when one file takes another's place, for #1956 task 5. It creates a folder of its own with made-up files and removes
// nothing: every step has names of its own, and what it made stays where it was made.
//   save <name of the place> <folder> <saves> <ms between them> [the name of its folder, which must not be there]
using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Text; using System.Threading;
static class Program
{
    static string Err(Exception e) => e.GetType().Name + " 0x" + e.HResult.ToString("X8");
    static string Try(Action a) { var w = Stopwatch.StartNew(); try { a(); return "ok " + w.Elapsed.TotalMilliseconds.ToString("0.0") + " ms"; } catch (Exception e) { return Err(e); } }
    static void Put(string p, string text) { using (var f = new FileStream(p, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { byte[] b = Encoding.UTF8.GetBytes(text); f.Write(b, 0, b.Length); f.Flush(true); } }
    static string Get(string p) { if (!File.Exists(p)) return "none"; using (var r = new StreamReader(new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))) return r.ReadToEnd().Substring(0, 3); }

    static int step;
    static string root, body = new string('x', 24000);
    static string Name(string what) => Path.Combine(root, (++step).ToString("00") + " " + what);

    static void Main(string[] a)
    {
        root = Path.Combine(a[1], a.Length > 4 ? a[4] : "RebarX-save-test-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        if (Directory.Exists(root)) { Console.WriteLine("The folder is there already, so nothing was done."); return; }
        Console.WriteLine("== " + a[0] + ", " + Environment.Version + ", " + IntPtr.Size * 8 + "-bit");
        Directory.CreateDirectory(root);

        string t = Name("Tower A.xlsx"), n = Name("new.tmp"), b;
        Console.WriteLine("write the temporary file, flushed:  " + Try(() => Put(n, "one" + body)));
        Console.WriteLine("move it where nothing stands:       " + Try(() => File.Move(n, t)) + ", holds " + Get(t));
        DateTime made = File.GetCreationTimeUtc(t);
        n = Name("new.tmp"); Put(n, "two" + body);
        Console.WriteLine("move it onto a file:                " + Try(() => File.Move(n, t)) + ", holds " + Get(t));
        b = Name("old.tmp");
        Console.WriteLine("replace, with a backup:             " + Try(() => File.Replace(n, t, b)) + ", holds " + Get(t) + ", backup " + Get(b) + ", temporary " + Get(n) + ", keeps its creation time " + (File.GetCreationTimeUtc(t) == made));

        foreach (FileShare share in new[] { FileShare.Read, FileShare.ReadWrite, FileShare.ReadWrite | FileShare.Delete, FileShare.None })
        {
            string held = Name("held.xlsx"); Put(held, "old" + body); n = Name("new.tmp"); Put(n, "new" + body); b = Name("old.tmp"); string said;
            using (new FileStream(held, FileMode.Open, FileAccess.Read, share)) said = Try(() => File.Replace(n, held, b));
            Console.WriteLine(("while another holds it, sharing " + share + ":").PadRight(52) + said + ", holds " + Get(held) + ", backup " + Get(b) + ", temporary " + Get(n));
        }

        string only = Name("read-only.xlsx"); Put(only, "old" + body); File.SetAttributes(only, FileAttributes.ReadOnly); n = Name("new.tmp"); Put(n, "new" + body); b = Name("old.tmp");
        Console.WriteLine("onto a read-only file:              " + Try(() => File.Replace(n, only, b)) + ", holds " + Get(only) + ", backup " + Get(b) + ", temporary " + Get(n));
        n = Name("new.tmp"); Put(n, "new" + body); b = Name("old.tmp");
        Console.WriteLine("replace a file that is gone:        " + Try(() => File.Replace(n, Path.Combine(root, "gone.xlsx"), b)) + ", temporary " + Get(n));
        Console.WriteLine("write into a folder that is gone:   " + Try(() => Put(Path.Combine(root, "no", "x.tmp"), "x")));
        string folder = Name("folder.xlsx"); Directory.CreateDirectory(folder);
        Console.WriteLine("onto a folder of the file's name:   " + Try(() => File.Replace(n, folder, b)) + ", temporary " + Get(n));
        string far = root; while (far.Length < 240) far = Path.Combine(far, new string('d', Math.Max(1, Math.Min(40, 246 - far.Length))));
        Console.WriteLine("a path of " + Path.Combine(far, "Tower A longer.tmp").Length + " letters:              " + Try(() => { Directory.CreateDirectory(far); Put(Path.Combine(far, "Tower A longer.tmp"), "x"); }));

        int saves = int.Parse(a[2]), wait = int.Parse(a[3]); var bad = new List<string>(); var ms = new List<double>(); string many = Name("many.xlsx"); Put(many, "old" + body);
        for (int i = 0; i < saves; i++)
        {
            string next = Name("new.tmp"), before = Name("old.tmp"); var w = Stopwatch.StartNew(); int number = i;
            string said = Try(() => { Put(next, number.ToString("000") + body); File.Replace(next, many, before); });
            ms.Add(w.Elapsed.TotalMilliseconds); if (!said.StartsWith("ok")) bad.Add(i + ": " + said + ", holds " + Get(many)); Thread.Sleep(wait);
        }
        ms.Sort();
        Console.WriteLine(saves + " saves, one each " + wait + " ms:          " + bad.Count + " failed, half within " + ms[ms.Count / 2].ToString("0") + " ms, longest " + ms.Last().ToString("0") + " ms, holds " + Get(many) + (bad.Count > 0 ? " | " + string.Join(" | ", bad.Take(3)) : ""));
    }
}

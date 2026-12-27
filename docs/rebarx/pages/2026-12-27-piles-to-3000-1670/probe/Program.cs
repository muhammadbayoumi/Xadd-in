using System; using System.Collections.Concurrent; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq; using System.Threading.Tasks;
using mbi.platform.drawing; using mbi.platform.drawing.pdf; using mbi.platform.drawing.svg; using mbi.rebarx.core; using mbi.rebarx.ui; using mbi.rebarx.ui.drawing;
// sizes <out.csv> [step] | print <folder> D,cuts,kind,sizes,cap,cage ...
static class P
{
    internal static PileTypeSchedule Make(double D, int n, string kind, int sizes, double cap, double L)
    {
        double[] at = Enumerable.Range(0, n + 1).Select(i => Math.Round(L * i / n / 100) * 100).ToArray(); at[n] = L;
        int count = Math.Max(8, (int)Math.Round(Math.PI * (D - 200) / 250 / 2) * 2);
        int half = (n + 1) / 2;                                   // where the second bar size starts
        double[] pitch = { 100, 150, 200, 125, 175 };
        var lz = new List<LongitudinalZoneRow>(); var sz = new List<SpiralZoneRow>();
        var turn = new List<int> { 0 };                            // the boundaries the main bars take
        if (kind == "bars") turn.AddRange(Enumerable.Range(1, n - 1)); else if (sizes == 2) turn.Add(half);
        for (int k = 0; k < turn.Count; k++)
        {
            int from = turn[k], to = k + 1 < turn.Count ? turn[k + 1] : n;
            lz.Add(new LongitudinalZoneRow(k, "P1", at[from], at[to], kind == "bars" ? Math.Max(6, count - 2 * k) : count, sizes == 2 && from >= half ? 25 : 32));
        }
        if (kind == "bars") sz.Add(new SpiralZoneRow(0, "P1", 0, L, 12, 150));
        else for (int k = 0, i = 0; i < n; i++) { if (sizes == 2 && i == half) { sz[sz.Count - 1] = new SpiralZoneRow(k - 1, "P1", sz[sz.Count - 1].From, at[i + 1], 12, sz[sz.Count - 1].Pitch); continue; } sz.Add(new SpiralZoneRow(k, "P1", at[i], at[i + 1], 12, pitch[k])); k++; }
        var project = new PileProject(new PilePreferences(12000, 48, 48, 48, 100, cover: 75, projection: 1200, embedment: 75, bottomCover: 75),
            new[] { new PileTypeRow(0, "P1", D, 75, L, 1) }, lz, sz, new[] { new RingZoneRow(0, "P1", 0, L, 20, 2000) },
            new[] { new PileRow(0, "P1", "P1", 1000, 2000, -2, -2 - (L + 75) / 1000, cap: cap > 0 ? "PC1" : null) },
            cap > 0 ? new[] { new PileCapRow(0, "PC1", cap) } : new PileCapRow[0]);
        return PileSchedule.Build(project).Types.Single();
    }
    static readonly TitleBlock Title = new TitleBlock("", "Pile sizes", "", "AB", "CD", "EF", TitleBlock.DefaultStatus, "", null);
    static readonly string[] Notes = { "ALL DIMENSIONS ARE IN MILLIMETRES." };
    internal static Sheet Two(PileTypeSchedule t) => RebarXSheet2.Of(t, Title, Notes, RebarXSheet3.SheetsOf(t), "v");
    internal static Sheet Three(PileTypeSchedule t) => RebarXSheet3.Of(t, Title, Notes, new Party[0], new Revision[0], new Reference[0], null, RebarXSheet3.SheetsOf(t), "v");
    static string Q(string s) => "\"" + (s ?? "").Replace("\"", "'") + "\"";
    internal static string Try(Func<string> f) { try { return f(); } catch (Exception e) when (e is InvalidOperationException || e is ArgumentException) { return "REFUSED;" + e.GetType().Name + ": " + e.Message; } }
    static int Main(string[] a)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture; CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        if (a[0] == "print")
        {
            Directory.CreateDirectory(a[1]);
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            foreach (string s in a.Skip(2))
            {
                var v = s.Split(','); var t = Make(double.Parse(v[0]), int.Parse(v[1]), v[2], int.Parse(v[3]), double.Parse(v[4]), double.Parse(v[5]));
                Console.WriteLine(s + " 2 " + Try(() => { File.WriteAllBytes(a[1] + "/" + s.Replace(',', '-') + " s2.pdf", SheetPdf.Write(Two(t), font)); return "ok " + RebarXSheet2.DetailsLeftOut(t); }));
                if (RebarXSheet3.Needed(t)) Console.WriteLine(s + " 3 " + Try(() => { File.WriteAllBytes(a[1] + "/" + s.Replace(',', '-') + " s3.pdf", SheetPdf.Write(Three(t), font)); return "ok"; }));
            }
            return 0;
        }
        double step = a.Length > 2 ? double.Parse(a[2]) : 100, first = a.Length > 3 ? double.Parse(a[3]) : 600;
        var jobs = (from kind in new[] { "spirals", "bars" } from n in new[] { 1, 2, 3, 4, 5 } from z in new[] { 1, 2 } where !(n == 1 && (z == 2 || kind == "bars"))
                    from cap in new[] { 0.0, 1500.0 } from L in new[] { 6000.0, 18000.0, 30000.0 } from D in Enumerable.Range(0, 200).Select(i => first + i * step).TakeWhile(d => d <= 3000) select (kind, n, z, cap, L, D)).ToArray();
        var rows = new string[jobs.Length]; int done = 0;
        Parallel.For(0, jobs.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
        {
            var j = jobs[i]; string two, three = "", cuts = "?";
            try
            {
                var t = Make(j.D, j.n, j.kind, j.z, j.cap, j.L); cuts = PileSections.CutsOf(t).Count.ToString();
                two = Try(() => { Sheet s = Two(t); double r = RebarXSheet3.Needed(t) ? 0 : s.Find("section-A").Transform.Ratio; return "ok;" + r + ";" + (RebarXSheet2.DetailsLeftOut(t) == null ? "details" : "NO details") + ";elev " + Math.Round(s.Find("elevation").Transform.Ratio, 1) + " head " + s.Find("detail-pile-head").Transform.Ratio + " toe " + s.Find("detail-pile-toe").Transform.Ratio; });
                if (RebarXSheet3.Needed(t)) three = Try(() => "ok;" + Three(t).Find("section-A").Transform.Ratio);
            }
            catch (Exception e) { two = "CRASH " + e.GetType().Name + " " + e.Message; }
            rows[i] = string.Join(",", j.kind, j.n, cuts, j.z, j.cap, j.L, j.D, Q(two), Q(three));
            int d = System.Threading.Interlocked.Increment(ref done); if (d % 100 == 0) Console.WriteLine(d + "/" + jobs.Length);
        });
        File.WriteAllLines(a[1], new[] { "kind,n,cuts,sizes,cap,cage,D,two,three" }.Concat(rows));
        return 0;
    }
}

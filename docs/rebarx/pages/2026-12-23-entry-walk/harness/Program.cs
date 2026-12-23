using System;
using System.Linq;
using System.Windows.Forms;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.testing;

namespace mbi.entrywalk
{
    internal static partial class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            string refused = HiddenDesktop.Refusal("The entry walk");
            if (refused != null) { Console.WriteLine(refused); return 3; }
            var file = new System.IO.StreamWriter(args[1]) { AutoFlush = true };
            Console.SetOut(file);
            Application.EnableVisualStyles();
            Application.ThreadException += (s, e) => Console.WriteLine("  !! THREAD EXCEPTION " + e.Exception);
            try
            {
                using (var h = new Host()) typeof(Program).GetMethod(args[0], System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Invoke(null, new object[] { h });
                Console.WriteLine("END");
                return 0;
            }
            catch (Exception ex) { Console.WriteLine("FAILED " + ex); return 1; }
        }

        private static void Step(Host h, string what) => h.D.Say(what + "  ->  " + h.D.Where());
        private static void T(Host h, string v) { h.D.Type(v); Step(h, "  type «" + v + "»"); }
        private static void K(Host h, Keys k, bool shift = false, bool ctrl = false, bool alt = false) { h.D.Press(k, shift, ctrl, alt); Step(h, "  " + (ctrl ? "Ctrl+" : "") + (alt ? "Alt+" : "") + (shift ? "Shift+" : "") + k); }
        private static void C(Host h, Control c) { string n = c.Text; h.D.Click(c); Step(h, "  click «" + n + "»"); }
        private static void Go(Host h, string page) { h.Go(page); Step(h, "PAGE " + page); }
        private static void Sum(Host h, string what) { h.D.Say("== " + what + ": " + h.D.Counts()); h.D.Zero(); }
        private static void Marks(Host h) { h.D.Settle(); foreach (string m in h.Marks()) h.D.Say("  MARK " + m); }
        /// <summary>A click on a status line item: a ToolStrip draws its items, so the click goes to the strip at the item.</summary>
        private static void ClickStatus(Host h, string starts)
        {
            foreach (ToolStrip strip in h.All().OfType<ToolStrip>().Where(h.Shown))
                foreach (ToolStripItem i in strip.Items)
                    if (i.Text.StartsWith(starts)) { h.D.Say("  status item «" + i.Text + "» enabled=" + i.Enabled + " tip «" + i.ToolTipText + "»"); h.D.ClickAt(strip, new System.Drawing.Point(i.Bounds.X + i.Bounds.Width / 2, i.Bounds.Y + i.Bounds.Height / 2)); h.D.Settle(1200); Step(h, "  clicked it"); return; }
            h.D.Say("  no status item " + starts);
        }
        private static Control Add(Host h, string id) => h.All(h.ViewOf(id)).OfType<Button>().First(b => b.Name == "table.add");

        private static void Create(Host h)
        {
            h.D.Say("words: " + h.Words());
            Step(h, "at open");
            Button choose = h.All().OfType<Button>().First(b => b.Text.StartsWith(RebarXContent.ChooseElementText) && h.Shown(b));
            h.D.Click(choose);
            h.D.Settle(300);
            Step(h, "clicked Choose element");
            K(h, Keys.Down); K(h, Keys.Enter);
            h.D.Settle(500);
            Step(h, "after Pile");
            h.D.Say("words: " + h.Words());
            if (h.Tables.Read(RebarXTables.PileTypes).Snapshot == null) throw new InvalidOperationException("tables not created");
            Sum(h, "create");
        }

        private static void Smoke(Host h)
        {
            Create(h);
            Go(h, RebarXContent.PileTypesPage);
            h.D.Say("words: " + h.Words());
            C(h, Add(h, PileTables.Types));
            T(h, "P1"); K(h, Keys.Tab); T(h, "1200"); K(h, Keys.Tab); K(h, Keys.Tab); T(h, "9000"); K(h, Keys.Enter);
            Marks(h);
            h.D.Say(h.Dump(PileTables.Types));
        }
    }
}

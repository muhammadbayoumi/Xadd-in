using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

internal static partial class Program
{
    private static readonly List<object> Results = new List<object>();
    private static string _check;
    private const ushort Tab = 9, Enter = 13, Esc = 27, End = 35, Home = 36, Left = 37, Up = 38, Right = 39, Down = 40, Del = 46, F2 = 113;

    [STAThread]
    private static int Main(string[] args)
    {
        Directory.CreateDirectory(Desk.Out);
        Console.OutputEncoding = Encoding.UTF8;
        _check = args[0];
        int code = 0;
        try { Run(args); }
        catch (Exception e) { Record("stopped", false, e.GetType().Name + ": " + e.Message); code = 2; }
        File.WriteAllText(Path.Combine(Desk.Out, "result-" + _check + ".json"), Desk.Json.Serialize(Results), new UTF8Encoding(false));
        Console.WriteLine("DONE " + _check);
        return code;
    }

    private static void Record(string name, bool? pass, string detail = "")
    {
        Results.Add(new { check = _check, name, pass, detail });
        Console.WriteLine((pass == null ? "INFO " : pass.Value ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : ""));
    }

    private static void Expect(string name, object want, Func<object> got)
    {
        object last = null;
        for (int i = 0; i < 100; i++) { last = got(); if (Equals(want, last)) break; Thread.Sleep(20); }
        Record(name, Equals(want, last), Equals(want, last) ? "" : "wanted «" + want + "», got «" + last + "»");
    }

    private static string At(Desk d) { var g = d.Grid(); return g["r"] + "," + g["c"]; }

    private static void Run(string[] args)
    {
        if (!new[] { "start", "args", "timing", "file", "end", "quit", "quit-5", "quit-control" }.Contains(_check)) Desk.Last().BringWindow();
        switch (_check)
        {
            case "start": { Desk d = Desk.Start(Desk.OtherBook("Other.xlsx")); Record("Excel started", true, "pid " + d.Pid); break; }
            case "open": { Desk d = Desk.Last(); d.BringExcel(); Record("window opened", true, d.OpenWindow() + " ms; keyboard: " + Desk.KeyboardOwner()); Record("no owner, and a taskbar button of its own", Desk.GetWindow(d.Window(), 4) == IntPtr.Zero && (Desk.ExStyle(d.Window()) & 0x40080) == 0x40000); d.Shot("open", d.Window()); break; }
            case "typing": Typing(Desk.Last()); break;
            case "clicks": Clicks(Desk.Last()); break;
            case "flow1": Flow(Desk.Last(), 1, 5); break;
            case "flow2": Flow(Desk.Last(), 6, 10); break;
            case "two": Two(Desk.Last()); break;
            case "close": CloseWindow(Desk.Last()); break;
            case "crash-page": Crash(Desk.Last(), "page"); break;
            case "crash-browser": Crash(Desk.Last(), "browser"); break;
            case "quit": Quit(true); break;
            case "quit-5":
                for (int i = 1; i <= 5; i++)
                    try { Quit(true); } catch (Exception e) { Record("closing " + i + " stopped", false, e.GetType().Name + ": " + e.Message); }
                break;
            case "quit-control": Quit(false); break;
            case "paste": Paste(Desk.Last(), false); break;
            case "paste-formatted": Paste(Desk.Last(), true); break;
            case "others": Others(Desk.Last()); break;
            case "args": Args(); break;
            case "timing": Timing(); break;
            case "end": CloseExcel(Desk.Last()); break;
            case "file": FileOnly(); break;
            default: throw new ArgumentException("Unknown check " + _check);
        }
    }

    // Check 1. Starts with the window open and an empty project.
    private static void Typing(Desk d)
    {
        dynamic other = d.Ask(() => d.App.Workbooks["Other.xlsx"]);
        string before = d.Everything(other), cell = d.Ask(() => (string)d.App.ActiveCell.Address);
        IntPtr was = Desk.CurrentLayout();
        Record("Excel minimized, window in front", d.ExcelMinimized() && d.WindowInFront());
        Record("English keyboard on", d.UseLayout(Desk.English));

        d.Type("P-01", Desk.English); d.Key(Tab); d.Type("P1", Desk.English); d.Key(Tab); d.Type("1.25", Desk.English); d.Key(Tab); d.Type("2.5", Desk.English); d.Key(Enter);
        Expect("Tab moves right and stores", "P-01|P1|1.25|2.5", () => string.Join("|", Enumerable.Range(0, 4).Select(c => d.Cell(0, c))));
        Expect("Enter returns to the first column, one row down", "1,0", () => At(d));
        d.Key(Right); d.Key(Right); d.Key(Down); d.Key(Left); d.Key(Up);
        Expect("arrows move the cell", "1,1", () => At(d));
        d.Type("P2", Desk.English); d.Key(Left);
        Expect("an arrow after typing stores and leaves", "1,0|P2", () => At(d) + "|" + d.Cell(1, 1));
        d.Key(Tab); d.Key(Tab, shift: true);
        Expect("Shift+Tab moves left", "1,0", () => At(d));
        d.Key(Enter, shift: true);
        Expect("Shift+Enter moves up", "0,0", () => At(d));

        d.Key(F2);
        Expect("F2 opens the cell with its text", "edit|P-01", () => d.Grid()["mode"] + "|" + d.Grid()["value"]);
        d.Type("x", Desk.English); d.Key(Left); d.Key(Left); d.Type("y", Desk.English); d.Key(Enter);
        Expect("in F2 the arrows move the caret", "P-0y1x", () => d.Cell(0, 0));
        d.Key(26 + 64, ctrl: true);
        Expect("Ctrl+Z takes it back", "P-01", () => d.Cell(0, 0));
        d.Key(25 + 64, ctrl: true);
        Expect("Ctrl+Y puts it again", "P-0y1x", () => d.Cell(0, 0));
        d.Key(26 + 64, ctrl: true);
        Expect("Ctrl+Z again", "P-01", () => d.Cell(0, 0));

        d.Key(Home, ctrl: true); d.Type("zzz", Desk.English); d.Key(Esc);
        Expect("Esc drops what was typed", "ready|P-01", () => d.Grid()["mode"] + "|" + d.Cell(0, 0));
        d.Key(F2); d.Type("qq", Desk.English); d.Key(Esc);
        Expect("Esc in F2 drops the change", "ready|P-01", () => d.Grid()["mode"] + "|" + d.Cell(0, 0));
        d.Key(Right); d.Key(Del);
        Expect("Delete clears the cell", "", () => d.Cell(0, 1));
        d.Key(26 + 64, ctrl: true);
        Expect("Ctrl+Z brings it back", "P1", () => d.Cell(0, 1));

        d.ClickPage("r0c0"); d.ClickPage("r0c0", twice: true);
        Expect("a double-click opens the cell with its text", "edit|P-01", () => d.Grid()["mode"] + "|" + d.Grid()["value"]);
        d.Key(Esc);

        // Alt: each press must reach the page once, open nothing, and leave the keyboard where it was.
        d.Key(Home, ctrl: true);
        foreach (char ch in "AFHNW") { d.Mark(); d.Key(ch, alt: true); Expect("Alt+" + ch + " reaches the page once", 1, () => d.KeyDowns("Key" + ch)); }
        d.Mark(); d.Key(0, alt: true); Expect("Alt alone reaches the page once", 1, () => d.KeyDowns("AltLeft"));
        d.Mark(); d.Key(Down, alt: true); Expect("Alt+Down reaches the page once", 1, () => d.KeyDowns("ArrowDown"));
        Expect("Alt keys left the cell alone", "0,0|P-01", () => At(d) + "|" + d.Cell(0, 0));
        Record("still in front after Alt", d.WindowInFront() && d.ExcelMinimized(), Desk.KeyboardOwner());
        d.Key(Down); d.Type("after", Desk.English); d.Key(Enter);
        Expect("typing works right after Alt", "after", () => d.Cell(1, 0));

        const string arabic = "خازوق شرق";
        if (Desk.Arabic == IntPtr.Zero || !d.UseLayout(Desk.Arabic)) Record("Arabic keyboard on", false, "layout not available");
        else
        {
            Record("Arabic keyboard on", true);
            d.Type(arabic, Desk.Arabic);
            Expect("Arabic is right to left while typing", "rtl|" + arabic, () => d.Grid()["dir"] + "|" + d.Grid()["value"]);
            d.Shot("arabic-typing", d.Window());
            d.Key(Enter);
            Expect("Arabic is stored as typed", arabic, () => d.Cell(2, 0));
            d.Key(Up); d.Key(F2); d.Type(" لا", Desk.Arabic); d.Key(Enter);
            Expect("F2 adds to Arabic at its end", arabic + " لا", () => d.Cell(2, 0));
            d.Key(26 + 64, ctrl: true);
            Expect("Ctrl+Z on the Arabic keyboard", arabic, () => d.Cell(2, 0));
        }
        d.UseLayout(was == IntPtr.Zero ? Desk.English : was);
        d.Shot("typing-end", d.Window());

        Record("no key reached Excel", d.Everything(other) == before && d.Ask(() => (string)d.App.ActiveCell.Address) == cell && d.ExcelMinimized());
        Record("still in front at the end", d.WindowInFront(), Desk.KeyboardOwner());
    }
}

"""Breaks round 9's change one way, for a break run (1299c, #1299 stage 4 round 9: ruling 6, the row with no type).

Usage: python -I r13_break.py <file> <W1..W10>
       python -I r13_break.py <file> --check      (each break's text occurs exactly once in the file, nothing written)
Every break changes modules/rebarx/mbi.rebarx.ui/RebarXContent.cs. Each replaces one text that occurs exactly once, and
prints what it did; it fails if the text is not there once. None of them leaves the build a warning.

  W1  Cage makes its row where Pile types was not read again, as round 8 did (ruling 6: no row with no type)
  W2  the row left shown when its last type goes, until Cage is made again (never drawn with no choice in it)
  W3  Cage's page made with no Warning where Pile types was not read
  W4  the page's banners shown in the order the code lists them, not the order they were first shown (PageBanner's rule)
  W5  the Warning left as it was when Pile types goes or comes back while the window is open
  W6  a Warning closed by the window's x not counted as closed: Recognize again shows it again
  W7  the Warning shown as an Info banner, not a Warning
  W8  the Warning shown where Pile types holds no type too, over the table's own empty state
  W9  a x on the Warning kept after Pile types is read again: the Warning never comes back when it goes again
  W10 the line's words where RebarX could not read which types it draws changed (reviewer 2's O1, round 8)
"""
import sys

sys.stdout.reconfigure(encoding="utf-8")

BREAKS = {
    "W1": ("Cage makes its row where Pile types was not read again",
           "if (pageId != CagePage || CageTypes().Count == 0) return new[] { made, views[0].MakeLegend(views) };",
           "if (pageId != CagePage || CageShowsTypes()) return new[] { made, views[0].MakeLegend(views) };"),
    "W2": ("the row left shown when its last type goes",
           "                _typeRow.Visible = false;\r\n                return;",
           "                return;"),
    "W3": ("Cage's page made with no Warning",
           "if (id == CagePage && !ReadOf(RebarXTables.PileTypes).Found && !_typesWarningClosed) banners.Add(TypesWarning());",
           "if (id == CagePage && !ReadOf(RebarXTables.PileTypes).Found && !_typesWarningClosed && banners == null) banners.Add(TypesWarning());"),
    "W4": ("the banners shown in the code's order",
           "foreach (PageBanner banner in banners.OrderBy(b => PlaceOn(before, b.Id))) page.Show(banner);",
           "foreach (PageBanner banner in banners) page.Show(banner);"),
    "W5": ("the Warning left as it was when Pile types changes",
           "RefillCageSoon();\r\n                WarnOfTypes();",
           "RefillCageSoon();"),
    "W6": ("a Warning closed by the window's x not counted as closed",
           "if (!_typesWarned && page != null) _typesWarningClosed = true;",
           "if (!_typesWarned && page == null) _typesWarningClosed = true;"),
    "W7": ("the Warning shown as an Info banner",
           "ReadOf(RebarXTables.PileTypes)), BannerKind.Warning);",
           "ReadOf(RebarXTables.PileTypes)), BannerKind.Info);"),
    "W8": ("the Warning shown where Pile types holds no type too",
           "if (id == CagePage && !ReadOf(RebarXTables.PileTypes).Found && !_typesWarningClosed)",
           "if (id == CagePage && CageTypes().Count == 0 && !_typesWarningClosed)"),
    "W9": ("a x on the Warning kept after Pile types is read again",
           "if (_reads[RebarXTables.PileTypes].Found) _typesWarningClosed = false;",
           "if (_reads[RebarXTables.PileTypes].Found && _typesWarningClosed && !_typesWarningClosed) _typesWarningClosed = false;"),
    "W10": ("the line's words where RebarX could not read which types it draws changed",
            'return NotDrawnWords + ": RebarX could not read which pile types it draws";',
            'return NotDrawnWords + ": RebarX could not read which types it draws";'),
}

if __name__ == "__main__":
    path, name = sys.argv[1], sys.argv[2]
    text = open(path, "rb").read().decode("utf-8")
    if name == "--check":
        bad = ["%s: %d times" % (k, text.count(v[1])) for k, v in BREAKS.items() if text.count(v[1]) != 1]
        if bad:
            sys.exit("not once: " + "; ".join(bad))
        print("every break's text occurs once")
        sys.exit(0)
    what, old, new = BREAKS[name]
    n = text.count(old)
    if n != 1:
        sys.exit("%s: the text to break occurs %d times, not once" % (name, n))
    open(path, "wb").write(text.replace(old, new).encode("utf-8"))
    print("%s made: %s" % (name, what))

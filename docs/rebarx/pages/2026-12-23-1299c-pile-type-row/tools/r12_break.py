"""Breaks round 8's fix one way, for a break run (1299c, #1299 stage 5 round 8: the row against concept v26).

Usage: python -I r12_break.py <file> <V1..V9>
V1 to V7 change platform/mbi.platform/Window/ChoiceRow.cs, V8 and V9 modules/rebarx/mbi.rebarx.ui/RebarXContent.cs.
Each break replaces one text that occurs exactly once, and prints what it did; it fails if the text is not there once.
None of them leaves the build a warning, which mbi.platform makes an error.

  V1 the label and the line at text-sm 14 again, not v26's 12.5 (#1644 CG-T1, CG-09)
  V2 the line starts under the choices again, not at the label's left (CG-A1)
  V3 a part wider than the line placed whole again, past the row's right edge, not wrapped (round 7, reviewer 2's S1)
  V4 A's choices given B's 8 on each side of their words, not v26's 12 (CG-S4, CG-A5)
  V5 A's first and last choices' words centred on the whole choice again, not on what the edge holds (CG-A5)
  V6 the pieces of a part's words that wrap drawn as a typed value
  V7 a value that does not fit after its words' last piece left there, cut at the row's edge
  V8 the diameter given its unit again: «Ø1200 mm», not mock A's «Ø1200» (CG-09)
  V9 the cage length called «cage length» again, not mock A's «cage» (CG-09)
"""
import sys

sys.stdout.reconfigure(encoding="utf-8")
BS = chr(92)
O_SLASH = '"' + BS + 'u00d8"'

BREAKS = {
    "V1": ("the label and the line at text-sm 14 again",
           "private const float WordsText = 12.5f;",
           "private const float WordsText = 14f;"),
    "V2": ("the line starts under the choices again",
           "int left = inset, x = left, y = bottom + Px(LineGap);",
           "int left = x0, x = left, y = bottom + Px(LineGap);"),
    "V3": ("a part wider than the line placed whole again, past the row's edge",
           "if (x + words + value <= width)",
           "if (x + words + value <= width || words > 0)"),
    "V4": ("A's choices given B's padding",
           "private int PaddingPx => Px(_look == ChoiceRowLook.A ? GroupPadding : ChoicePadding);",
           "private int PaddingPx => Px(_look == ChoiceRowLook.A ? GroupPadding - 4 : ChoicePadding);"),
    "V5": ("A's first and last choices' words centred on the whole choice again",
           "if (grouped) content.Offset(((first ? edge : 0) - (last ? edge : 0)) / 2, 0);",
           "if (grouped) content.Offset(0, 0);"),
    "V6": ("the pieces of wrapped words drawn as a typed value",
           "_placed.Add(new Placed(piece, null,",
           "_placed.Add(new Placed(piece, ValueKind.Typed,"),
    "V7": ("a value that does not fit after its words left there, cut",
           "if (x > left && x + value > width)",
           "if (x > left && x + value > width && value < 0)"),
    "V8": ("the diameter given its unit again",
           "AddLength(runs, " + O_SLASH + ", row, PileTables.Diameter, string.Empty);",
           "AddLength(runs, " + O_SLASH + ", row, PileTables.Diameter, Millimetres);"),
    "V9": ("the cage length called cage length again",
           'AddLength(runs, "cage ", row, PileTables.CageLength, Millimetres);',
           'AddLength(runs, "cage length ", row, PileTables.CageLength, Millimetres);'),
}

if __name__ == "__main__":
    path, name = sys.argv[1], sys.argv[2]
    what, old, new = BREAKS[name]
    text = open(path, "rb").read().decode("utf-8")
    n = text.count(old)
    if n != 1:
        sys.exit("%s: the text to break occurs %d times, not once" % (name, n))
    open(path, "wb").write(text.replace(old, new).encode("utf-8"))
    print("%s made: %s" % (name, what))

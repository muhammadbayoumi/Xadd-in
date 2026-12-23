"""Breaks round 6's stage-4 fix one way, for a break run (1299c, #1299 stage 5 round 6).

Usage: python -I r9_break.py <file> <T1..T10>
T1 to T5 change platform/mbi.platform/Window/ChoiceRow.cs, T6 to T10 modules/rebarx/mbi.rebarx.ui/RebarXContent.cs.
Each break replaces one text that occurs exactly once, and prints what it did; it fails if the text is not there once.

Reviewer 1's N1, a typed value in foreground:
  T1 a typed value drawn in the line's colour again (b8ca0f4c's ColourOf)
  T2 the words before each value drawn as typed values
  T3 the separators drawn as typed values
Reviewer 2's S1, the line says each value's cell words:
  T4 the line says no description
  T5 a description kept on a part with no value
  T6 a blank Cover's description dropped
  T7 a counted Pile count's description dropped
  T8 the Mass per pile's description dropped
  T9 a typed Cover given its fallback's description
The dash as words (N1):
  T10 the dash a typed value again (b8ca0f4c's MassPerPile)
Round 8 (#1299 stage 5 round 8): T2's text lost its «if (words > 0) », which the line's wrap moved inside a test of its
own; it breaks the words placed whole, as before. The pieces of a part's words that wrap are r12_break.py's V6.
"""
import sys

sys.stdout.reconfigure(encoding="utf-8")
BS = chr(92)
DASH = BS + "u2013"

BREAKS = {
    "T1": ("a typed value drawn in the line's colour",
           "return text.IsEmpty ? _values.Foreground : text;",
           "return text.IsEmpty ? _colours.Words : text;"),
    "T2": ("the words before each value drawn as typed values",
           "_placed.Add(new Placed(run.Words, null,",
           "_placed.Add(new Placed(run.Words, ValueKind.Typed,"),
    "T3": ("the separators drawn as typed values",
           "_placed.Add(new Placed(Separator, null,",
           "_placed.Add(new Placed(Separator, ValueKind.Typed,"),
    "T4": ("the line says no description",
           "public override string ToString() => Description == null ? Words + Value : Words + Value + \", \" + Description;",
           "public override string ToString() => Words + Value;"),
    "T5": ("a description kept on a part with no value",
           "if (Description != null && Value.Length == 0)",
           "if (Description != null && Value.Length < 0)"),
    "T6": ("a blank Cover's description dropped",
           "FallbackKind.Inherited, RebarXDerived.CoverDescription);",
           "FallbackKind.Inherited, null);"),
    "T7": ("a counted Pile count's description dropped",
           "counted ? RebarXDerived.PileCountDescription : null",
           "null"),
    "T8": ("the Mass per pile's description dropped",
           "MassPerPileDescription)",
           "null)"),
    "T9": ("a typed Cover given its fallback's description",
           "blank ? fallbackDescription : null",
           "fallbackDescription"),
    "T10": ("the dash a typed value again",
            ": new ChoiceRowRun(words + \"" + DASH + "\");",
            ": new ChoiceRowRun(words, \"" + DASH + "\");"),
}

path, name = sys.argv[1], sys.argv[2]
what, old, new = BREAKS[name]
text = open(path, "rb").read().decode("utf-8")
n = text.count(old)
if n != 1:
    sys.exit("%s: the text to break occurs %d times, not once" % (name, n))
open(path, "wb").write(text.replace(old, new).encode("utf-8"))
print("%s made: %s" % (name, what))

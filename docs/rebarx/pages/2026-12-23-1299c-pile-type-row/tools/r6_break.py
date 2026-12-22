"""Breaks the line's value looks one way, for a break run (1299c, stage 5 round 5's return to stage 4).

Usage: python -I r6_break.py <file> <K1..K6 | L1..L5>
K breaks change platform/mbi.platform/Window/ChoiceRow.cs, L breaks modules/rebarx/mbi.rebarx.ui/RebarXContent.cs.
Each break replaces one text that occurs exactly once, and prints what it did; it fails if the text is not there once.
"""
import sys

BS = chr(92)
DASH = BS + "u2013"
CRLF = "\r\n"

BREAKS = {
    "K1": ("an inherited value drawn as a derived one",
           "kind == null ? ValueKind.Typed : kind == FallbackKind.Derived ? ValueKind.Derived : ValueKind.Inherited;",
           "kind == null ? ValueKind.Typed : ValueKind.Derived;"),
    "K2": ("the mark drawn but not measured",
           "int value = Measure(shown, FontOf(kind));",
           "int value = Measure(run.Value, FontOf(kind));"),
    "K3": ("every piece in the line's colour",
           "return text.IsEmpty ? _colours.Words : text;",
           "return _colours.Words;"),
    "K4": ("the values' looks kept from the first theme",
           "_values = TableEditorColours.For(theme);",
           "_values = _values ?? TableEditorColours.For(theme);"),
    "K5": ("the mark spoken",
           "public override string ToString() => Words + Value;",
           "public override string ToString() => Words + Value + (Kind == FallbackKind.Inherited ? \" \" + ((char)0x2193).ToString() : string.Empty);"),
    "K6": ("a derived value upright",
           "private Font FontOf(ValueKind kind) => _values.LookOf(kind).Italic ? _italic : _words;",
           "private Font FontOf(ValueKind kind) => kind == ValueKind.Inherited ? _italic : _words;"),
    "L1": ("a blank Cover shown as derived",
           CRLF + "                          FallbackKind.Inherited);",
           CRLF + "                          FallbackKind.Derived);"),
    "L2": ("a blank Pile count shown as typed",
           "counted ? FallbackKind.Derived : (FallbackKind?)null",
           "(FallbackKind?)null"),
    "L3": ("the mass per pile shown as typed",
           "+ \" kg\", FallbackKind.Derived)",
           "+ \" kg\")"),
    "L4": ("the dash shown as derived",
           ": new ChoiceRowRun(words, \"" + DASH + "\");",
           ": new ChoiceRowRun(words, \"" + DASH + "\", FallbackKind.Derived);"),
    "L5": ("the count Piles counts shown over a typed one",
           "bool counted = IsBlank(typed);",
           "bool counted = IsBlank(typed) || !IsBlank(RebarXDerived.TypeCount(SnapshotOf(RebarXTables.Piles))(row[TypeHeader(PileTables.Type)]));"),
}

path, name = sys.argv[1], sys.argv[2]
what, old, new = BREAKS[name]
text = open(path, "rb").read().decode("utf-8")
n = text.count(old)
if n != 1:
    sys.exit("%s: the text to break occurs %d times, not once" % (name, n))
open(path, "wb").write(text.replace(old, new).encode("utf-8"))
print("%s made: %s" % (name, what))

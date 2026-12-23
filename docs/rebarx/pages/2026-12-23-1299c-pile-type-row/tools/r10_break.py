"""Breaks the row's marks one way, as the merge of main 4f2c125b (#1654) left them, for a break run (1299c, #1299 stage 5
round 7).

Usage: python -I r10_break.py <RebarXContent.cs> <R1..R3>
Each break replaces one text that occurs exactly once, and prints what it did; it fails if the text is not there once.

The row marks the types the Drawing tab leaves out, worked out from the content's one read (RebarXResults.ReadOf):
  R1 the row marks no type the tab leaves out
  R2 the row keeps the marks of the first read it worked out, through every change after it
  R3 the row marks the types of a read the Drawing tab draws nothing from (a table refused, RebarXRead.Complete false)
"""
import sys

sys.stdout.reconfigure(encoding="utf-8")

BREAKS = {
    "R1": ("the row marks no type the tab leaves out",
           "new ChoiceRowItem(t, leftOut == null ? null : NotDrawn(t, leftOut))",
           "new ChoiceRowItem(t, null)"),
    "R2": ("the row keeps the marks of the first read it worked out",
           "if (ReferenceEquals(read, _leftOutOf)) return _leftOut;",
           "if (_leftOutOf != null) return _leftOut;"),
    "R3": ("the row marks the types of a read the Drawing tab draws nothing from",
           "if (read == null || !read.Complete) return null;",
           "if (read == null) return null;"),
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

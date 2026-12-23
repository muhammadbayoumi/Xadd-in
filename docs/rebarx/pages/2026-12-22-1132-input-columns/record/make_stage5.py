"""Writes stage5.md, the page's review section: round 1 named, its dispositions, and each later round word for word."""
import io
import pathlib
import sys

here = pathlib.Path(__file__).resolve().parent
rounds = sys.argv[1:]  # e.g. review-r2.md:<id> dispositions-r2.md:<id> review-r3.md:<id>, in order
parts = ["## #1132 step 3, stage 5: the review",
         "",
         "**Round 1** (-7958190804): two must fix and thirteen should fix. Its findings and what the session did with each "
         "are below, word for word as -7958658008 records them; the review itself is on #1132.",
         "",
         io.open(here / "dispositions-r1.md", encoding="utf-8").read().strip()]
for spec in rounds:
    name, _, cid = spec.partition(":")
    text = io.open(here / name, encoding="utf-8").read().strip()
    stem = name.replace(".md", "")
    label = ("Round " + stem[len("review-r"):] if stem.startswith("review-r")
             else "What was done with round %s's findings" % stem[len("dispositions-r"):])
    parts += ["", "**%s** (%s), word for word:" % (label, cid or "this page"), "", text]
io.open(here / "stage5.md", "w", encoding="utf-8", newline="").write("\n".join(parts) + "\n")
print("stage5.md:", sum(len(p) for p in parts), "characters")

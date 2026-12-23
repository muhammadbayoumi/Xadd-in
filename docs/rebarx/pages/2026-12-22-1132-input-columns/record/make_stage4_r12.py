"""Round 12's sheet: stage4-r11.md after round 12's review. The mock and its code are unchanged, so round 11's cites,
found by their text at the head, stand; this maker checks the worktree is still at <head>.

    python -I make_stage4_r12.py <worktree> <head> <review-r12 id> <dispositions-r12 id>
"""
import io
import pathlib
import subprocess
import sys

worktree, head, r12, d12 = sys.argv[1:5]
here = pathlib.Path(__file__).resolve().parent
s = io.open(here / "stage4-r11.md", encoding="utf-8").read()
if subprocess.run(["git", "-C", worktree, "rev-parse", "--short=8", "HEAD"], capture_output=True,
                  text=True).stdout.strip() != head:
    raise SystemExit("the worktree is not at " + head)

EDITS = [
    ("## #1132 step 3, stage 4 again: the mock-up after round 11, with the check against v26 and Q3 for the zone tables",
     "## #1132 step 3, stage 4 again: the mock-up after round 12"),
    ("Four grid gaps that no record held are filed on #1289 (-7974525279).",
     "Four grid gaps that no issue held are filed on #1289 (-7974525279); #1644's checklist asks the owner about three "
     "of them, and about the row height again."),
    ("- **Round 11 changes** (the page, and round 11's optional findings):\n",
     "- **Round 12 changes** (round 12's review, -%s: no must fix, one should fix and three optional, answered in -%s):\n"
     "  - Long values names what \"better\" rests on, row 24's sources, and marks the weighing as the session's own "
     "(R12-1).\n"
     "  - The checklist sentence says it was this page that had said #1377 holds the grids' look (R12-2).\n"
     "  - The grids' look names #1644's open questions on the ground, the type size, the header's type and the row "
     "height; #1289 and #1644's pointer carry dated notes (R12-3).\n"
     "  - Q3's zone tables give #1658's reading where no type is chosen, with its numbers; A gives a zone two copies, as "
     "a type; B's reason is the filled Type and No.; the builder names the session's own reading (R12-4).\n"
     "- **Round 11 changes** (the page, and round 11's optional findings):\n" % (r12, d12)),
    ("**Next:** stage 5's twelfth round, a new independent reviewer, on round 11's change: the page's check against "
     "v26, Q3 for the zone tables, and round 11's answers.",
     "**Next:** stage 5's thirteenth round, a new independent reviewer, on round 12's change."),
]
for old, new in EDITS:
    if s.count(old) != 1:
        raise SystemExit("not once: " + old[:100])
    s = s.replace(old, new)

i = s.index("This is mbi-design's stage 4, drawn again after")
j = s.index("\n", i)
s = s[:i] + (
    "This is mbi-design's stage 4, drawn again after stage 5's twelfth round (-%s: no must fix, one should fix and "
    "three optional, answered in -%s). Round 11 followed stage 5's eleventh round (-7975160843, answered in "
    "-7975258874), the check against RebarX UI quality's v26 checklist (#1644 -7973478070; #1132 -7974516739) and the "
    "coordinator's word on the zone tables (#1658 -7974463452). The earlier rounds' reviews are -7958190804, "
    "-7961105501, -7963381028, -7965342838, -7968035777, -7969841129, -7971248995, -7972543149, -7973125756 and "
    "-7974162867, with their dispositions -7958658008, -7961218563, -7964026691, -7966465997, -7968717133, "
    "-7969940328, -7971276235, -7972702364, -7973127462 and -7974170255. Stages 1 to 3 are -7955014568. Stage 4's "
    "earlier drawings are -7956352109, -7959289881, -7961738822, -7964027656, -7966497959, -7968733231, -7969992619, "
    "-7971294513, -7972711836, -7974188828 and -7975283389." % (r12, d12)) + s[j:]
io.open(here / "stage4-r12.md", "w", encoding="utf-8", newline="").write(s)
print("stage4-r12.md:", len(s), "characters")

"""Writes stage4-r9.md from stage4-r8.md: stage 4 after round 8's review (-7972543149) and the coordinator's paste
ruling (-7971711132).

    python -I make_stage4_r9.py <worktree> <head> <dispositions-r8 id> <main> <runs line> <pictures clause>

Every line number is found by its text at <head>.
"""
import io
import pathlib
import subprocess
import sys

worktree, head, d8, main, runs, pictures = sys.argv[1:7]
here = pathlib.Path(__file__).resolve().parent
s = io.open(here / "stage4-r8.md", encoding="utf-8").read()
if subprocess.run(["git", "-C", worktree, "rev-parse", "--short=8", "HEAD"], capture_output=True, text=True).stdout.strip() != head:
    raise SystemExit("the worktree is not at " + head)


def at(path, text):
    lines = subprocess.run(["git", "-C", worktree, "show", "%s:%s" % (head, path)], capture_output=True, text=True,
                           encoding="utf-8").stdout.splitlines()
    found = [i + 1 for i, l in enumerate(lines) if text in l]
    if len(found) != 1:
        raise SystemExit("%s: %r found %d times" % (path, text, len(found)))
    return found[0]


GS = "tools/gallery/RebarXScenarios.cs"
types_at = at(GS, 'yield return Make1132(name + "-1132-pile-types", ')
test_at = at("modules/rebarx/mbi.rebarx.ui/PileInput.cs", "Option<TestPile>(PileTables.Types, PileTables.TestPile, cell) == TestPile.Yes")

EDITS = [
    ("## #1132 step 3, stage 4 again: the mock-up after round 7's review and the coordinator's ruling on Pile types",
     "## #1132 step 3, stage 4 again: the mock-up after round 8's review and the coordinator's paste ruling"),
    ("drawn again after stage 5's seventh round (-7971248995) and the coordinator's ruling on Pile types' order "
     "(-7970605970). Round 7's dispositions are -7971276235.",
     "drawn again after stage 5's eighth round (-7972543149) and the coordinator's ruling on the paste cost "
     "(-7971711132). Round 8's dispositions are -%s." % d8),
    ("-7968035777 and -7969841129, with their dispositions -7958658008, -7961218563, -7964026691, -7966465997, "
     "-7968717133 and -7969940328.",
     "-7968035777, -7969841129 and -7971248995, with their dispositions -7958658008, -7961218563, -7964026691, "
     "-7966465997, -7968717133, -7969940328 and -7971276235."),
    ("-7966497959, -7968733231 and -7969992619.", "-7966497959, -7968733231, -7969992619 and -7971294513."),
    ("**The mock: `mock/1132-step3-columns` at `0e8f6afc`.** It never merges. It holds today's main, `4f2c125b`, and "
     "with it #1607's columns. Main merged #1607 as `11ae363e`, reverted it as `8e3f7bae` when its tests failed on main, "
     "and reapplied it as #1654 (`4f2c125b`).",
     "**The mock: `mock/1132-step3-columns` at `%s`.** It never merges. It holds today's main, `%s`, and with it "
     "#1607's columns. Main merged #1607 as `11ae363e`, reverted it as `8e3f7bae` when main's run crashed in "
     "Platform.Tests' x86 test host (#1622's flake), and reapplied it as #1654 (`4f2c125b`)." % (head, main)),
    ("- #1607, merged as `11ae363e` and reverted as `8e3f7bae`, #1653 (#1557's title block page), and #1654, #1607 "
     "reapplied, in round 8.",
     "- #1607, merged as `11ae363e` and reverted as `8e3f7bae`, #1653 (#1557's title block page), and #1654, #1607 "
     "reapplied, in round 8.\n"
     "- #1597 (#1521 part 2, the sections sheet wired in), merged as `fc858ea8`, reverted and reapplied as #1668, and "
     "#1662 (RebarX's progress page), in round 9. They change the drawing sheets and the Drawing tab, which no captured "
     "page draws."),
    ("Line numbers are the mock's at `0e8f6afc`, unless a line names another commit.",
     "Line numbers are the mock's at `%s`, unless a line names another commit." % head),
    ("Round 7 changed five of them, all of Piles, and round 8 the seven of Pile types; each changed image was looked at "
     "again.",
     "Round 7 changed five of them, all of Piles, round 8 the seven of Pile types, and round 9 %s; each changed image "
     "was looked at again." % pictures),
    ("#1607's results follow Pile count: P1 to P3 show their masses; P4, made with only a diameter and a cage length, "
     "shows the dash for both and «3 errors» in Checks. |",
     "#1607's results follow Pile count: P1 to P3 show their masses; P4, made with only a diameter and a cage length, "
     "shows the dash for both and «3 errors» in Checks. At 600 × 400 the table opens as the window does: CSL tube "
     "count is cut and Test pile is out of view, to the right of the results (R8-1). |"),
    ("Checks shows «1 error» on P1 and P2 and «4 errors» on P4 and P5. P1, P4 and P5, whose diameters are refused, "
     "blank or too large, show the dash for their masses; P2 and P3 show theirs (#1607). |",
     "Checks shows «1 error» on P1 and P2 and «4 errors» on P4 and P5. P3's is blank: the mock passes Test pile to the "
     "core as Yes or No (`PileInput.cs:%d`), so the core never sees \"Yse\". The core PR gives the core the option and "
     "V-01 to refuse a value outside it (stage 3, point 1), so there P3 shows «1 error», as P2 does (R8-3). P1, P4 and "
     "P5 show the dash for their masses: P1 for its refused diameter, and P4 and P5, made with only a Diameter and a "
     "Cage length, as `pile-types`' P4 is, which shows the dash with a valid diameter (R8-5). P2 and P3 show theirs "
     "(#1607). |" % test_at),
    ("All four runs are at `413f0f4c`, whose code `0e8f6afc` keeps but for one comment (`RebarXTables.cs:307`): A, B, C "
     "and #1504's before, made by `capture.ps1` beside the page. `measure.py` measured them again: every width, line "
     "count and cut below is round 6's, unchanged. Against round 7's runs, only Pile types' 14 captures changed: its "
     "seven states at both sizes, compared on RGB pixels.",
     "All four runs are at `%s`: A, B, C and #1504's before, made by `capture.ps1` beside the page. `measure.py` "
     "measured them again: every width, line count and cut below is round 6's, unchanged. %s" % (head, runs)),
    ("| 1 | N (owner) |", "| 1 | N (owner; the coordinator's rulings under #1644) |"),
    ("(merged as `11ae363e`, reverted as `8e3f7bae` when main's tests failed, and reapplied as #1654, `4f2c125b`)",
     "(merged as `11ae363e`, reverted as `8e3f7bae` when main's run crashed in Platform.Tests' x86 test host, #1622's "
     "flake, and reapplied as #1654, `4f2c125b`)"),
    ("(`count_piles_rows.py`: 21 in 7 files with #1607 held). #1597 and #1651, if they merge first, add 2 such rows "
     "each, 25 in 8 files.",
     "(`count_piles_rows.py`: 23 in 7 files at `%s`, #1597's two among them; #1651 adds 2 more, 25 in 8 files)." % head),
    ("where the mock adds the CSL count: whichever lands second takes the other's lines.",
     "where the mock adds the CSL count: whichever lands second takes the other's lines.\n"
     "- **#1665** (a draft, #1377 task 3): units in the headers, number headers on the right, and columns that fill "
     "the width, on every grid. It shares `TableEditor.Input.cs`, `RebarXTables.cs` and `RebarXDerived.cs` with the "
     "mock; `git merge-tree` finds no conflict outside `RELEASE_NOTES.md`. Pile types' headers that gain a unit grow, "
     "which pushes the two inputs further out at 600 × 400 (round 8's review counts six before CSL tube count). The "
     "concept section's grids item names it (R8-2)."),
    ("**Next:** stage 5's eighth round, a new independent reviewer, on round 8's change.",
     "**Next:** stage 5's tenth round, a new independent reviewer, on round 9's change and the page's Q3; the ninth "
     "reviews Q3 alone."),
]
for old, new in EDITS:
    if s.count(old) != 1:
        raise SystemExit("not once: " + old[:100])
    s = s.replace(old, new)

# Round 8's block becomes round 9's.
start = s.index("- **Round 8 changes**")
end = s.index("- **Switches:**")
s = s[:start] + (
    "- **Round 9 changes** (round 8's dispositions, and the coordinator's paste ruling):\n"
    "  - **`pile-types`** opens as the window does, unscrolled (`tools/gallery/RebarXScenarios.cs:%d`, R8-1). At 600 × "
    "400, CSL tube count is cut and Test pile is out of view. The other three Pile types states still scroll to Test "
    "pile. v26's comparison, which takes `pile-types`, now sets both tables as they open.\n"
    "  - **Q3, the paste question**, is on the page, right after To confirm (the coordinator's ruling, #1132 "
    "-7971711132; #1658). It is the page's alone: the mock does not change for it.\n"
    "  - **Round 8's review** (-7972543149: no must fix, three should fix, nine optional), answered in -%s.\n"
    "  - The earlier rounds' changes stay: round 8's Pile types order, and round 7's Platform with the levels.\n"
    % (types_at, d8)) + s[end:]
note = s.find("\n*Edited after posting")
if note >= 0:
    s = s[:note].rstrip("\n") + "\n"
io.open(here / "stage4-r9.md", "w", encoding="utf-8", newline="").write(s)
print("stage4-r9.md:", len(s), "characters")

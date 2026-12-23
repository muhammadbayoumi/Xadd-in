"""Writes stage4-r10.md from stage4-r9.md: stage 4 after stage 5's ninth and tenth rounds, and main's #1626.

    python -I make_stage4_r10.py <worktree> <head> <main> <review-r10 id> <dispositions-r10 id> <round 10's own lines>

<round 10's own lines> is a file of markdown bullets, indented two spaces, that name what round 10's dispositions
changed; it goes under "Round 10 changes". Every line number is found by its text at <head>.
"""
import io
import pathlib
import subprocess
import sys

worktree, head, main, r10, d10, own = sys.argv[1:7]
here = pathlib.Path(__file__).resolve().parent
s = io.open(here / "stage4-r9.md", encoding="utf-8").read()
own_lines = io.open(own, encoding="utf-8").read().rstrip("\n") + "\n"
if subprocess.run(["git", "-C", worktree, "rev-parse", "--short=8", "HEAD"], capture_output=True, text=True).stdout.strip() != head:
    raise SystemExit("the worktree is not at " + head)


def at(path, text):
    lines = subprocess.run(["git", "-C", worktree, "show", "%s:%s" % (head, path)], capture_output=True, text=True,
                           encoding="utf-8").stdout.splitlines()
    found = [i + 1 for i, l in enumerate(lines) if text in l]
    if len(found) != 1:
        raise SystemExit("%s: %r found %d times" % (path, text, len(found)))
    return found[0]


types_at = at("tools/gallery/RebarXScenarios.cs", 'yield return Make1132(name + "-1132-pile-types", ')
fallbacks_at = at("modules/rebarx/mbi.rebarx.ui/RebarXDerived.cs", "TypeFallbacks")
box_at = at("platform/mbi.platform/Window/Table/TableRecord.cs", "if (line.Cells[ValueName] is RecordBoxCell) return;")

EDITS = [
    ("## #1132 step 3, stage 4 again: the mock-up after round 8's review and the coordinator's paste ruling",
     "## #1132 step 3, stage 4 again: the mock-up after rounds 9 and 10, with main's #1626"),
    ("drawn again after stage 5's eighth round (-7972543149) and the coordinator's ruling on the paste cost "
     "(-7971711132). Round 8's dispositions are -7972702364.",
     "drawn again after stage 5's ninth and tenth rounds (-7973125756, on Q3, and -%s) and main's #1626, which "
     "changes every Settings picture. Their dispositions are -7973127462 and -%s." % (r10, d10)),
    ("-7969841129 and -7971248995, with their dispositions -7958658008, -7961218563, -7964026691, -7966465997, "
     "-7968717133, -7969940328 and -7971276235.",
     "-7969841129, -7971248995 and -7972543149, with their dispositions -7958658008, -7961218563, -7964026691, "
     "-7966465997, -7968717133, -7969940328, -7971276235 and -7972702364."),
    ("-7969992619 and -7971294513.", "-7969992619, -7971294513 and -7972711836."),
    ("**The mock: `mock/1132-step3-columns` at `614cb499`.** It never merges. It holds today's main, `30e64033`, and "
     "with it #1607's columns.",
     "**The mock: `mock/1132-step3-columns` at `%s`.** It never merges. It holds main `%s`, and with it #1607's "
     "columns and #1626's box. Main has since merged only #1674, a progress page, which touches none of the mock's "
     "files." % (head, main)),
    ("#1662 (RebarX's progress page), in round 9. They change the drawing sheets and the Drawing tab, which no captured "
     "page draws.",
     "#1662 (RebarX's progress page), in round 9. They change the drawing sheets and the Drawing tab, which no captured "
     "page draws.\n"
     "- #1626 (#1556, round as BS 8666 says), merged as `%s`, and #1671 (a progress page), in round 10. #1626 turns "
     "Cut length rounding, a two-choice list in Detailing and fabrication, into Round as the code says, a box after "
     "Bar shape reference in Design and code, ticked by default. So Design and code has one row more and Detailing and "
     "fabrication one fewer, in every Settings picture. The mock merged it with one conflict, in `TableRecord.cs`'s "
     "`EndTyping` (`:%d`): main's early return for a box and the mock's CRLF to LF (round 2, N4) both stay, the "
     "box's return first." % (main, box_at)),
    ("Line numbers are the mock's at `614cb499`, unless a line names another commit.",
     "Line numbers are the mock's at `%s`, unless a line names another commit." % head),
    ("Round 7 changed five of them, all of Piles, round 8 the seven of Pile types, and round 9 the two of `pile-types` "
     "and v26's Pile types comparison; each changed image was looked at again.",
     "Round 7 changed five of them, all of Piles, round 8 the seven of Pile types, round 9 the two of `pile-types` and "
     "v26's Pile types comparison, and round 10 the 51 that draw Settings, #1626's row in each. Each changed image was "
     "looked at again: round 10's on contact sheets, and #1626's row at full size."),
    ("All four runs are at `614cb499`: A, B, C and #1504's before, made by `capture.ps1` beside the page. "
     "`measure.py` measured them again: every width, line count and cut below is round 6's, unchanged. Against round "
     "8's runs, only `pile-types`' two captures at 600 × 400 changed, compared on RGB pixels; main's merges since "
     "round 8 changed none.",
     "All four runs are at `%s`: A, B, C and #1504's before, made by `capture.ps1` beside the page. `measure.py` "
     "measured them again: every width and line count below is round 6's, unchanged, and the cut Sources below are "
     "#1626's. Against round 9's runs, compared on RGB pixels, only the Settings captures changed: 53 of A's 118, 10 "
     "of B's 20, 12 of C's 20 and 12 of the 16 before #1504. No Pile types, Piles or Pile caps capture changed. The "
     "model the runs dump changed only in #1626's row." % head),
    ("From the top of Design and code, A and C cut 1 of 17 rows in view at 1100 and 5 of 9 at 600; at the new rows, "
     "0 of 16 and 0 of 10.",
     "From the top of Design and code, A and C cut 2 of 17 rows in view at 1100 and 5 of 9 at 600; at the new rows, "
     "0 of 16 and 0 of 10. One of them, at both sizes, is #1626's Round as the code says, whose Source is longer than "
     "either size; its tooltip shows it whole."),
    ("(`count_piles_rows.py`: 23 in 7 files at `614cb499`, #1597's two among them; #1651 adds 2 more, 25 in 8 files).",
     "(`count_piles_rows.py`: 23 in 7 files at `%s`, #1597's two among them; #1651 adds 2 more, 25 in 8 files)." % head),
    ("It shares `RebarXDerived.cs` and rewrites `TypeFallbacks` (`RebarXDerived.cs:56`), where the mock adds the CSL "
     "count: whichever lands second takes the other's lines.",
     "It shares `RebarXDerived.cs` and `tools/gallery/RebarXScenarios.cs`, and `git merge-tree` finds a conflict in "
     "each. It rewrites `TypeFallbacks` (`RebarXDerived.cs:%d`), where the mock adds the CSL count: whichever lands "
     "second takes the other's lines." % fallbacks_at),
    ("`git merge-tree` finds no conflict outside `RELEASE_NOTES.md`.", "`git merge-tree` finds no conflict."),
    ("**Next:** stage 5's tenth round, a new independent reviewer, on round 9's change and the page's Q3; the ninth "
     "reviews Q3 alone.",
     "**Next:** stage 5's eleventh round, a new independent reviewer, on round 10's change."),
]
for old, new in EDITS:
    if s.count(old) != 1:
        raise SystemExit("not once: " + old[:100])
    s = s.replace(old, new)

# #1626's collision line: merged now.
start = s.index("- **#1626** (open, a draft)")
end = s.index("\n", start)
s = s[:start] + (
    "- **#1626** merged as `%s` (#1556), and the mock holds it (above). The UI PR fits its rows and its `FitColumns` "
    "to #1626's record, as the mock's pictures now show them." % main) + s[end:]

# Round 9's block becomes round 10's.
start = s.index("- **Round 9 changes**")
end = s.index("- **Switches:**")
s = s[:start] + (
    "- **Round 10 changes** (main's #1626, and the dispositions of rounds 9 and 10):\n"
    "  - **#1626 drawn.** The mock merged main (`%s`), and every state was captured again. Each Settings state shows "
    "#1626's row; nothing of #1132's moved.\n"
    "  - **Round 9's review** (-7973125756: Q3 alone; no must fix, five should fix, seven optional), answered in "
    "-7973127462. Q3 cites #147's row 28 as the record has it, says why Pile types' order is not asked, gives each "
    "option its counts, and names the zone tables and #1664.\n"
    "  - **Round 10's review** (-%s), answered in -%s:\n%s"
    "  - The earlier rounds' changes stay: round 9's `pile-types` as it opens (`tools/gallery/RebarXScenarios.cs:%d`) "
    "and Q3, round 8's Pile types order, and round 7's Platform with the levels.\n"
    % (head, r10, d10, own_lines, types_at)) + s[end:]
io.open(here / "stage4-r10.md", "w", encoding="utf-8", newline="").write(s)
print("stage4-r10.md:", len(s), "characters")

"""Writes stage4-r8.md, stage 4's sheet drawn again after round 7's review and the coordinator's ruling on Pile types'
order, from stage4-r7.md.

    python -I make_stage4_r8.py <worktree> <head> <review-r7-id> <dispositions-r7-id> <r7-lines.md>

Every line number it writes is found in the worktree's files by the text of that line, so none is typed. r7-lines.md
holds the Round 8 block's lines for round 7's dispositions, each starting "  - ".
"""
import pathlib
import subprocess
import sys

worktree, head, review, disp, r7_lines = sys.argv[1:6]
record = pathlib.Path(__file__).parent
RT = "modules/rebarx/mbi.rebarx.ui/RebarXTables.cs"
GS = "tools/gallery/RebarXScenarios.cs"


def lines_of(path):
    return (pathlib.Path(worktree) / path).read_text(encoding="utf-8-sig").splitlines()


def at(path, anchor):
    hits = [i + 1 for i, line in enumerate(lines_of(path)) if anchor in line]
    assert len(hits) == 1, (path, anchor, hits)
    return hits[0]


def git(*args):
    return subprocess.run(["git", "-C", worktree] + list(args), capture_output=True, text=True, check=True).stdout.strip()


assert git("rev-parse", "--short=8", "HEAD") == head, "the worktree is not at the head named"
subprocess.run(["git", "-C", worktree, "merge-base", "--is-ancestor", "86b5a718", head], check=True)
line = {
    "csl": at(RT, "Number(PileTables.CslTubes, required: false),        // MOCK (#1132 step 3)"),
    "test": at(RT, "Option<TestPile>(PileTables.TestPile),               // MOCK (#1132 step 3)"),
    "old_scroll": at(GS, "yield return Make1132(name + \"-1132-old-pile-types\""),
    "types_scroll": at(GS, "yield return Make1132(name + \"-1132-pile-types\", () => Open1132(theme, typesRows: Types1132())"),
    "problems_scroll": at(GS, "yield return Make1132(name + \"-1132-pile-types-problems\""),
    "fallbacks": at("modules/rebarx/mbi.rebarx.ui/RebarXDerived.cs", "internal static IReadOnlyList<BlankFallback> TypeFallbacks("),
}
assert line["csl"] + 1 == line["test"]
s = (record / "stage4-r7.md").read_text(encoding="utf-8")


def swap(old, new):
    global s
    assert s.count(old) == 1, ("not found once", old[:90])
    s = s.replace(old, new)


def swap_line(start, new):
    """Replaces the one line that starts with `start`."""
    global s
    lines = s.split("\n")
    hits = [k for k, l in enumerate(lines) if l.startswith(start)]
    assert len(hits) == 1, ("line not found once", start[:60], hits)
    lines[hits[0]] = new
    s = "\n".join(lines)


def swap_block(start, end, new):
    """Replaces the lines from the one that starts with `start` up to, not including, the one that starts with `end`."""
    global s
    lines = s.split("\n")
    i = next(k for k, l in enumerate(lines) if l.startswith(start))
    j = next(k for k, l in enumerate(lines) if k > i and l.startswith(end))
    lines[i:j] = new.split("\n")
    s = "\n".join(lines)


swap("## #1132 step 3, stage 4 again: the mock-up after round 6's review",
     "## #1132 step 3, stage 4 again: the mock-up after round 7's review and the coordinator's ruling on Pile types")
swap_line("This is mbi-design's stage 4, drawn again after stage 5's sixth round",
          "This is mbi-design's stage 4, drawn again after stage 5's seventh round (-%s) and the coordinator's ruling on "
          "Pile types' order (-7970605970). Round 7's dispositions are -%s. The earlier rounds' reviews are -7958190804, "
          "-7961105501, -7963381028, -7965342838, -7968035777 and -7969841129, with their dispositions -7958658008, "
          "-7961218563, -7964026691, -7966465997, -7968717133 and -7969940328. Stages 1 to 3 are -7955014568. Stage 4's "
          "earlier drawings are -7956352109, -7959289881, -7961738822, -7964027656, -7966497959, -7968733231 and "
          "-7969992619." % (review, disp))
swap("**The mock: `mock/1132-step3-columns` at `9952c953`.** It never merges. It holds today's main, `ee298ae9`, merged "
     "in this round as `9952c953`; last round merged `0e05b212` as `e5b61b50`.",
     "**The mock: `mock/1132-step3-columns` at `%s`.** It never merges. It holds today's main, `ff542c42`, and #1607's "
     "columns. Main merged #1607 as `11ae363e` and reverted it as `8e3f7bae` when its tests failed on main; the mock "
     "reverts that revert (`987809a9`), as #1378 part 2's new PR will. Its #1607 code is the code main merged: "
     "#1607's head `86b5a718`, merged in as `9f3293a9`." % head)
swap("merged this round. None touches the mock's files, and no captured page draws the Drawing tab.",
     "merged in round 7. None touches the mock's files, and no captured page draws the Drawing tab.\n"
     "- #1607, merged as `11ae363e` and reverted as `8e3f7bae`, and #1653 (#1557's title block page), in round 8.")
swap("Line numbers are the mock's at `9952c953`, unless a line names another commit.",
     "Line numbers are the mock's at `%s`, unless a line names another commit." % head)
r7 = pathlib.Path(r7_lines).read_text(encoding="utf-8").strip("\n")
swap_block("- **Round 7 changes**", "- **Switches:**", "\n".join([
    "- **Round 8 changes** (the coordinator's ruling on Pile types, and round 7's dispositions):",
    "  - **Pile types' order.** The coordinator ruled that Pile types' results sit right after Pile count, and that a "
    "new input with no place in concept v26 goes after Checks, as v26 draws #344's later inputs (#1132 -7970605970, word "
    "for word). The mock holds #1607 to draw it: Mass per pile, Mass and Checks follow Pile count, and CSL tube count and "
    "Test pile follow Bottom cover, after Checks. The mock's own files did not move for it: the two inputs were already "
    "the table's last typed columns (`RebarXTables.cs:%d-%d`), and #1607 shares no file with the mock."
    % (line["csl"], line["test"]),
    "  - **`old-pile-types`** scrolls to Test pile (`tools/gallery/RebarXScenarios.cs:%d`), as `pile-types` (`:%d`) and "
    "`pile-types-problems` (`:%d`) do. With the three results before them, its 600 × 400 picture cut CSL tube count and "
    "hid Test pile." % (line["old_scroll"], line["types_scroll"], line["problems_scroll"]),
    r7,
    "  - The earlier rounds' changes stay, round 7's Platform with the levels among them.",
]))
swap("P4 is made for this state, to show the rule above its minimum. |",
     "P4 is made for this state, to show the rule above its minimum. #1607's results follow Pile count: P1 to P3 show "
     "their masses; P4, made with only a diameter and a cage length, shows the dash for both and «3 errors» in Checks. |")
swap("P4's Diameter is blank and P5's is 12000 mm, above V-01's 10000: neither shows a count. |",
     "P4's Diameter is blank and P5's is 12000 mm, above V-01's 10000: neither shows a count. Checks shows «1 error» on "
     "P1 and P2 and «4 errors» on P4 and P5. P1, P4 and P5, whose diameters are refused, blank or too large, show the "
     "dash for their masses; P2 and P3 show theirs (#1607). |")
swap("Round 7 changed five of them, all of Piles, and each of the five was looked at again.",
     "Round 7 changed five of them, all of Piles, and round 8 the seven of Pile types; each changed image was looked at "
     "again.")
swap_line("All four runs are at `9952c953`:",
          "All four runs are at `413f0f4c`, whose code `%s` keeps but for one comment (`RebarXTables.cs:307`): A, B, C "
          "and #1504's before, made by `capture.ps1` beside the page. `measure.py` "
          "measured them again: every width, line count and cut below is round 6's, unchanged. Against round 7's runs, "
          "only Pile types' 14 captures changed: its seven states at both sizes, compared on RGB pixels." % head)
swap("as concept v26 keeps them: the coordinator's ruling under the owner's rule (#1644; #1132 -7969869990) |",
     "as concept v26 keeps them: the coordinator's ruling under the owner's rule (#1644; #1132 -7969869990). Pile types' "
     "two inputs after Checks, with #1607's results right after Pile count: the coordinator's ruling (#1132 "
     "-7970605970) |")
swap_line("- **#1607** (open, waits on #1644):",
          "- **#1607** (merged as `11ae363e`, then reverted as `8e3f7bae` when main's tests failed; #1378 part 2 comes "
          "back as a new PR): Pile types' results, Mass per pile, Mass and Checks, right "
          "after Pile count, and the zone tables' results after their last column. The mock holds it, merged in as "
          "`9f3293a9`, and shares no file with it. The UI PR keeps CSL tube count and Test pile after Bottom cover, so "
          "after Checks, by the coordinator's ruling (-7970605970). #1607 also changes `DrawingTabTests.cs` and "
          "`PageBodyTests.cs`, two of the files where the UI PR puts Platform's blank: the UI PR comes after it, and "
          "counts the rows again on the main it is built on (`count_piles_rows.py`: 21 in 7 files with #1607 held). "
          "#1597 and #1651, if they merge first, add 2 such rows each, 25 in 8 files.\n"
          "- **#1651** (a draft): Cage's pile-type row (#1299 part c). It shares `RebarXDerived.cs` and rewrites "
          "`TypeFallbacks` (`RebarXDerived.cs:%d`), where the mock adds the CSL count: whichever lands second takes "
          "the other's lines." % line["fallbacks"])
swap("**Next:** stage 5's seventh round, a new independent reviewer.",
     "**Next:** stage 5's eighth round, a new independent reviewer, on round 8's change.")
i = s.index("\n\n*Edited after posting, the same night:")
s = s[:i].rstrip("\n") + "\n"
(record / "stage4-r8.md").write_text(s, encoding="utf-8", newline="\n")
print("stage4-r8.md:", len(s), "characters")

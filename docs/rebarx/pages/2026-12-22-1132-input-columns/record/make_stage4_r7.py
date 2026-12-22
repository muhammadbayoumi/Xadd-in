"""Writes stage4-r7.md, stage 4's sheet drawn again after round 6's review, from stage4-r6.md.

    python -I make_stage4_r7.py <worktree> <head> <main> <review-id> <dispositions-id> <measure-r6.json> <measure-r7.json>

Every line number it writes is found in the worktree's files by the text of that line, so none is typed. Round 7 moved
no width, line or cut: the two measure files must hold the same numbers, so round 6's measured lines stand.
"""
import io
import json
import pathlib
import subprocess
import sys

worktree, head, main, review, disp, m6, m7 = sys.argv[1:8]
record = pathlib.Path(__file__).parent
TR = "platform/mbi.platform/Window/Table/TableRecord.cs"
RT = "modules/rebarx/mbi.rebarx.ui/RebarXTables.cs"
RD = "modules/rebarx/mbi.rebarx.ui/RebarXDerived.cs"
IN = "modules/rebarx/mbi.rebarx.core/Inputs.cs"
GS = "tools/gallery/RebarXScenarios.cs"
TS = "tools/gallery/TableEditorSamples.cs"
PI = "modules/rebarx/mbi.rebarx.ui/PileInput.cs"


def lines_of(path):
    return io.open(pathlib.Path(worktree) / path, encoding="utf-8-sig").read().splitlines()


def at(path, anchor):
    hits = [i + 1 for i, line in enumerate(lines_of(path)) if anchor in line]
    assert len(hits) == 1, (path, anchor, hits)
    return hits[0]


def git(*args):
    return subprocess.run(["git", "-C", worktree] + list(args), capture_output=True, text=True, check=True).stdout.strip()


assert git("rev-parse", "--short=8", "HEAD") == head, "the worktree is not at the head named"
subprocess.run(["git", "-C", worktree, "merge-base", "--is-ancestor", main, head], check=True)
assert json.loads(pathlib.Path(m6).read_text(encoding="utf-8")) == json.loads(pathlib.Path(m7).read_text(encoding="utf-8")), \
    "round 7 moved a measured number"

line = {
    "pasted": at(TR, "internal static string Pasted(string clipboard, bool lines)"),
    "paste_note": at(TR, "// MOCK (#1132 stage 5 round 5, R5-4; round 6, R6-5): any paste read that works clears a refusal"),
    "inputs_first": at(IN, "// #1132's inputs (#1488). Each number is held as given, NaN when blank;"),
    "inputs_last": at(IN, "public double VerticalityToleranceOrDefault => OrDefault(VerticalityTolerance,"),
    "cutoff": at(RT, "Number(PileTables.CutOff, required: false, format: Level),"),
    "toe": at(RT, "Number(PileTables.Toe, required: false, format: Level),"),
    "platform": at(RT, "Number(PileTables.Platform, required: false, format: Level),"),
    "onkeyplan": at(RT, "Option<OnKeyPlan>(PileTables.OnKeyPlan),"),
    "sentence": at(RT, "+ \" Its \" + Header(PileTables.Platform) + \" is the working platform's level; a blank one, none.\""),
    "sample": at(TS, "IndexOf(PileTables.Platform)] = N(platform.Value);"),
    "m_blank": at(GS, "A blank option: its first choice, in italics, with its"),
    "m_headers": at(GS, "CSL tube count's header; Test pile's beside it"),
    "m_derived": at(GS, "A blank CSL tube count: the rule's count for"),
    "derived_summary": at(RD, "Pile count and CSL tube count."),
    "read_first": at(PI, "Optional(cell(PileTables.X)), Optional(cell(PileTables.Y)), Optional(cell(PileTables.CutOff))"),
    "read_last": at(PI, "Optional(cell(PileTables.Platform)))),"),
}
assert line["cutoff"] + 1 == line["toe"] and line["toe"] + 2 == line["platform"] and line["platform"] + 1 == line["onkeyplan"]

s = (record / "stage4-r6.md").read_text(encoding="utf-8")


def swap(old, new):
    global s
    assert s.count(old) == 1, ("not found once", old[:90])
    s = s.replace(old, new)


def swap_block(start, end, new):
    """Replaces the lines from the one that starts with `start` up to, not including, the one that starts with `end`."""
    global s
    lines = s.split("\n")
    i = next(k for k, l in enumerate(lines) if l.startswith(start))
    j = next(k for k, l in enumerate(lines) if k > i and l.startswith(end))
    lines[i:j] = new.split("\n")
    s = "\n".join(lines)


swap("## #1132 step 3, stage 4 again: the mock-up after round 5's review",
     "## #1132 step 3, stage 4 again: the mock-up after round 6's review")
swap("This is mbi-design's stage 4, drawn again after stage 5's fifth round (-7968035777). Its dispositions are -7968717133. "
     "The earlier rounds' reviews are -7958190804, -7961105501, -7963381028 and -7965342838, with their dispositions "
     "-7958658008, -7961218563, -7964026691 and -7966465997. Stages 1 to 3 are -7955014568. Stage 4's earlier drawings are "
     "-7956352109, -7959289881, -7961738822, -7964027656 and -7966497959.",
     "This is mbi-design's stage 4, drawn again after stage 5's sixth round (-%s), which found no must fix and no should "
     "fix. Its dispositions are -%s. The earlier rounds' reviews are -7958190804, -7961105501, -7963381028, -7965342838 "
     "and -7968035777, with their dispositions -7958658008, -7961218563, -7964026691, -7966465997 and -7968717133. Stages "
     "1 to 3 are -7955014568. Stage 4's earlier drawings are -7956352109, -7959289881, -7961738822, -7964027656, "
     "-7966497959 and -7968733231." % (review, disp))
swap("**The mock: `mock/1132-step3-columns` at `e5b61b50`.** It never merges. It holds today's main, `0e05b212`, merged in "
     "twice this round: `85eb62cd` as `da3735ef`, then `0e05b212` as `e5b61b50`.",
     "**The mock: `mock/1132-step3-columns` at `%s`.** It never merges. It holds today's main, `%s`, merged in this "
     "round as `%s`; last round merged `0e05b212` as `e5b61b50`." % (head, main, head))
swap("- #1546 and #1585, sheet 2's drawings; #1588, the dialogs' card; documentation pages (#1601).",
     "- #1546 and #1585, sheet 2's drawings; #1588, the dialogs' card; documentation pages (#1601).\n"
     "- #1606 (#788's schedule page), #1620 (#1521 part 1, sheet 2's sections sheet) and #1605 (#1574, the Drawing "
     "tab's first press), merged this round. None touches the mock's files, and no captured page draws the Drawing tab.")
swap("Line numbers are the mock's at `e5b61b50`, unless a line names another commit.",
     "Line numbers are the mock's at `%s`, unless a line names another commit." % head)
swap_block("- **Round 6 changes**", "- **Switches:**", "\n".join([
    "- **Round 7 changes** (round 6's dispositions, and the coordinator's ruling):",
    "  - **Platform** goes with the levels, after Toe (`RebarXTables.cs:%d`), as concept v26 keeps them. This is the "
    "coordinator's ruling under the owner's rule (#1644; #1132 -7969869990, word for word), which RebarX UI quality's read "
    "recommends too (-7969736447). Its sentence in the Piles line moves to its column's place (`:%d`), and the gallery's "
    "sample rows put it there (`tools/gallery/TableEditorSamples.cs:%d`). The code reads Piles by name "
    "(`PileInput.cs:%d-%d`), so no reader moves; 21 rows in 7 UI test files write Piles rows by position past Toe and "
    "take a blank in its place in the UI PR, the example table's row (`tests/RebarX.UI.Tests/Fixtures.cs:167`) among them." % (line["platform"], line["sentence"], line["sample"], line["read_first"], line["read_last"]),
    "  - **R6-1:** marker 2 says derived (`tools/gallery/RebarXScenarios.cs:%d`); `RebarXDerived.cs:%d-%d` names the CSL "
    "count among the values worked out." % (line["m_derived"], line["derived_summary"] - 1, line["derived_summary"]),
    "  - **R6-2:** Q1 B's cost counts the Sources these pictures draw (the page).",
    "  - **R6-3:** #1607 is among the collisions below.",
    "  - **R6-4:** row 5 cites the lines `Inputs.cs` holds now.",
    "  - **R6-5:** marker 1 names both headers (`RebarXScenarios.cs:%d`); the blank option's marker names its \u2193 "
    "(`:%d`); the record's paste comment says how it differs from the grid's (`TableRecord.cs:%d-%d`)."
    % (line["m_headers"], line["m_blank"], line["paste_note"], line["paste_note"] + 2),
    "  - The earlier rounds' changes stay, round 6's R5-1 to R5-7 among them.",
]))
swap("(`TableRecord.cs:981`)", "(`TableRecord.cs:%d`)" % line["pasted"])
swap("| `piles` | Platform comes after Cap: 0.50 on A-01 to A-03, blank on B-01 and B-02. |",
     "| `piles` | Platform comes after Toe, with the levels: 0.50 on A-01 to A-03, blank on B-01 and B-02. |")
swap("There were 174 captures, each one settled, composed into 83 images, and each image was looked at once.",
     "There were 174 captures, each one settled, composed into 83 images, and each image was looked at once. Round 7 "
     "changed five of them, all of Piles, and each of the five was looked at again.")
swap("All four runs are at `e5b61b50`, after the merge of main: A, B, C and #1504's before, made by `capture.ps1` beside the "
     "page. Round 5's other folders, `cap5-1132-Bdesign` and `-Cdesign` (B's and C's blank Design and code) and `-Btop`, "
     "were made to check a claim and are not on this page.",
     "All four runs are at `%s`: A, B, C and #1504's before, made by `capture.ps1` beside the page. `measure.py` measured "
     "them again: every width, line count and cut below is round 6's, unchanged. They equal round 7's own runs at "
     "`57ed668a`, before main's merge, pixel for pixel." % head)
swap("| marked-pile-types | 1 | The two new columns' headers | 1 to 3 | N (owner); S |",
     "| marked-pile-types | 1 | CSL tube count's header; Test pile's beside it | 1 to 3 | N (owner); S |")
swap("| marked-piles | 1 | Platform, after Cap | 1, 20 | N (owner) |",
     "| marked-piles | 1 | Platform, with the levels, after Toe | 1, 20 | N (owner) |")
swap("| 1 | N (owner) | #310 answer 4; precedent `RebarXTables.cs:230`, `:233`, `:238` (appended last) |",
     "| 1 | N (owner) | #310 answer 4; precedent `RebarXTables.cs:230`, `:233`, `:238` (appended last). Piles' Platform "
     "goes with the levels, after Toe (`:%d`), as concept v26 keeps them: the coordinator's ruling under the owner's "
     "rule (#1644; #1132 -7969869990) |" % line["platform"])
swap("(`Inputs.cs:885-930`, from #1488)", "(`Inputs.cs:%d-%d`, from #1488)" % (line["inputs_first"], line["inputs_last"]))
swap("precedent On key plan (`RebarXTables.cs:306`)", "precedent On key plan (`RebarXTables.cs:%d`)" % line["onkeyplan"])
swap("(`RebarXTables.cs:126-127`, `:304-305`)", "(`RebarXTables.cs:126-127`, `:%d-%d`)" % (line["cutoff"], line["toe"]))
swap("- **#1595** (open, a draft) touches `PileScheduleBuilder.cs`; **#1599** (a draft) touches "
     "`tools/gallery/RebarXScenarios.cs`, where the UI PR adds its samples.",
     "- **#1595** (open, a draft) touches `PileScheduleBuilder.cs`; **#1599** (a draft) touches "
     "`tools/gallery/RebarXScenarios.cs`, where the UI PR adds its samples.\n"
     "- **#1607** (open, waits on #1644): result columns on Pile types, Mass per pile, Mass and Checks, added after the "
     "table's last column (`RebarXResults.cs` at its head). It shares no file with the mock, but it draws Pile types "
     "again: its results follow Test pile once the UI PR lands, or Bottom cover before it. Where they sit beside CSL tube "
     "count and Test pile follows the coordinator's one rule for results and later inputs (#1607's point 10; concept v26 "
     "draws later inputs after Checks). Whichever lands second draws Pile types again.")
swap("**Next:** stage 5's sixth round, a new independent reviewer.",
     "**Next:** stage 5's seventh round, a new independent reviewer.")
s = s.rstrip("\n") + ("\n\n*Edited after posting, the same night: main moved to `ee298ae9`, merged in as `9952c953`, "
                        "and every picture was captured again, the same pixel for pixel. The count of test rows that write "
                        "Piles by position is 21 in 7 files, not 19 in 6.*\n")
(record / "stage4-r7.md").write_text(s, encoding="utf-8", newline="\n")
print("stage4-r7.md:", len(s), "characters")

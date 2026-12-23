"""Round 11's sheet: stage4-r10.md, after round 11's review (-7975160843), the check against the v26 checklist and Q3
for the zone tables. Every line number it cites is found by its text at <head>; main's merges since 2cbdb4b7 and the
open PRs' conflicts are read when it runs. It stops on anything it cannot find exactly once.

    python -I make_stage4_r11.py <worktree> <head> <main-now> <review-r11 id> <dispositions-r11 id>
"""
import io
import pathlib
import re
import subprocess
import sys

worktree, head, main_now, r11, d11 = sys.argv[1:6]
MAIN = "2cbdb4b7"
here = pathlib.Path(__file__).resolve().parent
s = io.open(here / "stage4-r10.md", encoding="utf-8").read()


def git(*args, ok=(0,)):
    run = subprocess.run(["git", "-C", worktree] + list(args), capture_output=True, text=True, encoding="utf-8")
    if run.returncode not in ok:
        raise SystemExit("git %s: %s" % (" ".join(args), run.stderr.strip()))
    return run.stdout


if git("rev-parse", "--short=8", "HEAD").strip() != head:
    raise SystemExit("the worktree is not at " + head)
FILES = git("ls-tree", "-r", "--name-only", head).splitlines()


def path_of(name):
    found = [f for f in FILES if f == name or f.endswith("/" + name)]
    if len(found) != 1:
        raise SystemExit("%s: found %d times" % (name, len(found)))
    return found[0]


def at(name, text):
    lines = git("show", "%s:%s" % (head, path_of(name))).splitlines()
    found = [i + 1 for i, l in enumerate(lines) if text in l]
    if len(found) != 1:
        raise SystemExit("%s: %r found %d times" % (name, text, len(found)))
    return found[0]


def conflicts(a, b):
    out = git("merge-tree", "--write-tree", "--name-only", a, b, ok=(0, 1)).split("\n")
    names = []
    for line in out[1:]:
        if not line.strip():
            break
        names.append(line.strip())
    return set(names)


# R11-2: main's merges since the mock's, read now.
KNOWN = {"1673": "a test of #1626's rounding", "1674": "a progress page"}
merged = re.findall(r"Merge pull request #(\d+)", git("log", "--first-parent", "--format=%s", "%s..%s" % (MAIN, main_now)))
unknown = [n for n in merged if n not in KNOWN]
if unknown:
    raise SystemExit("main merged PRs this maker does not describe: " + ", ".join(unknown))
mine = set(git("diff", "--name-only", MAIN, head).split())
touched = mine & set(git("diff", "--name-only", MAIN, main_now).split())
if touched:
    raise SystemExit("main's merges touch the mock's files: " + ", ".join(sorted(touched)))
merges = " and ".join("#%s (%s)" % (n, KNOWN[n]) for n in sorted(merged))
main_line = ("Main has since merged %s, up to `%s`, which touch none of the mock's files." % (merges, main_now[:8])
             if merged else "Main has merged nothing since.")

# R11-6: the open PRs' conflicts, read at their heads.
HEADS = {"1651": "92f554c6", "1599": "81cbc734", "1595": "e72cda38", "1665": "7f3c4f0e"}
ui = "modules/rebarx/mbi.rebarx.ui/"
said = {"1651": {ui + "RebarXDerived.cs"}, "1599": {"tools/gallery/RebarXScenarios.cs"}, "1665": set()}
for pr, sha in HEADS.items():
    got = conflicts(head, sha)
    want = conflicts(MAIN, sha) if pr == "1595" else said[pr]
    if got != want:
        raise SystemExit("#%s at %s conflicts with the mock in %s, not %s" % (pr, sha, sorted(got), sorted(want)))
if not conflicts(MAIN, HEADS["1595"]):
    raise SystemExit("#1595 no longer conflicts with main; say so")

TR, RT = "TableRecord.cs", "RebarXTables.cs"
EDITS = [
    ("## #1132 step 3, stage 4 again: the mock-up after rounds 9 and 10, with main's #1626",
     "## #1132 step 3, stage 4 again: the mock-up after round 11, with the check against v26 and Q3 for the zone tables"),
    ("Main has since merged only #1674, a progress page, which touches none of the mock's files.", main_line),
    ("So Design and code has one row more and Detailing and fabrication one fewer, in every Settings picture.",
     "So Design and code has one row more and Detailing and fabrication one fewer. Of the 73 pictures that draw "
     "Settings, 51 changed: the 15 that open Design and code from its top show #1626's row, 13 with its box and the two "
     "`loading` pictures as the skeleton; the other 36 changed where Detailing and fabrication lost its row, or only in "
     "the scroll bar. The other 22 did not change."),
    ("and round 10 the 51 that draw Settings, #1626's row in each.",
     "and round 10 51 of the 73 that draw Settings, #1626's row in 15 of them."),
    ("**In the pictures, but not #1132's:**\n",
     "**In the pictures, but not #1132's:**\n"
     "- **#1626's Round as the code says**, main's box after Bar shape reference, ticked as a new project starts: in "
     "the 13 pictures that open Design and code from its top, and as the skeleton in the two `loading` ones.\n"),
    # R11-3: every cite found by its text at the head.
    ("(`PileInput.cs:203`)",
     "(`PileInput.cs:%d`)" % at("PileInput.cs", "Option<TestPile>(PileTables.Types, PileTables.TestPile, cell) == TestPile.Yes")),
    ("(`Tip`, `TableRecord.cs:456`)", "(`Tip`, `TableRecord.cs:%d`)" % at(TR, "private string Tip(IEnumerable<TableProblem> problems")),
    ("(`ShowCellToolTips`, `TableRecord.cs:492`)", "(`ShowCellToolTips`, `TableRecord.cs:%d`)" % at(TR, "ShowCellToolTips = true")),
    ("(`tools/gallery/Capture.cs:83`)", "(`tools/gallery/Capture.cs:%d`)" % at("tools/gallery/Capture.cs", "record.WindowDpi = Native.WindowDpi(form.Handle)")),
    ("(`TableRecord.cs:532`)", "(`TableRecord.cs:%d`)" % at(TR, "grid.GotFocus += ")),
    ("(`TableRecord.cs:495`, `:561`)", "(`TableRecord.cs:%d`, `:%d`)" % (
        at(TR, "EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2"), at(TR, "line.Cells[ValueName].ReadOnly = row < 0"))),
    ("(`TableRecord.cs:982`)", "(`TableRecord.cs:%d`)" % at(TR, "internal static string Pasted(string clipboard, bool lines)")),
    ("(`StandardTab`, `TableRecord.cs:493`)", "(`StandardTab`, `TableRecord.cs:%d`)" % at(TR, "StandardTab = true")),
    ("`RebarXTables.cs:230`, `:233`, `:238` (appended last)", "`RebarXTables.cs:%d`, `:%d`, `:%d` (appended last)" % (
        at(RT, "(CheckBarSizes). Appended last"), at(RT, "(PilePreferences.DefaultBottomCover). App"),
        at(RT, "Typed length is chosen. Appended last"))),
    ("after Toe (`:308`)", "after Toe (`:%d`)" % at(RT, "Number(PileTables.Platform, required: false, format: Level)")),
    ("(`Inputs.cs:934-979`, from #1488)", "(`Inputs.cs:%d-%d`, from #1488)" % (
        at("mbi.rebarx.core/Inputs.cs", "// #1132's inputs (#1488). Each number is held as given"),
        at("mbi.rebarx.core/Inputs.cs", "public double VerticalityToleranceOrDefault =>"))),
    ("On key plan (`RebarXTables.cs:309`)", "On key plan (`RebarXTables.cs:%d`)" % at(RT, "Option<OnKeyPlan>(PileTables.OnKeyPlan)")),
    ("(`RebarXTables.cs:126-127`, `:305-306`)", "(`RebarXTables.cs:%d-%d`, `:%d-%d`)" % (
        at(RT, "[PileTables.CutOff] = ("), at(RT, "[PileTables.Toe] = ("),
        at(RT, "Number(PileTables.CutOff, required: false, format: Level)"), at(RT, "Number(PileTables.Toe, required: false, format: Level)"))),
    ("Bottom cover's Source (`RebarXSettings.cs:90`)", "Bottom cover's Source (`RebarXSettings.cs:%d`)" % at(
        "RebarXSettings.cs", 'Row(PileTables.BottomCover, "The engineer; a pile type may give its own; blank = 75 mm")')),
    # R11-6: the open PRs at their heads.
    ("- **#1595** (open, a draft) touches `PileScheduleBuilder.cs`; **#1599** (a draft) touches "
     "`tools/gallery/RebarXScenarios.cs`, where the UI PR adds its samples.",
     "- **#1595** (a draft, at `%s`) touches `PileScheduleBuilder.cs`, which merges clean; its three conflicts are with "
     "main, not with #1132's code. **#1599** (a draft, at `%s`) conflicts with the mock in "
     "`tools/gallery/RebarXScenarios.cs`, where the UI PR adds its samples." % (HEADS["1595"], HEADS["1599"])),
    ("It shares `RebarXDerived.cs` and `tools/gallery/RebarXScenarios.cs`, and `git merge-tree` finds a conflict in each.",
     "At `%s`, which holds main `%s`, it shares `RebarXDerived.cs` and `tools/gallery/RebarXScenarios.cs`, and "
     "`git merge-tree` finds a conflict in `RebarXDerived.cs` alone; at `e0dae5d1`, one of its two in "
     "`RebarXScenarios.cs` was with main's #1626, not the mock." % (HEADS["1651"], MAIN)),
    ("- **#1665** (a draft, #1377 task 3)", "- **#1665** (a draft at `%s`, #1377 task 3)" % HEADS["1665"]),
    ("**Next:** stage 5's eleventh round, a new independent reviewer, on round 10's change.",
     "**Next:** stage 5's twelfth round, a new independent reviewer, on round 11's change: the page's check against "
     "v26, Q3 for the zone tables, and round 11's answers."),
]
for old, new in EDITS:
    if s.count(old) != 1:
        raise SystemExit("not once: " + old[:100])
    s = s.replace(old, new)

# The opening line: the rounds this drawing follows.
i = s.index("This is mbi-design's stage 4, drawn again after")
j = s.index("\n", i)
s = s[:i] + (
    "This is mbi-design's stage 4, drawn again after stage 5's eleventh round (-%s: no must fix and no should fix, seven "
    "optional, answered in -%s), the check against RebarX UI quality's v26 checklist (#1644 -7973478070; #1132 "
    "-7974516739) and the coordinator's word on the zone tables (#1658 -7974463452). The earlier rounds' reviews are "
    "-7958190804, -7961105501, -7963381028, -7965342838, -7968035777, -7969841129, -7971248995, -7972543149, "
    "-7973125756 and -7974162867, with their dispositions -7958658008, -7961218563, -7964026691, -7966465997, "
    "-7968717133, -7969940328, -7971276235, -7972702364, -7973127462 and -7974170255. Stages 1 to 3 are -7955014568. "
    "Stage 4's earlier drawings are -7956352109, -7959289881, -7961738822, -7964027656, -7966497959, -7968733231, "
    "-7969992619, -7971294513, -7972711836 and -7974188828." % (r11, d11)) + s[j:]

# The changes block: round 11's, the earlier rounds' in one line.
i = s.index("- **Round 10 changes** (main's #1626, and the dispositions of rounds 9 and 10):\n")
j = s.index("\n", s.index("  - The earlier rounds' changes stay:", i)) + 1
types_at = at("tools/gallery/RebarXScenarios.cs", 'yield return Make1132(name + "-1132-pile-types", ')
s = s[:i] + (
    "- **Round 11 changes** (the page, and round 11's optional findings):\n"
    "  - **The check against RebarX UI quality's v26 checklist** (#1644 -7973478070; #1132 -7974516739): 100 lines for "
    "the 18 inputs, 25 matched, 69 held elsewhere, 4 not applicable and 2 missed, from one cause. That cause is Long "
    "values: the record's rows wrap where v26 keeps one line, and the page puts it to the owner as better. Four grid "
    "gaps that no record held are filed on #1289 (-7974525279).\n"
    "  - **Q3 for both places** (the coordinator, after #1658 -7974463452): the builder works out six pastes from "
    "Excel's zone tables as it does Pile types' ten, from the columns in the code (`RebarXTables.cs:%d`, "
    "`RebarXDerived.cs:%d`, `RebarXContent.cs:%d`). Three are taken as drawn, and four with From\u2013to after the "
    "inputs. Each option gives its cost in both places.\n"
    "  - **Round 11's review** (-%s), answered in -%s:\n"
    "    - the Settings pictures #1626 changed, counted (R11-1);\n"
    "    - main's merges since `%s`, read at main's head (R11-2);\n"
    "    - every line number found by its text at `%s` (R11-3);\n"
    "    - the v26 item points at the Pile types comparison below it (R11-4);\n"
    "    - a workbook made before #1626 shows one warning more (R11-5);\n"
    "    - the open PRs' conflicts, read at their heads (R11-6);\n"
    "    - main's SHA given to the builder (R11-7).\n"
    "  - The earlier rounds' changes stay: round 10's #1626, drawn; round 9's `pile-types` as it opens "
    "(`tools/gallery/RebarXScenarios.cs:%d`) and Q3; round 8's Pile types order; and round 7's Platform with the "
    "levels.\n"
    % (at(RT, "private static Column[] ZoneColumns(Column first, Column second)"),
       at("RebarXDerived.cs", "new DerivedColumn(SpanHeader, length"),
       at("RebarXContent.cs", "private Func<NewRowRead, NewRowFill> ZoneFillOf("), r11, d11, MAIN, head, types_at)) + s[j:]
io.open(here / "stage4-r11.md", "w", encoding="utf-8", newline="").write(s)
print("stage4-r11.md:", len(s), "characters;", main_line)

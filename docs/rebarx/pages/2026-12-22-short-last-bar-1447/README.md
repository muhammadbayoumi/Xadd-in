# RebarX: why p-02 and p-04, and what RebarX should tell the user (#1447, 2026-12-22)

This page puts two questions about #1447's message to the owner:

1. When does RebarX tell the user that a run's last bar is mostly lap?
2. What does the message suggest?

Revision 3 checks question 2's answer again under #1500, and asks a third question:

3. When a suggested end cuts another run from one more stock bar, what does the message say?

Revision 4 works out the case the owner rejected on revision 3, at the size change at 22,000, with the owner's two ideas for it, and asks a fourth question:

4. Does K-04's message offer the owner's two ideas, and how?

Before the questions, the page shows two things. First, why the core cut the owner's example into a full stock bar plus a short bar. Second, what seven changes give, each drawn as a cage elevation with its bars, its weight and its warnings. In each question the recommended option comes first.

- **Artifact:** https://claude.ai/artifact/UsJ2oHvUo89AShvVnPf2PE
- **Record:** #1447, which holds the diagnosis and the finding. A side finding, one bar under two marks, is #1459.

## Revisions

Every revision stays beside the page, as the owner's rule of 2026-12-21 asks. A strip at the top of the page links them.

- **Revision 4 (2026-12-22), `index.html`.** The owner rejected revision 3's case, not its drawing. Their three lines on revision 3 are on #1447 (-7961263318), word for word, in order: «الشكل دا غير مقبول»; «احنا كان عندنا ان القطر الكبير بيكمل يمكن ايضا عرض اقتراح ان الصغير هو الى يككمل او زوون 2 هى الى تربط مع zone 1»; «انا مختلف على الحالة مش طريقة الرسم والتوضيح مش دى المشكلة». This revision:
  - Names the case the owner's picture shows: p-04, at the size change at 22,000, on the 10 lines that go on into the H18. There the H20 bars run one lap past the change, and their last bar is all lap.
  - Works out today's rule and the owner's two ideas. Idea (i): the H18 bars start one lap up at 22,000. Idea (ii): the H20 bars start one lap up at 10,000, into zone 1. Each case is drawn with its kg a pile, bars, stock bars, laps under #1368, and K-04, K-05 and K-06.
  - Shows that each idea is a zone Length today. Idea (ii) cuts exactly the bars of zone 1 Length 8,500, and idea (i) the bars of zone 2 Length 10,800 on the lines that go on. Settings «Size change lap position: Lower bars run up» gives both ideas, at every change in a project.
  - Checks every case against ACI 318-19: the lap splice of bars of different sizes, in tension (§25.5.2.2) and in compression (§25.5.5), and §25.4.1.1 for the larger bar, which each idea ends at the change. Both ideas hold the lap clauses, and each needs the designer's word that the smaller bar suffices there. «Size change lap bar: Smaller» is 38.1 short of §25.5.2.2 at 22,000 (#1558).
  - Asks question 4, with options A (recommended), B and C. The options the code rejects are shown as rejected, each with its reason. `question-rev4.json` holds the question.
  - Finds that the base rule, which bar continues at a size change, is #231's decision 2 (issuecomment-7517656844, 2026-12-08), which #1494 kept. So it is not question 4. That the rule goes by place, not by size, is #1559.
  - Keeps revision 3's drawings: the owner said the drawing is not the problem.
- **Revision 3 (2026-12-22), `rev-3.html`.** It was `index.html` until revision 4, and is kept unchanged. The owner chose, on #1494, that bars that stop end at the zone's end: «A · عند حد الـ zone (موصى به)» (-7954944071). #1500 builds that as the Settings option «Bars past a zone change». The coordinating session asked for question 2 to be checked again under it. This revision:
  - Draws the owner's pile under the zone end, beside today's one lap past it.
  - Draws what K-04 suggests under the zone end, for p-02's H25 run and for p-04's H20 run on the lines that go on, each pile with its kg and its notices.
  - Finds that question 2's answer, «Zone end only» (-7953917413), stands: every suggestion is still a zone Length.
  - Asks question 3, with options A (recommended), B and C. `question-rev3.json` holds it in the question tool's form.
  - Corrects revision 2's change b, the 12,500 stock length. Revision 2 showed one Info there, because it read one bar line as a mark and missed the K-05 (#1447 -7955506220).
  - Reads bar sizes as H, not T (#1386).
- **Revision 2 (2026-12-22), `rev-2.html`.** The owner asked for question 2 in detail: «طلبت شرحح مفصل». It was `index.html` until revision 3, and is kept unchanged. This revision adds three things:
  - The section "Question 2 in detail". It draws the three ways to cut a run as one bar on the owner's pile, standing, before and after side by side: moving the zone end (changes a and e), a longer stock bar (b and d), and a coupler (g). Each pile shows every mark with its length, each last bar's lap, the laps shaded, the red bars the message speaks on, the kg a pile, and S-01.
  - Question 2's options. Each now shows the exact text of K-04's two messages, as the window's Issues tab (#1438, not built yet) would list them.
  - Question 1 is marked answered: «Build as proposed (Rec.)» (#1447).
- **Revision 1 (2026-12-22), `rev-1.html`.** Both questions as first asked. It is kept unchanged.

## Where the numbers come from

**Revision 4.** Every number comes from RebarX's reference model, `tools/rebarx/pile_model.py` at `0009a1c4` (#1534's merge), which holds #1500's «Bars past a zone change».
- `model_rev4.py` runs it on the same pile, with «Bars past a zone change» at its default, the zone's end. It also sets «Size change lap bar» and «Size change lap position» by name.
- The owner's ideas take the position at one size change only, which no setting does. For them, `model_rev4.py` compiles `runs()` again in memory, with its one line about the position reading the change's level. It refuses to run when that line is not in the model as read. The model's file is never changed.
- The lap constants come from `Inputs.cs` at the same commit. Before it writes a word, the builder checks that every lap the page shows is the lap #1368 gives the core, and that under one lap the model cuts revision 2's core bars.
- The code's figures come from ACI 318-19's formulas on #1368's basis, f′c 30 MPa and fy 420 MPa, as `Inputs.cs` states it beside the lap defaults.

**Revision 3.** Every number comes from RebarX's reference model, `tools/rebarx/pile_model.py` at `340b0861` (#1492's head), run on the same pile.
- The vectors tie the model to the core: `PileVectorTheories` checks that the core reproduces it.
- `model_rev3.py` gives the model the pile's inputs as `dump.json` holds them.
- It also puts #1500's option, «Bars past a zone change», in memory. It compiles `runs()` again, with the one line about where a stopping line ends now reading the option. The model's file is never changed.
- Once #1500 has landed, that line is gone from the model, and `model_rev3.py` refuses to run.
- Under one lap, the builder checks that the model gives revision 2's core numbers, for the pile and for its two zone changes, before it writes a word.

**Revisions 1 and 2.** Every number is RebarX's core's, run on the owner's example of 2026-12-22: one pile type, with the inputs in `dump.json`, under `project` and under each variant's `inputs`.

- **Model:** main at `4977fb49` plus `probe.patch`.
  - The patch adds `PileScheduleOptionProbe.CouplerAtSizeChange`, which drops the size change's lap (`PileScheduleBuilder.cs:1030`).
  - It is used only for change g, because the core has no coupler.
  - It was applied in the session's worktree, never committed, and then reverted.
- **Inputs:** the owner's example, typed into `DumpShortLastBar1447.cs`. The workbook is the owner's and stays out of the repository. The dump carries only the inputs the page needs: sizes, lengths, counts and settings.
- **The changes:**
  - a to e each move a zone end or the stock length.
  - f is the "Lower bars run up" setting.
  - g is the probe.

  The builder checks that each changed input follows from the owner's numbers. For example, change a must end zone 1 higher by exactly the T25 run's excess.
- **The dump:** `DumpShortLastBar1447.cs` is the throwaway xunit test that wrote `dump.json`. It ran in `tests/RebarX.Core.Tests` with the patch applied, with `DUMP_1447` naming the output file. It passed (1 test). The command:

  ```
  dotnet test tests/RebarX.Core.Tests/RebarX.Core.Tests.csproj -f net8.0 --filter "FullyQualifiedName~DumpShortLastBar1447"
  ```

  Revision 2 uses the same dump: its new section draws the same variants.

## Rebuilding the page

Every revision rebuilds byte for byte.

**Revision 4:** from this folder, run `python -I build_rev4.py --out index.html`. It also writes `question-rev4.json`.
- **Where it reads the model.** It reads the model and `Inputs.cs` at `0009a1c4` from the repository's history, with `git show`. `--model` and `--inputs` take copies instead.
- **What it checks:**
  - every number on the page against the model (676 numbers);
  - every name (193 names);
  - that every notice and warning the model gave for a case the page shows is on the page;
  - what the page says of each case. For example, it checks that idea (ii) cuts exactly the bars of zone 1 Length 8,500, that each lap is #1368's, and that «Smaller» falls short of §25.5.2.2 only at 22,000.
- **Planted errors.** `python -I -B planted_rev4.py` plants eight errors and confirms that each one stops the build: a wrong value, a code figure off by 0.1, a typed number, a dropped notice, a wrong mark, a key never given, the owner's ideas ignored, and a lap constant changed.
- **The layout check.** On 2026-12-22 it reported "layout: clean, nothing overlaps in 5 drawings" in headless Chrome with a 1,280-pixel window, and at 375 and 420 pixels inside frames. Headless Chrome kept its window at least 512 pixels wide, so a phone width is checked in a frame: `phone-check.html` loads the page at both widths and prints each frame's result after five seconds. Open it with `--allow-file-access-from-files`.

**Revision 3:** from this folder, run `python -I build_rev3.py --out index.html`. It also writes `question-rev3.json`.
- **Where it reads the model.** It reads the model at `340b0861` from the repository's history, with `git show`, so it runs in a clone that holds that commit. `--model` takes a copy of the file instead.
- **What it checks:**
  - every number on the page against the model (360 numbers);
  - every name (157 names);
  - that every notice and warning the model gave for a pile the page draws is on the page;
  - what the page says of each suggestion. For example, it checks that p-02's suggestion grows exactly one other run past a stock bar, and that moving the next end too gives the grown run's own suggestion.
- **The layout check.** On 2026-12-22 it reported "layout: clean, nothing overlaps in 7 drawings", at widths of 1,280 and 420 pixels in headless Chrome. Headless Chrome kept its window at least 512 pixels wide, so the narrow check ran at 512, not 420.

**Revision 2:** from this folder, run `python -I build.py --dump dump.json --out rev-2.html`. It also writes `question.json`.

`build.py` checks its work, and writes no page when a check fails. It checks that:
- every number on the page matches `dump.json` (733 numbers);
- every name, such as a mark or a rule id, reads as the core gave it (252 names);
- every warning the core gave is on the page (3 warnings);
- each change's input follows from the owner's numbers;
- what each of question 2's cases says holds in the core's numbers. For example, after change a no last bar is half lap and no S-01 stands, and after change g the T20's last bar is still half lap on the lines that stop;
- in each question, exactly one option is recommended, it comes first, and it carries its reason and its source.

`python -I -B planted.py` plants errors and confirms that each one stops the build:
- a wrong value;
- a typed number;
- a dropped warning;
- a wrong mark;
- a key the core never gave;
- a suggestion off by 100;
- a typed number in a standing pile;
- a change's zone end off by 100;
- a change's stock length that is not the T20 run;
- a rule the page has no words for;
- change a carrying a warning that the page says is gone.

When the page loads, `checkLayout()` runs. It comes from `overlap.js`, inlined into the page, and reports any label that overlaps another or runs past the edge of its drawing. For revision 2 it reported "layout: clean, nothing overlaps in 19 drawings" (2026-12-22).

The project has no `.claude/mbi-ask-profile.md`. The page follows the skill's own skeleton, and its model is RebarX's core (`PileSchedule.Build`).

`question.json` holds question 2 in the question tool's form, with each option's numbers. `question-rev3.json` holds question 3 the same way. `question-rev4.json` holds question 4. Questions 1 and 2 are answered. The owner agreed with question 3's recommendation, asked for a plainer explanation, and asked to be asked again before the build (#1447 -7958877657). Question 3 stays open as it was asked: revision 4 does not change it.

Revisions 3 and 4 read the core's reference model, `tools/rebarx/pile_model.py`.

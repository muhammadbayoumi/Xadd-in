# RebarX: a pile type's Mass per pile against its Mass, one question (#1449, 2026-12-22)

The page as the owner sees it: https://claude.ai/artifact/JcZcmTskUtzDxphLwvybKh (created 2026-12-22). It asks #1449's one question, and its answer goes on #1449 word for word.

This page puts #1449's question to the owner: what a pile type's Mass per pile should show beside its Mass when the two do not multiply out. It starts from P3's row at one pile, where Mass per pile is 177.1 kg and Mass is 177.0 kg. The page draws:
- each of #1449's three options on the Pile types table, side by side, at the sample's pile counts and at concept v26's, with the check a reader makes (Mass drawn once, since no option changes it);
- the line of words option B adds, where it would go: under the BBS sheet's Mass by pile type title, and as Mass's description under Pile types;
- Cage's type line for P3 under each option, at the sample's count, v26's and a typed 0;
- a strip of pile counts from 1 to 40 for each option.

The recommended option comes first.

- **Artifact:** not published.
- **Record:** #1449, its body and both comments, copied word for word in `1449.md` (checked against the live issue on 2026-12-22: two comments, the last at 11:22:57Z). Its three options are quoted on the page. The page also quotes `659.md` (#659, the rule that a mass total sums the rows as printed, #610 step 4 Q4) and `1378.md`, which holds three #1378 comments word for word:
  - -7942198879, the scope change that brings Cage's Steel per pile back into #1378's study;
  - -7943814720, the map: row 4 for Cage's type line, row 15 for a value the core cannot give, row 17 for a column's description, the cost row's helper, and its line that gives thousands separators to #1395;
  - -7945365417, the owner's stage 3 answers, for Q2's words and unit.
- **The look in the window** is #1377's, and the owner has answered it. `1377.md` holds four #1377 comments word for word, saved from GitHub's API on 2026-12-22 (no later comment on #1377 changes them; the last is 7955937015, at 15:04:29Z):
  - -7952938895, stage 5's questions and reference sheet, whose row 16 heads #1378's two columns «Mass per pile (kg)», «Mass (kg)»;
  - -7954101384, the owner's stage 6 answers, Q2 «A: headers only (Rec.)»: units in the window's headers, Excel's headers staying words;
  - -7954919905, the two answers he changed, Q1 to A and Q3 to B, with Q2 unchanged;
  - -7955937015, which builds rows 9 and 13, to which the owner raised no objection, in task 3: number headers on the right, over their values.

  The lead says so, and says what the page's plain drawing stands for: a units row is the unit in the window's header (on the sheet, the line under the Bar bending schedule title), and a worked-out count is in italics, as the window shows it today. An earlier build, written from #1378's map, which still waited on #1377 (#1378 -7945365417: "Still open: #1377's Q1 and Q2"), called the look #1377's study and put the unit in the description line.
- **The choice** belongs to #1378 part 2, which waits on it (#1378 -7948605751).

## Where the numbers come from

Every number is RebarX's core's, run on the gallery's sample data as the window runs it: `RebarXCalculate.Usable`, `RebarXCalculate.SnapshotOf`, then `PileInput.Read`, then `PileSchedule.Build` (`RebarXDrawingTab.ReadOf`, `RebarXDrawingTab.cs:178-186`). The masses come from the BBS sheet's own code, `BbsSchedule.Of` then `BbsMasses.Of`, each rounded by `BbsSchedule.Kg` (`BbsSchedule.cs:159`).

- **Model:** main at `8c1770f6`, with no patch. #1449's option 1 (Mass ÷ piles), and every product and difference on the page, are worked out in the test with `BbsSchedule.Kg`, never in `build.py`. The test also writes each option's flag: whether Mass per pile × Pile count gives Mass back at the digits shown. Option 3's flag is blank at one pile. At 0 piles, option 1 has no value (0.0 ÷ 0), and the test records that.
- **Inputs:** the gallery's samples, typed into `DumpMasses1449.cs` from `tools/gallery/TableEditorSamples.cs:35-71, 145-150` and `tools/gallery/RebarXScenarios.cs:189-195`. Only the pile counts change:
  - The sample's own: P1 2, P2 2 and P3 1, each counted from its rows in Piles (`TableEditorSamples.cs:64-71`).
  - Concept v26's: P1 24, P2 16 and P3 30 (`docs/rebarx/pages/2026-12-16-piles-module-concept-v26/v26.html:276-278`). Each count is typed into Pile count with that type's rows in Piles removed, since a type with rows there is counted from them (`PileScheduleBuilder.cs:213-230`). Only P1's cage is v26's own; v26's P2 and P3 are other cages, so the page draws the gallery's cages at v26's counts. P1's 24 is also the count in `tools/rebarx/pile_model.py:571-581` and `tests/RebarX.UI.Tests/Fixtures.cs:103, 136`.
  - Every count from 1 to 40, typed for all three types.
  - Pile count typed 0, and Pile count left blank with no rows in Piles.
- **The dump:** `DumpMasses1449.cs` is the throwaway xunit test that wrote `dump.json`. For every run, it asserts that the window's path and the BBS sheet's path give the same findings, pile counts and per-pile masses, and that each type's Mass is the sum of its bars' printed masses. Besides the masses it writes:
  - each finding's line as the sheet's Summary writes it (`item`, from `BbsSummary.Item`);
  - each run's Summary lines (`summary`, from `BbsSummary.Lines`);
  - the BBS sheet as the sample's press writes it (`sheet`: its name, and each block's title, lines and table, from `RebarXBbs.Of`);
  - each column's number format, as the sheet writes it (`byTypeFormats` and `bbsFormats`, from `ResultColumn.NumberFormat`; `BbsMasses.cs:53-60`, `BbsSchedule.cs:78-92`). The page draws each number to its format's digits.
- **The dump's run:** the test was copied into `tests/RebarX.UI.Tests` at main `8c1770f6` for the run only, and removed after it. Its output path comes from the `DUMP_1449` environment variable, which must be an absolute path. It ran on a hidden desktop through `docs/platform/pages/2026-12-18-window-audit/hidden-test.ps1 -Spec "tests/RebarX.UI.Tests::FullyQualifiedName~DumpMasses1449"`, which printed "Passed!  - Failed:     0, Passed:     1, Skipped:     0, Total:     1, Duration: 2 s - RebarX.UI.Tests.dll (net48)". Run once more with the final `DumpMasses1449.cs` (2026-12-22, "Duration: 13 s"), it wrote a `dump.json` byte for byte the same. A third run (2026-12-22, "Duration: 1 s", 14.1 s from start to finish) added the two format lists, `byTypeFormats` and `bbsFormats`; every other key in `dump.json` is the same as before. After each run the worktree showed only its own two untracked files, `.codex/` and `AGENTS.md`.
- **How the numbers are written:** as RebarX prints them, with no thousands separator. The sheet writes Mass per pile and Mass in format `0.0` (`BbsMasses.cs:57-58`), and No. of members in `0`. `build.py` reads these formats from the dump, and refuses one that groups thousands or has other digits than the page draws. In the window, separators are #1395's question: "Thousands separators belong to #1395." (#1378 -7943814720). So far #1395 names only the mm columns. One separator stays on the page, inside a quote: #1378's map example, "… · 24 piles · 1,700.0 kg per pile", word for word.
- **Main has moved on since:** origin/main is past `8c1770f6` (#1304 part b adds a Bottom cover column to the sample's Pile types rows, and a `bottomCover` to P-05's data). The page stays pinned: `build.py` refuses a dump made at another main, and refuses a P-05 or V-01 whose data holds other keys than the ones its plain words were written for. A rebuild on a newer main starts with a new dump and a review of those words.

## Rebuilding the page

From this folder: `python -I build.py --dump dump.json --out index.html`. Add `--plant` to run the planted errors after the build.

`build.py` checks its work, and writes no page when a check fails:
- It asserts every number on the page against `dump.json`: 403 numbers.
- Every name must read as the core gave it: marks, bar marks, sizes, column headers, the sheet's name, block titles and Mass's format, rule ids, the Summary's lines and the findings' data. That is 209 names.
- Every quote must stand word for word in its source (`1449.md`, `659.md`, `1378.md` or `1377.md`), and each one the page needs must be there, #1449's three options included, and the owner's #1377 answer with #1378's two headers: 19 quotes.
- Every mark (✓, ✗ or –) must be the dump's flag, and every flag must be shown: 384 marks. This includes each option's output at 0 piles. That output is one mark per option, since every type is written alike there; the build stops if a type is written otherwise.
- No number may carry a thousands separator, and the sheet's formats in the dump must print none.
- Any paragraph, list item, caption, heading or drawn label that speaks of thousands separators must give them to #1395. An earlier build gave them to #1377.
- No block may call the window's look #1377's study, or put the unit in the description line: the owner has answered #1377, with the units in the window's headers (#1377 -7954101384, -7954919905). An earlier build did both.

The counts are lower than those of the build before last (456 numbers, 224 names, 405 marks) because the option cards are shorter. The cards no longer repeat each type's figures at v26's counts and at 0 piles. Those figures are still drawn and checked in the tables and the notes, and at 0 piles the one mark per option is checked against all three types. The last build added one name (the Bar bending schedule's title, in the lead) and three quotes (#1377's).
- Every finding the core gave on the runs the page describes must be on the page, and no other: 9 findings. Each is written in plain words, from what its rule means (`Issues.cs`). The words lean on the data, so the data is checked first: for example, a P-05's cut-off − toe is its length, and a V-01 sits on the Pile count cell with its value empty.
- Every place that shows Mass per pile must be named: 3 places, namely the BBS sheet, the window's Pile types page and Cage's type line.
- The page's own words must use no code term, such as a field's name or an exception's: `JARGON` in `build.py`. Citations and file names may still name code.
- B's words are this page's draft, and `b_words` checks them before they are drawn. They must name the columns as the core heads them and hold no number, and the window's words must fit Excel's input message (`ColumnTip`, 255 characters).
- The recommendation is counted from the dump's flags at the drawn counts. It is option 1, unless another option multiplies out on more of the drawn rows.

Planted errors stop it (`--plant`), 19 of them:
- a wrong value;
- a typed number;
- a dropped option: its card, and its place in the question;
- an altered quote;
- an altered name;
- a flipped mark;
- A's output at 0 piles dropped;
- Cage's type line left unnamed;
- a code term in the page's words;
- a thousands separator on the sheet (5,166.0 for 5166.0);
- the separators given to #1377 again;
- the look called #1377's open study again, with the unit in the description line;
- the owner's #1377 answer dropped;
- B's window words one character over Excel's limit;
- a number in B's sheet line;
- a sheet format that groups thousands (`#,##0.0` for Mass);
- one type written otherwise at a typed 0 (P2's figure under B no longer multiplying out);
- a dump from another main.

## The layout check

When the page loads, `checkLayout()` (from `overlap.js`, inlined) reports any label that overlaps another or runs past its drawing's edge. It measures labels, not frames, so it cannot see a drawing wider than its figure. `render.mjs` measures that too.

`node render.mjs index.html <out-folder>` renders the page in headless Edge, never in a window. It takes four passes:
- light at 1,280 px;
- dark at 1,280 px;
- light at 1,280 px again;
- light at 1,024 px.

Each pass runs the check again. The last two also measure every figure, and the run fails if any figure scrolls sideways. On 2026-12-22 every pass read "layout: clean, nothing overlaps in 10 drawings". All 9 figures fit at 1,024 px (client 925 px, scroll 925 px) and at 1,280 px. The widest drawing is 862 px; a figure at 1,024 px holds 913 px.

`question.json` holds the question in the question tool's form, with each option's numbers. The recommended option comes first. Each description is its card's text on the page, and ends by naming the option's section. The labels and descriptions take 1,661 characters, down from 3,034:
- Each option's output at 0 piles is one clause.
- The sentence every option used to end on, about the three places, is said once, in the notes.
- Each type's figures at v26's counts are left to the table.

## What this page adds, as its own reading

No record settles these points; the page marks each one where it says it:
- **Option A at 0 piles.** #1449's option 1 gives no figure there, so the page adds one: A shows none, as C does. On the sheet the cell is empty, and in the window it is an en dash (#1378 -7943814720, row 15).
- **B's words.** The words are this page's draft. #1378 part 2 settles them (row 17: "the words follow Q2").
- **Cage's type line.** Where an option shows no Mass per pile, the line leaves that part out, as it leaves out a blank Cage length.
- **One rule for all three places.** The window's helper should take Mass per pile from the sheet's rule (`BbsMasses.cs:110`) and not round again. Otherwise a build that changes the sheet's rule alone leaves a second rule behind.
- **A matches B where B works.** Wherever B's figure multiplies out, A's is the same figure. This is checked on every drawn row and every swept count.

## After the verification rounds (RebarX UI quality, 2026-12-22)
- **The option texts now say each option's misses beside its hits.** This answers round 2's ask-rules OPTIONAL R2-1: a hit alone reads as a fix, and the owner answers from these lines.
  - Each line on counts 1 to 40 now ends "… and is off at …": A at 38, 38 and 32; B at 39, 39 and 33; C at 38, 38 and 32, "showing none at 1 pile".
  - The recommendation's reason counts C apart: "B on 2, and C on 2 with 1 left blank".
  - Every new number is the dump's own sweep tally or drawn tally (`Q1.<letter>.sweep.<type>.off`, `drawn.ok.3`, `drawn.blank`).
  - New guards stop the build if a blank count is not exactly the one-pile count, or if a drawn blank is not C's.
  - The build checks 403 numbers, and every plant is still refused.
- **Re-run at a newer main.** On 2026-12-22 the dump test was run once at main `f23b974f`. It failed before writing anything: "Every row needs one value per header". Pile types gained columns after `8c1770f6`, and the test types its rows by position.
  - So the page stays pinned to `8c1770f6`, as said above.
  - The rounding question does not depend on the new columns.

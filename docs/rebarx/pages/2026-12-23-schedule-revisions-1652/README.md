# #1652: a revised schedule marks its changed lines

- **The artifact:** https://claude.ai/artifact/3cBASZ58eHDsggmPp8bcZF
- **`index.html`** asks two questions, on case 01's real schedule in four issues.
  - **Where the last issue's rows come from:** **A (recommended)** RebarX keeps each issue's rows in the project's workbook; **B** the
    user chooses the last issue's workbook; **C** the user types Rev on each line.
  - **When they are kept:** **D (recommended)** an Issue button; **E** every PDF export.

## Settled by the sources, so shown and not asked

- A changed line takes the issue's Rev (BS 8666:2020 5.3).
- A line that did not change keeps the Rev it was last changed at (IStructE, Standard Method of Detailing, 3rd ed., chapter 2, EDI).
- `rev1652.py` is that rule. A line is known by its bar mark, so a new mark that renumbers the rest marks them all. That is this
  session's reading, and the page says it.

## Measured

- Issue 1 changes the spiral's pitch from 150 to 100 (2 lines), issue 2 the main bars from 12 to 14 (1 line), and issue 3 the stock
  length to 9000 mm (5 lines, the ring's too, whose sizes did not change).
- B with issue 0's workbook in place of issue 1's marks 3 lines instead of 1. One workbook also cannot give the 2 older marks.
- E with a trial export kept over issue 1's rows marks 0 lines instead of 1.

No source read settles either question. Both recommendations are the session's own. The small windows are sketches, not the design.

## Rebuild

`runs/` holds the schedules of four prints of case 01 at main `8139cd20`.

```
python -X utf8 -P measure.py runs   # model.json
python -X utf8 -P assemble.py       # build.py, from #1560's page builder and part1652.py
python -X utf8 -P build.py --model model.json --work . --out index.html > question.json
```

## The owner's answers: #1652 is settled

2026-12-23, word for word:

- Where the last issue's rows come from: «A يحفظ كل إصدار» (#1652 -7985557054). RebarX keeps every issue's rows in the workbook.
- When they are kept: «D زر Issue» (#1652 -7985648274). The user presses a button, and RebarX warns where an issue was forgotten.

- **The build's spec** is on #1652, comment -7987186384, in three steps: keeping and marking, the button's design, then the button.
- **The button's name is open:** the window has an Issues tab, for the problems RebarX finds. The design step settles it.
- **Its place:** after the drawings' content and the input tables, and after #1649.

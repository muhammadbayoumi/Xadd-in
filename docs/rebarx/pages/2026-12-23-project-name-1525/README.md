# #1525: a project name longer than its block

- **The artifact:** https://claude.ai/artifact/4qiZCH3UwCxctzPQzPFyh9
- **`index.html`** asks how such a name prints in sheet 2's PROJECT block, on CS-09's name of 99 characters (193 mm wide in a 150 mm
  block):
  - **A (recommended):** it breaks onto lines at today's size, three at most, about 222 characters. A longer one also shrinks, down
    to 1.8 mm capitals (about 362), and past that Settings warns;
  - **B:** one line that shrinks, down to 1.8 mm capitals, about 120 characters. A name of 182 does not fit;
  - **C:** as today, with a warning past about 74 characters.

## Read and measured

- The text's room is this session's own: 144 mm, 3 mm clear on each side.
- 1.8 mm is ISO 3098's smallest capital height (#1469). Today's 4.2 mm font has capitals of 2.94 mm.
- #1557's new title block does not change this block. #1469 may change its size; the options then hold with other counts.
- A name that fits one line prints as today in every option.
- Company names also print on one line, in their own blocks. The question does not cover them.
- No source read says how a long project name is set. The recommendation is the session's own.

## Rebuild

`main/` is an export of `8139cd20`, patched by `patch.py`. `fit.py` sizes and breaks the names, `names.py` holds the three.

```
python -P patch.py main
dotnet build main/docs/rebarx/cases/harness/Cases.csproj -p:REPO=<main> -o bin
python -X utf8 render.py       # case 01's sheet 2, with each name in each option
python -X utf8 -P measure.py   # model.json and crops/
python -X utf8 -P assemble.py  # build.py, from #1560's page builder and part1525.py
python -X utf8 -P build.py --model model.json --work . --out index.html > question.json
```

## The owner's answer: #1525 is settled

2026-12-23, word for word: «A لحد 3 سطور» (#1525 -7985464157). So it is A: up to three lines at today's size, then smaller down to
1.8 mm capitals, then a warning in Settings.

- **The build's spec** is on #1525, comment -7987075829. It also checks the legal owner's name of #1557 part c: the same rule serves its
  75 mm cell with the cell's own numbers, on two lines at most.
- **Its place:** with the title block's other work, after the drawings' content (#328 -7981282004).

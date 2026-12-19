# Usage study, 2026-12-19

The page `page/index.html` answers the owner's question of 2026-12-19 («ادرس الاستهلاك وشوف هل استفدنا من التحسينات ولا لا وما التحسينات الى ممكن نعملها»).
It is built from the account's own session transcripts, never by hand:

1. `extract.py` reads every transcript under `~/.claude/projects` touched since 2026-12-10 (usage once per message id) into `extract.json`.
2. `analyze.py` and `report.py` compute periods, gate rounds, sessions, context bands, compactions, tool output and the week's drivers.
   `analyze.py` also needs `merged.jsonl`, one merged PR per line (`gh pr list --state merged` across the owner's repositories).
3. `derive.py` writes `data.json`: aggregates only, no session id, path or transcript text.
4. `build.py` writes the page from `data.json`. Every number on the page goes through one function; the build fails if a digit is left that is not tied to a value. `overlap.js` (from the `mbi-ask` skeleton) checks chart labels on load.

`extract.json`, `results.json`, `measures.json` and `merged.jsonl` are not kept here: they name sessions and machine paths.
The lab repository is named by the `MBI_LAB_REPO` environment variable.

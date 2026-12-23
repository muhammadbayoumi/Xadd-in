#!/bin/sh
# Round 9's page build: build-r9.py (build.py with the r6, r7, r8 and then the r9 edit files applied by apply_edits.py,
# in the order README.md gives) run with every input. It runs from its own folder, where build-r9.py, page.html and
# check.js are.
# Usage: sh build-r9.sh <capture folder> <c-contrast json> <edges json> <runs-after file> <sha> <out folder> <tests sha>
#   <capture folder> and <out folder>: paths, or names in this folder; the json and runs files: names in IN.
#   <sha> is the pictures' commit, where every RebarX window test and the row's own tests ran again; <tests sha> the
#   commit the row's tests, breaks, twins and runs ran at: since round 8 the same commit.
# Four folders, each an environment variable, default to this page's folder on GitHub:
#   IN   the measured files: ../inputs (in the study's session, its notes folder);
#   REC  the record: stage23-comment.md, which the page quotes, and review.md, the latest review round's record, which
#        section 9 ends with when it is there: ../record (in the study's session, its scratch folder);
#   V26  concept v26 against look A: v26-cage-row.json and measured-row-r9.json, and the pictures compose_v26.py makes
#        there: $IN/v26;
#   W    a checkout of <sha>: the checkout this folder is in, five folders up, which is that commit only on the
#        study's branch; elsewhere, a worktree of it. The files read from it are as <tests sha> has them, which
#        build-r9.py checks.
cd "$(dirname "$0")" || exit 2
IN="${IN:-../inputs}"
REC="${REC:-../record}"
V26="${V26:-$IN/v26}"
W="${W:-../../../../..}"
REVIEW=""
if [ -f "$REC/review.md" ]; then REVIEW="--review $REC/review.md"; fi
python -I -X utf8 build-r9.py \
  --cap "$1" \
  --contrast "$IN/1299c-row-contrast-r7.json" \
  --c "$IN/$2" \
  --edges "$IN/$3" \
  --cost "$IN/1299c-cost14.txt" \
  --cost-ab "$IN/1299c-cost8-ab.txt" \
  --open-prs "$IN/1299c-open-prs-r14.txt" \
  --cost-before "$IN/1299c-cost8.txt" \
  --keys "$IN/1299c-keys.txt" \
  --broken "$IN/1299c-break.txt" \
  --broken2 "$IN/1299c-break2.txt" \
  --broken3 "$IN/1299c-break3.txt" \
  --broken4 "$IN/1299c-break4.txt" \
  --broken5 "$IN/1299c-break5.txt" \
  --broken6 "$IN/1299c-break6.txt" \
  --broken7 "$IN/1299c-break7.txt" \
  --broken8 "$IN/1299c-break8.txt" \
  --broken9 "$IN/1299c-break9.txt" \
  --broken10 "$IN/1299c-break10.txt" \
  --broken11 "$IN/1299c-break11.txt" \
  --broken12 "$IN/1299c-break12.txt" \
  --red9 "$IN/1299c-red9.txt" \
  --green9 "$IN/1299c-green9.txt" \
  --red10 "$IN/1299c-red10.txt" \
  --green10 "$IN/1299c-green10.txt" \
  --red11 "$IN/1299c-red11.txt" \
  --green11 "$IN/1299c-green11.txt" \
  --red12 "$IN/1299c-red12.txt" \
  --green12 "$IN/1299c-green12.txt" \
  --v26 "$V26" \
  --q1a "$IN/1299c-1377-q1a.md" \
  --sizes "$W/platform/mbi.window.core/WindowSizes.cs" \
  --cage-tests "$W/tests/RebarX.UI.Tests/RebarXEditingTests.CageLine.cs" \
  --warning-tests "$W/tests/RebarX.UI.Tests/RebarXEditingTests.CageWarning.cs" \
  --rebarx-run "$IN/1299c-rebarx-r13.txt" \
  --row-merge "$IN/1299c-keys.txt" \
  --cap-compare "$IN/1299c-cap19-cap20.txt" \
  --tests "$W/tests/Platform.Tests/Window" \
  --row "$W/platform/mbi.platform/Window/ChoiceRow.cs" \
  --canvas "$W/platform/mbi.platform/Drawing/DrawingCanvas.cs" \
  --study "$REC/stage23-comment.md" \
  --sha "$5" \
  --tests-sha "$7" \
  --runs-before "$IN/1299c-runs-before.txt" \
  --band-first "$IN/1299c-band-before.txt" \
  --runs-middle "$IN/1299c-runs-glyph-fix.txt" \
  --diag "$IN/1299c-diag-loop.txt" \
  --runs-after "$IN/$4" \
  --twin-before "$IN/1299c-twin-before.txt" \
  --twin-after "$IN/1299c-twin-after.txt" \
  --out "$6" $REVIEW

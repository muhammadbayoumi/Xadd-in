#!/bin/sh
# Round 6's page build (build-r6.py: build.py with r6-page*.txt and r6-round5.txt applied by apply_edits.py, in the
# order README.md gives), from the run at the head that makes the row a part of the page's legend line (#1630).
# Usage: sh build-r6.sh <cap folder name> <c-contrast json> <edges json> <runs-after file> <sha> <out folder> <tests sha> [review.md]
# <sha> is the pictures' commit; <tests sha> the commit the row's tests, breaks, twins and runs ran at.
S="<scratchpad>/1299c"
N="<notes>"
W="<worktree>"
REVIEW=""
if [ -n "$8" ]; then REVIEW="--review $8"; fi
cd "$S/page" || exit 2
python -I build-r6.py \
  --cap "$S/$1" \
  --contrast "$N/1299c-row-contrast-r6.json" \
  --c "$N/$2" \
  --edges "$N/$3" \
  --cost "$N/1299c-cost10.txt" \
  --cost-ab "$N/1299c-cost8-ab.txt" \
  --open-prs "$N/1299c-open-prs-r8.txt" \
  --cost-before "$N/1299c-cost8.txt" \
  --keys "$N/1299c-keys.txt" \
  --broken "$N/1299c-break.txt" \
  --broken2 "$N/1299c-break2.txt" \
  --broken3 "$N/1299c-break3.txt" \
  --broken4 "$N/1299c-break4.txt" \
  --broken5 "$N/1299c-break5.txt" \
  --broken6 "$N/1299c-break6.txt" \
  --broken7 "$N/1299c-break7.txt" \
  --broken8 "$N/1299c-break8.txt" \
  --q1a "$N/1299c-1377-q1a.md" \
  --sizes "$W/platform/mbi.window.core/WindowSizes.cs" \
  --cage-tests "$W/tests/RebarX.UI.Tests/RebarXEditingTests.CageLine.cs" \
  --rebarx-run "$N/1299c-rebarx-r7.txt" \
  --tests "$W/tests/Platform.Tests/Window" \
  --row "$W/platform/mbi.platform/Window/ChoiceRow.cs" \
  --canvas "$W/platform/mbi.platform/Drawing/DrawingCanvas.cs" \
  --study "$S/stage23-comment.md" \
  --sha "$5" \
  --tests-sha "$7" \
  --runs-before "$N/1299c-runs-before.txt" \
  --band-first "$N/1299c-band-before.txt" \
  --runs-middle "$N/1299c-runs-glyph-fix.txt" \
  --diag "$N/1299c-diag-loop.txt" \
  --runs-after "$N/$4" \
  --twin-before "$N/1299c-twin-before.txt" \
  --twin-after "$N/1299c-twin-after.txt" \
  --out "$S/page/$6" $REVIEW

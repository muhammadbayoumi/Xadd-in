#!/bin/sh
# Usage: sh shot.sh <scratch folder>. Headless Edge: the pictures, and each page's layout report. No window opens.
E="/c/Program Files (x86)/Microsoft/Edge/Application/msedge.exe"; H=$(cd "$(dirname "$0")" && pwd -W)
for q in q1:1350 q2:570; do n=${q%:*}; (
  "$E" --headless=new --disable-gpu --user-data-dir="$1/edge-$n" --hide-scrollbars --window-size=1200,${q#*:} --screenshot="$H/$n.png" "file:///$H/$n.html" >/dev/null 2>&1
  "$E" --headless=new --disable-gpu --user-data-dir="$1/edge-$n" --window-size=1200,${q#*:} --dump-dom "file:///$H/$n.html" 2>/dev/null | grep -oE 'data-layout="[a-z-]+"|id="layout-check".*|^.*(overlaps|runs past).*$' | cut -c1-600 ) & done; wait

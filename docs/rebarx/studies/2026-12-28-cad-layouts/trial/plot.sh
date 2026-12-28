# usage: plot.sh <drawing> <layout> <name>: a copy's layout to <name>.pdf, its own paper size, 1:1, no plot style table
cd "$(dirname "$0")"
# A plotter AutoCAD cannot find makes it ask until the script runs out of answers, and then it aborts: run nothing without the file.
[ -f "DWG To PDF.pc3" ] || { echo "DWG To PDF.pc3 is missing beside plot.sh"; exit 1; }
tasklist | grep -qi accoreconsole && { echo "a console is already running"; exit 1; }
W=$(cygpath -m "$PWD"); [ -f "$3.dwg" ] || cp "$1" "$3.dwg"
printf '_.CTAB\n"%s"\n_.-PLOT\n_Y\n\n%s/DWG To PDF.pc3\nISO full bleed A1 (841.00 x 594.00 MM)\n_M\n_L\n_N\n_L\n1:1\n0,0\n_Y\n.\n_Y\n_N\n_N\n_N\n%s/%s.pdf\n_N\n_Y\n_.QUIT\n_Y\n' "$2" "$W" "$W" "$3" > $3.scr
bash console.sh $3.dwg $3.scr $3.log 60

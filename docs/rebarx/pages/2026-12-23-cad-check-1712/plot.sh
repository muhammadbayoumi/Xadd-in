# usage: plot.sh <drawing> <out.pdf> [style table]: the A1 window at 1:1 through DWG To PDF
W=$(cygpath -m $PWD); C=${3:-monochrome.ctb}
printf '_.PLOT\n_Y\nModel\n%s/DWG To PDF.pc3\nISO full bleed A1 (841.00 x 594.00 MM)\n_M\n_L\n_N\n_W\n0,0\n841,594\n1:1\n0,0\n_Y\n%s\n_Y\n_A\n%s/%s\n_N\n_Y\n' "$W" "$C" "$W" "$2" > pl_$2.scr
T=${T:-90} bash run.sh $1 pl_$2.scr pl_$2.log

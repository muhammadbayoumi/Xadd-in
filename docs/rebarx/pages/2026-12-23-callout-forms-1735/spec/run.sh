# usage: bash run.sh. log/<case>.<0 today, 1 answer A>, out/ the same; then tally.py
rm -rf log out; mkdir -p log out
r() { local n=$1 c=$2; shift 2; for k in 0 1; do ( RXCLEAR=$k RXLOG=log/$n.$k python -X utf8 -P runcase.py main bin/Cases.exe "$c" out/$n.$k "$@" > out/$n.$k.log 2>&1 || { echo "$n $k FAIL"; tail -2 out/$n.$k.log; } ) & done; }
C=main/docs/rebarx/cases
for d in $C/[0-9]*; do n=$(basename $d | cut -c1-2); [ $n = 13 ] || r $n $d/*.xlsx; done; wait
r 02-p75 $C/02*/*.xlsx Pitch=75; r 02-p50 $C/02*/*.xlsx Pitch=50; for v in tight-rings short-zone short-bars; do r $v v/$v.xlsx; done; r 06-ring300 $C/06*/*.xlsx Spacing=300; r 04-ring150 $C/04*/*.xlsx Spacing=150; wait

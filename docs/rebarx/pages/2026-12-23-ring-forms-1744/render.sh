# usage: bash render.sh. out/<form>-<case>: T today; A, B the details; C, D, E the spacing (with A's details); F, G the marks (A's details, C's spacing)
r() { local f=$1 n=$2; shift 2; ( env "$@" python -X utf8 -P runcase.py main bin/Cases.exe $(ls cases/$n*/*.xlsx | head -1) out/$f-${n%-} || echo "$f $n FAIL" ) & }
r T 04-; r T 06-; r T 15-; r T 15b
for n in 04- 06-; do r A $n RXDETAIL=A; r B $n RXDETAIL=B; r F $n RXDETAIL=A RXSPACE=C RXMERGE=1; r G $n RXDETAIL=A RXSPACE=C; done
wait
for n in 04- 15- 15b; do for f in C D E; do r $f $n RXDETAIL=A RXSPACE=$f; done; done; wait

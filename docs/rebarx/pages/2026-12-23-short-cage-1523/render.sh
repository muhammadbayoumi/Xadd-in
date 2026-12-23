# usage: bash render.sh. T, A, B, C draw CS-01 as it is; D, E, F draw A with half its piles 1.5 m deeper; AL and BL draw A and B
# with every toe at -31.5 (a 30 m pile), for the cage's height alone.
one="-13.5=S1-1 TO S1-12"; two="-13.5=S1-1 TO S1-6;-15.0=S1-7 TO S1-12"
for o in T A B C D E F AL BL; do ( s=${o:0:1}; t=$one; case $o in D|E|F) s=A; t=$two;; AL|BL) t="-31.5=S1-1 TO S1-12";; esac
 RXLOG=log-$o RXSHAFT=$s RXMANY=$o RXTOES="$t" bin/Harness.exe out/$o > out-$o.log 2>&1 || { echo "$o FAIL"; tail -5 out-$o.log; } ) & done; wait

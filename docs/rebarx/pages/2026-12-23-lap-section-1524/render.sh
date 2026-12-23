# usage: bash render.sh. C is today's cut with the section callouts and title this page adds to every form.
for o in C A B; do ( RXOPT=A RXCUT=$o RXCUTLOG=cuts-$o bin/Harness.exe out/$o > out-$o.log 2>&1 || { echo "$o FAIL"; tail -5 out-$o.log; } ) & done; wait

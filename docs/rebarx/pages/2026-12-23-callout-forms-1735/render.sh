# usage: bash render.sh  (from this folder; main/ is the patched export, bin/ and bin2/ the two harnesses)
rm -f log-*; for o in T A B C D; do ( RXLOG=log-$o-case01 RXOPT=$o bin/Cases.exe run t01.json out/$o/case01 > out/$o/c.log 2>&1 || echo "$o case FAIL"; RXLOG=log-$o-cs09 RXOPT=$o bin2/Harness.exe out/$o/cs > out/$o/h.log 2>&1 || echo "$o cs FAIL" ) & done; wait

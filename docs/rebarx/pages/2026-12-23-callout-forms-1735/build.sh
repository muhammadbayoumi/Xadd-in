# usage: bash build.sh <repo with 89f7eed5>: exports main's drawing code again, patches it, builds both harnesses
set -e; SP=$PWD; (cd "$1" && git archive 89f7eed5 modules/rebarx/mbi.rebarx.ui/Drawing) | tar -x -C main; python -P patch.py main
P=main/docs/rebarx/pages/2026-12-22-pile-case-studies/harness/Harness.csproj; Q=main/docs/rebarx/cases/harness/Cases.csproj
dotnet build $Q -p:REPO=$SP/main -o $SP/bin -v q -nologo -clp:ErrorsOnly | grep -E "error|succeeded"|sort -u; dotnet build $P -p:REPO=$SP/main -o $SP/bin2 -v q -nologo -clp:ErrorsOnly | grep -E "error|succeeded"|sort -u

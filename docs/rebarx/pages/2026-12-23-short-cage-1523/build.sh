# usage: bash build.sh <repo with 57431699>: exports main's drawing code again, patches it, builds the harness
set -e; SP=$PWD; (cd "$1" && git archive 57431699 modules/rebarx/mbi.rebarx.ui/Drawing) | tar -x -C main; python -P patch.py main
dotnet build main/docs/rebarx/pages/2026-12-22-pile-case-studies/harness/Harness.csproj -p:REPO=$SP/main -o $SP/bin -v q -nologo -clp:ErrorsOnly | grep -E "error|succeeded" | sort -u

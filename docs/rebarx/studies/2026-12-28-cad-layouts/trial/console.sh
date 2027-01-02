# usage: console.sh <drawing> <script> <log> [seconds]: AutoCAD 2026's console on a copy, no window
export __COMPAT_LAYER="~ HIGHDPIAWARE" MSYS_NO_PATHCONV=1
timeout ${4:-90} "/c/Program Files/Autodesk/AutoCAD 2026/accoreconsole.exe" /i "$(cygpath -w "$PWD/$1")" /s "$(cygpath -w "$PWD/$2")" /l en-US > "$3.raw" 2>&1 < /dev/null; echo "exit $?"
python -X utf8 -c "
import sys;b=open(sys.argv[1],'rb').read();t=b.decode('utf-16le','replace') if b[1:2]==b'\0' else b.decode('utf8','replace');open(sys.argv[2],'w',encoding='utf8').write(t.replace('\x08','').replace('\r',''))" "$3.raw" "$3"

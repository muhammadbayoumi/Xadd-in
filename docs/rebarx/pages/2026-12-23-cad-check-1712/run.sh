# usage: run.sh <drawing> <script> <log>: TrueView's console on a copy; DPI-aware for this process only
export __COMPAT_LAYER=HIGHDPIAWARE MSYS_NO_PATHCONV=1
timeout ${T:-60} "/c/Program Files/Autodesk/DWG TrueView 2027 - English/accoreconsole.exe" /i "$(cygpath -w "$PWD/$1")" /s "$(cygpath -w "$PWD/$2")" /l en-US > $3.raw 2>&1 < /dev/null; echo "exit $?"
python -X utf8 -c "
import sys;b=open(sys.argv[1],'rb').read();t=b.decode('utf-16le','replace') if b[1:2]==b'\0' else b.decode('utf8','replace');open(sys.argv[2],'w',encoding='utf8').write(t.replace('\x08','').replace('\r',''))" $3.raw $3

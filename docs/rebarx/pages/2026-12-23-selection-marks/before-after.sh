export MSYS_NO_PATHCONV=1
cd "$SD/card-wt" || exit 1
git fetch -q origin
for s in $1; do
  [ $s = before ] && c=1d104e08c213d2d59111615f6da8bf1fc8a43d3d || c=origin/claude/1887-selection-marks
  git switch -q --detach "$c" || exit 1; echo "$s $(git log --oneline -1 | cat)"
  python -I -X utf8 docs/rebarx/pages/2026-12-22-grid-look/task3/capture_patch.py . || exit 1
  python -I -X utf8 -c "import runpy,sys; runpy.run_path(sys.argv[1])" "$SD/s1887/patch.py" || exit 1
  sed -i 's/^\( *\)PaintMarkers(picture, area.Location, placed);/\1\/\/ no markers/' tools/gallery/Capture.cs
  dotnet build tools/gallery -c Release -v q --nologo 2>&1 | grep -E "error" | head -5
  powershell -NoProfile -ExecutionPolicy Bypass -File "$(cygpath -w "$SD/s1887/capture.ps1")" -Out "$(cygpath -w "$SD/s1887")\\$2$s"
  git checkout -- tools/gallery platform
done
git status --short; ls "$SD/s1887/$2before" "$SD/s1887/$2after" | head -30

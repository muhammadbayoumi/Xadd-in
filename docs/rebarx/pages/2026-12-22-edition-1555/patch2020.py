"""#1555's option: RebarX as it would print under BS 8666:2020, made on an exported copy of main (36195a5f) only.
Three edits, each must match exactly once: shape 75 gains 2020 Table 5's + 25 mm, the reference's name, and the H note
per 2020 Table 1 (H = B500A, B500B or B500C up to 12 mm; B500B or B500C above 12 mm)."""
import pathlib, sys
root = pathlib.Path(sys.argv[1])
core = root / "modules/rebarx/mbi.rebarx.core"
edits = [
    (core / "PileScheduleBuilder.cs",
     "return BarCutting.RoundUp(Math.PI * centre + LapLength(BarRole.Ring, dr), _step);",
     "return BarCutting.RoundUp(Math.PI * centre + LapLength(BarRole.Ring, dr) + 25, _step);"),
    (core / "Results.cs", 'return "BS 8666:2005";', 'return "BS 8666:2020";'),
    (core / "SheetNotes.cs",
     'letter + ": STEEL GRADE " + Grades(type.ShapeReference) + ".",',
     'letter + ": STEEL GRADE B500A, B500B OR B500C TO BS 4449 UP TO 12 mm,", " B500B OR B500C ABOVE 12 mm.",'),
]
for path, old, new in edits:
    text = path.read_text(encoding="utf-8-sig")
    if text.count(old) != 1:
        sys.exit(f"{path.name}: the text to change is found {text.count(old)} times, not once")
    path.write_text(text.replace(old, new), encoding="utf-8")
    print("patched", path.name)

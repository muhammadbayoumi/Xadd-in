"""#1556's note options, made on an exported copy of main (36195a5f) that already carries patch2020.py, never on the
repository. Each changes sheet note 2 at a length step that is not a multiple of 25 mm (BS 8666:2020 7.2, 2005 7.1);
at 25 mm the note is left as it is.

    python patch1556.py <copy> A    note 2 names only what follows BS 8666: its shape codes and its steel notation
    python patch1556.py <copy> B    note 2 keeps the claim, and names the rounding as its exception
"""
import pathlib
import sys

root, variant = pathlib.Path(sys.argv[1]), sys.argv[2]
OLD = '"THIS SCHEDULE COMPLIES WITH " + BarShapes.Name(type.ShapeReference) + ".",'
NEW = {
    "A": '(preferences.CutLengthStep % 25 == 0 ? "THIS SCHEDULE COMPLIES WITH " : "SHAPE CODES AND STEEL NOTATION TO ")'
         ' + BarShapes.Name(type.ShapeReference) + ".",',
    "B": '"THIS SCHEDULE COMPLIES WITH " + BarShapes.Name(type.ShapeReference) + (preferences.CutLengthStep % 25 == 0'
         ' ? "." : ", EXCEPT THAT CUT LENGTHS ARE ROUNDED UP TO " + Number(preferences.CutLengthStep, "0")'
         ' + " mm, NOT 25 mm."),',
}[variant]
path = root / "modules/rebarx/mbi.rebarx.core/SheetNotes.cs"
text = path.read_text(encoding="utf-8-sig")
if 'return "BS 8666:2020";' not in (root / "modules/rebarx/mbi.rebarx.core/Results.cs").read_text(encoding="utf-8-sig"):
    sys.exit("the copy does not carry patch2020.py")
if text.count(OLD) != 1:
    sys.exit(f"SheetNotes.cs: note 2 is found {text.count(OLD)} times, not once")
path.write_text(text.replace(OLD, NEW), encoding="utf-8")
print("patched note 2:", variant)

"""Checks that each earlier break's text is still in the file it breaks, once, at the head (1299c round 8).
Usage: python -I -X utf8 check_breaks.py <worktree> <scratch folder>"""
import ast, pathlib, sys

root, scratch = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
files = {
    "row": (root / "platform/mbi.platform/Window/ChoiceRow.cs").read_bytes().decode("utf-8"),
    "content": (root / "modules/rebarx/mbi.rebarx.ui/RebarXContent.cs").read_bytes().decode("utf-8"),
}
for extra in ["modules/rebarx/mbi.rebarx.ui/RebarXEditing.cs", "modules/rebarx/mbi.rebarx.ui/RebarXCage.cs"]:
    p = root / extra
    if p.exists():
        files[extra] = p.read_bytes().decode("utf-8")
bad = 0
for name in ["r6_break.py", "r7_break.py", "r8_break.py", "r9_break.py", "r10_break.py", "mass_break.py"]:
    tree = ast.parse((scratch / name).read_text(encoding="utf-8"))
    g = {"CRLF": "\r\n"}
    for node in tree.body:
        # Every top-level import and constant up to where the script reads its arguments.
        if "sys.argv" in ast.unparse(node):
            break
        if isinstance(node, (ast.Assign, ast.Import, ast.ImportFrom)):
            exec(compile(ast.Module([node], []), name, "exec"), g)
    for key, spec in g["BREAKS"].items():
        old = spec[1] if len(spec) == 3 else spec[-2]
        counts = {f: t.count(old) for f, t in files.items()}
        hit = sum(counts.values())
        if hit != 1:
            bad += 1
            print("%s %s: %s | %r" % (name, key, counts, old[:120]))
    print(name, "checked", len(g["BREAKS"]))
print("not once:", bad)

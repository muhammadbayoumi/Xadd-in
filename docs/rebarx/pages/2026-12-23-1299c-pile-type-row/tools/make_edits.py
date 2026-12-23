"""Writes round 8's edit file for the page's builder: the change from build-r7.py to build-r8.py, as apply_edits.py takes
it (#1299c, round 8).

    python -I -X utf8 make_edits.py <build-r7.py> <build-r8.py> <r8-page.txt>

Each edit is one of difflib's hunks, with lines of context around it, its OLD the old file's lines and its NEW the new
file's. apply_edits.py applies an edit only where its OLD occurs exactly once in the text as the edits before it left
it, so the context grows until every OLD does. The file is written only when applying it to build-r7.py, the same way
apply_edits.py does, gives build-r8.py byte for byte (line ends aside, which apply_edits.py keeps as the target has them).
"""
import difflib
import pathlib
import sys

old_path, new_path, out_path = (pathlib.Path(x) for x in sys.argv[1:4])
old_raw, new_raw = old_path.read_bytes().decode("utf-8"), new_path.read_bytes().decode("utf-8")
if ("\r\n" in old_raw) != ("\r\n" in new_raw):
    sys.exit("the two builders have different line ends")
old = old_raw.replace("\r\n", "\n").splitlines(keepends=True)
new = new_raw.replace("\r\n", "\n").splitlines(keepends=True)
if any(l.startswith("@@@ ") for l in old + new):
    sys.exit("a line starts with the edit file's own mark")


def edits_for(context):
    found = []
    for group in difflib.SequenceMatcher(None, old, new, autojunk=False).get_grouped_opcodes(context):
        i1, i2 = group[0][1], group[-1][2]
        j1, j2 = group[0][3], group[-1][4]
        found.append(("round 8, build-r7.py lines %d-%d" % (i1 + 1, i2), "".join(old[i1:i2]), "".join(new[j1:j2])))
    return found


def apply(edits):
    text = "".join(old)
    for name, o, n in edits:
        if not o or text.count(o) != 1:
            return None
        text = text.replace(o, n)
    return text


for context in (3, 4, 6, 8, 12, 16, 24):
    edits = edits_for(context)
    if apply(edits) == "".join(new):
        break
else:
    sys.exit("no context makes every edit's old lines occur once")

spec = "".join("@@@ EDIT %s\n@@@ OLD\n%s@@@ NEW\n%s@@@ END\n" % (name, o if o.endswith("\n") else o + "\n",
                                                                n if (n.endswith("\n") or not n) else n + "\n")
               for name, o, n in edits)
out_path.write_bytes(spec.encode("utf-8"))
print("%d edits, %d lines of context, written to %s" % (len(edits), context, out_path))

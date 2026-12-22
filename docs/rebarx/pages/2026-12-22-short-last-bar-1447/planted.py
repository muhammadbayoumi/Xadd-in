"""Planted errors: each must stop the build. python -I planted.py (from this folder)."""
import copy
import json
import pathlib
import re
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import build as b  # noqa: E402

sys.stdout.reconfigure(encoding="utf-8")

dump = json.loads((b.HERE / "dump.json").read_text(encoding="utf-8"))
title, lead, body, asked, V, N, issues = b.build(dump)
page = b.TEMPLATE.read_text(encoding="utf-8")
for name, text in {"LANG": "en", "DIR": "ltr", "PAGE_TITLE": "t", "TITLE": title, "REVS": b.REVISIONS,
                   "LEAD": lead, "BODY": body, "LAYOUT_CHECK": ""}.items():
    page = page.replace("{{" + name + "}}", text)
b.check(page, V, N, issues)          # the clean page passes

planted = {
    "a wrong value": page.replace('data-key="zone1.dkg">−129.5<', 'data-key="zone1.dkg">−129.6<', 1),
    "a typed number": page.replace("<h2>Why the core cut them</h2>", "<h2>Why the core cut them, 2 bars</h2>", 1),
    "a dropped warning": re.sub(r'<p class="warning" data-issue="zone2:0">.*?</p>', "", page, count=1),
    "a wrong mark": page.replace('data-name="mark:zone1">p-03<', 'data-name="mark:zone1">p-05<', 1),
    "a key never given": page.replace('data-key="base.kg"', 'data-key="base.kgx"', 1),
    # Revision 2: the messages' suggestions and the standing piles.
    "a suggestion off by 100": page.replace('data-key="2A.p02.z1">9,500<', 'data-key="2A.p02.z1">9,400<', 1),
    "a typed number in a standing pile": page.replace("After <b>g</b> · couplers", "After <b>g</b> · 30 couplers", 1),
}
failed = 0
for what, bad in planted.items():
    if bad == page:
        print(f"NOT PLANTED: {what}")
        failed += 1
        continue
    try:
        b.check(bad, V, N, issues)
        print(f"NOT CAUGHT: {what}")
        failed += 1
    except b.BuildError as error:
        print(f"caught {what}: {str(error).splitlines()[1].strip()}")

dumps = {}
d = copy.deepcopy(dump)
d["variants"]["zone1"]["inputs"]["zones"][0]["to"] = 9600
dumps["change a's zone end off by 100"] = d
d = copy.deepcopy(dump)
d["variants"]["stock13200"]["inputs"]["stock"] = 13000
dumps["change d's stock not the T20 run"] = d
d = copy.deepcopy(dump)
d["variants"]["base"]["issues"][0]["rule"] = "S-02"
dumps["a rule the page does not word"] = d
d = copy.deepcopy(dump)
d["variants"]["zone1"]["issues"] = copy.deepcopy(d["variants"]["base"]["issues"])
dumps["change a with a warning the page says is gone"] = d
for what, bad in dumps.items():
    try:
        b.build(bad)
        print(f"NOT CAUGHT: {what}")
        failed += 1
    except b.BuildError as error:
        print(f"caught {what}: {str(error).splitlines()[0][:110]}")
print("all caught" if not failed else f"{failed} not caught")
sys.exit(1 if failed else 0)

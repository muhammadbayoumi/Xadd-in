"""Builds the BBS page from the RebarX model.

    python -I build.py <repo> template.html index.html

The schedule comes from tools/rebarx/pile_model.py: the study's example P1 (its case example-p1) and a second type P2
added on this page, three times: as entered; with P2's spiral zone ending 1000 mm short of its cage, which stops P2's
spiral with Z-01; and with that Error fixed the other way, by cutting P2's cage to where its spiral ends. The rules'
names come from modules/rebarx/mbi.rebarx.core/Issues.cs. The asserts stop the build if the model ever gives other
numbers than the page says.
"""
import copy
import json
import os
import re
import sys

REPO, TEMPLATE, OUT = sys.argv[1], sys.argv[2], sys.argv[3]
sys.path.insert(0, os.path.join(REPO, "tools", "rebarx"))
import pile_model as m  # noqa: E402

ISSUES = open(os.path.join(REPO, "modules", "rebarx", "mbi.rebarx.core", "Issues.cs"), encoding="utf-8").read()
RULES = {rid: re.sub(r"(?<!^)(?=[A-Z])", " ", name).capitalize()
         for name, rid in re.findall(r'public const string (\w+) = "([A-Z]-\d\d)";', ISSUES)}
LETTER = {"longitudinal": "L", "spiral": "S", "ring": "R"}
TABLE = {"longitudinal": "Longitudinal zones", "spiral": "Spiral zones", "ring": "Ring zones"}
CAGE, SHORT = 12000.0, 11000.0   # P2's cage, and where its spiral zone ends in the case with the Error

example = next(c for c in m.cases() if c["id"] == "example-p1")["input"]


def project(spiral_to):
    """The example P1 and a second type P2: D 900, 12 piles, 12T20 over its 12 m cage, T10 at 150, T16 rings at 2 m."""
    c = copy.deepcopy(example)
    c["types"].append(dict(mark="P2", diameter=900.0, cover=75.0, cageLength=CAGE, piles=12))
    c["longitudinal"].append({"type": "P2", "from": 0.0, "to": CAGE, "count": 12, "bar": 20.0})
    c["spiral"].append({"type": "P2", "from": 0.0, "to": spiral_to, "bar": 10.0, "pitch": 150.0})
    c["ring"].append({"type": "P2", "from": 0.0, "to": CAGE, "bar": 16.0, "spacing": 2000.0})
    c["piles"] += m.grid("Q", "P2", 12, x0=1100.0, y0=2100.0)
    return c


def cut_cage(c, to):
    """The other fix for P2's Z-01: its cage, and the zones that reach its bottom, end where its spiral ends."""
    c = copy.deepcopy(c)
    for t in c["types"]:
        if t["mark"] == "P2":
            t["cageLength"] = to
    for table in ("longitudinal", "ring"):
        for z in c[table]:
            if z["type"] == "P2":
                z["to"] = min(z["to"], to)
    return c


def view(c):
    """The schedule as the page draws it, with each bar's mark in a series per bar type beside the core's own."""
    r = m.schedule(c)
    types = []
    for t in r["types"]:
        seen = {}
        bars = []
        for b in t["bars"]:
            seen[b["role"]] = seen.get(b["role"], 0) + 1
            bars.append(dict(mark=b["mark"], markRole="%s-%s%02d" % (t["type"], LETTER[b["role"]], seen[b["role"]]),
                             role=b["role"], code=b["code"], bar=b["bar"], length=b["length"], perPile=b["perPile"],
                             piles=b["piles"], total=b["total"], A=b["A"], B=b["B"], C=b["C"], frm=b["from"], to=b["to"],
                             kgPerM=m.kg_per_m(b["bar"]), kgEach=b["kgEach"], kgTotal=b["kgTotal"]))
        types.append(dict(mark=t["type"], piles=t["piles"], stopped=[k for k, ok in t["computed"].items() if not ok],
                          kgPerPile=t["kgPerPile"], kgTotal=t["kgTotal"], bars=bars))
    issues = [dict(rule=i["rule"], severity=i["severity"], words=RULES[i["rule"]], **i["data"]) for i in r["issues"]]
    return dict(types=types, issues=issues, kgTotal=r["kgTotal"])


ok, err, fixed = view(project(CAGE)), view(project(SHORT)), view(cut_cage(project(SHORT), SHORT))

assert ok["issues"] == [] and [len(t["bars"]) for t in ok["types"]] == [8, 4]
assert [b["mark"] for b in ok["types"][1]["bars"]] == ["P2-01", "P2-02", "P2-03", "P2-04"]
assert err["issues"] == [dict(rule="Z-01", severity="Error", words="Zones do not cover", type="P2", role="spiral",
                              problem="uncovered", **{"from": SHORT, "to": CAGE})], err["issues"]
assert err["types"][1]["stopped"] == ["spiral"] and err["types"][0]["stopped"] == []
# Today's numbering moves P2's rings from P2-04 to P2-02 while the Error stands; the series per bar type keeps P2-R01.
assert [(b["mark"], b["markRole"]) for b in err["types"][1]["bars"]] == [("P2-01", "P2-L01"), ("P2-02", "P2-R01")]
assert ok["types"][1]["bars"][3]["markRole"] == "P2-R01" and ok["types"][1]["bars"][3]["mark"] == "P2-04"
assert round(ok["kgTotal"], 1) == 47218.2 and round(ok["types"][0]["kgTotal"], 1) == 41039.6
assert round(err["types"][1]["kgTotal"], 1) == 4675.2 and round(err["kgTotal"], 1) == 45714.9
# Either fix clears the Error, and the second one changes a bar the Error did not stop.
before, after = ok["types"][1]["bars"][0], fixed["types"][1]["bars"][0]
assert fixed["issues"] == [], fixed["issues"]
assert before["mark"] == after["mark"] == "P2-01" and (before["length"], after["length"]) == (12000, 11000)

page = open(TEMPLATE, encoding="utf-8").read()
for key, value in (("SPIRAL_TO", int(CAGE)), ("CAGE_TO", int(SHORT)), ("LEN_BEFORE", before["length"]),
                   ("LEN_AFTER", after["length"])):
    assert page.count("{{%s}}" % key) == 1, key
    page = page.replace("{{%s}}" % key, str(value))
data = json.dumps(dict(ok=ok, err=err, tables=TABLE), ensure_ascii=False, separators=(",", ":"))
assert page.count("{{DATA}}") == 1 and "{{" not in page.replace("{{DATA}}", "")
open(OUT, "w", encoding="utf-8", newline="\n").write(page.replace("{{DATA}}", data.replace("</", "<\\/")))
print("wrote", OUT)

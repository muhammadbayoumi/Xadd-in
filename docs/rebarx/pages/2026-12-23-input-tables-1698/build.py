"""Builds the owner's page for #1698: four choices about the input tables, v26 first.
Colours and sizes of the concept come from measure.py's output (v26 in Edge); the window's from its pinned tokens.
usage: python -X utf8 build.py <folder with measured-light.json and measured-dark.json> <out.html>"""
import json, sys, os
SRC, OUT = sys.argv[1], sys.argv[2]
sys.path.insert(0, SRC)
M = {t: json.load(open(os.path.join(SRC, f"measured-{t}.json"), encoding="utf-8")) for t in ("light", "dark")}
def look(t):
    p, c = M[t][t + "-piles"]["tables"][0], M[t][t + "-cage"]["tables"][1]
    line = lambda s: s.split()[-1]
    return dict(page=M[t][t + "-piles"]["mainGround"], card=p["card"]["ground"], edge=line(p["card"]["bTop"]), band=p["th"]["ground"],
                hword=p["th"]["text"], hrule=line(p["th"]["bBottom"]), ink=p["cellRest"]["text"], line=line(p["cellRest"]["bBottom"]),
                sel=p["rowCur"]["ground"], bar="#AE5630" if t == "light" else "#D97757", box=line(c["input"]["bTop"]), soft=c["der"]["text"], faint=p["lastRowCell"]["text"])
L, D = look("light"), look("dark")
# The bar's colour is read from the measured shadow, so the typed pair above cannot drift from it.
for t, v in (("light", L), ("dark", D)):
    n = [int(x) for x in M[t][t + "-piles"]["tables"][0]["rowCur"]["shadow"].split("(")[1].split(")")[0].split(",")[:3]]
    assert "#%02X%02X%02X" % tuple(n) == v["bar"], (t, n)
# The window's nearest band: Clay muted over card (OxygenTokens.g.cs, clay.light and clay.dark).
def over(base, argb):
    a = (argb >> 24) / 255; b = [int(base[i:i + 2], 16) for i in (1, 3, 5)]
    return "#%02X%02X%02X" % tuple(round(o * a + x * (1 - a)) for o, x in zip(((argb >> 16) & 255, (argb >> 8) & 255, argb & 255), b))
L["near"], D["near"] = over(L["card"], 0x0D1F1E1D), over(D["card"], 0x0FFAF9F5)
assert (L["near"], D["near"]) == ("#F4F4F3", "#3C3C3A")
p = M["light"]["light-piles"]["tables"][0]; c = M["light"]["light-cage"]["tables"][1]["input"]
assert (p["th"]["h"], p["cellRest"]["h"], p["card"]["rad"], c["w"], c["h"], c["rad"]) == (34, 34, "12px", 70, 28, "8px")
assert round(p["first"]["w"]) == 34
css = lambda v: ";".join(f"--{k}:{x}" for k, x in v.items())
html = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "template.html"), encoding="utf-8").read()
for k, v in {"@@LIGHT@@": css(L), "@@DARK@@": css(D), "@@BAND_L@@": L["band"], "@@BAND_D@@": D["band"], "@@NEAR_L@@": L["near"], "@@NEAR_D@@": D["near"]}.items():
    assert k in html, k
    html = html.replace(k, v)
assert "@@" not in html
open(OUT, "w", encoding="utf-8", newline="\n").write(html)
print("ok", len(html), "\nlight", L, "\ndark", D)

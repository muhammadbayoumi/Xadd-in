"""Builds index.html: the web window's frame (F0 of Xadd-in #1969), live and as pictures.

usage: python -X utf8 build.py <oxygen checkout at v0.1.4> <Xadd-in checkout>
Colours come from Oxygen's packs, icons from LucideIcons.cs, numbers and drawings from case 12 of docs/rebarx/cases.
"""
import json, os, re, sys
OX, XA = sys.argv[1], sys.argv[2]
HERE = os.path.dirname(os.path.abspath(__file__))
rd = lambda *p: open(os.path.join(*p), encoding="utf-8").read()

# ---- the packs, by the names PackVariables gives them
def css(v):
    a = v.get("alpha", 1)
    return v["hex"] + ("" if a == 1 else "%02x" % round(a * 255))
src = rd(XA, "platform/mbi.platform/Drawing/DrawingPalettes.cs")
def roles(name):
    part = src.split("> %s = " % name)[1].split("};")[0]
    return {k.replace(".", "-"): "#" + v.lower() for k, v in re.findall(r'\["(drawing[^"]*)"\] = 0x([0-9A-F]{6})', part)} | {"drawing-concrete-area": "#" + re.search(r"\[ConcreteArea\] = 0x([0-9A-F]{6})", part)[1].lower()}
packs = {}
for system, look in (("clay", "clay"), ("supabase", "mint")):
    for mode in ("light", "dark"):
        c = {k: css(v["$value"]) for k, v in json.loads(rd(OX, "dist/packs/%s.%s.tokens.json" % (system, mode)))["color"].items() if not k.startswith("$")}
        d = roles("LightRoles" if mode == "light" else "DarkRoles")
        if mode == "dark":
            d |= {"drawing-" + r: c["foreground"] for r in ("annotation", "section-cut", "structure")}
        d |= {"drawing-paper": c["background"], "drawing-ink": c["foreground"], "drawing-selection": c["brand-link"], "drawing-focus": c["ring"]}
        packs["%s.%s" % (look, mode)] = "".join("--color-%s:%s;" % i for i in c.items()) + "".join("--%s:%s;" % i for i in d.items())

# ---- the icons, from the window's own list
icons = {}
for name, shapes in re.findall(r'\{ "([a-z0-9-]+)", new\[\] \{ (.*?) \} \},', rd(XA, "platform/mbi.platform/Window/LucideIcons.cs")):
    out = ""
    for e in re.findall(r'"([^"]+)"', shapes):
        kind, _, a = e.partition(" ")
        n = a.split()
        out += {"path": lambda: '<path d="%s"/>' % a, "line": lambda: '<path d="M%s %sL%s %s"/>' % tuple(n), "circle": lambda: '<circle cx="%s" cy="%s" r="%s"/>' % tuple(n),
                "rect": lambda: '<rect x="%s" y="%s" width="%s" height="%s" rx="%s"/>' % tuple(n), "polyline": lambda: '<path d="M%s"/>' % a}[kind]()
    icons[name] = out

# ---- case 12: its numbers and its elevations
f = json.loads(rd(HERE, "data/facts.json"))
mass = {}
for r in f["bbs"]["rows"]:
    mass[r[0]] = mass.get(r[0], 0) + r[11]
types = [dict(mark=t["mark"], diameter=t["diameter"], cover=t["cover"], cage=t["cage"], piles=t["piles"], each=t["kg_per_pile"], mass=round(mass[t["mark"]], 1)) for t in f["types"]]
for t in types:
    assert abs(t["each"] * t["piles"] - t["mass"]) < .2, t
bars = [[r[1], r[2], r[3], r[4], r[5], r[6], r[7], r[11]] for r in f["bbs"]["rows"]]
drawings, view = {}, {}
for t in types:
    m = t["mark"]
    s = rd(HERE, "data/%s - Sheet 2.svg" % m)
    g = next(x for x in re.findall(r"<g clip-path=[^>]*>(.*?)</g>", s, re.S) if "ELEVATION " + m in x)
    body = re.search(r'<path data-entity="type:%s" fill="var\(--drawing-concrete,[^>]* d="M([\d.]+) ([\d.]+)L([\d.]+) [\d.]+L[\d.]+ ([\d.]+)' % m, g)
    x0, y0, x1, y1 = map(float, body.groups())
    view[m] = [51, 31, 178, 548]
    out, last = [], None
    for e in re.findall(r"<text.*?</text>|<[^>]+/>", g, re.S):
        if e.startswith("<text"):
            x, y, size, wide = (float(re.search(r'\b%s="([-\d.]+)"' % k, e)[1]) for k in ("x", "y", "font-size", "textLength"))
            if x < 51 or "ELEVATION" in e or "rotate" in e:
                continue
            # where a label holds on: its end at the pile's left, its middle over the pile, its start at the right
            fx = x + wide if x + wide < x0 + 1 else x + wide / 2 if x1 > x + wide / 2 > x0 else x
            fy = y - size * .35
            put = ' data-put="%.2f %.2f"' % (x1 + 2, fy + 1) if "SOFFIT" in e else ""
            if last and abs(last[0] - x) < .01 and 0 < y - last[1] < 7:
                fy = last[2]
            last = (x, y, fy)
            e = e.replace("<text ", '<text%s data-x="%.2f" data-y="%.2f" ' % (put, fx, fy))
        else:
            d = re.search(r' d="M([\d.]+) ([\d.]+)', e)
            if d and float(d[1]) < 45:
                continue
        out.append(e)
    drawings[m] = '<svg xmlns="http://www.w3.org/2000/svg" fill="none" stroke-linecap="round" stroke-linejoin="round" font-family="Segoe UI, system-ui, sans-serif">%s</svg>' % "".join(out)

js = lambda v: json.dumps(v, ensure_ascii=False, separators=(",", ":")).replace("</", "<\\/")
data = "const PACKS=%s;\nconst ICONS=%s;\nconst DATA=%s;\nconst VIEW=%s;\nconst DRAWINGS=%s;\n" % (js(packs), js(icons), js(dict(types=types, bars=bars)), js(view), js(drawings))
page = rd(HERE, "page.html")
for a, b in (("/*FRAME.CSS*/", rd(HERE, "frame.css")), ("/*DATA*/", data), ("/*FRAME.JS*/", rd(HERE, "frame.js")), ("/*PAGE.JS*/", rd(HERE, "page.js"))):
    assert page.count(a) == 1, a
    page = page.replace(a, b)
open(os.path.join(HERE, "index.html"), "w", encoding="utf-8", newline="\n").write(page)
print(len(page) // 1024, "KB,", len(icons), "icons,", {k: len(v) for k, v in drawings.items()}, types)

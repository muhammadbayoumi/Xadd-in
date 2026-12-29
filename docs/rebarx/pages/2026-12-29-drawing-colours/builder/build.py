"""Builds index.html, checks.md, question.md's numbers and the pictures, from what scenes.py and print_check.py left in the work folder.

usage: python -X utf8 build.py <work folder> [--no-pictures]
"""
import html
import itertools
import json
import os
import re
import subprocess
import sys

from colour import BLIND, contrast, difference, over
from options import BAND, LOOKS, MARGIN, NAMES, V26_LINE, WASH, roles
from scenes import HERE, REPO, WIDTH, read, room

PAGE = os.path.dirname(HERE)
CASES = ("small", "dense", "bundled", "two-sizes", "four-sizes")
LEAST = 3.0         # WCAG 2.2, 1.4.11, for a line.
NEAR = 10           # CIEDE2000 under this is called too near: this study's own line; no source sets one for thin lines.
SHOWN = ("today", "A", "B", "C")
TITLES = {
    "today": ("Today", "Rust bars, magenta spiral, teal rings, blue laps"),
    "A": ("A · {ink} bars, grey spiral", "Recommended. Rings a {deep} teal, laps stay blue"),
    "B": ("B · Near v26", "{ink} bars, thin orange spiral, {blue} rings, no concrete fill"),
    "C": ("C · Only the spiral changes", "Grey spiral. The bars stay rust"),
}


def titles(look):
    dark = look.endswith("dark")
    words = {"ink": "White" if dark else "Black", "deep": "lighter" if dark else "deeper", "blue": "purple" if look.startswith("supabase") else "blue"}
    return {o: [w.format(**words) for w in t] for o, t in TITLES.items()}


ROLE_WORDS = [
    ("bar-1", "Main bar, largest size"), ("bar-2", "Main bar, second size"), ("bar-3", "Main bar, third size"), ("bar-4", "Main bar, fourth size and smaller"),
    ("spiral", "Spiral"), ("ring", "Ring"), ("lap", "Lap of the main bars (a wash)"), ("concrete", "Concrete's outline"), ("concrete-area", "Concrete's fill (a wash)"),
    ("section-cut", "Section mark"), ("annotation", "Words, levels, dimensions; every pile on the plan"), ("bar", "A bar with no size: nothing in RebarX uses it"),
    ("alignment", "An alignment: nothing in RebarX uses it"), ("structure", "A structure: nothing in RebarX uses it"),
    ("link", "A link the canvas draws in today's window"), ("selection", "What is picked"), ("paper", "The paper"),
]
DECISIONS = [
    ("#457", "https://github.com/muhammadbayoumi/Xadd-in/issues/457", "2026-12-15",
     "A builder's task for the test pictures, with no words of the owner: the spiral #C2185B, apart from the laps' blue. It says colours exist only in the test pictures."),
    ("#149 stage 3", "https://github.com/muhammadbayoumi/Xadd-in/issues/149#issuecomment-7769594435", "2026-12-16",
     "«يتبع الثيم (مُوصى به)»: the drawing follows the theme. This is where the test palette became the window's, lightened for dark. The page they chose from warned that bars and lines differ by hue alone (#616)."),
    ("#623 Q1", "https://github.com/muhammadbayoumi/Xadd-in/issues/149#issuecomment-7799822625", "2026-12-17",
     "«هالة حول التحديد (مُوصى به)»: what is picked gets a halo of the paper. The bars' colours did not change, though the selection is 1.10:1 from them."),
    ("#623 Q2", "https://github.com/muhammadbayoumi/Xadd-in/issues/149#issuecomment-7799822625", "2026-12-17",
     "«هامش 3.10:1 (مُوصى به)»: every dark role at least 3.10:1 on the paper."),
    ("#149 stage 6", "https://github.com/muhammadbayoumi/Xadd-in/issues/149#issuecomment-7834551849", "2026-12-18",
     "«هامش 3.10 (مُوصى به)»: light concrete #938E81 (#672). «تغميق المساحة (مُوصى به)»: the dark concrete is recessed to #191917, every line on it 3.60:1 or more. RebarX does not do this today (#1273)."),
    ("#1106 Q1", "https://github.com/muhammadbayoumi/Xadd-in/issues/1106#issuecomment-7886138002", "2026-12-20",
     "«A1 black (Recommended)»: the sheet prints black, ISO 128-20 group 0.5, lines 0.25 and 0.5 mm."),
    ("#1313, 1", "https://github.com/muhammadbayoumi/Xadd-in/issues/1313#issuecomment-7905884133", "2026-12-21",
     "The spiral is drawn as it really is, everywhere: a helix, the front half solid and the back half dashed, the bar's width at scale. From «يجب الرسمم يكون حقيقى حتى لو فى section»."),
    ("#1258", "https://github.com/muhammadbayoumi/Xadd-in/issues/1258", "2026-12-21",
     "«Light grey fill (Recommended)»: concrete prints as a light grey wash, 35 %."),
    ("#1379 stage 3", "https://github.com/muhammadbayoumi/Xadd-in/issues/1379#issuecomment-7948907845", "2026-12-22",
     "«(c) Band at fit (Recommended)»: at the pane's fit each spiral zone draws as one band, and the true turns once zoomed in. Screen only. Not built (#1454)."),
    ("#1518 D", "https://github.com/muhammadbayoumi/Xadd-in/issues/1518#issuecomment-7963469031", "2026-12-22",
     "«D · خفيف في الواجهة (موصى به)»: the spiral prints 0.35 mm in Sheet 2's elevation and at the bar's width in the details. The window keeps the bar's width."),
    ("#2898", "https://github.com/muhammadbayoumi/Xadd-in/issues/2898", "2026-12-29",
     "«خلى A الافتراضى و b اخختيار فى settings»: a light band over the selected zone; coloured bars as a choice."),
]
CHANGES = {
    "A": ["The main bars take the ink, black on a light look and white on a dark one, and the three smaller sizes a deeper (in dark, a lighter) tone of today's green, purple and amber.",
          "The spiral takes a quiet grey. Its lines keep the bar's true width.", "The rings keep their teal, deeper in light and lighter in dark, so they are seen on a lap.",
          "Reopens the bars', the spiral's and the rings' values of #149 stage 3 and #623 Q2. The 3.10:1 margin itself is kept.",
          "Does what #149 stage 6 asked of the dark concrete, which RebarX does not do today (#1273)."],
    "B": ["Bars as in A. The spiral is v26's orange, 0.9 px at every zoom. Rings take the pack's info colour, laps the teal the rings had.",
          "The concrete keeps an outline and has no fill.",
          "Reopens the bar, spiral, ring and lap values of #149 stage 3 and #623 Q2, the concrete of #149 stage 6, and the true width of #1313, 1.",
          "Its turns stay true. v26 draws far fewer turns than the pile has, so B cannot look as light as v26."],
    "C": ["Only the spiral changes, to A's grey. Bars, rings and laps stay.",
          "Reopens the spiral's value of #149 stage 3 and #623 Q2 alone.",
          "Does what #149 stage 6 asked of the dark concrete.",
          "The bars stay almost the colour of what is picked in Clay."],
}


def value(options, role):
    return options[role][0]


def grounds(o):
    paper = value(o, "paper")
    area = paper if value(o, "concrete-area") == "transparent" else over(value(o, "concrete-area"), paper, WASH)
    return {"paper": paper, "concrete": area, "lap": over(value(o, "lap"), area, WASH)}


def checks(look, name, o, band):
    """Every ratio and difference of one option in one look, and its failures in words."""
    g = grounds(o)
    lit = over(band, g["concrete"], BAND[1])
    rows, fails = [], []
    for role in ("bar-1", "bar-2", "bar-3", "bar-4", "spiral", "ring"):
        c = value(o, role)
        # The band lies over the spiral, and under the rings and the main bars.
        on_band = contrast(over(band, c, BAND[1]) if role == "spiral" else c, lit)
        r = {"paper": contrast(c, g["paper"]), "concrete": contrast(c, g["concrete"]), "band": on_band}
        if role != "spiral":
            r["lap"] = contrast(c, g["lap"])
        rows.append((role, r))
    rows.append(("concrete", {"paper": contrast(value(o, "concrete"), g["paper"])}))
    sel = value(o, "selection")
    pairs = [("bar-1", "spiral"), ("spiral", "ring"), ("bar-1", "ring"), ("bar-1", "lap")] + list(itertools.combinations(["bar-1", "bar-2", "bar-3", "bar-4"], 2)) \
        + [(r, "selection") for r in ("bar-1", "bar-2", "bar-3", "bar-4", "spiral", "ring", "lap")]
    apart = []
    for a, b in pairs:
        ca, cb = value(o, a), g["lap"] if b == "lap" else value(o, b)
        apart.append(((a, b), [difference(ca, cb)] + [difference(ca, cb, k) for k in BLIND], contrast(ca, cb)))
    for role, r in rows:
        for ground, x in r.items():
            least = MARGIN if ground == "paper" else LEAST
            if x < least - .005:
                fails.append((role, ground, x))
    near = [(p, [k for k, d in zip(("normal", *BLIND), ds) if d < NEAR], min(ds)) for p, ds, _ in apart if min(ds) < NEAR]
    return {"rows": rows, "pairs": apart, "fails": fails, "near": near}


def inventory(work):
    """Where each role is drawn and how wide, read from the SVGs RebarX wrote, the scene code and the print palette."""
    places = {"Elevation": "*.elevation", "Sections": "*.section", "Page Drawing (Sheet 2)": "*.sheet2"}
    found = {}
    for place, mark in places.items():
        for f in os.listdir(os.path.join(work, "scenes")):
            if f.endswith(".svg") and mark[1:] in f:
                text = open(os.path.join(work, "scenes", f), encoding="utf-8").read()
                for kind, role, rest in re.findall(r'(stroke|fill)="var\(--drawing-([a-z0-9-]+),[^"]*"([^>]*)', text):
                    w = re.search(r'stroke-width="([\d.]+)"', rest) if kind == "stroke" else None
                    kinds = found.setdefault(role, {}).setdefault(place, set())
                    kinds.add(float(w.group(1)) if w else "fill")
    plan = set(re.findall(r"PileRoles\.(\w+)", read("modules/rebarx/mbi.rebarx.project/Drawing/SitePlan.cs")))
    assert plan == {"Annotation"}, plan
    found["annotation"]["Plan"] = {"fill"}
    return found


def native():
    """Today's window: the widths its scenes ask for, in screen pixels."""
    base = "modules/rebarx/mbi.rebarx.project/Drawing/"
    elevation, section, strokes = read(base + "ElevationScene.cs"), read(base + "SectionScene.cs"), read(base + "PileStrokes.cs")
    bar = re.search(r"BarWidth = ([\d.]+);", elevation).group(1)
    ring = re.search(r"Ring = new StrokeStyle\(PileRoles\.Ring, LineKind\.Solid, ([\d.]+), SizeUnit\.Device", strokes).group(1)
    line = re.search(r"Concrete = new StrokeStyle\(PileRoles\.Concrete, LineKind\.Solid, ([\d.]+), SizeUnit\.Device", strokes).group(1)
    cut = re.search(r"CutMark = new StrokeStyle\(PileRoles\.SectionCut, LineKind\.Solid, ([\d.]+), SizeUnit\.Device", elevation).group(1)
    turn = re.search(r"SpiralStroke = new StrokeStyle\(PileRoles\.Spiral, LineKind\.Solid, ([\d.]+), SizeUnit\.Device", section).group(1)
    assert "SizeUnit.World" in elevation and "BackShare = 0.7" in read(base + "Helix.cs")
    return {**{"bar-%d" % i: bar + " px" for i in range(1, 5)}, "ring": ring + " px", "concrete": line + " px", "section-cut": cut + " px",
            "lap": "filled", "spiral": "elevation: the bar's width at scale, back half 0.7 of it; section: " + turn + " px"}


def asserted(work):
    """What the page says of the code, held to the code."""
    assert "FillOpacity = %.2f;" % WASH in read("platform/mbi.drawing.core/Polygon.cs")
    v26 = read("docs/rebarx/pages/2026-12-16-piles-module-concept-v26/v26.html")
    assert 'stroke="var(--accent)" stroke-width="%s"' % str(V26_LINE).lstrip("0") in v26 and "--accent:#d97757" in v26
    assert "PageColours" not in read("platform/mbi.drawing.core/PrintPalette.cs")
    # The paper's writers cannot see the screen's palette: they have no reference to its assembly, and never name it.
    for project in ("mbi.drawing.core", "mbi.cad"):
        folder = os.path.join(REPO, "platform", project)
        assert "mbi.platform.csproj" not in read("platform/%s/%s.csproj" % (project, project))
        for root, dirs, files in os.walk(folder):
            dirs[:] = [d for d in dirs if d not in ("bin", "obj")]
            for f in files:
                if f.endswith(".cs"):
                    assert "DrawingPalettes" not in open(os.path.join(root, f), encoding="utf-8-sig").read(), f
    for f in ("platform/mbi.drawing.core/Pdf/SheetPdf.cs", "platform/mbi.cad/SheetCad.cs"):
        assert "DrawingPalette colours = PrintPalette.Colours();" in read(f)
    with open(os.path.join(work, "print-check.json"), encoding="utf-8") as fh:
        printed = json.load(fh)
    assert all(r["same with other colours"] for n, r in printed.items() if not n.endswith(".dwg"))
    # The page Drawing gives the sheet white paper and black words, and nothing for the bars; no page takes PackVariables.Print().
    sheet = re.search(r"\.drawing-body \.sheet \{(.*?)\}", read("platform/mbi.window.web/app/src/body/body.css"), re.S).group(1)
    assert "--drawing-paper: Canvas" in sheet and "bar" not in sheet and "spiral" not in sheet
    for root in ("platform", "modules", "mbiXaddin"):
        used = subprocess.run(["git", "-C", REPO, "grep", "-l", r"PackVariables\.Print()", "--", root], capture_output=True, text=True).stdout.split()
        assert not used, used
    # RebarX fills its concrete with the outline's role (#1273).
    assert not subprocess.run(["git", "-C", REPO, "grep", "-l", "ConcreteArea", "--", "modules/rebarx"], capture_output=True, text=True).stdout
    return len([n for n in printed if n.endswith(".pdf")]), len([n for n in printed if n.endswith(".dxf")])


def density(facts):
    """The spiral at the pane's fit, in CSS pixels: a turn at 100 and at 150 mm, and the line's width."""
    px = 96 / 25.4
    d = facts["dense"]
    return {"turn100": d["perMetre"] * .1 * px, "turn150": d["perMetre"] * .15 * px, "line": 12 * (d["right"] - d["left"]) / d["diameter"] * px,
            "small100": facts["small"]["perMetre"] * .1 * px, "smallline": 12 * (facts["small"]["right"] - facts["small"]["left"]) / 1200 * px}


def chip(c):
    return '<span class="chip"><i style="background:%s"></i>%s</span>' % (c, html.escape(c)) if c.startswith("#") else html.escape(c)


def cell(x, least):
    return '<td class="n%s">%.2f</td>' % (" fail" if x < least - .005 else "", x)


def word(role):
    return {"selection": "what is picked", "lap": "a lap's wash", "bar-1": "bar 1", "bar-2": "bar 2", "bar-3": "bar 3", "bar-4": "bar 4"}.get(role, role)


def check_tables(look, result):
    out = ['<div data-for="%s">' % look, "<h3>Contrast</h3><div class=scroll><table><tr><th>Line<th>On"]
    out += ["<th>" + html.escape(TITLES[o][0].split(" ·")[0]) for o in SHOWN]
    for i, (role, _) in enumerate(result["A"]["rows"]):
        for ground in result["A"]["rows"][i][1]:
            out.append("<tr><td>%s<td>%s" % (word(role), {"concrete": "the concrete", "band": "the band", "lap": "a lap", "paper": "the paper"}[ground]))
            out += [cell(result[o]["rows"][i][1][ground], MARGIN if ground == "paper" else LEAST) for o in SHOWN]
    out.append("</table></div><h3>Difference between two colours that meet (CIEDE2000: normal sight, then the worst of the three kinds of colour blindness)</h3>"
               "<div class=scroll><table><tr><th>Pair")
    out += ["<th>" + TITLES[o][0].split(" ·")[0] for o in SHOWN]
    for i, (pair, _, _) in enumerate(result["A"]["pairs"]):
        out.append("<tr><td>%s and %s" % (word(pair[0]), word(pair[1])))
        for o in SHOWN:
            ds = result[o]["pairs"][i][1]
            out.append('<td class="n%s">%.0f / %.0f</td>' % (" fail" if min(ds) < NEAR else "", ds[0], min(ds[1:])))
    out.append("</table></div></div>")
    return "".join(out)


def values_table(look, options):
    out = ['<div class=scroll data-for="%s"><table><tr><th>Role<th>Means' % look]
    out += ["<th>" + TITLES[o][0].split(" ·")[0] for o in SHOWN]
    for role, means in ROLE_WORDS[:9]:
        out.append("<tr><td><code>%s</code><td>%s" % (role, means))
        for o in SHOWN:
            c, source = options[o][role]
            out.append("<td>%s%s" % (chip(c), "" if source == "today" or o != "today" and c == value(options["today"], role) else "<br>" + re.sub("`(.+?)`", r"<code>\1</code>", html.escape(source))))
    return "".join(out) + "</table></div>"


def inventory_table(found, native_widths, packs, widths):
    rests = {"spiral": "#149 stage 3, #623 Q2; width #1313, 1 and #1518 D", "concrete": "#149 stage 6 (#672)", "concrete-area": "#149 stage 6; print #1258",
             "selection": "#149 stage 3, #623 Q1", "paper": "#149 stage 3", "annotation": "#149 stage 3", "structure": "#149 stage 3", "section-cut": "#457, #149 stage 3"}
    order = ("Elevation", "Sections", "Plan", "Page Drawing (Sheet 2)")
    out = ["<div class=scroll><table><tr><th>Role<th>Means<th>Clay light<th>Clay dark<th>Mint light<th>Mint dark<th>Shown in (mm in the web window)<th>Today's window<th>PDF, DWG, DXF<th>Rests on"]
    for role, means in ROLE_WORDS:
        where = []
        for place in order:
            kinds = found.get(role, {}).get(place)
            if kinds:
                w = sorted(k for k in kinds if k != "fill")
                span = "" if not w else " %g" % w[0] if len(w) == 1 else " %g to %g" % (w[0], w[-1])
                where.append(place + span + (" filled" if "fill" in kinds and not w else ""))
        full = "drawing." + re.sub(r"^bar-(\d)$", r"bar.\1", role).replace("concrete-area", "concrete.area")
        on_paper = "not drawn" if role in ("selection", "paper", "link", "bar", "alignment", "structure") else \
            "no: RebarX fills with <code>concrete</code>, which prints black at 35 %" if role == "concrete-area" else \
            "black, 0.35 mm in the elevation, the bar's width in details, 0.5 mm in sections" if role == "spiral" else \
            "black, %g mm" % widths[full] if full in widths else ""
        if role == "lap":
            on_paper = "black at 35 %"
        if role == "concrete":
            on_paper += "; the fill black at 35 %"
        if role in ("selection", "paper"):
            where = ["Elevation, Sections, Plan" + ("" if role == "selection" else "; the page Drawing has the system's white")]
        out.append("<tr><td><code>%s</code><td>%s" % (full, means))
        out += ["<td>" + chip(packs[look]["--drawing-" + role]) for look in LOOKS]
        out.append("<td>%s<td>%s<td>%s<td>%s" % ("; ".join(where) or "nowhere in RebarX", native_widths.get(role, ""), on_paper,
                                                rests.get(role, "#149 stage 3, #623 Q2")))
    return "".join(out) + "</table></div>"


def sheet_view(work):
    """The rectangle of Sheet 2 round the elevation's first metres, in the sheet's own millimetres, at the picture's shape."""
    text = open(os.path.join(work, "scenes", "dense.sheet2.svg"), encoding="utf-8").read()
    rings = [tuple(map(float, m)) for m in re.findall(r'stroke="var\(--drawing-ring,[^"]*" stroke-width="0.5" d="M([\d.]+) ([\d.]+)L([\d.]+) ', text)]
    left, top, right = rings[0]      # The elevation's first ring: it is drawn before the details.
    wide = (right - left) * 2.4
    return "%.2f %.2f %.2f %.2f" % ((left + right) / 2 - wide / 2, top - 14, wide, wide * 420 / WIDTH)


def failures(results):
    lines = []
    for o in SHOWN:
        for look in LOOKS:
            r = results[look][o]
            bits = ["%s on %s %.2f:1" % (word(role), {"concrete": "the concrete", "lap": "a lap", "band": "the band", "paper": "the paper"}[g], x) for role, g, x in r["fails"]]
            bits += ["%s and %s too near (%.1f; %s)" % (word(a), word(b), d, ", ".join(kinds)) for (a, b), kinds, d in r["near"]]
            lines.append((o, look, bits))
    return lines


def main():
    work = sys.argv[1]
    pdfs, dxfs = asserted(work)
    load = lambda name: json.load(open(os.path.join(work, "scenes", name), encoding="utf-8"))
    facts, packs, printed, widths = load("facts.json"), load("packs.json"), load("print.json"), load("widths.json")
    options = {look: roles(look, packs[look]) for look in LOOKS}
    band = {look: packs[look]["--color-" + BAND[0]] for look in LOOKS}
    results = {look: {o: checks(look, o, options[look][o], band[look]) for o in SHOWN} for look in LOOKS}
    d = density(facts)
    zone = facts["dense"]["spiral"][0]
    assert (zone["from"], zone["to"], zone["pitch"]) == (0, 3000, 100) and facts["small"]["laps"] == [{"from": 9500, "to": 11000}]
    assert [m["bar"] for m in facts["four-sizes"]["main"]] == [32, 25, 20, 16] and facts["dense"]["main"][0]["count"] == 12

    strip = subprocess.run(["node", "--no-warnings", "-e", "process.stdout.write(require('module').stripTypeScriptTypes(require('fs').readFileSync(process.argv[1],'utf8')))",
                            os.path.join(REPO, "platform", "mbi.window.web", "app", "src", "drawing", "fixed.ts")], capture_output=True, text=True, encoding="utf-8", check=True).stdout
    window = re.sub(r"^\s*import .*$", "", strip, flags=re.M).replace("export ", "")
    data = {"width": WIDTH, "names": NAMES, "facts": facts, "band": BAND[1], "sheetView": sheet_view(work),
            "print": {k: v for k, v in printed.items()},
            "sheetShows": [["today", "own", ["Today", "The look's drawing colours on white"]], ["A", "clay.light", ["A", "The light values, in every look"]],
                           ["A", "own", ["A, if nothing were done", "White bars on white paper"]], ["print", "own", ["Printed", "The PDF, before and after"]]],
            "looks": {look: {"titles": titles(look), "options": options[look], "band": band[look], "page": {k: v for k, v in packs[look].items() if k.startswith("--color-")}} for look in LOOKS}}
    drawings = ["%s.%s" % (c, p) for c in CASES for p in ("elevation",)] + ["dense.section-A", "small.section-C", "two-sizes.section-D", "four-sizes.section-B", "dense.sheet2"]
    svgs = "".join('<script type="image/svg+xml" id="svg-%s">%s</script>' % (n, open(os.path.join(work, "scenes", n + ".svg"), encoding="utf-8").read()) for n in drawings)
    fail_lines = failures(results)
    count = {o: sum(len(b) for p, _, b in fail_lines if p == o) for o in SHOWN}

    li = lambda items: "<ul>" + "".join("<li>%s</li>" % html.escape(i) for i in items) + "</ul>"
    fail_html = "".join("<h3>%s: %d</h3><ul>%s</ul>" % (html.escape(titles("clay.light")[o][0]), count[o], "".join("<li>%s: %s" % (NAMES[look], html.escape("; ".join(b)) or "none") for p, look, b in fail_lines if p == o)) for o in SHOWN)
    decided = "".join('<tr><td><a href="%s">%s</a><td class=day>%s<td>%s' % (u, html.escape(n), day, html.escape(t)) for n, u, day, t in DECISIONS)
    with open(os.path.join(HERE, "page.html"), encoding="utf-8") as fh:
        page = fh.read()
    puts = {
        "CSS": open(os.path.join(HERE, "page.css"), encoding="utf-8").read(), "SVGS": svgs,
        "SCRIPT": "const DATA = " + json.dumps(data, ensure_ascii=False).replace("</", "<\\/") + ";\n" + window + open(os.path.join(HERE, "page.js"), encoding="utf-8").read(),
        "LOOKS": "".join('<button type=button data-look="%s">%s</button>' % (l, NAMES[l]) for l in LOOKS),
        "VALUES": "".join(values_table(l, options[l]) for l in LOOKS), "CHECKS": "".join(check_tables(l, results[l]) for l in LOOKS),
        "CHANGES": "".join("<h3>%s</h3>%s" % (html.escape(titles("clay.light")[o][0]), li(CHANGES[o])) for o in "ABC"), "FAILS": fail_html,
        "INVENTORY": inventory_table(inventory(work), native(), packs, widths), "DECISIONS": decided,
        "TURN100": "%.1f" % d["turn100"], "TURN150": "%.1f" % d["turn150"], "LINE": "%.1f" % d["line"], "SMALL100": "%.1f" % d["small100"], "SMALLLINE": "%.1f" % d["smallline"],
        "BAND": "%d" % round(100 * BAND[1]), "PDFS": str(pdfs), "DXFS": str(dxfs), "NEAR": str(NEAR),
        "PICKED": "%.1f" % difference(value(options["clay.light"]["today"], "bar-1"), value(options["clay.light"]["today"], "selection")),
        "PICKEDA": "%.0f" % difference(value(options["clay.light"]["A"], "bar-1"), value(options["clay.light"]["A"], "selection")),
        "DARKBAR": "%.2f" % dict(results["clay.dark"]["today"]["rows"])["bar-1"]["concrete"], "DARKBARA": "%.1f" % dict(results["clay.dark"]["A"]["rows"])["bar-1"]["concrete"],
        "BARSPIRAL": "%.1f" % contrast(value(options["clay.light"]["today"], "bar-1"), value(options["clay.light"]["today"], "spiral")),
        "BARSPIRALA": "%.1f" % contrast(value(options["clay.light"]["A"], "bar-1"), value(options["clay.light"]["A"], "spiral")),
    }
    left = set(re.findall(r"\{\{(\w+)\}\}", page)) ^ set(puts)
    assert not left, left
    page = re.sub(r"\{\{(\w+)\}\}", lambda m: puts[m.group(1)], page)
    assert not re.search(r'(?:src|href)="?https?://(?!github\.com)', page) and "Users" not in page
    with open(os.path.join(PAGE, "index.html"), "w", encoding="utf-8", newline="\n") as fh:
        fh.write(page)
    for o, look, bits in fail_lines:
        print("%-5s %-14s %s" % (o, look, "; ".join(bits) or "none"))
    print({k: puts[k] for k in ("TURN100", "TURN150", "LINE", "SMALL100", "SMALLLINE", "PICKED", "PICKEDA", "DARKBAR", "DARKBARA", "BARSPIRAL", "BARSPIRALA")})
    if "--no-pictures" not in sys.argv:
        import pictures
        pictures.main(PAGE)


if __name__ == "__main__":
    main()

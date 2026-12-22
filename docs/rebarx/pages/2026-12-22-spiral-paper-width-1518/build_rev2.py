"""Build revision 2 of the page that puts #1518 to the owner: how wide sheet 2 prints the spiral.

    python -I build_rev2.py --dump dump.json --aci aci.json --out index.html --question question-rev2.json

Revision 2 adds D, after the owner asked which choice is ideal (#1518 -7961669482), and what the standards say: aci.json,
which measure_aci.py measured from ACI's own drawings. Revision 1 is rev-1.html, built by build.py, kept unchanged.

Adapted from the mbi-ask skill's builder skeleton: its Values, its number check and its option cards stay as they are.
Xadd-in has no .claude/mbi-ask-profile.md, so the page follows the skill's own defaults, and says so.

The model is RebarX's sheet 2 as the add-in builds it, at main f02cb5a5:
- RebarXSheet2.Of builds the sheet;
- SheetScene.Of is the window's sheet view;
- SheetCad writes the DXF and DWG files.

DumpSpiralWidths1518.cs, a throwaway xunit test kept beside this file, runs them and writes dump.json. Every number on
the page is read from dump.json, or is one of the inputs in INPUTS, each with its source. The standard library only.
"""
from __future__ import annotations

import argparse
import html
import json
import math
import os
import pathlib
import re
import sys
from dataclasses import dataclass
from html.parser import HTMLParser

HERE = pathlib.Path(__file__).resolve().parent
TEMPLATE = HERE / "page_rev2.html"
LAYOUT_CHECK = HERE / "overlap.js"


class BuildError(Exception):
    """Why the page was not written."""


# ---- the numbers (the skeleton's) ----------------------------------------------------------

class Values:
    """Every number the page may show, by key, as the model gave it or was given it. A key that belongs to one option
    is named for it, `<letter>.<name>`."""

    def __init__(self) -> None:
        self._values: dict[str, float] = {}

    def __contains__(self, key: str) -> bool:
        return key in self._values

    def put(self, key: str, value) -> float:
        try:
            number = float(value)
        except (TypeError, ValueError):
            raise BuildError(f"{key} is {value!r}, not a number the page can show") from None
        if isinstance(value, bool) or not math.isfinite(number):
            raise BuildError(f"{key} is {value!r}, not a number the page can show")
        if key in self._values and self._values[key] != number:
            raise BuildError(f"{key} is given twice: {self._values[key]!r} and {number!r}")
        self._values[key] = number
        return number

    def get(self, key: str) -> float:
        if key not in self._values:
            raise BuildError(f"{key} is drawn or written, and the model never gave it")
        return self._values[key]

    def show(self, key: str, digits: int = 0, tag: str = "span") -> str:
        return f'<{tag} data-key="{key}">{self.get(key):,.{digits}f}</{tag}>'


NUMBER = re.compile(r"[-−]?\d[\d,]*(?:\.\d+)?")
# Text in these is a source, a name or a date, and is not read for numbers. <x-name> holds a name with a digit in it,
# such as P1 or rev 7.
NOT_READ = {"head", "script", "style", "cite", "code", "time", "x-name"}


class _Numbers(HTMLParser):
    def __init__(self) -> None:
        super().__init__(convert_charrefs=True)
        self.open: list[tuple[str, str | None, bool]] = []
        self.found: list[tuple[str | None, str]] = []
        self.warnings: list[str] = []

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        self.open.append((tag, attrs.get("data-key"), "data-warning" in attrs))
        if "data-warning" in attrs:
            self.warnings.append("")

    def handle_startendtag(self, tag, attrs):
        pass

    def handle_endtag(self, tag):
        for i in range(len(self.open) - 1, -1, -1):
            if self.open[i][0] == tag:
                del self.open[i:]
                return

    def handle_data(self, data):
        if any(warning for _, _, warning in self.open):
            self.warnings[-1] += data
            return
        if any(tag in NOT_READ for tag, _, _ in self.open):
            return
        key = next((key for _, key, _ in reversed(self.open) if key), None)
        self.found += [(key, match.group()) for match in NUMBER.finditer(data)]


def check(page: str, values: Values, heard=()) -> int:
    reader = _Numbers()
    reader.feed(page)
    reader.close()
    wrong = []
    warned = [text.strip() for text in reader.warnings]
    wrong += [f"the page shows a warning the model never gave: {text!r}" for text in warned if text not in heard]
    wrong += [f"the model warned, and the page does not say so: {message!r}" for message in heard if message not in warned]
    for key, text in reader.found:
        if key is None:
            wrong.append(f"{text!r} stands on the page with nothing tying it to the model")
        elif key not in values:
            wrong.append(f"{text!r} names {key}, which the model never gave")
        else:
            shown = float(text.replace(",", "").replace("−", "-"))
            value = values.get(key)
            if abs(shown - value) > 0.5 * 10 ** -len(text.partition(".")[2]) + 1e-9 * max(1, abs(value)):
                wrong.append(f"{text!r} stands for {key}, and the model gives {value!r}")
    if not reader.found:
        wrong.append("the page shows no number, so nothing was checked")
    if wrong:
        raise BuildError("the page does not match the model:\n  " + "\n  ".join(wrong))
    return len(reader.found)


@dataclass
class Option:
    letter: str
    title: str
    outcome: str
    drawing: str
    recommended: bool = False
    reason: str = ""
    source: str = ""
    cost: str = ""
    build: str = ""
    line: str = ""
    change: str = ""
    extra: str = ""


def plain(fragment: str) -> str:
    return re.sub(r"\s+", " ", html.unescape(re.sub(r"<[^>]*>", "", fragment))).strip()


def check_options(options: list[Option]) -> None:
    letters = [o.letter for o in options]
    if not options or len(set(letters)) != len(letters):
        raise BuildError(f"each option needs a letter of its own: {letters}")
    if sum(o.recommended for o in options) != 1 or not options[0].recommended:
        raise BuildError("exactly one option is recommended, and it comes first")
    if not plain(options[0].reason):
        raise BuildError("the recommended option carries its reason")
    for o in options:
        for part in (o.title, o.outcome, o.drawing, o.reason, o.source, o.cost, o.build):
            for key in re.findall(r'data-key="([^"]*)"', part):
                owner = key.partition(".")[0]
                if owner in letters and owner != o.letter:
                    raise BuildError(f"option {o.letter} shows {key}, which is option {owner}'s")
        if f'data-key="{o.letter}.' not in o.outcome:
            raise BuildError(f"option {o.letter} does not say with a number of its own what the output becomes")


WORDS = {
    "recommended": "Recommended",
    "own": "The session's own recommendation: no source settles it.",
    "section": "Section {letter} of the page.",
}


def card(o: Option) -> str:
    badge = f'<p class="badge">{WORDS["recommended"]}</p>' if o.recommended else ""
    why = ""
    if o.recommended:
        source = f"<cite>{o.source}</cite>" if o.source else WORDS["own"]
        why = f'<p class="why"><b>Why.</b> {o.reason} {source}</p>'
    cost = f'<p class="cost"><b>Cost.</b> {o.cost}</p>' if o.cost else ""
    build = f'<p class="build"><b>The build.</b> {o.build}</p>' if o.build else ""
    line = f'<p class="line">{o.line}</p>' if o.line else ""
    change = f'<p class="change"><b>From today.</b> {o.change}</p>' if o.change else ""
    return (f'<article class="option{" recommended" if o.recommended else ""}" id="option-{o.letter}">'
            f'{badge}<h2>{o.letter} · {o.title}</h2>{line}{o.drawing}'
            f'<p class="outcome">{o.outcome}</p>{why}{change}{cost}{o.extra}{build}</article>')


def for_the_question(question: str, header: str, options: list[Option]) -> dict:
    """The question in the question tool's form: the recommended option first, each with its numbers and its section."""
    def described(o: Option) -> str:
        line = f"{plain(o.line)} " if o.line else ""
        why = f" {plain(o.reason)} {plain(o.source) or WORDS['own']}" if o.recommended else ""
        cost = f" {plain(o.cost)}" if o.cost and o.recommended else ""
        change = f" From today: {plain(o.change)}" if o.change else ""
        return f"{line}{plain(o.outcome)}{why}{cost}{change} {WORDS['section'].format(letter=o.letter)}"

    return {"questions": [{
        "question": plain(question), "header": header, "multiSelect": False,
        "options": [{"label": f"{o.letter} · {plain(o.title)}" + (f" ({WORDS['recommended']})" if o.recommended else ""),
                     "description": described(o)} for o in options]}]}


# ---- QUESTION: #1518 ------------------------------------------------------------------------

LANG, DIR = "en", "ltr"

# The inputs the page adds to the model's numbers, each with its source.
INPUTS = {
    # The head's and the toe's details are empty slots on sheet 2 today; rev 7 draws both at 1:20
    # (docs/rebarx/pages/2026-12-21-sheet-2-content/build.py:368, TOE_SC; :636, the head's assert).
    "ht.r": 20,
    # ISO 128-20:1996, 4.1: the thinnest of its line widths, 0.13, 0.18, 0.25, 0.35, 0.5, 0.7, 1, 1.4 and 2 mm.
    "iso.thinnest": 0.13,
    # The drawings' magnifications, over the paper's own size.
    "mag.true": 1, "mag.close": 4, "mag.detail": 3,
    # The 1 of every scale 1:n.
    "scale.one": 1,
}

# ISO 128-20:1996, 4.1: the line widths, mm. The first is INPUTS' iso.thinnest.
ISO_WIDTHS = (0.13, 0.18, 0.25, 0.35, 0.5, 0.7, 1.0, 1.4, 2.0)

# D's elevation weight, as the coordinating session chose it: "thin", the palette's thin weight; or "aci", the ISO 128-20
# width nearest the thick weight times ACI's tie-to-bar ratio, as its drawings measure (aci.json).
# The coordinating session chose "aci", 0.35 mm, on 2026-12-22 (#1518 -7962456672).
D_ELEVATION = "aci"

REVISIONS = ('<p class="revs"><b><x-name>Revision 2</x-name></b>, <time>2026-12-22</time>: adds D, after the owner '
             'asked which choice is ideal, and what the standards say. <a href="rev-1.html"><x-name>Revision 1</x-name></a>: '
             'the first three choices, kept as they were.</p>')

# A CSS millimetre, in CSS pixels: what a drawing at its paper size takes on a screen at 100 %.
PX_PER_MM = 96 / 25.4

# The drawings' windows on the sheet, in paper mm from the sheet's lower left corner, y up: (x0, y0, x1, y1).
# The elevation's top: the cage's top 50 mm, with section A's cut marks and the bars over the cut-off.
WINDOW_TOP = (143.0, 466.0, 222.0, 522.0)
# The elevation close up: the pile's left face where the spiral's pitch changes at 3,000 mm.
WINDOW_CLOSE = (151.0, 424.0, 173.0, 446.0)
# The spiral detail close up: the helix's right edge, three turns and B's dimension.
WINDOW_DETAIL = (545.0, 383.0, 575.0, 416.0)

SPIRAL = "drawing.spiral"


class Dump:
    """dump.json, read: the sheets the throwaway test built, each viewport's spiral strokes, and what each output
    prints for them."""

    def __init__(self, path: pathlib.Path) -> None:
        self.data = json.loads(pathlib.Path(path).read_text(encoding="utf-8"))
        self.sheets = {s["key"]: s for s in self.data["sheets"]}
        dash, gap = self.data["dashMm"]
        self.duty = dash / (dash + gap)

    def sheet(self, key: str) -> dict:
        if key not in self.sheets:
            raise BuildError(f"dump.json has no sheet {key}")
        return self.sheets[key]

    def viewport(self, key: str, vid: str) -> dict:
        found = [v for v in self.sheet(key)["viewports"] if v["id"] == vid]
        if len(found) != 1:
            raise BuildError(f"sheet {key} has {len(found)} viewports {vid}")
        return found[0]

    @staticmethod
    def one(values, what: str):
        values = sorted(set(values))
        if len(values) != 1:
            raise BuildError(f"{what}: {values}, not one value")
        return values[0]

    def own(self, key: str, vid: str, kind: str) -> tuple[float, int]:
        """The width the scene gives the viewport's spiral strokes of a kind, on paper (mm), and its nearest CAD
        lineweight (hundredths of mm), as SheetCad would write it."""
        strokes = [s for s in self.viewport(key, vid)["spiral"] if s["kind"] == kind]
        if not strokes:
            raise BuildError(f"sheet {key}'s {vid} has no {kind} spiral stroke")
        return (self.one((round(s["ownMm"], 9) for s in strokes), f"{key} {vid} {kind} own width"),
                self.one((s["ownCad"] for s in strokes), f"{key} {vid} {kind} CAD lineweight"))

    def printed(self, key: str, vid: str, kind: str) -> float:
        """What the window's sheet view prints the viewport's spiral strokes of a kind at, mm."""
        return self.one((round(s["widthMm"], 9) for s in self.viewport(key, vid)["sheetView"]
                         if s["role"] == SPIRAL and s["kind"] == kind), f"{key} {vid} {kind} printed")

    def cad(self, key: str, vid: str, kind: str, fmt: str) -> int:
        """The lineweight the DXF or DWG file holds for the viewport's spiral entities of a kind."""
        dashed = kind == "Dashed"
        return self.one((c["weight"] for c in self.viewport(key, vid)[fmt] if (c["lineType"] == "RX-DASHED") == dashed),
                        f"{key} {vid} {kind} {fmt} lineweight")


def nearest_cad(dump: Dump, mm: float) -> int:
    """SheetCad.Nearest, as dump.json lets it be checked: the standard lineweight nearest a width, the narrower of two
    as near. build() checks it against every lineweight the model gave before it uses it."""
    weights = dump.data["cadLineWeights"]
    return sorted(weights, key=lambda w: (abs(w - mm * 100), w))[0]


# Where sheet 2 draws the spiral seen from the side, for the owner's bar, H12: (key, sheet, viewport).
PLACES = [
    ("elev.p1", "p1", "elevation"),
    ("elev.d1200", "d1200-cap-h12", "elevation"),
    ("elev.d1500", "d1500-cap-h12", "elevation"),
    ("elev.d1800", "d1800-cap-h12", "elevation"),
    ("det", "p1", "details-A"),
    ("ht", None, None),
]
CAPPED = [("elev.d1200", 1200), ("elev.d1500", 1500), ("elev.d1800", 1800)]


def measure(d: Dump, v: Values, aci: dict) -> None:
    """Every number of the page, put from the dump or the inputs, each checked against what the outputs hold."""
    for key, value in INPUTS.items():
        v.put(key, value)
    v.put("rule.thick", d.data["thickMm"])
    v.put("rule.thin", d.data["thinMm"])
    v.put("share", d.data["backShare"])
    v.put("rev7", d.data["rev7ElevationMm"])

    # The owner's example, P1: its type, its zones, and how its elevation stands on paper.
    p1 = d.sheet("p1")
    zones = p1["zones"]
    if len(zones) != 2 or p1["cap"] is not None:
        raise BuildError(f"P1 has {len(zones)} spiral zones and cap {p1['cap']}, not the example's two and none")
    v.put("p1.d", p1["diameter"])
    v.put("p1.cage", p1["cage"])
    v.put("p1.bar", zones[0]["bar"])
    if zones[1]["bar"] != zones[0]["bar"]:
        raise BuildError("P1's two spiral zones have two bars")
    v.put("p1.z1.to", zones[0]["to"])
    v.put("p1.z1.p", zones[0]["pitch"])
    v.put("p1.z2.p", zones[1]["pitch"])
    elevation = d.viewport("p1", "elevation")
    v.put("p1.ex", p1["exaggeration"])
    if abs(elevation["exaggeration"] - p1["exaggeration"]) > 1e-9:
        raise BuildError("P1's elevation viewport and its type disagree on the exaggeration")
    v.put("p1.turn", zones[0]["pitch"] / 1000 * elevation["scaleUp"])
    v.put("cap.t", d.sheet("d1500-cap-h12")["cap"])

    # Each place's scale.
    for place, key, vid in PLACES:
        if key:
            v.put(f"{place}.r", d.viewport(key, vid)["ratio"])
    for place, diameter in CAPPED:
        v.put(f"{place}.d", diameter)
        if d.sheet(dict((p, k) for p, k, _ in PLACES)[place])["diameter"] != diameter:
            raise BuildError(f"{place} is not D{diameter}")
    if v.get("det.r") != d.data["sectionRatio"]:
        raise BuildError("the spiral detail is not at the sections' scale")
    for vid in ("details-A", "details-B"):
        for kind in ("Solid", "Dashed"):
            if d.own("p1", vid, kind) != d.own("p1", "details-A", kind):
                raise BuildError("P1's two spiral details print two widths")

    # The main bars, the concrete and the rings, as the sheet view prints them: the drawing's other lines.
    widths = {}
    for s in d.viewport("p1", "elevation")["sheetView"]:
        role = "bars" if s["role"].startswith("drawing.bar") else s["role"]
        widths.setdefault(role, set()).add(round(s["widthMm"], 9))
    v.put("p1.bars", Dump.one(widths["bars"], "P1's main bars printed"))
    v.put("p1.concrete", Dump.one(widths["drawing.concrete"], "P1's concrete printed"))

    # What each output prints today: C. The sheet view, the DXF and the DWG are read back; each must be the palette's
    # thick weight, which the PDF prints too (SheetPdf.cs:177-178).
    # Every spiral line of every sheet the dump holds, not only the places the page shows.
    thick, thick_cad = d.data["thickMm"], d.data["thickCad"]
    for sheet in d.data["sheets"]:
        for vp in sheet["viewports"]:
            key, vid = sheet["key"], vp["id"]
            for kind in sorted({s["kind"] for s in vp["spiral"]}):
                if d.printed(key, vid, kind) != thick:
                    raise BuildError(f"{key} {vid} {kind} prints {d.printed(key, vid, kind)}, not {thick}")
                for fmt in ("dxf", "dwg"):
                    if d.cad(key, vid, kind, fmt) != thick_cad:
                        raise BuildError(f"{key} {vid} {kind}'s {fmt} holds {d.cad(key, vid, kind, fmt)}, not {thick_cad}")

    # SheetCad.Nearest as the page uses it: the same answer as the model's for every width it gave.
    for sheet in d.data["sheets"]:
        for vp in sheet["viewports"]:
            for s in vp["spiral"]:
                if nearest_cad(d, s["ownMm"]) != s["ownCad"]:
                    raise BuildError(f"the page's nearest lineweight for {s['ownMm']} is not SheetCad's {s['ownCad']}")
    for mm, cad in ((d.data["rev7ElevationMm"], d.data["rev7ElevationCad"]),
                    (d.data["rev7ElevationBackMm"], d.data["rev7ElevationBackCad"]), (thick, thick_cad)):
        if nearest_cad(d, mm) != cad:
            raise BuildError(f"the page's nearest lineweight for {mm} is not SheetCad's {cad}")

    v.put("rule.thick.cad", thick_cad / 100)
    # What the standards' drawings show (aci.json), and D's elevation weight, from them or from the palette.
    standards(v, aci)
    if D_ELEVATION == "thin":
        v.put("D.w", v.get("rule.thin"))
    elif D_ELEVATION == "aci":
        def nearest_iso(mm):
            return min(ISO_WIDTHS, key=lambda width: (abs(width - mm), width))
        v.put("D.w", nearest_iso(v.get("rule.thick") * v.get("aci.fnd.ratio")))
        if nearest_iso(v.get("rule.thick") * v.get("aci.col.ratio")) != v.get("D.w"):
            raise BuildError("ACI's two drawings point to two ISO 128-20 widths")
    else:
        raise BuildError(f"D_ELEVATION is {D_ELEVATION!r}, not thin or aci")
    if ISO_WIDTHS[0] != INPUTS["iso.thinnest"] or v.get("D.w") not in ISO_WIDTHS:
        raise BuildError(f"D's elevation weight, {v.get('D.w')}, is not an ISO 128-20 width")

    # Each option's widths, front (f) and back (b), and their CAD lineweights (fc, bc), in mm.
    share = d.data["backShare"]
    rev7, rev7_back = d.data["rev7ElevationMm"], d.data["rev7ElevationBackMm"]
    if abs(rev7_back - rev7 * share) > 1e-12:
        raise BuildError("rev 7's back half is not the model's share of its front")
    for place, key, vid in PLACES:
        if key:
            (own_f, own_fc), (own_b, own_bc) = d.own(key, vid, "Solid"), d.own(key, vid, "Dashed")
        else:   # the head's and the toe's details, once drawn: the bar at their 1:20 (INPUTS)
            own_f = v.get("p1.bar") / INPUTS["ht.r"]
            own_b = own_f * share
            own_fc, own_bc = nearest_cad(d, own_f), nearest_cad(d, own_b)
            if (own_f, own_b) != d.own("p1", "elevation", "Solid")[:1] + d.own("p1", "elevation", "Dashed")[:1]:
                raise BuildError("the head's and toe's 1:20 widths differ from the elevation's at 1:20")
        if abs(own_b - own_f * share) > 1e-9:
            raise BuildError(f"{place}'s back half is not {share} of its front")
        v.put(f"own.{place}.f", own_f)
        v.put(f"own.{place}.b", own_b)
        elevation_place = place.startswith("elev.")
        a = (rev7, rev7_back, d.data["rev7ElevationCad"], d.data["rev7ElevationBackCad"]) if elevation_place \
            else (own_f, own_b, own_fc, own_bc)
        dw = v.get("D.w")
        dee = (dw, dw, nearest_cad(d, dw), nearest_cad(d, dw)) if elevation_place else (own_f, own_b, own_fc, own_bc)
        for letter, (f, b, fc, bc) in (("A", a), ("B", (own_f, own_b, own_fc, own_bc)),
                                       ("C", (thick, thick, thick_cad, thick_cad)), ("D", dee)):
            v.put(f"{letter}.{place}.f", f)
            v.put(f"{letter}.{place}.b", b)
            v.put(f"{letter}.{place}.fc", fc / 100)
            v.put(f"{letter}.{place}.bc", bc / 100)

    # The band's ink in P1's top zone, along the pile's axis: the front line and the dashed back line's inked share,
    # over the turn's height on paper. The drawing's own geometry gives the same turn.
    for letter in "ABCD":
        v.put(f"{letter}.ink", (v.get(f"{letter}.elev.p1.f") + v.get(f"{letter}.elev.p1.b") * d.duty) / v.get("p1.turn") * 100)
    halves = sorted((s["pts"][6][1] for s in drawn_viewport(d, "elevation")["shapes"]
                     if s["t"] == "line" and s["role"] == SPIRAL and s["kind"] == "Solid"), reverse=True)
    turns_in_zone_1 = round(v.get("p1.z1.to") / v.get("p1.z1.p"))
    steps = [halves[i] - halves[i + 1] for i in range(turns_in_zone_1 - 1)]
    if any(abs(step - v.get("p1.turn")) > 1e-3 for step in steps):
        raise BuildError(f"the drawn turns are {sorted(set(round(s, 4) for s in steps))} mm apart, not {v.get('p1.turn')}")

    # Every spiral bar, at each scale the sheet draws it: the bar matrix.
    for bar in d.data["spiralBars"]:
        v.put(f"m.h{bar:g}", bar)
        for column, key, vid in (("det", f"p1-h{bar:g}", "details-A"), ("p1", f"p1-h{bar:g}", "elevation"),
                                 ("d1200", f"d1200-cap-h{bar:g}", "elevation"), ("d1500", f"d1500-cap-h{bar:g}", "elevation"),
                                 ("d1800", f"d1800-cap-h{bar:g}", "elevation")):
            (f, _), (b, _) = d.own(key, vid, "Solid"), d.own(key, vid, "Dashed")
            if abs(f - bar / d.viewport(key, vid)["ratio"]) > 1e-9:
                raise BuildError(f"H{bar:g} at {column} is drawn {f} wide, not its bar at its scale")
            v.put(f"m.h{bar:g}.{column}.f", f)
            v.put(f"m.h{bar:g}.{column}.b", b)
    for column, key in (("det", "p1-h12"), ("p1", "p1-h12"), ("d1200", "d1200-cap-h12"), ("d1500", "d1500-cap-h12"),
                        ("d1800", "d1800-cap-h12")):
        v.put(f"m.{column}.r", d.viewport(key, "details-A" if column == "det" else "elevation")["ratio"])

    # The sections' cut spiral: a screen width, printed at the thick weight today and under every choice.
    section = d.viewport("p1", "section-A")
    v.put("sec.own", Dump.one((round(s["ownMm"], 9) for s in section["spiral"]), "the section's spiral"))
    if Dump.one((s["unit"] for s in section["spiral"]), "the section's spiral unit") != "Device":
        raise BuildError("the section's spiral is no longer a screen width")
    v.put("sec.printed", d.printed("p1", "section-A", "Solid"))


def standards(v: Values, aci: dict) -> None:
    """ACI MNL-66(20)'s own drawings, as measure_aci.py measured them (widths in points, as the manual prints them):
    each drawing's transverse bars against its main bars, and FND-150's tie detail."""
    scans = {scan["key"]: scan["widthsPt"] for scan in aci["scans"]}

    def mean(values):
        return sum(values) / len(values)

    across = scans["fnd150.across"]  # outline, bar, centre line, bar, outline
    if len(across) != 5 or not min(across[1], across[3]) > max(across[0], across[4]) > across[2]:
        raise BuildError(f"FND-150's shaft reads {across}, not outline, bar, centre line, bar, outline")
    v.put("aci.fnd.bar", mean([across[1], across[3]]))
    v.put("aci.fnd.outline", mean([across[0], across[4]]))
    ties = scans["fnd150.ties"]
    if len(ties) < 10:
        raise BuildError(f"FND-150's scan down the shaft crosses {len(ties)} ties")
    v.put("aci.fnd.tie", mean(ties))
    detail = [width for width in scans["fnd150.circular"] if width > 1]
    if len(detail) != 2:
        raise BuildError(f"FND-150's circular tie detail reads {scans['fnd150.circular']}")
    v.put("aci.fnd.detail", mean(detail))
    v.put("aci.fnd.ratio", v.get("aci.fnd.tie") / v.get("aci.fnd.bar"))
    v.put("aci.fnd.detail.x", v.get("aci.fnd.detail") / v.get("aci.fnd.tie"))
    column = scans["col201.across"]  # outline, bar, the spiral crossed along its length, bar, outline
    if len(column) != 5 or not column[2] > 5 * max(column[1], column[3]):
        raise BuildError(f"COL-201's column reads {column}, not outline, bar, spiral, bar, outline")
    v.put("aci.col.bar", mean([column[1], column[3]]))
    v.put("aci.col.spiral", mean(scans["col201.spiral"]))
    v.put("aci.col.ratio", v.get("aci.col.spiral") / v.get("aci.col.bar"))
    if not v.get("aci.fnd.tie") < v.get("aci.fnd.bar") < v.get("aci.fnd.detail"):
        raise BuildError("FND-150's ties are not lighter than its bars, or its tie detail is not the heaviest")


def drawn_viewport(d: Dump, vid: str) -> dict:
    found = [vp for vp in d.data["drawn"]["viewports"] if vp["id"] == vid]
    if len(found) != 1:
        raise BuildError(f"the drawn sheet has {len(found)} viewports {vid}")
    return found[0]


# ---- the drawings -------------------------------------------------------------------------

def drawing(d: Dump, v: Values, letter: str, vid: str, window, magnification: float, place: str, label: str) -> str:
    """A window of the sheet as it prints under option `letter`: every line at the width the sheet view prints it, the
    spiral at the option's front and back widths for `place`, dashed as the PDF dashes it. Black on white paper, in both
    themes. No sheet text is drawn: the captions say what is shown."""
    x0, y0, x1, y1 = window
    w, h = x1 - x0, y1 - y0
    front, back = v.get(f"{letter}.{place}.f"), v.get(f"{letter}.{place}.b")
    dash = " ".join(f"{x:.4f}" for x in d.data["dashMm"])
    parts = []
    for s in drawn_viewport(d, vid)["shapes"]:
        if s["t"] != "line":
            continue
        pts = s["pts"]
        if max(p[0] for p in pts) < x0 or min(p[0] for p in pts) > x1 or max(p[1] for p in pts) < y0 or min(p[1] for p in pts) > y1:
            continue
        width = s["w"]
        if s["role"] == SPIRAL:
            width = front if s["kind"] == "Solid" else back
        path = "M" + "L".join(f"{p[0] - x0:.3f} {y1 - p[1]:.3f}" for p in pts) + ("Z" if s["closed"] else "")
        dashed = f' stroke-dasharray="{dash}"' if s["kind"] == "Dashed" else ""
        parts.append(f'<path d="{path}" stroke-width="{width:.4f}"{dashed}/>')
    px = w * PX_PER_MM * magnification
    return (f'<svg class="paper" viewBox="0 0 {w:g} {h:g}" style="width:{px:.1f}px" role="img" '
            f'aria-label="{html.escape(label)}"><rect width="{w:g}" height="{h:g}" class="sheet"/>'
            f'<g class="ink" fill="none" stroke-linejoin="round">{"".join(parts)}</g></svg>')


def figures(d: Dump, v: Values, letter: str) -> str:
    f, b = (lambda key, n=2: v.show(f"{letter}.{key}", n)), None
    digits = 3 if letter == "A" else 2
    one = v.show("scale.one")
    top = drawing(d, v, letter, "elevation", WINDOW_TOP, INPUTS["mag.true"], "elev.p1",
                  f"option {letter}: elevation P1, the cage's top, at its paper size")
    close = drawing(d, v, letter, "elevation", WINDOW_CLOSE, INPUTS["mag.close"], "elev.p1",
                    f"option {letter}: elevation P1 close up, where the pitch changes")
    detail = drawing(d, v, letter, "details-A", WINDOW_DETAIL, INPUTS["mag.detail"], "det",
                     f"option {letter}: spiral detail close up")
    return (
        f'<figure>{top}<figcaption><x-name>P1</x-name>\'s elevation at {one}:{v.show("elev.p1.r")}, the cage\'s top, '
        f'at its paper size (×{v.show("mag.true")}). Spiral {f("elev.p1.f")} / {v.show(f"{letter}.elev.p1.b", digits)} mm; '
        f'main bars {v.show("p1.bars", 2)}, concrete {v.show("p1.concrete", 2)}.</figcaption></figure>'
        f'<figure>{close}<figcaption>The same, ×{v.show("mag.close")}: the pile\'s left face where the pitch changes '
        f'from {v.show("p1.z1.p")} to {v.show("p1.z2.p")} mm.</figcaption></figure>'
        f'<figure>{detail}<figcaption>The spiral detail at {one}:{v.show("det.r")}, ×{v.show("mag.detail")}: '
        f'{f("det.f")} / {f("det.b")} mm.</figcaption></figure>')


# ---- the page ------------------------------------------------------------------------------

def bar(v: Values, key: str) -> str:
    return f'H{v.show(key)}'


def dia(v: Values, key: str) -> str:
    """A pile's diameter as its mark writes it, D1800: no thousands separator."""
    return f'D<span data-key="{key}">{v.get(key):.0f}</span>'


def scale(v: Values, key: str) -> str:
    value = v.get(key)
    return f'{v.show("scale.one")}:{v.show(key, 0 if value == round(value) else 2)}'


def pair(v: Values, letter: str, place: str, digits_back: int = 2) -> str:
    return (f'{v.show(f"{letter}.{place}.f", 2)} / {v.show(f"{letter}.{place}.b", digits_back)}'
            f'<br><small>CAD {v.show(f"{letter}.{place}.fc", 2)} / {v.show(f"{letter}.{place}.bc", 2)}</small>')


def table(v: Values) -> str:
    rows = []
    words = {
        "elev.p1": f'Elevation, <x-name>P1</x-name> ({dia(v, "p1.d")}, no cap)',
        "det": "Spiral detail",
        "ht": "Head and toe details, once drawn",
    }
    for place, diameter in CAPPED:
        words[place] = f'Elevation, {dia(v, place + ".d")} under a cap {v.show("cap.t")} mm thick'
    for place, _, _ in PLACES:
        rows.append(f'<tr><th scope="row">{words[place]}</th><td>{scale(v, place + ".r")}</td>'
                    + "".join(f'<td class="c{letter}">{pair(v, letter, place, 3 if letter == "A" and place.startswith("elev.") else 2)}</td>'
                              for letter in "DABC") + "</tr>")
    return ('<div class="scroll"><table class="widths"><caption>The spiral\'s printed width, front / back, in mm, '
            f'for {bar(v, "p1.bar")}. The second line is what the DWG and DXF files hold: '
            'the nearest standard lineweight.</caption>'
            '<thead><tr><th scope="col">Where</th><th scope="col">Scale</th>'
            '<th scope="col" class="cD">D · light elevation, the real bar in the details</th>'
            '<th scope="col" class="cA">A · <x-name>rev 7</x-name> as drawn</th><th scope="col" class="cB">B · at scale everywhere</th>'
            '<th scope="col" class="cC">C · two weights (today)</th></tr></thead>'
            f'<tbody>{"".join(rows)}</tbody></table></div>')


def matrix(d: Dump, v: Values) -> str:
    columns = [("det", "Spiral detail"), ("p1", "Elevation, no cap; head and toe"),
               ("d1200", f'Elevation, {dia(v, "elev.d1200.d")} capped'),
               ("d1500", f'Elevation, {dia(v, "elev.d1500.d")} capped'),
               ("d1800", f'Elevation, {dia(v, "elev.d1800.d")} capped')]
    head = "".join(f'<th scope="col">{words}<br>{scale(v, f"m.{key}.r")}</th>' for key, words in columns)
    rows = []
    for b in d.data["spiralBars"]:
        rows.append(f'<tr><th scope="row">{bar(v, f"m.h{b:g}")}</th>'
                    + "".join(f'<td>{v.show(f"m.h{b:g}.{key}.f", 2)} / {v.show(f"m.h{b:g}.{key}.b", 2)}</td>' for key, _ in columns)
                    + "</tr>")
    return ('<div class="scroll"><table class="widths"><caption>The bar\'s width at scale, front / back, in mm: what '
            'B prints everywhere, and D and A in the details.</caption>'
            f'<thead><tr><th scope="col">Bar</th>{head}</tr></thead><tbody>{"".join(rows)}</tbody></table></div>')


def question(d: Dump, v: Values, aci: dict) -> tuple[str, str, str, list[Option], str, str]:
    measure(d, v, aci)
    s = v.show
    one = s("scale.one")

    def w(key, n=2):
        return s(key, n)

    # D's elevation weight beside the two others considered (#1518 -7962456672): each one's cover in P1's top zone and
    # its CAD lineweight, from the same sums as the options'.
    aci_width = min(ISO_WIDTHS, key=lambda width: (abs(width - v.get("rule.thick") * v.get("aci.fnd.ratio")), width))
    for key, width in (("cand.aci", aci_width), ("cand.thick", v.get("rule.thick")), ("cand.thin", v.get("rule.thin"))):
        v.put(f"{key}.w", width)
        v.put(f"{key}.ink", (width + width * d.duty) / v.get("p1.turn") * 100)
        v.put(f"{key}.cad", nearest_cad(d, width) / 100)
    if D_ELEVATION == "aci" and abs(v.get("cand.aci.ink") - v.get("D.ink")) > 1e-12:
        raise BuildError("the table's cover for D's weight is not D's")
    if abs(v.get("cand.thick.ink") - v.get("C.ink")) > 1e-12:
        raise BuildError("the table's cover for the thick weight is not C's")
    # The words the options use about the main bars and the thinnest line, checked against the numbers.
    if not v.get("D.elev.p1.f") < v.get("p1.bars") < v.get("B.elev.p1.f"):
        raise BuildError("D's helix is not lighter than P1's main bars, or B's not heavier")
    if not v.get("A.elev.p1.b") < v.get("iso.thinnest"):
        raise BuildError("A's back line is not under ISO 128-20's thinnest")
    if not v.get("cand.thin.w") < v.get("cand.aci.w") < v.get("cand.thick.w"):
        raise BuildError("ACI's weight does not sit between the palette's two")
    # P1's elevation is 1:20 across; its height is drawn at the exaggeration of that, so at 1:37.07.
    v.put("elev.p1.up", v.get("elev.p1.r") / v.get("p1.ex"))
    cand_rows = [
        ("cand.thick", "C", "<cite>ISO 3766:1995</cite>: a link as heavy as a bar. <cite>#1106 Q1</cite>: reinforcement "
         "thick", "A dark band, and ACI draws its ties lighter"),
        ("cand.aci", "D", "ACI's own drawings: their ties and spiral at about two-thirds of their main bars",
         "A third weight beside <cite>#1106 Q1</cite>'s two"),
        ("cand.thin", "", "It keeps <cite>#1106 Q1</cite>'s two weights", "Lighter than ACI draws, and no source supports it"),
    ]
    cands_table = (
        '<div class="scroll"><table class="widths cands"><caption>D\'s elevation weight, beside the two others '
        'considered: the helix, front and back; the share of paper its lines cover in <x-name>P1</x-name>\'s top zone; '
        'and the lineweight the DWG and DXF hold.</caption><thead><tr><th scope="col">Helix</th>'
        '<th scope="col">Cover</th><th scope="col">CAD</th><th scope="col">For it</th><th scope="col">Against it</th>'
        '</tr></thead><tbody>'
        + "".join(f'<tr><th scope="row">{w(key + ".w")} mm{" · " + label if label else ""}</th><td>{s(key + ".ink")}%</td>'
                  f'<td>{w(key + ".cad")}</td><td>{pro}</td><td>{con}</td></tr>' for key, label, pro, con in cand_rows)
        + '</tbody></table></div>')
    d_why = {
        "thin": (f' {w("D.elev.p1.f")} mm is the palette\'s thin weight, so the elevation keeps <cite>#1106 Q1</cite>\'s '
                 f'two weights.'),
        "aci": (f' {w("D.elev.p1.f")} mm is the <cite>ISO 128-20</cite> width nearest ACI\'s ratio: its drilled pier\'s '
                f'ties are {w("aci.fnd.ratio")} of its bars, and its column\'s spiral {w("aci.col.ratio")}.'),
    }[D_ELEVATION]
    d_cost = {
        "thin": ('The helix is reinforcement printed at the thin weight, where <cite>#1106 Q1</cite> prints reinforcement '
                 'thick, and <cite>ISO 3766:1995</cite> draws a link as heavy as a bar. And the details print further '
                 'widths, each bar\'s own.'),
        "aci": (f'D adds a third weight, {w("D.w")} mm, to <cite>#1106 Q1</cite>\'s two, {w("rule.thin")} and '
                f'{w("rule.thick")} mm: the owner decides whether paper may carry it. <cite>ISO 3766:1995</cite>, now '
                f'superseded, draws a link as heavy as a bar, which speaks for {w("rule.thick")} mm in the elevation, as C '
                f'prints it; its current edition, <cite>ISO 3766:2003</cite>, was not checked. {w("rule.thin")} mm was '
                f'considered: it keeps two weights, but it is lighter than ACI draws its ties, and no source supports it. '
                f'And the details print further widths, each bar\'s own.'),
    }[D_ELEVATION]
    options = [
        Option(
            "D", "Light in the elevation, the real bar in the details",
            line=('Light where the drawing is not to scale, and real where it is, as ACI draws its own piers: the main '
                  'bars read first, and the details show the real bar.'),
            outcome=(f'The elevation\'s helix prints {w("D.elev.p1.f")} mm, front and back, in every type, under main bars '
                     f'at {w("p1.bars")}; its back half stays dashed. The details print the bar\'s width at their scale: '
                     f'the spiral detail {w("D.det.f")} / {w("D.det.b")} mm at {one}:{s("det.r")}, and the head and toe '
                     f'details, once drawn, {w("D.ht.f")} / {w("D.ht.b")} at {one}:{s("ht.r")}. The DWG and DXF hold '
                     f'{w("D.elev.p1.fc")} in the elevation and {w("D.det.fc")} / {w("D.det.bc")} in the spiral detail. '
                     f'In <x-name>P1</x-name>\'s top zone the spiral\'s lines cover {s("D.ink")}% of the paper they cross.'),
            drawing=figures(d, v, "D"), recommended=True,
            reason=(f'The elevation is not to scale: it draws <x-name>P1</x-name>\'s cage at {one}:{s("elev.p1.r")} across '
                    f'and {one}:{s("elev.p1.up", 2)} along its height, and ACI\'s manual says an elevation needs no set '
                    f'scale. So a width at scale means '
                    f'nothing there, and the helix prints light, under the main bars. The details are to scale, so they '
                    f'print the real bar, as <x-name>decision 1</x-name> asks. ACI\'s own drilled pier draws its ties the '
                    f'same way: {w("aci.fnd.tie")} pt under bars at {w("aci.fnd.bar")} pt in its elevation, and '
                    f'{w("aci.fnd.detail")} pt in its tie detail.' + d_why),
            source=('ACI 315R-18 §4.6, in ACI MNL-66(20); ACI MNL-66(20)\'s drawings FND-150 and COL-201, measured; '
                    'decision 1, for the details, #1313 -7905884133. No source sets the elevation\'s weight: the '
                    'coordinating session chose it, #1518 -7962456672.'),
            extra=cands_table,
            cost=d_cost,
            build=(f'The three writers print a spiral line at its own width when the drawing sizes it on paper or at '
                   f'scale. <x-name>Sheet 2</x-name>\'s elevation sizes its helix on paper at {w("D.elev.p1.f")} mm. The '
                   f'window\'s Drawing tab keeps the bar\'s width.'),
            change=(f'The elevation\'s helix goes from {w("rule.thick")} to {w("D.elev.p1.f")} mm. The spiral detail goes '
                    f'from {w("rule.thick")} to {w("D.det.f")} / {w("D.det.b")} mm. The DWG and DXF go from '
                    f'{w("rule.thick.cad")} to {w("D.elev.p1.fc")} in the elevation.')),
        Option(
            "A", "<x-name>Rev 7</x-name> as drawn",
            line=(f'<x-name>Rev 7</x-name>\'s look, but its elevation\'s back line, {w("A.elev.p1.b", 3)} mm, is under the '
                  f'thinnest standard line, {w("iso.thinnest")} mm, and may print faint or broken.'),
            outcome=(f'The elevation\'s helix prints {w("A.elev.p1.f")} / {w("A.elev.p1.b", 3)} mm in every type, under main '
                     f'bars at {w("p1.bars")}. The details print the bar\'s width at their scale: the spiral detail '
                     f'{w("A.det.f")} / {w("A.det.b")} mm at {one}:{s("det.r")}, and the head and toe details, once drawn, '
                     f'{w("A.ht.f")} / {w("A.ht.b")} at {one}:{s("ht.r")}. The DWG and DXF hold {w("A.elev.p1.fc")} / '
                     f'{w("A.elev.p1.bc")} in the elevation. In <x-name>P1</x-name>\'s top zone the spiral\'s lines '
                     f'cover {s("A.ink")}% of the paper they cross.'),
            drawing=figures(d, v, "A"),
            cost=(f'The elevation\'s lines, {w("A.elev.p1.f")} and {w("A.elev.p1.b", 3)} mm, are thinner than ISO 128-20\'s '
                  f'thinnest, {w("iso.thinnest")} mm. The DWG holds them as {w("A.elev.p1.fc")} and {w("A.elev.p1.bc")}. '
                  f'Paper then has more widths than #1106 Q1\'s two.'),
            build=('The three writers print a spiral line at its own width when the drawing sizes it on paper or at scale. '
                   '<x-name>Sheet 2</x-name>\'s elevation sizes its helix on paper. The window\'s Drawing tab keeps the bar\'s width.'),
            change=(f'The elevation\'s helix goes from {w("rule.thick")} to {w("A.elev.p1.f")} / {w("A.elev.p1.b", 3)} mm. '
                    f'The spiral detail goes to {w("A.det.f")} / {w("A.det.b")} mm.')),
        Option(
            "B", "The bar's width at scale everywhere",
            line=(f'The real width everywhere, but the elevation is not to scale: <x-name>P1</x-name>\'s helix prints '
                  f'heavier than its main bars, and covers {s("B.ink")}% of the paper in its top zone.'),
            outcome=(f'The elevation prints the bar\'s width at its scale: {w("B.elev.p1.f")} / {w("B.elev.p1.b")} mm for '
                     f'<x-name>P1</x-name> at {one}:{s("elev.p1.r")}, down to {w("B.elev.d1800.f")} / {w("B.elev.d1800.b")} for '
                     f'a capped {dia(v, "elev.d1800.d")} at {one}:{s("elev.d1800.r", 2)}. The details are as in A: '
                     f'{w("B.det.f")} / {w("B.det.b")} at {one}:{s("det.r")}, and {w("B.ht.f")} / {w("B.ht.b")} at '
                     f'{one}:{s("ht.r")}. The DWG and DXF hold {w("B.elev.p1.fc")} / {w("B.elev.p1.bc")} in '
                     f'<x-name>P1</x-name>\'s elevation. In its top zone the spiral\'s lines cover {s("B.ink")}% of the paper they cross.'),
            drawing=figures(d, v, "B"),
            cost=(f'At {one}:{s("elev.p1.r")} the helix\'s front line, {w("B.elev.p1.f")} mm, is heavier than the main bars, '
                  f'{w("p1.bars")}. In <x-name>P1</x-name>\'s top zone its turns are {w("p1.turn")} mm apart on paper. '
                  f'Paper then has more widths than #1106 Q1\'s two.'),
            build='The three writers print a spiral line at its own width when the drawing sizes it on paper or at scale. The scenes already carry these widths.',
            change=(f'The elevation\'s helix goes from {w("rule.thick")} to {w("B.elev.p1.f")} / {w("B.elev.p1.b")} mm for '
                    f'<x-name>P1</x-name>. The spiral detail goes to {w("B.det.f")} / {w("B.det.b")} mm.')),
        Option(
            "C", "Two weights: the spiral at 0.5 mm",
            line=(f'What prints today, and the simplest, but the spiral detail loses the bar\'s real width, and the '
                  f'elevation\'s helix covers {s("C.ink")}% of the paper in a dark band.'),
            outcome=(f'Every spiral line prints {w("C.elev.p1.f")} mm, front and back, in every drawing and at every scale. '
                     f'This is what <x-name>sheet 2</x-name> prints today. The DWG and DXF hold {w("C.det.fc")}. In '
                     f'<x-name>P1</x-name>\'s top zone the spiral\'s lines cover {s("C.ink")}% of the paper they cross.'),
            drawing=figures(d, v, "C"),
            cost=(f'Paper shows no width at scale, and no back half thinner than its front. The spiral detail\'s '
                  f'{bar(v, "p1.bar")} prints {w("C.det.f")} mm where its bar is {w("own.det.f")} mm at '
                  f'{one}:{s("det.r")}. <x-name>Decision 1</x-name>\'s width then holds only on the screen, in the Drawing tab.'),
            build='No code. The records say that paper prints the spiral at the thick weight.',
            change='Nothing.'),
    ]
    # The C option's title holds a number: tie it to the model.
    options[3].title = f'Two weights: the spiral at {w("C.elev.p1.f", 1)} mm'
    options[1].cost = options[1].cost.replace("#1106 Q1", "<cite>#1106 Q1</cite>").replace("ISO 128-20", "<cite>ISO 128-20</cite>")
    options[2].cost = options[2].cost.replace("#1106 Q1", "<cite>#1106 Q1</cite>")

    title = "RebarX <x-name>sheet 2</x-name>: how wide does the spiral print?"
    ask = "How wide should sheet 2 print the spiral?"
    lead = (f'The owner asked which choice is ideal: «<bdi lang="ar" dir="rtl">اى الحل المثالى ؟</bdi>» '
            f'<cite>#1518 -7961669482</cite>. This revision adds D, checks it against the standards, and puts it first. '
            f'Two of the owner\'s decisions disagree. <x-name>Decision 1</x-name> draws the spiral as a helix, its front '
            f'solid and its back dashed, at the bar\'s width at scale, in the elevation and in every detail '
            f'<cite>#1313 -7905884133</cite>. <cite>#1106 Q1</cite> prints every line at one of two weights, '
            f'{w("rule.thin")} or {w("rule.thick")} mm, and the reinforcement thick <cite>PrintPalette.cs:8-32</cite>. '
            f'Today the PDF, the DWG and DXF, and the window\'s sheet view all print the spiral at {w("rule.thick")} mm, '
            f'front and back, whatever its bar and scale.')
    before = (f'<section aria-labelledby="t-widths"><h2 id="t-widths">What each choice prints</h2>{table(v)}'
              f'<p class="note">D\'s elevation is {w("D.w")} mm, front and back, and A\'s is <x-name>rev 7</x-name>\'s '
              f'{w("rev7")} mm with its back {w("share", 1)} of that, for every bar and scale. In B, and in D\'s and A\'s '
              f'details, the back half is {w("share", 1)} of the front, as the scenes draw it. The PDF prints what the '
              f'sheet view prints.</p></section>')
    standards_section = (
        f'<section aria-labelledby="t-std"><h2 id="t-std">What the standards say about the spiral\'s line</h2><ul>'
        f'<li><cite>ACI MNL-66(20)</cite>, the ACI Detailing Manual, sets no line widths, and says an elevation needs no '
        f'set scale <cite>§4.6</cite>. Its own drawings, measured: the drilled pier <cite>FND-150</cite> draws its ties '
        f'at {w("aci.fnd.tie")} pt under bars at {w("aci.fnd.bar")} pt and an outline at {w("aci.fnd.outline")} pt, so '
        f'its ties are {w("aci.fnd.ratio")} of its bars. Its tie detail draws the tie at {w("aci.fnd.detail")} pt, '
        f'{w("aci.fnd.detail.x", 1)} times the elevation\'s. The column <cite>COL-201</cite> draws its spiral at '
        f'{w("aci.col.spiral")} pt under bars at {w("aci.col.bar")} pt, {w("aci.col.ratio")} of them: one sloped line '
        f'a turn, with no back half.</li>'
        f'<li><cite>ISO 3766:1995</cite> draws a bar as a continuous extra-thick line <cite>Table 1, item 2.1</cite>, and '
        f'a stirrup or link with the same line; a set of identical links is one link and a thin set line '
        f'<cite>Table 3</cite>. It is not in the owner\'s library: this is its public sample, and the current edition, '
        f'<cite>ISO 3766:2003</cite>, was not reached.</li>'
        f'<li><cite>BS 8666:2020</cite> covers scheduling, dimensioning, cutting and bending <cite>clause 1</cite>, and '
        f'says nothing on drawing lines. <cite>ISO 7200:2004</cite> sets a title block\'s fields, and says nothing on '
        f'line widths.</li>'
        f'<li>So no standard settles the elevation\'s weight: ACI\'s drawings point to {w("cand.aci.w")} mm, and '
        f'<cite>ISO 3766:1995</cite> to {w("rule.thick")} mm. The details\' real width is <x-name>decision 1</x-name>\'s, '
        f'and ACI draws its own tie detail heavy.</li></ul></section>')
    after = (standards_section
             + f'<section aria-labelledby="t-bars"><h2 id="t-bars">Every spiral bar, at scale</h2>{matrix(d, v)}</section>'
             f'<section aria-labelledby="t-not"><h2 id="t-not">Not asked here</h2><ul>'
             f'<li>The sections\' cut spiral is sized for the screen, so it prints at {w("sec.printed")} mm under every '
             f'choice. <x-name>Rev 7</x-name> draws it at <x-name>0.35</x-name> mm.</li>'
             f'<li>The window\'s Drawing tab draws the elevation\'s helix at the bar\'s width under every choice: '
             f'{w("own.elev.p1.f")} mm across at {one}:{s("elev.p1.r")} for <x-name>P1</x-name>.</li></ul></section>')
    return title, ask, lead, options, before, after


def sources(d: Dump) -> str:
    items = [
        "<x-name>Decision 1</x-name>: <cite>#1313 -7905884133</cite>, from the owner's note <cite>#1230 -7905334065</cite>. "
        "<x-name>Rev 7</x-name>'s build note, <cite>#1230 -7905843398</cite>, says the bar's width is at scale everywhere "
        "the spiral is drawn.",
        "<cite>#1106 Q1, -7886138002: «A1 black (Recommended)», ISO 128-20 group 0.5</cite>. The palette: "
        "<cite>platform/mbi.platform/Drawing/PrintPalette.cs</cite>.",
        "The writers: <cite>SheetPdf.cs:18-19, :177-178</cite>; <cite>SheetCad.cs:142, :608</cite>; "
        "<cite>SheetScene.cs:86-87</cite>.",
        "<x-name>Rev 7</x-name>: <cite>docs/rebarx/pages/2026-12-21-sheet-2-content/build.py:390-407 (the helix), :563 "
        "(the elevation, 0.12 mm), :717 and :431 (the details, the bar at scale), :368 and :636 (the details at 1:20)</cite>.",
        "<cite>ISO 128-20:1996, 4.1</cite>: the line widths <cite>0.13, 0.18, 0.25, 0.35, 0.5, 0.7, 1, 1.4 and 2 mm</cite>.",
        "The model: RebarX's <x-name>sheet 2</x-name> at main <code>f02cb5a5</code>. <code>DumpSpiralWidths1518.cs</code>, a throwaway "
        "test kept beside the builder, builds the sheet for <x-name>P1</x-name> and for the capped types the sheet tests "
        "build, with each spiral bar. It reads each spiral line from the scene, the sheet view, and the DXF and DWG files "
        "read back. <code>build.py</code> checks every number on this page against it.",
        "The owner's question, and D, the coordinating session's answer: <cite>#1518 -7961669482</cite>. The standards "
        "check: <cite>#1518 -7962110135</cite>, corrected by <cite>-7962227417</cite>.",
        "<cite>ACI MNL-66(20), ACI Detailing Manual</cite>: <cite>§4.6</cite>, in <cite>ACI 315R-18</cite>; its drawings "
        "<cite>FND-150</cite> and <cite>COL-201</cite>, measured by <code>measure_aci.py</code> into <code>aci.json</code>. "
        "The manual is the owner's copy and stays out of the repository.",
        "<cite>ISO 3766:1995, Table 1 item 2.1 and Table 3</cite>, from its public sample; superseded by "
        "<cite>ISO 3766:2003</cite>, whose text was not reached. <cite>BS 8666:2020, clause 1</cite>. "
        "<cite>ISO 7200:2004</cite>.",
        "Xadd-in has no <code>.claude/mbi-ask-profile.md</code>, so this page follows the mbi-ask skill's own defaults.",
    ]
    return ('<section aria-labelledby="t-src"><h2 id="t-src">Sources</h2><ul>'
            + "".join(f"<li>{item}</li>" for item in items) + "</ul></section>")


# ---- writing it ----------------------------------------------------------------------------

def build(dump_path: pathlib.Path, aci_path: pathlib.Path, out: pathlib.Path) -> dict:
    out = pathlib.Path(out)
    if out.suffix.lower() != ".html":
        raise BuildError(f"--out {out} is not an .html page")
    if out.exists() and any(pathlib.Path(p).exists() and os.path.samefile(out, p)
                            for p in (dump_path, aci_path, TEMPLATE, LAYOUT_CHECK, __file__)):
        raise BuildError(f"--out {out} is the dump or one of the builder's own files")
    out.unlink(missing_ok=True)
    d = Dump(dump_path)
    aci = json.loads(pathlib.Path(aci_path).read_text(encoding="utf-8"))
    values = Values()
    title, ask, lead, options, before, after = question(d, values, aci)
    check_options(options)
    page = TEMPLATE.read_text(encoding="utf-8")
    for name, text in {
        "LANG": LANG, "DIR": DIR, "PAGE_TITLE": html.escape(plain(title)), "TITLE": title, "LEAD": lead,
        "REVISIONS": REVISIONS,
        "WARNINGS": "", "BEFORE": before, "OPTIONS": "".join(card(o) for o in options), "AFTER": after,
        "SOURCES": sources(d), "LAYOUT_CHECK": LAYOUT_CHECK.read_text(encoding="utf-8").strip(),
    }.items():
        if "{{" + name + "}}" not in page:
            raise BuildError(f"the template has no {{{{{name}}}}}")
        page = page.replace("{{" + name + "}}", text)
    left = sorted(set(re.findall(r"\{\{\w+\}\}", page)))
    if left:
        raise BuildError(f"the template still holds {left}")
    count = check(page, values)
    out.write_text(page, encoding="utf-8", newline="\n")
    print(f"checked {count} numbers against the model", file=sys.stderr)
    return for_the_question(ask, "Spiral width", options)


def main(argv=None) -> int:
    for stream in (sys.stdout, sys.stderr):
        if hasattr(stream, "reconfigure"):
            stream.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--dump", type=pathlib.Path, required=True, help="dump.json, as DumpSpiralWidths1518 wrote it")
    parser.add_argument("--aci", type=pathlib.Path, required=True, help="aci.json, as measure_aci.py wrote it")
    parser.add_argument("--out", type=pathlib.Path, required=True, help="the page to write, beside this builder")
    parser.add_argument("--question", type=pathlib.Path, help="where to write the question, in the question tool's form")
    args = parser.parse_args(argv)
    try:
        asked = build(args.dump, args.aci, args.out)
    except BuildError as error:
        print(f"no page written: {error}", file=sys.stderr)
        return 1
    text = json.dumps(asked, ensure_ascii=False, indent=1)
    if args.question:
        args.question.write_text(text + "\n", encoding="utf-8", newline="\n")
    print(text)
    return 0


if __name__ == "__main__":
    sys.exit(main())

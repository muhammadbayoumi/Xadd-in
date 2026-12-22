#!/usr/bin/env python3
"""#1379 stage 3: how the true helix reads at the RebarX Drawing pane's fit. The owner's page.

Built on mbi-ask's builder skeleton (`ask.py`, the skill's `builder/build.py` copied unchanged), because Xadd-in has
no mbi-ask profile. Nothing is typed: every number on the page is put into `Values` from one of these inputs, and
`ask.check` stops the build unless each number shown is one of them, at the digits shown.

- The gallery's capture of the mock branch `claude/1379-drawing-pane-mock` (`--capture`: `capture.json` and the PNGs).
- The scenarios' log of the elevation canvas's fitted view (`--log`, `mbix-1379-density.jsonl`, one line a capture).
- The repository at the mock's commit (`--repo`): P1's spiral zones (`tools/gallery/RebarXScenarios.cs`), the wheel's
  zoom step (`DrawingCanvas.cs`), the least stroke (`SceneRenderer.cs`), the fill's opacity (`Polygon.cs`), the
  spiral's colours (`DrawingPalettes.cs`), and concept v26's schematic rule (its `v26.html`).

Run: python build.py --repo <worktree> --capture <folder> --log <jsonl> --out <folder>
"""
from __future__ import annotations

import argparse
import html
import json
import math
import pathlib
import re
import shutil
import sys

from PIL import Image

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import ask  # noqa: E402  the skill's skeleton: Values, check, BuildError

Values, check, BuildError = ask.Values, ask.check, ask.BuildError

OPTIONS = ["c", "a", "b"]          # the recommended first
STATES = {"a": "a", "b": "b", "c": "c", "c-zoom": "c-zoom", "v26": "v26"}
SIZES = ["1100x640", "600x400"]


def read(repo: pathlib.Path, rel: str) -> str:
    return (repo / rel).read_text(encoding="utf-8")


def one(pattern: str, text: str, what: str) -> re.Match:
    found = list(re.finditer(pattern, text))
    if len(found) != 1:
        raise BuildError(f"{what}: expected one match of {pattern!r}, found {len(found)}")
    return found[0]


def luminance(rgb) -> float:
    def lin(c):
        c /= 255
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
    r, g, b = (lin(float(c)) for c in rgb)
    return 0.2126 * r + 0.7152 * g + 0.0722 * b


def contrast(a, b) -> float:
    la, lb = sorted((luminance(a), luminance(b)), reverse=True)
    return (la + 0.05) / (lb + 0.05)


def hexrgb(value: int):
    return ((value >> 16) & 255, (value >> 8) & 255, value & 255)


def spiral_box(path: pathlib.Path, rgb, x_from: int):
    """The box of the pixels in the spiral's colour, right of x_from (the pane): where the cage is drawn."""
    im = Image.open(path).convert("RGB")
    w, h = im.size
    px = im.load()
    xs, ys = [], []
    for y in range(h):
        for x in range(x_from, w):
            r, g, b = px[x, y]
            if abs(r - rgb[0]) + abs(g - rgb[1]) + abs(b - rgb[2]) < 60:
                xs.append(x)
                ys.append(y)
    if not xs:
        raise BuildError(f"{path.name}: no spiral pixel right of {x_from}")
    return min(xs), min(ys), max(xs), max(ys), (w, h), im


def inputs(repo: pathlib.Path, capture: pathlib.Path, log: pathlib.Path, v: Values) -> dict:
    # P1's spiral zones, as the gallery's sample holds them: Type, No., Length, Bar, Pitch.
    scen = read(repo, "tools/gallery/RebarXScenarios.cs")
    line = one(r"if \(schema == RebarXTables\.SpiralZones\)\s*\n\s*return new\[\] \{([^\n]*)\};", scen, "spiral zones").group(1)
    zones = [tuple(int(n) for n in m.groups()) for m in re.finditer(r'Row\("P1", (\d+), (\d+), (\d+), (\d+)\)', line)]
    if [z[0] for z in zones] != [1, 2]:
        raise BuildError(f"P1's spiral zones are {zones}, and the page is written for two")
    total = 0
    for no, length, bar, pitch in zones:
        if length % pitch:
            raise BuildError(f"zone {no}: {length} is not a whole number of {pitch} pitches")
        v.put(f"zone{no}.length_m", length / 1000)
        v.put(f"zone{no}.pitch", pitch)
        v.put(f"zone{no}.turns", length // pitch)
        v.put(f"zone{no}.bar", bar)
        total += length // pitch
    v.put("spiral.turns", total)
    v.put("spiral.length_m", sum(z[1] for z in zones) / 1000)

    # The canvas's fitted view, as each capture logged it.
    rows = [json.loads(x) for x in log.read_text(encoding="utf-8").splitlines() if x.strip()]
    cap = json.loads((capture / "capture.json").read_text(encoding="utf-8"))
    shots = cap["scenarios"]
    if len(rows) != len(shots) or any(not s["settled"] or s["result"] != "captured" for s in shots):
        raise BuildError("the log and the capture disagree, or a picture was not taken settled")
    for row, shot in zip(rows, shots):
        if row["state"] != shot["state"]:
            raise BuildError(f"log line {row['state']} stands beside picture {shot['state']}")
        row["size"] = shot["size"]
    for size in SIZES:
        w, h = (int(n) for n in size.split("x"))
        if not any(sh["size"] == size for sh in shots):
            raise BuildError(f"no picture at {size}")
        v.put(f"size.{size}.w", w)
        v.put(f"size.{size}.h", h)
    v.put("one", 1)
    for no, *_ in zones:
        v.put(f"zone{no}.no", no)
    fit = [r for r in rows if not r["state"].endswith("c-zoom")]
    zoom = [r for r in rows if r["state"].endswith("c-zoom")]
    dpi = rows[0]["dpi"]
    if any(r["dpi"] != dpi for r in rows) or any(r["scaleUpPxPerM"] != fit[0]["scaleUpPxPerM"] for r in fit) \
            or any(r["scaleUpPxPerM"] != zoom[0]["scaleUpPxPerM"] for r in zoom):
        raise BuildError("the fitted scale differs between options or sizes; the page assumes one")
    dip = 96 / dpi
    v.put("display.percent", dpi / 96 * 100)
    up_fit = fit[0]["scaleUpPxPerM"] * dip                  # DIP per metre of the cage, down
    across_fit = fit[0]["scalePxPerM"] * dip                # DIP per metre across
    v.put("fit.dip_per_m", up_fit)
    v.put("fit.cage_dip", v.get("spiral.length_m") * up_fit)
    heights = {r["canvasPx"][1] for r in rows}
    if len(heights) != 1:
        raise BuildError(f"the elevation canvas is {heights} px tall across the captures")
    v.put("fit.canvas_dip", heights.pop() * dip)
    for no, _, bar, pitch in zones:
        v.put(f"fit.turn{no}", pitch / 1000 * up_fit)
        v.put(f"fit.bar{no}", bar / 1000 * across_fit)

    canvas = read(repo, "platform/mbi.platform/Drawing/DrawingCanvas.cs")
    step = float(one(r"public const double ZoomStep = ([\d.]+);", canvas, "ZoomStep").group(1))
    factor = zoom[0]["scaleUpPxPerM"] / fit[0]["scaleUpPxPerM"]
    notches = round(math.log(factor) / math.log(step))
    if abs(step ** notches - factor) > 1e-6:
        raise BuildError(f"the zoom is x{factor}, not a whole number of {step} steps")
    v.put("zoom.step", step)
    v.put("zoom.notches", notches)
    v.put("zoom.factor", factor)
    for no, _, bar, pitch in zones:
        v.put(f"zoom.turn{no}", pitch / 1000 * zoom[0]["scaleUpPxPerM"] * dip)
        v.put(f"zoom.bar{no}", bar / 1000 * zoom[0]["scalePxPerM"] * dip)

    renderer = read(repo, "platform/mbi.platform/Drawing/SceneRenderer.cs")
    one(r"double w = Math\.Max\(Math\.Max\(1, dpi / 96\), width\);", renderer, "the least stroke")
    v.put("least.dip", 1)
    v.put("least.px", max(1, dpi / 96))

    poly = read(repo, "platform/mbi.platform/Drawing/Polygon.cs")
    opacity = float(one(r"public const double FillOpacity = ([\d.]+);", poly, "FillOpacity").group(1))
    v.put("band.opacity_pct", opacity * 100)

    palettes = read(repo, "platform/mbi.platform/Drawing/DrawingPalettes.cs")
    spiral = [int(m.group(1), 16) for m in re.finditer(r'\["drawing\.spiral"\] = 0x([0-9A-Fa-f]{6})', palettes)]
    if len(spiral) != 2:
        raise BuildError(f"drawing.spiral has {len(spiral)} values, not light and dark")
    v26 = read(repo, "docs/rebarx/pages/2026-12-16-piles-module-concept-v26/v26.html")
    rule = one(r"vp=Math\.max\((\d+),(\d+)\*r\.pitch/mp\)", v26, "v26's visual pitch")
    cage_px = one(r"function drawing\(p,c\)\{const X=\d+,H=(\d+)", v26, "v26's cage height").group(1)
    least_px, per_turn = int(rule.group(1)), int(rule.group(2))
    v.put("v26.least_px", least_px)
    v.put("v26.px_per_turn", per_turn)
    v.put("v26.cage_px", int(cage_px))
    least_pitch = min(z[3] for z in zones)
    for no, _, _, pitch in zones:
        v.put(f"v26.turn{no}", max(least_px, per_turn * pitch / least_pitch))

    # The cage's place in each picture, the paper's colour beside it, and the crops.
    places, crops = {}, {}
    for theme, colour in (("light", spiral[0]), ("dark", spiral[1])):
        for state in STATES:
            for size in SIZES:
                name = f"RebarX-clay-{theme}-density-{state}-{size}.png"
                x_from = 1000 if size == "1100x640" else 400
                x0, y0, x1, y1, (w, h), im = spiral_box(capture / name, hexrgb(colour), x_from)
                places[(theme, state, size)] = (x0, y0, x1, y1, w, h, im)
        paper = places[(theme, "a", "1100x640")][6].getpixel((places[(theme, "a", "1100x640")][0] - 60, 700))
        crops[theme + ".paper"] = paper
        v.put(f"{theme}.spiral_contrast", contrast(hexrgb(colour), paper))
        tint = tuple(opacity * c + (1 - opacity) * p for c, p in zip(hexrgb(colour), paper))
        v.put(f"{theme}.band_contrast", contrast(tint, paper))
        v.put(f"{theme}.outline_on_band", contrast(hexrgb(colour), tint))
    v.put("wcag.nontext", 3)
    # At the least window the canvas runs past the window: how much of the cage shows, from the "a" pictures.
    big, small = places[("light", "a", "1100x640")], places[("light", "a", "600x400")]
    v.put("small.cage_shown_dip", (small[3] - small[1] + 1) * dip)
    v.put("big.cage_shown_dip", (big[3] - big[1] + 1) * dip)
    v.put("small.cage_shown_pct", 100 * (small[3] - small[1] + 1) / (big[3] - big[1] + 1))
    return {"zones": zones, "places": places, "spiral": spiral, "dip": dip, "crops": crops}


def crop_box(place, size):
    x0, y0, x1, y1, w, h, _ = place
    return (max(0, x0 - 112), max(0, y0 - 55), min(w - 45, x1 + 218), min(h - 40, y1 + 61))


def write_images(data: dict, out: pathlib.Path) -> dict:
    img = out / "img"
    img.mkdir(parents=True, exist_ok=True)
    names = {}
    for (theme, state, size), place in data["places"].items():
        whole = f"{state}-{size}-{theme}.png"
        place[6].save(img / whole, optimize=True)
        # The crop is taken where the fit state of the same size drew the cage: the zoomed state keeps the canvas.
        fit_place = data["places"][(theme, "a" if state == "c-zoom" else state, size)]
        box = crop_box(fit_place, size)
        part = f"{state}-{size}-{theme}-detail.png"
        place[6].crop(box).save(img / part, optimize=True)
        names[(theme, state, size)] = (whole, part, box[2] - box[0], box[3] - box[1])
    return names


TITLES = {
    "c": "(c) A tone band at fit, the true turns once zoomed in",
    "a": "(a) Every turn of the true helix, at every zoom",
    "b": "(b) The front half of each turn only",
    "v26": "Concept <cite>v26</cite>'s schematic, for reference only",
}


def dims(v: Values, size: str, tag: str = "span") -> str:
    """A window size, each number tied to the capture's size."""
    return f'{v.show(f"size.{size}.w", tag=tag)} × {v.show(f"size.{size}.h", tag=tag)}'


def ratio(v: Values, key: str) -> str:
    return f'{v.show(key, 2)}:{v.show("one")}'


def cite(text: str) -> str:
    return f"<cite>{text}</cite>"


def figure(v: Values, names: dict, state: str, size: str, caption: str, label: str) -> str:
    """Two crops at one device pixel to one of the owner's (CSS px = device px / scale), light then dark, each with its
    label above it, in an SVG the layout check reads. `caption` is SVG text markup, its numbers in keyed tspans."""
    scale = v.get("display.percent") / 100
    _, pl, cw, ch = names[("light", state, size)]
    _, pd, _, _ = names[("dark", state, size)]
    dw, dh = cw / scale, ch / scale
    gap, top = 24, 22
    width, height = 2 * dw + gap, dh + top
    alt = html.escape(f"{label}: the Drawing pane's elevation, Clay light and Clay dark")
    return (f'<svg viewBox="0 0 {width:.0f} {height:.0f}" width="{width:.0f}" height="{height:.0f}" role="img" '
            f'aria-label="{alt}" style="max-width:{width:.0f}px">'
            f'<text x="0" y="14">Clay light · {caption}</text>'
            f'<text x="{dw + gap:.0f}" y="14">Clay dark</text>'
            f'<image href="img/{pl}" x="0" y="{top}" width="{dw:.1f}" height="{dh:.1f}"/>'
            f'<image href="img/{pd}" x="{dw + gap:.1f}" y="{top}" width="{dw:.1f}" height="{dh:.1f}"/>'
            '</svg>')


def wholes(v: Values, names: dict, state: str) -> str:
    def img(theme, size):
        whole = names[(theme, state, size)][0]
        return (f'<img src="img/{whole}" alt="The whole window, Clay {theme}" style="width:100%;height:auto;display:block">')
    light = "".join(f'<figure><figcaption>The whole window, {dims(v, size)}</figcaption>{img("light", size)}</figure>' for size in SIZES)
    dark = "".join(f'<figure><figcaption>{dims(v, size)}</figcaption>{img("dark", size)}</figure>' for size in SIZES)
    return (f'<div class="wholes">{light}</div><details><summary>The whole window in Clay dark</summary>'
            f'<div class="wholes">{dark}</div></details>')


def option(v: Values, names: dict, o: str):
    s = v.show
    z1, z2 = f'zone {s("zone1.no")}', f'zone {s("zone2.no")}'
    big = "1100x640"
    at_fit = f'at fit, {dims(v, big, "tspan")}'
    if o == "c":
        body = (f'<p class="outcome">At fit, each zone is one band the width of the helix, filled with the spiral\'s colour at '
                f'{s("band.opacity_pct")} % and outlined at the least stroke, {s("least.dip")} DIP, beside the zone\'s pitch '
                f'label as the elevation draws it today. Zoomed in, the true turns appear: '
                f'{s("zoom.notches")} notches of the wheel (×{s("zoom.factor", 1)}) give {s("zoom.turn1", 2)} and '
                f'{s("zoom.turn2", 2)} DIP a turn. PDF and CAD keep every turn whatever the pane shows.</p>'
                f'<p class="why"><b>Why recommended (the session\'s own reading, no source settles it):</b> at '
                f'{s("fit.turn1", 2)} and {s("fit.turn2", 2)} DIP a turn, against a {s("least.dip")}-DIP stroke, no turn can be '
                f'told apart at fit. The band still shows where each zone runs, and its pitch label stays. The true helix '
                f'appears wherever it can be seen ({cite("#1328 decision 1")}). The level of detail is a feature of the '
                f'drawing lane ({cite("#141")}), built once for every canvas.</p>')
        zoomed = f'zoomed ×{s("zoom.factor", 1, tag="tspan")}, {dims(v, big, "tspan")}'
        figs = (figure(v, names, "c", big, at_fit, "Option c at fit")
                + figure(v, names, "c-zoom", big, zoomed, "Option c zoomed in"))
        return body, figs, "c"
    if o == "a":
        body = (f'<p class="outcome">Every one of the {s("spiral.turns")} turns, front solid and back dashed, at the '
                f'bar\'s width to scale: {s("fit.bar1", 2)} DIP at fit, so drawn at the least stroke, '
                f'{s("least.dip")} DIP ({s("least.px", 1)} device px at {s("display.percent")} %). At fit a turn is '
                f'{s("fit.turn1", 2)} DIP in {z1} and {s("fit.turn2", 2)} DIP in {z2}, so the strokes of neighbouring '
                f'turns run into each other. Zoomed ×{s("zoom.factor", 1)}, the turns are {s("zoom.turn1", 2)} and '
                f'{s("zoom.turn2", 2)} DIP apart and the bar is {s("zoom.bar1", 2)} DIP.</p>')
        return body, figure(v, names, "a", big, at_fit, "Option a at fit"), "a"
    if o == "b":
        body = (f'<p class="outcome">The front halves only, solid: half the strokes of (a). A turn still takes '
                f'{s("fit.turn1", 2)} and {s("fit.turn2", 2)} DIP at fit, so in {z1} the solid halves sit '
                f'{s("fit.turn1", 2)} DIP apart, about two strokes. The hidden halves are gone, so the drawing is no longer '
                f'the true helix that {cite("#1328 decision 1")} asks for.</p>')
        return body, figure(v, names, "b", big, at_fit, "Option b at fit"), "b"
    body = (f'<p class="outcome">Not offered. {cite("v26")} draws a zigzag whose turn is max({s("v26.least_px")}, '
            f'{s("v26.px_per_turn")} × pitch ÷ the least pitch) px of a {s("v26.cage_px")}-px cage: {s("v26.turn1")} and '
            f'{s("v26.turn2")} px a turn here, not to scale. The owner\'s rule for real drawings, «يجب الرسمم يكون حقيقى حتى '
            f'لو فى section» ({cite("#1230 -7905334065")}), rules a schematic out.</p>')
    return body, figure(v, names, "v26", big, at_fit, "Concept v26 at fit"), "v26"


def page(v: Values, names: dict, sha: str) -> str:
    s = v.show
    p1 = "<code>P1</code>"
    template = (HERE / "page.html").read_text(encoding="utf-8")
    layout = (HERE / "overlap.js").read_text(encoding="utf-8")
    lead = (f'The elevation will draw the true helix ({cite("#1328 decision 1")}). In the Drawing pane at its fit, {p1}\'s '
            f'spiral has {s("spiral.turns")} turns over {s("spiral.length_m")} m: {s("zone1.turns")} at a pitch of '
            f'{s("zone1.pitch")} mm and {s("zone2.turns")} at {s("zone2.pitch")} mm. The cage is drawn {s("fit.cage_dip")} '
            f'DIP tall, so a turn is {s("fit.turn1", 2)} or {s("fit.turn2", 2)} DIP, against a least stroke of '
            f'{s("least.dip")} DIP. <b>Which should the pane draw at fit?</b> PDF and CAD keep every turn whatever you choose.')
    small = "600x400"
    numbers = [
        (f"{p1}'s spiral zones (the gallery's sample)",
         f'zone {s("zone1.no")}: {s("zone1.turns")} turns at {s("zone1.pitch")} mm over {s("zone1.length_m")} m; '
         f'zone {s("zone2.no")}: {s("zone2.turns")} turns at {s("zone2.pitch")} mm over {s("zone2.length_m")} m; '
         f'bar {s("zone1.bar")} mm'),
        ("The cage at fit (the canvas's fitted view, logged)",
         f'{s("fit.dip_per_m", 2)} DIP a metre: {s("fit.cage_dip")} DIP of cage in a {s("fit.canvas_dip")}-DIP canvas'),
        ("A turn at fit", f'{s("fit.turn1", 2)} DIP in zone {s("zone1.no")}, {s("fit.turn2", 2)} DIP in zone {s("zone2.no")}'),
        ("A turn zoomed in", f'{s("zoom.notches")} notches of ×{s("zoom.step", 1)}, ×{s("zoom.factor", 2)} in all: '
         f'{s("zoom.turn1", 2)} and {s("zoom.turn2", 2)} DIP'),
        (f"The least stroke ({cite('SceneRenderer.Least')})",
         f'{s("least.dip")} DIP, {s("least.px", 1)} device px at {s("display.percent")} %'),
        ("The bar to scale", f'{s("fit.bar1", 2)} DIP at fit, {s("zoom.bar1", 2)} DIP zoomed'),
        (f"The spiral on the paper ({cite('WCAG 1.4.11')} asks {ratio(v, 'wcag.nontext').replace(v.show('wcag.nontext', 2), v.show('wcag.nontext'))})",
         f'Clay light {ratio(v, "light.spiral_contrast")}, Clay dark {ratio(v, "dark.spiral_contrast")}'),
        ("(c)'s band",
         f'its outline is the spiral\'s colour, so it meets the paper at the ratios above; its fill is a tint, '
         f'light {ratio(v, "light.band_contrast")} and dark {ratio(v, "dark.band_contrast")}, which marks the zone '
         f'and carries nothing alone'),
        (f"At the least window, {dims(v, small)}",
         f'the canvas keeps its {s("fit.canvas_dip")} DIP and the pane scrolls: {s("small.cage_shown_pct")} % of the cage shows '
         f'without scrolling. The layout is the study\'s next stage.'),
    ]
    table = "".join(f"<tr><th scope='row'>{k}</th><td>{val}</td></tr>" for k, val in numbers)
    cards = []
    for o in OPTIONS + ["v26"]:
        body, figs, state = option(v, names, o)
        rec = o == "c"
        cards.append(f'<section class="option{" recommended" if rec else ""}" id="option-{o}">'
                     + ('<p class="badge">Recommended</p>' if rec else "")
                     + f"<h2>{TITLES[o]}</h2>{body}<figure>{figs}</figure>{wholes(v, names, state)}</section>")
    note = ('<p class="lead"><b>How this page is made.</b> Xadd-in has no mbi-ask profile, so the page is built on the skill\'s '
            'own builder. Every picture is the gallery\'s capture of the real window, on a hidden desktop, from the mock branch '
            f'<code>claude/1379-drawing-pane-mock</code> at <code>{sha}</code>, which never merges. Each detail is shown at one '
            f'device pixel to one of a {s("display.percent")} % screen. The numbers come from the capture\'s log and the code, '
            'and the builder stops if any number on the page differs from them.</p>')
    out = template
    for key, val in {
        "{{LANG}}": "en", "{{DIR}}": "ltr",
        "{{PAGE_TITLE}}": "RebarX Drawing pane: the spiral at the pane's fit",
        "{{TITLE}}": "RebarX Drawing pane: how the spiral reads at the pane's fit",
        "{{LEAD}}": lead,
        "{{WARNINGS}}": note + f'<table class="numbers"><caption>The numbers</caption>{table}</table>',
        "{{OPTIONS}}": "".join(cards),
        "{{LAYOUT_CHECK}}": layout,
    }.items():
        out = out.replace(key, val)
    extra = ('.options{grid-template-columns:1fr}.wholes{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,360px),1fr));gap:10px}'
             'figcaption{font-size:13px;color:var(--mute);margin:0 0 4px}table.numbers{border-collapse:collapse;margin:8px 0 0;font-size:14px}'
             'table.numbers th,table.numbers td{border:1px solid var(--line);padding:4px 8px;text-align:start;vertical-align:top}'
             'table.numbers caption{text-align:start;font-weight:700}details{margin:0 0 10px}')
    search = ('<meta name="claude:search" content="A decision page for the RebarX Drawing pane: how the spiral of a pile cage '
              'reads at the pane\'s fit. Three options drawn side by side from real window captures, light and dark, with the '
              'measured spacing of each turn. The reader picks one; the recommended option comes first.">')
    out = out.replace("</title>", "</title>\n" + search, 1)
    return out.replace("</style>", extra + "</style>")


def main(argv=None) -> int:
    p = argparse.ArgumentParser()
    p.add_argument("--repo", type=pathlib.Path, required=True)
    p.add_argument("--capture", type=pathlib.Path, required=True)
    p.add_argument("--log", type=pathlib.Path, required=True)
    p.add_argument("--out", type=pathlib.Path, required=True)
    p.add_argument("--sha", required=True)
    a = p.parse_args(argv)
    v = Values()
    data = inputs(a.repo, a.capture, a.log, v)
    if a.out.exists():
        shutil.rmtree(a.out)
    names = write_images(data, a.out)
    text = page(v, names, a.sha)
    n = check(text, v)
    (a.out / "index.html").write_text(text, encoding="utf-8")
    print(f"page written, {n} numbers checked")
    q = {"question": "How should the RebarX Drawing pane draw the spiral at its fit?",
         "options": [
             {"label": "(c) Band at fit, turns zoomed (Recommended)",
              "description": f"One band a zone at fit ({v.get('fit.turn1'):.2f} and {v.get('fit.turn2'):.2f} DIP a turn can't be told apart); "
                             f"the true turns from x{v.get('zoom.factor'):.1f} ({v.get('zoom.turn1'):.2f} and {v.get('zoom.turn2'):.2f} DIP). PDF/CAD keep every turn."},
             {"label": "(a) Every turn, every zoom",
              "description": f"All {v.get('spiral.turns'):.0f} turns, front solid and back dashed; at fit the zone reads as a solid block."},
             {"label": "(b) Front halves only",
              "description": "Half the strokes, still about two strokes apart at fit; no longer the true helix of #1328 decision 1."},
         ]}
    (a.out / "question.json").write_text(json.dumps(q, ensure_ascii=False, indent=1), encoding="utf-8")
    return 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except BuildError as e:
        print(f"BUILD STOPPED: {e}", file=sys.stderr)
        sys.exit(1)

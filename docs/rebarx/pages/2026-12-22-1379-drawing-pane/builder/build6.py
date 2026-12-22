"""#1379, stage 6: the page that puts O1 A's Drawing pane to the owner.

    python -I build6.py --pics <final dir> --comp <composed dir> --log <jsonl> --review <json> --out <dir>

Every number the page shows comes from the project, through ask.Values:
- the gallery's log of the real window, captured on a hidden desktop (`mbix-1379-o1a.jsonl`);
- the drawing palette's source at main (`DrawingPalettes.cs`, `Polygon.cs`), from which each
  contrast is computed, and one drawn pixel that confirms the concrete's colour;
- the review's counts (`review.json`), as the review's files give them.

ask.check reads the finished page back and stops the build when a number differs from its
value at the digits shown, or stands with nothing tying it to a value. Marks such as P1 are
names, so they sit in <code>; issue numbers and comment ids sit in <cite>.
"""
from __future__ import annotations

import argparse
import html
import json
import pathlib
import re
import subprocess
import sys

from PIL import Image

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import ask  # noqa: E402  (the skeleton's Values, check and BuildError)

WORKTREE = pathlib.Path("<worktree>")
MAIN = "origin/main"


def git_show(spec: str) -> str:
    return subprocess.run(["git", "-C", str(WORKTREE), "show", spec], capture_output=True, check=True,
                          encoding="utf-8").stdout


def main_sha() -> str:
    return subprocess.run(["git", "-C", str(WORKTREE), "rev-parse", "--short=8", MAIN], capture_output=True, check=True,
                          encoding="utf-8").stdout.strip()


# ---- the palette, from its source ------------------------------------------------------------

def light_roles(sha: str) -> dict[str, int]:
    src = git_show(f"{sha}:platform/mbi.platform/Drawing/DrawingPalettes.cs")
    block = src[src.index("LightRoles = new Dictionary<string, int>"):]
    block = block[:block.index("};")]
    return {k: int(v, 16) for k, v in re.findall(r'\["([\w.\-]+)"\]\s*=\s*0x([0-9A-Fa-f]{6})', block)}


def dark_roles(sha: str) -> dict[str, int]:
    src = git_show(f"{sha}:platform/mbi.platform/Drawing/DrawingPalettes.cs")
    block = src[src.index("DarkRoles = new Dictionary<string, int>"):]
    block = block[:block.index("};")]
    return {k: int(v, 16) for k, v in re.findall(r'\["([\w.\-]+)"\]\s*=\s*0x([0-9A-Fa-f]{6})', block)}


def fill_opacity(sha: str) -> float:
    src = git_show(f"{sha}:platform/mbi.platform/Drawing/Polygon.cs")
    return float(re.search(r"FillOpacity\s*=\s*([0-9.]+)", src).group(1))


def rgb(c: int) -> tuple[int, int, int]:
    return (c >> 16) & 255, (c >> 8) & 255, c & 255


def over(top: int, under: tuple[int, int, int], alpha: float) -> tuple[int, int, int]:
    t = rgb(top)
    return tuple(round(alpha * t[i] + (1 - alpha) * under[i]) for i in range(3))


def lum(c) -> float:
    def ch(v):
        v /= 255.0
        return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4
    r, g, b = c[:3]
    return 0.2126 * ch(r) + 0.7152 * ch(g) + 0.0722 * ch(b)


def ratio(a, b) -> float:
    la, lb = sorted((lum(a), lum(b)), reverse=True)
    return (la + 0.05) / (lb + 0.05)


def hexof(c) -> str:
    return "#%02X%02X%02X" % tuple(c[:3])


# ---- the log -------------------------------------------------------------------------------------

def load_log(path: pathlib.Path) -> dict[tuple[str, int], dict]:
    rows = [json.loads(line, strict=False) for line in path.read_text(encoding="utf-8").splitlines() if line.strip()]
    return {(r["state"], r["formClient"][0]): r for r in rows}


def first_dots(row: dict) -> dict:
    return next(s for s in row["sections"] if "dots" in s)


# ---- pictures ------------------------------------------------------------------------------------

def jpeg(src: pathlib.Path, out: pathlib.Path, width: int = 1800) -> tuple[int, int]:
    im = Image.open(src).convert("RGB")
    if im.width > width:
        im = im.resize((width, round(im.height * width / im.width)), Image.LANCZOS)
    out.parent.mkdir(parents=True, exist_ok=True)
    im.save(out, "JPEG", quality=90, optimize=True)
    return im.size


def pane_paper(png: pathlib.Path) -> tuple[int, int, int]:
    """The colour most of the side pane carries (right of the picture's middle): its paper."""
    im = Image.open(png).convert("RGB")
    pane = im.crop((im.width // 2, 0, im.width, im.height))
    counts: dict[tuple[int, int, int], int] = {}
    for p in pane.getdata():
        counts[p] = counts.get(p, 0) + 1
    return max(counts, key=counts.get)


def outline_gap(png: pathlib.Path, outline: tuple[int, int, int], bar: tuple[int, int, int]) -> tuple[int, int]:
    """Scans rows of the side pane for the band's outline next to an outer bar, and returns the least run of other pixels
    between them, and how many such places were measured. Each colour is matched within 60 (sum of channels)."""
    im = Image.open(png).convert("RGB")
    near = lambda c, t: sum(abs(a - b) for a, b in zip(c, t)) <= 60
    gaps = []
    for y in range(im.height // 3, 2 * im.height // 3, 7):
        kinds = []
        for x in range(im.width // 2, im.width):
            c = im.getpixel((x, y))
            k = "o" if near(c, outline) else "b" if near(c, bar) else "."
            if kinds and kinds[-1][0] == k:
                kinds[-1][2] = x
            else:
                kinds.append([k, x, x])
        for i in range(len(kinds) - 2):
            a, mid, b = kinds[i], kinds[i + 1], kinds[i + 2]
            if mid[0] == "." and {a[0], b[0]} == {"o", "b"} and mid[2] - mid[1] + 1 <= 12:
                gaps.append(mid[2] - mid[1] + 1)
    if len(gaps) < 10:
        raise ask.BuildError(f"the outline was found beside a bar in only {len(gaps)} places")
    return min(gaps), len(gaps)


def drawn_concrete(png: pathlib.Path, expected: tuple[int, int, int]) -> tuple[tuple[int, int, int], int]:
    """The colour drawn nearest the palette's concrete in the side pane (right of the picture's middle), and how many
    pixels carry it: the elevation's pile is the largest area of that colour."""
    im = Image.open(png).convert("RGB")
    pane = im.crop((im.width // 2, 0, im.width, im.height))
    counts: dict[tuple[int, int, int], int] = {}
    for p in pane.getdata():
        if max(abs(p[i] - expected[i]) for i in range(3)) <= 2:
            counts[p] = counts.get(p, 0) + 1
    if not counts:
        raise ask.BuildError(f"no pixel in the pane is within 2 of the palette's concrete {hexof(expected)}")
    best = max(counts, key=counts.get)
    return best, counts[best]


def floor_sweep(review_dir: pathlib.Path) -> tuple[int, int, str, int]:
    """Adversary 2's sweep of the elevation over nine piles and four DPIs (`ADV2/shapes-adv2.txt`), which agrees
    with reviewer D's (`D/run-shapes-3.txt`): the most any pile needs, at which DPI, and the top of the sweep, which
    a pile that never clears reaches."""
    rows = re.findall(r"^(P\d+) @(\d+) DPI: .*?last overlap at (\d+) DIP -> floor (\d+)",
                      (review_dir / "ADV2/shapes-adv2.txt").read_text(encoding="utf-8", errors="replace"), re.M)
    again = re.findall(r"^(P\d+) @(\d+) DPI: .*?-> floor (\d+)",
                       (review_dir / "D/run-shapes-3.txt").read_text(encoding="utf-8", errors="replace"), re.M)
    top = max(int(r[2]) for r in rows)
    clears = [r for r in rows if int(r[2]) < top]
    need = max(clears, key=lambda r: int(r[3]))
    d_same = {(a, b): int(c) for a, b, c in again}
    if d_same.get((need[0], need[1])) != int(need[3]):
        raise ask.BuildError(f"the two sweeps differ on {need[0]} at {need[1]} DPI")
    return int(need[3]), int(need[1]), need[0], top


# ---- the page ------------------------------------------------------------------------------------

CSS = """
:root{color-scheme:light dark;--bg:light-dark(#fff,#0e1621);--ink:light-dark(#16202a,#e3eaf2);--mute:light-dark(#56626e,#9fb0c2);--line:light-dark(#c6cfd8,#2c3f55);--panel:light-dark(#f3f6f9,#142233);--accent:light-dark(#1f4fd1,#8fb0ff);--measure:light-dark(#b42318,#ff8a80)}
:root[data-theme=light]{color-scheme:light}:root[data-theme=dark]{color-scheme:dark}
*{box-sizing:border-box;min-width:0}
body{overflow-x:clip;margin:0;background:var(--bg);color:var(--ink);font:16px/1.6 system-ui,"Segoe UI",Tahoma,Arial,sans-serif}
header,main{max-width:1240px;margin-inline:auto;padding:22px max(4vw,16px)}
header{border-bottom:1px solid var(--line)}
h1{font-size:clamp(24px,3.2vw,32px);line-height:1.2;margin:0 0 8px}
h2{font-size:21px;line-height:1.3;margin:34px 0 8px}
h3{font-size:17px;margin:0 0 6px}
p,li{max-width:80ch}
.lead{color:var(--mute)}
.options{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,340px),1fr));gap:16px;margin:12px 0}
.option{border:1px solid var(--line);border-radius:8px;padding:14px 16px}
.option.recommended{border:2px solid var(--accent)}
.badge{display:inline-block;margin:0 0 6px;padding:0 10px;border:1.5px solid var(--accent);border-radius:12px;color:var(--accent);font-size:13px;font-weight:700}
.why{border-inline-start:3px solid var(--accent);padding-inline-start:10px}
figure{margin:10px 0 18px;border:1px solid var(--line);border-radius:6px;padding:6px;background:var(--panel)}
figure img{display:block;width:100%;height:auto}
figcaption{color:var(--mute);font-size:14px;padding:4px 2px 0}
cite{font-style:normal;color:var(--mute)}
code{font-family:Consolas,ui-monospace,monospace;font-size:.92em}
code.r{font:inherit}
table{border-collapse:collapse;margin:8px 0 14px}
td,th{border:1px solid var(--line);padding:4px 8px;text-align:start;vertical-align:top}
.n{font-variant-numeric:tabular-nums;text-align:end}
details{margin:8px 0}
summary{cursor:pointer;font-weight:600}
"""


def build(args) -> dict:
    v = ask.Values()
    sha = main_sha()
    log = load_log(args.log)
    pics, comp, out = args.pics, args.comp, args.out
    big, small = 1650, 900

    def row(state: str, width: int) -> dict:
        return log[("clay-light-" + state, width)]

    dpi = row("o1a-types-p1", big)["dpi"]
    scale = dpi / 96
    v.put("dpi.percent", dpi / 96 * 100)
    v.put("size.big.w", big / scale), v.put("size.big.h", row("o1a-types-p1", big)["formClient"][1] / scale)
    v.put("size.small.w", small / scale), v.put("size.small.h", row("o1a-types-p1", small)["formClient"][1] / scale)

    # The placement: the cage before any scroll.
    v.put("share.today.small", row("today", small)["cageShown"] * 100)
    v.put("share.o1a.small", row("o1a-types-p1", small)["cageShown"] * 100)
    v.put("share.o1a.big", row("o1a-types-p1", big)["cageShown"] * 100)
    v.put("share.today.big", row("today", big)["cageShown"] * 100)
    v.put("floor.dip", row("o1a-types-p1", small)["elevationPx"][1] / scale)

    # Q3: the sections.
    wide, three = first_dots(row("o1a-types-p1", big)), first_dots(row("o1a-cells-three", big))
    v.put("A3.dot", wide["dotDiameterDip"]), v.put("A3.gap", wide["leastGapDip"])
    v.put("B3.dot", three["dotDiameterDip"]), v.put("B3.gap", three["leastGapDip"])
    v.put("A3.cell", wide["cellPx"][0] / scale), v.put("B3.cell", three["cellPx"][0] / scale)

    # Q2: the band, from the palette's source and the fill's opacity, confirmed by one drawn pixel.
    roles, alpha = light_roles(sha), fill_opacity(sha)
    paper = (0xFA, 0xF9, 0xF5)                     # Clay light's window, measured exactly by the window audit (#1074's page)
    concrete = over(roles["drawing.concrete"], paper, alpha)
    seen, seen_n = drawn_concrete(pics / "RebarX-clay-light-o1a-types-p1-1100x640.png", concrete)
    if seen_n < 2000:
        raise ask.BuildError(f"only {seen_n} pixels of the concrete {hexof(concrete)} were found in the pane")
    band = over(roles["drawing.spiral"], concrete, alpha)
    bar, ring = rgb(roles["drawing.bar.1"]), rgb(roles["drawing.ring"])
    v.put("A2.bar", ratio(bar, concrete)), v.put("A2.ring", ratio(ring, concrete))
    v.put("B2.bar", ratio(bar, band)), v.put("B2.ring", ratio(ring, band))
    v.put("wcag.graphics", 3), v.put("alpha.percent", alpha * 100)
    v.put("A2.outline", ratio(rgb(roles["drawing.spiral"]), concrete))
    elev = git_show(f"{args.mock}:modules/rebarx/mbi.rebarx.ui/Drawing/ElevationScene.cs")
    v.put("A2.setoff", int(re.search(r"radius \+ (\d+) \* across", elev).group(1)))
    gap_px, gap_n = outline_gap(pics / "RebarX-clay-light-o1a-types-p1-1100x640.png", rgb(roles["drawing.spiral"]), bar)
    v.put("A2.gap.px", gap_px)
    # The dark packs: every line on the concrete, against the concrete the window draws (#1273, main's).
    dark = dark_roles(sha)
    for pack in ("clay-dark", "mint-dark"):
        png = pics / f"RebarX-{pack}-o1a-types-p1-1100x640.png"
        seen_d, n_d = drawn_concrete(png, over(dark["drawing.concrete"], pane_paper(png), alpha))
        if n_d < 2000:
            raise ask.BuildError(f"only {n_d} pixels of {pack}'s concrete were found")
        v.put("dark." + pack, min(ratio(rgb(dark[k]), seen_d) for k in ("drawing.bar.1", "drawing.ring", "drawing.spiral")))

    # The floor, from the mock's code and the two sweeps.
    mock = git_show(f"{args.mock}:modules/rebarx/mbi.rebarx.ui/RebarXDrawingTab.MockO1A.cs")
    floor = int(re.search(r"MockFloorDip = (\d+);", mock).group(1))
    need, need_dpi, need_pile, top = floor_sweep(args.review.parent)
    if floor != need + 2 or floor != v.get("floor.dip"):
        raise ask.BuildError(f"the floor is {floor}, the sweep needs {need}, the window drew {v.get('floor.dip')}")
    v.put("floor.need", need), v.put("floor.step", floor - need), v.put("floor.need.percent", need_dpi / 96 * 100)
    v.put("floor.top", top)
    d_text = (args.review.parent / "findings-D.md").read_text(encoding="utf-8")
    m30 = re.search(r"\| " + need_pile + r": (\d+) mm × (\d+) m", d_text)
    m40 = re.search(r"On a (\d+) mm × (\d+) m pile", d_text)
    v.put("floor.pile.d", m30.group(1)), v.put("floor.pile.l", m30.group(2))
    v.put("never.pile.d", m40.group(1)), v.put("never.pile.l", m40.group(2))
    spp = git_show(f"{args.mock}:platform/mbi.platform/Window/SidePaneParts.cs")
    v.put("A3.least", re.search(r"WideCellDip = (\d+);", spp).group(1))
    pad_px, gap_px2 = round(int(re.search(r"PaddingDip = (\d+);", spp).group(1)) * scale), round(int(re.search(r"GapDip = (\d+);", spp).group(1)) * scale)
    tab = git_show(f"{args.mock}:modules/rebarx/mbi.rebarx.ui/RebarXDrawingTab.cs")
    v.put("A3.cap", re.search(r"SectionHeightDip = (\d+)", tab).group(1))
    v.put("A3.cellh", wide["cellPx"][1] / scale), v.put("B3.cellh", three["cellPx"][1] / scale)
    # The height rule: the elevation is the body's height less the sections' first row, never under the floor.
    floor_px = row("o1a-types-p1", big)["elevationPx"][1]
    lines = [r for r in log.values() if r["state"].split("-o1a-")[0] in ("clay-light", "clay-dark", "mint-light", "mint-dark", "contrast")
             and "-o1a-" in r["state"] and r.get("elevationPx")]
    if any(r["elevationPx"][1] != floor_px for r in lines):
        raise ask.BuildError("a capture's elevation is not at the floor: the page says the rule never acts")
    v.put("rule.lines", len(lines))
    first = load_log(args.first_log)
    for key, width in (("big", big), ("small", small)):
        r1 = first[("clay-light-o1a-types-p1", width)]
        need_body = floor_px + 2 * pad_px + int(re.search(r"first=(\d+)", r1["pane"]).group(1))
        v.put(f"rule.body.{key}", need_body / scale)
        v.put(f"rule.window.{key}", (r1["formClient"][1] + need_body - r1["body"][1]) / scale)
    # Before a scroll: the sections' first row under the elevation, its padding and the gap.
    for key, width in (("big", big), ("small", small)):
        v.put(f"scroll.shown.{key}", max(0, row("o1a-types-p1", width)["body"][1] - (pad_px + floor_px + gap_px2)) / scale)
    v.put("A3.perRow", row("o1a-types-p1", big)["body"][0] // wide["cellPx"][0])
    v.put("B3.perRow", row("o1a-cells-three", big)["body"][0] // three["cellPx"][0])

    # The cost of a follow, from the log.
    v.put("cost.p1p2", row("o1a-types-p2", big)["canvasesMadeAfterOpen"])

    # The review's counts.
    review = json.loads(args.review.read_text(encoding="utf-8"))
    for k, n in review["counts"].items():
        v.put("review." + k, n)

    # Pictures.
    img = {}
    for name in ("today-vs-o1a", "4d-blank-vs-keep", "4d-piles-blank-vs-keep", "band-outline-vs-fill", "cells-wide-vs-three"):
        img[name] = jpeg(comp / f"{name}.png", out / "img" / f"{name}.jpg")
    states = ["o1a-types-p1", "o1a-piles-b02", "o1a-cage-look-a", "o1a-left-out", "o1a-refused", "o1a-section-fails",
              "o1a-long-mark", "o1a-interim-types-p2", "o1a-piles-type-renamed-blank", "o1a-piles-type-renamed-keep",
              "o1a-keyboard", "o1a-zoom", "o1a-keyboard-pagedown", "o1a-first-open-keep", "o1a-left-out-other",
              "o1a-interim-left-out", "o1a-five-cuts"]
    for st in states:
        img[st] = jpeg(comp / f"pair-clay-light-{st}.png", out / "img" / f"{st}.jpg")
    for pack in ("clay-dark", "mint-light", "mint-dark", "contrast"):
        img[pack] = jpeg(comp / f"pair-{pack}-o1a-types-p1.png", out / "img" / f"{pack}.jpg")

    def fig(name: str, caption: str) -> str:
        w, h = img[name]
        alt = html.escape(re.sub(r"<[^>]+>", "", caption), quote=True)
        return (f'<figure><img src="img/{name}.jpg" width="{w}" height="{h}" alt="{alt}" loading="lazy">'
                f"<figcaption>{caption}</figcaption></figure>")

    big_size = f'{v.show("size.big.w")} × {v.show("size.big.h")}'
    small_size = f'{v.show("size.small.w")} × {v.show("size.small.h")}'

    def option(letter: str, title: str, body: str, recommended: bool = False) -> str:
        badge = '<span class="badge">Recommended</span><br>' if recommended else ""
        return f'<div class="option{" recommended" if recommended else ""}">{badge}<h3>{letter}. {title}</h3>{body}</div>'

    canvas = git_show(f"{sha}:platform/mbi.platform/Drawing/DrawingCanvas.cs")
    fail = re.search(r'FailureText = "([^"]+)"', canvas).group(1) + " / " + re.search(r'FailureLink = "([^"]+)"', canvas).group(1)

    def said(state: str) -> str:
        m = re.search(r"words=(.*?) trace=", row(state, small)["pane"])
        if not m or not m.group(1).strip():
            raise ask.BuildError(f"{state} says nothing in the log")
        return m.group(1).strip()

    def caption(state: str, needle: str) -> str:
        return next(c["caption"] for c in row(state, big)["sections"] if needle in c["caption"])

    words = [
        (row("o1a-types-p1", small)["heading"], "<code>D2</code>'s title, naming the type drawn"),
        (row("o1a-refused", small)["heading"], "<code>D2</code>'s title while no type is drawn: the tab's own name"),
        (said("o1a-types-star-blank"), "the «*» row (blank)"),
        (said("o1a-piles-notype-blank"), "a pile with no Type (blank)"),
        (said("o1a-piles-type-renamed-blank"), "a pile names a type that Pile types does not have (blank)"),
        (said("o1a-piles-type-renamed-keep"), "the type drawn was renamed or removed (keep)"),
        (said("o1a-refused"), "a table Excel refuses while a cell is edited, in the words of Cage's row"),
        (said("o1a-left-out"), "the type is left out; its words are <cite>#1464</cite>'s to improve"),
        (fail, "a section that fails to paint: the canvas's own words"),
        (caption("o1a-types-p1", "Section A"), "a section's caption, one set of bars to a line"),
        (caption("o1a-types-p2", "lapped"), "a cut through a lap counts its lines, then its bars"),
        (re.search(r"desc=(.*)$", row("o1a-interim-left-out", small)["export"]).group(1).strip(),
         "Export's reason, in the interim build, while the pane draws no type"),
    ]
    words_rows = "".join(f"<tr><td><code>{html.escape(w)}</code></td><td>{where}</td></tr>" for w, where in words)

    review_rows = "".join(
        f'<tr><td>{html.escape(stage)}</td><td class="n">{v.show("review." + k + ".must")}</td>'
        f'<td class="n">{v.show("review." + k + ".should")}</td><td class="n">{v.show("review." + k + ".optional")}</td>'
        f"<td>{note}</td></tr>"
        for stage, k, note in review["rows"])

    def to1(key: str, digits: int = 2) -> str:
        """A contrast ratio: its value, then «:1», which is notation and not a measured number."""
        return f'{v.show(key, digits)}<code class="r">:1</code>'

    o1a = "<code>O1 A</code>"
    states = [
        ("o1a-types-p1", "Pile types, on <code>P1</code>."),
        ("o1a-piles-b02", "Piles, on <code>B-02</code>: its type, <code>P3</code>."),
        ("o1a-cage-look-a", "Cage, with its row of pile types."),
        ("o1a-interim-types-p2", f"The interim build, before <cite>#1415</cite>: today's switch and Export, with {o1a}."),
        ("o1a-left-out", "A type left out."),
        ("o1a-refused", "A table Excel refuses while a cell is being edited."),
        ("o1a-section-fails", "A section that fails to paint."),
        ("o1a-long-mark", "A long mark: cut with «…», whole in the tooltip."),
        ("o1a-piles-type-renamed-blank", "A pile's type renamed in the workbook, under blank."),
        ("o1a-piles-type-renamed-keep", "The same, under keep."),
        ("o1a-keyboard", "A section reached by the keyboard."),
        ("o1a-keyboard-pagedown", "Page Down from the last section: the end of the pane."),
        ("o1a-first-open-keep", "The pane opened after <code>P2</code> was chosen: it draws <code>P2</code>."),
        ("o1a-left-out-other", "A type drawn while another is left out: the list comes first."),
        ("o1a-interim-left-out", "The interim build on a left-out type: Export is off, with its reason."),
        ("o1a-five-cuts", "Five cuts: section D, through a lap, counts its lines and bars."),
        ("o1a-zoom", "Zoomed in: the spiral's true turns."),
        ("clay-dark", "Clay dark."), ("mint-light", "Mint light."), ("mint-dark", "Mint dark."), ("contrast", "The contrast pack."),
    ]

    body = f"""
<header>
<h1>RebarX's Drawing pane: three choices, and the design to confirm</h1>
<p class="lead"><cite>#1379, stage 6.</cite> The pane draws the pile type of the row you are on, in the page in front,
with no picker. Every picture is the real window, captured by script at {v.show("dpi.percent")} %, at {big_size} and at
the window's least size, {small_size}. Each choice puts the recommended option first. Nothing is built before your answers.</p>
</header>
<main>
<h2 id="placement">The placement, beside today's layout (to confirm)</h2>
<p>Today the Drawing tab has a picker and a view switch (<cite>#1315</cite>). {o1a} drops the picker: the row decides, and
<code>D2</code>'s title names the type drawn. Before any scroll, at {small_size}, today's layout shows
{v.show("share.today.small")} % of the cage and {o1a} shows {v.show("share.o1a.small")} %. At {big_size}, both show it
whole: {v.show("share.today.big")} % and {v.show("share.o1a.big")} %.</p>
<p>Export and the <code>Sheet 2</code> view stay on the Drawing tab until <cite>#1415</cite> moves them to Output › Drawing,
in the same PR (<cite>the coordinator's ruling, #1379 -7944715267</cite>). That interim build is drawn below.</p>
{fig("today-vs-o1a", "Today's layout (left) beside <code>O1 A</code> (right), at both sizes.")}

<h2 id="empty">When the row has no pile type</h2>
<p>This covers the «*» row of a table, a pile whose Type is blank, and a pile whose Type names no type.</p>
<div class="options">
{option("A", "Blank", f'<p>The pane says what to do, and <code>D2</code> reads «Drawing». On the «*» row: «{html.escape(said("o1a-types-star-blank"))}» For a pile with no Type: «{html.escape(said("o1a-piles-notype-blank"))}»</p><p class="why">The pane never draws a type the row does not name. An empty state says what to do next (<cite>Supabase, empty-states.mdx@86c813ec:3, :6; copywriting.mdx@86c813ec:156-172</cite>). Supabase\'s own preview pane closes when nothing is chosen (<cite>PreviewPane.tsx@86c813ec:130</cite>); a pane that stays, with words, is the study\'s proposal.</p>', True)}
{option("B", "Keep", "<p>The type drawn last stays, and <code>D2</code> keeps its name, also beside a row with no type or with a type that is not drawn. Nothing on the pane names the row it came from.</p><p class=\"why\">The study's own idea: moving through new rows redraws nothing.</p>")}
</div>
{fig("4d-blank-vs-keep", "The «*» row on Pile types: blank (left) beside keep (right).")}
{fig("4d-piles-blank-vs-keep", "A pile with no Type, on Piles: blank (left) beside keep (right).")}

<h2 id="band">The spiral at fit</h2>
<p>You chose a band at fit (<cite>«(c) Band at fit (Recommended)», #1379 -7948907845</cite>). The band drawn for that answer was
filled at {v.show("alpha.percent")} %. The parts of a drawing need {to1("wcag.graphics", 0)} against what is next to them
(<cite>WCAG 2.2, 1.4.11</cite>), and the design system ships no value that fails it (<cite>Oxygen decision 0008</cite>).</p>
<div class="options">
{option("A", "The band's outline, no fill", f'<p>On the concrete, the bars stand at {to1("A2.bar")} and the rings at {to1("A2.ring")}, and the outline at {to1("A2.outline")}. The outline is set {v.show("A2.setoff", 0)} of the drawing\'s pixels outside the outer bars, so the bars meet the concrete: {v.show("A2.gap.px", 0)} px of it lie between them at {big_size}. Every colour stays the palette\'s.</p><p class="why">It keeps the system\'s values and passes: the first fix the design rules ask for.</p>', True)}
{option("B", "The band filled, as drawn for your answer", f'<p>On the band, the bars stand at {to1("B2.bar")} and the rings at {to1("B2.ring")}: under {to1("wcag.graphics", 0)}.</p>')}
</div>
{fig("band-outline-vs-fill", "The outline (left) beside the fill (right), at both sizes.")}
<p>In the dark packs, every line on the concrete stands at {to1("dark.clay-dark")} in Clay dark and {to1("dark.mint-dark")} in Mint dark,
with the outline or without it. That is today's drawing (<cite>#1273</cite>), not made worse here. Today's main draws the spiral's true
turns at fit (<cite>#1507</cite>); the band comes with <cite>#1454</cite>, and the pane draws the true turns until then.</p>
<p><cite>Computed from DrawingPalettes.cs and Polygon.cs at main {sha}; the window draws the concrete as {hexof(seen)}.</cite></p>

<h2 id="sections">The sections</h2>
<div class="options">
{option("A", "Wide cells", f'<p>Cells at least {v.show("A3.least")} DIP wide, as many to a row as fit: {v.show("A3.perRow")} to a row in this pane at {big_size}, each {v.show("A3.cell")} DIP. The bars are {v.show("A3.dot", 2)} DIP across and at least {v.show("A3.gap", 2)} DIP apart.</p><p class="why">Cards go one to a row where the space is narrow (<cite>Supabase, OverviewLearnMore.tsx@86c813ec:121</cite>).</p>', True)}
{option("B", "Three to a row", f'<p>{v.show("B3.perRow")} to a row, each {v.show("B3.cell")} DIP wide. The bars are {v.show("B3.dot", 2)} DIP across and at least {v.show("B3.gap", 2)} DIP apart: too small to tell apart.</p>')}
</div>
<p>Before a scroll at {big_size}, {v.show("scroll.shown.big", 0)} DIP of the sections' first row shows under the elevation: the top of
section A's {v.show("A3.cellh", 0)}-DIP cell when wide, or of each of three {v.show("B3.cellh", 0)}-DIP cells. At {small_size} the
elevation fills the pane, and {v.show("scroll.shown.small", 0)} DIP shows. The {v.show("A3.least")}-DIP threshold, the square cell and
its {v.show("A3.cap")}-DIP cap, today's section height, are the study's own values.</p>
{fig("cells-wide-vs-three", "The sections: wide cells (left) beside three to a row (right).")}

<h2 id="review-items">To review: the floor, the words, and every state</h2>
<p>The elevation is never shorter than {v.show("floor.dip")} DIP. The sections follow below it, and the pane scrolls.
The most any measured pile needs so that no two labels overlap is {v.show("floor.need")} DIP: a {v.show("floor.pile.d")} mm ×
{v.show("floor.pile.l")} m pile at {v.show("floor.need.percent")} %. The floor adds one {v.show("floor.step")}-DIP step of the
sweep, the study's own margin. No floor helps a {v.show("never.pile.d")} mm × {v.show("never.pile.l")} m pile: its «A» sits on
<code>0.00</code> at every height up to {v.show("floor.top")} DIP, as it does today (<cite>#1554</cite>).</p>
<p>Above the floor, the elevation takes the body's height less the sections' first row. In all {v.show("rule.lines")} captures the
floor decides. The rule takes over only in a body over {v.show("rule.body.big", 0)} DIP: a window over {v.show("rule.window.big", 0)} DIP
high at {v.show("size.big.w")} wide, or over {v.show("rule.window.small", 0)} DIP high at {v.show("size.small.w")} wide.</p>
<p>The study's own values, for your review: the floor; the {v.show("A3.least")}-DIP threshold, the square cell and its {v.show("A3.cap")}-DIP
cap; the caption's new words «, lapped: … bars» and «Ring …»; and a pane that stays with words when nothing is drawn.</p>
<p>A move to another type reuses the drawings already made, as today's picker does. From <code>P1</code> to <code>P2</code>,
{v.show("cost.p1p2")} sections are made again, because their count changes. <code>D2</code>'s title is redrawn alone.</p>
<table><tr><th>Words</th><th>Where</th></tr>{words_rows}</table>
{"".join(fig(st, cap) for st, cap in states)}

<h2 id="review">The review</h2>
<table><tr><th>Round</th><th>Must</th><th>Should</th><th>Optional</th><th></th></tr>{review_rows}</table>
<p>{review["text"]}</p>
<p>The reference sheet, with every element's source and class: <cite>{html.escape(review["sheet"])}</cite>.</p>
</main>
"""
    page = (f'<!DOCTYPE html>\n<html lang="en" dir="ltr">\n<head>\n<meta charset="utf-8">\n'
            f'<meta name="viewport" content="width=device-width,initial-scale=1">\n'
            f"<title>RebarX Drawing pane: choices</title>\n"
            f'<meta name="claude:search" content="A decision page for the Drawing pane of RebarX, a rebar shop-drawing module in an Excel add-in: '
            f'three choices shown side by side in screenshots of the real window, and a design to confirm. The reader compares the pictures and '
            f'answers each choice. It shows a pile cage elevation and its sections, a table of the pane\'s words and a summary of the design review. '
            f'Also called a design review page or an owner decision page.">\n'
            f"<style>{CSS}</style>\n</head>\n<body>\n{body}\n</body>\n</html>\n")
    n = ask.check(page, v)
    (out / "index.html").write_text(page, encoding="utf-8")
    question = {
        "questions": [
            {"header": "Empty row", "question": "When the row has no pile type, what should the Drawing pane show? («When the row has no pile type»)",
             "options": [f"Blank, with what to do (Recommended)", "Keep the last type drawn"]},
            {"header": "Spiral band", "question": "How is the spiral's band drawn at fit? («The spiral at fit»)",
             "options": [f"Outline only: bars {v.get('A2.bar'):.2f}:1, rings {v.get('A2.ring'):.2f}:1, outline {v.get('A2.outline'):.2f}:1 (Recommended)",
                         f"Filled: bars {v.get('B2.bar'):.2f}:1, rings {v.get('B2.ring'):.2f}:1"]},
            {"header": "Sections", "question": "How are the sections laid out? («The sections»)",
             "options": [f"Wide: bars {v.get('A3.dot'):.2f} DIP, {v.get('A3.gap'):.2f} apart (Recommended)",
                         f"Three to a row: bars {v.get('B3.dot'):.2f} DIP, {v.get('B3.gap'):.2f} apart"]},
            {"header": "Placement", "question": "Do you confirm O1 A's placement, the floor and the words? («The placement» and «To review»)",
             "options": ["Confirm (Recommended)", "Change something"]},
        ],
        "numbers_checked": n, "main": sha, "concrete": hexof(concrete), "band": hexof(band),
    }
    (out / "question.json").write_text(json.dumps(question, ensure_ascii=False, indent=2), encoding="utf-8")
    return question


def main() -> int:
    p = argparse.ArgumentParser()
    p.add_argument("--pics", type=pathlib.Path, required=True)
    p.add_argument("--comp", type=pathlib.Path, required=True)
    p.add_argument("--log", type=pathlib.Path, required=True)
    p.add_argument("--review", type=pathlib.Path, required=True)
    p.add_argument("--out", type=pathlib.Path, required=True)
    p.add_argument("--mock", default="72fee667")
    p.add_argument("--first-log", type=pathlib.Path, required=True)
    args = p.parse_args()
    try:
        q = build(args)
    except ask.BuildError as e:
        print("BUILD STOPPED:", e)
        return 1
    print(json.dumps(q, ensure_ascii=False, indent=1))
    return 0


if __name__ == "__main__":
    sys.exit(main())

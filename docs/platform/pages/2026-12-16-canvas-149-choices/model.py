"""The model behind the page for #149's DrawingCanvas: colours, sizes and view arithmetic.

Everything it knows it reads from the repository (read-only) or is given here as a named
input with its source:
  - the drawing roles' colours, parsed from the test renderer's `Colours` dictionary
    (tests/Platform.Tests/Drawing/SvgPicture.cs); there is no production palette yet;
  - the window's sizes, parsed from platform/mbi.window.core/WindowSizes.cs;
  - the scenes, the committed SVG pictures of RebarX's default pile
    (tests/RebarX.UI.Tests/Drawing/Pictures/rebarx-{elevation,section}-default.svg);
  - Oxygen's Clay pack values (inputs, as the task names them);
  - WCAG 2.2's relative luminance and contrast ratio.
"""
from __future__ import annotations

import base64
import colorsys
import math
import pathlib
import re
import warnings

REPO = pathlib.Path(__file__).resolve().parents[4]   # the repository root, from docs/platform/pages/<page>/
SVG_PICTURE = REPO / "tests/Platform.Tests/Drawing/SvgPicture.cs"
WINDOW_SIZES = REPO / "platform/mbi.window.core/WindowSizes.cs"
PICTURES = REPO / "tests/RebarX.UI.Tests/Drawing/Pictures"
ELEVATION_SVG = PICTURES / "rebarx-elevation-default.svg"
SECTION_SVG = PICTURES / "rebarx-section-default.svg"

# ---- inputs (named, with their source) ----------------------------------------------------
CLAY_LIGHT = {"background": "#FAF9F5", "foreground": "#141413", "brandLink": "#AE5630",
              "brand500": "#D97757", "mutedForeground": "#3D3D3A"}
CLAY_DARK = {"background": "#262624", "foreground": "#FAF9F5", "brand500": "#D97757"}
WHITE_SHEET = "#FFFFFF"
PANE_DEFAULT_WIDTH = 320          # the side pane's default width (task brief, #149)
BUTTON = 28                       # D2's buttons, 28 x 28 (the window's approved map)
FLOATING_MARGIN = 12              # React Flow Controls' offset from the corner (session's reading)
FLOATING_BUTTONS = 3              # +, -, fit
WHEEL_ZOOM = 1.2                  # one notch, option A
WHEEL_SCROLL = 48                 # one notch, option B, DIP
DOT_GAP = 16                      # Supabase's schema graph background gap
DOT_OPACITY = 0.25                # foreground-muted at 25 %
TARGET_GRAPHIC = 3.0              # WCAG 2.2 1.4.11
TARGET_TEXT = 4.5                 # WCAG 2.2 1.4.3
DISTINCT = 1.2                    # two roles closer than this, by contrast, are flagged
TEXT_ROLES = ("drawing.annotation", "drawing.structure")
FOREGROUND_ROLES = ("drawing.section-cut", "drawing.annotation", "drawing.structure")
SECTION_SCALE = 0.5               # the section is drawn at half its picture size beside the elevation
PAD = 28                          # SvgPicture.cs's Pad


# ---- the project's own files ----------------------------------------------------------------
def palette() -> dict[str, str]:
    """The role colours, as SvgPicture.cs's `Colours` dictionary holds them."""
    text = SVG_PICTURE.read_text(encoding="utf-8")
    block = re.search(r"Colours\s*=\s*new Dictionary<string, string>\s*\{(.*?)\};", text, re.S)
    if not block:
        raise ValueError("SvgPicture.cs has no Colours dictionary")
    found = dict(re.findall(r'\["([^"]+)"\]\s*=\s*"(#[0-9a-fA-F]{6})"', block.group(1)))
    if not found:
        raise ValueError("Colours is empty")
    return found


def window_sizes() -> dict[str, int]:
    text = WINDOW_SIZES.read_text(encoding="utf-8")
    return {name: int(value) for name, value in re.findall(r"public const int (\w+) = (\d+);", text)}


SIZES = window_sizes()
SIDE_PANE_NARROWEST = SIZES["SidePaneNarrowest"]
MINIMUM_WIDTH = SIZES["MinimumWidth"]
MINIMUM_HEIGHT = SIZES["MinimumHeight"]
PAGE_FLOOR = SIZES["PageFloor"]
TOP_ROW = SIZES["TopRowHeight"]
assert MINIMUM_WIDTH == PAGE_FLOOR + SIDE_PANE_NARROWEST
PANE_HEIGHT = MINIMUM_HEIGHT - TOP_ROW       # the side pane runs from under the top row to the bottom
TOOLBAR = TOP_ROW                            # D2, the pane's title row, drawn at the top row's height (assumed)
DRAW_HEIGHT = PANE_HEIGHT - TOOLBAR          # what is left for the drawing


# ---- WCAG 2.2 -----------------------------------------------------------------------------
def rgb(hex_colour: str) -> tuple[float, float, float]:
    h = hex_colour.lstrip("#")
    return tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))


def hexed(c: tuple[float, float, float]) -> str:
    return "#" + "".join(f"{round(max(0, min(1, x)) * 255):02X}" for x in c)


def luminance(hex_colour: str) -> float:
    def lin(x: float) -> float:
        return x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4
    r, g, b = (lin(x) for x in rgb(hex_colour))
    return 0.2126 * r + 0.7152 * g + 0.0722 * b


def contrast(a: str, b: str) -> float:
    la, lb = sorted((luminance(a), luminance(b)), reverse=True)
    return (la + 0.05) / (lb + 0.05)


def composite(top: str, alpha: float, under: str) -> str:
    return hexed(tuple(alpha * t + (1 - alpha) * u for t, u in zip(rgb(top), rgb(under))))


def shift_lightness(colour: str, background: str, target: float, step: float) -> str:
    """The same hue and saturation (HSL), lightness moved by `step` until the contrast on
    `background` reaches `target`."""
    h, l, s = colorsys.rgb_to_hls(*rgb(colour))
    candidate = colour
    while contrast(candidate, background) < target:
        l += step
        if not 0 <= l <= 1:
            raise ValueError(f"{colour} cannot reach {target} on {background}")
        candidate = hexed(colorsys.hls_to_rgb(h, l, s))
    return candidate


# ---- the palettes ---------------------------------------------------------------------------
def target(role: str) -> float:
    return TARGET_TEXT if role in TEXT_ROLES else TARGET_GRAPHIC


def light_palette_fixed() -> dict[str, str]:
    light = palette()
    fixed = dict(light)
    fixed["drawing.concrete"] = shift_lightness(light["drawing.concrete"], CLAY_LIGHT["background"],
                                                TARGET_GRAPHIC, -0.001)
    for role, colour in light.items():
        if role != "drawing.concrete":
            assert contrast(colour, CLAY_LIGHT["background"]) >= target(role), role
    return fixed


def dark_palette() -> dict[str, str]:
    dark = {}
    for role, colour in palette().items():
        if role in FOREGROUND_ROLES:
            dark[role] = CLAY_DARK["foreground"]
        else:
            dark[role] = shift_lightness(colour, CLAY_DARK["background"], target(role), 0.001)
    return dark


def close_pairs(colours: dict[str, str]) -> list[tuple[str, str, float]]:
    """Roles whose colours are within DISTINCT of each other by contrast, leaving out roles
    the light palette already gives one colour (aliases, such as bar and bar.1) and the
    roles drawn in the foreground colour on purpose (section-cut, annotation, structure)."""
    light = palette()
    roles = sorted(colours)
    pairs = []
    for i, a in enumerate(roles):
        for b in roles[i + 1:]:
            if light[a] == light[b] or (a in FOREGROUND_ROLES and b in FOREGROUND_ROLES):
                continue
            c = contrast(colours[a], colours[b])
            if c < DISTINCT:
                pairs.append((a, b, c))
    return pairs


def warn_close_pairs() -> None:
    dark = close_pairs(dark_palette())
    light = close_pairs(light_palette_fixed())
    if dark:
        warnings.warn(
            f"In the proposed dark palette, {len(dark)} pairs of roles are within contrast "
            f"{DISTINCT} of each other, so they differ by hue alone (as {len(light)} pairs "
            f"already do in the light palette): "
            + "; ".join(f"{a.removeprefix('drawing.')}/{b.removeprefix('drawing.')} {c:.2f}"
                        for a, b, c in dark) + ".")


# ---- the scenes ----------------------------------------------------------------------------
def _scene(path: pathlib.Path) -> str:
    """A committed scene picture without the test renderer's overlays: the white sheet, the
    dashed bounds and the caption lines go; the role layers stay."""
    svg = path.read_text(encoding="utf-8")
    svg = re.sub(r'<rect width="100%" height="100%" fill="#ffffff"/>\n', "", svg)
    svg = re.sub(r'<g data-layer="bounds".*?</g>\n', "", svg, flags=re.S)
    svg = re.sub(r'\n<text x="[^"]*" y="[^"]*" font-size="1[12]" fill="#(?:2b2b2b|6b6b6b)">.*?</text>', "", svg)
    return svg


def recoloured(path: pathlib.Path, colours: dict[str, str]) -> str:
    """The scene with every element's fill and stroke taken from `colours` by its data-role."""
    def element(m: re.Match) -> str:
        tag = m.group(0)
        role = re.search(r'data-role="([^"]+)"', tag)
        if not role or "data-layer" in tag:
            return tag
        colour = colours[role.group(1)]
        tag = re.sub(r'(?<![-\w])fill="#[0-9a-fA-F]{6}"', f'fill="{colour}"', tag)
        tag = re.sub(r'(?<![-\w])stroke="#[0-9a-fA-F]{6}"', f'stroke="{colour}"', tag)
        return tag
    return re.sub(r"<(?:path|polyline|polygon|circle|text)\b[^>]*>", element, _scene(path))


def data_uri(svg: str) -> str:
    return "data:image/svg+xml;base64," + base64.b64encode(svg.encode("utf-8")).decode("ascii")


def _numbers(pattern: str, text: str) -> list[float]:
    return [float(x) for x in re.findall(pattern, text)]


def scene_geometry() -> dict[str, float]:
    """The elevation and the section side by side, in picture pixels: the elevation as it is,
    the section at SECTION_SCALE to its right, centred on the cut's level."""
    elev = ELEVATION_SVG.read_text(encoding="utf-8")
    sect = SECTION_SVG.read_text(encoding="utf-8")
    pile = re.search(r'<path d="M([\d.]+),([\d.]+) ([\d.]+),[\d.]+ [\d.]+,([\d.]+)', elev)
    x0, top, x1, toe = (float(pile.group(i)) for i in (1, 2, 3, 4))
    cut = _numbers(r'data-layer="section-cut".*?points="[\d.]+,([\d.]+)', elev.replace("\n", " "))[0]
    width_e = float(re.search(r'width="([\d.]+)"', elev).group(1))
    last_label = max(_numbers(r'<text x="[\d.]+" y="([\d.]+)"[^>]*data-role', elev))
    circle = re.search(r'<circle cx="([\d.]+)" cy="([\d.]+)" r="([\d.]+)"', sect)
    scx, scy, sr = (float(circle.group(i)) for i in (1, 2, 3))
    size_s = float(re.search(r'width="([\d.]+)"', sect).group(1))
    length_m = float(re.search(r"a ([\d.]+) m cage", elev).group(1))
    height = last_label + PAD
    section_x = width_e                     # the section picture's left edge
    section_y = cut - scy * SECTION_SCALE   # its centre on the cut's level
    width = section_x + size_s * SECTION_SCALE
    return {"elev_width": width_e, "height": height, "width": width,
            "section_x": section_x, "section_y": section_y, "section_size": size_s,
            "section_cx": section_x + scx * SECTION_SCALE, "section_cy": cut,
            "section_r": sr * SECTION_SCALE,
            "pile_x0": x0, "pile_x1": x1, "top": top, "toe": toe, "cut": cut,
            "toe_x": (x0 + x1) / 2, "length_m": length_m,
            "px_per_m": (toe - top) / length_m}


# ---- the view --------------------------------------------------------------------------------
def fit(area_w: float, area_h: float) -> dict[str, float]:
    """Fit the whole scene in the area, centred."""
    g = scene_geometry()
    s = min(area_w / g["width"], area_h / g["height"])
    return {"scale": s, "ox": (area_w - g["width"] * s) / 2, "oy": (area_h - g["height"] * s) / 2}


def depth_at(y_screen: float, scale: float, oy: float) -> float:
    """The pile's depth in metres under a screen row of the drawing area, clamped to the pile."""
    g = scene_geometry()
    y = (y_screen - oy) / scale
    return max(0.0, min(g["length_m"], (y - g["top"]) / g["px_per_m"]))


def wheel_zoom(area_w: float, area_h: float) -> dict[str, float]:
    """Option A: fitted, then one notch zooms by WHEEL_ZOOM about a pointer on the pile's toe."""
    g = scene_geometry()
    f = fit(area_w, area_h)
    px = f["ox"] + g["toe_x"] * f["scale"]
    py = f["oy"] + g["toe"] * f["scale"]
    s1 = f["scale"] * WHEEL_ZOOM
    ox1, oy1 = px - g["toe_x"] * s1, py - g["toe"] * s1
    return {"s0": f["scale"], "ox0": f["ox"], "oy0": f["oy"], "s1": s1, "ox1": ox1, "oy1": oy1,
            "px": px, "py": py,
            "zoom0": 100.0, "zoom1": 100.0 * WHEEL_ZOOM,
            "dip_per_m0": f["scale"] * g["px_per_m"], "dip_per_m1": s1 * g["px_per_m"],
            "from0": depth_at(0, f["scale"], f["oy"]), "to0": depth_at(area_h, f["scale"], f["oy"]),
            "from1": depth_at(0, s1, oy1), "to1": depth_at(area_h, s1, oy1)}


def wheel_scroll(area_w: float, area_h: float) -> dict[str, float]:
    """Option B: the drawing at the pane's width (a ScrollViewer's document), then one notch
    scrolls WHEEL_SCROLL DIP down."""
    g = scene_geometry()
    s = area_w / g["width"]
    oy1 = -WHEEL_SCROLL
    return {"s": s, "ox": 0.0, "oy0": 0.0, "oy1": oy1, "content_h": g["height"] * s,
            "scroll": WHEEL_SCROLL, "dip_per_m": s * g["px_per_m"],
            "from0": depth_at(0, s, 0), "to0": depth_at(area_h, s, 0),
            "from1": depth_at(0, s, oy1), "to1": depth_at(area_h, s, oy1),
            "shift_m": WHEEL_SCROLL / (s * g["px_per_m"])}


def floating_controls(area_w: float, area_h: float) -> dict[str, float]:
    """Option B of Q3: three buttons stacked in the bottom-right corner, over the fitted drawing."""
    g = scene_geometry()
    f = fit(area_w, area_h)
    bw, bh = BUTTON, BUTTON * FLOATING_BUTTONS
    bx, by = area_w - FLOATING_MARGIN - bw, area_h - FLOATING_MARGIN - bh
    s = f["scale"]

    def overlap(x0, y0, x1, y1):
        w = max(0.0, min(x1, bx + bw) - max(x0, bx))
        h = max(0.0, min(y1, by + bh) - max(y0, by))
        return w * h
    sx0 = f["ox"] + g["section_x"] * s
    sy0 = f["oy"] + g["section_y"] * s
    ss = g["section_size"] * SECTION_SCALE * s
    drawing = overlap(f["ox"], f["oy"], f["ox"] + g["width"] * s, f["oy"] + g["height"] * s)
    return {"bx": bx, "by": by, "bw": bw, "bh": bh, "area": bw * bh,
            "pane_area": area_w * area_h, "share": 100.0 * bw * bh / (area_w * area_h),
            "over_drawing": drawing, "over_section": overlap(sx0, sy0, sx0 + ss, sy0 + ss),
            "scale": s, "ox": f["ox"], "oy": f["oy"]}


def dot_grid(area_w: float, area_h: float) -> dict[str, float]:
    dot = composite(CLAY_LIGHT["mutedForeground"], DOT_OPACITY, CLAY_LIGHT["background"])
    return {"columns": area_w // DOT_GAP, "rows": area_h // DOT_GAP,
            "count": (area_w // DOT_GAP) * (area_h // DOT_GAP),
            "dot": dot, "contrast": contrast(dot, CLAY_LIGHT["background"])}

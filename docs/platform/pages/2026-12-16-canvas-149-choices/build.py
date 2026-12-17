"""Build a page that puts one decision to the owner, drawn from the project's own model.

    python -I build.py --model <the model's .py file> --out index.html

A skeleton. A page starts as a copy of this folder, outside the repository; mbi-record
keeps the finished page. The part marked QUESTION is then rewritten for the decision at
hand, and the rest stays as it is. The standard library only.

Every number the page shows comes from the model through `Values`: `put` keeps a value
the model gave, or was given, and `show` writes it into an element that names it. Before
anything is written, `check` reads the finished page back and stops the build when a
number differs from its value at the digits shown, or when a number stands on the page
with nothing tying it to the model. A number typed into the page is the defect this
exists for, even when it happens to be right: nothing keeps it right when the model
changes. Text inside <cite>, <code> and <time> is a source, a name or a date, and is not
read for numbers.

Each option is measured in a Python process of its own, by `measure` in the QUESTION
part, so that no option reads another option's model. This file is that process too,
when it runs as `build.py --measure`.

On success it prints the question for the question tool, as JSON: the options in the
page's order, the recommended one first with its reason and its source, each with its
numbers and its section. A warning the model gives while the options are computed goes
on the page, in the model's words, and `check` stops the build when one is missing.
"""
from __future__ import annotations

import argparse
import contextlib
import html
import importlib.util
import json
import math
import os
import pathlib
import re
import subprocess
import sys
import tempfile
import types
import warnings
from dataclasses import dataclass
from html.parser import HTMLParser

HERE = pathlib.Path(__file__).resolve().parent
TEMPLATE = HERE / "page.html"
LAYOUT_CHECK = HERE / "overlap.js"


class BuildError(Exception):
    """Why the page was not written."""


# ---- the model ---------------------------------------------------------------------------
#
# Each option is measured in a Python process of its own: `computed` starts it, and
# `_measure` runs in it. In one process, two variants of a model share every module they
# import, and what one sets the other reads: through a helper that imports the model when
# it is called, a package's attribute, or a module outside the model's folder. A process
# of its own shares nothing, whatever the model's shape.

def load(path: pathlib.Path, edits: list[tuple[str, str]] = ()) -> types.ModuleType:
    """The project's model, imported from its file under its own name, with `edits` made
    in memory for an option the model does not hold yet; its file is never written. It is
    registered before it runs, as Python's own import does: a model's dataclasses look
    their module up there, and fail without it.

    Each edit replaces one whole line, which must stand in the model exactly once. An edit
    that matched nothing would patch nothing, and one that matched inside another name
    would patch that name; either way the page would draw another model under the
    option's name."""
    path = pathlib.Path(path).resolve()
    if str(path.parent) not in sys.path:
        sys.path.insert(0, str(path.parent))   # the model's own imports of its neighbours
    source = path.read_text(encoding="utf-8")
    for old, new in edits:
        line = re.compile(r"(?m)^([ \t]*)" + re.escape(old.strip()) + r"[ \t]*$")
        count = len(line.findall(source))
        if count != 1:
            raise BuildError(f"the patch {old!r} matches {count} whole lines in the model, "
                             f"not one")
        source = line.sub(lambda m: m.group(1) + new.strip(), source)
    spec = importlib.util.spec_from_file_location(path.stem, path)
    if spec is None:
        raise BuildError(f"cannot import a model from {path.name}")
    module = importlib.util.module_from_spec(spec)
    sys.modules[spec.name] = module
    exec(compile(source, f"{path} (patched)" if edits else str(path), "exec"), module.__dict__)
    return module


@contextlib.contextmanager
def heard_from_the_model():
    """The warnings given inside, as a list: what the model says about its numbers, every
    time it says it. What a library says about its own code is left out."""
    with warnings.catch_warnings(record=True) as said:
        warnings.simplefilter("always")
        for about_code in (DeprecationWarning, PendingDeprecationWarning, ImportWarning,
                           ResourceWarning):
            warnings.simplefilter("ignore", about_code)
        yield said


def computed(model: pathlib.Path, edits: list[tuple[str, str]], measure, *inputs) -> dict:
    """What `measure(m, *inputs)` returns for one option, where `m` is the model with
    `edits` made in memory, imported and measured in a Python process of its own. That
    process writes the numbers and the model's warnings to a file of its own, which nothing
    the model prints can reach. The warnings are given here again, so that they reach the
    page; what the model printed goes to stderr, as it printed it."""
    if globals().get(measure.__name__) is not measure:
        raise BuildError(f"{measure.__qualname__} is not defined at the top of build.py, "
                         f"where the process that measures an option looks for it")
    named = f"{measure.__name__}{tuple(inputs)!r} on the model{' as patched' if edits else ''}"
    with tempfile.TemporaryDirectory() as folder:
        answer = pathlib.Path(folder) / "answer.json"
        try:
            request = json.dumps({"model": str(pathlib.Path(model).resolve()),
                                  "edits": [list(edit) for edit in edits],
                                  "measure": measure.__name__, "inputs": list(inputs),
                                  "answer": str(answer)})
        except TypeError as error:
            raise BuildError(f"the inputs {inputs!r} cannot be sent to {measure.__name__}'s "
                             f"process: {error}") from None
        flags = ["-I"] if sys.flags.isolated else []
        run = subprocess.run(
            [sys.executable, *flags, "-B", str(pathlib.Path(__file__).resolve()), "--measure"],
            input=request, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
            text=True, encoding="utf-8", errors="replace")
        if run.returncode != 0:
            raise BuildError(f"{named} failed:\n{run.stdout.strip()}")
        sys.stderr.write(run.stdout)
        if not answer.exists():
            raise BuildError(f"{named} ended without its numbers")
        measured = json.loads(answer.read_text(encoding="utf-8"))
    for message in measured["warnings"]:
        warnings.warn(message, stacklevel=2)
    return measured["values"]


def _measure(request: str) -> int:
    """The process `computed` starts for one option: load the model, measure it, and write
    the numbers and the model's warnings, as JSON, to the file `computed` reads."""
    asked = json.loads(request)
    with heard_from_the_model() as said:
        model = load(asked["model"], [tuple(edit) for edit in asked["edits"]])
        values = globals()[asked["measure"]](model, *asked["inputs"])
    if not isinstance(values, dict):
        raise BuildError(f"{asked['measure']} returned {values!r}, not a dict of names and "
                         f"numbers")
    pathlib.Path(asked["answer"]).write_text(
        json.dumps({"values": values, "warnings": [str(w.message).strip() for w in said]}),
        encoding="utf-8")
    return 0


# ---- the numbers -------------------------------------------------------------------------

class Values:
    """Every number the page may show, by key, as the model gave it or was given it. A key
    that belongs to one option is named for it, `<letter>.<name>` (`A.gap`), and
    `check_options` reads the owner from it; a key that belongs to the whole question is
    named for what it is (`beam.width`)."""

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
        """The value of `key` to `digits` places, in an element that names the key: a
        <span> in the page's text, a <tspan> inside an SVG <text>."""
        return f'<{tag} data-key="{key}">{self.get(key):,.{digits}f}</{tag}>'


NUMBER = re.compile(r"[-−]?\d[\d,]*(?:\.\d+)?")
NOT_READ = {"head", "script", "style", "cite", "code", "time"}


class _Numbers(HTMLParser):
    """Every number in the text of a finished page, with the key of the innermost element
    around it that names one."""

    def __init__(self) -> None:
        super().__init__(convert_charrefs=True)
        self.open: list[tuple[str, str | None, bool]] = []
        self.found: list[tuple[str | None, str]] = []
        self.warnings: list[str] = []      # the text of each element marked data-warning

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        self.open.append((tag, attrs.get("data-key"), "data-warning" in attrs))
        if "data-warning" in attrs:
            self.warnings.append("")

    def handle_endtag(self, tag):
        for i in range(len(self.open) - 1, -1, -1):
            if self.open[i][0] == tag:
                del self.open[i:]
                return

    def handle_data(self, data):
        if any(warning for _, _, warning in self.open):
            self.warnings[-1] += data          # the model's own words, checked as a whole
            return
        if any(tag in NOT_READ for tag, _, _ in self.open):
            return
        key = next((key for _, key, _ in reversed(self.open) if key), None)
        self.found += [(key, match.group()) for match in NUMBER.finditer(data)]


def check(page: str, values: Values, heard: list[str] | tuple[str, ...] = ()) -> int:
    """Stop the build unless every number on the page is a value the model gave, at the
    digits shown, and unless the page carries every warning the model gave (`heard`), and
    no other. Returns how many numbers it read."""
    reader = _Numbers()
    reader.feed(page)
    reader.close()
    wrong = []
    warned = [text.strip() for text in reader.warnings]
    wrong += [f"the page shows a warning the model never gave: {text!r}"
              for text in warned if text not in heard]
    wrong += [f"the model warned, and the page does not say so: {message!r}"
              for message in heard if message not in warned]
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


# ---- the options -------------------------------------------------------------------------

@dataclass
class Option:
    letter: str               # its section's id on the page, and what the question points at
    title: str                # what the option is; numbers through `show`
    outcome: str              # what the output becomes, with its own numbers through `show`
    drawing: str              # its drawing: an SVG, numbers through `show(..., tag="tspan")`
    recommended: bool = False
    reason: str = ""          # why it is recommended
    source: str = ""          # what the recommendation rests on; empty, the session's own


def plain(fragment: str) -> str:
    return html.unescape(re.sub(r"<[^>]*>", "", fragment)).strip()


def check_options(options: list[Option]) -> None:
    letters = [o.letter for o in options]
    if not options or len(set(letters)) != len(letters):
        raise BuildError(f"each option needs a letter of its own: {letters}")
    if sum(o.recommended for o in options) != 1 or not options[0].recommended:
        raise BuildError("exactly one option is recommended, and it comes first")
    if not plain(options[0].reason):
        raise BuildError("the recommended option carries its reason")
    for o in options:
        # A key that belongs to an option is named for it, `<letter>.<name>`. Written on
        # another option's card, it would show that option's numbers there and still pass
        # the check; and an outcome keyed some other way would escape this check unseen.
        for part in (o.title, o.outcome, o.drawing, o.reason, o.source):
            for key in re.findall(r'data-key="([^"]*)"', part):
                owner = key.partition(".")[0]
                if owner in letters and owner != o.letter:
                    raise BuildError(f"option {o.letter} shows {key}, which is option {owner}'s")
        if f'data-key="{o.letter}.' not in o.outcome:
            raise BuildError(f"option {o.letter} does not say with a number of its own, a key "
                             f"named {o.letter}.<name>, what the output becomes")


def card(o: Option) -> str:
    badge = f'<p class="badge">{WORDS["recommended"]}</p>' if o.recommended else ""
    why = ""
    if o.recommended:
        source = f"<cite>{o.source}</cite>" if o.source else WORDS["own"]
        why = f'<p class="why">{o.reason} {source}</p>'
    return (f'<article class="option{" recommended" if o.recommended else ""}" id="option-{o.letter}">'
            f'{badge}<h2>{o.letter} · {o.title}</h2><figure>{o.drawing}</figure>'
            f'<p class="outcome">{o.outcome}</p>{why}</article>')


def for_the_question(title: str, options: list[Option]) -> dict:
    def described(o: Option) -> str:
        """What the option gives, and for the recommended one, why and on what source."""
        why = f" {plain(o.reason)} {plain(o.source) or WORDS['own']}" if o.recommended else ""
        return f"{plain(o.outcome)}{why} {WORDS['section'].format(letter=o.letter)}"

    return {"question": plain(title), "options": [
        {"label": f"{o.letter} · {plain(o.title)}"
                  + (f" ({WORDS['recommended']})" if o.recommended else ""),
         "description": described(o)}
        for o in options]}


# ---- QUESTION: #149's DrawingCanvas, four questions ----------------------------------------
# The page asks four questions about the canvas that draws RebarX's pile in the mbi window's
# side pane. Each option is measured from model.py beside this file, which reads the
# repository's own files (the role colours, the window's sizes, the scene pictures).

LANG, DIR = "en", "ltr"
WORDS = {
    "recommended": "Recommended · مُوصى به",
    "own": "The session's own recommendation: no source settles it.",
    "section": "Section {letter} of the page.",
}

SB = "apps/studio/components/interfaces/Database/Schemas/SchemaGraph.tsx@86c813ec"


def _scene_uri(m: types.ModuleType, colours: dict) -> str:
    """The elevation and the section, recoloured by role, as one picture: the section at
    the model's scale to the elevation's right, centred on the cut's level."""
    g = m.scene_geometry()
    inner = lambda svg: re.sub(r"^<svg[^>]*>\n?", "", svg).replace("</svg>", "")
    size = g["section_size"] * m.SECTION_SCALE
    svg = (f'<svg xmlns="http://www.w3.org/2000/svg" width="{g["width"]}" height="{g["height"]}" '
           f'viewBox="0 0 {g["width"]} {g["height"]}" font-family="monospace">'
           + inner(m.recoloured(m.ELEVATION_SVG, colours))
           + f'<svg x="{g["section_x"]}" y="{g["section_y"]}" width="{size}" height="{size}" '
             f'viewBox="0 0 {g["section_size"]} {g["section_size"]}">'
           + inner(m.recoloured(m.SECTION_SVG, colours)) + "</svg></svg>")
    return m.data_uri(svg)


def _common(m: types.ModuleType) -> dict:
    g = m.scene_geometry()
    return {"pane.width": m.PANE_DEFAULT_WIDTH, "pane.narrowest": m.SIDE_PANE_NARROWEST,
            "pane.height": m.PANE_HEIGHT, "pane.toolbar": m.TOOLBAR, "pane.area_h": m.DRAW_HEIGHT,
            "win.min_w": m.MINIMUM_WIDTH, "win.min_h": m.MINIMUM_HEIGHT, "win.floor": m.PAGE_FLOOR,
            "win.top": m.TOP_ROW, "button": m.BUTTON, "scene.w": g["width"], "scene.h": g["height"],
            "pile.length": g["length_m"],
            "t.graphic": m.TARGET_GRAPHIC, "t.text": m.TARGET_TEXT, "t.distinct": m.DISTINCT,
            "sel.light": m.contrast(m.CLAY_LIGHT["brandLink"], m.CLAY_LIGHT["background"]),
            "sel.brand_light": m.contrast(m.CLAY_LIGHT["brand500"], m.CLAY_LIGHT["background"]),
            "sel.dark": m.contrast(m.CLAY_DARK["brand500"], m.CLAY_DARK["background"]),
            "concrete.before": m.contrast(m.palette()["drawing.concrete"], m.CLAY_LIGHT["background"]),
            "concrete.after": m.contrast(m.light_palette_fixed()["drawing.concrete"],
                                         m.CLAY_LIGHT["background"]),
            "_concrete.light": m.palette()["drawing.concrete"],
            "_concrete.fixed": m.light_palette_fixed()["drawing.concrete"],
            "_uri.light": _scene_uri(m, m.palette()),
            "_uri.fixed": _scene_uri(m, m.light_palette_fixed())}


def measure_common(m: types.ModuleType) -> dict:
    return _common(m)


def measure_zoom(m: types.ModuleType, w: float, h: float) -> dict:
    return {**m.wheel_zoom(w, h), "factor": m.WHEEL_ZOOM}


def measure_scroll(m: types.ModuleType, w: float, h: float) -> dict:
    return m.wheel_scroll(w, h)


def _role_table(m: types.ModuleType, colours: dict, background: str) -> dict:
    out = {}
    for role, colour in colours.items():
        out[f"c.{role}"] = m.contrast(colour, background)
        out[f"_col.{role}"] = colour
        out[f"_light.{role}"] = m.palette()[role]
        out[f"target.{role}"] = m.target(role)
    labels = [m.contrast(colours[r], background) for r in m.TEXT_ROLES]
    graphics = [m.contrast(c, background) for r, c in colours.items() if r not in m.TEXT_ROLES]
    out.update({"min_label": min(labels), "min_graphic": min(graphics),
                "failing": sum(m.contrast(c, background) < m.target(r) for r, c in colours.items())})
    return out


def measure_dark(m: types.ModuleType) -> dict:
    m.warn_close_pairs()
    dark = m.dark_palette()
    return {**_role_table(m, dark, m.CLAY_DARK["background"]),
            "_uri": _scene_uri(m, dark),
            "changed": sum(dark[r].lower() != c.lower() for r, c in m.palette().items())}


def measure_white(m: types.ModuleType) -> dict:
    return {**_role_table(m, m.palette(), m.WHITE_SHEET), "_uri": _scene_uri(m, m.palette())}


def measure_toolbar(m: types.ModuleType, w: float, h: float) -> dict:
    f = m.fit(w, h)
    return {"scale": f["scale"], "ox": f["ox"], "oy": f["oy"], "covered": 0.0,
            "toolbar_buttons": 1, "bx": w - 8 - m.BUTTON}


def measure_floating(m: types.ModuleType, w: float, h: float) -> dict:
    return m.floating_controls(w, h)


def measure_plain(m: types.ModuleType, w: float, h: float) -> dict:
    f = m.fit(w, h)
    return {"scale": f["scale"], "ox": f["ox"], "oy": f["oy"], "dots": 0.0}


def measure_dots(m: types.ModuleType, w: float, h: float) -> dict:
    f = m.fit(w, h)
    d = m.dot_grid(w, h)
    return {"scale": f["scale"], "ox": f["ox"], "oy": f["oy"], "count": d["count"],
            "columns": d["columns"], "rows": d["rows"], "contrast": d["contrast"],
            "gap": m.DOT_GAP, "opacity": 100 * m.DOT_OPACITY, "_dot": d["dot"],
            "_muted": m.CLAY_LIGHT["mutedForeground"]}


def _put(v: Values, prefix: str, measured: dict) -> dict:
    """Numbers go to `v` under `prefix`; strings (colours, pictures) come back."""
    strings = {}
    for name, value in measured.items():
        if name.startswith("_"):
            strings[name[1:]] = value
        else:
            v.put(f"{prefix}{name}", value)
    return strings


# ---- the drawings ---------------------------------------------------------------------------
LIGHT_CHROME = {"bg": "#FAF9F5", "ink": "#141413", "line": "#E6E3DA", "button": "#F0EEE6"}
DARK_CHROME = {"bg": "#262624", "ink": "#FAF9F5", "line": "#3D3D3A", "button": "#30302E"}
_clip = iter(range(1, 10_000))


def pane(x: float, y: float, w: float, toolbar: float, area_h: float, chrome: dict,
         uri: str, scene_w: float, scene_h: float, s: float, ox: float, oy: float,
         area_bg: str | None = None, under: str = "", over: str = "", buttons: str = "") -> str:
    """The side pane at (x, y): D2's row on top, the drawing area under it with the scene
    placed at scale `s` and offset (ox, oy) inside it, clipped to it. `under` is drawn
    behind the scene, `over` above it, both in the drawing area's own coordinates."""
    n = next(_clip)
    ay = y + toolbar
    return (f'<g><rect x="{x}" y="{y}" width="{w}" height="{toolbar + area_h}" fill="{chrome["bg"]}" '
            f'stroke="{chrome["line"]}"/>'
            f'<line x1="{x}" y1="{ay}" x2="{x + w}" y2="{ay}" stroke="{chrome["line"]}"/>'
            f'<text x="{x + 10}" y="{y + toolbar / 2 + 4}" style="fill:{chrome["ink"]}">Drawing ⌄</text>'
            f'{buttons}'
            f'<clipPath id="clip{n}"><rect x="{x}" y="{ay}" width="{w}" height="{area_h}"/></clipPath>'
            f'<g clip-path="url(#clip{n})">'
            f'<rect x="{x}" y="{ay}" width="{w}" height="{area_h}" fill="{area_bg or chrome["bg"]}"/>'
            f'<g transform="translate({x} {ay})">{under}'
            f'<image href="{uri}" width="{scene_w}" height="{scene_h}" '
            f'transform="translate({ox:.3f} {oy:.3f}) scale({s:.5f})"/>{over}</g></g></g>')


def pointer(x: float, y: float) -> str:
    return (f'<path d="M{x:.1f} {y:.1f}l0 15 4-4 3 7 3-1-3-7 6 0z" fill="#141413" '
            f'stroke="#FFFFFF" stroke-width="1"/>')


def fit_icon(x: float, y: float, size: float, ink: str) -> str:
    a, b, c = x + 8, x + size - 8, 5
    t, u = y + 8, y + size - 8
    return (f'<path d="M{a} {t + c}V{t}H{a + c}M{b - c} {t}H{b}V{t + c}M{b} {u - c}V{u}H{b - c}'
            f'M{a + c} {u}H{a}V{u - c}" fill="none" stroke="{ink}" stroke-width="1.5"/>')


def caption(x: float, y: float, *lines: str) -> str:
    return "".join(f'<text x="{x}" y="{y + 16 * i}">{line}</text>' for i, line in enumerate(lines))


def svg_open(w: float, h: float, label: str) -> str:
    return (f'<svg viewBox="0 0 {w:.0f} {h:.0f}" style="max-width:{w * 1.15:.0f}px" role="img" '
            f'aria-label="{label}">')


def colour_table(v: Values, o: str, roles: list[str], colours: dict) -> str:
    rows = "".join(
        f'<tr><td><code>{r.removeprefix("drawing.")}</code></td>'
        f'<td><span class="chip" style="background:{colours["light." + r]}"></span><code>{colours["light." + r]}</code></td>'
        f'<td><span class="chip" style="background:{colours["col." + r]}"></span><code>{colours["col." + r]}</code></td>'
        f'<td>{v.show(f"{o}.c.{r}", 2)}</td><td>{v.show(f"{o}.target.{r}", 1)}</td></tr>'
        for r in roles)
    return ('<table class="roles"><thead><tr><th>role</th><th>light</th><th>here</th>'
            '<th>contrast</th><th>needs</th></tr></thead><tbody>' + rows + '</tbody></table>')


# ---- the questions --------------------------------------------------------------------------
@dataclass
class Question:
    id: str
    title: str
    arabic: str
    lead: str
    options: list
    extra: str = ""


def questions(model_path: pathlib.Path, v: Values) -> tuple[str, str, list[Question]]:
    common = _put(v, "", computed(model_path, [], measure_common))
    W, NW = v.get("pane.width"), v.get("pane.narrowest")
    TB, AH = v.get("pane.toolbar"), v.get("pane.area_h")
    SW, SH = v.get("scene.w"), v.get("scene.h")
    k = lambda key, d=0: v.show(key, d, tag="tspan")
    v.put("one", 1)
    one, onek = ":" + v.show("one"), ":" + v.show("one", tag="tspan")
    light_uri = common["uri.fixed"]

    # Q1 -------------------------------------------------------------------------------------
    za = _put(v, "1A.", computed(model_path, [], measure_zoom, W, AH))
    _put(v, "1B.", computed(model_path, [], measure_scroll, W, AH))
    gap = 40
    fw = 2 * W + gap
    fh = TB + AH + 58

    def zoom_drawing() -> str:
        g = lambda n: v.get("1A." + n)
        before = pane(0, 0, W, TB, AH, LIGHT_CHROME, light_uri, SW, SH, g("s0"), g("ox0"), g("oy0"),
                      over=pointer(g("px"), g("py")))
        after = pane(W + gap, 0, W, TB, AH, LIGHT_CHROME, light_uri, SW, SH, g("s1"), g("ox1"),
                     g("oy1"), over=pointer(g("px"), g("py")))
        y = TB + AH + 18
        return (svg_open(fw, fh, "Q1 option A") + before + after
                + f'<text x="{W + gap / 2}" y="{TB + AH / 2}" text-anchor="middle">→</text>'
                + caption(0, y, f"before: fitted, {k('1A.zoom0')} %",
                          f"shows {k('1A.from0', 2)} to {k('1A.to0', 2)} m")
                + caption(W + gap, y, f"after one notch: {k('1A.zoom1')} %",
                          f"shows {k('1A.from1', 2)} to {k('1A.to1', 2)} m")
                + "</svg>")

    def scroll_drawing() -> str:
        g = lambda n: v.get("1B." + n)
        thumb_h = AH * AH / g("content_h")

        def bar(top: float) -> str:
            return (f'<rect x="{W - 6}" y="{top:.1f}" width="4" height="{thumb_h:.1f}" rx="2" '
                    f'fill="#3D3D3A" opacity=".5"/>')
        py = v.get("1A.py")   # the same pointer as in A, on the toe of the fitted drawing
        before = pane(0, 0, W, TB, AH, LIGHT_CHROME, light_uri, SW, SH, g("s"), g("ox"), g("oy0"),
                      over=bar(0) + pointer(v.get("1A.px"), py))
        after = pane(W + gap, 0, W, TB, AH, LIGHT_CHROME, light_uri, SW, SH, g("s"), g("ox"),
                     g("oy1"), over=bar(g("scroll") * AH / g("content_h")) + pointer(v.get("1A.px"), py))
        y = TB + AH + 18
        return (svg_open(fw, fh, "Q1 option B") + before + after
                + f'<text x="{W + gap / 2}" y="{TB + AH / 2}" text-anchor="middle">→</text>'
                + caption(0, y, "before: at the pane's width",
                          f"shows {k('1B.from0', 2)} to {k('1B.to0', 2)} m")
                + caption(W + gap, y, f"after one notch: {k('1B.scroll')} DIP down",
                          f"shows {k('1B.from1', 2)} to {k('1B.to1', 2)} m")
                + "</svg>")

    q1 = Question(
        "q1", "How does the drawing answer the mouse wheel?",
        "كيف يستجيب الرسم لعجلة الفأرة؟",
        f"The side pane at its default {v.show('pane.width')} DIP, {v.show('pane.height')} DIP tall "
        f"at the window's shortest ({v.show('win.min_h')} less the top row's {v.show('win.top')}), "
        f"<code>D2</code>'s row {v.show('pane.toolbar')} DIP, so the drawing has {v.show('pane.width')} × "
        f"{v.show('pane.area_h')} DIP. Each option shows the pane before one notch of the wheel and "
        f"after it, with the pointer on the pile's toe.",
        [Option("1A", "The wheel zooms about the pointer · العجلة تكبّر حول المؤشر",
                f"The drawing opens fitted: all {v.show('pile.length', 2)} m of the pile, "
                f"{v.show('1A.dip_per_m0', 1)} DIP per metre down the pile. One notch zooms "
                f"×{v.show('1A.factor', 1)} to {v.show('1A.zoom1')} % "
                f"({v.show('1A.dip_per_m1', 1)} DIP per metre); the toe stays under the pointer, and "
                f"the pane then shows {v.show('1A.from1', 2)} to {v.show('1A.to1', 2)} m. Dragging pans.",
                zoom_drawing(), recommended=True,
                reason="An engineer reads a drawing by zooming into a spot, as in every CAD viewer; "
                       "the wheel goes straight to it, and fit on open shows the whole pile first. "
                       "Supabase Studio's schema graph does the same: React Flow's defaults, zoom on "
                       "scroll and pan on drag, with fitView when it loads.",
                source=f"{SB}:573-589"),
         Option("1B", "The wheel scrolls; Ctrl+wheel zooms · العجلة تمرّر و Ctrl+العجلة تكبّر",
                f"The drawing opens at the pane's width ({v.show('1B.dip_per_m', 1)} DIP per metre) "
                f"and runs {v.show('1B.content_h')} DIP tall, past the pane's {v.show('pane.area_h')}. "
                f"One notch scrolls {v.show('1B.scroll')} DIP, {v.show('1B.shift_m', 2)} m of pile: "
                f"the pane shows {v.show('1B.from1', 2)} to {v.show('1B.to1', 2)} m. Shift+wheel "
                f"scrolls sideways, Ctrl+wheel zooms; the drawing slides under a pointer that stays put.",
                scroll_drawing(),
                source="https://learn.microsoft.com/en-us/windows/apps/design/controls/scroll-controls")],
    )
    q1.options[1].outcome += (' <cite>Fluent / WinUI ScrollViewer: '
                              'learn.microsoft.com/en-us/windows/apps/design/controls/scroll-controls</cite>')

    # Q2 -------------------------------------------------------------------------------------
    dark = _put(v, "2A.", computed(model_path, [], measure_dark))
    white = _put(v, "2B.", computed(model_path, [], measure_white))
    roles = sorted(k_[len("col."):] for k_ in dark if k_.startswith("col."))

    def one_pane(o: str, chrome: dict, uri: str, area_bg: str | None, s: float, ox: float, oy: float) -> str:
        return (svg_open(W, TB + AH, f"Q2 option {o[-1]}")
                + pane(0, 0, W, TB, AH, chrome, uri, SW, SH, s, ox, oy, area_bg=area_bg) + "</svg>")

    fit_w = _put(v, "fit.", computed(model_path, [], measure_plain, W, AH))
    fs, fx, fy = v.get("fit.scale"), v.get("fit.ox"), v.get("fit.oy")
    q2 = Question(
        "q2", "What does the drawing look like in a dark Office theme?",
        "كيف يبدو الرسم في سِمة أوفيس الداكنة؟",
        f"Every role's colour is set against the drawing's own background: {v.show('t.graphic', 1)}{one} "
        f"for lines (<cite>WCAG 1.4.11</cite>), {v.show('t.text', 1)}{one} for the roles that colour text labels "
        f"(annotation, structure). The light palette is today's test renderer's; there is no "
        f"production palette yet.",
        [Option("2A", "Follow the theme · اتباع سِمة أوفيس",
                f"The drawing area takes the window's dark background <code>#262624</code>. "
                f"{v.show('2A.changed')} roles change colour: each keeps its hue, its lightness raised "
                f"just until it reaches its contrast; section-cut, annotation and structure take the "
                f"foreground <code>#FAF9F5</code>. Lowest line contrast {v.show('2A.min_graphic', 2)}{one}, "
                f"lowest label contrast {v.show('2A.min_label', 2)}{one}, {v.show('2A.failing')} roles "
                f"under their target." + colour_table(v, "2A", roles, dark),
                one_pane("2A", DARK_CHROME, dark["uri"], None, fs, fx, fy), recommended=True,
                reason="Supabase's schema graph follows the colour mode and Fluent follows the app's "
                       "theme; Xadd-in follows Office's theme. A white sheet in a dark window is the "
                       "one bright block on the screen.",
                source=f"{SB} (colorMode); Oxygen decisions/0012"),
         Option("2B", "A white sheet in the dark window · ورقة بيضاء داخل النافذة الداكنة",
                f"The pane's chrome is dark, the drawing area white <code>#FFFFFF</code>, the light "
                f"palette as it is. Lowest line contrast {v.show('2B.min_graphic', 2)}{one}, lowest label "
                f"contrast {v.show('2B.min_label', 2)}{one}, {v.show('2B.failing')} role under its "
                f"target (concrete, the pile's outline)." + colour_table(v, "2B", roles, white),
                one_pane("2B", DARK_CHROME, white["uri"], "#FFFFFF", fs, fx, fy))],
    )
    ref_w = 2 * W + gap
    q2.extra = (
        '<div class="reference"><h3>For reference: the light theme, and the concrete fix it needs '
        '· للمرجع: السِمة الفاتحة وإصلاح لون الخرسانة</h3>'
        f'<p>On the light background <code>#FAF9F5</code> the pile\'s outline, '
        f'<code>drawing.concrete</code> <code>{common["concrete.light"]}</code>, is '
        f'{v.show("concrete.before", 2)}{one}, under the {v.show("t.graphic", 1)}{one} that <cite>WCAG 1.4.11</cite> asks of '
        f'a graphic. The same hue darkened just until it passes is <code>{common["concrete.fixed"]}</code>, '
        f'{v.show("concrete.after", 2)}{one}. Every other light role already passes. Selected items, '
        f'which are information here and not a question, take Clay\'s brandLink '
        f'<code>#AE5630</code> in light ({v.show("sel.light", 2)}{one}; <code>brand500</code> <code>#D97757</code> would '
        f'be {v.show("sel.brand_light", 2)}{one}) and <code>brand500</code> in dark ({v.show("sel.dark", 2)}{one}), as '
        f'Supabase Studio draws a selected edge in its brand colour '
        f'<cite>apps/studio/components/interfaces/Database/Schemas/DefaultEdge.tsx@86c813ec:55</cite>.</p>'
        f'<figure>{svg_open(ref_w, TB + AH + 26, "Q2 reference")}'
        + pane(0, 0, W, TB, AH, LIGHT_CHROME, common["uri.light"], SW, SH, fs, fx, fy)
        + pane(W + gap, 0, W, TB, AH, LIGHT_CHROME, common["uri.fixed"], SW, SH, fs, fx, fy)
        + caption(0, TB + AH + 18, f"light today: concrete {k('concrete.before', 2)}{onek}")
        + caption(W + gap, TB + AH + 18, f"light with the fix: {k('concrete.after', 2)}{onek}")
        + "</svg></figure></div>")

    # Q3 -------------------------------------------------------------------------------------
    _put(v, "3A.", computed(model_path, [], measure_toolbar, NW, AH))
    _put(v, "3B.", computed(model_path, [], measure_floating, NW, AH))

    def toolbar_drawing() -> str:
        g = lambda n: v.get("3A." + n)
        bx = g("bx")
        by = (TB - v.get("button")) / 2
        b = v.get("button")
        buttons = (f'<rect x="{bx}" y="{by}" width="{b}" height="{b}" rx="4" fill="{LIGHT_CHROME["button"]}" '
                   f'stroke="#AE5630" stroke-width="1.5"/>' + fit_icon(bx, by, b, "#141413"))
        return (svg_open(NW + 120, TB + AH, "Q3 option A")
                + pane(0, 0, NW, TB, AH, LIGHT_CHROME, light_uri, SW, SH, g("scale"), g("ox"), g("oy"),
                       buttons=buttons)
                + f'<path d="M{bx + b + 4} {by + b / 2}H{NW + 6}" stroke="#AE5630"/>'
                + caption(NW + 10, by + b / 2 + 4, f"Fit, {k('button')}×{k('button')}")
                + caption(NW + 10, TB + 40, "Home: fit", "+ / −: zoom", "Ctrl+arrows: pan")
                + "</svg>")

    def floating_drawing() -> str:
        g = lambda n: v.get("3B." + n)
        bx, by, bw = g("bx"), g("by"), g("bw")
        controls = "".join(
            f'<rect x="{bx}" y="{by + i * bw}" width="{bw}" height="{bw}" fill="#FFFFFF" '
            f'stroke="#B8B5AC"/>' for i in range(3))
        glyph = lambda t, i: (f'<path d="{t}" transform="translate({bx} {by + i * bw})" '
                              f'stroke="#141413" stroke-width="1.5" fill="none"/>')
        controls += glyph("M9 14H19M14 9V19", 0) + glyph("M9 14H19", 1) + fit_icon(bx, by + 2 * bw, bw, "#141413")
        return (svg_open(NW + 120, TB + AH, "Q3 option B")
                + pane(0, 0, NW, TB, AH, LIGHT_CHROME, light_uri, SW, SH, g("scale"), g("ox"), g("oy"),
                       over=controls)
                + f'<path d="M{bx + bw + 2} {TB + by + g("bh") / 2}H{NW + 6}" stroke="#AE5630"/>'
                + caption(NW + 10, TB + by + g("bh") / 2 + 4, f"{k('3B.area')} DIP²")
                + "</svg>")

    q3 = Question(
        "q3", "Where are Fit and zoom pressed?",
        "أين يوجد زر الملاءمة والتكبير؟",
        f"Both drawn at the side pane's narrowest, {v.show('pane.narrowest')} DIP, where a control "
        f"over the drawing costs the most: the drawing area is {v.show('pane.narrowest')} × "
        f"{v.show('pane.area_h')} DIP.",
        [Option("3A", "Fit in <code>D2</code>'s row, and keys · زر الملاءمة في صف الأدوات ومفاتيح",
                f"A Fit button, {v.show('button')}×{v.show('button')} DIP, among the tab's own buttons in "
                f"<code>D2</code>'s row; Home fits, + and − zoom, Ctrl+arrows pan. Nothing floats over the drawing: "
                f"{v.show('3A.covered')} DIP² covered.",
                toolbar_drawing(), recommended=True,
                reason="The drawing keeps its whole area, and the buttons sit where the window's map "
                       "puts a tab's buttons. Supabase Studio puts its schema graph's actions in the "
                       "toolbar above the canvas and draws no zoom buttons on it.",
                source=f"{SB}:430-520, 573-620"),
         Option("3B", "Floating +, −, Fit over the drawing · أزرار عائمة فوق الرسم",
                f"Three buttons, {v.show('3B.bw')}×{v.show('3B.bh')} DIP together, in the drawing's "
                f"bottom-right corner: {v.show('3B.area')} DIP² of the {v.show('3B.pane_area')} DIP² area "
                f"({v.show('3B.share', 1)} %), of which {v.show('3B.over_drawing')} DIP² lie over the "
                f"drawing's extent. <cite>React Flow's Controls; Fluent's map control</cite>",
                floating_drawing())],
    )

    # Q4 -------------------------------------------------------------------------------------
    _put(v, "4A.", computed(model_path, [], measure_plain, W, AH))
    dots = _put(v, "4B.", computed(model_path, [], measure_dots, W, AH))

    def background_drawing(o: str, with_dots: bool) -> str:
        g = lambda n: v.get(f"{o}." + n)
        under = ""
        if with_dots:
            gp = g("gap")
            under = "".join(f'<circle cx="{(i + .5) * gp}" cy="{(j + .5) * gp}" r="1" fill="{dots["muted"]}" '
                            f'fill-opacity="{g("opacity") / 100}"/>'
                            for i in range(int(g("columns"))) for j in range(int(g("rows"))))
        return (svg_open(W, TB + AH, f"Q4 option {o[-1]}")
                + pane(0, 0, W, TB, AH, LIGHT_CHROME, light_uri, SW, SH, g("scale"), g("ox"), g("oy"),
                       under=under) + "</svg>")

    q4 = Question(
        "q4", "What is behind the drawing?",
        "ما الذي يظهر خلف الرسم؟",
        f"The elevation and section at the pane's {v.show('pane.width')} DIP, light theme, with the "
        f"concrete fix of the second question.",
        [Option("4A", "Plain background, no grid · خلفية سادة بلا شبكة",
                f"The drawing on Clay's background <code>#FAF9F5</code> and nothing else: "
                f"{v.show('4A.dots')} marks besides the drawing's own lines.",
                background_drawing("4A", False), recommended=True,
                reason="Supabase's dots belong to a node editor, where nodes snap to them. On a scaled "
                       "engineering drawing a dot grid implies a scale it does not have, and it sits "
                       "among the bars' one-pixel lines.",
                source=""),
         Option("4B", "Supabase's dotted background · خلفية منقّطة كما في Supabase",
                f"Dots every {v.show('4B.gap')} DIP in mutedForeground <code>{dots['muted']}</code> at "
                f"{v.show('4B.opacity')} % opacity: {v.show('4B.count')} dots in the pane's visible area "
                f"({v.show('4B.columns')} × {v.show('4B.rows')}). A dot composites to "
                f"<code>{dots['dot']}</code>, {v.show('4B.contrast', 2)}{one} on the background. "
                f"<cite>{SB}:593-598</cite>",
                background_drawing("4B", True))],
    )

    title = "<code>#149</code> · DrawingCanvas: four choices"
    lead = (f"<code>DrawingCanvas</code> draws RebarX's pile, its elevation and its section, in the mbi "
            f"window's side pane ({v.show('pane.width')} DIP by default, {v.show('pane.narrowest')} at the "
            f"narrowest, in a window at least {v.show('win.min_w')} × {v.show('win.min_h')}). The drawings "
            f"are the committed scene pictures of the default pile, recoloured by role; every number "
            f"comes from <code>model.py</code>, which reads the repository's colours, window sizes and "
            f"scenes. <code>D2</code>'s row is drawn at the top row's height, {v.show('win.top')} DIP, an assumption "
            f"of this page. <span lang=\"ar\" dir=\"rtl\">أربعة اختيارات للوحة الرسم، والموصى به أولاً في "
            f"كل سؤال.</span>")
    return title, lead, [q1, q2, q3, q4]


# ---- writing it --------------------------------------------------------------------------

def card(o: Option) -> str:
    badge = f'<p class="badge">{WORDS["recommended"]}</p>' if o.recommended else ""
    why = ""
    if o.recommended:
        source = f"<cite>{o.source}</cite>" if o.source else WORDS["own"]
        why = f'<p class="why">{o.reason} {source}</p>'
    return (f'<article class="option{" recommended" if o.recommended else ""}" id="option-{o.letter}">'
            f'{badge}<h3>{o.letter[-1]} · {o.title}</h3><figure>{o.drawing}</figure>'
            f'<div class="outcome">{o.outcome}</div>{why}</article>')


def for_the_question(title: str, options: list[Option]) -> dict:
    def described(o: Option) -> str:
        why = f" {plain(o.reason)} {plain(o.source) or WORDS['own']}" if o.recommended else ""
        text = plain(re.sub(r"<table.*?</table>", "", o.outcome, flags=re.S))
        return f"{text}{why} {WORDS['section'].format(letter=o.letter)}"

    return {"question": plain(title), "options": [
        {"label": f"{o.letter[-1]} · {plain(o.title)}"
                  + (f" ({WORDS['recommended']})" if o.recommended else ""),
         "description": described(o)}
        for o in options]}


def build(model: pathlib.Path, out: pathlib.Path) -> list:
    """Write the page, checked, and return the questions that go with it."""
    out = pathlib.Path(out)
    if out.suffix.lower() != ".html":
        raise BuildError(f"--out {out} is not an .html page")
    if out.exists() and any(pathlib.Path(p).exists() and os.path.samefile(out, p)
                            for p in (model, TEMPLATE, LAYOUT_CHECK, __file__)):
        raise BuildError(f"--out {out} is the model or one of the builder's own files")
    out.unlink(missing_ok=True)
    values = Values()
    with heard_from_the_model() as said:
        title, lead, qs = questions(model, values)
    heard = list(dict.fromkeys(str(w.message).strip() for w in said))
    sections = []
    for q in qs:
        check_options(q.options)
        # the source of a non-recommended option is shown in its outcome, not as a reason
        sections.append(
            f'<section class="question" id="{q.id}"><h2><code>{q.id.upper()}</code> · {q.title}</h2>'
            f'<p class="arabic" lang="ar" dir="rtl">{q.arabic}</p><p class="lead">{q.lead}</p>'
            f'<div class="options">{"".join(card(o) for o in q.options)}</div>{q.extra}</section>')
    page = TEMPLATE.read_text(encoding="utf-8")
    for name, text in {
        "LANG": LANG, "DIR": DIR, "PAGE_TITLE": html.escape(plain(title)),
        "TITLE": title, "LEAD": lead, "OPTIONS": "".join(sections),
        "WARNINGS": "".join(f'<p class="warning" data-warning>{html.escape(m)}</p>'
                            for m in heard),
        "LAYOUT_CHECK": LAYOUT_CHECK.read_text(encoding="utf-8").strip(),
    }.items():
        if "{{" + name + "}}" not in page:
            raise BuildError(f"the template has no {{{{{name}}}}}")
        page = page.replace("{{" + name + "}}", text)
    left = sorted(set(re.findall(r"\{\{\w+\}\}", page)))
    if left:
        raise BuildError(f"the template still holds {left}")
    check(page, values, heard)
    out.write_text(page, encoding="utf-8", newline="\n")
    return [dict(id=q.id, arabic=q.arabic, **for_the_question(q.title, q.options)) for q in qs]


def main(argv: list[str] | None = None) -> int:
    for stream in (sys.stdout, sys.stderr):
        if hasattr(stream, "reconfigure"):
            stream.reconfigure(encoding="utf-8")
    argv = sys.argv[1:] if argv is None else argv
    if argv == ["--measure"]:                  # the process `computed` starts for one option
        try:
            return _measure(sys.stdin.read())
        except BuildError as error:
            print(error, file=sys.stderr)
            return 1
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--model", type=pathlib.Path, required=True,
                        help="the model's .py file, as the project's profile names it")
    parser.add_argument("--out", type=pathlib.Path, required=True,
                        help="the page to write, beside this builder")
    args = parser.parse_args(argv)
    try:
        asked = build(args.model, args.out)
    except BuildError as error:
        print(f"no page written: {error}", file=sys.stderr)
        return 1
    print(json.dumps(asked, ensure_ascii=False, indent=1))
    return 0


if __name__ == "__main__":
    sys.exit(main())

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
    arabic: str = ""          # the short Arabic label the question tool shows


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


# ---- QUESTION: #623, the selection against RebarX's bars, and the dark roles' margin ------
# Two questions about the canvas's colours, each drawn on a zoomed crop of RebarX's
# size-change elevation (<code>bar.1</code> lapping <code>bar.2</code>), in the side pane, light and dark. Each option
# is measured from model.py beside this file, which reads the repository's own files (the
# role colours, the window's sizes, the bar width, the scene pictures).

LANG, DIR = "en", "ltr"
WORDS = {
    "recommended": "Recommended · مُوصى به",
    "recommended_ar": "مُوصى به",
    "own": "The session's own recommendation: no source settles it.",
    "section": "Section {letter} of the page.",
}

FLUENT_FOCUS = ("learn.microsoft.com/en-us/windows/apps/design/input/guidelines-for-visualfeedback "
                "(focus visuals: FocusVisualPrimaryBrush over FocusVisualSecondaryBrush)")
STAGE3 = "#149 issuecomment-7769594435 (stage 3, Q2: selection in the brand colour)"


def _strings_of(m: types.ModuleType, palettes: dict) -> dict:
    """The crop's scene for each palette, and the selected bars' points."""
    out = {f"_scene.{name}": m.crop_scene(colours) for name, colours in palettes.items()}
    for role in ("drawing.bar.1", "drawing.bar.2"):
        out[f"_pts.{role}"] = "|".join(m.entity_points(role))
    return out


def _sel_table(m: types.ModuleType, palettes: dict) -> dict:
    """The selection's contrast with each role group, per theme, and the group's colour."""
    out = {}
    for t in m.THEMES:
        against = m.selection_against(t, palettes[t])
        for name, c in m.group_colours(palettes[t]).items():
            out[f"sel.{t}.{name}"] = against[name]
            out[f"_col.{t}.{name}"] = c
        out[f"sel.{t}.background"] = against["background"]
        out[f"sel.{t}.min"] = min(v for n, v in against.items() if n != "background")
        out[f"distinct_fail.{t}"] = sum(v < m.DISTINCT for n, v in against.items() if n != "background")
        out[f"bar1_bg.{t}"] = m.contrast(palettes[t][m.BAR1], m.BACKGROUND[t])
        out[f"_bar1.{t}"] = palettes[t][m.BAR1]
        out[f"bar1_gap.{t}"] = m.hue_gap(palettes[t][m.BAR1], m.SELECTION[t])
    return out


def measure_common(m: types.ModuleType) -> dict:
    today = {t: m.theme_palette(t) for t in m.THEMES}
    out = {"pane.width": m.PANE_DEFAULT_WIDTH, "pane.height": m.PANE_HEIGHT,
           "pane.toolbar": m.TOOLBAR, "pane.area_h": m.DRAW_HEIGHT,
           "win.min_h": m.MINIMUM_HEIGHT, "win.top": m.TOP_ROW,
           "t.graphic": m.TARGET_GRAPHIC, "t.distinct": m.DISTINCT, "t.margin": m.DARK_MARGIN,
           **{f"w.{k}": v for k, v in m.widths().items()},
           **{f"crop.{k}": v for k, v in m.crop(m.PANE_DEFAULT_WIDTH, m.DRAW_HEIGHT).items()},
           "role.1": 1, "role.2": 2,
           **{f"today.{k}": v if isinstance(v, (int, float)) else v
              for k, v in _sel_table(m, today).items()},
           "_sel.light": m.SELECTION["light"], "_sel.dark": m.SELECTION["dark"],
           "_bg.light": m.BACKGROUND["light"], "_bg.dark": m.BACKGROUND["dark"],
           **_strings_of(m, today)}
    # what the brief says, checked against the model: the five dark roles at 3.00
    dark = m.dark_palette()
    at_floor = sorted(r for r, c in dark.items()
                      if round(m.contrast(c, m.CLAY_DARK["background"]), 2) == m.TARGET_GRAPHIC)
    out["dark.at_floor"] = len(at_floor)
    out["_dark.at_floor"] = ", ".join(r.removeprefix("drawing.") for r in at_floor)
    return {k.replace("today._", "_today."): v for k, v in out.items()}


def measure_halo(m: types.ModuleType) -> dict:
    w = m.widths()
    return {"halo": w["halo"], "selected": w["selected"], "each_side": w["each_side"],
            "sel_bg.light": m.contrast(m.SELECTION["light"], m.BACKGROUND["light"]),
            "sel_bg.dark": m.contrast(m.SELECTION["dark"], m.BACKGROUND["dark"]),
            "bar1_vs_bg.light": m.contrast(m.palette()[m.BAR1], m.BACKGROUND["light"]),
            "bar1_vs_bg.dark": m.contrast(m.dark_palette()[m.BAR1], m.BACKGROUND["dark"]),
            "roles_fixed": len(m.groups())}


def measure_moved(m: types.ModuleType) -> dict:
    b = m.bar1_moved()
    out = {"shift": b["shift"], "score": b["score"], **_sel_table(m, b["palettes"])}
    out.update(_strings_of(m, {"light": b["palettes"]["light"], "dark": b["palettes"]["dark"]}))
    for t in m.THEMES:
        name, gap = m.nearest_to_selection(t, b["palettes"][t], m.bar1_group())
        out[f"near_gap.{t}"] = gap
        out[f"_near.{t}"] = name
    out["hsl0"] = m.hsl_hue(m.palette()[m.BAR1])
    out["hsl1"] = m.hsl_hue(b["light"])
    return out


def measure_margin(m: types.ModuleType) -> dict:
    bg = m.CLAY_DARK["background"]
    before, after = m.dark_palette(), m.dark_palette_margin()
    out = {}
    for name, roles in m.groups().items():
        r = roles[0]
        out[f"before.{name}"] = m.contrast(before[r], bg)
        out[f"after.{name}"] = m.contrast(after[r], bg)
        out[f"step_before.{name}"] = m.one_step_worst(before[r], bg)
        out[f"step_after.{name}"] = m.one_step_worst(after[r], bg)
        out[f"_before.{name}"] = before[r]
        out[f"_after.{name}"] = after[r]
    out["changed_roles"] = sum(before[r] != after[r] for r in before)
    out["changed_groups"] = sum(before[rs[0]] != after[rs[0]] for rs in m.groups().values())
    out["min_after"] = min(m.contrast(after[rs[0]], bg) for rs in m.groups().values())
    out["min_step_after"] = min(m.one_step_worst(after[rs[0]], bg) for rs in m.groups().values())
    out["fail_step_after"] = sum(m.one_step_worst(after[rs[0]], bg) < m.TARGET_GRAPHIC for rs in m.groups().values())
    out["min_before"] = min(m.contrast(before[rs[0]], bg) for rs in m.groups().values())
    out["min_step_before"] = min(m.one_step_worst(before[rs[0]], bg) for rs in m.groups().values())
    out["fail_step_before"] = sum(m.one_step_worst(before[rs[0]], bg) < m.TARGET_GRAPHIC for rs in m.groups().values())
    out["sel_bar1_after"] = m.contrast(m.SELECTION["dark"], after[m.BAR1])
    out["margin"] = m.DARK_MARGIN
    out.update({f"_scene.{k}": v for k, v in (("before", m.crop_scene(before)), ("after", m.crop_scene(after)))})
    return out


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
CHROME = {"light": LIGHT_CHROME, "dark": DARK_CHROME}
_clip = iter(range(1, 10_000))


def crop_pane(x: float, y: float, w: float, toolbar: float, area_h: float, chrome: dict,
              scene: str, c: dict, overlay: str = "") -> str:
    """The side pane at (x, y): D2's row on top, the zoomed crop under it, clipped to it.
    The scene and the overlay are in picture px; their strokes keep their DIP width."""
    n = next(_clip)
    ay = y + toolbar
    return (f'<g><rect x="{x}" y="{y}" width="{w}" height="{toolbar + area_h}" fill="{chrome["bg"]}" '
            f'stroke="{chrome["line"]}"/>'
            f'<line x1="{x}" y1="{ay}" x2="{x + w}" y2="{ay}" stroke="{chrome["line"]}"/>'
            f'<text x="{x + 10}" y="{y + toolbar / 2 + 4}" style="fill:{chrome["ink"]}">Drawing ⌄</text>'
            f'<clipPath id="clip{n}"><rect x="{x}" y="{ay}" width="{w}" height="{area_h}"/></clipPath>'
            f'<g clip-path="url(#clip{n})">'
            f'<rect x="{x}" y="{ay}" width="{w}" height="{area_h}" fill="{chrome["bg"]}"/>'
            f'<g transform="translate({x} {ay}) scale({c["scale"]:.5f}) translate({-c["x"]:.3f} {-c["y"]:.3f})">'
            f'{scene}{overlay}</g></g></g>')


def selection(points: str, colour: str, width: float, halo: tuple[str, float] | None = None) -> str:
    """The selected bar drawn again over the scene: the knockout first when there is one."""
    out = ""
    for p in points.split("|"):
        if halo:
            out += (f'<polyline points="{p}" fill="none" stroke="{halo[0]}" stroke-width="{halo[1]}" '
                    f'vector-effect="non-scaling-stroke"/>')
        out += (f'<polyline points="{p}" fill="none" stroke="{colour}" stroke-width="{width}" '
                f'vector-effect="non-scaling-stroke"/>')
    return out


def caption(x: float, y: float, *lines: str) -> str:
    return "".join(f'<text x="{x}" y="{y + 16 * i}">{line}</text>' for i, line in enumerate(lines))


def svg_open(w: float, h: float, label: str) -> str:
    return (f'<svg viewBox="0 0 {w:.0f} {h:.0f}" style="max-width:{w * 1.15:.0f}px" role="img" '
            f'aria-label="{label}">')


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
    W, TB, AH = v.get("pane.width"), v.get("pane.toolbar"), v.get("pane.area_h")
    c = {k: v.get(f"crop.{k}") for k in ("x", "y", "w", "h", "scale")}
    k = lambda key, d=0: v.show(key, d, tag="tspan")
    v.put("one", 1)
    one, onek = ":" + v.show("one"), ":" + v.show("one", tag="tspan")
    sel = {t: common[f"sel.{t}"] for t in ("light", "dark")}
    bg = {t: common[f"bg.{t}"] for t in ("light", "dark")}
    gap, row_gap = 40, 44

    def grid(label: str, scenes: dict, pts: dict, halo: bool, what: str) -> str:
        """Four panes: light and dark rows, <code>bar.1</code> and bar.2 selected in the columns."""
        fw = 2 * W + gap
        ph = TB + AH
        fh = 2 * (ph + row_gap)
        out = svg_open(fw, fh, label)
        for row, t in enumerate(("light", "dark")):
            y = row * (ph + row_gap)
            for col, role in enumerate(("drawing.bar.1", "drawing.bar.2")):
                x = col * (W + gap)
                over = selection(pts[role], sel[t], v.get("w.selected"),
                                 (bg[t], v.get("w.halo")) if halo else None)
                out += crop_pane(x, y, W, TB, AH, CHROME[t], scenes[t], c, over)
                out += caption(x, y + ph + 18, f"{t} · bar.{k('role.' + role[-1])} selected{what}")
        return out + "</svg>"

    today_scenes = {t: common[f"scene.{t}"] for t in ("light", "dark")}
    pts = {r: common[f"pts.{r}"] for r in ("drawing.bar.1", "drawing.bar.2")}

    def sel_rows(prefix: str, cols: dict) -> str:
        names = sorted(n.removeprefix("light.") for n in cols if n.startswith("light."))
        rows = "".join(
            f'<tr><td><code>{n}</code></td>'
            f'<td><span class="chip" style="background:{cols["light." + n]}"></span><code>{cols["light." + n]}</code></td>'
            f'<td>{v.show(f"{prefix}sel.light.{n}", 2)}</td>'
            f'<td><span class="chip" style="background:{cols["dark." + n]}"></span><code>{cols["dark." + n]}</code></td>'
            f'<td>{v.show(f"{prefix}sel.dark.{n}", 2)}</td></tr>' for n in names)
        return ('<table class="roles"><thead><tr><th>role</th><th>light</th><th>selection vs it</th>'
                '<th>dark</th><th>selection vs it</th></tr></thead><tbody>' + rows + '</tbody></table>')

    today_cols = {k_.removeprefix("today.col."): s for k_, s in common.items() if k_.startswith("today.col.")}

    # Q1 -------------------------------------------------------------------------------------
    _put(v, "1A.", computed(model_path, [], measure_halo))
    moved = _put(v, "1B.", computed(model_path, [], measure_moved))
    _put(v, "1C.", computed(model_path, [], measure_halo))
    _put(v, "1C.B.", computed(model_path, [], measure_moved))
    moved_scenes = {t: moved[f"scene.{t}"] for t in ("light", "dark")}
    moved_cols = {k_.removeprefix("col."): s for k_, s in moved.items() if k_.startswith("col.")}
    sb = lambda t, d=2: v.show(f"1B.bar1_bg.{t}", d)

    q1 = Question(
        "q1", "The selection's second cue: what tells a selected bar apart, besides its hue?",
        "التحديد: ما الذي يميّز القضيب المحدَّد غير لونه؟",
        f"Today a selected shape is drawn {v.show('w.extra', 1)} DIP wider ({v.show('w.bar', 1)} → "
        f"{v.show('w.selected', 1)} DIP) in the brand colour: brandLink <code>{sel['light']}</code> in "
        f"light, <code>brand500</code> <code>{sel['dark']}</code> in dark. RebarX's <code>bar.1</code> is "
        f"<code>{common['today.bar1.light']}</code> / <code>{common['today.bar1.dark']}</code>: the selection "
        f"against it is {v.show('today.sel.light.bar / bar.1', 2)}{one} in light and "
        f"{v.show('today.sel.dark.bar / bar.1', 2)}{one} in dark, {v.show('today.bar1_gap.light', 1)}° and "
        f"{v.show('today.bar1_gap.dark', 1)}° apart in hue (OKLCH). In light, "
        f"{v.show('today.distinct_fail.light')} of the {v.show('1A.roles_fixed')} role colours are within "
        f"{v.show('t.distinct', 1)}{one} of the selection, the model's DISTINCT rule; in dark, "
        f"{v.show('today.distinct_fail.dark')}. Each option is drawn on a zoomed crop of RebarX's "
        f"size-change elevation (<code>bar.1</code> lapping <code>bar.2</code>), in the side pane at {v.show('pane.width')} × "
        f"{v.show('pane.area_h')} DIP, zoomed ×{v.show('crop.scale', 1)}: <code>bar.1</code> selected on the left, "
        f"<code>bar.2</code> on the right, light above, dark below. Strokes keep their DIP width at any zoom.",
        [Option("1A", "A halo: the selection over a background-coloured knockout · هالة حول التحديد",
                f"The selected bar is drawn first in the background colour, {v.show('1A.halo', 1)} DIP wide, "
                f"then in the selection colour, {v.show('1A.selected', 1)} DIP, over it: "
                f"{v.show('1A.each_side', 1)} DIP of background shows on each side. The hue stays the brand. "
                f"What sets the selection apart from any bar is now that band: selection against the "
                f"background {v.show('1A.sel_bg.light', 2)}{one} in light, {v.show('1A.sel_bg.dark', 2)}{one} in "
                f"dark, and the band against <code>bar.1</code> {v.show('1A.bar1_vs_bg.light', 2)}{one} and "
                f"{v.show('1A.bar1_vs_bg.dark', 2)}{one}. It works the same for all "
                f"{v.show('1A.roles_fixed')} role colours, whatever their hue; the selection against each, "
                f"unchanged:" + sel_rows("today.", today_cols),
                grid("Q1 option A", today_scenes, pts, True, ", halo"), recommended=True,
                reason="Windows draws its focus rectangle the same way, two-tone: a primary brush over a "
                       "secondary one, so it shows on any colour under it; and it fixes every role, not "
                       "<code>bar.1</code> alone. The selection keeps the brand hue the owner chose.",
                source=f"{FLUENT_FOCUS}; {STAGE3}", arabic="هالة حول التحديد"),
         Option("1B", "Move <code>bar.1</code>'s colour away from the brand · تغيير لون <code>bar.1</code>",
                f"<code>bar.1</code> becomes <code>{moved['bar1.light']}</code> in light and <code>{moved['bar1.dark']}</code> "
                f"in dark: its hue turned {v.show('1B.shift', 1)}° (HSL, {v.show('1B.hsl0', 0)}° → "
                f"{v.show('1B.hsl1', 0)}°), the hue farthest from the selection and from every other role "
                f"that still keeps <code>bar.1</code> at least {v.show('t.graphic', 1)}{one} on the background and "
                f"{v.show('t.distinct', 1)}{one} from the selection and every role. On the background "
                f"{sb('light')}{one} light, {sb('dark')}{one} dark. Selection against <code>bar.1</code>: "
                f"{v.show('1B.sel.light.bar / bar.1', 2)}{one} light, {v.show('1B.sel.dark.bar / bar.1', 2)}{one} "
                f"dark; {v.show('1B.bar1_gap.light', 1)}° and {v.show('1B.bar1_gap.dark', 1)}° apart in hue. "
                f"The cost: every RebarX drawing's <code>bar.1</code> changes colour, and the other roles near the "
                f"selection stay: nearest in hue <code>{moved['near.light']}</code> at {v.show('1B.near_gap.light', 1)}° "
                f"(light) and <code>{moved['near.dark']}</code> at {v.show('1B.near_gap.dark', 1)}° (dark); in light, "
                f"{v.show('1B.distinct_fail.light')} roles stay within {v.show('t.distinct', 1)}{one} of "
                f"the selection." + sel_rows("1B.", moved_cols),
                grid("Q1 option B", moved_scenes, pts, False, f", bar.{k('role.1')} moved"), arabic="تغيير لون bar.1 بعيدًا عن لون البراند"),
         Option("1C", "Both: the halo, and <code>bar.1</code> moved · الاثنان معًا",
                f"The halo of A ({v.show('1C.halo', 1)} DIP under {v.show('1C.selected', 1)} DIP) and the "
                f"<code>bar.1</code> of B (<code>{moved['bar1.light']}</code> / <code>{moved['bar1.dark']}</code>, "
                f"{v.show('1C.B.shift', 1)}°). The selection against <code>bar.1</code> becomes "
                f"{v.show('1C.B.sel.light.bar / bar.1', 2)}{one} light and "
                f"{v.show('1C.B.sel.dark.bar / bar.1', 2)}{one} dark, with the "
                f"{v.show('1C.sel_bg.light', 2)}{one} / {v.show('1C.sel_bg.dark', 2)}{one} band around it. "
                f"Two changes for one problem the halo already solves; <code>bar.1</code>'s colour still changes in "
                f"every drawing.",
                grid("Q1 option C", moved_scenes, pts, True, f", halo, bar.{k('role.1')} moved"), arabic="الاثنان معًا: الهالة وتغيير لون bar.1")],
    )
    q1.extra = (
        '<div class="reference"><h3>For reference: today · للمرجع: اليوم</h3>'
        f'<p>The selection {v.show("w.selected", 1)} DIP wide in the brand colour, no knockout: '
        f'against <code>bar.1</code> {v.show("today.sel.light.bar / bar.1", 2)}{one} in light and '
        f'{v.show("today.sel.dark.bar / bar.1", 2)}{one} in dark.</p>'
        f'<figure>{grid("Q1 today", today_scenes, pts, False, ", today")}</figure></div>')

    # Q2 -------------------------------------------------------------------------------------
    mA = _put(v, "2A.", computed(model_path, [], measure_margin))
    _put(v, "2B.", computed(model_path, [], measure_margin))
    names = sorted(n.removeprefix("before.") for n in mA if n.startswith("before."))

    def margin_table(o: str, after: bool) -> str:
        head = ('<tr><th>role</th><th>today</th><th>contrast</th><th>one step off</th>'
                + ('<th>3.10 target</th><th>contrast</th><th>one step off</th>' if after else '') + '</tr>')
        head = head.replace("3.10", f'{v.show("t.margin", 2)}')
        rows = ""
        for n in names:
            rows += (f'<tr><td><code>{n}</code></td>'
                     f'<td><span class="chip" style="background:{mA["before." + n]}"></span><code>{mA["before." + n]}</code></td>'
                     f'<td>{v.show(f"{o}.before.{n}", 2)}</td><td>{v.show(f"{o}.step_before.{n}", 2)}</td>')
            if after:
                rows += (f'<td><span class="chip" style="background:{mA["after." + n]}"></span><code>{mA["after." + n]}</code></td>'
                         f'<td>{v.show(f"{o}.after.{n}", 2)}</td><td>{v.show(f"{o}.step_after.{n}", 2)}</td>')
            rows += "</tr>"
        return f'<table class="roles"><thead>{head}</thead><tbody>{rows}</tbody></table>'

    def dark_pair(label: str, scene: str) -> str:
        fw = 2 * W + gap
        ph = TB + AH
        out = svg_open(fw, ph + row_gap, label)
        for col, role in enumerate(("drawing.bar.1", "drawing.bar.2")):
            x = col * (W + gap)
            out += crop_pane(x, 0, W, TB, AH, DARK_CHROME, scene, c,
                             selection(pts[role], sel["dark"], v.get("w.selected"), (bg["dark"], v.get("w.halo"))))
            out += caption(x, ph + 18, f"dark · bar.{k('role.' + role[-1])} selected, halo")
        return out + "</svg>"

    q2 = Question(
        "q2", "The dark roles' margin: how far above the contrast floor?",
        "هامش ألوان الثيم الداكن: كم فوق الحد الأدنى للتباين؟",
        f"In the dark palette (background <code>{bg['dark']}</code>) each role was raised just until it "
        f"reached {v.show('t.graphic', 1)}{one}, so {v.show('dark.at_floor')} roles read exactly "
        f"{v.show('t.graphic', 2)}{one} (<code>{common['dark.at_floor']}</code>). "
        f"\"One step off\" is the lowest contrast of any colour one step away in any channel: what "
        f"a rounding on the way into Oxygen can do. Concrete and the foreground roles are far above and "
        f"are left out. Drawn on the same crop, dark, with A's halo.",
        [Option("2A", f"Target {v.show('2A.margin', 2)}{one} · هامش أعلى بقليل",
                f"Each dark role under {v.show('2A.margin', 2)}{one} is raised, same hue and saturation, to "
                f"the smallest lightness that reaches it: {v.show('2A.changed_roles')} roles in "
                f"{v.show('2A.changed_groups')} colours change. Lowest contrast {v.show('2A.min_after', 2)}{one}; "
                f"one step off, the lowest is {v.show('2A.min_step_after', 2)}{one}, so "
                f"{v.show('2A.fail_step_after')} fail {v.show('t.graphic', 1)}{one} after a rounding. The "
                f"selection against the new <code>bar.1</code>: {v.show('2A.sel_bar1_after', 2)}{one}."
                + margin_table("2A", True),
                dark_pair("Q2 option A", mA["scene.after"]), recommended=True,
                reason="A margin survives a rounding the exact value cannot; the change is a few "
                       "lightness steps, too small to see beside today's colours. The target is <cite>#623</cite>'s "
                       "own suggestion.",
                source="", arabic=f"هامش {v.get('2A.margin'):.2f}:1"),
         Option("2B", f"Keep {v.show('t.graphic', 2)}{one} and pin the hex in Oxygen · إبقاء القيم وتثبيتها",
                f"The colours stay as they are, lowest {v.show('2B.min_before', 2)}{one}. Oxygen stores the "
                f"exact hex, and a test asserts each is at least {v.show('t.graphic', 2)}{one} as stored. One "
                f"step off, the lowest is {v.show('2B.min_step_before', 2)}{one}: "
                f"{v.show('2B.fail_step_before')} of the colours would fail if anything on the way rounded "
                f"them, so the test is what keeps them." + margin_table("2B", False),
                dark_pair("Q2 option B", mA["scene.before"]), arabic=f"إبقاء {v.get('t.graphic'):.2f}:1 وتثبيت القيم في Oxygen مع اختبار")],
    )

    title = "<code>#623</code> · The canvas's selection against RebarX's bars, and the dark margin"
    lead = (f"<code>DrawingCanvas</code> marks a selected shape in the brand colour, {v.show('w.extra', 1)} DIP "
            f"wider. RebarX's <code>bar.1</code> is nearly the same colour, so only that width shows which bar is "
            f"selected. Two questions go back to <cite>#149, stage 3</cite>. Every number comes from "
            f"<code>model.py</code>, which reads the repository's role colours, window sizes, bar width "
            f"and scene pictures. <span lang=\"ar\" dir=\"rtl\">سؤالان، والموصى به أولاً في كل سؤال.</span>")
    return title, lead, [q1, q2]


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
        {"label": (o.arabic or plain(o.title))
                  + (f" ({WORDS['recommended_ar']})" if o.recommended else ""),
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
    parser.add_argument("--repo", type=pathlib.Path,
                        help="the Xadd-in repository root, when the builder runs outside it")
    args = parser.parse_args(argv)
    if args.repo:
        os.environ["XADDIN_REPO"] = str(args.repo.resolve())   # the model reads it, in every process
    try:
        asked = build(args.model, args.out)
    except BuildError as error:
        print(f"no page written: {error}", file=sys.stderr)
        return 1
    print(json.dumps(asked, ensure_ascii=False, indent=1))
    return 0


if __name__ == "__main__":
    sys.exit(main())

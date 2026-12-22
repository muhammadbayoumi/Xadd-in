"""#1429's page: RebarX's sheet at A3, a reduced copy of the A1 sheet or a layout of its own, drawn from main's code.

    python build.py --model model.py --work work --out index.html

The model is main's own C# code. harness/ runs it (RebarXSheet2.Of, SheetPdf.Write, SheetBlocks.Stack and the scenes)
and writes work/facts.json and the PDFs; model.py reads those and measures the PDFs with PyMuPDF. Build the harness and
run it first: see README.md.

Built on the mbi-ask skeleton (~/.claude/skills/mbi-ask/builder/build.py). Its machinery is kept, with
these changes: an element marked data-name holds a name (A3, ISO 3098, #1106, the "1:" of a scale) and is not read for
numbers; an option has a brief, its line for the question tool, shown on its card and checked like the rest; and the
template has a CONTEXT and an AFTER slot. Each option is measured in a Python process of its own, as the skeleton does.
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
        self.open: list[tuple[str, str | None, bool, bool]] = []
        self.found: list[tuple[str | None, str]] = []
        self.warnings: list[str] = []      # the text of each element marked data-warning

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        self.open.append((tag, attrs.get("data-key"), "data-warning" in attrs, "data-name" in attrs))
        if "data-warning" in attrs:
            self.warnings.append("")

    def handle_endtag(self, tag):
        for i in range(len(self.open) - 1, -1, -1):
            if self.open[i][0] == tag:
                del self.open[i:]
                return

    def handle_data(self, data):
        if any(warning for _, _, warning, _ in self.open):
            self.warnings[-1] += data          # the model's own words, checked as a whole
            return
        if any(tag in NOT_READ or name for tag, _, _, name in self.open):
            return
        key = next((key for _, key, _, _ in reversed(self.open) if key), None)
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
    brief: str = ""           # its line for the question tool, numbers through `show`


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
        for part in (o.title, o.outcome, o.drawing, o.reason, o.source, o.brief):
            for key in re.findall(r'data-key="([^"]*)"', part):
                owner = key.partition(".")[0]
                if owner in letters and owner != o.letter:
                    raise BuildError(f"option {o.letter} shows {key}, which is option {owner}'s")
        if f'data-key="{o.letter}.' not in o.outcome or f'data-key="{o.letter}.' not in o.brief:
            raise BuildError(f"option {o.letter} does not say with a number of its own, a key "
                             f"named {o.letter}.<name>, what the output becomes")


def card(o: Option) -> str:
    badge = f'<p class="badge">{WORDS["recommended"]}</p>' if o.recommended else ""
    why = ""
    if o.recommended:
        source = f"<cite>{o.source}</cite>" if o.source else WORDS["own"]
        why = f'<p class="why">{o.reason} {source}</p>'
    return (f'<article class="option{" recommended" if o.recommended else ""}" id="option-{o.letter}">'
            f'{badge}<h2>{o.letter} · {o.title}</h2><p class="brief">{o.brief}</p>{o.drawing}'
            f'<div class="outcome">{o.outcome}</div>{why}</article>')


def for_the_question(title: str, options: list[Option]) -> dict:
    def described(o: Option) -> str:
        """What the option gives, and for the recommended one, why and on what source."""
        why = f" {plain(o.reason)} {plain(o.source) or WORDS['own']}" if o.recommended else ""
        return f"{plain(o.brief)}{why} {WORDS['section'].format(letter=o.letter)}"

    return {"question": plain(title), "options": [
        {"label": f"{o.letter} · {plain(o.title)}"
                  + (f" ({WORDS['recommended']})" if o.recommended else ""),
         "description": described(o)}
        for o in options]}


# ---- QUESTION: #1429, the sheet at A3 ----------------------------------------------------------------------------
# The sample pile P1 through main's code: the A1 sheet (today), the A1 PDF put on A3 at one half (option A), and the
# same scenes at A3's scales on A3 sheets (option B's trial, placed by the harness). The page is in the owner's
# language; the drawings' own words (on the sheets, in the SVG labels) stay in English, as the sheets print them.

import base64
import collections

LANG, DIR = "ar", "rtl"
WORDS = {
    "recommended": "مُوصى به",
    "own": "توصية الجلسة: لا مصدر يحسمها.",
    "section": "القسم {letter} في الصفحة.",
}

FACTOR_A = 0.5          # option A's one input: A1 to A3 is two halvings of the area, each side x 0.5 (ISO 216)
ISO_TEXT_MIN = 1.8      # ISO 3098: the smallest nominal lettering height, mm (the √2 series 1.8 ... 20)
ISO_LINE_MIN = 0.13     # ISO 128-20: the narrowest line width, mm (the √2 series 0.13 ... 2)
MAIN = "8c1770f6"        # the commit of main the harness was built on (git rev-parse --short HEAD in the worktree)
FONT = pathlib.Path(os.environ.get("WINDIR", "C:/Windows")) / "Fonts" / "segoeui.ttf"   # the font SheetPdf embeds


def nm(text: str) -> str:
    """A name in running text (A3, ISO 3098, #1106): not a number the page shows."""
    return f'<span data-name="">{html.escape(text)}</span>'


def nm_svg(text: str) -> str:
    return f'<tspan data-name="">{html.escape(text)}</tspan>'


def L(text: str) -> str:
    """A left-to-right run (a name, a date, a path, quoted English) inside the Arabic text, kept in its own order. Its
    digits are read only where it is not inside <cite> or a name."""
    return f'<span class="ltr">{text}</span>'


def ratio(v: Values, key: str, svg: bool = False) -> str:
    """A scale, 1:n, its n from the model."""
    if svg:
        return nm_svg("1:") + v.show(key, tag="tspan")
    return '<span class="ltr">' + nm("1:") + v.show(key) + "</span>"


def _groups(viewports: list) -> dict:
    """A sheet's texts in the groups the page names, from the composer's own labels and their paper sizes."""
    by = {"bars": [], "elev": [], "details": [], "blocks": [], "grid": []}
    for vp in viewports:
        for t in vp["texts"]:
            layer, size = t["layer"], round(t["paper"], 3)
            if vp["id"] == "elevation":
                by["elev"].append(size)
            elif vp["id"].startswith("details-"):
                by["details"].append(size)
            elif vp["id"] == "main-bars":
                if layer == "main-bars.texts":
                    by["bars"].append(size)
            elif layer == "sheet.grid":
                by["grid"].append(size)
            elif layer.startswith("block.") or layer == "sheet.blocks":
                by["blocks"].append(size)
            else:
                raise BuildError(f"a text on {vp['id']}'s layer {layer} belongs to no group")
    return by


def _one(sizes: list, what: str) -> float:
    if len(set(sizes)) != 1:
        raise BuildError(f"{what} have {sorted(set(sizes))}, not one size")
    return sizes[0]


def measure(m: types.ModuleType, option: str, work: str) -> dict:
    """What the page shows of one option, read from the harness's facts and measured in the PDFs. `computed` runs it
    in a process of its own."""
    work = pathlib.Path(work)
    f = m.facts(work)
    margin = f["frame.margin"]
    a1 = m.measured(work / "a1.pdf", margin)
    composed = collections.Counter(round(t["paper"], 2) for vp in f["a1.viewports"] for t in vp["texts"])
    if composed != collections.Counter(a1["sizes"]):
        raise BuildError(f"the A1 PDF prints the sizes {a1['sizes']}, and the composer gave {dict(composed)}")
    g = _groups(f["a1.viewports"])
    bar, bar_n = collections.Counter(g["bars"]).most_common(1)[0]     # the bar labels: the main bars' usual text
    elev = _one(g["elev"], "the elevation's labels")
    caps = m.cap_ratio(FONT)
    today_pitch = f["pile.pitch"] * f["rx.exaggeration"] / f["rx.elevation_ratio"]
    need = f["blocks.fixed"] + f["blocks.band"]
    if option == "today":
        return {"diameter": f["pile.diameter"], "cage": f["pile.cage"], "piles": f["pile.piles"], "cap": f["pile.cap"],
                "w": a1["w"], "h": a1["h"], "pages": a1["pages"],
                "thin": min(a1["strokes"]), "thick": max(a1["strokes"]),
                "bar": bar, "bar_n": bar_n, "elev": elev, "elev_n": len(g["elev"]),
                "blocks_lo": min(g["blocks"]), "blocks_hi": max(g["blocks"]), "blocks_n": len(g["blocks"]),
                "caps_today": bar * caps, "caps_after": bar, "caps": caps,
                "overlaps": len(a1["overlaps"]),
                "ratio_el": f["rx.elevation_ratio"], "ratio_sec": f["rx.section_ratio"], "pitch": today_pitch,
                "column_w": f["rx.column"], "column": f["blocks.a1_column"], "fixed": f["blocks.fixed"],
                "need": need, "keyplan": f["blocks.a1_keyplan"], "blocks": f["blocks.count"],
                "iso_text": ISO_TEXT_MIN, "iso_line": ISO_LINE_MIN}
    if option == "A":
        w, h = f["size.A3.w"], f["size.A3.h"]
        m.reduced_copy(work / "a1.pdf", work / "a3-copy.pdf", FACTOR_A, w, h)
        c = m.measured(work / "a3-copy.pdf", margin * FACTOR_A)
        theirs = sorted(s["size"] for s in a1["spans"])
        ours = sorted(s["size"] for s in c["spans"])
        if len(theirs) != len(ours) or any(abs(o - t * FACTOR_A) > 0.005 for o, t in zip(ours, theirs)):
            raise BuildError("the copy's texts are not the A1 sheet's at the copy's factor")
        a2 = min(f["size.A2.w"] / f["size.A1.w"], f["size.A2.h"] / f["size.A1.h"])
        return {"factor": FACTOR_A, "w": c["w"], "h": c["h"], "pages": c["pages"],
                "thin": min(c["strokes"]), "thick": max(c["strokes"]),
                "bar": bar * FACTOR_A, "elev": elev * FACTOR_A,
                "blocks_lo": min(g["blocks"]) * FACTOR_A, "blocks_hi": max(g["blocks"]) * FACTOR_A,
                "caps_today": bar * FACTOR_A * caps, "caps_after": bar * FACTOR_A,
                "overlaps": len(c["overlaps"]),
                "ratio_el": f["rx.elevation_ratio"] / FACTOR_A, "ratio_sec": f["rx.section_ratio"] / FACTOR_A,
                "pitch": today_pitch * FACTOR_A, "need": need * FACTOR_A,
                "a2_factor": a2, "a2_text": bar * a2}
    if option == "B":
        b1 = m.measured(work / "a3-b1.pdf", margin)
        b2 = m.measured(work / "a3-b2.pdf", margin)
        gb = _groups(f["b1.viewports"])
        bar_b = collections.Counter(gb["bars"]).most_common(1)[0][0]
        found = re.search(r"need ([\d.]+) mm and the column has ([\d.]+) mm", f["blocks.a3_answer"])
        if not found or float(found.group(1)) != need or float(found.group(2)) != f["blocks.a3_column"]:
            raise BuildError(f"SheetBlocks.Stack answered {f['blocks.a3_answer']!r} on A3")
        bars_box = f["trial.b1.bars_box"]
        in_bars = [o for o in b1["overlaps"]
                   if bars_box[0] <= o["box"][0] and o["box"][2] <= bars_box[2]]
        strokes = list(b1["strokes"]) + list(b2["strokes"])
        details = [f[k] for k in f if re.fullmatch(r"trial\.b2\.details\d+", k)]      # y up from the sheet's foot
        in_details = [o for o in b2["overlaps"] if any(
            d[0] <= o["box"][0] and o["box"][2] <= d[2] and b2["h"] - d[3] <= o["box"][1] and o["box"][3] <= b2["h"] - d[1]
            for d in details)]
        if len(in_bars) + len(in_details) != len(b1["overlaps"]) + len(b2["overlaps"]):
            raise BuildError("an overlap on the trial sheets is neither in the main bars nor in the details")
        return {"w": b1["w"], "h": b1["h"], "pages": b1["pages"] + b2["pages"],
                "thin": min(strokes), "thick": max(strokes),
                "bar": bar_b, "elev": _one(_groups(f["b1.viewports"])["elev"], "B1's elevation labels"),
                "blocks_lo": min(gb["blocks"]), "blocks_hi": max(gb["blocks"]),
                "caps_today": bar_b * caps, "caps_after": bar_b,
                "ratio_el": f["trial.ratio_elevation"], "ratio_sec": f["trial.ratio_section"],
                "ex": f["trial.exaggeration"], "cage": f["trial.cage_mm"],
                "section": f["pile.diameter"] / f["trial.ratio_section"],
                "pitch": f["pile.pitch"] * f["trial.exaggeration"] / f["trial.ratio_elevation"],
                "overlaps": len(b1["overlaps"]) + len(b2["overlaps"]), "overlaps_bars": len(in_bars),
                "overlaps_details": len(in_details),
                "need": need, "column": f["blocks.a3_column"], "over": need - f["blocks.a3_column"]}
    raise BuildError(f"no option {option!r}")


# ---- the pictures: drawn from the same PDFs, in the main process ----------------------------------------------------

def _png(path: pathlib.Path) -> str:
    return "data:image/png;base64," + base64.b64encode(path.read_bytes()).decode("ascii")


def _around(spans: list, marks: tuple, pad: float, w: float, h: float) -> tuple:
    """The box around the bar marks named and their labels (each label starts with its mark), `pad` mm out."""
    boxes = [s["box"] for s in spans if s["text"] in marks or any(s["text"].startswith(k + " ") for k in marks)]
    if len(boxes) != 2 * len(marks):
        raise BuildError(f"the marks {marks} and their labels are not where the page looks for them")
    return (max(0, min(b[0] for b in boxes) - pad), max(0, min(b[1] for b in boxes) - pad),
            min(w, max(b[2] for b in boxes) + pad), min(h, max(b[3] for b in boxes) + pad))


def pictures(model_path: pathlib.Path, work: pathlib.Path) -> dict:
    """The sheets and the true-size crops as PNGs, and where each crop was cut (mm from the page's top left)."""
    m = load(model_path)
    f = m.facts(work)
    img = work / "img"
    img.mkdir(exist_ok=True)
    margin = f["frame.margin"]
    a1w, a1h, a3w, a3h = f["size.A1.w"], f["size.A1.h"], f["size.A3.w"], f["size.A3.h"]
    got = {}
    for name in ("a1", "a3-copy", "a3-b1", "a3-b2"):
        m.picture(work / f"{name}.pdf", img / f"{name}.png", 50)
        got[name] = _png(img / f"{name}.png")
    a1 = m.measured(work / "a1.pdf", margin)
    b1 = m.measured(work / "a3-b1.pdf", margin)
    marks = ("01", "03")
    bars_a1 = _around(a1["spans"], marks, 6, a1w, a1h)
    bars_b1 = _around(b1["spans"], marks, 6, a3w, a3h)
    x0, y0 = m.copy_point(bars_a1[0], bars_a1[1], FACTOR_A, a1w, a1h, a3w, a3h)
    x1, y1 = m.copy_point(bars_a1[2], bars_a1[3], FACTOR_A, a1w, a1h, a3w, a3h)
    bars_copy = (x0, y0, x1, y1)
    t = f["blocks.a1.title"]                                  # the title block, its y up from the sheet's foot
    title_a1 = (t[0], a1h - t[3], t[2], a1h - t[1])
    x0, y0 = m.copy_point(title_a1[0], title_a1[1], FACTOR_A, a1w, a1h, a3w, a3h)
    x1, y1 = m.copy_point(title_a1[2], title_a1[3], FACTOR_A, a1w, a1h, a3w, a3h)
    title_copy = (x0, y0, x1, y1)
    for name, pdf, clip in (("bars-a1", "a1", bars_a1), ("bars-copy", "a3-copy", bars_copy),
                            ("bars-b1", "a3-b1", bars_b1), ("title-a1", "a1", title_a1),
                            ("title-copy", "a3-copy", title_copy)):
        m.picture(work / f"{pdf}.pdf", img / f"{name}.png", 300, clip)
        got[name] = (_png(img / f"{name}.png"), clip)
    x0, y0, x1, y1 = bars_b1
    got["b1-overlaps"] = [o["box"] for o in b1["overlaps"]
                          if x0 <= o["box"][0] and o["box"][2] <= x1 and y0 <= o["box"][1] and o["box"][3] <= y1]
    stack = []
    for block_id in f["blocks.order"].split(","):
        box = f[f"blocks.a1.{block_id}"]
        stack.append((block_id, box[3] - box[1]))
    got["stack"] = stack
    got["gap"], got["band"] = f["blocks.gap"], f["blocks.band"]
    return got


def _crop(src_clip, width_mm: float, alt: str) -> str:
    src, clip = src_clip
    return (f'<img src="{src}" alt="{html.escape(alt)}" '
            f'style="width:{width_mm:.2f}mm;max-width:100%">')


# ---- the drawings ---------------------------------------------------------------------------------------------------

def sheet_today(v: Values, p: dict) -> str:
    w, h = v.get("today.w"), v.get("today.h")
    return (f'<svg class="sheets" viewBox="0 0 {w:.0f} {h + 48:.0f}" role="img" aria-label="today: the A1 sheet">'
            f'<image href="{p["a1"]}" x="0" y="0" width="{w:.0f}" height="{h:.0f}"/>'
            f'<rect class="outline" x="0" y="0" width="{w:.0f}" height="{h:.0f}"/>'
            f'<text x="4" y="{h + 34:.0f}">{nm_svg("A1")} · {v.show("today.w", tag="tspan")} × '
            f'{v.show("today.h", tag="tspan")} mm · {ratio(v, "today.ratio_el", True)}, '
            f'{ratio(v, "today.ratio_sec", True)}</text></svg>')


def drawing_a(v: Values, p: dict) -> str:
    W, H = v.get("today.w"), v.get("today.h")
    w, h = v.get("A.w"), v.get("A.h")
    return ('<figure>'
            f'<svg class="sheets" viewBox="0 0 {W:.0f} {H + 48:.0f}" role="img" aria-label="A: the A3 copy on the A1 sheet\'s outline">'
            f'<rect class="outline dashed" x="1" y="1" width="{W - 2:.0f}" height="{H - 2:.0f}"/>'
            f'<image href="{p["a3-copy"]}" x="0" y="0" width="{w:.0f}" height="{h:.0f}"/>'
            f'<rect class="outline" x="0" y="0" width="{w:.0f}" height="{h:.0f}"/>'
            f'<text x="{w + 20:.0f}" y="40">{nm_svg("A3")} · {v.show("A.w", tag="tspan")} × {v.show("A.h", tag="tspan")} mm'
            f' · × {v.show("A.factor", 1, "tspan")}</text>'
            f'<text x="{w + 20:.0f}" y="76">{ratio(v, "A.ratio_el", True)}, {ratio(v, "A.ratio_sec", True)} ON PAPER</text>'
            f'<text x="4" y="{H + 34:.0f}">{nm_svg("A1")} · {v.show("today.w", tag="tspan")} × '
            f'{v.show("today.h", tag="tspan")} mm (OUTLINE)</text></svg>'
            f'<figcaption>نسخة {nm("A3")} داخل حدود لوحة {nm("A1")}، بمقياس واحد: الصورة نفسها مضروبة في '
            f'{v.show("A.factor", 1)}.</figcaption></figure>')


def drawing_b(v: Values, p: dict) -> str:
    w, h = v.get("B.w"), v.get("B.h")
    gap = 21
    sheets = (f'<figure><svg class="sheets" viewBox="0 0 {2 * w + gap:.0f} {h + 84:.0f}" role="img" '
              f'aria-label="B: the two A3 trial sheets">'
              f'<image href="{p["a3-b1"]}" x="0" y="0" width="{w:.0f}" height="{h:.0f}"/>'
              f'<rect class="outline" x="0" y="0" width="{w:.0f}" height="{h:.0f}"/>'
              f'<image href="{p["a3-b2"]}" x="{w + gap:.0f}" y="0" width="{w:.0f}" height="{h:.0f}"/>'
              f'<rect class="outline" x="{w + gap:.0f}" y="0" width="{w:.0f}" height="{h:.0f}"/>'
              f'<text x="4" y="{h + 32:.0f}">{nm_svg("A3")} · {ratio(v, "B.ratio_el", True)} · MAIN BARS, ELEVATION</text>'
              f'<text x="{w + gap + 4:.0f}" y="{h + 32:.0f}">{nm_svg("A3")} · {ratio(v, "B.ratio_sec", True)} · SECTIONS, DETAILS</text>'
              f'<text x="4" y="{h + 68:.0f}" class="measure">{v.show("B.overlaps_bars", tag="tspan")} OVERLAPS</text>'
              f'<text x="{w + gap + 4:.0f}" y="{h + 68:.0f}" class="measure">{v.show("B.overlaps_details", tag="tspan")} OVERLAPS</text>'
              f'</svg><figcaption>تجربة الخيار B: نفس رسومات main بمقياسي {nm("A3")}، وكل لوحة فيها خانة العنوان '
              f'وحدها. الخانات الأخرى بلا تصميم لـ {nm("A3")} بعد.</figcaption></figure>')
    return sheets + column(v, p)


def column(v: Values, p: dict) -> str:
    """The blocks column to scale, 1 unit a millimetre: A1's as main stacks it, and the same blocks against A3's."""
    cw = v.get("today.column_w")
    a1c, a3c, need = v.get("today.column"), v.get("B.column"), v.get("B.need")
    top, x1, x3 = 28.0, 30.0, 300.0
    foot = top + a1c                                  # both columns stand on one line
    parts = [f'<rect class="outline" x="{x1:.0f}" y="{top:.1f}" width="{cw:.0f}" height="{a1c:.1f}"/>']
    y = foot
    for block_id, height in p["stack"]:
        parts.append(f'<rect class="block" x="{x1:.0f}" y="{y - height:.2f}" width="{cw:.0f}" height="{height:.2f}"/>')
        y -= height + p["gap"]
    parts.append(f'<rect class="outline" x="{x3:.0f}" y="{foot - a3c:.1f}" width="{cw:.0f}" height="{a3c:.1f}"/>')
    y = foot
    for block_id, height in p["stack"]:
        height = p["band"] if block_id == "keyplan" else height
        parts.append(f'<rect class="block" x="{x3:.0f}" y="{y - height:.2f}" width="{cw:.0f}" height="{height:.2f}"/>')
        y -= height + p["gap"]
    parts.append(f'<rect class="over" x="{x3:.0f}" y="{foot - need:.2f}" width="{cw:.0f}" height="{need - a3c:.2f}"/>')
    parts.append(f'<text x="{x3:.0f}" y="{foot - need - 10:.1f}" class="measure">NEED {v.show("B.need", 1, "tspan")} mm</text>')
    parts.append(f'<text x="{x1:.0f}" y="{foot + 24:.0f}">{nm_svg("A1")} · {v.show("today.column", tag="tspan")} mm</text>')
    parts.append(f'<text x="{x3:.0f}" y="{foot + 24:.0f}">{nm_svg("A3")} · {v.show("B.column", tag="tspan")} mm</text>')
    return (f'<figure><svg class="column" viewBox="0 0 {x3 + cw + 30:.0f} {foot + 36:.0f}" role="img" '
            f'aria-label="B: the blocks column on A1 and on A3">{"".join(parts)}</svg>'
            f'<figcaption>عمود الخانات بعرض {v.show("today.column_w")} مم، بالمقياس نفسه. في {nm("A1")} طوله '
            f'{v.show("today.column")} مم: الخانات الثابتة {v.show("today.fixed", 1)} مم ومخطط المفتاح يأخذ الباقي '
            f'({v.show("today.keyplan", 1)} مم). في {nm("A3")} طوله {v.show("B.column")} مم، والخانات تحتاج '
            f'{v.show("B.need", 1)} مم وفيها شريط مخطط المفتاح وحده، فتزيد {v.show("B.over", 1)} مم (بالأحمر).'
            f'</figcaption></figure>')


def table(v: Values) -> str:
    def row(label, today, a, b, bad_a=False, bad_b=False):
        cls = lambda bad: ' class="bad"' if bad else ""
        return f"<tr><th>{label}</th><td>{today}</td><td{cls(bad_a)}>{a}</td><td{cls(bad_b)}>{b}</td></tr>"

    def size(o):
        return f'{v.show(o + ".w")} × {v.show(o + ".h")}'

    def pair(o, a, b, d1, d2):
        return f'{v.show(o + "." + a, d1)} و{v.show(o + "." + b, d2)}'

    def scales(o):
        return f'{ratio(v, o + ".ratio_el")} و{ratio(v, o + ".ratio_sec")}'

    def caps(o, d, e):
        return f'{v.show(o + ".caps_today", d)} اليوم، {v.show(o + ".caps_after", e)} بعد {nm("#1261")}'

    rows = [
        row(f"مقاس الورقة (مم)", size("today"), size("A"), size("B")),
        row("تسميات الأسياخ (em، مم)",
            v.show("today.bar", 1), v.show("A.bar", 2), v.show("B.bar", 1), bad_a=True),
        row("الحرف الكبير في تلك التسميات (مم)", caps("today", 2, 1), caps("A", 2, 2), caps("B", 2, 1), bad_a=True),
        row("تسميات المسقط (em، مم)", v.show("today.elev", 2), v.show("A.elev", 2), v.show("B.elev", 2), bad_a=True),
        row("نصوص الخانات (em، مم)", f'{v.show("today.blocks_lo", 1)}–{v.show("today.blocks_hi", 1)}',
            f'{v.show("A.blocks_lo", 2)}–{v.show("A.blocks_hi", 1)}',
            f'{v.show("B.blocks_lo", 1)}–{v.show("B.blocks_hi", 1)} في خانة العنوان؛ الباقي بلا تصميم', bad_a=True),
        row("الخطوط، الرفيع والسميك (مم)", pair("today", "thin", "thick", 2, 1), pair("A", "thin", "thick", 3, 2),
            pair("B", "thin", "thick", 2, 1), bad_a=True),
        row("المقياس على الورق: المسقط والأسياخ، والقطاعات", scales("today"), scales("A"), scales("B")),
        row("بُعد خطوط الحلزون بعضها عن بعض على الورق (مم)", v.show("today.pitch", 2), v.show("A.pitch", 2),
            v.show("B.pitch", 2)),
        row("نصوص متداخلة", v.show("today.overlaps"), v.show("A.overlaps"), v.show("B.overlaps"), bad_b=True),
        row("صفحات اللوحة الثانية لكل نوع خازوق", v.show("today.pages"), v.show("A.pages"), v.show("B.pages")),
        row(f"الخانات في عمود {v.show('today.column_w')} مم",
            f'تدخل: تحتاج {v.show("today.need", 1)} والعمود {v.show("today.column")}',
            f'تدخل، كما في {nm("A1")}',
            f'لا تدخل: تحتاج {v.show("B.need", 1)} والعمود {v.show("B.column")}', bad_b=True),
    ]
    return ('<table><thead><tr><th></th><th>' + nm("A1") + ' اليوم</th><th>A · نسخة ' + nm("A3") + ' مصغّرة</th>'
            '<th>B · لوحة ' + nm("A3") + ' بترتيبها</th></tr></thead><tbody>' + "".join(rows) + "</tbody></table>")


def after(v: Values, p: dict) -> str:
    """The true-size crops, the files to print, and the sources."""
    def width(clip):
        return clip[2] - clip[0]

    b1_src, b1_clip = p["bars-b1"]
    bx0, by0, bx1, by1 = b1_clip
    hits = "".join(f'<rect class="over" x="{b[0]:.2f}" y="{b[1]:.2f}" width="{b[2] - b[0]:.2f}" height="{b[3] - b[1]:.2f}"/>'
                   for b in p["b1-overlaps"])
    b1_svg = (f'<svg viewBox="{bx0:.2f} {by0:.2f} {bx1 - bx0:.2f} {by1 - by0:.2f}" style="width:{bx1 - bx0:.2f}mm" '
              f'role="img" aria-label="B: main bars at 1:40, overlaps marked">'
              f'<image href="{b1_src}" x="{bx0:.2f}" y="{by0:.2f}" width="{bx1 - bx0:.2f}" height="{by1 - by0:.2f}"/>'
              f'{hits}</svg>')
    crops = (
        '<h2>بالمقاس الحقيقي</h2>'
        f'<p>على شاشة بـ {nm("96 dpi")} وتكبير {nm("100%")}، كل مقطع هنا بمقاسه على الورق؛ وأدق من ذلك أن تُطبع '
        f'الملفات أدناه على {nm("A3")} بمقاس {nm("100%")}. المقطع الأول: علامتا السيخين وتسميتاهما في عمود الأسياخ '
        f'الرئيسية؛ الثاني: خانة العنوان.</p>'
        '<div class="crops">'
        f'<figure>{_crop(p["bars-a1"], width(p["bars-a1"][1]), "A1 today: main bars")}'
        f'<figcaption>{nm("A1")} اليوم: التسمية {v.show("today.bar", 1)} مم</figcaption></figure>'
        f'<figure>{_crop(p["bars-copy"], width(p["bars-copy"][1]), "A: the A3 copy")}'
        f'<figcaption>A: {v.show("A.bar", 2)} مم</figcaption></figure>'
        f'<figure>{b1_svg}<figcaption>B: {v.show("B.bar", 1)} مم؛ بالأحمر ما يتداخل في هذا المقطع، '
        f'{v.show("B.crop_overlaps")} من {v.show("B.overlaps")}</figcaption></figure>'
        '</div><div class="crops">'
        f'<figure>{_crop(p["title-a1"], width(p["title-a1"][1]), "A1 today: the title block")}'
        f'<figcaption>{nm("A1")} اليوم، وهي نفسها في B: نصوص {v.show("today.blocks_lo", 1)}–{v.show("today.blocks_hi", 1)} مم</figcaption></figure>'
        f'<figure>{_crop(p["title-copy"], width(p["title-copy"][1]), "A: the title block on the A3 copy")}'
        f'<figcaption>A: {v.show("A.blocks_lo", 2)}–{v.show("A.blocks_hi", 1)} مم</figcaption></figure>'
        '</div>')
    files = (
        '<h2>الملفات للطباعة</h2><ul class="files">'
        f'<li><a href="a1.pdf"><code>a1.pdf</code></a>: اللوحة الثانية كما يكتبها main اليوم.</li>'
        f'<li><a href="a3-copy.pdf"><code>a3-copy.pdf</code></a>: الخيار A، النسخة المصغّرة.</li>'
        f'<li><a href="a3-b1.pdf"><code>a3-b1.pdf</code></a> و<a href="a3-b2.pdf"><code>a3-b2.pdf</code></a>: '
        f'تجربة الخيار B، بلا تصميم للخانات.</li></ul>')
    sources = (
        '<h2>المصادر</h2><ol class="sources">'
        f'<li><cite>المالك، {L("#1106 Q1")} ({L("2026-12-20")}): اختار {L("A1")} للوحة («{L("A1 black (Recommended)")}»)، '
        f'وصفحة السؤال قالت إن {L("A3")} بنصف المقاس تكتب النص 1.75 مم والخط الرفيع 0.125 مم، وإن المراجع يستطيع أن '
        f'يطبع ملف {L("A1")} على {L("A3")} بنفسه.</cite></li>'
        f'<li><cite>المالك، {L("#1200")} ({L("2026-12-21")})، مسجّل في {L("#1261")} (مفتوح): 3.5 مم هو ارتفاع الحرف '
        f'الكبير، كما يعرّف {L("ISO 3098-1")} ارتفاع الكتابة. {L("SheetPdf")} يكتب الحجم اليوم كـ {L("em")}، فالحرف '
        f'الكبير {L("1434/2048")} منه ({L("sCapHeight")} في {L("Segoe UI")}، مقروء من ملف الخط).</cite></li>'
        f'<li><cite>المالك، {L("#1106 -7902054322")} ({L("2026-12-21")}): عمود الخانات رأسي 150 مم؛ والأفقي 180–200 مم '
        f'في الركن الأيمن السفلي يبقى خيارًا في {L("Settings")}.</cite></li>'
        f'<li><cite>{L("ISO 216")}: مقاسات {L("A")}، كل مقاس نصف الذي قبله في المساحة، فـ {L("A3")} هو {L("A1")} '
        f'مقسومًا مرتين، وكل ضلع × 0.5.</cite></li>'
        f'<li><cite>{L("ISO 128-20:1996")}، وحلّ محله {L("ISO 128-2:2020")}: عروض الخطوط 0.13 و0.18 و0.25 و0.35 و0.5 '
        f'و0.7 و1 و1.4 و2 مم، بنسبة {L("1:√2")} (<a href="https://cdn.standards.iteh.ai/samples/1408/'
        f'f62555427b87436eafe1e6abc5271860/ISO-128-20-1996.pdf">عيّنة المعيار</a>).</cite></li>'
        f'<li><cite>{L("ISO 3098")}: ارتفاعات الكتابة 1.8 و2.5 و3.5 و5 و7 و10 و14 و20 مم، بنسبة {L("1:√2")}، وهي نسبة '
        f'مقاسات الورق وعروض الخطوط (<a href="https://cadsetterout.com/drawing-standards/lettering-heights/">'
        f'{L("CAD Setter Out, Lettering heights")}</a>؛ مصدر ثانوي، لم أقرأ نص المعيار).</cite></li>'
        f'<li><cite><a href="https://www.designingbuildings.co.uk/wiki/Scale_drawing">{L("Designing Buildings Wiki, Scale drawing")}'
        f'</a>: يُكتب مقاس الورقة الذي رُسم عليه المقياس، لأن النسخ المصغّرة والمكبّرة شائعة.</cite></li>'
        f'<li><cite><a href="https://forums.autodesk.com/t5/autocad-forum/a1-amp-a3-scale-on-1-drawing/td-p/10581588">'
        f'{L("Autodesk Community, A1 &amp; A3 Scale on 1 drawing")}</a>: مكاتب تطبع لوحات {L("A1")} على {L("A3")}، '
        f'وتكتب «{L("Scale 1:100 when printed to A1")}».</cite></li>'
        f'<li><cite>القياس: {L("harness/Program.cs")} يشغّل {L("RebarXSheet2.Of")} و{L("SheetPdf.Write")} '
        f'و{L("SheetBlocks.Stack")} والمشاهد من {L("main " + MAIN)}؛ {L("model.py")} يقيس ملفات {L("PDF")} بـ '
        f'{L("PyMuPDF")}؛ {L("build.py")} يتحقق من كل رقم في الصفحة.</cite></li>'
        '</ol>'
        f'<p>مكان الاختيار في كل خيار توصية الجلسة: لا مصدر يحسمه.</p>')
    return crops + files + sources


def question(model_path: pathlib.Path, v: Values, work: pathlib.Path):
    """The question, the line under it, the context, the options (the recommended one first), and what follows."""
    for o in ("today", "A", "B"):
        for name, value in computed(model_path, [], measure, o, str(work)).items():
            v.put(f"{o}.{name}", value)
    p = pictures(model_path, work)
    v.put("B.crop_overlaps", len(p["b1-overlaps"]))

    title = (f'لوحة {nm("RebarX")} بمقاس {nm("A3")}: نسخة مصغّرة من لوحة {nm("A1")}، أم لوحة {nm("A3")} '
             f'بترتيب خاص بها؟')
    lead = (f'الخازوق {nm("P1")} من عيّنة الاختبارات (قطر {v.show("today.diameter")} مم، طول القفص {v.show("today.cage")} مم، '
            f'{v.show("today.piles")} خازوقًا، الهامة {nm("PC1")} بسمك {v.show("today.cap")} مم) يمر بكود {nm("main")} '
            f'نفسه: {nm("RebarXSheet2")} يركّب لوحته الثانية و{nm("SheetPdf")} يكتبها، ثم تُقاس ملفات {nm("PDF")}. '
            f'كل رقم في الصفحة يأتي من ذلك الكود أو من القياس، إلا قيم {nm("ISO")} ومعامل النسخة، وهي مذكورة '
            f'بمصادرها. طلبك: «الان اللوحة طالعة {nm("a1")} عاوز امكانية لاضافة فى الاداة بحيث اقدر اطلعها بمقايس '
            f'مختلفة والاولووية {nm("a3")}».')
    context = ('<h2>ما يخرج اليوم</h2>'
               f'<figure>{sheet_today(v, p)}<figcaption>اللوحة الثانية كما يكتبها {nm("main")} اليوم. نصوص الرسم '
               f'{v.show("today.bar", 1)} مم و{v.show("today.elev", 2)} مم، ونصوص الخانات '
               f'{v.show("today.blocks_lo", 1)}–{v.show("today.blocks_hi", 1)} مم ({v.show("today.blocks_n")} نصًا)، '
               f'والخطوط {v.show("today.thin", 2)} و{v.show("today.thick", 1)} مم.</figcaption></figure>'
               '<h2>الخياران بالأرقام</h2>' + table(v) +
               f'<p>بالأحمر: ما يجعله الخيار أصغر من أصغر قيم {nm("ISO")} ({v.show("today.iso_text", 1)} مم '
               f'للكتابة، {v.show("today.iso_line", 2)} مم للخط)، أو ما يحتاج عملًا قبل أن يُطبع.</p>')

    a_brief = (f'اللوحة نفسها × {v.show("A.factor", 1)} على صفحة {nm("A3")} ({v.show("A.w")} × {v.show("A.h")} مم): '
               f'نص {v.show("today.bar", 1)} مم يصير {v.show("A.bar", 2)} مم، ونصوص الخانات '
               f'{v.show("A.blocks_lo", 2)}–{v.show("A.blocks_hi", 1)} مم، والخطوط {v.show("A.thin", 3)} و'
               f'{v.show("A.thick", 2)} مم؛ بناء صغير، من قائمة {nm("Export")}، ويعطي {nm("A2")} أيضًا.')
    a_outcome = (
        f'<p>ملف {nm("PDF")} بمقاس {nm("A3")} فيه لوحة {nm("A1")} نفسها مضروبة في {v.show("A.factor", 1)}، ولا شيء '
        f'يُرتَّب من جديد، فلا تداخل ({v.show("A.overlaps")}). نص الرسم {v.show("A.bar", 2)} مم وتسميات المسقط '
        f'{v.show("A.elev", 2)} مم، وكلاهما أصغر من أصغر ارتفاع في {nm("ISO 3098")} '
        f'({v.show("today.iso_text", 1)} مم)، ونصوص الخانات {v.show("A.blocks_lo", 2)}–{v.show("A.blocks_hi", 1)} مم. '
        f'الحرف الكبير في نص الرسم {v.show("A.caps_today", 2)} مم اليوم، و{v.show("A.caps_after", 2)} '
        f'مم حين يُبنى {nm("#1261")}.</p>'
        f'<p>الرسم على الورق {ratio(v, "A.ratio_el")} و{ratio(v, "A.ratio_sec")}، فتكتب النسخة سطرًا بأن المقاييس '
        f'المذكورة في اللوحة تصح على {nm("A1")}، كما تفعل المكاتب مع نسخها المصغّرة.</p>'
        f'<p>البناء صغير، في ملفين: {nm("SheetPdf")} يكتب اللوحة بمعامل على صفحة أصغر، وقائمة {nm("Export PDF")} تأخذ '
        f'بند <code>Export PDF at A3 (half size)</code>، واسم الملف ينتهي بـ <code>-A3</code>. ملفات {nm("CAD")} '
        f'لا تتغير. و{nm("A2")} بالطريقة نفسها: × {v.show("A.a2_factor", 3)}، فالنص {v.show("A.a2_text", 2)} مم.</p>'
        f'<p>طباعة ملف {nm("A1")} الحالي على طابعة {nm("A3")} مع <code>Fit</code> تعطي الصورة نفسها اليوم بلا بناء؛ '
        f'الأداة تزيد ملفًا جاهزًا بمقاس {nm("A3")} يُرسل كما هو، وسطر المقاييس.</p>'
        f'<p>مكان الاختيار: قائمة {nm("Export")} في صفحة {nm("Drawing")}، بجانب {nm("Export PDF")}. المعاينة لا '
        f'تتغير، لأن اللوحة واحدة.</p>')
    a_reason = (
        f'طلبك اللوحة نفسها بمقاسات أخرى، ولوحة {nm("A1")} تبقى الأصل كما اخترتها في {nm("#1106")}. والنزول من '
        f'{nm("A1")} إلى {nm("A3")} خطوتان في سلسلة {nm("√2")} التي تبني عليها {nm("ISO")} مقاسات الورق وارتفاعات '
        f'الكتابة وعروض الخطوط: نص {v.show("today.bar", 1)} مم يصير {v.show("A.bar", 2)} مم، وهو أصغر ارتفاع في '
        f'{nm("ISO 3098")} ({v.show("today.iso_text", 1)} مم مقرّبًا)، والخط {v.show("today.thin", 2)} مم يصير '
        f'{v.show("A.thin", 3)} مم، أرفع خط في {nm("ISO 128")} ({v.show("today.iso_line", 2)} مم). وبناء صغير يعطي '
        f'{nm("A3")} و{nm("A2")} لكل لوحة، الآن وبعد اللوحتين الأولى والثالثة، بلا ترتيب ثانٍ يُحفظ مطابقًا للأول. '
        f'ثمنه نصوص الخانات الصغيرة.')
    a_source = (f'المالك {L("#1106 Q1")}؛ {L("ISO 216")}؛ {L("ISO 128-20")}؛ {L("ISO 3098")}؛ '
                f'{L("Designing Buildings Wiki")}؛ قياس هذه الصفحة.')

    b_brief = (f'لوحة {nm("A3")} بترتيبها: نص {v.show("B.bar", 1)} مم وخطوط {v.show("B.thin", 2)} و'
               f'{v.show("B.thick", 1)} مم كما في {nm("A1")}، ومقياسا {ratio(v, "B.ratio_el")} و'
               f'{ratio(v, "B.ratio_sec")}، وعدد صفحاتها {v.show("B.pages")} بمقاس {nm("A3")} بدل {v.show("today.pages")} بمقاس {nm("A1")}؛ الخانات تحتاج '
               f'{v.show("B.need", 1)} مم والعمود {v.show("B.column")} مم، فدراسة للخانات أولًا ثم بناء كبير؛ '
               f'من {nm("Settings")}.')
    b_outcome = (
        f'<p>لوحة {nm("A3")} ({v.show("B.w")} × {v.show("B.h")} مم) برسوماتها: نص الرسم {v.show("B.bar", 1)} مم '
        f'وتسميات المسقط {v.show("B.elev", 2)} مم كما في {nm("A1")}، والخطوط {v.show("B.thin", 2)} و'
        f'{v.show("B.thick", 1)} مم. المسقط والأسياخ الرئيسية {ratio(v, "B.ratio_el")} بتكبير رأسي '
        f'{v.show("B.ex", 3)} (القفص {v.show("B.cage", 2)} مم على الورق)، والقطاعات {ratio(v, "B.ratio_sec")} '
        f'(القطاع {v.show("B.section")} مم). وعدد صفحات اللوحة الثانية لكل نوع خازوق {v.show("B.pages")} بمقاس {nm("A3")}.</p>'
        f'<p>الخانات لا تدخل عمود {nm("A3")}: الكود نفسه ({nm("SheetBlocks.Stack")}) يرفضها:</p>'
        f'<p class="quote" dir="ltr">The blocks need {v.show("B.need", 1)} mm and the column has {v.show("B.column")} mm.</p>'
        f'<p>فتحتاج الخانات ترتيبًا جديدًا لـ {nm("A3")}، دراسةً بصفحاتها قبل البناء.</p>'
        f'<p>تتداخل {v.show("B.overlaps")} نصوص: {v.show("B.overlaps_bars")} في الأسياخ الرئيسية عند '
        f'{ratio(v, "B.ratio_el")} (رقم السيخ فوق تسميته، والعنوان فوق سطره الثاني)، و{v.show("B.overlaps_details")} '
        f'في تفاصيل الحلزون والحلقة عند {ratio(v, "B.ratio_sec")} (تسمية سيخ فوق تسمية آخر)؛ وفي {nm("A1")} '
        f'{v.show("today.overlaps")}. فتُرتَّب التسميات من جديد لمقاييس {nm("A3")}. وخطوط الحلزون '
        f'{v.show("B.pitch", 2)} مم بعضها عن بعض.</p>'
        f'<p>البناء كبير: دراسة لخانات {nm("A3")}، ثم {nm("RebarXSheet2")} يأخذ ترتيبًا لكل مقاس ويتغير عدد '
        f'الصفحات، ثم اللوحتان الأولى والثالثة بترتيبين أيضًا؛ وكل تغيير قادم في اللوحة الثانية '
        f'({nm("#1410")} و{nm("#1411")} و{nm("#1412")} و{nm("#1361")} و{nm("#1328")}) يُبنى مرتين.</p>'
        f'<p>مكان الاختيار: {nm("Settings")}، «Sheet size» ({nm("A1")} أو {nm("A3")})؛ المعاينة في النافذة تتبعه '
        f'والتصدير يتبعه، لأن الترتيب يتغير.</p>')

    options = [
        Option("A", f'نسخة مصغّرة: لوحة {nm("A1")} نفسها على صفحة {nm("A3")}', a_outcome, drawing_a(v, p),
               recommended=True, reason=a_reason, source=a_source, brief=a_brief),
        Option("B", f'لوحة {nm("A3")} بترتيبها: نص {v.show("B.bar", 1)} مم ومقياسا '
                    f'{ratio(v, "B.ratio_el")} و{ratio(v, "B.ratio_sec")}', b_outcome, drawing_b(v, p), brief=b_brief),
    ]
    return title, lead, context, options, after(v, p)


# ---- writing it ---------------------------------------------------------------------------------------------------

def build(model: pathlib.Path, out: pathlib.Path, work: pathlib.Path) -> dict:
    """Write the page, checked, and return the question that goes with it."""
    out = pathlib.Path(out)
    if out.suffix.lower() != ".html":
        raise BuildError(f"--out {out} is not an .html page")
    if out.exists() and any(pathlib.Path(p).exists() and os.path.samefile(out, p)
                            for p in (model, TEMPLATE, LAYOUT_CHECK, __file__)):
        raise BuildError(f"--out {out} is the model or one of the builder's own files")
    out.unlink(missing_ok=True)
    values = Values()
    with heard_from_the_model() as said:
        title, lead, context, options, tail = question(model, values, pathlib.Path(work))
    heard = list(dict.fromkeys(str(w.message).strip() for w in said))
    check_options(options)
    page = TEMPLATE.read_text(encoding="utf-8")
    for name, text in {
        "LANG": LANG, "DIR": DIR, "PAGE_TITLE": html.escape(plain(title)),
        "TITLE": title, "LEAD": lead, "CONTEXT": context, "OPTIONS": "".join(card(o) for o in options),
        "SOURCES": tail,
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
    count = check(page, values, heard)
    out.write_text(page, encoding="utf-8", newline="\n")
    print(f"{count} numbers checked", file=sys.stderr)
    return for_the_question(title, options)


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
    parser.add_argument("--model", type=pathlib.Path, required=True, help="model.py, beside this builder")
    parser.add_argument("--work", type=pathlib.Path, required=True, help="the harness's output folder")
    parser.add_argument("--out", type=pathlib.Path, required=True, help="the page to write")
    args = parser.parse_args(argv)
    try:
        asked = build(args.model, args.out, args.work)
    except BuildError as error:
        print(f"no page written: {error}", file=sys.stderr)
        return 1
    print(json.dumps(asked, ensure_ascii=False, indent=1))
    return 0


if __name__ == "__main__":
    sys.exit(main())

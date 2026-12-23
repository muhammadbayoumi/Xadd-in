"""#1560's question: sheet 2's legend of symbols and abbreviations, and the two things it writes two ways (the lap's
multiple of the bar size, and thousands).

    python -P build.py --model runs/out-y2020/facts.json --work runs --out index.html > question.json

The model is #1513's case harness, run on main 4f2c125b with BS 8666:2020 (patch2020.py, the owner's default on #1555).
runs/out-y2020/facts.json holds every case's inputs and the scene of each sheet 2, every text with its layer. The legend's
entries, the counts and the forms are made from CS-02's scene, each quoted text is checked against it, and the blocks'
heights are main's (SheetBlockContent, SheetBlocks). The machinery is #1557's page's
(docs/rebarx/pages/2026-12-23-title-block-1557/build.py), and every number shown is checked.
"""

from __future__ import annotations

import argparse
import base64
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


# ---- QUESTION: #1560, sheet 2's legend, and the two things it writes two ways -----------------------------------------

LANG, DIR = "ar", "rtl"
WORDS = {
    "recommended": "مُوصى به",
    "own": "توصية الجلسة: لا مصدر يحسمها.",
    "section": "القسم {letter} في الصفحة.",
}
MAIN = "4f2c125b"                       # main as the harness built on it
RUN = "y2020"                           # on BS 8666:2020, the owner's default (#1555), by patch2020.py
SHOW = "cs02"                           # the case drawn: CS-02's type P1
SMALL = "cs09"                          # the case with the smallest key plan of the run's sheets
W = 150.0                               # the blocks column, mm (#1106 -7902054322)
# The blocks column as main lays it out (main 4f2c125b): SheetBlocks.GapMm and LabelBandMm; the frame's inside, 594 mm
# less a 10 mm margin top and bottom (RebarXSheet2.cs:99); SheetBlockContent's heights (lines 60, 108, 127-131, 187-190,
# 217-220 and 287) and RebarXSheet2.RevisionRows (line 197). They give the key plans the run's PDFs measure: 216.3 mm on
# CS-02 and 163.5 mm on CS-09.
BAND, GAP, COLUMN = 4.0, 2.0, 594.0 - 2 * 10.0
PITCH, NOTE_MM, LABEL_MM = 4.4, 2.2, 1.7
PARTY = BAND + 10 + 3 * 3.6 + 1.5
PROJECT = BAND + 18
REV_ROW, REV_ROWS, REF_ROW = 6.0, 5, 5.5
TITLE_TODAY = 16.0 + 10 + 14
TITLE_1557 = 60.0                       # #1557's agreed block: a 10 mm row over the owner's four rows (#1557 -7971087046)
NOT_PARTIES = {"title", "project", "revisions", "references", "notes", "keyplan"}
STUB = 24.0                             # how much of the key plan each drawing shows, mm: the bottom of it
# Abbreviations the sheet may print, with what each stands for. NTS is on the IStructE manual's list of standard
# abbreviations (§3.4); the others are the sheet's own.
ABBREVIATIONS = [("NTS", r"\bNTS\b", "NOT TO SCALE"), ("REV", r"^REV\.?$", "REVISION"),
                 ("CHK", r"^CHK$", "CHECKED"), ("APP", r"^APP$", "APPROVED"), ("NO.", r"\bNO\.", "NUMBER")]


def nm(text: str) -> str:
    """A name in running text (CS-02, ISO 7200:2004, 5.1.2), or the sheet's own words: not a number the page puts."""
    return f'<span data-name="">{html.escape(text)}</span>'


def nm_svg(text: str) -> str:
    return f'<tspan data-name="">{html.escape(text)}</tspan>'


def L(text: str) -> str:
    # One line, isolated: a short English run or a date inside the Arabic, kept whole and in its own order.
    return f'<span class="ltr" style="white-space:nowrap;unicode-bidi:isolate">{text}</span>'


def bare(v: Values, key: str, tag: str = "tspan") -> str:
    """A value with no thousands separator: what option F writes."""
    return f'<{tag} data-key="{key}">{v.get(key):.0f}</{tag}>'


def _t(x: float, y: float, body: str, size: float, anchor: str = "start", bold: bool = False, cls: str = "") -> str:
    # The size goes in a style, not an attribute: the page's stylesheet sizes svg text, and a style wins over it.
    weight = 700 if bold else 400
    attrs = f'x="{x:.2f}" y="{y:.2f}" style="font-size:{size:g}px;font-weight:{weight}" text-anchor="{anchor}"'
    if cls:
        attrs += f' class="{cls}"'
    return f"<text {attrs}>{body}</text>"


def svg(name: str, width: float, height: float, body: list) -> str:
    return (f'<svg class="tb" viewBox="-2 -2 {width + 4:g} {height + 4:g}" role="img" aria-label="{html.escape(name)}">'
            f'<rect class="paper" x="-2" y="-2" width="{width + 4:g}" height="{height + 4:g}"/>' + "".join(body) + "</svg>")


# ---- the model: the run's sheet, and the blocks column ------------------------------------------------------------

def case_of(cases, cid: str) -> dict:
    return next(c for c in (cases.values() if isinstance(cases, dict) else cases) if c["id"] == cid)


def texts_of(case: dict) -> list:
    """Every text sheet 2 prints for the case's first type: (viewport, layer, text), as the harness read the scene."""
    t = case["types"][0]
    return [(vp["id"], x["layer"], x["text"]) for vp in t["export"]["sheet"]["viewports"] for x in vp["texts"]]


def settled(case: dict, texts: list) -> list:
    """The texts once the settled builds are in: #1557's titles (A: the title names the element, DIAMETER in full, no
    CAGE, no bar schedule), and #1359's DETAIL: PILE HEAD in place of SEE DETAIL 1."""
    t = case["types"][0]
    title = f"PILE TYPE {t['mark']}: REINFORCEMENT DETAILS"
    sub = f" PILES · DIA. {t['diameter']:,.0f} · CAGE {t['cage']:,.0f} · ELEVATION, SECTIONS AND BAR SCHEDULE"
    out = []
    for vp, layer, text in texts:
        if text == "SEE DETAIL 1":
            text = "DETAIL: PILE HEAD"
        elif layer == "block.title" and text == title:
            text = f"PILE TYPE {t['mark']}"
        elif layer == "block.title" and text.endswith(sub):
            text = text[: -len(sub)] + f" PILES · DIAMETER {t['diameter']:,.0f} · ELEVATION AND SECTIONS"
        out.append((vp, layer, text))
    if not any(x == "DETAIL: PILE HEAD" for _, _, x in out) or not any(x == f"PILE TYPE {t['mark']}" for _, _, x in out):
        raise BuildError(f"{case['id']}'s sheet no longer prints SEE DETAIL 1 or the title #1557 read")
    return out


def entry_ids(texts: list) -> list:
    """What the legend lists for a sheet: each symbol and abbreviation the sheet prints and does not define."""
    s = [x for _, _, x in texts]
    found = {
        "bars": any(re.search(r"(?<![\w.])\d+ [A-Z]\d+\b", x) for x in s),
        "spacing": any("@" in x for x in s),
        "multiple": any(re.search(r"\d+(?:d|Ø)\b", x) for x in s),
        "length": any(re.search(r"\bL = \d", x) for x in s),
        "shape": any(re.search(r"\b[A-E] = \d", x) for x in s),
        "mark": any(layer.endswith(".marks") for _, layer, _ in texts),
        "level": any(re.search(r"[−-]\d+\.\d{3}\b", x) for x in s),
    }
    ids = [k for k, here in found.items() if here]
    ids += [name for name, pattern, _ in ABBREVIATIONS if any(re.search(pattern, x) for x in s)]
    return ids


def notes_height(lines: int) -> float:
    return BAND + 3 + lines * PITCH


def key_plan(case: dict, title: float, legend: float = 0.0, more_notes: int = 0) -> float:
    """The key plan's height, mm: what the column leaves it (RebarXSheet2's blocks, each from SheetBlockContent)."""
    t, i = case["types"][0], case["inputs"]
    layers = [x["id"][len("block."):] for x in t["export"]["sheet"]["viewports"][0]["layers"] if x["id"].startswith("block.")]
    parties = [x for x in layers if x not in NOT_PARTIES]
    blocks = [title, PROJECT, BAND + (max(REV_ROWS, i["revisions"]) + 1) * REV_ROW, BAND + (i["references"] + 1) * REF_ROW,
              notes_height(len(t["export"]["notes"]) + more_notes)] + [PARTY] * len(parties)
    if legend:
        blocks.append(legend)
    return round(COLUMN - sum(blocks) - GAP * len(blocks), 6)       # one gap above each block, the key plan's included


def quantities(text: str) -> tuple:
    """The text's numbers of four digits or more that are lengths, spacings or counts: those written with a comma, and
    those written without one. A standard's number, a date and a level are not among them."""
    text = re.sub(r"\b(?:BS|ISO|EN|ACI)\s?[\d\-]+(?::\d{4})?", "", text)
    text = re.sub(r"\d{4}-\d{2}-\d{2}", "", text)
    commas = re.findall(r"(?<![\d.])\d{1,3}(?:,\d{3})+(?![\d.])", text)
    plain = re.findall(r"(?<![\w.,:#\-−])\d{4,}(?![\d.,:])", text)
    return commas, plain


# ---- the drawings ---------------------------------------------------------------------------------------------------

def notes_rows(lines: list, legend_first: list) -> list:
    """The notes block's rows as main numbers them: a line that starts with a space takes no number. The legend's
    lines (option B) go first, unnumbered."""
    rows, n = [], 0
    for svg_text in legend_first:
        rows.append(("", svg_text))
    for line in lines:
        if line.startswith(" "):
            rows.append(("", nm_svg(line.strip())))
        else:
            n += 1
            rows.append((nm_svg(f"{n}."), nm_svg(line)))
    return rows


def column(name: str, kp: str, blocks: list) -> str:
    """The top of the blocks column at 1:1: the bottom of the key plan, broken, with its height, then each block below
    it. A block is (label, height, rows), and a row is (its number, its text) or ("legend", left, right)."""
    height = STUB + sum(GAP + h for _, h, _ in blocks)
    body = [f'<path class="rule" d="M0 {STUB:g} V4 L{W * 0.47:g} 4 l2 -2.5 l2 5 l2 -2.5 L{W:g} 4 V{STUB:g} Z"/>',
            _t(W / 2, STUB / 2 + 2, f"KEY PLAN (NTS) · {kp} mm", 2.6, "middle", cls="mut")]
    y = STUB
    for label, h, rows in blocks:
        y += GAP
        body.append(f'<rect class="rule" x="0" y="{y:g}" width="{W:g}" height="{h:g}"/>')
        body.append(_t(1.5, y + 2.6, label, LABEL_MM, cls="mut"))
        for r, row in enumerate(rows):
            base = y + BAND + 3 + r * PITCH + NOTE_MM * 0.9
            if row[0] == "legend":
                for c, cell in enumerate(row[1:]):
                    if cell:
                        body.append(legend_cell(c * W / 2, base, *cell))
            else:
                number, text = row
                if number:
                    body.append(_t(3, base, number, NOTE_MM))
                body.append(_t(9, base, text, NOTE_MM))
        y += h
    return svg(name, W, height, body)


def legend_cell(x: float, base: float, kind: str, symbol: str, meaning: str) -> str:
    """One entry: the symbol as the sheet draws it, then what it stands for."""
    out = []
    if kind == "mark":
        out.append(f'<circle class="rule" cx="{x + 5:.2f}" cy="{base - 0.8:.2f}" r="2"/>')
        out.append(_t(x + 5, base - 0.15, symbol, 1.8, "middle"))
    elif kind == "level":
        out.append(f'<path style="fill:#16202a" d="M{x + 3:.2f} {base - 2.2:.2f} h3 l-1.5 2.2 z"/>')
        out.append(_t(x + 7, base, symbol, NOTE_MM))
    else:
        out.append(_t(x + 3, base, symbol, NOTE_MM, bold=True))
    out.append(_t(x + 19, base, meaning, NOTE_MM))
    return "".join(out)


def lines_svg(name: str, rows: list) -> str:
    """Sheet texts one under another at 1:1, each under its place's name: (place, text)."""
    width, pitch = 150.0, 9.0
    body = []
    for r, (place, text) in enumerate(rows):
        y = r * pitch
        body.append(_t(0, y + 2.6, place, LABEL_MM, cls="mut"))
        body.append(_t(0, y + 6.8, text, 3.0))
    return svg(name, width, pitch * len(rows), body)


# ---- the question ---------------------------------------------------------------------------------------------------

def question(model_path: pathlib.Path, v: Values, work: pathlib.Path):
    cases = json.loads(pathlib.Path(model_path).read_text(encoding="utf-8"))["cases"]
    case, small = case_of(cases, SHOW), case_of(cases, SMALL)
    t = case["types"][0]
    pref, bars = case["preferences"], {b["mark"]: b for b in t["bars"]}
    today = texts_of(case)
    sheet = settled(case, today)
    words = [x for _, _, x in sheet]
    notes = t["export"]["notes"]

    def on_sheet(text: str, svg: bool = True) -> str:
        """A text quoted as the sheet prints it today: the builder stops if the sheet does not print it."""
        if text not in [x for _, _, x in today]:
            raise BuildError(f"{SHOW}'s sheet does not print {text!r}")
        return nm_svg(text) if svg else nm(text)

    # ---- the numbers the forms are made of, each from the model, each checked against the sheet's words
    long_bar = bars[f"{t['mark']}-01"]
    spiral = next(b for b in t["bars"] if b["role"] == "Spiral")
    ring = next(b for b in t["bars"] if b["role"] == "Ring")
    mult = pref["lap_long"]
    if not (pref["lap_spiral"] == pref["lap_ring"] == mult):
        raise BuildError("the page writes one lap multiple, and the case's three differ")
    v.put("k.mult", mult)
    v.put("k.bar", long_bar["bar"])
    v.put("k.sp_bar", spiral["bar"])
    v.put("k.ring_bar", ring["bar"])
    v.put("k.lap_long", mult * long_bar["bar"])
    v.put("k.lap_spiral", mult * spiral["bar"])
    v.put("k.lap_ring", mult * ring["bar"])
    v.put("k.s_count", long_bar["per_pile"])
    v.put("k.ring_count", ring["per_pile"])
    v.put("k.ring_sp", t["ring_zones"][0]["spacing"])
    v.put("k.L01", long_bar["length"])
    v.put("k.A", spiral["a"])
    v.put("k.stock", pref["stock"])
    v.put("k.dia", t["diameter"])
    v.put("k.piles", t["piles"])
    cap = t["cap"]
    v.put("k.cap_top", round(cap["cut_off"] - cap["embedment"] / 1000 + cap["thickness"] / 1000, 3))
    letter = re.search(r"(?<![\w.])\d+ ([A-Z])\d+\b", " ".join(words)).group(1)
    def note_number(start: str) -> int:
        """The number main gives the note that starts so: a line that starts with a space takes none."""
        at = next(i for i, x in enumerate(notes) if x.startswith(start))
        return 1 + sum(1 for x in notes[:at] if not x.startswith(" "))
    h_note = note_number(letter + ":")
    v.put("k.note_h", h_note)
    v.put("k.note_laps", note_number("LAPS:"))
    v.put("k.note_stock", note_number("BARS ARE CUT FROM"))
    mark = long_bar["mark"].split("-")[-1]
    lap_long_today = f"LAP {mult * long_bar['bar']:.0f} mm ({mult}Ø)"
    lap_ring_today = f"LAP {mult * ring['bar']:.0f} mm ({mult}Ø)"
    note_laps = (f"LAPS: LONGITUDINAL {mult}d = {mult * long_bar['bar']:,.0f} mm ({letter}{long_bar['bar']}), "
                 f"SPIRAL {mult}d = {mult * spiral['bar']:,.0f} mm ({letter}{spiral['bar']}),")
    note_rings = f" RINGS {mult}d = {mult * ring['bar']:,.0f} mm ({letter}{ring['bar']})."
    callout_ring = f"{ring['mark'].split('-')[-1]} · {ring['per_pile']} {letter}{ring['bar']} @{t['ring_zones'][0]['spacing']:.0f}"
    label_L01 = f"{mark} · {long_bar['per_pile']} {letter}{long_bar['bar']} · L = {long_bar['length']:,.0f}"
    dim_A = f"A = {spiral['a']:,.0f}"
    note_stock = f"BARS ARE CUT FROM {pref['stock']:,.0f} mm STOCK LENGTHS; LONGER RUNS ARE LAPPED AS ABOVE."
    sub_1557 = f"{t['piles']} PILES · DIAMETER {t['diameter']:,.0f} · ELEVATION AND SECTIONS"
    for made in (lap_long_today, lap_ring_today, note_laps, note_rings.strip(), callout_ring, label_L01, dim_A, note_stock):
        on_sheet(made)
    if sub_1557 not in words:
        raise BuildError("#1557's subtitle is not made from the case")
    level_text = f"CAP TOP {v.get('k.cap_top'):.3f}".replace("-", "−")
    on_sheet(level_text)

    # ---- Q1: the legend
    ids = entry_ids(sheet)
    rows = math.ceil(len(ids) / 2)
    legend_h = notes_height(rows)
    v.put("k.entries", len(ids))
    v.put("A.entries", len(ids))
    v.put("A.rows", rows)
    v.put("A.height", legend_h)
    kp_today, kp_1557 = key_plan(case, TITLE_TODAY), key_plan(case, TITLE_1557)
    v.put("k.kp_today", kp_today)
    v.put("k.kp_1557", kp_1557)
    v.put("k.title_1557", TITLE_1557)
    v.put("A.kp", key_plan(case, TITLE_1557, legend=legend_h))
    small_ids = entry_ids(settled(small, texts_of(small)))
    small_h = notes_height(math.ceil(len(small_ids) / 2))
    v.put("k.kp_small", key_plan(small, TITLE_1557))
    v.put("A.kp_small", key_plan(small, TITLE_1557, legend=small_h))
    v.put("k.kp_small_today", key_plan(small, TITLE_TODAY))

    S = lambda key, d=0: v.show(key, d, tag="tspan")
    bs = nm_svg("BS 8666")
    entry = {
        "bars": ("text", f"{S('k.s_count')} {letter}{S('k.bar')}", f"BARS: NUMBER, STEEL (NOTE {S('k.note_h')}), SIZE mm",
                 f"{long_bar['per_pile']} {letter}{long_bar['bar']} BARS: NUMBER, STEEL (NOTE {h_note}), SIZE mm"),
        "spacing": ("text", "@", "SPACING OR PITCH, CENTRES, mm", "@ SPACING OR PITCH, CENTRES, mm"),
        "multiple": ("text", f"{S('k.mult')}d", f"{S('k.mult')} × NOMINAL BAR SIZE d ({bs})",
                     f"{mult}d {mult} × NOMINAL BAR SIZE d (BS 8666)"),
        "length": ("text", "L", "CUT LENGTH, mm", "L CUT LENGTH, mm"),
        "shape": ("text", "A, B", f"SHAPE DIMENSIONS ({bs}), mm", "A, B SHAPE DIMENSIONS (BS 8666), mm"),
        "mark": ("mark", nm_svg(mark), "BAR MARK", f"{mark} IN A CIRCLE: BAR MARK"),
        "level": ("level", S("k.cap_top", 3).replace(">-", ">−"), "LEVEL, m", f"▼ {level_text[8:]} LEVEL, m"),
    }
    for name, _, meaning in ABBREVIATIONS:
        entry[name] = ("text", nm_svg(name), meaning, f"{name} {meaning}")
    listed = [entry[i] for i in ids]
    left, right = listed[:rows], listed[rows:]
    legend_rows = [("legend", left[r][:3], right[r][:3] if r < len(right) else None) for r in range(rows)]

    # Option B: the same entries as text at the head of the notes, unnumbered, each line no longer than the sheet's
    # longest note, so the column's width holds it as it holds the notes.
    width = max(len(x.strip()) for x in notes)
    packed, line = [], []
    for e in listed:
        head = "LEGEND: " if not packed else ""
        if line and len(head + "; ".join(x[3] for x in line + [e]) + ";") > width:
            packed.append(line)
            line = [e]
        else:
            line.append(e)
    packed.append(line)
    b_lines, b_plain = [], []
    for n, group in enumerate(packed):
        head = "LEGEND: " if n == 0 else ""
        end = "." if n == len(packed) - 1 else ";"
        b_plain.append(head + "; ".join(e[3] for e in group) + end)
        b_lines.append(head + "; ".join(e_svg(e) for e in group) + end)
    if max(len(x) for x in b_plain) > width:
        raise BuildError(f"a legend line is longer than the sheet's longest note ({width} characters)")
    v.put("B.lines", len(packed))
    v.put("B.notes", notes_height(len(notes) + len(packed)))
    v.put("k.notes", notes_height(len(notes)))
    v.put("B.kp", key_plan(case, TITLE_1557, more_notes=len(packed)))
    v.put("C.kp", kp_1557)
    v.put("C.entries", len(ids))
    v.put("k.width", width)

    notes_today = notes_rows(notes, [])
    draw_a = column("A", S("A.kp", 1), [("LEGEND", legend_h, legend_rows), ("NOTES", notes_height(len(notes)), notes_today)])
    draw_b = column("B", S("B.kp", 1), [("NOTES", notes_height(len(notes) + len(packed)), notes_rows(notes, b_lines))])
    draw_c = column("C", S("C.kp", 1), [("NOTES", notes_height(len(notes)), notes_today)])

    # ---- Q2: the lap's multiple
    in_o = [x for x in words if re.search(r"\(\d+Ø\)", x)]
    in_d = [x for x in notes if re.search(r"\d+d\b", x)]
    v.put("D.changed", len(in_o))
    v.put("E.changed", len(in_d))
    v.put("k.in_o", len(in_o))
    v.put("k.in_d", len(in_d))
    lap_d = f"LAP {bare(v, 'k.lap_long')} mm ({S('k.mult')}d)"
    lap_o = f"LAP {bare(v, 'k.lap_long')} mm ({S('k.mult')}Ø)"
    note_d = (f"LAPS: LONGITUDINAL {S('k.mult')}d = {S('k.lap_long')} mm ({letter}{S('k.bar')}), "
              f"SPIRAL {S('k.mult')}d = {S('k.lap_spiral')} mm ({letter}{S('k.sp_bar')}),")
    note_o = note_d.replace(")d = ", ")Ø = ").replace("</tspan>d = ", "</tspan>Ø = ")
    if note_o == note_d:
        raise BuildError("the Ø form of the note was not made")
    draw_d = lines_svg("D", [("ELEVATION AND MAIN BARS", lap_d), (f"NOTE {S('k.note_laps')}", note_d)])
    draw_e = lines_svg("E", [("ELEVATION AND MAIN BARS", lap_o), (f"NOTE {S('k.note_laps')}", note_o)])

    # ---- Q3: thousands
    with_comma = [x for x in words if quantities(x)[0]]
    without = [x for x in words if quantities(x)[1]]
    v.put("F.changed", len(with_comma))
    v.put("G.changed", len(without))
    v.put("H.two", sum(1 for x in words if quantities(x)[0] or quantities(x)[1]))
    v.put("k.with_comma", len(with_comma))
    v.put("k.without", len(without))

    def forms(write) -> list:
        ring_mark = ring["mark"].split("-")[-1]
        return [("ELEVATION", f"{nm_svg(ring_mark)} · {S('k.ring_count')} {letter}{S('k.ring_bar')} @{write('k.ring_sp')}"),
                ("MAIN BARS", f"{nm_svg(mark)} · {S('k.s_count')} {letter}{S('k.bar')} · L = {write('k.L01')}"),
                ("SPIRAL DETAIL", f"A = {write('k.A')}"),
                (f"NOTE {S('k.note_stock')}", f"BARS ARE CUT FROM {write('k.stock')} mm STOCK LENGTHS"),
                (f"TITLE BLOCK ({nm_svg('#1557')})", f"{S('k.piles')} PILES · DIAMETER {write('k.dia')} · ELEVATION AND SECTIONS")]
    draw_f = lines_svg("F", forms(lambda key: bare(v, key)))
    draw_g = lines_svg("G", forms(lambda key: S(key)))
    draw_h = lines_svg("H", [("ELEVATION", on_sheet(callout_ring)), ("MAIN BARS", on_sheet(label_L01)),
                             ("SPIRAL DETAIL", on_sheet(dim_A)), (f"NOTE {S('k.note_stock')}", on_sheet(note_stock)),
                             (f"TITLE BLOCK ({nm_svg('#1557')})", f"{S('k.piles')} PILES · DIAMETER {S('k.dia')} · ELEVATION AND SECTIONS")])

    # ---- the words
    aci, smd = nm("ACI 315R-18"), "دليل IStructE للتفصيل"
    title = f"المشكلة {nm('6')} · {nm('#1560')}: مفتاح الرموز، وما تكتبه اللوحة بطريقتين"
    lead = (f'<p>{nm("«مشكلة واحدة فى المرة»")}: هذه {nm("#1560")}. لوحة {nm("2")} تطبع رموزًا واختصارات لا تعرّفها، '
            f'وتكتب شيئين بطريقتين: مضاعف قطر السيخ في الوصلة، والأرقام من أربعة أرقام فأكثر. الصفحة مبنية من الحالة '
            f'{nm("CS-02")} (الخازوق {nm(t["mark"])}) كما يرسمها {L("main " + nm(MAIN))} على {nm("BS 8666:2020")}.</p>'
            f'<p>ثلاثة أسئلة: أين يكون مفتاح الرموز (A وB وC)، وأي رمز لمضاعف القطر (D وE)، وهل يُفصل الألف بفاصلة (F وG وH).</p>')
    context = (
        "<h2>ما حسمته من قبل، فلا أسألك عنه</h2><ol>"
        f"<li><b>عدد الأسياخ والتباعد:</b> اللوحة اليوم تكتبهما بطريقة واحدة كما اخترت لسلسلة الأبعاد "
        f"({nm('#1412')}): {L(on_sheet('03 · 10 H25', False))} و{L(on_sheet('04, 05 · H12 @100', False))}. "
        f"اختفت {L(nm('10H25'))} و{L(nm('H12@100'))}.</li>"
        f"<li><b>{L(on_sheet('SEE DETAIL 1', False))}</b> تُستبدل حين تُبنى {nm('#1359')}: إطار منقط حول رأس الخازوق، "
        f"واسمه {L(nm('DETAIL: PILE HEAD'))} كما قررت أن تُسمّى التفاصيل بمحتواها (ملاحظتاك {nm('4')} و{nm('5')}). "
        f"التفصيلة على اللوحة {nm('2')} نفسها ({nm('#1597')})، فلا تحتاج رقم لوحة.</li>"
        f"<li><b>{L(nm('DIA.'))}</b> تصير {L(nm('DIAMETER'))} كما اخترت في {nm('#1557')}.</li>"
        "</ol>"
        "<h2>ما تقوله المعايير</h2><ul>"
        f"<li>{aci}، البند {nm('4.11')}: لوحة الأساسات تحمل دائمًا مفتاحًا للاختصارات والرموز.</li>"
        f"<li>{smd} ({nm('Standard Method of Detailing Structural Concrete')}، الطبعة الثالثة): الاختصارات القياسية مقبولة، "
        f"وغيرها لا يُستعمل إلا معرَّفًا على كل لوحة يظهر فيها (البند {nm('3.4')})؛ وملاحظات لوحة التسليح تتضمن "
        f"قائمة الاختصارات. ويكتب أبعاد التفصيل بالملليمتر بلا فاصل، ومثاله {nm('1725')}.</li>"
        f"<li>{nm('BS 8666:2020')} يسمّي مقاس السيخ {L(nm('d'))} ({L(nm('5d'))} و{L(nm('13d'))}).</li>"
        "</ul>")

    q1 = [
        Option("A", "مفتاح في كتلة خاصة فوق الملاحظات",
               outcome=(f"<p>كتلة {L(nm('LEGEND'))} بارتفاع {v.show('A.height', 1)} مم: {v.show('A.entries')} بندًا في "
                        f"{v.show('A.rows')} صفوف، كل رمز مرسوم كما تطبعه اللوحة. مخطط المفتاح يصير {v.show('A.kp', 1)} مم "
                        f"بدل {v.show('k.kp_1557', 1)}، وفي أضيق حالة ({nm('CS-09')}) {v.show('A.kp_small', 1)} مم بدل "
                        f"{v.show('k.kp_small', 1)}.</p>"),
               drawing=draw_a, recommended=True,
               reason="الرمز يظهر مرسومًا بجانب معناه، كدائرة رقم السيخ ومثلث المنسوب، وهذا ما لا يقدر عليه سطر نص.",
               source=(f"{aci} البند {nm('4.11')}، و{smd} البند {nm('3.4')}. شكل الكتلة رأي الجلسة."),
               brief=(f"كتلة {L(nm('LEGEND'))} فوق {L(nm('NOTES'))}: {v.show('A.entries')} بندًا في {v.show('A.rows')} صفوف، "
                      f"ارتفاعها {v.show('A.height', 1)} مم، ويصير مخطط المفتاح {v.show('A.kp', 1)} مم.")),
        Option("B", "المفتاح سطورًا في أول الملاحظات",
               outcome=(f"<p>سطور بلا رقم في أول {L(nm('NOTES'))} (عددها {v.show('B.lines')})، كل سطر لا يزيد على أطول ملاحظة "
                        f"({v.show('k.width')} حرفًا). الملاحظات تصير {v.show('B.notes', 1)} مم بدل {v.show('k.notes', 1)}، "
                        f"ومخطط المفتاح {v.show('B.kp', 1)} مم. الدائرة والمثلث يُكتبان كلامًا لا رسمًا.</p>"),
               drawing=draw_b,
               brief=(f"سطور في أول الملاحظات (عددها {v.show('B.lines')})، فتصير {v.show('B.notes', 1)} مم، ومخطط المفتاح "
                      f"{v.show('B.kp', 1)} مم.")),
        Option("C", "بلا مفتاح، كما اليوم",
               outcome=(f"<p>يبقى {v.show('C.entries')} رمزًا واختصارًا بلا تعريف على اللوحة، ومخطط المفتاح "
                        f"{v.show('C.kp', 1)} مم.</p>"),
               drawing=draw_c,
               brief=f"لا تغيير: {v.show('C.entries')} رمزًا واختصارًا بلا تعريف."),
    ]
    q2 = [
        Option("D", f"{L(nm('d'))} في كل مكان",
               outcome=(f"<p>تتغير عناوين الوصلات على الرسم (عددها {v.show('D.changed')}) من {L(nm('Ø'))} إلى {L(nm('d'))}، "
                        f"والملاحظات كما هي.</p>"),
               drawing=draw_d, recommended=True,
               reason=f"{nm('BS 8666')} الذي تلتزمه اللوحة يسمّي المقاس {L(nm('d'))}، وأنت اخترته للملاحظات مرتين.",
               source=(f"{nm('BS 8666:2020')} ({L(nm('5d'))} و{L(nm('13d'))})؛ اختيارك في {nm('#610')} "
                       f"({L(nm('60d = 1500 (H25)'))}) وفي {nm('#1481')} ({L(nm('48d, MIN. 300 mm (H6)'))})."),
               brief=(f"تتغير عناوين الوصلات على الرسم (عددها {v.show('D.changed')}) إلى {L(html_of(lap_d))}، والملاحظات كما هي.")),
        Option("E", f"{L(nm('Ø'))} في كل مكان",
               outcome=(f"<p>تتغير سطور الملاحظات التي تكتب {L(nm('d'))} (عددها {v.show('E.changed')}) إلى {L(nm('Ø'))}، ومعها صيغة الوصلة المرفوعة "
                        f"التي اخترتها ({L(nm('48Ø, MIN. 300 mm'))}). {L(nm('Ø'))} قريب من {L(nm('φ'))} الذي "
                        f"يستعمله {smd} لقطر السيخ.</p>"),
               drawing=draw_e,
               brief=(f"تتغير سطور الملاحظات التي تكتب {L(nm('d'))} (عددها {v.show('E.changed')}) إلى {L(nm('Ø'))}، ومعها صيغة {nm('#1481')}.")),
    ]
    q3 = [
        Option("F", "بلا فاصل في اللوحات",
               outcome=(f"<p>تتغير النصوص التي تكتب الفاصلة اليوم (عددها {v.show('F.changed')})، ومنها العنوان الفرعي الذي "
                        f"اعتمدته في {nm('#1557')}. النافذة تبقى بفاصلتها ({nm('v26')}).</p>"),
               drawing=draw_f, recommended=True,
               reason=(f"دليل التفصيل يكتب الملليمتر بلا فاصل، وأنت كتبتها هكذا: {L(nm('1500mm'))} و"
                       f"{L(nm('@2000'))} و{L(nm('60d = 1500 (H25)'))}."),
               source=f"{smd} البند {nm('3.13')} ({nm('1725')})؛ كلماتك في {nm('#1230')} و{nm('#1412')} و{nm('#610')}.",
               brief=(f"تتغير النصوص التي تكتب الفاصلة اليوم (عددها {v.show('F.changed')})، مثل {L('L = ' + bare(v, 'k.L01', 'span'))}، "
                      f"والنافذة كما هي.")),
        Option("G", "فاصلة في كل رقم من أربعة أرقام فأكثر",
               outcome=(f"<p>تتغير النصوص التي لا تكتبها اليوم (عددها {v.show('G.changed')})، ومنها سلسلة الأبعاد التي اخترتها: "
                        f"{L('@' + v.show('k.ring_sp'))}. اللوحة والنافذة بشكل واحد.</p>"),
               drawing=draw_g,
               brief=(f"تتغير النصوص التي لا تكتبها اليوم (عددها {v.show('G.changed')})، مثل {L('@' + v.show('k.ring_sp'))}، كالنافذة.")),
        Option("H", "كما اليوم: الاثنان",
               outcome=(f"<p>تبقى النصوص بطريقتين (عددها {v.show('H.two')}): الفاصلة في الملاحظات وعناوين الأسياخ، ولا فاصل في الوصلات "
                        f"والتباعد.</p>"),
               drawing=draw_h,
               brief=f"لا تغيير: تبقى النصوص بطريقتين (عددها {v.show('H.two')})."),
    ]
    questions = [("legend", "أين يكون مفتاح الرموز والاختصارات؟", q1),
                 ("multiple", "أي رمز لمضاعف قطر السيخ في الوصلة؟", q2),
                 ("thousands", "هل يُفصل الألف بفاصلة في أرقام اللوحة؟", q3)]
    tail = ("<h2>المصادر</h2><ul class=\"sources\" dir=\"ltr\">"
            "<li><cite>ACI 315R-18 §4.11 and Table 4.3 (in ACI MNL-66(20), your copy, not in the repository).</cite></li>"
            "<li><cite>IStructE/Concrete Society, Standard Method of Detailing Structural Concrete, 3rd edition (2006): "
            "§3.4 abbreviations, the drawing's notes, §3.13 dimensions (your copy; the 4th edition you have is a scan "
            "with no text).</cite></li>"
            "<li><cite>BS 8666:2020 (your copy).</cite></li>"
            "<li><cite>Your answers: #1412 -7947847857 (the chain form), #610 -7802761087 Q2 (the notes' laps, «60d = 1500 (H25)»), #1481 -7952951132, "
            "#1230 -7903746937 (notes 4, 5 and 7), #1557 -7971087046.</cite></li>"
            f"<li><cite>main {MAIN}: BarLabels.Lap (Ø), SheetNotes (d and #,0), SheetBlockContent and SheetBlocks (the "
            "blocks' heights). CS-02 and CS-09 from #1513's harness on BS 8666:2020.</cite></li></ul>")
    return title, lead, context, questions, tail


def html_of(fragment: str) -> str:
    """A drawing's text fragment for the page's own text: its tspans become spans."""
    return fragment.replace("<tspan", "<span").replace("</tspan>", "</span>")


def e_svg(e) -> str:
    """An entry in option B's text: its symbol, then its meaning. The mark and the level are words there."""
    kind, symbol, meaning = e[:3]
    if kind == "mark":
        return f"{symbol} IN A CIRCLE: {meaning}"
    if kind == "level":
        return f"▼ {symbol} {meaning}"
    return f"{symbol} {meaning}"



def build(model: pathlib.Path, out: pathlib.Path, work: pathlib.Path) -> dict:
    """Write the page, checked, and return the questions that go with it."""
    out = pathlib.Path(out)
    if out.suffix.lower() != ".html":
        raise BuildError(f"--out {out} is not an .html page")
    out.unlink(missing_ok=True)
    values = Values()
    with heard_from_the_model() as said:
        title, lead, context, questions, tail = question(model, values, pathlib.Path(work))
    heard = list(dict.fromkeys(str(w.message).strip() for w in said))
    sections = []
    for qid, qtitle, options in questions:
        check_options(options)
        sections.append(f'<section class="question" id="q-{qid}"><h2>{qtitle}</h2>'
                        f'<div class="options">{"".join(card(o) for o in options)}</div></section>')
    page = TEMPLATE.read_text(encoding="utf-8")
    for name, text in {
        "LANG": LANG, "DIR": DIR, "PAGE_TITLE": html.escape(plain(title)),
        "TITLE": title, "LEAD": lead, "CONTEXT": context, "OPTIONS": "".join(sections), "SOURCES": tail,
        "WARNINGS": "".join(f'<p class="warning" data-warning>{html.escape(m)}</p>' for m in heard),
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
    return {"questions": [dict(for_the_question(qtitle, options), id=qid) for qid, qtitle, options in questions]}


def main(argv: list[str] | None = None) -> int:
    for stream in (sys.stdout, sys.stderr):
        if hasattr(stream, "reconfigure"):
            stream.reconfigure(encoding="utf-8")
    argv = sys.argv[1:] if argv is None else argv
    if argv == ["--measure"]:
        try:
            return _measure(sys.stdin.read())
        except BuildError as error:
            print(error, file=sys.stderr)
            return 1
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--model", type=pathlib.Path, required=True)
    parser.add_argument("--work", type=pathlib.Path, required=True)
    parser.add_argument("--out", type=pathlib.Path, required=True)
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

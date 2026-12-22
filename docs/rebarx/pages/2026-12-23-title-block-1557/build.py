"""#1557's question: sheet 2's title block against ISO 7200:2004 (the legal owner, the document type, the titles).

    python -P build.py --model runs/out-y2020/facts.json --work runs --out index.html > question.json

The model is #1513's case harness, run on main 36195a5f with BS 8666:2020 (patch2020.py, the owner's default on #1555).
runs/out-y2020/facts.json holds every case's inputs. The title block's text is made from CS-02's inputs the way main's
RebarXSheet2.cs makes it, and it is checked against what #1557 read on CS-02's sheet. The machinery is #788's page's
(docs/rebarx/pages/2026-12-22-schedule-788/build.py), and every number shown is checked.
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


# ---- QUESTION: #1557, sheet 2's title block against ISO 7200:2004 ------------------------------------------------------

LANG, DIR = "ar", "rtl"
WORDS = {
    "recommended": "مُوصى به",
    "own": "توصية الجلسة: لا مصدر يحسمها.",
    "section": "القسم {letter} في الصفحة.",
}
MAIN = "36195a5f"                       # main as the harness built on it
RUN = "y2020"                           # on BS 8666:2020, the owner's default (#1555)
SHOW = "cs02"                           # the case drawn: CS-02's type P1, the case #1557's finding read
# What #1557's finding read on CS-02's sheet 2 (main e87a8009). The titles this file makes from the case must come out
# as long as the ones read, or the page is not written.
READ = {"title": 35, "subtitle": 74, "number": "RX-CS-P1-02", "date": "2026-12-22", "sheet": (2, 3)}
# The party blocks a sheet can show, by their ids in RebarXSheet2.cs's Labels. The project's block is not a party.
PARTIES = ["contractor", "contractor-designer", "owner-consultant", "owner-designer", "pmo", "owner"]
DOC_TYPE = "REINFORCEMENT SHOP DRAWING"     # the session's wording for ISO 7200's document type (5.3.6)
W = 150.0                                   # the blocks column, mm (#1106 -7902054322)
NEW_ROW = 10.0                              # the new row's height, mm: the approvals row's (the session's own)


def nm(text: str) -> str:
    """A name in running text (CS-02, ISO 7200:2004, 5.1.2): not a number the page shows."""
    return f'<span data-name="">{html.escape(text)}</span>'


def nm_svg(text: str) -> str:
    return f'<tspan data-name="">{html.escape(text)}</tspan>'


def L(text: str) -> str:
    # One line, isolated: a short English run or a date inside the Arabic, kept whole and in its own order.
    return f'<span class="ltr" style="white-space:nowrap;unicode-bidi:isolate">{text}</span>'


def _t(x: float, y: float, body: str, size: float, anchor: str = "middle", bold: bool = False, cls: str = "") -> str:
    # The size goes in a style, not an attribute: the page's stylesheet sizes svg text, and a style wins over it.
    weight = 700 if bold else 400
    attrs = f'x="{x:.2f}" y="{y:.2f}" style="font-size:{size:g}px;font-weight:{weight}" text-anchor="{anchor}"'
    if cls:
        attrs += f' class="{cls}"'
    return f"<text {attrs}>{body}</text>"


def block(name: str, rows: list) -> str:
    """A title block at 1:1, W mm wide, its rows from the top. A row is (height, cells), and a cell is (its share of
    the width, its name, its value, the value's height in mm, bold). The title row is (height, "title", title,
    supplementary title). Each cell has its name small at its top left and its value centred 2.4 mm above its foot, as
    main's SheetBlockContent.TitleBlock and the owner's page (#1106, 2026-12-21-a1-sheet-blocks) draw them."""
    height = sum(r[0] for r in rows)
    out = [f'<svg class="tb" viewBox="-2 -2 {W + 4:g} {height + 4:g}" role="img" aria-label="{html.escape(name)}">',
           f'<rect class="paper" x="-2" y="-2" width="{W + 4:g}" height="{height + 4:g}"/>',
           f'<rect class="rule" x="0" y="0" width="{W:g}" height="{height:g}"/>']
    y = 0.0
    for row in rows:
        h = row[0]
        if row[1] == "title":
            out.append(f'<line class="rule" x1="0" y1="{y + h:g}" x2="{W:g}" y2="{y + h:g}"/>')
            out.append(_t(1.5, y + 2.6, "DRAWING TITLE", 1.7, "start", cls="mut"))
            out.append(_t(W / 2, y + 8.6, row[2], 3.6, bold=True))
            out.append(_t(W / 2, y + 13.4, row[3], 2.1))
        else:
            x = 0.0
            for share, label, value, size, bold in row[1]:
                w = W * share
                out.append(f'<rect class="rule" x="{x:.3f}" y="{y:g}" width="{w:.3f}" height="{h:g}"/>')
                out.append(_t(x + 1.5, y + 2.6, label, 1.7, "start", cls="mut"))
                out.append(_t(x + w / 2, y + h - 2.4, value, size, bold=bold))
                x += w
        y += h
    out.append("</svg>")
    return "".join(out)


def rows_today(title: str, sub: str, cells: dict) -> list:
    """main's three rows (SheetBlockContent.TitleBlock): 16, 10 and 14 mm."""
    return [(16, "title", title, sub),
            (10, [(0.25, "DRAWN", "[AB]", 2.6, False), (0.25, "REVIEWED", "[CD]", 2.6, False),
                  (0.25, "APPROVED", "[EF]", 2.6, False), (0.25, "DATE", cells["date"], 2.6, False)]),
            (14, [(0.5, "DRAWING NUMBER", cells["number"], 4.2, True), (0.25, "SCALE", "AS SHOWN", 3, False),
                  (0.25, "SHEET", cells["sheet"], 3, False)])]


def rows_approved(title: str, sub: str, cells: dict) -> list:
    """The owner's four rows (#1106 -7902135497), as the page he approved drew them: 16, 10, 10 and 14 mm."""
    third, q = 1 / 3, 0.25
    return [(16, "title", title, sub),
            (10, [(third, "DRAWN", "[AB]", 2.6, False), (third, "REVIEWED", "[CD]", 2.6, False),
                  (third, "APPROVED", "[EF]", 2.6, False)]),
            (10, [(q, "SCALE", "AS SHOWN", 2.6, False), (q, "SHEET SIZE", nm_svg("A1"), 2.6, False),
                  (q, "UNITS", "mm / m", 2.6, False), (q, "SHEET", cells["sheet"], 2.6, False)]),
            (14, [(0.5, "DRAWING NO.", cells["number"], 4.0, True), (0.125, "REV.", nm_svg("0"), 4.0, True),
                  (0.375, "DATE", cells["date"], 3, False)])]


def rows_iso(title: str, sub: str, cells: dict) -> list:
    """The owner's four rows under a new one: LEGAL OWNER and DOCUMENT TYPE, half each."""
    return [(NEW_ROW, [(0.5, "LEGAL OWNER", "[CONTRACTOR]", 2.6, True),
                       (0.5, "DOCUMENT TYPE", DOC_TYPE, 2.6, True)])] + rows_approved(title, sub, cells)


def question(model_path: pathlib.Path, v: Values, work: pathlib.Path):
    cases = json.loads(pathlib.Path(model_path).read_text(encoding="utf-8"))["cases"]
    case = next(c for c in (cases.values() if isinstance(cases, dict) else cases) if c["id"] == SHOW)
    t = case["inputs"]["types"][0]
    mark, piles, dia, cage = t["mark"], int(t["piles"]), float(t["diameter"]), float(t["cage"])
    v.put("k.piles", piles)
    v.put("k.dia", dia)
    v.put("k.cage", cage)

    # The titles, as main writes them (RebarXSheet2.cs: the heading at line 377, the line under it at 634), then as
    # each option writes them. The schedule has its own sheet in every option (#788 -7835233929), so "AND BAR SCHEDULE"
    # leaves sheet 2's line.
    title_today = f"PILE TYPE {mark}: REINFORCEMENT DETAILS"
    sub_today = f"{piles} PILES · DIA. {dia:,.0f} · CAGE {cage:,.0f} · ELEVATION, SECTIONS AND BAR SCHEDULE"
    if (len(title_today), len(sub_today)) != (READ["title"], READ["subtitle"]):
        raise BuildError(f"the titles made here are {len(title_today)} and {len(sub_today)} characters long, and "
                         f"#1557 read {READ['title']} and {READ['subtitle']} on {SHOW}'s sheet")
    sub_kept = f"{piles} PILES · DIA. {dia:,.0f} · CAGE {cage:,.0f} · ELEVATION AND SECTIONS"
    title_a = f"PILE TYPE {mark}"
    sub_a = f"{piles} PILES · DIAMETER {dia:,.0f} · ELEVATION AND SECTIONS"

    P, D, C = (v.show("k.piles", tag="tspan"), v.show("k.dia", tag="tspan"), v.show("k.cage", tag="tspan"))
    M = nm_svg(mark)
    h_title_today = f"PILE TYPE {M}: REINFORCEMENT DETAILS"
    h_sub_today = f"{P} PILES · DIA. {D} · CAGE {C} · ELEVATION, SECTIONS AND BAR SCHEDULE"
    h_sub_kept = f"{P} PILES · DIA. {D} · CAGE {C} · ELEVATION AND SECTIONS"
    h_title_a = f"PILE TYPE {M}"
    h_sub_a = f"{P} PILES · DIAMETER {D} · ELEVATION AND SECTIONS"

    v.put("k.sheet", READ["sheet"][0])
    v.put("k.sheets", READ["sheet"][1])
    cells = {"date": nm_svg(READ["date"]), "number": nm_svg(READ["number"]),
             "sheet": f'{v.show("k.sheet", tag="tspan")} OF {v.show("k.sheets", tag="tspan")}'}

    today = rows_today(h_title_today, h_sub_today, cells)
    v.put("k.h_today", sum(r[0] for r in today))
    approved_c = rows_approved(h_title_today, h_sub_kept, cells)
    v.put("k.h_approved", sum(r[0] for r in approved_c))
    v.put("C.height", sum(r[0] for r in approved_c))
    rows_a = rows_iso(h_title_a, h_sub_a, cells)
    rows_b = rows_iso(h_title_today, h_sub_kept, cells)
    v.put("A.height", sum(r[0] for r in rows_a))
    v.put("B.height", sum(r[0] for r in rows_b))
    v.put("A.row", NEW_ROW)
    v.put("k.w", W)

    # ISO 7200:2004's recommended lengths: a title of 25/30 characters (Table 2), a supplementary title of
    # 2 × 25/30, and a document type of 30 (Table 3).
    v.put("k.t25", 25)
    v.put("k.t30", 30)
    v.put("k.two", 2)
    v.put("k.len_t_today", len(title_today))
    v.put("k.len_s_today", len(sub_today))
    v.put("A.len_t", len(title_a))
    v.put("A.len_s", len(sub_a))
    v.put("A.len_doc", len(DOC_TYPE))
    v.put("B.len_t", len(title_today))
    v.put("B.len_s", len(sub_kept))
    v.put("B.len_doc", len(DOC_TYPE))
    v.put("C.len_t", len(title_today))
    v.put("C.len_s", len(sub_kept))
    v.put("C.missing", 2)
    assert len(title_a) <= 25 and len(sub_a) <= 2 * 25 and len(DOC_TYPE) <= 30 and len(sub_kept) <= 2 * 30
    v.put("k.parties", len(PARTIES))
    v.put("D.parties", len(PARTIES))
    v.put("E.parties", 1)
    v.put("F.fields", 1)

    lim = f'{v.show("k.t25")}/{v.show("k.t30")}'
    iso = nm("ISO 7200:2004")
    title = (f"المشكلة {nm('5')} · {nm('#1557')}: ترويسة اللوحة مقابل {iso}")
    lead = (f'<p>أكملت {nm("#1557")} باستثنائك: {nm("«كمل #1557 كاستثناء»")}. ترويسة اللوحة {nm("2")} اليوم '
            f'لا تحمل حقلين يجعلهما {iso} إلزاميين، وعناوينها أطول مما يوصي به. والصفحة مبنية من الحالة '
            f'{nm("CS-02")} (الخازوق {nm(mark)}).</p>'
            f'<p>السؤال الأول: ماذا تضيف الترويسة؟ الاختيارات A وB وC. السؤال الثاني: من «المالك القانوني» '
            f'الذي تطبعه؟ الاختيارات D وE وF.</p>')
    context = (
        "<h2>ما يطلبه المعيار، وما حسمته من قبل</h2><ol>"
        f"<li><b>ما يطلبه {iso}</b> (ملخص بكلماتي):<ul>"
        f"<li>المالك القانوني ({nm('5.1.2')}، إلزامي): اسم الشركة المالكة للمستند، أو اسمها التجاري، أو شعارها.</li>"
        f"<li>نوع المستند ({nm('5.3.6')}، إلزامي، {v.show('k.t30')} حرفًا): دور المستند، وهو من أهم مفاتيح البحث عنه.</li>"
        f"<li>العنوان ({nm('5.2.2')}، إلزامي، {lim} حرفًا موصى بها): ما يحتويه المستند، بمصطلحات معروفة وبلا اختصارات.</li>"
        f"<li>العنوان الفرعي ({nm('5.2.3')}، اختياري، {v.show('k.two')} × {lim} حرفًا): معلومات إضافية، بلا اختصارات.</li>"
        "</ul></li>"
        f"<li><b>محسوم من قبل، فلا أسألك عنه:</b> الصفوف الأربعة التي حددتها في {L(nm('2026-12-21'))} "
        f"(العنوان؛ DRAWN وREVIEWED وAPPROVED؛ SCALE وSHEET SIZE وUNITS وSHEET؛ ثم DRAWING NO. وREV. وDATE في الأسفل)، "
        f"بارتفاع {v.show('k.h_approved')} مم. فيها REV. بجانب رقم اللوحة كما يطلب البند {nm('5.1.4')}، وقيمتها آخر صف في "
        f"جدول المراجعات. لم تُبنَ بعد: الكود اليوم يرسم ثلاثة صفوف بارتفاع {v.show('k.h_today')} مم:</li>"
        "</ol>"
        + block("today", today) +
        "<ol start=\"3\">"
        f"<li><b>اليوم في {nm('CS-02')}:</b> العنوان {v.show('k.len_t_today')} حرفًا والعنوان الفرعي "
        f"{v.show('k.len_s_today')} حرفًا، وفيه الاختصار DIA.؛ ولا مالك قانوني ولا نوع مستند.</li>"
        f"<li><b>في كل الاختيارات</b> يسقط «AND BAR SCHEDULE» من العنوان الفرعي، لأن جدول الحديد صار في لوحته الخاصة "
        f"كما قررت في {L(nm('2026-12-18'))}.</li>"
        "</ol>")

    fields = [
        Option("A", "صف جديد للمالك القانوني ونوع المستند، والعنوان للعنصر وحده",
               outcome=(f"<p>الترويسة {v.show('A.height')} مم بدل {v.show('k.h_approved')}: الحقول الإلزامية كلها موجودة، "
                        f"وكل حقل في طوله الموصى به. يُكتب DIAMETER بدل DIA.، ويسقط CAGE {v.show('k.cage')} من "
                        f"العنوان الفرعي لأن المسقط الرأسي يقيسه.</p>"),
               drawing=block("A", rows_a), recommended=True,
               reason=("نوع المستند يحمل REINFORCEMENT SHOP DRAWING، فيكفي العنوان أن يسمّي العنصر، ويبقى كل حقل "
                       "في طوله الموصى به بلا اختصار."),
               source=f"ISO 7200:2004، البنود 5.1.2 و5.2.2 و5.2.3 و5.3.6. إسقاط CAGE من العنوان الفرعي رأي الجلسة.",
               brief=(f"صف {v.show('A.row')} مم في أعلى الترويسة: {L('LEGAL OWNER')} و{L('DOCUMENT TYPE = ' + DOC_TYPE)} "
                      f"({v.show('A.len_doc')} حرفًا من {v.show('k.t30')}). العنوان {L(nm(title_a))} "
                      f"({v.show('A.len_t')} حرفًا من {lim})، والفرعي بكلمات كاملة ({v.show('A.len_s')} حرفًا من "
                      f"{v.show('k.two')} × {lim}). الترويسة {v.show('A.height')} مم.")),
        Option("B", "الصف الجديد نفسه، والعناوين كما هي",
               outcome=(f"<p>الحقلان الإلزاميان موجودان، لكن العنوان يبقى {v.show('B.len_t')} حرفًا، فوق "
                        f"{lim}، ويبقى الاختصار DIA. الذي ينصح المعيار بتجنبه.</p>"),
               drawing=block("B", rows_b),
               brief=(f"صف {L('LEGAL OWNER')} و{L('DOCUMENT TYPE')} نفسه ({v.show('B.len_doc')} حرفًا). العنوان كما هو "
                      f"({v.show('B.len_t')} حرفًا)، والفرعي {v.show('B.len_s')} حرفًا مع DIA. "
                      f"الترويسة {v.show('B.height')} مم.")),
        Option("C", "الصفوف الأربعة كما اعتمدتها، بلا حقل جديد",
               outcome=(f"<p>يبقى حقلان إلزاميان ({v.show('C.missing')}) غير موجودين: المالك القانوني ونوع المستند. "
                        f"والعنوان {v.show('C.len_t')} حرفًا.</p>"),
               drawing=block("C", approved_c),
               brief=(f"الترويسة كما اعتمدتها: {v.show('C.height')} مم، والعنوان {v.show('C.len_t')} حرفًا "
                      f"والفرعي {v.show('C.len_s')}. لا مالك قانوني ولا نوع مستند.")),
    ]
    owner = [
        Option("D", "الطرف الذي تختاره في Settings، والمقاول افتراضيًا",
               outcome=(f"<p>تختار أحد الأطراف الـ{v.show('D.parties')} الظاهرة على اللوحة، فتطبع الخانة اسمه. "
                        "مكتب التصميم الذي يصدر اللوحات باسمه يختار نفسه، بلا حقل جديد.</p>"),
               drawing="", recommended=True,
               reason=("اللوحة تخرج FOR APPROVAL من الجهة التي تقدّمها للاعتماد، وهي المقاول عادةً، "
                       "والاختيار يغطي من يصدرها باسمه هو."),
               brief=(f"تختار في Settings أحد الأطراف الـ{v.show('D.parties')}، ويبدأ المشروع الجديد بالمقاول "
                      "(CONTRACTOR)، وتطبع خانة LEGAL OWNER اسمه.")),
        Option("E", "المقاول دائمًا",
               outcome=(f"<p>طرف واحد ({v.show('E.parties')}) بلا إعداد: اللوحات التي يصدرها مكتب تصميم "
                        "باسمه تُنسب للمقاول.</p>"),
               drawing="",
               brief=f"الخانة تطبع اسم المقاول من كتلته دائمًا ({v.show('E.parties')} طرف، بلا إعداد)."),
        Option("F", "اسم يُكتب في Settings",
               outcome=(f"<p>حقل جديد ({v.show('F.fields')}) يقبل أي جهة ولو لم تكن بين الأطراف، لكن الاسم "
                        "يُكتب مرتين إن كان أحدهم.</p>"),
               drawing="",
               brief=f"حقل جديد في Settings ({v.show('F.fields')}) يُكتب فيه اسم المالك، مستقلًا عن كتل الأطراف."),
    ]
    questions = [("fields", "ترويسة اللوحة: حقلا المعيار الإلزاميان وطول العناوين", fields),
                 ("owner", "من «المالك القانوني» الذي تطبعه الترويسة؟", owner)]
    tail = ("<h2>المصادر</h2><ul class=\"sources\">"
            "<li><cite>ISO 7200:2004، البنود 5.1.2 و5.1.4 و5.2.2 و5.2.3 و5.3.6، والجدولان 2 و3 (نسختك، ليست في "
            "المستودع).</cite></li>"
            "<li><cite>#1106 -7902135497: صفوفك الأربعة (2026-12-21)، وصفحتها "
            "docs/rebarx/pages/2026-12-21-a1-sheet-blocks.</cite></li>"
            "<li><cite>#755 -7888904651: REV آخر صف في جدول المراجعات. #788 -7835233929: جدول الحديد في لوحته.</cite></li>"
            f"<li><cite>main {MAIN}: SheetBlockContent.TitleBlock (ثلاثة صفوف)، وRebarXSheet2.cs (العنوان في السطر "
            "377، والعنوان الفرعي في 634، والأطراف في Labels). الحالة CS-02 من تشغيل #1513 على BS 8666:2020.</cite></li>"
            "<li><cite>#1557: الملاحظة التي قرأت ترويسة CS-02 على main e87a8009.</cite></li></ul>")
    return title, lead, context, questions, tail


def h_plain(fragment: str) -> str:
    """A fragment's text with its tags taken out, for a title shown in the running text."""
    return html.escape(plain(fragment))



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

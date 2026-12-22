"""#788's question, rev 2: what the A1 sheet's two tables carry, after the owner chose three schedules.

    python -P build.py --model model.py --work runs --out index.html > question.json

The model is main's own C# code, run through #1513's case harness on an exported copy of main 36195a5f carrying
patch2020.py (BS 8666:2020, the owner's default on #1555): runs/out-y2020 holds the facts of every case and CS-09's
sheet C. model.py reads them back. The A4 form drawn is BS 8666:2020 Figure 1, its widths and heights read from the
owner's copy; the A1 tables follow the owner's answers on #610 (steps 2, 4, 5 and 11). The machinery is #1555's page's;
every number shown is checked. Rev 1, where the conforming schedule lives, was built by this file at 19c3a0db.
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




# ---- QUESTION: #788, where the bar schedule that conforms to BS 8666 lives --------------------------------------------

LANG, DIR = "ar", "rtl"
WORDS = {
    "recommended": "مُوصى به",
    "own": "توصية الجلسة: لا مصدر يحسمها.",
    "section": "القسم {letter} في الصفحة.",
}
MAIN = "36195a5f"                       # main as the harness built on it
RUN = "y2020"                           # on BS 8666:2020, the owner's default (#1555)
SHOW = ("cs09", "C")                    # the schedule drawn: CS-09's type C, cut to 25 mm, 9 bar marks
# BS 8666:2020 Figure 1, its column widths in mm, in its order; portrait A4 is 210 mm wide with 5 and 6 mm margins.
# Its headings mark with * what is given in multiples of 5 mm and with † what is given in multiples of 25 mm (its foot).
FIG1 = [("MEMBER", 25), ("BAR|MARK", 9), ("TYPE|AND|SIZE", 9), ("NO|OF|MBRS", 9), ("NO|IN|EACH", 9), ("TOTAL|NO", 9),
        ("LENGTH|OF EACH|BAR †|mm", 13), ("SHAPE|CODE", 13), ("A*|mm", 12), ("B*|mm", 12), ("C*|mm", 12),
        ("D*|mm", 12), ("E*|mm", 12), ("F*|mm", 12), ("R*|mm", 12), ("WEIGHT|(kg)", 13), ("REV", 6)]
EXCEL = ["Member", "Bar mark", "Type and size", "No. of members", "No. in each", "Total no.", "Length", "Shape code",
         "A", "B", "C", "Mass"]         # BbsSchedule.cs's columns on main, in its order
SAME = {"Weight": "Mass"}               # one column under two names
# Figure 1's heights, mm: a 35 header, a 15 heading row, 21 rows of 10 and a 27 foot; the rest of 297 is the margins.
A4_W, A4_H, MARGIN, HEADER, HEADING, ROW, FOOT = 210, 297, 5, 35, 15, 10, 27
CASE = {f"cs{n:02d}": f"CS-{n:02d}" for n in range(1, 17)}


def nm(text: str) -> str:
    """A name in running text (CS-09, BS 8666:2020, A4): not a number the page shows."""
    return f'<span data-name="">{html.escape(text)}</span>'


def nm_svg(text: str) -> str:
    return f'<tspan data-name="">{html.escape(text)}</tspan>'


def L(text: str) -> str:
    return f'<span class="ltr">{text}</span>'


def _png(path: pathlib.Path) -> str:
    return "data:image/png;base64," + base64.b64encode(path.read_bytes()).decode("ascii")


def crop(src: str, caption: str, cls: str = "") -> str:
    return (f'<figure class="crop {cls}"><img src="{src}" alt="{html.escape(plain(caption))}">'
            f'<figcaption>{caption}</figcaption></figure>')


def card(o: Option) -> str:
    badge = f'<p class="badge">{WORDS["recommended"]}</p>' if o.recommended else ""
    why = ""
    if o.recommended:
        source = f"<cite>{o.source}</cite>" if o.source else WORDS["own"]
        why = f'<p class="why">{o.reason} {source}</p>'
    return (f'<article class="option{" recommended" if o.recommended else ""}" id="option-{o.letter}">'
            f'{badge}<h3>{nm(o.letter)} · {o.title}</h3><p class="brief">{o.brief}</p>{o.drawing}'
            f'<div class="outcome">{o.outcome}</div>{why}</article>')


def rows_on_a4() -> int:
    return (A4_H - 2 * MARGIN - HEADER - HEADING - FOOT) // ROW


def a4_svg(v: Values, rows: list, member: str, foot: list) -> str:
    """BS 8666:2020 Figure 1's form on a portrait A4 sheet, to scale (S px a mm), filled with the model's rows."""
    s = 3.2
    x0, y0 = MARGIN, MARGIN
    xs = [x0]
    for _, w in FIG1:
        xs.append(xs[-1] + w)
    right = xs[-1]
    n = rows_on_a4()
    top_rows = y0 + HEADER + HEADING
    bottom = top_rows + n * ROW
    P = lambda mm: f"{mm * s:.1f}"
    out = [f'<rect class="paper" x="0" y="0" width="{P(A4_W)}" height="{P(A4_H)}"/>',
           f'<rect class="outline" x="{P(x0)}" y="{P(y0)}" width="{P(right - x0)}" height="{P(bottom + FOOT - y0)}"/>',
           f'<line class="outline" x1="{P(x0)}" y1="{P(y0 + HEADER)}" x2="{P(right)}" y2="{P(y0 + HEADER)}"/>',
           f'<line class="outline" x1="{P(x0)}" y1="{P(top_rows)}" x2="{P(right)}" y2="{P(top_rows)}"/>',
           f'<line class="outline" x1="{P(x0)}" y1="{P(bottom)}" x2="{P(right)}" y2="{P(bottom)}"/>']
    for x in xs[1:-1]:
        out.append(f'<line class="grid" x1="{P(x)}" y1="{P(y0 + HEADER)}" x2="{P(x)}" y2="{P(bottom)}"/>')
    for i in range(1, n):
        y = top_rows + i * ROW
        out.append(f'<line class="grid" x1="{P(x0)}" y1="{P(y)}" x2="{P(right)}" y2="{P(y)}"/>')
    # The header: Figure 1's fields, left, middle and right, and the schedule reference at the top right corner.
    out.append(f'<text class="big" x="{P(x0 + 2)}" y="{P(y0 + 7)}">CONSULTANT / DETAILER NAME / LOGO</text>')
    for i, label in enumerate(["PROJECT:", f"MEMBER: {member}", "LEVEL:", "POUR NO:"]):
        out.append(f'<text x="{P(x0 + 2)}" y="{P(y0 + 15 + 5 * i)}">{html.escape(label)}</text>')
    for i, label in enumerate(["JOB NO:", "DATE PREPARED:", "DATE REVISED:", "PREPARED BY:"]):
        out.append(f'<text x="{P(x0 + 78)}" y="{P(y0 + 15 + 5 * i)}">{label}</text>')
    # Figure 1's right-hand block, each value in a box; Drawing No is the schedule's reference at the top right (5.3),
    # so it is the one marked.
    for i, (label, value) in enumerate([("DRAWING NO:", "SCHEDULE REF"), ("SHEET NO:", "1 OF 1"), ("REVISION:", ""),
                                        ("CHECKED BY:", ""), ("STATUS:", "")]):
        y = y0 + 9 + 5 * i
        out.append(f'<text x="{P(right - 32)}" y="{P(y)}" text-anchor="end">{label}</text>')
        box = "measure-box" if i == 0 else "outline thin"
        out.append(f'<rect class="{box}" x="{P(right - 30)}" y="{P(y - 3.4)}" width="{P(28)}" height="{P(4.4)}"/>')
        if value:
            cls = ' class="measure"' if i == 0 else ""
            out.append(f'<text{cls} x="{P(right - 29)}" y="{P(y)}">{nm_svg(value)}</text>')
    # The column headings, one word a line.
    for (label, _), xa, xb in zip(FIG1, xs, xs[1:]):
        words = label.split("|")
        for j, word in enumerate(words):
            y = y0 + HEADER + 4 + j * 3.6 + (3 - len(words)) * 1.8
            out.append(f'<text class="head" x="{P((xa + xb) / 2)}" y="{P(y)}" text-anchor="middle">{nm_svg(word)}</text>')
    # The rows, each number through `show`.
    for i, row in enumerate(rows):
        y = top_rows + i * ROW + 6.3
        if i == 0:
            out.append(f'<text class="cell" x="{P(x0 + 1.5)}" y="{P(y)}">{html.escape(member)}</text>')
        for col, cell in row.items():
            xa, xb = xs[col], xs[col + 1]
            out.append(f'<text class="cell" x="{P((xa + xb) / 2)}" y="{P(y)}" text-anchor="middle">{cell}</text>')
    # The foot, as Figure 1's: the page total under the weight column, the conformity statement and what * and † mean
    # on the left, and the status legend.
    total, left = foot
    wx = xs[15]
    out.append(f'<text x="{P(wx - 2)}" y="{P(bottom + 5)}" text-anchor="end">PAGE TOTAL</text>')
    out.append(f'<text class="cell" x="{P((wx + xs[16]) / 2)}" y="{P(bottom + 5)}" text-anchor="middle">{total}</text>')
    for i, line in enumerate(left):
        out.append(f'<text x="{P(x0 + 2)}" y="{P(bottom + 11 + 5 * i)}">{line}</text>')
    for i, line in enumerate(["STATUS:", "P  PRELIMINARY", "T  TENDER", "C  CONSTRUCTION"]):
        out.append(f'<text x="{P(x0 + 122)}" y="{P(bottom + 9 + 4.5 * i)}">{line}</text>')
    return (f'<svg class="a4" viewBox="0 0 {P(A4_W)} {P(A4_H)}" role="img" aria-label="a4-schedule">'
            f'{"".join(out)}</svg>')


def sizes_svg() -> str:
    """A1 and A4 side by side, to scale: what 5.3's limit means for the planned sheet."""
    s = 0.42
    out = ['<rect class="paper" x="0" y="0" width="560" height="290"/>',
           f'<rect class="block" x="20" y="20" width="{841 * s:.1f}" height="{594 * s:.1f}"/>',
           f'<rect class="block" x="{20 + 841 * s + 30:.1f}" y="20" width="{210 * s:.1f}" height="{297 * s:.1f}"/>',
           f'<text x="30" y="40">{nm_svg("A1")} {nm_svg("841 × 594")}</text>',
           f'<text x="{20 + 841 * s + 30:.1f}" y="{20 + 297 * s + 18:.1f}">{nm_svg("A4")}</text>',
           f'<text x="{20 + 841 * s + 30:.1f}" y="{20 + 297 * s + 42:.1f}">{nm_svg("210 × 297")}</text>']
    return f'<svg class="sizes" viewBox="0 0 560 290" role="img" aria-label="sizes">{"".join(out)}</svg>'


# ---- rev 2: the A1 sheet's two tables, after the owner's answer of 2026-12-23 ----------------------------------------

OWNER = ("الجدول المفصل المطابق للbs 86666 2020 هيكون ورقة A4  بينما الجدول فى اللوحة سبكون اكثر اختصارا مع جدول "
         "summary  يبقى كدا الاداة بتنتج ٣ جداول")        # #788, comment 7968574539, word for word
REVISIONS = ('<nav class="revs" aria-label="المراجعات"><cite>المراجعة 2 · 2026-12-23 · جدولا لوحة A1 بعد إجابتك</cite>'
             '<a href="rev-1.html"><cite>المراجعة 1 · 2026-12-22 · أين يكون الجدول المطابق</cite></a></nav>')
# The A1 sheet's table: text 3.5 mm and titles 5 mm (#610 step 2, Q1), the bar sketched in its row after the shape code
# (#610 step 11). Each column: its heading, a line per group of words, and its width in mm, the session's own.
A1_COLS = {
    "member": ("MEMBER", 28), "mark": ("BAR|MARK", 16), "size": ("TYPE|AND|SIZE", 14), "mbrs": ("NO. OF|MBRS", 15),
    "each": ("NO. IN|EACH", 15), "total": ("TOTAL|NO.", 15), "len": ("LENGTH|mm", 18), "code": ("SHAPE|CODE", 15),
    "shape": ("SHAPE", 40), "a": ("A|mm", 16), "b": ("B|mm", 14), "c": ("C", 13), "kg": ("MASS|kg", 21),
    "drawn": ("SHAPE AND ITS|DIMENSIONS", 62),
}
A1_SETS = {   # each option's columns, in Figure 1's order
    "A": ["mark", "size", "each", "len", "code", "shape", "a", "b", "c"],
    "B": ["member", "mark", "size", "mbrs", "each", "total", "len", "code", "shape", "a", "b", "c", "kg"],
    "C": ["mark", "size", "each", "len", "drawn"],
}
A1_TITLE, A1_HEAD, A1_ROW, A1_S = 9, 15, 12, 2.4     # mm, mm, mm, and px a mm in the drawing
A1_W = max(sum(A1_COLS[c][1] for c in cols) for cols in A1_SETS.values()) + 6     # one width for all, so they compare


def sketch(code: str, x: float, y: float, w: float, h: float, P, marks: dict) -> list[str]:
    """A small sketch of a bar of shape `code`, not to scale, in the cell at (x, y), w by h mm. Its dimensions are marked
    as `marks` gives them: by their letters (#610 step 11), or by their values."""
    cy = y + h / 2

    def text(tx, ty, body, anchor):
        return f'<text class="dim" x="{P(tx)}" y="{P(ty)}" text-anchor="{anchor}">{body}</text>'

    if code == "00":
        return [f'<line class="bar" x1="{P(x + 5)}" y1="{P(cy + 2.2)}" x2="{P(x + w - 5)}" y2="{P(cy + 2.2)}"/>',
                text(x + w / 2, cy - 0.4, marks["a"], "middle")]
    if code == "77":
        left, right = (x + 19, x + 37) if "c" in marks else (x + 9, x + w - 9)
        turns, top, foot = 4, cy - 3.6, cy + 3.6
        pitch = (right - left) / turns
        points = [(left, foot)]
        for i in range(turns):
            points += [(left + (i + 0.5) * pitch, top), (left + (i + 1) * pitch, foot)]
        out = [f'<polyline class="bar" points="{" ".join(f"{P(px)},{P(py)}" for px, py in points)}"/>',
               text(left - 1.5, cy + 1.3, marks["a"], "end")]
        if "c" in marks:
            out += [text(right + 1.5, cy - 1.1, marks["b"], "start"), text(right + 1.5, cy + 3.7, marks["c"], "start")]
        else:
            out.append(text(right + 1.5, cy + 1.3, marks["b"], "start"))
        return out
    if code == "75":
        cx, cc, r = x + w / 2, cy + 0.4, 3.6
        return [f'<circle class="bar" cx="{P(cx)}" cy="{P(cc)}" r="{P(r)}"/>',
                f'<line class="bar" x1="{P(cx - 0.5)}" y1="{P(cc - r - 0.9)}" x2="{P(cx + 3.5)}" y2="{P(cc - r - 0.9)}"/>',
                text(cx - r - 1.5, cy + 1.6, marks["a"], "end"), text(cx + r + 1.5, cy + 1.6, marks["b"], "start")]
    raise BuildError(f"no sketch for shape {code}")


def marks(v: Values, b: dict, k: str, values: bool) -> dict:
    """What a bar's sketch writes at each dimension: its letter (#610 step 11), or its value."""
    if b["shape"] not in ("00", "77", "75"):
        raise BuildError(f"{b['mark']} has shape {b['shape']}, which the page does not sketch")
    if not values:
        return {d: d.upper() for d in {"00": "a", "77": "ab", "75": "ab"}[b["shape"]]}
    show = lambda d, digits=0: v.show(f"{k}.{d}", digits, tag="tspan")
    if b["shape"] == "77":
        return {"a": "Ø" + show("a"), "b": "@" + show("b"), "c": show("c", 2) + " T"}
    if b["shape"] == "75":
        return {"a": "Ø" + show("a"), "b": show("b")}
    return {"a": show("a")}


def a1_svg(v: Values, t: dict, steel: str, opt: str, member: str, title: str, notes: list[str],
           summary: tuple[str, list]) -> str:
    """Option `opt`'s A1 table and its summary as they would print: to scale, A1_S px a mm, text 3.5 mm."""
    P = lambda mm: f"{mm * A1_S:.1f}"
    cols = A1_SETS[opt]
    x0, y0 = 2, 2
    xs = [x0]
    for c in cols:
        xs.append(xs[-1] + A1_COLS[c][1])
    right, n = xs[-1], len(t["bars"])
    top = y0 + A1_TITLE
    rows_top = top + A1_HEAD
    bottom = rows_top + n * A1_ROW
    out = [f'<text class="title" x="{P(x0)}" y="{P(y0 + 5.5)}">{title}</text>',
           f'<rect class="outline" x="{P(x0)}" y="{P(top)}" width="{P(right - x0)}" height="{P(bottom - top)}"/>',
           f'<line class="outline" x1="{P(x0)}" y1="{P(rows_top)}" x2="{P(right)}" y2="{P(rows_top)}"/>']
    out += [f'<line class="grid" x1="{P(x)}" y1="{P(top)}" x2="{P(x)}" y2="{P(bottom)}"/>' for x in xs[1:-1]]
    out += [f'<line class="grid" x1="{P(x0)}" y1="{P(rows_top + i * A1_ROW)}" x2="{P(right)}" '
            f'y2="{P(rows_top + i * A1_ROW)}"/>' for i in range(1, n)]
    for c, xa, xb in zip(cols, xs, xs[1:]):
        words = A1_COLS[c][0].split("|")
        for j, word in enumerate(words):
            y = top + 4.6 + j * 4.1 + (3 - len(words)) * 2.05
            out.append(f'<text class="head" x="{P((xa + xb) / 2)}" y="{P(y)}" text-anchor="middle">{nm_svg(word)}</text>')
    for i, b in enumerate(t["bars"]):
        y, k = rows_top + i * A1_ROW, f"r{i}"
        base = y + A1_ROW / 2 + 1.3
        for c, xa, xb in zip(cols, xs, xs[1:]):
            if c == "member":
                if i == 0:
                    out.append(f'<text x="{P(xa + 1.5)}" y="{P(base)}">{nm_svg(member)}</text>')
                continue
            if c in ("shape", "drawn"):
                out += sketch(b["shape"], xa, y, xb - xa, A1_ROW, P, marks(v, b, k, values=c == "drawn"))
                continue
            cell = {"mark": nm_svg(b["mark"]), "size": nm_svg(f"{steel}{b['bar']}"), "code": nm_svg(b["shape"])}.get(c)
            if cell is None:
                if f"{k}.{c}" not in v:
                    continue            # a dimension the bar's shape does not have
                cell = v.show(f"{k}.{c}", {"c": 2, "kg": 1}.get(c, 0), tag="tspan")
            out.append(f'<text x="{P((xa + xb) / 2)}" y="{P(base)}" text-anchor="middle">{cell}</text>')
    y = bottom + 5
    for line in notes:
        out.append(f'<text x="{P(x0)}" y="{P(y)}">{line}</text>')
        y += 4.6
    # The summary under the notes: its title, then a row a line, the mass right-aligned in its own column.
    head, lines = summary
    y += 4
    out.append(f'<text class="title" x="{P(x0)}" y="{P(y)}">{head}</text>')
    lw, vw, rh = 40, 26, 6.5
    y += 2
    out.append(f'<rect class="outline" x="{P(x0)}" y="{P(y)}" width="{P(lw + vw)}" height="{P(rh * len(lines))}"/>')
    out.append(f'<line class="grid" x1="{P(x0 + lw)}" y1="{P(y)}" x2="{P(x0 + lw)}" y2="{P(y + rh * len(lines))}"/>')
    for j, (label, value) in enumerate(lines):
        yy = y + j * rh
        if j:
            out.append(f'<line class="grid" x1="{P(x0)}" y1="{P(yy)}" x2="{P(x0 + lw + vw)}" y2="{P(yy)}"/>')
        out.append(f'<text x="{P(x0 + 1.5)}" y="{P(yy + 4.6)}">{label}</text>')
        out.append(f'<text x="{P(x0 + lw + vw - 2)}" y="{P(yy + 4.6)}" text-anchor="end">{value}</text>')
    height = y + rh * len(lines) + 2
    return (f'<svg class="a1" viewBox="0 0 {P(A1_W)} {P(height)}" role="img" aria-label="a1-tables-{opt}">'
            f'<rect class="paper" x="0" y="0" width="{P(A1_W)}" height="{P(height)}"/>{"".join(out)}</svg>')


def question(model_path: pathlib.Path, v: Values, work: pathlib.Path):
    m = load(model_path)
    f = m.facts(work, RUN)
    cid, mark = SHOW
    case = next(c for c in f["cases"] if c["id"] == cid)
    t = next(t for t in case["types"] if t["mark"] == mark)
    if case["preferences"]["rounding"] != "TwentyFiveMm":
        raise BuildError(f"{cid} {mark} is not cut to 25 mm: its schedule could not state conformity (#1556)")
    sheets = [(c["id"], ty) for c in f["cases"] for ty in c["types"] if (ty.get("export") or {}).get("file")]
    most = max(len(ty["bars"]) for _, ty in sheets)
    n = rows_on_a4()
    if most > n:
        raise BuildError(f"a type has {most} bar marks, more than one A4 sheet's {n} rows")
    if sum(w for _, w in FIG1) + MARGIN + 6 != A4_W:
        raise BuildError("Figure 1's columns do not add up to A4's width")
    v.put("k.rows", n); v.put("k.most", most); v.put("k.sheets", len(sheets))

    notes = m.notes(work, RUN, cid, mark)
    grade = [n for n in notes if "STEEL GRADE" in n]
    if len(grade) != 1:
        raise BuildError(f"{cid} {mark}'s notes do not name one steel letter: {grade}")
    steel = grade[0].split(":")[0].strip()
    if "THIS SCHEDULE COMPLIES WITH BS 8666:2020." not in notes or not any(
            n.startswith("CUT LENGTHS ARE ROUNDED UP TO A MULTIPLE OF 25 mm") for n in notes):
        raise BuildError(f"{cid} {mark}'s sheet does not state conformity and the 25 mm rounding (#1556): {notes}")
    piles = {b["piles"] for b in t["bars"]}
    if len(piles) != 1:
        raise BuildError(f"{cid} {mark}'s bars are not all in the same number of piles: {piles}")

    # The A4 schedule, as rev 1 drew it, but for two things that follow the code and the owner's earlier answer: the
    # bar mark as BbsSchedule writes it (C-01), and the mass to 0.1 kg, as its Mass column's format "0.0" prints it.
    rows = []
    for i, b in enumerate(t["bars"]):
        k = f"r{i}"
        v.put(f"{k}.mbrs", b["piles"]); v.put(f"{k}.each", b["per_pile"]); v.put(f"{k}.total", b["total"])
        v.put(f"{k}.len", b["length"]); v.put(f"{k}.kg", b["kg_total"])
        row = {1: nm_svg(b["mark"]), 2: nm_svg(f"{steel}{b['bar']}"),
               3: v.show(f"{k}.mbrs", tag="tspan"), 4: v.show(f"{k}.each", tag="tspan"),
               5: v.show(f"{k}.total", tag="tspan"), 6: v.show(f"{k}.len", tag="tspan"),
               7: nm_svg(b["shape"]), 15: v.show(f"{k}.kg", 1, tag="tspan")}
        for col, dim, digits in ((8, "a", 0), (9, "b", 0), (10, "c", 2)):
            if b.get(dim) is not None:
                v.put(f"{k}.{dim}", b[dim])
                row[col] = v.show(f"{k}.{dim}", digits, tag="tspan")
        rows.append(row)
    # Every total is the sum of the rows as printed, to 0.1 kg (#610 step 4, Q4): the A4 page total, the summary's
    # sizes and its total.
    printed = [round(b["kg_total"], 1) for b in t["bars"]]
    v.put("k.page", sum(printed))
    by_size: dict[int, float] = {}
    for b, kg in zip(t["bars"], printed):
        by_size[b["bar"]] = by_size.get(b["bar"], 0.0) + kg
    for size, kg in by_size.items():
        v.put(f"S.{size}", kg)
    v.put("S.total", sum(by_size[s] for s in sorted(by_size)))
    if abs(v.get("S.total") - v.get("k.page")) > 1e-6:
        raise BuildError("the summary's total is not the schedule's page total")
    v.put("S.piles", next(iter(piles))); v.put("S.pile", t["kg_per_pile"])
    for o, cols in A1_SETS.items():
        v.put(f"{o}.cols", len(cols)); v.put(f"{o}.width", sum(A1_COLS[c][1] for c in cols))
    foot = (v.show("k.page", 1, tag="tspan"),
            [nm_svg("THIS SCHEDULE CONFORMS TO BS 8666:2020"),
             nm_svg("* SPECIFIED IN MULTIPLES OF 5 mm    † SPECIFIED IN MULTIPLES OF 25 mm")])
    member = f"PILE TYPE {mark}"

    # The A1 sheet's two tables, one drawing an option.
    sizes = [(nm_svg(f"{steel}{s}"), v.show(f"S.{s}", 1, tag="tspan")) for s in sorted(by_size)]
    by_size_only = (nm_svg("MASS BY BAR SIZE, kg"), sizes + [(nm_svg("TOTAL"), v.show("S.total", 1, tag="tspan"))])
    with_piles = (nm_svg("SUMMARY, kg"),
                  sizes + [(nm_svg("TOTAL, ") + v.show("S.piles", tag="tspan") + nm_svg(" PILES"),
                            v.show("S.total", 1, tag="tspan")),
                           (nm_svg("PER PILE"), v.show("S.pile", 1, tag="tspan"))])
    named = nm_svg(f"BAR SCHEDULE · {member} · ") + v.show("S.piles", tag="tspan") + nm_svg(" PILES")
    ref = nm_svg("FOR CUTTING AND BENDING: THE A4 SCHEDULE, SCHEDULE REF.")
    lettered = nm_svg("LENGTHS, A AND B IN mm; C OF SHAPE 77 IN TURNS.")
    draw = {
        "A": a1_svg(v, t, steel, "A", member, named, [lettered, ref], with_piles),
        "B": a1_svg(v, t, steel, "B", member, nm_svg(f"BAR SCHEDULE · {member}"),
                    [nm_svg("LENGTHS, A AND B IN mm; C OF SHAPE 77 IN TURNS; MASS IN kg."), ref], by_size_only),
        "C": a1_svg(v, t, steel, "C", member, named,
                    [nm_svg("LENGTHS IN mm."), nm_svg("SHAPE 77: Ø OUTSIDE DIAMETER, @ PITCH, T TURNS."), ref],
                    with_piles),
    }

    title = f"المشكلة {nm('4')} · {nm('#788')}، المراجعة {nm('2')}: ماذا يحمل جدولا لوحة {nm('A1')}؟"
    lead = (f"أجبتَ يوم {nm('2026-12-23')}: {nm('«' + OWNER + '»')}. فالأداة تُخرج ثلاثة جداول: الجدول المفصل "
            f"المطابق لـ{nm('BS 8666:2020')} على ورق {nm('A4')}، وعلى لوحة {nm('A1')} جدول مختصر وجدول ملخص. "
            f"هذه الصفحة ترسم الثلاثة لـ{nm('CS-09')} النوع {nm('C')}، وتسأل ماذا يبقى في جدولي اللوحة.")
    context = (
        f'{REVISIONS}'
        f'<h2>الجدول {nm("1")}: المفصل المطابق على {nm("A4")}، كما اتفقنا</h2>'
        f'<p>هو الخيار {nm("A")} من المراجعة {nm("1")}: جدول Excel بالشكل {nm("1")} من المعيار، ورقة {nm("A4")} لكل '
        f'نوع، لأن أكبر نوع فيه {v.show("k.most")} أسياخ والورقة تتسع لـ{v.show("k.rows")} سطرًا ({v.show("k.sheets")} '
        f'نوعًا في الحالات). وتغيّر فيه أمران ليوافقا الكود واختيارك السابق: علامة السيخ كاملة كما يكتبها الكود '
        f'({nm("C-01")})، والكتلة بخانة عشرية واحدة كما يكتبها عمود الكتلة في Excel، ومجموع الصفحة جمع الأسطر '
        f'المطبوعة، {v.show("k.page", 1)} كجم، كما اخترت يوم {nm("2026-12-17")} ({nm("#610")}، الخطوة {nm("4")}، '
        f'السؤال {nm("4")}).</p>'
        f'{a4_svg(v, rows, member, foot)}'
        f'<h2>ما اخترته من قبل لجدول اللوحة</h2>'
        f'<p>يوم {nm("2026-12-17")} ({nm("#610")}، الخطوة {nm("4")}) اخترت للوحة جدول Excel نفسه مطبوعًا بأعمدته '
        f'الاثني عشر، وتحته جدول الكتلة حسب القطر وحده. ويوم {nm("2026-12-18")} (الخطوة {nm("11")}) أضفت رسم السيخ '
        f'في سطره بعد رمز الشكل، وعليه حروف أبعاده. والآن صار جدول Excel هو الجدول المفصل على {nm("A4")}، فلم يعد '
        f'جدول اللوحة نسخة منه، و«أكثر اختصارًا» يحتاج أن نحدد ما يبقى فيه وما يحمله الملخص. الرسوم الثلاثة بمقياس '
        f'واحد، والنص {nm("3.5")} مم كما اخترت.</p>')

    options = [
        Option("A", f"جدول التركيب، {v.show('A.cols')} أعمدة، وملخص يضيف كتلة الخازوق",
               outcome=(f'<p>يحمل جدول اللوحة ما يحتاجه تركيب السيخ في مكانه: علامته، ونوعه وقطره، وعدده في الخازوق، '
                        f'وطوله، ورمز شكله ورسمه، وأبعاده {nm("A")} و{nm("B")} و{nm("C")}: {v.show("A.cols")} أعمدة '
                        f'عرضها {v.show("A.width")} مم. ويخرج منه عمود العنصر وعدد الخوازيق، لأن قيمتهما واحدة في كل '
                        f'أسطر لوحة النوع الواحد، فيُكتبان مرة في عنوان الجدول ({v.show("S.piles")} خوازيق). ويخرج '
                        f'العدد الكلي والكتلة، وهما للقص والتسليم في جدول {nm("A4")}. والملخص: الكتلة حسب القطر، '
                        f'ومجموعها {v.show("S.total", 1)} كجم، وكتلة الخازوق الواحد {v.show("S.pile", 1)} كجم.</p>'),
               drawing=draw["A"],
               recommended=True,
               reason=(f'البند {nm("5.3")} يجعل جدول {nm("A4")} المطابق هو جدول القص والثني والكتلة، فجدول اللوحة '
                       f'للقراءة في الموقع ويكفيه ما يحتاجه التركيب. وما قيمته واحدة في كل الأسطر يُكتب مرة. والحروف '
                       f'على الرسم وقيمها في أعمدة كما اخترت في الخطوتين {nm("5")} و{nm("11")}. وكتلة الخازوق الواحد '
                       f'كتلة قفصه، يحسبها الكود اليوم في جدول الكتلة حسب النوع على ورقة Excel. أما اختيار هذه '
                       f'الأعمدة بعينها فرأي الجلسة.'),
               source=(f'{nm("BS 8666:2020")}، البند {nm("5.3")}. واختياراتك على {nm("#610")}: الخطوة {nm("4")} '
                       f'({nm("2026-12-17")})، والخطوتان {nm("5")} و{nm("11")}. وجدولا الكتلة في '
                       f'{nm("BbsMasses.cs")}.'),
               brief=(f'جدول اللوحة {v.show("A.cols")} أعمدة، عرضه {v.show("A.width")} مم: العلامة، والنوع والقطر، '
                      f'والعدد في الخازوق، والطول، ورمز الشكل ورسمه، و{nm("A")} و{nm("B")} و{nm("C")}. والعنصر وعدد '
                      f'الخوازيق في العنوان، والعدد الكلي والكتلة في جدول {nm("A4")}. والملخص: الكتلة حسب القطر '
                      f'ومجموعها {v.show("S.total", 1)} كجم، وكتلة الخازوق {v.show("S.pile", 1)} كجم.')),
        Option("B", f"كما اخترت من قبل، {v.show('B.cols')} عمودًا، وجدول الكتلة حسب القطر",
               outcome=(f'<p>أعمدة Excel الاثنا عشر كما اخترت يوم {nm("2026-12-17")}، ومعها رسم السيخ (الخطوة '
                        f'{nm("11")}): {v.show("B.cols")} عمودًا عرضها {v.show("B.width")} مم، وتحته جدول الكتلة حسب '
                        f'القطر، ومجموعه {v.show("S.total", 1)} كجم. يحمل كل ما في جدول {nm("A4")} عدا الأعمدة '
                        f'الخمسة الفارغة في الخوازيق ({nm("D")} و{nm("E")} و{nm("F")} و{nm("R")} والمراجعة)، فليس '
                        f'أقصر منه كثيرًا.</p>'),
               drawing=draw["B"],
               brief=(f'جدول اللوحة كما اخترت يوم {nm("2026-12-17")}: {v.show("B.cols")} عمودًا مع الرسم، عرضه '
                      f'{v.show("B.width")} مم، وجدول الكتلة حسب القطر وحده. يحمل كل ما في جدول {nm("A4")} عدا خمسة '
                      f'أعمدة فارغة في الخوازيق.')),
        Option("C", f"الأقصر، {v.show('C.cols')} أعمدة، والقيم على رسم السيخ",
               outcome=(f'<p>علامة السيخ، ونوعه وقطره، وعدده في الخازوق، وطوله، ورسمه وعليه قيم أبعاده بدل حروفها: '
                        f'{v.show("C.cols")} أعمدة عرضها {v.show("C.width")} مم، والملخص كما في {nm("A")}. لكنه يعدل '
                        f'عن اختيارك مرتين: الحروف على الرسم وقيمها في أعمدة (الخطوتان {nm("5")} و{nm("11")} على '
                        f'{nm("#610")}).</p>'),
               drawing=draw["C"],
               brief=(f'جدول اللوحة {v.show("C.cols")} أعمدة، عرضه {v.show("C.width")} مم: العلامة، والنوع والقطر، '
                      f'والعدد في الخازوق، والطول، والرسم وعليه القيم بدل الحروف، والملخص كما في {nm("A")}. يعدل عن '
                      f'اختيارك الحروف على الرسم وقيمها في أعمدة.')),
    ]
    tail = (f'<h2>المصادر</h2><ul>'
            f'<li>إجابتك على {nm("#788")} يوم {nm("2026-12-23")} (التعليق {nm("7968574539")}).</li>'
            f'<li>{nm("#610")}: الخطوة {nm("4")} يوم {nm("2026-12-17")} (التعليق {nm("7799089586")}): أعمدة جدول '
            f'اللوحة، وجدول الكتلة حسب القطر، والكتلة بخانة عشرية والمجاميع من المطبوع. والخطوة {nm("5")}، والخطوة '
            f'{nm("11")} يوم {nm("2026-12-18")}: الرسم وحروفه.</li>'
            f'<li>{nm("BS 8666:2020")}، نسخة المالك: البند {nm("5.3")}، والشكل {nm("1")}.</li>'
            f'<li>الكود على {nm("main " + MAIN)}: أعمدة {nm("BbsSchedule.cs")}، وجدولا {nm("BbsMasses.cs")} '
            f'(حسب القطر، وحسب النوع وفيه كتلة الخازوق)، مع {nm("patch2020.py")} ({nm("#1555")}).</li>'
            f'<li>المراجعة {nm("1")} من هذه الصفحة: أين يكون الجدول المطابق.</li></ul>')
    q = f"ماذا يحمل جدولا لوحة {nm('A1')}؟"
    return title, lead, context, [("sheet-tables", q, options)], tail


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

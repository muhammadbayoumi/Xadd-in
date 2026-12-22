"""#788's question: where the bar schedule that conforms to BS 8666 lives.

    python -P build.py --model model.py --work runs --out index.html > question.json

The model is main's own C# code, run through #1513's case harness on an exported copy of main 36195a5f carrying
patch2020.py (BS 8666:2020, the owner's default on #1555): runs/out-y2020 holds the facts of every case and CS-09's
sheet C. model.py reads them back. The form drawn is BS 8666:2020 Figure 1, its widths and heights read from the
owner's copy. The machinery is #1555's page's; every number shown is checked.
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
    v.put("k.fig1", len(FIG1)); v.put("k.excel", len(EXCEL)); v.put("A.sheets", len(sheets)); v.put("A.rows", n)
    v.put("B.sheets", len(sheets)); v.put("C.sheets", len(sheets))
    word = lambda s: s.split("|")[0].split()[0].rstrip(".*†").title()
    have = {word(e) for e in EXCEL}
    missing = [c.split("|")[0].rstrip("*") for c, _ in FIG1 if SAME.get(word(c), word(c)) not in have]
    if missing != ["D", "E", "F", "R", "REV"]:
        raise BuildError(f"the columns BbsSchedule lacks are {missing}, not the five the page names")
    v.put("k.missing", len(missing))

    notes = m.notes(work, RUN, cid, mark)
    grade = [n for n in notes if "STEEL GRADE" in n]
    if len(grade) != 1:
        raise BuildError(f"{cid} {mark}'s notes do not name one steel letter: {grade}")
    letter = grade[0].split(":")[0].strip()
    rows = []
    for i, b in enumerate(t["bars"]):
        key = f"A.r{i}"
        v.put(f"{key}.mbrs", b["piles"]); v.put(f"{key}.each", b["per_pile"]); v.put(f"{key}.total", b["total"])
        v.put(f"{key}.len", b["length"]); v.put(f"{key}.kg", b["kg_total"])
        row = {1: nm_svg(b["mark"].split("-")[-1]), 2: nm_svg(f"{letter}{b['bar']}"),
               3: v.show(f"{key}.mbrs", tag="tspan"), 4: v.show(f"{key}.each", tag="tspan"),
               5: v.show(f"{key}.total", tag="tspan"), 6: v.show(f"{key}.len", tag="tspan"),
               7: nm_svg(b["shape"]), 15: v.show(f"{key}.kg", tag="tspan")}
        for col, dim, digits in ((8, "a", 0), (9, "b", 0), (10, "c", 2)):
            if b.get(dim) is not None:
                v.put(f"{key}.{dim}", b[dim])
                row[col] = v.show(f"{key}.{dim}", digits, tag="tspan")
        rows.append(row)
    v.put("A.kg", sum(b["kg_total"] for b in t["bars"])); v.put("A.marks", len(t["bars"]))
    v.put("k.marks", len(t["bars"]))
    # The page total is the weight column's own sum, as a reader adds it up.
    v.put("A.page", sum(round(b["kg_total"]) for b in t["bars"]))
    if "THIS SCHEDULE COMPLIES WITH BS 8666:2020." not in notes or not any(
            n.startswith("CUT LENGTHS ARE ROUNDED UP TO A MULTIPLE OF 25 mm") for n in notes):
        raise BuildError(f"{cid} {mark}'s sheet does not state conformity and the 25 mm rounding (#1556): {notes}")
    foot = (v.show("A.page", tag="tspan"),
            [nm_svg("THIS SCHEDULE CONFORMS TO BS 8666:2020"),
             nm_svg("* SPECIFIED IN MULTIPLES OF 5 mm    † SPECIFIED IN MULTIPLES OF 25 mm")])
    member = f"PILE TYPE {mark}"

    img = work / "img"
    img.mkdir(exist_ok=True)
    pdf = work / f"out-{RUN}" / cid / f"{cid}-{mark}.pdf"
    m.picture(pdf, img / f"sheet-{cid}-{mark}.png", 40)
    sheet = _png(img / f"sheet-{cid}-{mark}.png")

    title = f"المشكلة {nm('4')} · {nm('#788')}: أين يكون جدول تفريد الحديد (BBS) المطابق للمعيار؟"
    lead = (f"المعيار {nm('BS 8666:2020')} يضع للجدول الورقي حدًّا في الحجم: ورقة واحدة أو أكثر، كل ورقة ليست أكبر كثيرًا "
            f"من {nm('A4')} (البند {nm('5.3')})، بأعمدة الشكل {nm('1')} وترتيبها، ومرجع للجدول في ركنه الأعلى الأيمن، "
            f"وعبارة المطابقة عليه (البند {nm('5.1')}). وخطة {nm('#788')}، من إجاباتك يوم {nm('2026-12-18')}، تضع "
            f"الجدول على لوحة {nm('A1')} (اللوحة {nm('2')}، أو {nm('3')} إن لم يتسع)، ومعه أشكال الأسياخ.")
    context = (
        f'<h2>أين المشكلة</h2>'
        f'<p>لوحة {nm("A1")} أكبر من {nm("A4")} بثماني مرات في المساحة، فالجدول عليها لا يحقق البند {nm("5.3")} حتى '
        f'لو أخذ أعمدة الشكل {nm("1")}. واليوم: لوحات RebarX ({v.show("k.sheets")} لوحة في الحالات) ليس عليها جدول '
        f'بعد، لكن الملاحظة {nm("2")} تقول إنها تطابق المعيار. وجدول RebarX في Excel فيه {v.show("k.excel")} عمودًا من '
        f'أعمدة الشكل {nm("1")} الـ{v.show("k.fig1")}، ينقصه {v.show("k.missing")}: {nm("D")} و{nm("E")} و{nm("F")} '
        f'و{nm("R")} وعمود المراجعة {nm("REV")}، وليس فيه رأس الشكل ولا ذيله ولا مرجع الجدول.</p>'
        f'{sizes_svg()}'
        f'<p>وأكبر نوع في الحالات فيه {v.show("k.most")} أسياخ مرقّمة، وورقة {nm("A4")} بالشكل {nm("1")} تتسع لـ'
        f'{v.show("k.rows")} سطرًا، فجدول كل نوع ورقة {nm("A4")} واحدة.</p>')

    options = [
        Option("A", f"الجدول المطابق على ورق {nm('A4')} بالشكل {nm('1')}، ولوحة {nm('A1')} تحيل إليه",
               outcome=(f'<p>جدول RebarX (ملف Excel) يأخذ الشكل {nm("1")} كاملًا: أعمدته الـ{v.show("k.fig1")} '
                        f'بترتيبها، ورأسه، ومرجع الجدول في الركن الأعلى الأيمن، وذيله بعبارة المطابقة (حسب خانة '
                        f'{nm("#1556")}) ومجموع الوزن، ويُطبع على ورق {nm("A4")}: ورقة واحدة لكل نوع، لأن أكبر نوع '
                        f'يتسع في {v.show("A.rows")} سطرًا. فهو الجدول الإلكتروني (البند {nm("5.4")}) والورقي (البند '
                        f'{nm("5.3")}) معًا. ولوحة {nm("A1")} تحتفظ بجدولك مع أشكال الأسياخ للقراءة في الموقع، '
                        f'وتذكر مرجع جدول {nm("A4")}، ولا تدّعي هي المطابقة. في الرسم: جدول {nm("CS-09")} النوع '
                        f'{nm("C")}، {v.show("A.marks")} أسياخ، وزنها {v.show("A.kg", 1)} كجم.</p>'),
               drawing=a4_svg(v, rows, member, foot),
               recommended=True,
               reason=(f'البند {nm("5.3")} يحدد الورقة بما لا يزيد كثيرًا عن {nm("A4")}، ويُلزم بترتيب أعمدة الشكل '
                       f'{nm("1")}، والبند {nm("5.1")} يضع عبارة المطابقة على الجدول. وجدول Excel موجود اليوم، '
                       f'فيكفي أن يأخذ الشكل {nm("1")} ويُطبع على {nm("A4")}، دون مستند جديد. وأشكال الأسياخ التي '
                       f'اخترتها تبقى على لوحة {nm("A1")}، فلا يتغير ترتيب الشكل {nm("1")} في الجدول المطابق. أما أن '
                       f'يكون Excel هو الجدول المطابق، وأن تبقى نسخة {nm("A1")} للقراءة، فرأي الجلسة.'),
               source=(f'{nm("BS 8666:2020")}: البند {nm("5.1")}، والبند {nm("5.3")}، والبند {nm("5.4")}، والشكل '
                       f'{nm("1")}. وخطتك على {nm("#788")} ({nm("2026-12-18")}).'),
               brief=(f'جدول Excel يأخذ الشكل {nm("1")} كاملًا ({v.show("A.sheets")} نوعًا، ورقة {nm("A4")} واحدة '
                      f'لكل نوع، حتى {v.show("A.rows")} سطرًا) بمرجعه وعبارة المطابقة، ولوحة {nm("A1")} تحتفظ بجدولك '
                      f'مع أشكال الأسياخ للقراءة وتحيل إليه دون أن تدّعي المطابقة.')),
        Option("B", f"الجدول على لوحة {nm('A1')} وحدها، وتقول إنها تطابق",
               outcome=(f'<p>كما في خطة {nm("#788")}: الجدول على لوحة {nm("A1")} مع أشكال الأسياخ، والملاحظة '
                        f'{nm("2")} تقول إن الجدول يطابق المعيار، على {v.show("B.sheets")} لوحة. لكن اللوحة أكبر '
                        f'كثيرًا من {nm("A4")}، فهذا خروج على البند {nm("5.3")} مع ادعاء المطابقة.</p>'),
               drawing=crop(sheet, f'لوحة {nm("CS-09")} النوع {nm("C")} اليوم ({nm("A1")})، والجدول يُضاف إليها', "mid"),
               brief=(f'الجدول على لوحة {nm("A1")} فقط وتقول إنه يطابق ({v.show("B.sheets")} لوحة)، مع أن البند '
                      f'{nm("5.3")} يحدد الورقة بحجم {nm("A4")} تقريبًا.')),
        Option("C", f"الجدول على لوحة {nm('A1')} وحدها، ولا تدّعي المطابقة",
               outcome=(f'<p>الجدول على لوحة {nm("A1")} مع أشكال الأسياخ، والملاحظة {nm("2")} تقول فقط إن رموز '
                        f'الأشكال وحرف الحديد من المعيار (مثل خيار {nm("A")} في {nm("#1556")})، على '
                        f'{v.show("C.sheets")} لوحة. صادقة، لكن لا جدول مطابقًا للمعيار في أي مكان.</p>'),
               drawing=crop(sheet, f'لوحة {nm("CS-09")} النوع {nm("C")} اليوم ({nm("A1")})، والجدول يُضاف إليها', "mid"),
               brief=(f'الجدول على لوحة {nm("A1")} فقط، والملاحظة {nm("2")} لا تدّعي المطابقة ({v.show("C.sheets")} '
                      f'لوحة)، فلا يوجد جدول مطابق في أي مكان.')),
    ]
    tail = (f'<h2>المصادر</h2><ul>'
            f'<li>{nm("BS 8666:2020")}، نسخة المالك (قُرئت بالتعرّف الضوئي، والشكل {nm("1")} من صورة صفحته): البند '
            f'{nm("5.1")} (عبارة المطابقة)، والبند {nm("5.3")} (الجدول الورقي: ورقة ليست أكبر كثيرًا من {nm("A4")}، '
            f'وترتيب الأعمدة، ومرجع الجدول)، والبند {nm("5.4")} (الجدول الإلكتروني)، والشكل {nm("1")} (أعمدته '
            f'وعرضها ورأسه وذيله، قُرئ من صورة صفحته).</li>'
            f'<li>{nm("#788")}: خطتك يوم {nm("2026-12-18")}، اللوحة {nm("2")} ثم {nm("3")}، وأشكال الأسياخ ضمن '
            f'الجدول.</li>'
            f'<li>الكود: أعمدة {nm("BbsSchedule.cs")} على {nm("main " + MAIN)}، وملاحظات اللوحة من '
            f'{nm("SheetNotes")} مع {nm("patch2020.py")} (افتراض {nm("#1555")}).</li>'
            f'<li>السجل: تعليق مراجعة الأعراف على {nm("#788")}، ومراجعة الحالات {nm("#1513")}.</li></ul>')
    q = f"أين يكون جدول تفريد الحديد المطابق للمعيار؟"
    return title, lead, context, [("schedule", q, options)], tail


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

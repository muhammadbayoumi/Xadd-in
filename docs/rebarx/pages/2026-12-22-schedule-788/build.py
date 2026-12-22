"""#788's question, rev 4: the A1 sheet's table with A, B and C in the symbol column, and the open point again.

    python -P build.py --model model.py --work runs --out index.html > question.json

The model is main's own C# code, run through #1513's case harness on an exported copy of main 36195a5f carrying
patch2020.py (BS 8666:2020, the owner's default on #1555): runs/out-y2020 holds the facts of every case and CS-09's
sheet C. model.py reads them back. The A1 table follows the owner's answers on #610 (steps 2, 4 and 11) and on #788
(revs 1 to 3). The machinery is #1555's page's; every number shown is checked. Rev 1 was built by this file at
19c3a0db, rev 2 at 4b965795 and rev 3 at 52b4c983.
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


# ---- rev 3: the A1 sheet's table after the owner's four changes of 2026-12-23 -----------------------------------------

OWNER = ("الاختيار A مع بعض التعديلات  A,B,C تبقى مع Symbol اضافة عمود Remark كصف اخير ، اضافة وزن السيخ ووزن الاسياخ  "
         "انا الجدول المجمع يجب عرض يساوى عرض الجدول التفصيلى")      # #788, comment 7969246750, word for word
OWNER3 = "A B,C  تبقى قيم فى عمود symbol ليست اعمدة منفصلة"     # #788, comment 7969398334, word for word
# The owner's message after rev 3, word for word: «ايضا عرض الجدول المختصر لا تكون الاعمدة بالتساوى بل عمود الاول من
# الشمال هو الاعرض وباقى الاعمدة بالتساوى». The summary's first column is twice each other one: the session's own.
REVISIONS = ('<nav class="revs" aria-label="المراجعات"><cite>المراجعة 4 · 2026-12-23 · القيم في عمود الرمز</cite>'
             '<a href="rev-3.html"><cite>المراجعة 3 · 2026-12-23 · جدول اللوحة بعد تعديلاتك</cite></a>'
             '<a href="rev-2.html"><cite>المراجعة 2 · 2026-12-23 · جدولا لوحة A1</cite></a>'
             '<a href="rev-1.html"><cite>المراجعة 1 · 2026-12-22 · أين يكون الجدول المطابق</cite></a></nav>')
# The A1 sheet's table: text 3.5 mm and titles 5 mm (#610 step 2, Q1), the bar sketched in its row after the shape code
# (#610 step 11) with A, B and C's values written on it (the owner, rev 3), two masses and a Remark last (rev 2). Each column: its heading,
# a line per group of words, and its width in mm, the session's own.
A1_COLS = {
    "mark": ("BAR|MARK", 16), "size": ("TYPE|AND|SIZE", 14), "each": ("NO. IN|EACH", 15), "total": ("TOTAL|NO.", 15),
    "len": ("LENGTH|mm", 18), "code": ("SHAPE|CODE", 15), "drawn": ("SHAPE AND ITS|DIMENSIONS", 62),
    "kg1": ("MASS OF|ONE BAR|kg", 19), "kgp": ("BARS' MASS|IN EACH|kg", 22), "kg": ("BARS' MASS|TOTAL|kg", 22),
    "remark": ("REMARK", 30),
}
A1_SETS = {   # each option's columns, in Figure 1's order, the Remark last
    "A": ["mark", "size", "each", "len", "code", "drawn", "kg1", "kgp", "remark"],
    "B": ["mark", "size", "each", "total", "len", "code", "drawn", "kg1", "kg", "remark"],
}
DIGITS = {"c": 2, "kg1": 2, "kgp": 1, "kg": 1}       # one bar's mass to 0.01 kg; the bars' to 0.1 kg (#610 step 4, Q4)
A1_TITLE, A1_HEAD, A1_ROW, A1_S = 9, 15, 12, 2.4     # mm, mm, mm, and px a mm in the drawing
A1_W = max(sum(A1_COLS[c][1] for c in cols) for cols in A1_SETS.values()) + 6     # one width for both, so they compare


def marks(v: Values, b: dict, k: str) -> dict:
    """What a bar's sketch writes at each dimension: its value, in the symbol column (the owner, rev 3). Shape 75's B is
    its lap (pile_model.py: L = pi (A - d) + B)."""
    show = lambda d, digits=0: v.show(f"{k}.{d}", digits, tag="tspan")
    if b["shape"] == "77":
        return {"a": "Ø" + show("a"), "b": "@" + show("b"), "c": show("c", 2) + " T"}
    if b["shape"] == "75":
        return {"a": "Ø" + show("a"), "b": "LAP " + show("b")}
    return {"a": show("a")}


def sketch(code: str, x: float, y: float, w: float, h: float, P, marks: dict) -> list[str]:
    """A small sketch of a bar of shape `code`, not to scale, in the cell at (x, y), w by h mm, its dimensions written
    on it as `marks` gives them (#610 step 11; the owner, rev 3)."""
    cy = y + h / 2

    def text(tx, ty, body, anchor):
        return f'<text class="dim" x="{P(tx)}" y="{P(ty)}" text-anchor="{anchor}">{body}</text>'

    if code == "00":
        return [f'<line class="bar" x1="{P(x + 5)}" y1="{P(cy + 2.2)}" x2="{P(x + w - 5)}" y2="{P(cy + 2.2)}"/>',
                text(x + w / 2, cy - 0.4, marks["a"], "middle")]
    if code == "77":
        left, right = x + 19, x + 37
        turns, top, foot = 4, cy - 3.6, cy + 3.6
        pitch = (right - left) / turns
        points = [(left, foot)]
        for i in range(turns):
            points += [(left + (i + 0.5) * pitch, top), (left + (i + 1) * pitch, foot)]
        return [f'<polyline class="bar" points="{" ".join(f"{P(px)},{P(py)}" for px, py in points)}"/>',
                text(left - 1.5, cy + 1.3, marks["a"], "end"),
                text(right + 1.5, cy - 1.1, marks["b"], "start"), text(right + 1.5, cy + 3.7, marks["c"], "start")]
    if code == "75":
        cx, cc, r = x + w / 2 - 4, cy + 0.4, 3.6
        return [f'<circle class="bar" cx="{P(cx)}" cy="{P(cc)}" r="{P(r)}"/>',
                f'<line class="bar" x1="{P(cx - 0.5)}" y1="{P(cc - r - 0.9)}" x2="{P(cx + 3.5)}" y2="{P(cc - r - 0.9)}"/>',
                text(cx - r - 1.5, cy + 1.6, marks["a"], "end"), text(cx + r + 1.5, cy + 1.6, marks["b"], "start")]
    raise BuildError(f"no sketch for shape {code}")


def a1_svg(v: Values, t: dict, steel: str, opt: str, title: str, notes: list[str], summary: tuple) -> str:
    """Option `opt`'s A1 table and its summary as they would print: to scale, A1_S px a mm, text 3.5 mm. The summary is
    exactly as wide as the table (the owner, rev 2), its sizes across and its masses in rows, its first column the
    widest and the others equal (the owner, after rev 3)."""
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
            if c == "drawn":
                out += sketch(b["shape"], xa, y, xb - xa, A1_ROW, P, marks(v, b, k))
                continue
            if c == "remark":
                continue                # the Remark column is empty until the code or the engineer writes in it
            cell = {"mark": nm_svg(b["mark"]), "size": nm_svg(f"{steel}{b['bar']}"), "code": nm_svg(b["shape"])}.get(c)
            if cell is None:
                if f"{k}.{c}" not in v:
                    continue            # a dimension the bar's shape does not have
                cell = v.show(f"{k}.{c}", DIGITS.get(c, 0), tag="tspan")
            out.append(f'<text x="{P((xa + xb) / 2)}" y="{P(base)}" text-anchor="middle">{cell}</text>')
    y = bottom + 5
    for line in notes:
        out.append(f'<text x="{P(x0)}" y="{P(y)}">{line}</text>')
        y += 4.6
    # The summary: its title, a heading row of sizes, then a row a line, every mass right-aligned in its column.
    head, labels, lines = summary
    y += 4
    out.append(f'<text class="title" x="{P(x0)}" y="{P(y)}">{head}</text>')
    y += 2
    rh = 6.5
    share = (right - x0) / (len(labels) + 2)
    first = 2 * share
    sx = [x0, x0 + first] + [x0 + first + share * (j + 1) for j in range(len(labels))]
    height_rows = rh * (len(lines) + 1)
    out.append(f'<rect class="outline" x="{P(x0)}" y="{P(y)}" width="{P(right - x0)}" height="{P(height_rows)}"/>')
    out += [f'<line class="grid" x1="{P(x)}" y1="{P(y)}" x2="{P(x)}" y2="{P(y + height_rows)}"/>' for x in sx[1:-1]]
    out += [f'<line class="grid" x1="{P(x0)}" y1="{P(y + rh * j)}" x2="{P(right)}" y2="{P(y + rh * j)}"/>'
            for j in range(1, len(lines) + 1)]
    out.append(f'<text class="head" x="{P(x0 + 1.5)}" y="{P(y + 4.4)}">{nm_svg("TYPE AND SIZE")}</text>')
    for label, xa, xb in zip(labels, sx[1:], sx[2:]):
        out.append(f'<text class="head" x="{P((xa + xb) / 2)}" y="{P(y + 4.4)}" text-anchor="middle">{label}</text>')
    for j, (label, values) in enumerate(lines, start=1):
        yy = y + rh * j
        out.append(f'<text x="{P(x0 + 1.5)}" y="{P(yy + 4.6)}">{label}</text>')
        for value, xb in zip(values, sx[2:]):
            out.append(f'<text x="{P(xb - 2)}" y="{P(yy + 4.6)}" text-anchor="end">{value}</text>')
    height = y + height_rows + 2
    return (f'<svg class="a1" viewBox="0 0 {P(A1_W)} {P(height)}" role="img" aria-label="a1-tables-{opt}">'
            f'<rect class="paper" x="0" y="0" width="{P(A1_W)}" height="{P(height)}"/>{"".join(out)}</svg>')


def question(model_path: pathlib.Path, v: Values, work: pathlib.Path):
    m = load(model_path)
    f = m.facts(work, RUN)
    cid, mark = SHOW
    case = next(c for c in f["cases"] if c["id"] == cid)
    t = next(t for t in case["types"] if t["mark"] == mark)
    notes = m.notes(work, RUN, cid, mark)
    grade = [n for n in notes if "STEEL GRADE" in n]
    if len(grade) != 1:
        raise BuildError(f"{cid} {mark}'s notes do not name one steel letter: {grade}")
    steel = grade[0].split(":")[0].strip()
    piles = {b["piles"] for b in t["bars"]}
    if len(piles) != 1:
        raise BuildError(f"{cid} {mark}'s bars are not all in the same number of piles: {piles}")
    piles = next(iter(piles))
    for b in t["bars"]:
        if b["shape"] not in ("00", "77", "75"):
            raise BuildError(f"{b['mark']} has shape {b['shape']}, which the page does not sketch")

    # Each row's numbers. One bar's mass and the bars' mass in one pile both come from the mass the model gives the
    # mark (kg_total), so they agree with the A4 schedule's Weight to the gram.
    gap1, gap_a, gap_b = 0.0, 0.0, 0.0
    for i, b in enumerate(t["bars"]):
        k = f"r{i}"
        one, per_pile = b["kg_total"] / b["total"], b["kg_total"] / piles
        v.put(f"{k}.each", b["per_pile"]); v.put(f"{k}.total", b["total"]); v.put(f"{k}.len", b["length"])
        v.put(f"{k}.kg", b["kg_total"]); v.put(f"{k}.kg1", one); v.put(f"{k}.kgp", per_pile)
        for dim in ("a", "b", "c"):
            if b.get(dim) is not None:
                v.put(f"{k}.{dim}", b[dim])
        # How far a reader's product, one bar's printed mass times the row's count, falls from the printed bars' mass.
        gap1 = max(gap1, abs(b["per_pile"] * round(one, 1) - round(per_pile, 1)))
        gap_a = max(gap_a, abs(b["per_pile"] * round(one, 2) - round(per_pile, 1)))
        gap_b = max(gap_b, abs(b["total"] * round(one, 2) - round(b["kg_total"], 1)))
    v.put("k.gap1", round(gap1, 2)); v.put("A.gap", round(gap_a, 2)); v.put("B.gap", round(gap_b, 2))
    # The summary: every mass the sum of the rows as printed, to 0.1 kg (#610 step 4, Q4), for one pile and for all.
    sizes = sorted({b["bar"] for b in t["bars"]})
    for s in sizes:
        v.put(f"P.{s}", sum(round(b["kg_total"] / piles, 1) for b in t["bars"] if b["bar"] == s))
        v.put(f"S.{s}", sum(round(b["kg_total"], 1) for b in t["bars"] if b["bar"] == s))
    v.put("P.total", sum(v.get(f"P.{s}") for s in sizes)); v.put("S.total", sum(v.get(f"S.{s}") for s in sizes))
    v.put("S.piles", piles)
    for o, cols in A1_SETS.items():
        v.put(f"{o}.cols", len(cols)); v.put(f"{o}.width", sum(A1_COLS[c][1] for c in cols))

    member = f"PILE TYPE {mark}"
    labels = [nm_svg(f"{steel}{s}") for s in sizes] + [nm_svg("TOTAL")]
    summary = (nm_svg("SUMMARY"), labels, [
        (nm_svg("PER PILE, kg"), [v.show(f"P.{s}", 1, tag="tspan") for s in sizes] + [v.show("P.total", 1, tag="tspan")]),
        (v.show("S.piles", tag="tspan") + nm_svg(" PILES, kg"),
         [v.show(f"S.{s}", 1, tag="tspan") for s in sizes] + [v.show("S.total", 1, tag="tspan")])])
    named = nm_svg(f"BAR SCHEDULE · {member} · ") + v.show("S.piles", tag="tspan") + nm_svg(" PILES")
    notes_drawn = [nm_svg("LENGTHS AND DIMENSIONS IN mm; MASSES IN kg."),
                   nm_svg("Ø OUTSIDE DIAMETER, @ PITCH (SHAPE 77), T TURNS (SHAPE 77), LAP (SHAPE 75)."),
                   nm_svg("FOR CUTTING AND BENDING: THE A4 SCHEDULE, SCHEDULE REF.")]
    draw = {o: a1_svg(v, t, steel, o, named, notes_drawn, summary) for o in A1_SETS}

    title = f"المشكلة {nm('4')} · {nm('#788')}، المراجعة {nm('4')}: القيم في عمود الرمز، ووزن الأسياخ"
    lead = (f"اخترت في المراجعة {nm('2')} الخيار {nm('A')} مع تعديلات: {nm('«' + OWNER + '»')}، وصحّحت في المراجعة "
            f"{nm('3')} قراءتي لأولها: {nm('«' + OWNER3 + '»')}. هذه المراجعة ترسم الجدول بعد التصحيح، لـ{nm('CS-09')} "
            f"النوع {nm('C')}، وتسأل مرة أخرى عن «وزن الأسياخ»: إجابتك لم تختر بين الخيارين، وقرأت «{nm('A')}» في "
            f"أولها حرف البعد، لا الخيار.")
    context = (
        f'{REVISIONS}'
        f'<h2>تعديلاتك كما قرأتها</h2><ol>'
        f'<li>«{nm("A,B,C")} تبقى مع {nm("Symbol")}»، وصحّحتها في المراجعة {nm("3")}: قيم {nm("A")} و{nm("B")} '
        f'و{nm("C")} تُكتب في عمود الرمز على رسم السيخ، لا في أعمدة منفصلة، كما رسمها الخيار {nm("C")} في المراجعة '
        f'{nm("2")}: القطر الخارجي {nm("Ø")}، والخطوة {nm("@")}، واللفات {nm("T")}، والوصلة {nm("LAP")}.</li>'
        f'<li>«عمود {nm("Remark")}»: عمود ملاحظات في آخر الجدول، فارغ حتى يكتب فيه الكود أو المهندس.</li>'
        f'<li>«وزن السيخ ووزن الأسياخ»: عمودان قبل الملاحظات. كتلة السيخ الواحد بخانتين عشريتين، لأن العدد يضربها: '
        f'بخانة واحدة يبعد حاصل الضرب عن وزن الأسياخ المطبوع حتى {v.show("k.gap1", 1)} كجم في هذا النوع. ووزن '
        f'الأسياخ بخانة واحدة، كما اخترت ({nm("#610")}، الخطوة {nm("4")}، السؤال {nm("4")}).</li>'
        f'<li>«الجدول المجمع عرضه يساوي عرض التفصيلي»: الملخص بعرض الجدول تمامًا، والأقطار أعمدة فيه، بسطرين: '
        f'للخازوق الواحد، ولكل الخوازيق ({v.show("S.piles")})، وكل مجموع فيه جمع المطبوع. وكما طلبت بعد المراجعة '
        f'{nm("3")}: العمود الأول من اليسار أعرض أعمدته، وباقي الأعمدة متساوية. وأن يكون ضعف كل عمود بعده رأي '
        f'الجلسة.</li></ol>'
        f'<p>ويبقى سؤال واحد: «وزن الأسياخ» لأسياخ العلامة في الخازوق الواحد، أم في كل الخوازيق؟ الرسمان بمقياس '
        f'واحد، والنص {nm("3.5")} مم.</p>')

    options = [
        Option("A", f"لأسياخ الخازوق الواحد، {v.show('A.cols')} أعمدة",
               outcome=(f'<p>وزن الأسياخ = كتلة السيخ × العدد في الخازوق، فيُقرأ من سطره: {v.show("A.cols")} أعمدة '
                        f'عرضها {v.show("A.width")} مم، والملخص بالعرض نفسه. مجموع العمود كتلة الخازوق الواحد في '
                        f'الملخص، {v.show("P.total", 1)} كجم، وهي كتلة قفص واحد. وأبعد ما يكون حاصل الضرب عن المطبوع '
                        f'{v.show("A.gap", 1)} كجم. ووزن كل الخوازيق في جدول {nm("A4")} وفي سطر الملخص الثاني، '
                        f'{v.show("S.total", 1)} كجم.</p>'),
               drawing=draw["A"],
               recommended=True,
               reason=(f'جدول اللوحة يعدّ الأسياخ في الخازوق الواحد، والتركيب في الموقع قفص بعد قفص، فوزن أسياخ القفص '
                       f'يُقرأ من سطره ومجموعه كتلة القفص. ولا يعود العدد الكلي، فيبقى الجدول مختصرًا كما طلبت في '
                       f'المراجعة {nm("1")}، ووزن كل الخوازيق في جدول {nm("A4")}. وأن يكون الوزن للقفص رأي الجلسة.'),
               source=(f'إجاباتك على {nm("#788")} يوم {nm("2026-12-23")}، و{nm("#610")} الخطوة {nm("4")}، السؤال '
                       f'{nm("4")}: الكتلة بخانة عشرية واحدة، والمجموع جمع المطبوع.'),
               brief=(f'وزن الأسياخ للخازوق الواحد: كتلة السيخ × العدد في الخازوق. الجدول {v.show("A.cols")} أعمدة، '
                      f'عرضه {v.show("A.width")} مم، ومجموع العمود كتلة الخازوق {v.show("P.total", 1)} كجم. وحاصل '
                      f'الضرب يبعد عن المطبوع {v.show("A.gap", 1)} كجم على الأكثر.')),
        Option("B", f"لأسياخ العلامة في كل الخوازيق، {v.show('B.cols')} أعمدة",
               outcome=(f'<p>وزن الأسياخ هو وزن جدول {nm("A4")} للعلامة نفسها، وليُقرأ من سطره يعود العدد الكلي: '
                        f'{v.show("B.cols")} أعمدة عرضها {v.show("B.width")} مم. مجموع العمود سطر الملخص الثاني، '
                        f'{v.show("S.total", 1)} كجم. لكن حاصل ضرب السيخ × العدد الكلي يبعد عن المطبوع حتى '
                        f'{v.show("B.gap", 1)} كجم، لأن العدد أكبر.</p>'),
               drawing=draw["B"],
               brief=(f'وزن الأسياخ لكل الخوازيق، كوزن جدول {nm("A4")}، ويعود العدد الكلي: {v.show("B.cols")} أعمدة، '
                      f'عرضه {v.show("B.width")} مم، ومجموع العمود {v.show("S.total", 1)} كجم. وحاصل الضرب يبعد عن '
                      f'المطبوع حتى {v.show("B.gap", 1)} كجم.')),
    ]
    tail = (f'<h2>المصادر</h2><ul>'
            f'<li>إجاباتك على {nm("#788")} يوم {nm("2026-12-23")}: التعليقات {nm("7968574539")} و{nm("7969246750")} و{nm("7969398334")}.</li>'
            f'<li>{nm("#610")}: الخطوة {nm("4")} (التعليق {nm("7799089586")}): الكتلة بخانة عشرية والمجاميع من المطبوع. '
            f'والخطوة {nm("11")}: الرسم في سطره وحروفه.</li>'
            f'<li>الكود على {nm("main " + MAIN)}: {nm("BbsSchedule.cs")} و{nm("BbsMasses.cs")}، مع {nm("patch2020.py")} '
            f'({nm("#1555")}).</li>'
            f'<li>المراجعات {nm("1")} و{nm("2")} و{nm("3")} من هذه الصفحة.</li></ul>')
    q = f"«وزن الأسياخ» في جدول لوحة {nm('A1')}: للخازوق الواحد أم لكل الخوازيق؟"
    return title, lead, context, [("bars-mass", q, options)], tail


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

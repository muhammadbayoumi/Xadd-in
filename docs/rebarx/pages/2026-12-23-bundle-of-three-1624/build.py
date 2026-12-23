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


# ---- QUESTION: #1624's follow-up, a bundle of three whose second and third bars a zone adds -------------------
# The owner chose #1624's A on 2026-12-23. Its fallback, the rank's grid, can lap the third bar beside a second bar that
# was cut plainly. Every number is the model's, tools/rebarx/pile_model.py, with each option's rule made in memory: C is
# #1624's A as worded; A gives the third bar the longest first bar that clears; B puts the place back on the grid.

LANG, DIR = "ar", "rtl"
WORDS = {
    "recommended": "موصى به",
    "own": "توصية الجلسة نفسها: مفيش مصدر بيحسمها.",
    "section": "القسم {letter} في الصفحة.",
}
COUNT, BAR, PER = 13, 32.0, 3
BELOW, CAGE, PAIRS = 20900.0, 24900.0, 4000.0
POSITIONS = [6700.0, 4900.0, 8400.0]                   # the first is drawn: the closest laps of the sweep
SWEEP = [1000.0 + 100.0 * k for k in range(191)]       # 13 then 13x3 from x
SWEEP2 = [1000.0 + 100.0 * k for k in range(151)]      # 13, 13x2 from x, 13x3 from x + 4,000

HELPERS = '''MODE = "@"
FORCED = set()


class Again(Exception):
    pass


def laps_of(a, b, stock, lap, first):
    return [top for top, _ in stock_pieces(a, b, stock, lap, first)[1:]]


def clear(mine, theirs, stagger):
    return all(abs(x - y) >= stagger - TOL for x in mine for y in theirs)


def choose_first(a, b, anchor, rank, stock, k, d, stagger, step, chains, place):
    grid = first_piece(a, b, anchor, rank, stock, k * d, stagger, step)
    if grid is None or place in FORCED:
        return grid
    lap = k * d
    theirs = [t for chain in chains for a2, b2, d2, p2, f2 in chain if p2 == place
              for t in laps_of(a2, b2, stock, k * d2, f2)]
    if clear(laps_of(a, b, stock, lap, None), theirs, stagger):
        return None
    if MODE == "C" or clear(laps_of(a, b, stock, lap, grid), theirs, stagger):
        return grid
    if MODE == "B":
        FORCED.add(place)
        raise Again()
    first = float(floor_mm(stock - step, step))
    while first > lap:
        if clear(laps_of(a, b, stock, lap, first), theirs, stagger):
            return first
        first -= step
    raise ValueError("no first bar clears")


def runs(*args, **kw):
    FORCED.clear()
    while True:
        try:
            return runs_once(*args, **kw)
        except Again:
            pass


def bundle_of(z):'''


def edits(mode):
    return [("def bundle_of(z):", HELPERS.replace("@", mode)),
            ("def runs(zones, cage, s, stock=None, step=1):", "def runs_once(zones, cage, s, stock=None, step=1):"),
            ("first = first_piece(a, b, anchor, rank, stock, k * d, stagger * (k * d), step)",
             "first = choose_first(a, b, anchor, rank, stock, k, d, stagger * (k * d), step, chains, place)")]


def zones_at(x, kind):
    top, last = [(0.0, x, COUNT, BAR, 1)], [(BELOW, CAGE, COUNT, BAR, 1)]
    if kind == 1:
        return top + [(x, BELOW, COUNT * PER, BAR, PER)] + last
    return top + [(x, x + PAIRS, COUNT * 2, BAR, 2), (x + PAIRS, BELOW, COUNT * PER, BAR, PER)] + last


def cut_step(m, s):
    """The step the model's schedule rounds cut lengths to, before #1556 and since."""
    if "cutLengthRounding" in s:
        return m.STEPS[s["cutLengthRounding"]]
    return m.STEPS[s.get("barShapeReference") or "Bs8666Of2020"][0] if s.get("roundAsCode", True) else 1


def measure(m, xs, kind):
    """For each x: the bars of the bundle at place 0 as cut, the closest two laps of one bundle anywhere, the shortest
    first bar, and the pile's longitudinal steel and laps."""
    out = {}
    for n, x in enumerate(xs):
        case = m.bundled(m.d1000_count_drop(), zones_at(x, kind))
        result = m.schedule(case)
        wrong = [i for i in result["issues"] if i["severity"] == "Error"]
        if wrong:
            raise BuildError(f"the model refuses the page's pile: {wrong}")
        s = case["preferences"]
        stock, lap = s["stockLength"], s["lapLongitudinal"] * BAR
        zones = sorted(case["longitudinal"], key=lambda z: (z["from"], z["to"]))
        _, chains = m.runs(zones, case["types"][0]["cageLength"], s, stock, cut_step(m, s))
        at = {}
        for chain in chains:
            for a, b, d, place, first in chain:
                at.setdefault(place, []).append(m.stock_pieces(a, b, stock, lap, first))
        near = [abs(p[0] - q[0]) for bars in at.values() for i, one in enumerate(bars) for two in bars[:i]
                for p in one[1:] for q in two[1:]]
        bars = [b for b in result["types"][0]["bars"] if b["role"] == "longitudinal"]
        got = {"lap": lap, "stock": stock, "factor": m.BUNDLE_STAGGER[s["bundleLapStagger"]],
               "near": min(near) if near else -1.0, "kg": sum(b["kgEach"] * b["perPile"] for b in bars),
               "laps": sum(len(one) - 1 for bars_at in at.values() for one in bars_at),
               "clear": min(i["data"]["clear"] for i in result["issues"] if i["rule"] == "S-01"),
               "short": min(one[0][1] - one[0][0] for one in at[0])}
        for i, one in enumerate(at[0]):
            got[f"bar{i}.n"] = len(one)
            for j, (a, b) in enumerate(one):
                got.update({f"bar{i}.{j}.from": a, f"bar{i}.{j}.to": b, f"bar{i}.{j}.length": b - a})
        out.update({f"{n}.{key}": value for key, value in got.items()})
    return out


def question(model_path, v):
    got = {o: computed(model_path, edits(o), measure, POSITIONS, 1) for o in "ABC"}
    swept = {o: computed(model_path, edits(o), measure, SWEEP, 1) for o in "ABC"}
    swept2 = {o: computed(model_path, edits(o), measure, SWEEP2, 2) for o in "ABC"}
    lap, stagger = got["C"]["0.lap"], got["C"]["0.lap"] * got["C"]["0.factor"]

    def bad(d, count):
        return [n for n in range(count) if 0 <= d[f"{n}.near"] < stagger - 1e-6]

    wrong = []
    for name, d, xs in (("one", swept, SWEEP), ("two", swept2, SWEEP2)):
        hit = bad(d["C"], len(xs))
        for o in "AB":
            if bad(d[o], len(xs)):
                wrong.append(f"{name}: {o} laps within a stagger")
            strip_n = lambda q, n: {k: x for k, x in q.items() if k.startswith(f"{n}.")}
            if [n for n in range(len(xs)) if strip_n(d[o], n) != strip_n(d["C"], n)] != hit:
                wrong.append(f"{name}: {o} does not depart from C exactly where C laps too close")
        if any(d["A"][f"{n}.kg"] > d["C"][f"{n}.kg"] + 1e-6 for n in range(len(xs))):
            wrong.append(f"{name}: A is heavier than C")
        if hit != list(range(hit[0], hit[-1] + 1)):
            wrong.append(f"{name}: the positions are not one stretch")
        v.put(f"{name}.count", len(xs))
        v.put(f"C.{name}.hit", len(hit))
        v.put(f"{name}.from", xs[hit[0]])
        v.put(f"{name}.to", xs[hit[-1]])
        v.put(f"C.{name}.near", min(d["C"][f"{n}.near"] for n in hit))
        more = [d["B"][f"{n}.kg"] - d["A"][f"{n}.kg"] for n in hit]
        v.put(f"B.{name}.least", min(more))
        v.put(f"B.{name}.most", max(more))
        for o in "AB":
            v.put(f"{o}.{name}.short", min(d[o][f"{n}.short"] for n in hit))
    if swept["C"][f"{SWEEP.index(POSITIONS[0])}.near"] != v.get("C.one.near"):
        wrong.append("the drawn position is not the closest of the sweep")
    if wrong:
        raise BuildError("the model does not lay the options as the page says:\n  " + "\n  ".join(wrong))

    for o, d in got.items():
        for key, value in d.items():
            v.put(f"{o}.{key}", value)
    for key, value in got["C"].items():
        v.put(f"now.{key}", value)
    for n, x in enumerate(POSITIONS):
        v.put(f"pos.{n}", x)
        v.put(f"B.{n}.more", got["B"][f"{n}.kg"] - got["A"][f"{n}.kg"])
        v.put(f"B.{n}.morelaps", got["B"][f"{n}.laps"] - got["A"][f"{n}.laps"])
    for key, value in (("count", COUNT), ("bar", BAR), ("per", PER), ("below", BELOW), ("cage", CAGE),
                       ("stagger", stagger), ("pairs", 2), ("step", SWEEP[1] - SWEEP[0])):
        v.put(f"pile.{key}", value)

    s = v.show

    def ltr(text):
        return f'<bdi dir="ltr">{text}</bdi>'

    def cut(prefix):
        return ltr(" + ".join(s(f"{prefix}.{j}.length") for j in range(int(v.get(f"{prefix}.n")))))

    def drawing(o):
        p = f"{o}.0"
        rows, laps = [], []
        for i, title in enumerate(("السيخ الأول", "السيخ التاني", "السيخ التالت")):
            n = int(v.get(f"{p}.bar{i}.n"))
            cls = "alt" if i == 2 else "run"
            rows.append((title, [(v.get(f"{p}.bar{i}.{j}.from"), v.get(f"{p}.bar{i}.{j}.to"), cls,
                                  f"{p}.bar{i}.{j}.length", None) for j in range(n)]))
            laps += [(v.get(f"{p}.bar{i}.{j}.from"), v.get(f"{p}.bar{i}.{j - 1}.to"), (i,), "") for j in range(1, n)]
        pairs = [(abs(v.get(f"{p}.bar1.{i}.from") - v.get(f"{p}.bar2.{j}.from")), i, j)
                 for i in range(1, int(v.get(f"{p}.bar1.n"))) for j in range(1, int(v.get(f"{p}.bar2.n")))]
        gap, i, j = min(pairs)
        key = f"{o}.0.gap"
        v.put(key, gap)
        ends = sorted((v.get(f"{p}.bar1.{i}.from"), v.get(f"{p}.bar2.{j}.from")))
        return strip(v, f"الاختيار {o}", 960, (v.get(f"{p}.bar0.0.from"), CAGE), rows,
                     [f"{p}.bar0.0.from", "pos.0", "pile.below", "pile.cage"], laps,
                     [(*ends, key, 1, "✕" if gap < stagger - 1e-6 else None)], ["pos.0"])

    drawn = {o: drawing(o) for o in "ABC"}
    title = "حزمة من تلات أسياخ: لو وصلة السيخ التالت قربت من التاني، نعمل إيه؟ <cite>#1624</cite>"
    lead = ("إنت اخترت إن السيخ التاني يتقطع عادي. الاختيار ده شغال مع حزم السيخين، بس مع حزم التلاتة لقينا حالة "
            "الوصلتين فيها بييجوا جنب بعض. كل رقم هنا من موديل الحساب <code>tools/rebarx/pile_model.py</code>، "
            "وكل اختيار متجرب عليه في الذاكرة بس.")
    head = "".join(f"<th>{x}</th>" for x in ("الحزم تبدأ عند", "الاختيار", "السيخ التاني", "السيخ التالت",
                                             "أقرب وصلتين", "وزن الأسياخ الطولية (كجم)"))
    body = "".join(
        f"<tr><th>{s(f'pos.{n}')}</th><td>{o}</td><td>{cut(f'{o}.{n}.bar1')}</td><td>{cut(f'{o}.{n}.bar2')}</td>"
        f"<td>{s(f'{o}.{n}.near')}{' <span class=bad>✕</span>' if v.get(f'{o}.{n}.near') < stagger - 1e-6 else ''}</td>"
        f"<td>{s(f'{o}.{n}.kg', 1)}</td></tr>" for n in (1, 0, 2) for o in "ABC")
    explain = f"""
<section class="part">
<h2>المشكلة بمثال</h2>
<p>خازوق <cite>#1494</cite>: من فوق {ltr(f"{s('pile.count')}T{s('pile.bar')}")}، ومن {s('pos.0')} لحد {s('pile.below')}
كل مكان بقى حزمة من تلاتة: {ltr(f"{s('pile.count')}×{s('pile.per')}T{s('pile.bar')}")}. يعني جنب كل سيخ نازل من فوق
بيبدأ سيخين جداد، التاني والتالت، من نفس المنسوب ({s('now.0.bar1.0.from')}).</p>
<p><b>الشرط:</b> في الحزمة الواحدة، بين بداية كل وصلة والتانية {s('pile.stagger')} مم على الأقل
({s('now.0.factor', 1)} × الوصلة {s('now.0.lap')}، <cite>EN 1992-1-1 §8.9.3(3)</cite>).</p>
<ol>
<li>السيخ التاني اتقطع عادي: {cut('now.0.bar1')}. وصلته عند {s('now.0.bar1.1.from')}، بعيدة عن وصلات الأول. تمام.</li>
<li>السيخ التالت لو اتقطع عادي زيه، وصلته تيجي في نفس مكان وصلة التاني. ممنوع.</li>
<li>فالقاعدة بترجّعه لمكانه في طريقة النهارده: {cut('now.0.bar2')}، ووصلته عند {s('now.0.bar2.1.from')}.
يعني على بعد {s('now.0.near')} مم بس من وصلة التاني. البرنامج بينبّه إن الفراغ بين الأسياخ هناك ضاق لـ{s('now.0.clear')} مم
(<cite>S-01</cite>)، بس مش بيقول إن شرط المسافة بين الوصلات اتكسر.</li>
</ol>
<p>حركنا بداية الحزم كل {s('pile.step')} مم. ده بيحصل في {s('C.one.hit')} موضع من {s('one.count')} (من {s('one.from')}
لـ{s('one.to')}). ولو الخازوق بيزيد سيخ سيخ (حزم من {s('pile.pairs')} الأول وبعدها من {s('pile.per')})، بيحصل في
{s('C.two.hit')} من {s('two.count')}. في باقي المواضع التلات اختيارات واحد.</p>
<h2>تلات مواضع بالأرقام</h2>
<table><thead><tr>{head}</tr></thead><tbody>{body}</tbody></table>
<h2>الاختيارات، مرسومة عند {s('pos.0')}</h2>
<p>الأحمر الفاتح هو الوصلات، والرقم بين التاني والتالت هو المسافة بين وصلتيهم.</p>
</section>"""
    options = [
        Option("A", "نقصّر أول قطعة في السيخ التالت، لحد ما وصلته تبعد عن الاتنين",
               f"عند {s('pos.0')}: التالت {cut('A.0.bar2')}، ووصلته على بعد {s('A.0.near')} مم من وصلة التاني. الفراغ بين الأسياخ {s('A.0.clear')} مم. "
               f"الوزن {s('A.0.kg', 1)} كجم. أقصر أول قطعة في كل المواضع دي {s('A.one.short')} مم.",
               drawn["A"], True,
               "بيحقق الشرط في كل المواضع، وبيسيب السيخ التاني عادي زي ما اخترت، ووزنه أقل من B وعمره ما بيزيد عن C. "
               "الشرط نفسه من الكود، واختيار طريقة التقصير توصية الجلسة.",
               "EN 1992-1-1 §8.9.3(3)"),
        Option("B", "نرجّع التاني والتالت مع بعض لطريقة النهارده",
               f"عند {s('pos.0')}: التاني {cut('B.0.bar1')}، والتالت {cut('B.0.bar2')}، والمسافة {s('B.0.near')} مم. الفراغ بين الأسياخ {s('B.0.clear')} مم. "
               f"الوزن {s('B.0.kg', 1)} كجم. بيحقق الشرط، بس بيزيد من {s('B.one.least', 1)} لـ{s('B.one.most', 1)} كجم "
               f"في الخازوق عن الاختيار الأول، وبترجع القطع القصيرة لحد {s('B.one.short')} مم.",
               drawn["B"]),
        Option("C", "منعملش حاجة",
               f"عند {s('pos.0')}: التالت {cut('C.0.bar2')}، ووصلته على بعد {s('C.0.near')} مم بس من وصلة التاني. "
               f"الوزن {s('C.0.kg', 1)} كجم. مخالف للكود في {s('C.one.hit')} موضع من غير تنبيه بكده، والفراغ بين الأسياخ بيضيق لـ{s('C.0.clear')} مم.",
               drawn["C"]),
    ]
    return title, lead, explain, options


# -- drawing --

def strip(v, name, width, window, rows, marks, laps=(), dims=(), lines=()):
    """The pile laid on its side, to scale, its top at the left, from window[0] to window[1] mm. Each row is one bar
    at one place: (title, pieces), each piece (from, to, class, key of its length, a mark written after its length or
    None), drawn a little apart from the piece before it, so that a lap shows as two lines. `marks` are keys of levels
    written under it; `laps` are (from, to, rows, text) shaded over those rows; `dims` are (from, to, key, row)
    or (from, to, key, row, a mark written after the number), between that row and the next; `lines` are keys of levels drawn dashed across."""
    x0, x1 = window
    left, right = 26.0, width - (150.0 if width > 700 else 120.0)
    k = (right - left) / (x1 - x0)

    def X(mm):
        return left + (min(max(mm, x0), x1) - x0) * k

    ys = [64.0 + 62.0 * r for r in range(len(rows))]
    axis = ys[-1] + 38.0
    out = [f'<svg viewBox="0 0 {width:.0f} {axis + 26:.0f}" role="img" aria-label="{name}">']
    for a, b, which, text in laps:
        if b <= x0 or a >= x1:
            continue
        y0, y1 = ys[min(which)] - 14, ys[max(which)] + 19
        out.append(f'<rect class="lapshade" x="{X(a):.1f}" y="{y0:.1f}" width="{X(b) - X(a):.1f}" '
                   f'height="{y1 - y0:.1f}"/>')
        if text:
            out.append(f'<text x="{(X(a) + X(b)) / 2:.1f}" y="{y0 - 8:.1f}" text-anchor="middle">{text}</text>')
    for key in lines:
        x = X(v.get(key))
        out.append(f'<line class="tick" stroke-dasharray="4 3" x1="{x:.1f}" y1="{ys[0] - 4:.1f}" '
                   f'x2="{x:.1f}" y2="{axis:.1f}"/>')
    for (title, pieces), y in zip(rows, ys):
        for j, (a, b, cls, key, flag) in enumerate(pieces):
            if b <= x0 or a >= x1:
                continue
            yy = y + 5 * (j % 2)
            out.append(f'<line class="{cls}" x1="{X(a):.1f}" y1="{yy:.1f}" x2="{X(b):.1f}" y2="{yy:.1f}"/>')
            if key:
                out.append(f'<text x="{(X(a) + X(b)) / 2:.1f}" y="{y - 9:.1f}" text-anchor="middle">'
                           f'{v.show(key, tag="tspan")}{" " + flag if flag else ""}</text>')
        out.append(f'<text class="row" x="{width - 8:.0f}" y="{y + 7:.1f}" text-anchor="end">{title}</text>')
    for dim in dims:
        a, b, key, row = dim[:4]
        mark = dim[4] if len(dim) > 4 and dim[4] else ""
        y = (ys[row] + ys[row + 1]) / 2 + 4
        xa, xb = X(a), X(b)
        out.append(f'<path class="dim" d="M{xa:.1f} {y - 4:.1f}V{y + 4:.1f}M{xa:.1f} {y:.1f}H{xb:.1f}'
                   f'M{xb:.1f} {y - 4:.1f}V{y + 4:.1f}"/>')
        out.append(f'<text class="measure" x="{(xa + xb) / 2:.1f}" y="{y - 6:.1f}" text-anchor="middle">'
                   f'{v.show(key, tag="tspan")}{" " + mark if mark else ""}</text>')
    out.append(f'<line class="axis" x1="{left:.1f}" y1="{axis:.1f}" x2="{right:.1f}" y2="{axis:.1f}"/>')
    for key in marks:
        x = X(v.get(key))
        out.append(f'<line class="tick" x1="{x:.1f}" y1="{axis - 4:.1f}" x2="{x:.1f}" y2="{axis + 4:.1f}"/>')
        out.append(f'<text x="{x:.1f}" y="{axis + 18:.1f}" text-anchor="middle">{v.show(key, tag="tspan")}</text>')
    out.append("</svg>")
    return "".join(out)


# ---- writing it --------------------------------------------------------------------------

def build(model: pathlib.Path, out: pathlib.Path) -> dict:
    """Write the page, checked, and return the question that goes with it."""
    out = pathlib.Path(out)
    # A build that fails leaves no page, since the layout pass and the publish read this
    # path; so what is there is removed first, and only once it is known to be a page.
    if out.suffix.lower() != ".html":
        raise BuildError(f"--out {out} is not an .html page")
    if out.exists() and any(pathlib.Path(p).exists() and os.path.samefile(out, p)
                            for p in (model, TEMPLATE, LAYOUT_CHECK, __file__)):
        raise BuildError(f"--out {out} is the model or one of the builder's own files")
    out.unlink(missing_ok=True)
    values = Values()
    with heard_from_the_model() as said:
        title, lead, explain, options = question(model, values)
    heard = list(dict.fromkeys(str(w.message).strip() for w in said))
    check_options(options)
    page = TEMPLATE.read_text(encoding="utf-8")
    for name, text in {
        "LANG": LANG, "DIR": DIR, "PAGE_TITLE": html.escape(plain(title)),
        "TITLE": title, "LEAD": lead, "EXPLAIN": explain, "OPTIONS": "".join(card(o) for o in options),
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

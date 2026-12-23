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


# ---- QUESTION: #1624, a bundle bar a zone adds below the top --------------------------
# Put to the owner after #1579 (answered 2026-12-23, A). He had answered «مش فاهم ولا سؤال» to #1624 as first written.
# A bar that a zone adds below the top, to make a bundle, is cut today on the grid of a bundle bar from the top (the
# rule #1582 built, unwired). The page explains that on #1494's pile, draws both cuts, the stubs and the extra lap, and
# the sweep of where the zone change can be; then the options. Every number is the model's, tools/rebarx/pile_model.py:
# as it is (the grid: options B and C), with option A's rule made in memory, and with option B's notice made in memory.
# The model's file is not changed.

LANG, DIR = "ar", "rtl"
WORDS = {
    "recommended": "موصى به",
    "own": "توصية الجلسة نفسها: مفيش مصدر بيحسمها.",
    "section": "القسم {letter} في الصفحة.",
}

# The page's pile, as #1624 asks about it: #1494's, with 13T32 to x, 13 bundles of 2 T32 to 20,900, then 13T32.
COUNT, BAR, PER = 13, 32.0, 2
BELOW, CAGE = 20900.0, 24900.0
POSITIONS = [6000.0, 7500.0, 8000.0, 8479.0, 9000.0]   # #1624's table (the first is the vector
#                                                        bundle-added-below-the-top), and one where the plain cut laps too close
SWEEP = [1000.0 + 100.0 * k for k in range(191)]       # #1624's sweep: 1,000 to 20,000 in steps of 100
CARD = 3             # the cards draw POSITIONS[3], where the grid's first bar is shortest
SHORT = (1, 2, 3)    # the positions where the grid's first bar is two laps or less
TOO_CLOSE = 4        # the position where the plain cut laps within a stagger of the first bar
EXAMPLES = (0, 3, 4)  # rev 2's worked examples (the owner, «محتاج توضيح بامثلة»): a lap saved, a short first bar, no change

def zones_at(x):
    """The longitudinal zones of the page's pile with the bundles from x, as (from, to, count, bar, bars per bundle)."""
    return [[0.0, x, COUNT, BAR, 1], [x, BELOW, COUNT * PER, BAR, PER], [BELOW, CAGE, COUNT, BAR, 1]]


# Option A: a bar a zone adds is cut plainly from where it starts, and staggered on the grid only where a lap of its
# plain cut would come within a stagger of a lap of a bar already laid at its place.
A_EDITS = [
    ("def bundle_of(z):",
     "def clear_of_laps(a, b, chains, place, stock, k, d, stagger):\n"
     "    \"\"\"#1624's option A, made in memory for the page: whether the run from a to b, cut plainly from a, keeps each\n"
     "    of its laps a stagger or more from each lap of the bars already laid at its place.\"\"\"\n"
     "    mine = [top for top, _ in stock_pieces(a, b, stock, k * d)[1:]]\n"
     "    theirs = [top for chain in chains for a2, b2, d2, p2, f2 in chain if p2 == place\n"
     "              for top, _ in stock_pieces(a2, b2, stock, k * d2, f2)[1:]]\n"
     "    return all(abs(x - y) >= stagger - TOL for x in mine for y in theirs)\n"
     "\n"
     "\n"
     "def bundle_of(z):"),
    ("first = first_piece(a, b, anchor, rank, stock, k * d, stagger * (k * d), step)",
     "first = (None if clear_of_laps(a, b, chains, place, stock, k, d, stagger * (k * d))\n"
     "                             else first_piece(a, b, anchor, rank, stock, k * d, stagger * (k * d), step))"),
]
# Option B: the grid as built, and K-04's notice also on a staggered first bar of two laps or less.
B_EDITS = [
    ("lap = lap_phi * d",
     "lap = lap_phi * d\n"
     "        if first is not None and 2 * lap >= first - TOL:       # #1624's option B, made in memory for the page\n"
     "            notices.append(issue(\"K-04\", \"Info\", type=mark, mark=own[0][\"mark\"], length=ceil_mm(first, step),\n"
     "                                 lap=lap, excess=first - lap, bar=d, run=end - start, stock=stock, barEnd=\"first\"))"),
]


# -- measuring, each in a process of its own (see `computed`) --

def scheduled(m, case):
    """The model's schedule of `case`, stopped on any Error: the page draws only what the model schedules."""
    result = m.schedule(case)
    wrong = [i for i in result["issues"] if i["severity"] == "Error"]
    if wrong:
        raise BuildError(f"the model refuses the page's pile: {wrong}")
    return result


def cut_step(m, s):
    """The step the model's schedule rounds cut lengths to: CutLengthRounding's before #1556, and since #1556 the bar
    shapes reference's step while the schedule rounds as it says, else the whole mm."""
    if "cutLengthRounding" in s:
        return m.STEPS[s["cutLengthRounding"]]
    return m.STEPS[s.get("barShapeReference") or "Bs8666Of2020"][0] if s.get("roundAsCode", True) else 1


def laid(m, case):
    """Each bar line's runs as the model lays them, and each line's stock bars as it cuts them: (from, to)."""
    s, t = case["preferences"], case["types"][0]
    zones = sorted(case["longitudinal"], key=lambda z: (z["from"], z["to"]))
    stock, k = s["stockLength"], s["lapLongitudinal"]
    _, chains = m.runs(zones, t["cageLength"], s, stock, cut_step(m, s))
    cut = [[p for a, b, d, place, first in chain for p in m.stock_pieces(a, b, stock, k * d, first)]
           for chain in chains]
    return chains, cut


def steel(result):
    """The longitudinal bars per pile: metres and kilograms (all T32 here)."""
    bars = [b for b in result["types"][0]["bars"] if b["role"] == "longitudinal"]
    return sum(b["length"] * b["perPile"] for b in bars) / 1000.0, sum(b["kgEach"] * b["perPile"] for b in bars)


def measure_positions(m, xs):
    """The page's pile with its bundles from each x of `xs`: the first bar of the bundle at place 0 and the bar the
    zone adds beside it, cut as the model cuts them, and the added bar's run cut plainly from its top (`raw`: the
    model's stock_pieces with no staggered first bar); for each lap of the added bar, how far its top is from the top
    of the first bar's nearest lap, and which lap that is; the steel; the notices. Keys are prefixed with the
    position's index."""
    out = {}
    for n, x in enumerate(xs):
        case = m.bundled(m.d1000_count_drop(), [tuple(z) for z in zones_at(x)])
        result = scheduled(m, case)
        s = case["preferences"]
        chains, cut = laid(m, case)
        added = COUNT                              # the first line the bundled zone adds: its second bar at place 0
        if chains[0][0][3] != 0 or chains[added][0][3] != 0 or len(chains[added]) != 1:
            raise BuildError(f"at {x}, line {added} is not one run beside line 0: {chains[added]}")
        lap = s["lapLongitudinal"] * BAR
        factor = m.BUNDLE_STAGGER[s["bundleLapStagger"]]
        a0, b0 = chains[added][0][0], chains[added][0][1]
        raw = m.stock_pieces(a0, b0, s["stockLength"], lap)
        said = result["issues"]
        metres, kg = steel(result)
        values = {"lap": lap, "stock": s["stockLength"], "factor": factor, "stagger": factor * lap,
                  "staggered": float(chains[added][0][4] is not None), "start": a0, "end": b0, "span": b0 - a0,
                  "m": metres, "kg": kg,
                  "s01": sum(1 for i in said if i["rule"] == "S-01" and "lap" in i["data"]),
                  "k04first": sum(1 for i in said if i["rule"] == "K-04" and i["data"].get("barEnd") == "first")}
        tops = [a for a, _ in cut[0][1:]]
        for name, line in (("bar1", cut[0]), ("bar2", cut[added]), ("raw", raw)):
            values[f"{name}.n"] = len(line)
            values[f"{name}.laps"] = len(line) - 1
            values[f"{name}.total"] = sum(b - a for a, b in line)
            for j, (a, b) in enumerate(line):
                values.update({f"{name}.{j}.from": a, f"{name}.{j}.to": b, f"{name}.{j}.length": b - a})
            if name != "bar1":
                for j, (a, _) in enumerate(line[1:], start=1):
                    q = min(range(len(tops)), key=lambda t: abs(a - tops[t]))
                    values[f"{name}.{j}.near"] = abs(a - tops[q])
                    values[f"{name}.{j}.nearlap"] = q + 1
        for j in range(1, len(cut[added])):
            for q in range(1, len(cut[0])):
                values[f"apart.{j}.{q}"] = abs(cut[added][j][0] - cut[0][q][0])
        out.update({f"{n}.{key}": value for key, value in values.items()})
    return out


def measure_sweep(m, xs):
    """For each x of `xs`, the page's pile with its bundles from x: the longitudinal metres per pile, and whether the
    bar the zone adds at place 0 is staggered."""
    out = {}
    for n, x in enumerate(xs):
        case = m.bundled(m.d1000_count_drop(), [tuple(z) for z in zones_at(x)])
        result = scheduled(m, case)
        chains, _ = laid(m, case)
        out[f"{n}.m"] = steel(result)[0]
        out[f"{n}.staggered"] = float(chains[COUNT][0][4] is not None)
    return out


# -- the page --

def question(model_path: pathlib.Path, v: Values) -> tuple[str, str, str, list[Option]]:
    """The question, the line under it, the explanation before the options, and the options, the recommended one
    first."""
    measured = {"A": computed(model_path, A_EDITS, measure_positions, POSITIONS),
                "B": computed(model_path, B_EDITS, measure_positions, POSITIONS),
                "C": computed(model_path, [], measure_positions, POSITIONS)}
    swept = {"A": computed(model_path, A_EDITS, measure_sweep, SWEEP),
             "C": computed(model_path, [], measure_sweep, SWEEP)}

    # What the page says of each option and each example, checked against what the model did.
    wrong = []
    for n, x in enumerate(POSITIONS):
        a, b, c = (measured[o] for o in "ABC")
        lap, stock, stagger = c[f"{n}.lap"], c[f"{n}.stock"], c[f"{n}.stagger"]

        def cut(d, name):
            return [(d[f"{n}.{name}.{j}.from"], d[f"{n}.{name}.{j}.to"]) for j in range(int(d[f"{n}.{name}.n"]))]

        if cut(b, "bar1") != cut(c, "bar1") or cut(b, "bar2") != cut(c, "bar2"):
            wrong.append(f"at {x}, B's notice changed the cut")
        if cut(a, "bar1") != cut(c, "bar1"):
            wrong.append(f"at {x}, A moved the first bar")
        if not c[f"{n}.staggered"]:
            wrong.append(f"at {x}, the model as built does not cut the added bar on the grid")
        close = min(c[f"{n}.raw.{j}.near"] for j in range(1, int(c[f"{n}.raw.n"]))) < stagger - 1e-6
        if close != (n == TOO_CLOSE):
            wrong.append(f"at {x}, the plain cut's lap is {'' if close else 'not '}within a stagger, against the page")
        if close and (not a[f"{n}.staggered"] or cut(a, "bar2") != cut(c, "bar2")):
            wrong.append(f"at {x}, A does not cut as the model does where the plain cut laps too close")
        if not close and (a[f"{n}.staggered"] or cut(a, "bar2") != cut(c, "raw") or a[f"{n}.bar2.0.length"] != stock):
            wrong.append(f"at {x}, A does not cut the added bar plainly, from a whole stock bar")
        if not close and (abs(c[f"{n}.bar2.total"] - a[f"{n}.bar2.total"] - lap) > 1e-6
                          or c[f"{n}.bar2.laps"] - a[f"{n}.bar2.laps"] != 1):
            wrong.append(f"at {x}, the grid does not cost exactly one lap more than A")
        short = c[f"{n}.bar2.0.length"] <= 2 * lap
        if short != (n in SHORT):
            wrong.append(f"at {x}, the grid's first bar is {'' if short else 'not '}two laps or less, against the page")
        if b[f"{n}.k04first"] != float(short) or a[f"{n}.k04first"] or c[f"{n}.k04first"]:
            wrong.append(f"at {x}, K-04 on the first bar is not B's alone, where it is two laps or less")
        if any(a[k] < stagger - 1e-6 for k in a if k.startswith(f"{n}.apart.")):
            wrong.append(f"at {x}, A laps within a stagger of the first bar")
    cats = []
    for k, x in enumerate(SWEEP):
        grid, plain = swept["C"][f"{k}.m"], swept["A"][f"{k}.m"]
        if plain > grid + 1e-6:
            wrong.append(f"at {x}, A costs more than the grid")
        cat = "dearer" if grid > plain + 1e-6 else "staggered" if swept["A"][f"{k}.staggered"] else "same"
        if cat == "dearer" and swept["A"][f"{k}.staggered"] or cat == "same" and swept["C"][f"{k}.staggered"]:
            wrong.append(f"at {x}, the sweep's {cat} is not what its words say")
        cats.append(cat)
    extra = {round(swept["C"][f"{k}.m"] - swept["A"][f"{k}.m"], 6) for k, c in enumerate(cats) if c == "dearer"}
    if len(extra) != 1:
        wrong.append(f"the grid's extra steel is not one figure wherever it costs more: {sorted(extra)}")
    for n in EXAMPLES:
        if POSITIONS[n] in SWEEP and cats[SWEEP.index(POSITIONS[n])] != ("staggered" if n == TOO_CLOSE else "dearer"):
            wrong.append(f"the example at {POSITIONS[n]} is not where the sweep puts it")
    if wrong:
        raise BuildError("the model does not lay the options as the page says:\n  " + "\n  ".join(wrong))

    for letter, values in measured.items():
        for key, value in values.items():
            v.put(f"{letter}.{key}", value)
    for key, value in measured["C"].items():
        v.put(f"grid.{key}", value)              # the model as built, and the plain cut, in the explanation
    for n, x in enumerate(POSITIONS):
        v.put(f"pos.{n}", x)
    for key, value in (("count", COUNT), ("bar", BAR), ("per", PER), ("bundled", COUNT * PER), ("below", BELOW),
                       ("cage", CAGE), ("top", 0.0)):
        v.put(f"pile.{key}", value)
    v.put("k04.limit", 2 * v.get("grid.0.lap"))
    v.put("diff.0.m", measured["C"]["0.m"] - measured["A"]["0.m"])
    v.put("diff.0.kg", measured["C"]["0.kg"] - measured["A"]["0.kg"])
    v.put("sweep.from", SWEEP[0])
    v.put("sweep.to", SWEEP[-1])
    v.put("sweep.step", SWEEP[1] - SWEEP[0])
    v.put("sweep.count", len(SWEEP))
    v.put("sweep.extra", extra.pop())
    runs_of = {}
    for k, cat in enumerate(cats):
        if k and cats[k - 1] == cat:
            runs_of[cat][-1][1] = SWEEP[k]
        else:
            runs_of.setdefault(cat, []).append([SWEEP[k], SWEEP[k]])
    for cat in ("dearer", "staggered", "same"):
        v.put(f"sweep.{cat}.count", cats.count(cat))
        for r, (a, b) in enumerate(runs_of.get(cat, [])):
            v.put(f"sweep.{cat}.{r}.from", a)
            v.put(f"sweep.{cat}.{r}.to", b)

    def s(key, digits=0):
        return v.show(key, digits)

    def t(key, digits=0):
        return v.show(key, digits, "tspan")

    def ltr(text):
        return f'<bdi dir="ltr">{text}</bdi>'

    def ranges(cat):
        found = [(f"sweep.{cat}.{r}.from", f"sweep.{cat}.{r}.to") for r in range(len(runs_of.get(cat, [])))]
        return " و".join(ltr(s(a) if v.get(a) == v.get(b) else f"{s(a)}–{s(b)}") for a, b in found)

    def pieces(prefix, name, cls="run", flag=None):
        n = int(v.get(f"{prefix}.{name}.n"))
        return [(v.get(f"{prefix}.{name}.{j}.from"), v.get(f"{prefix}.{name}.{j}.to"), cls,
                 f"{prefix}.{name}.{j}.length", flag if j == 0 else None) for j in range(n)]

    def laps_of(prefix, name, row):
        n = int(v.get(f"{prefix}.{name}.n"))
        return [(v.get(f"{prefix}.{name}.{j}.from"), v.get(f"{prefix}.{name}.{j - 1}.to"), [row], None)
                for j in range(1, n)]

    def cut_of(prefix, name):
        n = int(v.get(f"{prefix}.{name}.n"))
        return ltr(" + ".join(s(f"{prefix}.{name}.{j}.length") for j in range(n)))

    def nearest_of(prefix, name):
        n = int(v.get(f"{prefix}.{name}.n"))
        return " و".join(s(f"{prefix}.{name}.{j}.near") for j in range(1, n))

    window = (v.get("grid.0.bar1.0.from"), v.get("pile.cage"))

    def example(number, n):
        """One worked example: the bundles from POSITIONS[n], the added bar cut both ways beside the first bar, to
        scale, each lap's distance from the first bar's nearest lap, and a table of the two cuts."""
        g = f"grid.{n}"
        close = n == TOO_CLOSE
        dims = []
        for j in range(1, int(v.get(f"{g}.bar2.n"))):
            q = int(v.get(f"{g}.bar2.{j}.nearlap"))
            dims.append((v.get(f"{g}.bar2.{j}.from"), v.get(f"{g}.bar1.{q}.from"), f"{g}.bar2.{j}.near", 0))
        for j in range(1, int(v.get(f"{g}.raw.n"))):
            q = int(v.get(f"{g}.raw.{j}.nearlap"))
            dims.append((v.get(f"{g}.bar1.{q}.from"), v.get(f"{g}.raw.{j}.from"), f"{g}.raw.{j}.near", 1,
                         "✕" if close else None))
        drawing = strip(v, f"المثال {number}", 960, window,
                        [("التاني: البرنامج النهارده", pieces(g, "bar2")),
                         ("السيخ الأول", pieces(g, "bar1")),
                         ("التاني: عادي (ممنوع هنا)" if close else "التاني: تقطيع عادي",
                          pieces(g, "raw", "alt rejected" if close else "alt"))],
                        [f"{g}.bar1.0.from", f"{g}.start", f"pos.{n}", "pile.below", "pile.cage"],
                        laps_of(g, "bar2", 0) + laps_of(g, "bar1", 1) + laps_of(g, "raw", 2), dims,
                        [f"pos.{n}", "pile.below"])
        bad = ' <span class="bad">✕</span>' if close else ""
        table = (f'<table><thead><tr><th></th><th>القطع (مم)</th><th>طول السيخ كله</th><th>عدد الوصلات</th>'
                 f'<th>بُعد الوصلة عن أقرب وصلة للسيخ الأول</th></tr></thead><tbody>'
                 f'<tr><th>البرنامج النهارده</th><td>{cut_of(g, "bar2")}</td><td>{s(f"{g}.bar2.total")}</td>'
                 f'<td>{s(f"{g}.bar2.laps")}</td><td>{nearest_of(g, "bar2")}</td></tr>'
                 f'<tr><th>تقطيع عادي</th><td>{cut_of(g, "raw")}</td><td>{s(f"{g}.raw.total")}</td>'
                 f'<td>{s(f"{g}.raw.laps")}</td><td>{nearest_of(g, "raw")}{bad}</td></tr></tbody></table>')
        if n == EXAMPLES[0]:
            verdict = (f"<p><b>الفرق:</b> طريقة النهارده فيها وصلة زيادة: {s(f'{g}.bar2.total')} بدل "
                       f"{s(f'{g}.raw.total')} مم في كل سيخ من الـ{s('pile.count')}، يعني {s('diff.0.m', 1)} م "
                       f"T{s('pile.bar')} زيادة في الخازوق ({s('diff.0.kg', 1)} كجم). والوصلة العادية على بُعد "
                       f"{s(f'{g}.raw.1.near')} من أقرب وصلة للسيخ الأول، أكتر من {s(f'{g}.stagger')}: مسموح.</p>")
        elif close:
            verdict = (f"<p><b>هنا الطريقتين واحد:</b> التقطيع العادي وصلته على بُعد {s(f'{g}.raw.1.near')} بس من "
                       f"وصلة السيخ الأول، أقل من {s(f'{g}.stagger')}: ممنوع. فالاختيار A بيقطّع هنا زي البرنامج "
                       f"النهارده بالظبط: {cut_of(g, 'bar2')}.</p>")
        else:
            verdict = (f"<p><b>المشكلة:</b> أول قطعة في طريقة النهارده {s(f'{g}.bar2.0.length')} مم بس، منها "
                       f"{s(f'{g}.lap')} وصلة: حتة سيخ تقريبًا كلها وصلة، والبرنامج مش بينبّه عليها. ولو الحزم بدأت "
                       f"عند {s('pos.1')} أو {s('pos.2')} أول قطعة بتبقى {s('grid.1.bar2.0.length')} أو "
                       f"{s('grid.2.bar2.0.length')}. والوصلة الزيادة برضه موجودة ({s(f'{g}.bar2.total')} بدل "
                       f"{s(f'{g}.raw.total')}). التقطيع العادي وصلته على بُعد {s(f'{g}.raw.1.near')}، أكتر من "
                       f"{s(f'{g}.stagger')}: مسموح.</p>")
        ordinal = ["الأول", "التاني", "التالت"][number - 1]
        return (f'<div class="example"><h3>المثال {ordinal}: الحزم تبدأ عند {s(f"pos.{n}")}، فالسيخ التاني من '
                f'{s(f"{g}.start")} لـ{s(f"{g}.end")} ({s(f"{g}.span")} مم)</h3>'
                f'<figure>{drawing}<figcaption>بالمقياس، والشمال فوق. الأحمر الفاتح الوصلات، والرقم الأحمر بُعد '
                f'وصلة السيخ التاني عن أقرب وصلة للسيخ الأول (مم، من بداية الوصلة لبداية الوصلة).'
                f'{" الخط المتقطّع: تقطيع ممنوع." if close else ""}</figcaption></figure>{table}{verdict}</div>')

    single = f"{t('pile.count')}T{t('pile.bar')}"
    bundled = f"{t('pile.count')}×{t('pile.per')}T{t('pile.bar')}"
    zones = zones_bar(v, "زونات الخازوق", [("pile.top", "pos.0", single), ("pos.0", "pile.below", bundled),
                                            ("pile.below", "pile.cage", single)],
                      ["pile.top", "pos.0", "pile.below", "pile.cage"])
    sweep = sweep_chart(v, "على طول الخازوق", window, SWEEP, cats, "pos.0")
    examples = "".join(example(k + 1, n) for k, n in enumerate(EXAMPLES))

    def card_strip(letter, name, flag=None):
        prefix = f"{letter}.{CARD}"
        return strip(v, name, 560, window,
                     [("السيخ الأول", pieces(prefix, "bar1")),
                      ("السيخ التاني", pieces(prefix, "bar2", "alt" if letter == "A" else "run", flag))],
                     [f"{prefix}.bar1.0.from", f"pos.{CARD}", "pile.below", "pile.cage"],
                     laps_of(prefix, "bar1", 0) + laps_of(prefix, "bar2", 1), [], [f"pos.{CARD}"])

    title = "السيخ التاني اللي بيبدأ تحت: نقطّعه عادي ولا زي البرنامج النهارده؟ <cite>#1624</cite>"
    lead = ("السؤال التاني عن الحزم. فيه خوازيق فوقها أسياخ لوحدها، وتحت منسوب معين كل مكان بياخد سيخ تاني فيبقى "
            f"حزمة. السؤال: السيخ التاني ده نقطّعه لأسياخ {s('grid.0.stock')} مم إزاي؟ كل رقم في الصفحة طالع من موديل "
            "الحساب <code>tools/rebarx/pile_model.py</code>، والاختيارين A و B متحسوبين على نفس الموديل بعد تعديله في "
            "الذاكرة بس.")
    explain = f"""
<section class="part">
<h2>أولًا: الخازوق والشرط</h2>
<p>نفس خازوق <cite>#1494</cite> بأسياخ تانية: {ltr(f"{s('pile.count')}T{s('pile.bar')}")} من فوق لحد بداية الحزم،
وبعدها {ltr(f"{s('pile.count')}×{s('pile.per')}T{s('pile.bar')}")} لحد {s('pile.below')}، وبعدها
{ltr(f"{s('pile.count')}T{s('pile.bar')}")} لحد آخر القفص {s('pile.cage')}. السيخ التاني في كل حزمة بيبدأ قبل بداية
الحزم بوصلة واحدة ({s('grid.0.lap')} مم) وبيقف عند {s('pile.below')} من غير وصلة مع الزون اللي تحتها. لو الحزم بدأت
عند {s('pos.0')}، السيخ التاني من {s('grid.0.start')} لـ{s('grid.0.end')}: {s('grid.0.span')} مم، والأسياخ بتيجي
{s('grid.0.stock')}، فلازم يتقطع قطعتين أو أكتر ويتوصل.</p>
<figure>{zones}<figcaption>الزونات لو الحزم بدأت عند {s('pos.0')}، بالمقياس: الشمال فوق.</figcaption></figure>
<p><b>الشرط:</b> وصلة السيخ التاني لازم تبعد عن أقرب وصلة للسيخ الأول اللي جنبه {s('grid.0.stagger')} مم على الأقل،
من بداية الوصلة لبداية الوصلة ({s('grid.0.factor', 1)} × الوصلة {s('grid.0.lap')}،
<cite>EN 1992-1-1 §8.9.3(3)</cite>، وقرارك في <cite>#1494</cite>). وصلات السيخ الأول عند {s('grid.0.bar1.1.from')}
و{s('grid.0.bar1.2.from')}.</p>
<h2>ثانيًا: الطريقتين</h2>
<ul>
<li><b>البرنامج النهارده:</b> بيحط وصلات السيخ التاني في نفس الأماكن اللي كان هيحطها فيها لو السيخ بادئ من فوق
الخازوق: عند {s('grid.0.bar2.1.from')} و{s('grid.0.bar2.2.from')}، قبل وصلات السيخ الأول بـ{s('grid.0.stagger')}
بالظبط. وأول قطعة بتاخد المسافة من أول السيخ لحد أول مكان من دول، مهما كانت قصيرة.</li>
<li><b>التقطيع العادي (الاختيار A):</b> سيخ كامل {s('grid.0.stock')} من أول السيخ التاني، والباقي بعده. ولو الوصلة جت
أقرب من {s('grid.0.stagger')} لوصلة السيخ الأول، نرجع لطريقة النهارده.</li>
</ul>
<h2>ثالثًا: تلات أمثلة</h2>
{examples}
<h2>رابعًا: على طول الخازوق</h2>
<p>حركنا منسوب بداية الحزم من {s('sweep.from')} لـ{s('sweep.to')} كل {s('sweep.step')} مم ({s('sweep.count')} موضع)،
وفي كل موضع قارنّا الطريقتين:</p>
<figure>{sweep}
<ul class="legend">
<li><span class="swatch dearer"></span>البرنامج النهارده فيه وصلة زيادة، زي المثال الأول والتاني:
{s('sweep.extra', 1)} م T{s('pile.bar')} زيادة في الخازوق، في {s('sweep.dearer.count')} موضع، {ranges('dearer')}.</li>
<li><span class="swatch staggered"></span>التقطيع العادي ممنوع والطريقتين واحد، زي المثال التالت:
{s('sweep.staggered.count')} موضع، {ranges('staggered')}.</li>
<li><span class="swatch same"></span>السيخ التاني قطعة واحدة في الطريقتين: {s('sweep.same.count')} موضع،
{ranges('same')}.</li>
</ul>
<figcaption>كل خانة موضع لبداية الحزم، بنفس مقياس الرسومات اللي فوق.</figcaption></figure>
<h2>خامسًا: نعمل إيه؟</h2>
</section>"""

    k = CARD
    options = [
        Option("A", "نقطّع السيخ التاني عادي من أوله، ونخالفه بس لو وصلته هتقرب من وصلة الأول",
               f"عند {s('pos.0')}: {s('A.0.bar2.0.length')} + {s('A.0.bar2.1.length')} (وصلة واحدة)، "
               f"{s('A.0.m', 1)} م و{s('A.0.kg', 1)} كجم T{s('pile.bar')} في الخازوق، و{s('A.0.s01')} تنبيهات "
               f"مسافة عند الوصلات. مفيش قطع قصيرة: أول قطعة سيخ كامل {s('A.0.stock')}، إلا لو الوصلة هتقرب فبيتقطع "
               f"زي النهارده. عند {s(f'pos.{k}')}: {s(f'A.{k}.bar2.0.length')} + {s(f'A.{k}.bar2.1.length')}.",
               f"{card_strip('A', 'الاختيار A')}<figcaption>بداية الحزم عند {s(f'pos.{k}')}: السيخ التاني (أخضر) "
               f"مقطّع عادي.</figcaption>",
               recommended=True,
               reason=f"بيحقق شرط التخالف ({s('A.0.factor', 1)} وصلة) بأقل عدد وصلات، وبيشيل القطع القصيرة، وفي "
                      f"{s('sweep.dearer.count')} موضع من {s('sweep.count')} بيوفر {s('sweep.extra', 1)} م "
                      f"T{s('pile.bar')} في الخازوق.",
               source="شرط التخالف من <cite>EN 1992-1-1 §8.9.3(3)</cite> ومن قرارك في <cite>#1494</cite> («A · حزم "
                      "بوصلات متخالفة»)، والأرقام من المسح اللي في الصفحة؛ القراءة نفسها من الجلسة، في "
                      "<cite>#1624</cite>."),
        Option("B", "نسيب طريقة النهارده، ونزود تنبيه لأول قطعة لو قصيرة",
               f"عند {s('pos.0')}: {s('B.0.bar2.0.length')} + {s('B.0.bar2.1.length')} + {s('B.0.bar2.2.length')} "
               f"(وصلتين)، {s('B.0.m', 1)} م و{s('B.0.kg', 1)} كجم T{s('pile.bar')}، و{s('B.0.s01')} تنبيهات مسافة. "
               f"عند {s('pos.1')} و{s('pos.2')} و{s(f'pos.{k}')} أول قطعة {s('B.1.bar2.0.length')} و"
               f"{s('B.2.bar2.0.length')} و{s(f'B.{k}.bar2.0.length')} مم، وكل واحدة بتاخد تنبيه <code>K-04</code>. "
               "القطع القصيرة والوصلة الزيادة باقيين.",
               f"{card_strip('B', 'الاختيار B', '⚠')}<figcaption>بداية الحزم عند {s(f'pos.{k}')}: ⚠ = تنبيه "
               "<code>K-04</code> على أول قطعة.</figcaption>"),
        Option("C", "منعملش حاجة",
               f"زي B في التقطيع والوزن ({s('C.0.m', 1)} م و{s('C.0.kg', 1)} كجم عند {s('pos.0')})، من غير التنبيه: "
               f"القطع {s('C.1.bar2.0.length')} و{s('C.2.bar2.0.length')} و{s(f'C.{k}.bar2.0.length')} مم بتطلع من غير "
               "ما حد ينبّه، والوصلة الزيادة باقية.",
               f"{card_strip('C', 'الاختيار C')}<figcaption>بداية الحزم عند {s(f'pos.{k}')}: نفس تقطيع B، من غير "
               "تنبيه.</figcaption>"),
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


def zones_bar(v, name, zones, marks, width=960.0):
    """The longitudinal zones along the pile, to scale, as the strips draw it: (key of from, key of to, label)."""
    x0, x1 = v.get("grid.0.bar1.0.from"), v.get("pile.cage")
    left, right = 26.0, width - 150.0
    k = (right - left) / (x1 - x0)

    def X(mm):
        return left + (mm - x0) * k

    y, axis = 20.0, 62.0
    out = [f'<svg viewBox="0 0 {width:.0f} {axis + 26:.0f}" role="img" aria-label="{name}">']
    for a, b, label in zones:
        xa, xb = X(v.get(a)), X(v.get(b))
        out.append(f'<rect class="zone" x="{xa:.1f}" y="{y:.1f}" width="{xb - xa:.1f}" height="28"/>')
        out.append(f'<text x="{(xa + xb) / 2:.1f}" y="{y + 19:.1f}" text-anchor="middle">{label}</text>')
    out.append(f'<text class="row" x="{width - 8:.0f}" y="{y + 19:.1f}" text-anchor="end">الزونات</text>')
    out.append(f'<line class="axis" x1="{left:.1f}" y1="{axis:.1f}" x2="{right:.1f}" y2="{axis:.1f}"/>')
    for key in marks:
        x = X(v.get(key))
        out.append(f'<line class="tick" x1="{x:.1f}" y1="{axis - 4:.1f}" x2="{x:.1f}" y2="{axis + 4:.1f}"/>')
        out.append(f'<text x="{x:.1f}" y="{axis + 18:.1f}" text-anchor="middle">{v.show(key, tag="tspan")}</text>')
    out.append("</svg>")
    return "".join(out)


def sweep_chart(v, name, window, xs, cats, mark, width=960.0):
    """One cell for each position of the sweep, at its level on the pile, to the strips' scale, coloured by what the
    two cuts do there; `mark` is the key of the level the strips draw."""
    x0, x1 = window
    left, right = 26.0, width - 150.0
    k = (right - left) / (x1 - x0)
    step = xs[1] - xs[0]

    def X(mm):
        return left + (mm - x0) * k

    y, axis = 14.0, 50.0
    out = [f'<svg viewBox="0 0 {width:.0f} {axis + 26:.0f}" role="img" aria-label="{name}">']
    for x, cat in zip(xs, cats):
        out.append(f'<rect class="cell-{cat}" x="{X(x - step / 2):.2f}" y="{y:.1f}" width="{step * k:.2f}" '
                   f'height="26"/>')
    xm = X(v.get(mark))
    out.append(f'<line class="tick" stroke-dasharray="4 3" x1="{xm:.1f}" y1="{y - 6:.1f}" x2="{xm:.1f}" '
               f'y2="{axis:.1f}"/>')
    out.append(f'<text class="row" x="{width - 8:.0f}" y="{y + 18:.1f}" text-anchor="end">بداية الحزم</text>')
    out.append(f'<line class="axis" x1="{left:.1f}" y1="{axis:.1f}" x2="{right:.1f}" y2="{axis:.1f}"/>')
    for key in ("sweep.from", mark, "sweep.to"):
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

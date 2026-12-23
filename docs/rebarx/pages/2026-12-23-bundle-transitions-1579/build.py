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


# ---- QUESTION: #1579, bundled bars where a zone changes ----------------------------------
# Put to the owner after #1582, #1501's first part, merged (0e05b212): Z-03 refuses a bundled
# zone that meets a zone with another bar size or another number of places. The owner asked
# what a bundle is («تقصد اى بالحزم»), so the page explains that first, on #1494's pile; then
# it draws the two cases as the model lays them with Z-03 switched off; then the options.
# Every number is the model's, tools/rebarx/pile_model.py: as it is (option A), with Z-03
# switched off (the two cases), and with option B's rules patched in memory (option B). The
# model's file is not changed.

LANG, DIR = "ar", "rtl"
WORDS = {
    "recommended": "موصى به",
    "own": "توصية الجلسة نفسها: مفيش مصدر بيحسمها.",
    "section": "القسم {letter} في الصفحة.",
}

BIG = 1000.0     # a least clear spacing no gap here reaches, so that S-01 reports every gap it measures
# The piles the question is about, on #1494's pile, each zone as (from, to, count, bar, bars per
# bundle): the page's inputs.
CHOSEN = [[0.0, 20900.0, 26, 32.0, 2], [20900.0, 24900.0, 13, 32.0, 1]]   # as the owner chose it, #1494
SIZE = [[0.0, 20900.0, 26, 32.0, 2], [20900.0, 24900.0, 26, 25.0, 2]]     # #1579's size case, as corrected
PLACES = [[0.0, 20900.0, 26, 32.0, 2], [20900.0, 24900.0, 20, 32.0, 1]]   # #1579's places case
BELOW = 22000.0                 # a level under the change, clear of the places case's laps: its places
WINDOW = (19200.0, 24900.0)     # the stretch of the size case drawn: around the change, to the bottom

Z03_OFF = ('changes = bundle_changes(zones["longitudinal"], mark)       # Z-03 stops the arrangement (#1501)',
           'changes = []')
B_EDITS = [
    Z03_OFF,
    # #1579's option 2: each bar of a bundle changes size one stagger below the bar before it.
    ('chain.append((start, min(cage, zones[q - 1]["to"] + lap), above, top, q - 1))',
     'chain.append((start, min(cage, zones[q - 1]["to"] + lap + i // places[top] * stagger * lap), above, top, '
     'q - 1))'),
    ('start = zones[q]["from"]',
     'start = zones[q]["from"] + i // places[top] * stagger * lap'),
    # #1579's option 3: where the number of places changes, a bar that is not the first of its bundle
    # stops at the zone end, and a bar the zone below adds starts at a place of its own, one lap above,
    # as a rising count's bars do.
    ('while m < len(zones) and counts[m] > i:',
     'while m < len(zones) and counts[m] > i and (m == j or places[m] == places[m - 1] '
     'or i < min(places[m - 1], places[m])):'),
]


# -- measuring, each in a process of its own (see `computed`) --

def pile(m, zones):
    """#1494's pile with its longitudinal zones replaced by `zones`, S-01's least clear spacing BIG."""
    return m.bundled(m.d1000_count_drop(minimum=BIG), [tuple(z) for z in zones])


def scheduled(m, case):
    """The model's schedule of `case`, stopped on an Error other than Z-03: the page draws only what
    the model schedules, or refuses with Z-03."""
    result = m.schedule(case)
    wrong = [i for i in result["issues"] if i["severity"] == "Error" and i["rule"] != "Z-03"]
    if wrong:
        raise BuildError(f"the model refuses the page's pile: {wrong}")
    return result


def clear_spacing(result):
    """S-01 as the model gives it: each zone's, by its top, and each lap's, top down."""
    found = [i["data"] for i in result["issues"] if i["rule"] == "S-01"]
    return ({d["from"]: d for d in found if "lap" not in d},
            sorted((d for d in found if "lap" in d), key=lambda d: d["from"]))


def cut_step(m, s):
    """The step the model's schedule rounds cut lengths to: CutLengthRounding's before #1556, and since #1556 the bar
    shapes reference's step while the schedule rounds as it says, else the whole mm."""
    if "cutLengthRounding" in s:
        return m.STEPS[s["cutLengthRounding"]]
    return m.STEPS[s.get("barShapeReference") or "Bs8666Of2020"][0] if s.get("roundAsCode", True) else 1


def lines_of(m, case):
    """Each bar line's stock bars, as the model lays and cuts them: (from, to, bar, place)."""
    s, t = case["preferences"], case["types"][0]
    zones = sorted(case["longitudinal"], key=lambda z: (z["from"], z["to"]))
    stock, lap = s["stockLength"], s["lapLongitudinal"]
    _, chains = m.runs(zones, t["cageLength"], s, stock, cut_step(m, s))
    return [[(top, bottom, d, place) for a, b, d, place, first in chain
             for top, bottom in m.stock_pieces(a, b, stock, lap * d, first)] for chain in chains]


def at(lines, x):
    """Each place's bars at the level `x`, as lap_spacing counts them: every stock bar running past it."""
    found = {}
    for parts in lines:
        for top, bottom, d, place in parts:
            if top < x < bottom:
                found.setdefault(place, []).append(d)
    return found


def stretches(lines):
    """Between each two neighbouring ends of stock bars: (from, to, the most bars at one place there)."""
    cuts = sorted({x for parts in lines for p in parts for x in p[:2]})
    return [(a, b, max((len(bars) for bars in at(lines, (a + b) / 2).values()), default=0))
            for a, b in zip(cuts, cuts[1:])]


def measure_explain(m):
    """#1494's 26T32 as single bars and as 13 bundles of 2: their clear spacing; and one bundle's two
    bars, as the model cuts them, with their laps."""
    single = m.d1000_count_drop(minimum=BIG)
    zone, _ = clear_spacing(scheduled(m, single))
    top = single["longitudinal"][0]["from"]
    out = {"D": single["types"][0]["diameter"],
           "min": m.d1000_count_drop()["preferences"]["minClearSpacing"],
           "single.count": zone[top]["count"], "single.clear": zone[top]["clear"]}
    case = pile(m, CHOSEN)
    result = scheduled(m, case)
    zone, laps = clear_spacing(result)
    s = case["preferences"]
    out.update({"Di": result["types"][0]["spiralInsideDiameter"], "bundle.count": zone[top]["count"],
                "bundle.per": zone[top]["bundle"], "bundle.places": zone[top]["count"] // zone[top]["bundle"],
                "bundle.clear": zone[top]["clear"], "lap.clear": min(d["clear"] for d in laps),
                "stock": s["stockLength"], "stagger.factor": m.BUNDLE_STAGGER[s["bundleLapStagger"]],
                "cage": case["types"][0]["cageLength"]})
    lines = lines_of(m, case)
    out["most"] = max(n for _, _, n in stretches(lines))
    places = int(out["bundle.places"])
    for name, line in (("r0", lines[0]), ("r1", lines[places])):
        if any(p[3] != 0 for p in line):
            raise BuildError(f"{name}: a bar of the bundle at place 0 stands elsewhere: {line}")
        out[f"{name}.n"] = len(line)
        for j, (a, b, d, _) in enumerate(line):
            out.update({f"{name}.{j}.from": a, f"{name}.{j}.to": b, f"{name}.{j}.length": b - a})
    out["lap"] = lines[0][0][1] - lines[0][1][0]              # where the first bar's first two stock bars overlap
    out["stagger"] = lines[0][1][0] - lines[places][1][0]     # the first bar's first lap, less the second bar's
    # The page draws the stagger between every pair of laps and writes it once, and says it is 1.3 laps.
    apart = [lines[0][j][0] - lines[places][j][0] for j in range(1, min(len(lines[0]), len(lines[places])))]
    if any(abs(x - out["stagger"]) > 1e-6 for x in apart) or abs(out["stagger"] - out["stagger.factor"] * out["lap"]) >= 1:
        raise BuildError(f"the second bar's laps are not one stagger above the first bar's: {apart}, {out}")
    return out


def measure_case(m, zones):
    """One of the question's piles as `m` schedules it: Z-03, S-01 and the spiral; and where the
    longitudinal bars are scheduled, how the model lays them: the two bars at place 0, the most bars
    at one place, the places under the change, and the bars that stop at it or start under the top."""
    case = pile(m, zones)
    result = scheduled(m, case)
    t = result["types"][0]
    out = {"scheduled": float(t["computed"]["longitudinal"]), "spiral": float(t["computed"]["spiral"]),
           "kg": t["kgPerPile"]}
    z03 = [i["data"] for i in result["issues"] if i["rule"] == "Z-03"]
    out["z03"] = len(z03)
    for d in z03:
        out.update({"z03.from": d["from"], "z03.above": d["above"], "z03.aboveBundle": d["aboveBundle"],
                    "z03.below": d["below"], "z03.belowBundle": d["belowBundle"],
                    "z03.size": float(d["problem"] == "size")})
    zone, laps = clear_spacing(result)
    for top, d in zone.items():
        out[f"zone.{top:.0f}.clear"] = d["clear"]
    if not out["scheduled"]:
        return out
    lines = lines_of(m, case)
    change, places = zones[0][1], zones[0][2] // zones[0][4]
    pieces = stretches(lines)
    out["laps"] = len(laps)
    for j, d in enumerate(laps):
        inside = [n for a, b, n in pieces if d["from"] - 1e-6 <= a and b <= d["to"] + 1e-6]
        out.update({f"lap.{j}.from": d["from"], f"lap.{j}.to": d["to"], f"lap.{j}.clear": d["clear"],
                    f"lap.{j}.most": max(inside)})
    most = max(n for _, _, n in pieces)
    out.update({"most": most, "most.from": min(a for a, _, n in pieces if n == most),
                "most.to": max(b for _, b, n in pieces if n == most)})
    for name, line in (("r0", lines[0]), ("r1", lines[places])):
        out[f"{name}.n"] = len(line)
        for j, (a, b, d, place) in enumerate(line):
            out.update({f"{name}.{j}.from": a, f"{name}.{j}.to": b, f"{name}.{j}.bar": d,
                        f"{name}.{j}.place": place})
    under = at(lines, BELOW)
    out["under.places"] = len(under)
    for place, bars in under.items():
        out[f"under.{place}"] = len(bars)
    out["stop"] = sum(1 for i, parts in enumerate(lines) if i >= places
                      and any(abs(b - change) < 1e-6 and place < places for _, b, _, place in parts))
    added = [(a, place) for parts in lines for a, _, _, place in parts if place >= places]
    out["new"] = len({place for _, place in added})
    if added:
        out["new.from"] = min(a for a, _ in added)
    return out


def measure_gaps(m):
    """The clear spacing beside a bar set in the middle of a gap between two of 13 places, and across
    a gap left whole. The first bar stands at one of 26 places, and the gap left whole lies between two
    of 13: so they are the model's own S-01 for 26 single bars and for 13, on #1494's pile as it is
    (26T32, then 13T32)."""
    case = m.d1000_count_drop(minimum=BIG)
    zone, _ = clear_spacing(scheduled(m, case))
    upper, lower = (z["from"] for z in case["longitudinal"])
    return {"near": zone[upper]["clear"], "near.count": zone[upper]["count"],
            "far": zone[lower]["clear"], "far.count": zone[lower]["count"]}


# -- the page --

def question(model_path: pathlib.Path, v: Values) -> tuple[str, str, str, list[Option]]:
    """The question, the line under it, the explanation before the options, and the options, the
    recommended one first."""
    explained = computed(model_path, [], measure_explain)
    measured = {
        "A.size": computed(model_path, [], measure_case, SIZE),
        "A.places": computed(model_path, [], measure_case, PLACES),
        "size": computed(model_path, [Z03_OFF], measure_case, SIZE),
        "places": computed(model_path, [Z03_OFF], measure_case, PLACES),
        "B.size": computed(model_path, B_EDITS, measure_case, SIZE),
        "B.places": computed(model_path, B_EDITS, measure_case, PLACES),
    }
    gaps = computed(model_path, B_EDITS, measure_gaps)

    # What the page says of each case, checked against what the model did.
    expect = [("A.size", "z03", 1), ("A.size", "z03.size", 1), ("A.size", "scheduled", 0),
              ("A.size", "spiral", 1), ("A.places", "z03", 1), ("A.places", "z03.size", 0),
              ("A.places", "scheduled", 0), ("A.places", "spiral", 1), ("size", "z03", 0),
              ("size", "scheduled", 1), ("places", "z03", 0), ("places", "scheduled", 1),
              ("B.size", "z03", 0), ("B.size", "scheduled", 1), ("B.places", "z03", 0),
              ("B.places", "scheduled", 1), ("places", "new", 0), ("B.size", "new", 0)]
    wrong = [f"{case}.{name} is {measured[case].get(name)!r}, not {want}"
             for case, name, want in expect if measured[case].get(name) != want]
    if gaps["near.count"] != 2 * gaps["far.count"] or gaps["far.count"] != PLACES[0][2] // PLACES[0][4]:
        wrong.append(f"the gaps are not read at 26 and 13 places: {gaps}")
    for name in ("z03.from", "kg"):                 # option A draws and writes both cases with the size case's
        if measured["A.places"].get(name) != measured["A.size"].get(name):
            wrong.append(f"option A's two cases differ in {name}: {measured['A.size'].get(name)!r}, "
                         f"{measured['A.places'].get(name)!r}")
    if wrong:
        raise BuildError("the model does not lay the cases as the page says:\n  " + "\n  ".join(wrong))

    for name, value in explained.items():
        v.put(f"ex.{name}", value)
    for case, values in measured.items():
        for name, value in values.items():
            v.put(f"{case}.{name}", value)
    for name, value in gaps.items():
        v.put(f"B.gap.{name}", value)
    for name, zones in (("chosen", CHOSEN), ("size", SIZE), ("places", PLACES)):
        for side, (_, _, n, d, per) in zip(("above", "below"), zones):
            v.put(f"{name}.{side}.count", n)
            v.put(f"{name}.{side}.bar", d)
            v.put(f"{name}.{side}.per", per)
            v.put(f"{name}.{side}.places", n // per)
        v.put(f"{name}.top", zones[0][0])
        v.put(f"{name}.change", zones[0][1])
        v.put(f"{name}.cage", zones[1][1])

    # Read from the measured numbers: which lap holds the change, and which of a bar's stock bars
    # are which size.
    def lap_at(case, x):
        return next(j for j in range(int(v.get(f"{case}.laps")))
                    if v.get(f"{case}.lap.{j}.from") <= x <= v.get(f"{case}.lap.{j}.to"))

    def lap_after(case, x):
        return next(j for j in range(int(v.get(f"{case}.laps"))) if v.get(f"{case}.lap.{j}.from") > x)

    def piece(case, row, bar, end):
        n = int(v.get(f"{case}.{row}.n"))
        found = [j for j in range(n) if v.get(f"{case}.{row}.{j}.bar") == bar]
        return f"{case}.{row}.{found[-1] if end == 'to' else found[0]}.{end}"

    change = v.get("size.change")
    big, small = v.get("size.above.bar"), v.get("size.below.bar")
    n_lap = lap_at("size", change)                  # no rule: the lap through the change
    b_lap, b_new = lap_at("B.size", change), lap_after("B.size", change)
    b32_to, b25_from = piece("B.size", "r1", big, "to"), piece("B.size", "r1", small, "from")
    v.put("B.size.shift", v.get(b25_from) - v.get(piece("B.size", "r0", small, "from")))
    under = {int(key.split(".")[-1]): int(v.get(f"places.{key}")) for key in measured["places"]
             if key.startswith("under.") and key != "under.places"}
    if set(under.values()) - {1, 2}:
        raise BuildError(f"the places case holds other than one or two bars at a place: {under}")
    v.put("places.pairs", sum(1 for n in under.values() if n == 2))
    v.put("places.singles", sum(1 for n in under.values() if n == 1))
    v.put("places.pair.bars", max(under.values()))
    v.put("places.single.bars", min(under.values()))
    even = f"places.zone.{change:.0f}.clear"        # S-01 of the zone below, its bars spread evenly

    def s(key, digits=0):
        return v.show(key, digits)

    def t(key, digits=0):
        return v.show(key, digits, "tspan")

    def zone(case, side, show=s):
        """A zone as the page writes it: 13×2T32 for bundles, 20T32 for single bars."""
        bar = f"T{show(f'{case}.{side}.bar')}"
        if v.get(f"{case}.{side}.per") > 1:
            text = f"{show(f'{case}.{side}.places')}×{show(f'{case}.{side}.per')}{bar}"
        else:
            text = f"{show(f'{case}.{side}.count')}{bar}"
        return text if show is t else f'<bdi dir="ltr">{text}</bdi>'

    def bar(key):
        return f'<bdi dir="ltr">T{s(key)}</bdi>'

    def count_and_clear(case, j):
        return (f"{t(f'{case}.lap.{j}.most')} · "
                f"<tspan class=\"measure\">{t(f'{case}.lap.{j}.clear', 1)}</tspan>")

    def row(case, name):
        n = int(v.get(f"{case}.{name}.n"))
        return [(v.get(f"{case}.{name}.{j}.from"), v.get(f"{case}.{name}.{j}.to"),
                 "run" if v.get(f"{case}.{name}.{j}.bar") == big else "run25", None) for j in range(n)]

    first, second = "السيخ الأول", "السيخ التاني"

    # -- the explanation --
    n_single, n_places = int(v.get("ex.single.count")), int(v.get("ex.bundle.places"))
    one_by_one = section(v, "قطاع: كل سيخ في مكان لوحده", "chosen.above.bar",
                         [(angle(p, n_single), 1, "bar") for p in range(n_single)],
                         [(-math.pi / 2, "ex.single.clear")],
                         f"{t('ex.single.count')} × T{t('chosen.above.bar')}")
    in_bundles = section(v, "قطاع: حزم من سيخين", "chosen.above.bar",
                         [(angle(p, n_places), int(v.get("ex.bundle.per")), "bar") for p in range(n_places)],
                         [(-math.pi / 2, "ex.bundle.clear")],
                         f"{t('ex.bundle.places')} × {t('ex.bundle.per')}T{t('chosen.above.bar')}")
    rows, laps, dims = [], [], []
    for r, name in enumerate(("r0", "r1")):
        n = int(v.get(f"ex.{name}.n"))
        rows.append((first if r == 0 else second,
                     [(v.get(f"ex.{name}.{j}.from"), v.get(f"ex.{name}.{j}.to"), "run", f"ex.{name}.{j}.length")
                      for j in range(n)]))
        laps += [(v.get(f"ex.{name}.{j + 1}.from"), v.get(f"ex.{name}.{j}.to"), [r], None) for j in range(n - 1)]
    dims = [(v.get(f"ex.r1.{j}.from"), v.get(f"ex.r0.{j}.from"), "ex.stagger") for j in (1, 2)]
    one_bundle = strip(v, "سيخين حزمة واحدة من فوق لتحت", 960, (v.get("ex.r0.0.from"), v.get("ex.cage")), rows,
                       ["ex.r0.0.from", "chosen.top", "chosen.change", "ex.cage"], laps, dims, ["chosen.change"])

    # -- the two cases, as the model lays them with Z-03 switched off --
    size_laid = strip(v, "تغيير القطر من غير منع", 560, WINDOW, [(first, row("size", "r0")), (second, row("size", "r1"))],
                      [f"size.lap.{n_lap}.from", "size.change", "size.most.to", "size.cage"],
                      [(v.get(f"size.lap.{n_lap}.from"), v.get(f"size.lap.{n_lap}.to"), [0, 1],
                        count_and_clear("size", n_lap))])
    n_even, n_under = int(v.get("places.below.places")), int(v.get("places.above.places"))
    as_designed = section(v, "قطاع زي التصميم", "places.below.bar",
                          [(angle(p, n_even), 1, "bar") for p in range(n_even)], [(-math.pi / 2, even)],
                          f"{t('places.below.count')} × T{t('places.below.bar')}")
    as_laid = section(v, "قطاع زي ما البرنامج كان هيرسمه", "places.below.bar",
                      [(angle(p, n_under), under[p], "bar") for p in range(n_under)], [],
                      f"{t('places.pairs')}×{t('places.pair.bars')}T{t('places.below.bar')} + "
                      f"{t('places.singles')}×{t('places.single.bars')}T{t('places.below.bar')}")

    # -- option B's drawings --
    b_size = strip(v, "تغيير القطر في الاختيار B", 560, WINDOW, [(first, row("B.size", "r0")), (second, row("B.size", "r1"))],
                   ["size.change", b25_from, b32_to, "size.cage"],
                   [(v.get(f"B.size.lap.{j}.from"), v.get(f"B.size.lap.{j}.to"), [0, 1],
                     count_and_clear("B.size", j)) for j in (b_lap, b_new)])
    n_new = int(v.get("B.places.new"))
    new_gaps = list(range(n_under - 1, -1, -2))[:n_new]      # every other gap, from the one at the top
    if len(new_gaps) != n_new:
        raise BuildError(f"{n_new} new bars do not go in every other gap of {n_under}")
    b_places = section(v, "تغيير الأماكن في الاختيار B", "places.below.bar",
                       [(angle(p, n_under), 1, "bar") for p in range(n_under)]
                       + [(angle(g, n_under, 1.0), 1, "new") for g in new_gaps],
                       [(angle(0, n_under, 0.25), "B.gap.near"), (angle(1, n_under, 1.0), "B.gap.far")],
                       f"{t('places.above.places')}T{t('places.below.bar')} + "
                       f"{t('B.places.new')}T{t('places.below.bar')}")
    refused = zones_strip(v, "الحالتين في الاختيار A",
                          [("القطر", zone("size", "above", t), zone("size", "below", t)),
                           ("الأماكن", zone("places", "above", t), zone("places", "below", t))],
                          "A.size.z03.from", "size.cage")

    title = "الحزم لما الزون تتغير: نفضل نرفض ولا نبني؟ <cite>#1579</cite>"
    lead = ("<b>الحزمة</b> (bundle) = سيخين أو تلاتة لازقين جنب بعض في نفس المكان على دايرة القفص، بدل ما كل "
            "سيخ ياخد مكان لوحده. الصفحة بتشرح ده الأول على خازوق <cite>#1494</cite>، وبعدين السؤال. كل رقم هنا "
            "طالع من موديل الحساب <code>tools/rebarx/pile_model.py</code>، والاختيار B متحسوب على نفس الموديل "
            "بعد ما اتعدّل في الذاكرة بس.")
    explain = f"""
<section class="part">
<h2>أولًا: يعني إيه «حزمة»؟</h2>
<p>خازوق <cite>#1494</cite> قطره {s('ex.D')} مم، وفيه من فوق لحد {s('chosen.change')} مم {s('ex.single.count')} سيخ
{bar('chosen.above.bar')}. لو كل سيخ اتحط في مكان لوحده على دايرة القفص يبقوا {s('ex.single.count')} مكان، والمسافة
الصافية بين كل سيخين {s('ex.single.clear', 1)} مم: أقل من الحد {s('ex.min')} مم، والبرنامج بينبّه (<code>S-01</code>).
لو نفس الأسياخ اتحطت <b>حزم</b>، كل حزمة {s('ex.bundle.per')} سيخ لازقين في بعض، يبقوا {s('ex.bundle.places')} مكان بس،
والمسافة بين الحزم {s('ex.bundle.clear', 1)} مم، فالخرسانة تعدي من غير مشكلة. نفس الحديد، والمسافات أوسع.</p>
<figure class="pair">{one_by_one}{in_bundles}
<figcaption>قطاع في الجزء اللي فوق {s('chosen.change')} مم، بالمقياس. الأول: كل سيخ لوحده. التاني: حزم من سيخين.
الرقم الأحمر = المسافة الصافية بين مكانين جنب بعض (مم).</figcaption></figure>
<h2>ثانيًا: الوصلات المتخالفة جوه الحزمة</h2>
<p>السيخ طوله {s('ex.stock')} مم بس، فبيتوصل باللي بعده على طول وصلة {s('ex.lap')} مم. لو سيخين الحزمة اتوصلوا في نفس
الحتة، الوصلتين هيبقوا فوق بعض. عشان كده أول قطعة في السيخ التاني أقصر ({s('ex.r1.0.length')} بدل
{s('ex.r0.0.length')})، فوصلاته بتيجي قبل وصلات السيخ الأول بـ{s('ex.stagger')} مم ({s('ex.stagger.factor', 1)} × طول
الوصلة). عند أي وصلة بيبقى فيه {s('ex.most')} أسياخ جنب بعض بالكتير، والمسافة {s('ex.lap.clear', 1)} مم. ده اختيارك
في <cite>#1494</cite>، واتبنى في الحساب في <cite>#1582</cite>، واللوحة هتوريه في الجزء التاني من <cite>#1501</cite>.</p>
<figure>{one_bundle}
<figcaption>سيخين حزمة واحدة، والخازوق مرسوم نايم: الشمال فوق (الأسياخ بتبدأ من
<bdi dir="ltr">{s('ex.r0.0.from')}</bdi>، فوق منسوب القطع {s('chosen.top')}) واليمين تحت (آخر القفص {s('ex.cage')}).
كل خط قطعة سيخ، والمربعات الحمرا الفاتحة هي الوصلات، والرقم الأحمر المسافة بين وصلات السيخين.</figcaption></figure>
<h2>ثالثًا: السؤال: لما زون فيها حزم تقابل زون مختلفة</h2>
<p>الحزم اتبنت للحالة اللي اخترتها: {zone('chosen', 'above')} لحد {s('chosen.change')}، وبعدها
{zone('chosen', 'below')}، والسيخ التاني في كل حزمة بيقف عند حد الزون. فيه حالتين تانيين البرنامج النهارده بيرفضهم
برسالة خطأ (<code>Z-03</code>): مبيحسبش الأسياخ الطولية للنوع ده لحد ما الزونات تتعدل، والكانة بتتحسب عادي.
الرسومات اللي تحت بتوري البرنامج كان هيعمل إيه لو مكانش بيرفض.</p>
<div class="situations">
<article class="situation"><h3>لما قطر السيخ يتغير</h3>
<p>مثال: {zone('size', 'above')} لحد {s('size.change')}، وبعدها {zone('size', 'below')}. عند تغيير القطر كل سيخ
بيكمل بيتوصل عند حد الزون، فالسيخين بتوع كل حزمة يتوصلوا في نفس الحتة من غير تخالف، وده اللي
<cite>EN 1992-1-1 §8.9.3(3)</cite> بيمنعه. النتيجة: {s('size.most')} أسياخ جنب بعض في نفس المكان من
{s('size.most.from')} لـ{s('size.most.to')}، والمسافة {s(f'size.lap.{n_lap}.clear', 1)} مم بس.</p>
<figure>{size_laid}
<figcaption>مكان واحد من الـ{s('size.above.places')}، حوالين تغيير القطر. الأزرق {bar('size.above.bar')} والأخضر
{bar('size.below.bar')}. فوق الوصلة: الرقم الأسود أكتر عدد أسياخ في المكان، والأحمر المسافة (مم).</figcaption></figure>
</article>
<article class="situation"><h3>لما عدد الأماكن يتغير</h3>
<p>مثال: {zone('places', 'above')} لحد {s('places.change')}، وبعدها {zone('places', 'below')} فرادى. السيخ المستقيم
مبيغيرش مكانه على الدايرة، فالسيخ التاني في الحزمة ميقدرش يروح مكان جديد. لو البرنامج كمل، هيحط الـ
{s('places.below.count')} سيخ اللي بيكملوا على {s('places.under.places')} مكان بس: {s('places.pairs')} أماكن فيها
سيخين و{s('places.singles')} فيها سيخ واحد، والتصميم بيقول {s('places.below.places')} مكان متساويين.</p>
<figure class="pair">{as_designed}{as_laid}
<figcaption>قطاع تحت {s('places.change')}. الأول زي التصميم ({s(even, 1)} مم بين كل سيخين). التاني اللي البرنامج كان
هيرسمه.</figcaption></figure>
</article>
</div>
<h2>رابعًا: نعمل إيه في الحالتين؟</h2>
</section>"""

    options = [
        Option("A", "نفضل نرفض الحالتين، لحد ما خازوق حقيقي يحتاج حالة منهم",
               f"البرنامج يفضل يرفض: خطأ <code>Z-03</code> عند {s('A.size.z03.from')} بيسمي الزونين، والأسياخ الطولية "
               f"للنوع ده مش بتتحسب لحد ما المصمم يعدّل الزونات؛ الكانة بتتحسب عادي ({s('A.size.kg', 1)} كجم في "
               f"الخازوق). الحالة اللي اخترتها (السيخ التاني يقف عند حد الزون) شغالة زي ما هي.",
               f"{refused}<figcaption>العلامة الحمرا عند {s('A.size.z03.from')}: البرنامج بيوقف هنا ويطلب تعديل "
               f"الزونات.</figcaption>",
               recommended=True,
               reason="مفيش خازوق لحد دلوقتي محتاج الحالتين. لو اتبنوا دلوقتي هنبني قواعد من غير خازوق حقيقي "
                      "نراجعها عليه، وحالة الأماكن بالذات بتطلع مسافات أضيق من اللي المصمم كتبه (شوف B). لما خازوق "
                      "يحتاج حالة منهم نبنيها بأرقامه، فيبقى البناء دايم من أول مرة.",
               source="اللوحة القديمة <cite>#1494</cite> والحالات الدراسية <cite>#1513</cite> مفيهاش خازوق محتاجها؛ "
                      "والتوصية نفسها من الجلسة، في <cite>#1579</cite>."),
        Option("B", "نبني الحالتين دلوقتي",
               f"<b>القطر:</b> السيخ التاني في كل حزمة يغيّر قطره بعد الأول بـ{s('B.size.shift')} مم: الـ"
               f"{bar('size.above.bar')} بتاعه يكمل لحد {s(b32_to)}، والـ{bar('size.below.bar')} يبدأ من "
               f"{s(b25_from)}. أكتر عدد في مكان واحد يبقى {s('B.size.most')} بدل {s('size.most')}، وأقل مسافة "
               f"{s(f'B.size.lap.{b_lap}.clear', 1)} مم بدل {s(f'size.lap.{n_lap}.clear', 1)}، وفيه وصلة جديدة من "
               f"{s(f'B.size.lap.{b_new}.from')} لـ{s(f'B.size.lap.{b_new}.to')} مسافتها "
               f"{s(f'B.size.lap.{b_new}.clear', 1)} مم.<br><b>الأماكن:</b> الـ{s('B.places.stop')} سيخ التانيين يقفوا "
               f"عند {s('places.change')}، و{s('B.places.new')} أسياخ جديدة تبدأ من {s('B.places.new.from')} في "
               f"{s('B.places.new')} فراغات من الـ{s('places.above.places')}. تحت {s('places.change')} المسافات مش "
               f"متساوية: {s('B.gap.near', 1)} مم جنب كل سيخ جديد و{s('B.gap.far', 1)} مم في الباقي، بدل "
               f"{s(even, 1)} مم لو الـ{s('places.below.count')} متساويين، و<code>S-01</code> بينبّه. وفوق الحد، من "
               f"{s('B.places.new.from')} لـ{s('places.change')}، الأسياخ الجديدة بتبقى جنب الحزم، فالمسافة أضيق كمان.",
               f"{b_size}{b_places}<figcaption>فوق: نفس المكان حوالين تغيير القطر. تحت: قطاع تحت "
               f"{s('places.change')}، والبرتقالي الأسياخ الجديدة.</figcaption>"),
    ]
    return title, lead, explain, options


# -- drawing --

def angle(p, n, turn=0.5):
    """The angle of place `p` of `n` around the circle, the gap between the last and the first at the
    top; `turn` 1.0 is the gap after place `p`, 0.25 the middle of the first half of that gap."""
    return -math.pi / 2 + (p + turn) * 2 * math.pi / n


def section(v, name, bar_key, groups, gaps, caption):
    """A cross-section of the pile, to scale: the concrete, the spiral's inside, and each place's bars
    side by side along the circle. `groups` are (angle, bars, class); `gaps` are (angle, key), a clear
    spacing written outside the circle there; `caption` goes under it."""
    D, Di, d = v.get("ex.D"), v.get("ex.Di"), v.get(bar_key)
    k = 0.17                                    # px per mm
    R = D / 2 * k
    cx, cy = R + 40, R + 32
    rc, rb = (Di - d) / 2 * k, d / 2 * k       # the bars' centre line, and a bar
    out = [f'<svg class="section" viewBox="0 0 {2 * R + 80:.0f} {2 * R + 66:.0f}" role="img" aria-label="{name}">',
           f'<circle class="concrete" cx="{cx:.1f}" cy="{cy:.1f}" r="{R:.1f}"/>',
           f'<circle class="link" cx="{cx:.1f}" cy="{cy:.1f}" r="{Di / 2 * k:.1f}"/>']
    for a, n, cls in groups:
        ux, uy = math.cos(a), math.sin(a)
        for j in range(n):
            off = (j - (n - 1) / 2) * d * k
            out.append(f'<circle class="{cls}" cx="{cx + rc * ux - off * uy:.2f}" '
                       f'cy="{cy + rc * uy + off * ux:.2f}" r="{rb:.2f}"/>')
    for a, key in gaps:
        ux, uy = math.cos(a), math.sin(a)
        out.append(f'<line class="dim" x1="{cx + (rc + 4) * ux:.1f}" y1="{cy + (rc + 4) * uy:.1f}" '
                   f'x2="{cx + (R + 5) * ux:.1f}" y2="{cy + (R + 5) * uy:.1f}"/>')
        out.append(f'<text class="measure" x="{cx + (R + 17) * ux:.1f}" y="{cy + (R + 17) * uy + 4:.1f}" '
                   f'text-anchor="middle">{v.show(key, 1, "tspan")}</text>')
    if caption:
        out.append(f'<text x="{cx:.1f}" y="{2 * R + 58:.1f}" text-anchor="middle">{caption}</text>')
    out.append("</svg>")
    return "".join(out)


def strip(v, name, width, window, rows, marks, laps=(), dims=(), lines=()):
    """The pile laid on its side, to scale, its top at the left, from window[0] to window[1] mm. Each
    row is one bar at one place: (title, pieces), each piece (from, to, class, key of its length or
    None), drawn a little apart from the piece before it, so that a lap shows as two lines. `marks` are
    keys of levels written under it; `laps` are (from, to, rows, text) shaded over those rows, the text
    above them; `dims` are (from, to, key) between the first two rows; `lines` are keys of levels drawn
    dashed across."""
    x0, x1 = window
    left, right = 26.0, width - 116.0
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
        out.append(f'<line class="tick" stroke-dasharray="4 3" x1="{x:.1f}" y1="{ys[0] - 20:.1f}" '
                   f'x2="{x:.1f}" y2="{axis:.1f}"/>')
    for (title, pieces), y in zip(rows, ys):
        for j, (a, b, cls, key) in enumerate(pieces):
            if b <= x0 or a >= x1:
                continue
            yy = y + 5 * (j % 2)
            out.append(f'<line class="{cls}" x1="{X(a):.1f}" y1="{yy:.1f}" x2="{X(b):.1f}" y2="{yy:.1f}"/>')
            if key:
                out.append(f'<text x="{(X(a) + X(b)) / 2:.1f}" y="{y - 9:.1f}" text-anchor="middle">'
                           f'{v.show(key, tag="tspan")}</text>')
        out.append(f'<text class="row" x="{width - 8:.0f}" y="{y + 7:.1f}" text-anchor="end">{title}</text>')
    for a, b, key in dims:
        y = (ys[0] + ys[1]) / 2 + 4
        xa, xb = X(a), X(b)
        out.append(f'<path class="dim" d="M{xa:.1f} {y - 4:.1f}V{y + 4:.1f}M{xa:.1f} {y:.1f}H{xb:.1f}'
                   f'M{xb:.1f} {y - 4:.1f}V{y + 4:.1f}"/>')
        out.append(f'<text class="measure" x="{(xa + xb) / 2:.1f}" y="{y - 6:.1f}" text-anchor="middle">'
                   f'{v.show(key, tag="tspan")}</text>')
    out.append(f'<line class="axis" x1="{left:.1f}" y1="{axis:.1f}" x2="{right:.1f}" y2="{axis:.1f}"/>')
    for key in marks:
        x = X(v.get(key))
        out.append(f'<line class="tick" x1="{x:.1f}" y1="{axis - 4:.1f}" x2="{x:.1f}" y2="{axis + 4:.1f}"/>')
        out.append(f'<text x="{x:.1f}" y="{axis + 18:.1f}" text-anchor="middle">{v.show(key, tag="tspan")}</text>')
    out.append("</svg>")
    return "".join(out)


def zones_strip(v, name, rows, change_key, cage_key):
    """Each case's two zones, top to bottom, to scale, with the level where the program stops them
    marked: `rows` are (title, the zone above, the zone below)."""
    width, left, right = 560.0, 26.0, 444.0
    k = (right - left) / v.get(cage_key)
    xc = left + v.get(change_key) * k
    ys = [48.0 + 46.0 * r for r in range(len(rows))]
    axis = ys[-1] + 34.0
    out = [f'<svg viewBox="0 0 {width:.0f} {axis + 26:.0f}" role="img" aria-label="{name}">']
    for (title, up, down), y in zip(rows, ys):
        out.append(f'<rect class="zone" x="{left:.1f}" y="{y - 14:.1f}" width="{xc - left:.1f}" height="28"/>')
        out.append(f'<rect class="zone" x="{xc:.1f}" y="{y - 14:.1f}" width="{right - xc:.1f}" height="28"/>')
        out.append(f'<text x="{(left + xc) / 2:.1f}" y="{y + 5:.1f}" text-anchor="middle">{up}</text>')
        out.append(f'<text x="{(xc + right) / 2:.1f}" y="{y + 5:.1f}" text-anchor="middle">{down}</text>')
        out.append(f'<text class="row" x="{width - 8:.0f}" y="{y + 5:.1f}" text-anchor="end">{title}</text>')
    out.append(f'<line class="refused" x1="{xc:.1f}" y1="{ys[0] - 22:.1f}" x2="{xc:.1f}" y2="{axis:.1f}"/>')
    out.append(f'<text class="measure" x="{xc:.1f}" y="{ys[0] - 26:.1f}" text-anchor="middle">✕</text>')
    out.append(f'<line class="axis" x1="{left:.1f}" y1="{axis:.1f}" x2="{right:.1f}" y2="{axis:.1f}"/>')
    out.append(f'<text x="{xc:.1f}" y="{axis + 18:.1f}" text-anchor="middle">'
               f'{v.show(change_key, tag="tspan")}</text>')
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

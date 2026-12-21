"""#1222's open question, the cage split vs FullSegment vs stock length, drawn from the RebarX model.

Built on the mbi-ask skeleton.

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


# ---- QUESTION: #1222, how the cage split sits with FullSegment and the stock length -------
# The model is tools/rebarx/pile_model.py, the RebarX core's independent twin. It gives the
# bar lines (`runs`), the stock cut (`pieces`), the rounding (`ceil_mm`, STEPS), the weight
# (`kg_per_m`) and the project's defaults (`preferences`). It holds no cage segment yet: the
# segment rule of each option is laid over it here, in memory, and the model's file is not
# changed before the owner has chosen.

LANG, DIR = "en", "ltr"
WORDS = {
    "recommended": "Recommended",
    "own": "The session's own recommendation: no source settles it.",
    "section": "Section {letter} of the page.",
}

TOLERANCE = 1e-6


def _mirror(runs, cage):
    return [(cage - b, cage - a, d) for a, b, d in reversed(runs)]


def _cut(m, a, b, d, stock, k, step):
    """A run cut from stock bars from its start end (the full end), with the model's `pieces`:
    [(from, to, bar, cut length)]."""
    n, _full, last = m.pieces(b - a, stock, k * d, step)
    if n == 1:
        return [(a, b, d, last)]
    out = [(a + i * (stock - k * d), a + i * (stock - k * d) + stock, d, m.ceil_mm(stock, step))
           for i in range(n - 1)]
    raw = (b - a) - (n - 1) * (stock - k * d)
    return out + [(b - raw, b, d, last)]


def _laps(line):
    """Where a line's consecutive runs overlap: [(from, to)]."""
    return [(q[0], p[1]) for p, q in zip(line, line[1:]) if q[0] < p[1] - TOLERANCE]


def _segments_by_length_a(lines, cage, lmax, k):
    """Option A by length, from the full end (0): each segment as long as lmax allows; the
    joint laps every bar there; a joint on a size-change lap's far end takes that lap."""
    segs, s0 = [], 0.0
    while cage - s0 > lmax + TOLERANCE:
        j = s0 + lmax
        starts = []
        for line in lines:
            hit = None
            for ls, le in _laps(line):
                if abs(j - le) < TOLERANCE:
                    hit = ls
                elif ls < j < le:
                    return None, f"the joint at {j:.0f} falls inside a size-change lap"
            if hit is None:
                across = [d for a, b, d in line if a < j - TOLERANCE and b > j + TOLERANCE]
                if across:
                    hit = j - k * max(across)
            if hit is not None:
                starts.append(hit)
        if not starts:
            return None, "no bar crosses the joint"
        segs.append((s0, j))
        s0 = min(starts)
    segs.append((s0, cage))
    return segs, ""


def _segments_by_zone(zones, cage, k, size_changes_only):
    """Each zone boundary a joint (option A), or only a size change (option C); the upper
    bars run down one lap of the larger bar, as the model's defaults lap a size change."""
    segs, s0 = [], 0.0
    for above, below in zip(zones, zones[1:]):
        if size_changes_only and above["bar"] == below["bar"]:
            continue
        z = below["from"]
        segs.append((s0, min(cage, z + k * max(above["bar"], below["bar"]))))
        s0 = z
    segs.append((s0, cage))
    return segs


def _clip_and_cut(m, lines, segs, stock, k, step):
    """Each line's runs, cut inside each segment from the segment's full end."""
    out = []
    for line in lines:
        pieces = []
        for i, (s0, s1) in enumerate(segs):
            for a, b, d in line:
                c0, c1 = max(a, s0), min(b, s1)
                if c1 - c0 <= TOLERANCE:
                    continue
                if i > 0 and c1 <= segs[i - 1][1] + TOLERANCE and a < s0 - TOLERANCE:
                    continue                    # the lower bar of a lap at this segment's start
                if i + 1 < len(segs) and c0 >= segs[i + 1][0] - TOLERANCE and b > s1 + TOLERANCE:
                    continue                    # the upper bar of a lap at this segment's end
                pieces += _cut(m, c0, c1, d, stock, k, step)
        out.append(pieces)
    return out


def _segments_by_gathering(pieces_per_line, cage, lmax):
    """Option B by length: whole stock pieces gathered from the full end, a joint only at a
    lap every line already has."""
    common = None
    for pieces in pieces_per_line:
        laps = {(round(q[0], 3), round(p[1], 3)) for p, q in zip(pieces, pieces[1:])
                if q[0] < p[1] - TOLERANCE}
        common = laps if common is None else common & laps
    common = sorted(common or [])
    segs, s0 = [], 0.0
    while cage - s0 > lmax + TOLERANCE:
        fits = [(ls, le) for ls, le in common if ls > s0 + TOLERANCE and le - s0 <= lmax + TOLERANCE]
        if not fits:
            return None
        ls, le = max(fits, key=lambda r: r[1])
        segs.append((s0, le))
        s0 = ls
    segs.append((s0, cage))
    return segs


def measure(m: types.ModuleType, option: str, zones: list, cage: float, split: str,
            full: str, lmax: float) -> dict:
    """One option on one cage: its segments, and each group of like bar lines with its
    pieces, all in levels from the cage's top (mm). Read from that option's model `m`."""
    s = m.preferences()                       # the project's defaults: stock, 60Ø, 25 mm
    stock, k = s["stockLength"], s["lapLongitudinal"]
    step = m.STEPS[s["cutLengthRounding"]]
    _groups, chains = m.runs(zones, cage, s)
    lines = [[tuple(r) for r in c] for c in chains]
    bottom = full == "Bottom"
    flip = (lambda ls: [_mirror(l, cage) for l in ls]) if bottom else (lambda ls: ls)
    work = flip(lines)                        # levels from the full end
    refused = ""
    if split == "length" and option == "A":
        segs, refused = _segments_by_length_a(work, cage, lmax, k)
        cut = _clip_and_cut(m, work, segs, stock, k, step) if segs else None
    elif split == "length":                   # B and C: the stock cut first
        cut = [[p for a, b, d in line for p in _cut(m, a, b, d, stock, k, step)] for line in work]
        segs = _segments_by_gathering(cut, cage, lmax)
        if segs is None:
            longest = max(p[3] for pieces in cut for p in pieces)
            refused = f"refused:{longest}"
    else:
        segs = _segments_by_zone(zones, cage, k, option == "C")
        if bottom:
            segs = [(cage - b, cage - a) for a, b in reversed(segs)]
        cut = _clip_and_cut(m, work, segs, stock, k, step)
    if not segs:
        return {"refused": refused, "stock": stock, "kgPerM": {}}
    if bottom:
        segs = [(cage - b, cage - a) for a, b in reversed(segs)]
        cut = [sorted((cage - b, cage - a, d, c) for a, b, d, c in pieces) for pieces in cut]
    groups = {}
    for pieces in cut:
        key = json.dumps([[round(x, 3) for x in p] for p in sorted(pieces)])
        groups[key] = groups.get(key, 0) + 1
    out = [{"lines": n, "pieces": json.loads(key)} for key, n in groups.items()]
    out.sort(key=lambda g: -g["lines"])
    bars = sorted({p[2] for g in out for p in g["pieces"]})
    return {"segments": segs, "groups": out, "stock": stock, "refused": "",
            "kgPerM": {str(int(d)): m.kg_per_m(d) for d in bars}}


# The worked example (the coordinator's note, the session's own): a 24 m cage, no projection,
# 20T32 from 0 to 9 m, 20T25 to 24 m; a 15 m longest segment. The count-change cage of
# option C's argument: 20T32, then 14T32 from 9 m. The 8 m crane: a length under a stock bar.
CAGE = 24000.0
MAIN = [{"from": 0.0, "to": 9000.0, "count": 20, "bar": 32.0},
        {"from": 9000.0, "to": 24000.0, "count": 20, "bar": 25.0}]
COUNT = [{"from": 0.0, "to": 9000.0, "count": 20, "bar": 32.0},
         {"from": 9000.0, "to": 24000.0, "count": 14, "bar": 32.0}]
LMAX, CRANE = 15000.0, 8000.0
VARIANTS = [  # id, title, zones, split, full end, length
    ("lt", "Split by length, FullSegment Top", MAIN, "length", "Top", LMAX),
    ("lb", "Split by length, FullSegment Bottom", MAIN, "length", "Bottom", LMAX),
    ("zt", "Split by zone, FullSegment Top", MAIN, "zone", "Top", LMAX),
    ("zb", "Split by zone, FullSegment Bottom", MAIN, "zone", "Bottom", LMAX),
    ("cr", "Split by length, a crane of {crane} m, Top", MAIN, "length", "Top", CRANE),
    ("cc", "The count-change cage, split by zone, Top", COUNT, "zone", "Top", LMAX),
]
LETTERS = ("A", "B", "C")


def _f(x: float) -> float:
    return round(float(x), 3)


def question(model_path: pathlib.Path, v: Values) -> tuple[str, str, list[Option]]:
    v.put("d.32", 32)
    v.put("d.25", 25)
    v.put("ex.cage", CAGE)
    v.put("ex.zone", MAIN[0]["to"])
    v.put("ex.lines", MAIN[0]["count"])
    v.put("ex.lines2", COUNT[1]["count"])
    v.put("ex.lmax", LMAX)
    v.put("ex.crane", CRANE / 1000)
    v.put("ex.lap", 60)
    v.put("ex.step", 25)
    results = {}
    for o in LETTERS:
        for vid, _t, zones, split, full, lmax in VARIANTS:
            results[(o, vid)] = computed(model_path, [], measure, o, zones, CAGE, split, full, lmax)
    v.put("ex.stock", results[("A", "lt")]["stock"])
    # Today, for the comparison: the model's own cut, no segments.
    today = computed(model_path, [], measure, "C", MAIN, CAGE, "zone", "Top", LMAX)
    for d, kg in today["kgPerM"].items():
        v.put(f"kg.{d}", kg)

    def totals(o, vid, r):
        """Per pile: steel (kg), stock bars, offcut (m), each put under its key."""
        p = f"{o}.{vid}"
        n_bars = sum(g["lines"] * len(g["pieces"]) for g in r["groups"])
        cut = sum(g["lines"] * sum(x[3] for x in g["pieces"]) for g in r["groups"])
        kg = sum(g["lines"] * sum(x[3] / 1000 * r["kgPerM"][str(int(x[2]))] for x in g["pieces"])
                 for g in r["groups"])
        v.put(p + ".kg", round(kg, 1))
        v.put(p + ".bars", n_bars)
        v.put(p + ".cut", cut)
        v.put(p + ".off", (n_bars * r["stock"] - cut) / 1000)
        v.put(p + ".nseg", len(r["segments"]))
        for i, (a, b) in enumerate(r["segments"]):
            v.put(f"{p}.s{i}.a", _f(a))
            v.put(f"{p}.s{i}.b", _f(b))
            v.put(f"{p}.s{i}.len", _f(b - a))
        for gi, g in enumerate(r["groups"]):
            v.put(f"{p}.g{gi}.n", g["lines"])
            for pi, x in enumerate(g["pieces"]):
                v.put(f"{p}.g{gi}.p{pi}.a", _f(x[0]))
                v.put(f"{p}.g{gi}.p{pi}.b", _f(x[1]))
                v.put(f"{p}.g{gi}.p{pi}.cut", x[3])

    for (o, vid), r in results.items():
        if r["refused"]:
            v.put(f"{o}.{vid}.longest", float(r["refused"].split(":")[1]))
        else:
            totals(o, vid, r)
    # The page's claims, checked against the model before anything is drawn.
    if results[("B", "zt")]["segments"] != results[("A", "zt")]["segments"]:
        raise BuildError("B by zone is said to be A's, and the model differs")
    if results[("C", "lt")] != results[("B", "lt")]:
        raise BuildError("C by length is said to be B's, and the model differs")
    if not results[("B", "cr")]["refused"] or results[("A", "cr")]["refused"]:
        raise BuildError("the crane case is said to be refused by B only")
    if len(results[("C", "cc")]["segments"]) != 1 or len(results[("A", "cc")]["segments"]) != 2:
        raise BuildError("the count change is said to make one segment under C, two under A")

    def sh(key, digits=0):
        return v.show(key, digits)

    def t(key):
        return v.show(key, tag="tspan")

    def option(o, title, outcome, **kw):
        return Option(o, title, outcome, drawings(o), **kw)

    def drawings(o):
        parts = []
        for vid, title, zones, split, full, lmax in VARIANTS:
            r = results[(o, vid)]
            title = title.format(crane=sh("ex.crane"))
            if vid == "cc":
                title += (f": {sh('ex.lines')} T{sh('d.32')} to {sh('ex.zone')}, then "
                          f"{sh('ex.lines2')} T{sh('d.32')}")
            parts.append(f'<h3>{title}</h3>')
            if r["refused"]:
                parts.append(f'<p class="refused">Refused: the longest stock piece, '
                             f'{sh(o + "." + vid + ".longest")} mm, cannot fit a segment of '
                             f'{sh("ex.crane")} m. The engineer must type the crane\'s length '
                             f'as the stock length.</p>')
                continue
            parts.append(strip(v, o, vid, r))
        parts.append(table(o))
        return "".join(parts)

    def table(o):
        rows = []
        for vid, title, *_ in VARIANTS:
            r = results[(o, vid)]
            title = title.format(crane=sh("ex.crane")).replace(", FullSegment", ",")
            if vid == "cc":
                title = "Count-change cage, by zone, Top"
            p = f"{o}.{vid}"
            if r["refused"]:
                rows.append(f"<tr><td>{title}</td><td colspan=4>refused</td></tr>")
                continue
            rows.append(f"<tr><td>{title}</td><td>{sh(p + '.nseg')}</td><td>{sh(p + '.kg', 1)}</td>"
                        f"<td>{sh(p + '.bars')}</td><td>{sh(p + '.off', 2)}</td></tr>")
        return ('<table><thead><tr><th>Case</th><th>Segments</th><th>Steel, kg a pile</th>'
                '<th>Stock bars a pile</th><th>Offcut, m a pile</th></tr></thead><tbody>'
                + "".join(rows) + "</tbody></table>")

    def segs_text(o, vid):
        r = results[(o, vid)]
        return ", ".join(f"{sh(f'{o}.{vid}.s{i}.a')}–{sh(f'{o}.{vid}.s{i}.b')}"
                         for i in range(len(r["segments"])))

    def line_text(o, vid):
        r = results[(o, vid)]
        g = r["groups"][0]
        return "; ".join(f"T{sh('d.' + str(int(x[2])))} {sh(f'{o}.{vid}.g0.p{i}.cut')}"
                         for i, x in enumerate(g["pieces"]))

    A = option("A", "The segments first, the bars cut inside them",
               f"By length, Top: segments {segs_text('A', 'lt')}; each line {line_text('A', 'lt')}; "
               f"{sh('A.lt.kg', 1)} kg, {sh('A.lt.bars')} stock bars and {sh('A.lt.off', 2)} m of "
               f"offcut a pile. By zone, Top: segments {segs_text('A', 'zt')}. A crane of "
               f"{sh('ex.crane')} m works: {sh('A.cr.nseg')} segments, {sh('A.cr.kg', 1)} kg, "
               f"{sh('A.cr.off', 2)} m offcut. A count-change boundary is a joint "
               f"({sh('A.cc.nseg')} segments).",
               recommended=True,
               reason="One rule for both ways of splitting; it uses the equipment's full length, works "
                      "for a crane shorter than a stock bar, and with the length left blank (= the stock "
                      "length) and Top it gives today's bar lengths. Task A's draft rules (<cite>rules 6 and 7</cite>) are written to it.",
               source="The owner's #1222 -7891110755 point 1 (a maximum cage length, or by zone) and "
                      "-7891156898 point 4 (Top default, Bottom a choice); no source settles how they fit.")
    B = option("B", "By length, the stock cut first and the segments gather it; by zone as A",
               f"By length, Top: segments {segs_text('B', 'lt')}, today's bars; {sh('B.lt.kg', 1)} kg, "
               f"{sh('B.lt.bars')} stock bars, {sh('B.lt.off', 2)} m offcut a pile. No bar is cut "
               f"short, no lap is added. A crane of {sh('ex.crane')} m is refused. Two rules, one "
               f"for each way of splitting.")
    C = option("C", "The stock cut first in both ways",
               f"By length as B. By zone, a boundary is a joint only where the bar size changes: "
               f"the count-change cage stays {sh('C.cc.nseg')} segment of {sh('C.cc.s0.len')} mm, "
               f"{sh('C.cc.kg', 1)} kg a pile (the same steel as A's two segments, cut differently). "
               f"\u00abEach longitudinal zone starts a new cage\u00bb does not hold where only the "
               f"count changes.")
    if v.get("A.cc.kg") != v.get("C.cc.kg"):
        raise BuildError("the count-change cage's steel is said to be the same under A and C")
    title = ("<cite>#1222</cite>: how the cage split sits with FullSegment and the stock length")
    lead = (f"The worked example: a {sh('ex.cage')} mm cage, {sh('ex.lines')}T{sh('d.32')} from the top "
            f"to {sh('ex.zone')}, then {sh('ex.lines')}T{sh('d.25')} to the toe; lap {sh('ex.lap')}Ø; "
            f"stock {sh('ex.stock')} mm; longest segment {sh('ex.lmax')} mm. Each elevation is drawn "
            f"lying down, the cage's top at the left, levels in mm from the top. The top row is the "
            f"cage segments; the shaded band is a joint, where every bar is lapped. Under it, one bar "
            f"line, its pieces staggered, each with its cut length. The bar lines, the stock cut, the "
            f"{sh('ex.step')} mm rounding and the weights ({sh('kg.32', 2)} and {sh('kg.25', 2)} kg/m) come from "
            f"<code>tools/rebarx/pile_model.py</code>; the segment rule of each option is laid over it "
            f"in memory. Offcut = stock bars × stock length − cut length, with no offcut reused.")
    return title, lead, [A, B, C]


def strip(v: Values, o: str, vid: str, r: dict) -> str:
    """One elevation, lying down: the segments, the joints, and each group of bar lines."""
    p = f"{o}.{vid}"
    x0, width = 120.0, 960.0
    k = width / CAGE

    def x(mm):
        return x0 + mm * k

    def t(key):
        return v.show(key, tag="tspan")

    out, y = [], 16.0
    # The levels: every segment end.
    levels = sorted({(round(a, 3), f"{p}.s{i}.a") for i, (a, b) in enumerate(r["segments"])}
                    | {(round(b, 3), f"{p}.s{i}.b") for i, (a, b) in enumerate(r["segments"])})
    seen = []
    for mm, key in levels:
        if any(abs(mm - s) < 1 for s in seen):
            continue
        seen.append(mm)
        anchor = "start" if mm < 1 else ("end" if mm > CAGE - 1 else "middle")
        out.append(f'<line class="tick" x1="{x(mm):.1f}" y1="{y + 4:.1f}" x2="{x(mm):.1f}" y2="{y + 10:.1f}"/>'
                   f'<text x="{x(mm):.1f}" y="{y:.1f}" text-anchor="{anchor}">{t(key)}</text>')
    out.append(f'<text x="4" y="{y:.1f}">level, mm</text>')
    y += 14
    top = y
    segs = r["segments"]
    for i, (a, b) in enumerate(segs):
        yy = y + (i % 2) * 22
        out.append(f'<rect class="segment" x="{x(a):.1f}" y="{yy:.1f}" width="{(b - a) * k:.1f}" height="18"/>'
                   f'<text x="{(x(a) + x(b)) / 2:.1f}" y="{yy + 13:.1f}" text-anchor="middle">'
                   f'segment {t(f"{p}.s{i}.len")}</text>')
    out.append(f'<text x="4" y="{y + 24:.1f}">cage segments</text>')
    y += 52
    for gi, g in enumerate(r["groups"]):
        out.append(f'<text x="4" y="{y + 24:.1f}">{t(f"{p}.g{gi}.n")} bar lines</text>')
        for pi, piece in enumerate(g["pieces"]):
            a, b, d, _cut = piece
            row = pi % 2
            yy = y + row * 28
            out.append(f'<text x="{(x(a) + x(b)) / 2:.1f}" y="{yy + 10:.1f}" text-anchor="middle">'
                       f'T{t("d." + str(int(d)))} · {t(f"{p}.g{gi}.p{pi}.cut")}</text>'
                       f'<line class="bar{int(d)}" x1="{x(a):.1f}" y1="{yy + 16:.1f}" '
                       f'x2="{x(b):.1f}" y2="{yy + 16:.1f}"/>')
        y += 64
    bottom = y - 6
    for i in range(1, len(segs)):
        a, b = segs[i][0], segs[i - 1][1]
        out.insert(0, f'<rect class="joint" x="{x(a):.1f}" y="{top:.1f}" width="{(b - a) * k:.1f}" '
                      f'height="{bottom - top:.1f}"/>'
                      f'<line class="jointline" x1="{x(a):.1f}" y1="{top:.1f}" x2="{x(a):.1f}" y2="{bottom:.1f}"/>'
                      f'<line class="jointline" x1="{x(b):.1f}" y1="{top:.1f}" x2="{x(b):.1f}" y2="{bottom:.1f}"/>')
    out.append(f'<text x="{x0:.1f}" y="{bottom + 14:.1f}">top (cut-off)</text>'
               f'<text x="{x0 + width:.1f}" y="{bottom + 14:.1f}" text-anchor="end">toe</text>')
    return (f'<svg viewBox="0 0 {x0 + width + 12:.0f} {bottom + 20:.0f}" role="img" '
            f'aria-label="option {o}, {vid}">' + "".join(out) + "</svg>")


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
        title, lead, options = question(model, values)
    heard = list(dict.fromkeys(str(w.message).strip() for w in said))
    check_options(options)
    page = TEMPLATE.read_text(encoding="utf-8")
    for name, text in {
        "LANG": LANG, "DIR": DIR, "PAGE_TITLE": html.escape(plain(title)),
        "TITLE": title, "LEAD": lead, "OPTIONS": "".join(card(o) for o in options),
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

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


# ---- QUESTION: rewrite this part for the decision at hand --------------------------------
LANG, DIR = "ar", "rtl"
WORDS = {
    "recommended": "موصى به",
    "own": "التوصية رأي الجلسة.",
    "section": "الجزء {letter} في الصفحة.",
}
N, BAR, CAGE, STOCK, LAP, PITCH = 20, 25.0, 18000.0, 12000.0, 1500.0, 150.0


def measure(m: types.ModuleType, minimum: float) -> dict:
    """The pile Ø1200, 20 H25 in an 18 m cage: its schedule's steel, its stock lap, and S-01's reading at that lap
    against `minimum`."""
    case = m.d1000_count_drop()
    case["preferences"].update(lapLongitudinal=60.0, lapSpiral=48.0, lapRing=48.0, projection=40.0, cover=100.0,
                               minClearSpacing=minimum, bottomCover=100.0, roundAsCode=True, embedment=100.0,
                               barShapeReference="Bs8666Of2020", stockLength=STOCK)
    case["types"][0].update(diameter=1200.0, cageLength=CAGE, cover=100.0, bottomCover=100.0)
    case["longitudinal"] = [{"type": "D1000", "from": 0.0, "to": CAGE, "count": N, "bar": BAR}]
    case["spiral"] = [{"type": "D1000", "from": 0.0, "to": CAGE, "bar": 12.0, "pitch": PITCH}]
    case["ring"] = [{"type": "D1000", "from": 0.0, "to": CAGE, "bar": 20.0, "spacing": 2000.0}]
    for pile in case["piles"]:
        pile["toe"] = pile["cutOff"] - (CAGE + 100.0) / 1000.0
    result = m.schedule(case)
    assert not [i for i in result["issues"] if i["severity"] == "Error"]
    bars = [b for b in result["types"][0]["bars"] if b["role"].lower().startswith("long")]
    pieces = m.stock_pieces(-1000.0, CAGE, STOCK, 60.0 * BAR)
    assert pieces == [(-1000.0, 11000.0), (9500.0, CAGE)], pieces
    spacing = [i for i in result["issues"] if i["rule"] == "S-01"]
    Di = 1200.0 - 2 * 100.0 - 2 * 12.0
    chord = (Di - BAR) * math.sin(math.pi / N)
    for i in (x["data"] for x in spacing):
        assert abs(i["clear"] - (chord - 2 * BAR)) < 0.05 and (i["from"], i["to"]) == (9500.0, 11000.0), i
    return {"warned": len(spacing), "zone": chord - BAR, "one": chord - 2 * BAR, "half": chord - 1.5 * BAR,
            "main": sum(b["kgTotal"] for b in bars) / bars[0]["piles"], "bars": sum(b["perPile"] for b in bars)}


def question(model_path: pathlib.Path, v: Values) -> tuple[str, str, list[Option]]:
    at = {"A": computed(model_path, [], measure, 80.0), "C": computed(model_path, [], measure, 100.0)}
    assert at["A"]["warned"] == 0 and at["C"]["warned"] == 1
    base, stagger = at["C"], 1.3 * LAP
    for name, value in (("n", N), ("d", BAR), ("D", 1200), ("cage", CAGE), ("stock", STOCK), ("lap", LAP), ("limit", 100),
                        ("lapLimit", 80), ("agg", 20), ("zone", base["zone"]), ("main", base["main"]), ("bars", base["bars"]),
                        ("zero", 0), ("half", N // 2), ("times", 1.3), ("one", 1), ("two", 2)):
        v.put(f"case.{name}", value)
    top, foot, start = -1000.0, STOCK - 1000.0, STOCK - 1000.0 - LAP
    for o in "ABC":
        move = stagger if o == "B" else 0.0
        for name, value in (("clear", base["half"] if o == "B" else base["one"]), ("foot", foot), ("start", start),
                            ("foot2", foot - move), ("start2", start - move), ("cage1", foot - top),
                            ("cage2", CAGE - (start - move)), ("bare", foot - (start - move))):
            v.put(f"{o}.{name}", value)
    v.put("B.move", stagger)
    v.put("case.cage2", v.get("A.cage2"))
    v.put("case.bare", v.get("A.bare"))
    v.put("B.middle", STOCK + stagger)
    # the main steel is the same: each line still has one lap of the same length
    assert (foot - top) + (CAGE - start) == (foot - stagger - top) + (CAGE - (start - stagger))
    s = lambda k, d=0: v.show(k, d)
    options = [
        Option("A", "الوصلات كلها عند وصلة القفص، والحد عندها حسب الكود",
               f"المسافة الصافية عند الوصلة {s('A.clear', 1)} مم. الكود الأوروبي للخوازيق بيطلب {s('case.limit')} مم، وبيسمح بـ {s('case.lapLimit')} "
               f"عند الوصلة لو أكبر زلط {s('case.agg')} مم أو أقل. يعني <b>مقبول، من غير تحذير</b>. <br>"
               f"RebarX يسأل عن مقاس الزلط في Settings. لو الخانة فاضية، يفضل على {s('case.limit')}. ولو المسافة أقل من الحد، يحذرك.",
               drawing(v, "A"), recommended=True,
               reason="القفص يفضل زي ما اتفقنا، ومفيش سيخ بيعدي وصلة القفص غير بوصلته. "
                      "والحد من الكود الأوروبي للخوازيق.", source="EN 1536:2010+A1:2015, 7.5.2.6 / 7.5.2.7"),
        Option("B", "نص الأسياخ وصلته أعلى من النص التاني",
               f"المسافة الصافية تبقى {s('B.clear', 1)} مم، يعني مقبول حتى على {s('case.limit')}. <br>"
               f"بس القفص التحتاني يطول لـ {s('B.cage2')} مم بدل {s('case.cage2')}، ورأسه من غير كانة حلزونية {s('B.bare')} مم بدل {s('case.bare')}. "
               f"ولو الخازوق أكتر من قفصين، القفص اللي في النص يوصل {s('B.middle')} مم، أطول من حد الونش {s('case.stock')}.",
               drawing(v, "B")),
        Option("C", "الوصلات كلها عند وصلة القفص، والحد ثابت، زي النهارده",
               f"المسافة الصافية {s('C.clear', 1)} مم، أقل من {s('case.limit')}، فـ RebarX <b>بيحذر</b> حتى لو الزلط صغير والكود سامح. "
               "المهندس يغير التسليح، أو يتجاهل التحذير.", drawing(v, "C")),
    ]
    title = "عند وصلة القفص: المسافة بين الأسياخ نحكم عليها إزاي؟"
    lead = (f"المتفق عليه ثابت: الونش هو اللي بيحدد طول القفص، والخانة الفاضية يعني {s('case.stock')} مم. "
            f"فكل الأسياخ بتتوصل عند وصلة القفص، ومكان كل سيخ يبقى فيه سيخين، والمسافة بينهم تضيق. "
            f"المثال: خازوق قطره {s('case.D')}، فيه {s('case.n')} سيخ قطر {s('case.d')}، وقفصه {s('case.cage')} مم. "
            f"المسافة الصافية فوق وتحت الوصلة {s('case.zone', 1)} مم. "
            f"الحديد الرئيسي واحد في الكل: {s('case.main', 1)} كجم و{s('case.bars')} سيخ للخازوق.")
    return title, lead, options


def drawing(v: Values, o: str) -> str:
    """The pile's two cages with the joint, and beside them the section cut in the lap: a place where bars lap holds two
    bars side by side, as the sheet draws them, and the gap between two places is marked."""
    k, y0, left, wide = 0.0218, 58.0, 66.0, 52.0
    g = lambda name: v.get(f"{o}.{name}")
    show = lambda name, d=0: v.show(f"{o}.{name}", d, tag="tspan")
    y = lambda depth: y0 + (depth + 1000.0) * k
    text = lambda x, at, t, anchor="start", colour="ink": (
        f'<text x="{x:.1f}" y="{at:.1f}" text-anchor="{anchor}" style="fill:var(--{colour})">{t}</text>')
    out = [f'<svg viewBox="0 0 440 500" role="img" aria-label="option {o}">',
           f'<rect class="concrete" x="{left}" y="{y(0):.1f}" width="{wide}" height="{(CAGE + 100) * k:.1f}"/>']
    bands = [("start", "foot")] + ([("start2", "foot2")] if o == "B" else [])
    for a, b in bands:
        out.append(f'<rect x="{left - 5}" y="{y(g(a)):.1f}" width="{wide + 10}" height="{(g(b) - g(a)) * k:.1f}" '
                   f'fill="var(--measure)" fill-opacity="0.22" stroke="var(--measure)" stroke-width="1"/>')
        out.append(text(left - 9, y(g(a)) + (8 if o == "B" and a == "start" else 3), show(a), "end", "measure"))
        out.append(text(left - 9, y(g(b)) + (-3 if b == "foot2" else 6), show(b), "end", "measure"))
    for i, x in enumerate((7.0, 19.0, 31.0, 43.0)):
        f, st = (g("foot2"), g("start2")) if o == "B" and i % 2 else (g("foot"), g("start"))
        out.append(f'<path d="M{left + x:.1f} {y(-1000.0):.1f}V{y(f):.1f}" stroke="var(--ink)" stroke-width="2"/>')
        out.append(f'<path d="M{left + x + 3:.1f} {y(st):.1f}V{y(CAGE):.1f}" stroke="var(--steel)" stroke-width="2"/>')
    for x, a, b, name, colour in ((left + wide + 14, -1000.0, g("foot"), "cage1", "ink"),
                                  (left + wide + 24, g("start2"), CAGE, "cage2", "steel")):
        out.append(f'<path d="M{x - 4:.1f} {y(a):.1f}H{x + 4:.1f}M{x:.1f} {y(a):.1f}V{y(b):.1f}M{x - 4:.1f} {y(b):.1f}H{x + 4:.1f}" '
                   f'fill="none" stroke="var(--{colour})" stroke-width="1.4"/>')
    out.append(text(left + wide + 24, y(3000.0), "CAGE " + v.show("case.one", tag="tspan"), colour="ink"))
    out.append(text(left + wide + 24, y(3000.0) + 15, show("cage1"), colour="ink"))
    out.append(text(left + wide + 34, y(15500.0), "CAGE " + v.show("case.two", tag="tspan"), colour="steel"))
    out.append(text(left + wide + 34, y(15500.0) + 15, show("cage2"), colour="steel"))
    out.append(text(left - 9, y(0) + 4, v.show("case.zero", tag="tspan"), "end"))
    out.append(text(left - 9, y(CAGE) + 4, v.show("case.cage", tag="tspan"), "end"))
    # the section in the lap, at its own scale
    cx, cy, q = 326.0, 235.0, 0.165
    R = (1200.0 - 200.0 - 24.0 - BAR) / 2.0
    out.append(f'<circle class="concrete" cx="{cx}" cy="{cy}" r="{600 * q:.1f}"/>')
    out.append(f'<circle cx="{cx}" cy="{cy}" r="{494 * q:.1f}" fill="none" stroke="var(--ink)" stroke-width="1.6"/>')
    touch = 2 * math.asin(BAR / (2 * R))
    edges = []
    for i in range(N):
        place = -math.pi / 2 + 2 * math.pi * (i - 0.5) / N
        two = o != "B" or i % 2 == 0
        for turn, colour in (((-touch / 2, "ink"), (touch / 2, "steel")) if two else ((0.0, "ink"),)):
            out.append(f'<circle cx="{cx + R * q * math.cos(place + turn):.2f}" cy="{cy + R * q * math.sin(place + turn):.2f}" '
                       f'r="{BAR / 2 * q + 0.6:.2f}" fill="var(--{colour})"/>')
        if i < 2:
            edges.append((place, touch if two else touch / 2))
    a, b = edges[0][0] + edges[0][1], edges[1][0] - edges[1][1]
    outer = 600 * q + 7
    point = lambda angle, r: f"{cx + r * math.cos(angle):.1f} {cy + r * math.sin(angle):.1f}"
    out.append(f'<path d="M{point(a, R * q)}L{point(a, outer)}M{point(b, R * q)}L{point(b, outer)}" stroke="var(--measure)" stroke-width="1.2"/>')
    out.append(text(cx, cy - outer - 8, show("clear", 1), "middle", "measure"))
    out.append(text(cx, cy + 4, "SECTION AT LAP", "middle"))
    out.append(text(left + wide / 2, 22, "TWO CAGES", "middle"))
    return "".join(out) + "</svg>"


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

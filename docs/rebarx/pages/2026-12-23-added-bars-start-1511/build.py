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


def measure(m: types.ModuleType, added: str, cage: float, change: float) -> dict:
    """The main bars of a Ø1200 pile with 10H25 down to `change` and 20H25 from there to the cage's foot, for one choice of
    AddedBarsStart, with a new project's other settings. The page draws one bar line of each kind; the model gives the
    marks, the lengths and the weight."""
    case = m.d1000_count_drop()
    case["preferences"].update(lapLongitudinal=60.0, projection=40.0, addedBarsStart=added, cover=75.0, bottomCover=75.0,
                               minClearSpacing=100.0, roundAsCode=True, barShapeReference="Bs8666Of2020", embedment=100.0)
    case["types"][0].update(diameter=1200.0, cageLength=cage, cover=75.0, bottomCover=75.0)
    case["longitudinal"] = [{"type": "D1000", "from": 0.0, "to": change, "count": 10, "bar": 25.0},
                            {"type": "D1000", "from": change, "to": cage, "count": 20, "bar": 25.0}]
    case["spiral"] = [{"type": "D1000", "from": 0.0, "to": cage, "bar": 12.0, "pitch": 150.0}]
    case["ring"] = []
    for pile in case["piles"]:
        pile["toe"] = pile["cutOff"] - (cage + 75.0) / 1000.0
    result = m.schedule(case)
    assert not [i for i in result["issues"] if i["severity"] == "Error"], result["issues"]
    bars = [b for b in result["types"][0]["bars"] if b["role"].lower().startswith("long")]
    groups, chains = m.runs([z for z in case["longitudinal"]], cage, case["preferences"], 12000.0, 25)
    start = chains[-1][0][0]
    out = {"cage": cage, "change": change, "above": 10, "below": 20, "added": 10, "bar": 25.0, "lap": 1500.0, "dia": 1200.0,
           "start": start, "projection": -bars[0]["from"], "stock": 12000.0, "marks": len(bars),
           "bars": sum(b["perPile"] for b in bars), "kg": sum(b["kgTotal"] for b in bars) / bars[0]["piles"],
           "notices": sum(i["rule"] == "K-04" for i in result["issues"])}
    old = [b for b in bars if b["from"] < 0]
    new = [b for b in bars if b["from"] >= 0]
    assert len(old) == 2 and 1 <= len(new) <= 2 and all(b["perPile"] == 10 for b in bars) and new[0]["from"] == start
    for name, group in (("old", old), ("new", new)):
        for i, b in enumerate(group, 1):
            out[f"{name}{i}"], out[f"{name}{i}mark"] = b["length"], int(b["mark"][-2:])
    # The drawn pieces' ends and the model's lengths agree: every lap is 60d.
    assert abs(old[0]["length"] + old[1]["length"] - 1500 - (cage + out["projection"])) < 25
    assert abs(sum(b["length"] for b in new) - 1500 * (len(new) - 1) - (cage - start)) < 25
    return out


def question(model_path: pathlib.Path, v: Values) -> tuple[str, str, list[Option]]:
    for o, added in (("A", "AtZoneTop"), ("B", "OneLapAbove")):
        for prefix, cage, change in (("", 18000.0, 7000.0), ("two_", 20000.0, 6000.0)):
            for name, value in computed(model_path, [], measure, added, cage, change).items():
                v.put(f"{o}.{prefix}{name}", value)
    for name in ("cage", "change", "above", "below", "added", "bar", "dia", "two_cage", "two_change"):
        assert v.get(f"A.{name}") == v.get(f"B.{name}")
        v.put(f"case.{name}", v.get(f"A.{name}"))
    v.put("case.saved", v.get("B.kg") - v.get("A.kg"))
    v.put("case.two_saved", v.get("B.two_kg") - v.get("A.two_kg"))
    assert v.get("A.two_bars") == v.get("B.two_bars") and v.get("A.two_marks") == v.get("B.two_marks")
    v.put("case.zero", 0)
    s = lambda k, d=0: v.show(k, d)
    options = [
        Option("A", "من أول الجزء اللي زاد فيه الحديد",
               f"السيخ الزيادة يبدأ عند {s('A.start')} مم بالظبط، وييجي قطعة واحدة طولها {s('A.new1')} مم. "
               f"الأسياخ الطولية للخازوق: {s('A.bars')} قطعة بـ {s('A.marks')} علامات، ووزنها {s('A.kg', 1)} كجم.",
               elevation(v, "A"), recommended=True,
               reason="ده نفس منطق إجابتك في #1494 لما الأسياخ تقل: حدود الجزء جاية من رسمة المصمم، وطول الرباط محسوب فيها. "
                      "فلو زودنا وصلة كمان نبقى حسبناه مرتين.".replace("#1494", "<cite>#1494</cite>")),
        Option("B", "وصلة واحدة قبل الجزء، زي دلوقتي",
               f"السيخ الزيادة يبدأ عند {s('B.start')} مم، يعني أعلى من الجزء بـ {s('B.lap')} مم. "
               f"طوله الكلي عدى سيخ المخزن ({s('B.stock')} مم)، فبقى قطعتين: {s('B.new1')} و{s('B.new2')} مم، وبينهم وصلة. "
               f"الأسياخ الطولية: {s('B.bars')} قطعة بـ {s('B.marks')} علامات، ووزنها {s('B.kg', 1)} كجم.",
               elevation(v, "B")),
    ]
    title = "لما عدد الأسياخ يزيد لتحت: السيخ الزيادة يبدأ منين؟"
    lead = (f"المثال: خازوق قطر {s('case.dia')} مم وقفصه {s('case.cage')} مم. فيه {s('case.above')} أسياخ قطر {s('case.bar')} من فوق، "
            f"وعند {s('case.change')} مم بيبقوا {s('case.below')}. الأزرق هو الـ {s('case.added')} أسياخ الزيادة، والتاني هو النازل من فوق. "
            f"الفرق هنا {s('case.saved', 1)} كجم في الخازوق الواحد. "
            f"في مثال تاني (قفص {s('case.two_cage')} مم والزيادة عند {s('case.two_change')} مم) عدد القطع والعلامات ما بيتغيرش، والفرق {s('case.two_saved', 1)} كجم بس. "
            "السؤال عن الاختيار اللي أي مشروع جديد يبدأ بيه. الاختيارين هيفضلوا موجودين في Settings. "
            "لو رسمة المصمم بتحدد أول منسوب محتاج الحديد من غير طول رباط، يبقى B هو الصح للمشروع ده.")
    return title, lead, options


def elevation(v: Values, o: str) -> str:
    """The pile's main bars on its elevation, to scale down the page: one bar line that comes from above, in ink, and one
    added, in the steel colour. A lap is drawn as two lines side by side."""
    k, top, left, right = 0.0215, 46.0, 120.0, 250.0
    g = lambda name: v.get(f"{o}.{name}")
    y = lambda depth: top + (depth + g("projection")) * k
    line = lambda x, a, b, colour: f'<path d="M{x} {y(a):.1f}V{y(b):.1f}" stroke="var(--{colour})" stroke-width="3.4" fill="none"/>'
    t = lambda x, yy, text, anchor="start", colour="ink": (
        f'<text x="{x}" y="{yy:.1f}" text-anchor="{anchor}" style="fill:var(--{colour})">{text}</text>')
    show = lambda name, d=0: v.show(f"{o}.{name}", d, tag="tspan")
    name = lambda part: f'{show("added")} H{show("bar")} · L = {show(part)}'
    out = [f'<svg viewBox="0 0 420 480" role="img" aria-label="option {o}">',
           f'<rect class="concrete" x="{left}" y="{y(0):.1f}" width="{right - left}" height="{(g("cage") + 75) * k:.1f}"/>']
    # the zone's top, across the pile
    zone = y(g("change"))
    out.append(f'<path d="M{left - 34} {zone:.1f}H{right + 20}" stroke="var(--measure)" stroke-width="1.4" stroke-dasharray="6 4" fill="none"/>')
    out.append(t(left - 38, zone + 4, show("change"), "end", "measure"))
    out.append(t(left - 38, y(0) + 4, v.show("case.zero", tag="tspan"), "end"))
    out.append(t(left - 38, y(g("cage")) + 4, show("cage"), "end"))
    # the bar line that comes from above
    x = left + 34
    first = -g("projection") + g("old1")
    out += [line(x, -g("projection"), first, "ink"), line(x + 6, first - g("lap"), g("cage"), "ink")]
    # the added bar line
    x = right - 40
    pieces = 2 if f"{o}.new2" in v else 1
    if pieces == 1:
        assert abs(g("start") + g("new1") - g("cage")) < 25
        out.append(line(x, g("start"), g("cage"), "steel"))
        out.append(t(right + 24, (y(g("start")) + y(g("cage"))) / 2, name("new1"), colour="steel"))
    else:
        end = g("start") + g("new1")
        out += [line(x, g("start"), end, "steel"), line(x + 6, end - g("lap"), g("cage"), "steel")]
        out.append(t(right + 24, (zone + y(end)) / 2, name("new1"), colour="steel"))
        out.append(t(right + 24, y(g("cage") - g("new2") / 2) + 4, name("new2"), colour="steel"))
    if g("start") < g("change"):
        a, b, d = y(g("start")), zone, right + 12
        out.append(f'<path d="M{x + 4} {a:.1f}H{d + 6}M{d} {a:.1f}V{b:.1f}" stroke="var(--measure)" stroke-width="1.4" fill="none"/>')
        out.append(t(d + 12, (a + b) / 2 + 4, "LAP " + show("lap"), colour="measure"))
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

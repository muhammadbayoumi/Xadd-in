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
STOCK = 12000.0


def measure(m: types.ModuleType, cage: float, change: float, split: bool) -> dict:
    """One pile of Ø1200 with 12 H25, or 12 H20 from `change` down where it is not 0, as cases 02 and 04 are. The model
    gives the whole schedule with the cage in one piece. With `split`, the cage has one joint, at its first main lap, and
    the spiral is cut at it by the owner's answers on #1222: the upper cage's runs to the foot of its main bars and one
    spiral lap further, with no closing turns there, and the lower cage's starts at that foot."""
    case = m.d1000_count_drop()
    case["preferences"].update(lapLongitudinal=60.0, lapSpiral=48.0, lapRing=48.0, projection=40.0, cover=100.0,
                               minClearSpacing=100.0, bottomCover=100.0, roundAsCode=True, embedment=100.0,
                               barShapeReference="Bs8666Of2020", stockLength=STOCK)
    case["types"][0].update(diameter=1200.0, cageLength=cage, cover=100.0, bottomCover=100.0)
    zones = [(0.0, change, 25.0), (change, cage, 20.0)] if change else [(0.0, cage, 25.0)]
    case["longitudinal"] = [{"type": "D1000", "from": a, "to": b, "count": 12, "bar": d} for a, b, d in zones]
    case["spiral"] = [{"type": "D1000", "from": 0.0, "to": cage, "bar": 12.0, "pitch": 150.0}]
    case["ring"] = [{"type": "D1000", "from": 0.0, "to": cage, "bar": 20.0, "spacing": 2000.0}]
    for pile in case["piles"]:
        pile["toe"] = pile["cutOff"] - (cage + 100.0) / 1000.0
    result = m.schedule(case)
    assert not [i for i in result["issues"] if i["severity"] == "Error"], result["issues"]
    bars = result["types"][0]["bars"]
    piles = bars[0]["piles"]
    role = lambda word: [b for b in bars if b["role"].lower().startswith(word)]
    main, spiral, rings = role("long"), role("spiral"), role("ring")
    assert len(main) == 2 and main and spiral and rings
    lines = m.runs(case["longitudinal"], cage, case["preferences"], STOCK, 25)[1]
    pieces = [p for a, b, d, *_ in lines[0] for p in m.stock_pieces(a, b, STOCK, 60.0 * d)]
    assert len(pieces) == 2
    (top, foot), (start, end) = pieces
    assert end == cage and foot - start == 1500.0
    ds, pitch, A = 12.0, 150.0, spiral[0]["A"]
    turn = math.hypot(math.pi * (A - ds), pitch)
    cut = lambda turns, more: m.pieces(turns * turn + more, STOCK, 48.0 * ds, 25)
    kg = lambda full, last: (full * STOCK + last) / 1000.0 * m.kg_per_m(ds)
    first = 75.0
    whole = cut((cage - first) / pitch + 3.0, 0.0)
    assert whole[0] == sum(b["perPile"] for b in spiral), (whole, spiral)
    assert abs(kg(*whole[1:]) - sum(b["kgTotal"] for b in spiral) / piles) < 0.05
    parts = [cut((foot - first) / pitch + 1.5, 48.0 * ds), cut((cage - foot) / pitch + 1.5, 0.0)] if split else [whole]
    steel = sum(b["kgTotal"] for b in bars) / piles - kg(*whole[1:]) + sum(kg(*p[1:]) for p in parts)
    out = {"cage": cage, "top": -top, "foot": foot, "start": start, "lap": foot - start, "whole": cage - top,
           "cages": 2 if split else 1, "joints": 1 if split else 0, "cage1": foot - top, "cage2": cage - start,
           "main": sum(b["perPile"] for b in main), "spiral": sum(p[0] for p in parts),
           "steel": steel, "change": change, "stock": STOCK}
    out["pieces"] = out["main"] + out["spiral"] + sum(b["perPile"] for b in rings)
    return out


def question(model_path: pathlib.Path, v: Values) -> tuple[str, str, list[Option]]:
    # which of the two piles each option splits: the 18 m one of one size, the 9 m one that changes size
    for o, splits in (("A", (True, False)), ("B", (True, True)), ("C", (False, True))):
        for pile, cage, change, split in (("long", 18000.0, 0.0, splits[0]), ("short", 9000.0, 5000.0, splits[1])):
            for name, value in computed(model_path, [], measure, cage, change, split).items():
                v.put(f"{o}.{pile}_{name}", value)
    v.put("case.zero", 0)
    v.put("case.bar1", 25)
    v.put("case.bar2", 20)
    for name in ("long_cage", "short_cage", "short_change", "long_whole", "short_whole", "long_stock", "long_main"):
        assert v.get(f"A.{name}") == v.get(f"C.{name}") == v.get(f"B.{name}")
        v.put(f"case.{name}", v.get(f"A.{name}"))
    steels = [abs(v.get(f"{a}.{p}_steel") - v.get(f"{b}.{p}_steel")) for p in ("long", "short") for a in "ABC" for b in "ABC"]
    v.put("case.most", max(steels))
    s = lambda k, d=0: v.show(k, d)

    def told(o: str, pile: str, name: str) -> str:
        g = f"{o}.{pile}_"
        if v.get(g + "cages") == 1:
            how = f"قفص واحد طوله {s(g + 'whole')} مم، من غير وصلة قفص"
        else:
            how = (f"قفصين، {s(g + 'cage1')} و{s(g + 'cage2')} مم، والوصلة بينهم من {s(g + 'start')} لحد {s(g + 'foot')}")
        return f"<b>{name}:</b> {how}. {s(g + 'pieces')} قطعة حديد، {s(g + 'steel', 1)} كجم."

    long, short = f"قفص {s('case.long_cage')}", f"قفص {s('case.short_cage')}"
    both = lambda o: (told(o, "long", long.replace("case.", f"{o}.")) + " <br>" + told(o, "short", short.replace("case.", f"{o}.")))
    options = [
        Option("A", "على طول السيخ: القفص الطويل بس هو اللي يتقسم",
               both("A") + " <br>لو القفص كله مش أطول من سيخ المخزن، ينزل قطعة واحدة حتى لو القطر اتغير. "
               "ولو أطول، يتقسم عند وصلات الأسياخ، وعند تغيير القطر كمان.",
               drawing(v, "A"), recommended=True,
               reason="ده أقرب لكلامك إن القفص بيركب بطول السيخ الرئيسي، وما بيقسمش قفص قصير من غير داعي. "
                      "<b>بس ده بيغير جزء من إجابتك يوم <time>21 ديسمبر</time>:</b> إنت اخترت «ج»، يعني تغيير القطر يبقى وصلة قفص. "
                      "مع A ده مش هيحصل في القفص القصير."),
        Option("B", "الاتنين: عند تغيير القطر، وعلى طول السيخ",
               both("B") + " <br>إجابتك يوم <time>21 ديسمبر</time> تفضل زي ما هي، ويزيد عليها إن القفص الأطول من السيخ يتقسم. "
               "القفص القصير اللي قطره بيتغير ينزل على مرتين.", drawing(v, "B")),
        Option("C", "عند تغيير القطر بس، زي إجابتك يوم <time>21 ديسمبر</time>",
               both("C") + " <br>القفص الطويل اللي قطره ثابت يتحسب حتة واحدة، فحديد الكانة الحلزونية فيه "
               "مش هيراعي أي وصلة قفص.", drawing(v, "C")),
    ]
    title = "لو خانة أطول قفص فاضية: RebarX يقسم القفص إزاي؟"
    lead = ("<b>الصفحة دي اتلغت.</b> إنت قلت «ما القفص مربوط بحدود الونش»، فحدود الونش هي اللي بتقسم القفص، مش تغيير القطر. محفوظة للرجوع بس. <a href='rev-1.html' style='color:var(--accent)'>النسخة الأولى</a><br>"
            f"السؤال ده بس لما المستخدم يسيب الخانة فاضية. لو كتب طول، RebarX يمشي عليه. "
            f"المثالين: خازوق قفصه {s('case.long_cage')} مم وقطر أسياخه ثابت، وخازوق قفصه {s('case.short_cage')} مم وقطر الأسياخ بيتغير عند {s('case.short_change')}. "
            f"الأسياخ داخلة كمان في الهامة، فالطول الكلي {s('case.long_whole')} و{s('case.short_whole')} مم، وسيخ المخزن {s('case.long_stock')}. "
            f"الأزرق هو القفص التحتاني، والأحمر مكان الوصلة بين القفصين. "
            f"الوزن تقريبًا واحد في الكل: أكبر فرق {s('case.most', 1)} كجم في الخازوق. الفرق الحقيقي في عدد مرات التركيب ومكان الوصلات.")
    return title, lead, options


def drawing(v: Values, o: str) -> str:
    """Both piles' cages on one scale: the upper cage in ink, the lower in the steel colour, each with its own main bars
    and spiral, the joint's lap band between them, and a line beside the pile for each cage's reach."""
    k, y0 = 0.0218, 58.0
    out = [f'<svg viewBox="0 0 440 500" role="img" aria-label="option {o}">']
    text = lambda x, y, t, anchor="start", colour="ink": (
        f'<text x="{x:.1f}" y="{y:.1f}" text-anchor="{anchor}" style="fill:var(--{colour})">{t}</text>')
    for pile, left in (("long", 62.0), ("short", 282.0)):
        g = lambda name: v.get(f"{o}.{pile}_{name}")
        show = lambda name: v.show(f"{o}.{pile}_{name}", tag="tspan")
        y = lambda depth: y0 + (depth + g("top")) * k
        wide, two = 46.0, g("cages") == 2
        out.append(f'<rect class="concrete" x="{left}" y="{y(0):.1f}" width="{wide}" height="{(g("cage") + 100) * k:.1f}"/>')
        if two:
            out.append(f'<rect x="{left - 5}" y="{y(g("start")):.1f}" width="{wide + 10}" height="{g("lap") * k:.1f}" '
                       f'fill="var(--measure)" fill-opacity="0.22" stroke="var(--measure)" stroke-width="1"/>')
        # the spirals: the upper cage's down to the foot of its bars, the lower cage's from there
        turns = []
        for a, b, colour in ([(75.0, g("foot"), "ink"), (g("foot"), g("cage"), "steel")] if two else [(75.0, g("cage"), "ink")]):
            step, d, up = 300.0, a, False
            path = f"M{left + 7:.1f} {y(a):.1f}"
            while d + step <= b + 1e-6:
                d, up = d + step, not up
                path += f"L{left + (wide - 7 if up else 7):.1f} {y(d):.1f}"
            turns.append(f'<path d="{path}" fill="none" stroke="var(--{colour})" stroke-width="0.8"/>')
        out += turns
        # the main bars: a line at each side for each piece; where the pieces belong to two cages they take its colour
        for x, inward in ((left + 7, 3.2), (left + wide - 7, -3.2)):
            out.append(f'<path d="M{x:.1f} {y(-g("top")):.1f}V{y(g("foot")):.1f}" stroke="var(--ink)" stroke-width="2.4"/>')
            out.append(f'<path d="M{x + inward:.1f} {y(g("start")):.1f}V{y(g("cage")):.1f}" '
                       f'stroke="var(--{"steel" if two else "ink"})" stroke-width="2.4"/>')
        # the cages' reach
        reach = ([(1, -g("top"), g("foot"), "cage1", "ink", 14), (2, g("start"), g("cage"), "cage2", "steel", 22)] if two
                 else [(1, -g("top"), g("cage"), "whole", "ink", 14)])
        for n, a, b, name, colour, off in reach:
            x = left + wide + off
            out.append(f'<path d="M{x - 4:.1f} {y(a):.1f}H{x + 4:.1f}M{x:.1f} {y(a):.1f}V{y(b):.1f}M{x - 4:.1f} {y(b):.1f}H{x + 4:.1f}" '
                       f'fill="none" stroke="var(--{colour})" stroke-width="1.4"/>')
            v.put(f"{o}.{pile}_n{n}", n)
            middle = (y(a) + y(b)) / 2
            out.append(text(x + 9, middle, f"CAGE {show(f'n{n}')}", colour=colour))
            out.append(text(x + 9, middle + 15, show(name), colour=colour))
        # the levels
        out.append(text(left - 9, y(0) + 4, v.show("case.zero", tag="tspan"), "end"))
        out.append(text(left - 9, y(g("cage")) + 4, show("cage"), "end"))
        if two:
            out.append(text(left - 9, y(g("start")) + 2, show("start"), "end", "measure"))
            out.append(text(left - 9, y(g("foot")) + 7, show("foot"), "end", "measure"))
        size = "H" + v.show("case.bar1", tag="tspan") + ("" if pile == "long" else " / H" + v.show("case.bar2", tag="tspan"))
        out.append(text(left + wide / 2, 22, size, "middle"))
        out.append(text(left + wide / 2, 40, "ONE CAGE" if not two else "TWO CAGES", "middle"))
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

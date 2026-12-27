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
    "own": "التوصية رأي الجلسة، على أساس ردك السابق في نفس الموضوع: «A يكمّل».",
    "section": "الجزء {letter} في الصفحة.",
}
CAGE, CHANGE, BACK, LARGE, SMALL, MANY = 18000.0, 6000.0, 6500.0, 25.0, 20.0, 12


def measure(m: types.ModuleType, how: str) -> dict:
    """#1822's pile, two lifts: 12T25, 12T20 for 500 mm, 12T25. `through` gives the short zone T25, what the bars become;
    `Larger` and `Smaller` are «Bar past size change» on the zones as typed."""
    typed = [(0.0, CHANGE, LARGE), (CHANGE, BACK, SMALL), (BACK, CAGE, LARGE)]
    rows = [(0.0, CAGE, LARGE)] if how == "through" else typed
    case = m.warned_pile(cage=CAGE, laps=(60.0, 48.0, 48.0), added="AtZoneTop", lifted=12000.0)
    case["preferences"].update(projection=0.0, barPastSizeChange="Smaller" if how == "Smaller" else "Larger")
    case["ring"] = []
    case["longitudinal"] = [{"type": "P1", "from": a, "to": b, "count": MANY, "bar": d} for a, b, d in rows]
    made = m.schedule(case)["types"][0]
    bars = [b for b in made["bars"] if b["role"] == "longitudinal"]
    s, laps = case["preferences"], m.MainLaps(case["preferences"], case["longitudinal"])
    _, chains, _, cages = m.runs(case["longitudinal"], s, 12000.0, 1, with_ends=True)
    line = [(p[0], p[1], d) for a, b, d, _, first in chains[0] for p in m.stock_pieces(a, b, 12000.0, laps.on(d, a, b), first)]
    assert sorted(round(b - a) for a, b, _ in line) == sorted(b["length"] for b in bars), (line, bars)
    out = {"kg": sum(b["kgTotal"] for b in bars), "count": sum(b["perPile"] for b in bars), "cages": len(cages),
           "z1": CHANGE, "z2": BACK, "zone": BACK - CHANGE, "cage": CAGE, "zero": 0.0, "large": LARGE, "small": SMALL,
           "many": MANY, "lap": m.lap_mm(s, "longitudinal", LARGE), "pieces": len(line)}
    for i, (a, b, *_) in enumerate(cages):
        out.update({f"c{i}a": a, f"c{i}b": b})
    for i, (a, b, d) in enumerate(line):
        out.update({f"p{i}a": a, f"p{i}b": b, f"p{i}d": d, f"p{i}l": b - a})
    return out


def question(model_path: pathlib.Path, v: Values) -> tuple[str, str, list[Option]]:
    for o, how in (("A", "through"), ("B", "Larger"), ("C", "Smaller")):
        for name, value in computed(model_path, [], measure, how).items():
            v.put(f"{o}.{name}", value)
            if o == "B":
                v.put(f"case.{name}", value)
    # Random piles, #1822: those the rule changed, and those of them it made heavier (the README says how).
    v.put("A.tried", 1461)
    v.put("A.heavier", 70)
    v.put("A.less", v.get("B.kg") - v.get("A.kg"))
    v.put("C.over", v.get("C.kg") - v.get("A.kg"))
    s = lambda k, d=0: v.show(k, d)
    options = [
        Option("A", f"سيخ {s('A.large')} يكمّل",
               f"المنطقة القصيرة تاخد {s('A.many')} سيخ قطر {s('A.large')} بدل {s('A.small')}، والسيخ ما يتقطعش عندها. "
               f"الحديد الطولي {s('A.kg', 1)} كجم في {s('A.count')} قطعة، وعدد الأقفاص {s('A.cages')}. أقل من النهارده بـ {s('A.less', 1)} كجم. "
               f"وبيظهر تنبيه بيقول إيه اللي اتغير وليه، واللي كتبته في الجدول ما يتغيرش. ولو سيخ {s('A.large')} زحم المكان لدرجة إن الأسياخ تدخل في بعض، بيطلع نفس الخطأ اللي كان هيطلع لو كتبته بنفسك. ومش دايمًا أخف: من {s('A.tried')} خازوق عشوائي اتغيروا، {s('A.heavier')} زاد وزنهم.",
               elevation(v, "A"), recommended=True,
               reason="في المثال ده أقل وزن وأقل قطع، والحديد في المنطقة مش أقل من اللي كتبته."),
        Option("B", "زي النهارده، مع تحذير",
               f"السيخين قطر {s('B.large')} بيعدّوا المنطقة هما الاتنين، وسيخ قطر {s('B.small')} بطول {s('B.zone')} مم واقف جنبهم ومش شايل حاجة. "
               f"الحديد الطولي {s('B.kg', 1)} كجم في {s('B.count')} قطعة، وعدد الأقفاص {s('B.cages')}. الجديد بس تحذير إن القطعة القصيرة ملهاش فايدة.",
               elevation(v, "B")),
        Option("C", f"سيخ {s('C.small')} هو اللي يعدّي هنا",
               f"سيخ {s('C.large')} يقف عند حدود المنطقة، وسيخ {s('C.small')} يطول {s('C.lap')} مم فوقها وتحتها علشان يوصّل بينهم. "
               f"الحديد الطولي {s('C.kg', 1)} كجم في {s('C.count')} قطعة، وعدد الأقفاص {s('C.cages')}. أكتر من A بـ {s('C.over', 1)} كجم، "
               f"وفيها وصلتين فوق بعض. وعكس اختيارك «Bar past size change = Larger» في المكان ده.",
               elevation(v, "C")),
    ]
    title = "منطقة قصيرة بسيخ أصغر بين منطقتين بسيخ أكبر: نعمل فيها إيه؟"
    lead = (f"المثال: {s('case.many')} سيخ قطر {s('case.large')} لحد {s('case.z1')} مم، وبعدهم {s('case.many')} قطر {s('case.small')} "
            f"لمسافة {s('case.zone')} مم بس، وبعدهم {s('case.many')} قطر {s('case.large')} لآخر القفص عند {s('case.cage')}. "
            f"طول الوصلة {s('case.lap')} مم، يعني أطول من المنطقة نفسها. كل رسمة بتوري سيخ واحد من فوق لتحت: "
            f"السميك قطر {s('case.large')}، والأزرق الرفيع قطر {s('case.small')}، والمنطقة القصيرة متلونة أحمر. القطع مرسومة جنب بعض علشان الوصلات تبان. والخطوط الحمرا الرفيعة على اليمين هي الأقفاص، ومكان ما خطين يبقوا جنب بعض هو وصلة القفص.")
    return title, lead, options


def elevation(v: Values, o: str) -> str:
    """One bar line of the whole cage, each piece beside the one above it, with its length."""
    lab = lambda key: v.show(f"{o}.{key}", tag="tspan")
    k = 0.024
    y = lambda at: 24 + at * k
    out = [f'<svg viewBox="0 0 360 {y(CAGE) + 20:.0f}" role="img" aria-label="option {o}">',
           f'<rect class="concrete" x="70" y="{y(0):.1f}" width="270" height="{CAGE * k:.1f}"/>',
           f'<rect x="70" y="{y(CHANGE):.1f}" width="270" height="{(BACK - CHANGE) * k:.1f}" fill="var(--measure)" opacity=".3"/>']
    lines = sorted((v.get(f"{o}.p{i}a"), i) for i in range(int(v.get(f"{o}.pieces"))))
    for at, (a, i) in enumerate(lines):
        b, d, x = v.get(f"{o}.p{i}b"), v.get(f"{o}.p{i}d"), 92 + at * 62
        small = d == SMALL
        out.append(f'<line x1="{x}" y1="{y(a):.1f}" x2="{x}" y2="{y(b):.1f}" stroke="var(--{"steel" if small else "ink"})" stroke-width="{5 if small else 7}"/>')
        out.append(f'<text x="{x + 8}" y="{(y(a) + y(b)) / 2 + (30 if small and b - a < 1000 else 4):.1f}"'
                   f'{" style=" + chr(34) + "fill:var(--steel)" + chr(34) if small else ""}>{lab(f"p{i}l")}</text>')
    for i in range(int(v.get(f"{o}.cages"))):    # the cages, each beside the one above it: where two stand side by side is the joint
        x = 322 + 8 * (i % 2)
        out.append(f'<line x1="{x}" y1="{y(v.get(f"{o}.c{i}a")):.1f}" x2="{x}" y2="{y(v.get(f"{o}.c{i}b")):.1f}" stroke="var(--measure)" stroke-width="3"/>')
    for key, dy in (("zero", 4), ("z1", 0), ("z2", 10), ("cage", 4)):
        out.append(f'<text x="62" y="{y(v.get(f"{o}.{key}")) + dy:.1f}" text-anchor="end">{lab(key)}</text>')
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

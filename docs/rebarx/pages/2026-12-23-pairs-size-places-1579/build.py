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
CHANGE, CAGE = 20900.0, 24900.0
SIZE = [(0.0, CHANGE, 26, 32.0, 2), (CHANGE, CAGE, 26, 25.0, 2)]       # #1579's two cases, on #1494's pile
PLACES = [(0.0, CHANGE, 26, 32.0, 2), (CHANGE, CAGE, 20, 32.0, 1)]
Z03_OFF = ('changes = bundle_changes(zones["longitudinal"], mark)       # Z-03 stops the arrangement (#1501)',
           'changes = []')


def measure(m: types.ModuleType, which: str) -> dict:
    """One of the two piles with Z-03 switched off: its main bars' mass, the bars that stand at each place under the
    change, and the clear spacing the model gives there and at the lap on the change."""
    zones = SIZE if which == "size" else PLACES
    case = m.bundled(m.d1000_count_drop(minimum=1000.0), zones)          # a minimum no gap reaches: S-01 gives every gap
    result = m.schedule(case)
    assert not [i for i in result["issues"] if i["severity"] == "Error"], result["issues"]
    kind = result["types"][0]
    s, stock = case["preferences"], case["preferences"]["stockLength"]
    step = m.STEPS[s.get("barShapeReference") or "Bs8666Of2020"][0] if s.get("roundAsCode", True) else 1
    _, chains = m.runs(sorted(case["longitudinal"], key=lambda z: z["from"]), kind.get("cageLength", CAGE), s, stock, step)
    parts = [(top, bottom, d, place) for chain in chains for a, b, d, place, first in chain
             for top, bottom in m.stock_pieces(a, b, stock, s["lapLongitudinal"] * d, first)]
    at = lambda x: {p: sum(1 for t, b, _, q in parts if q == p and t < x < b) for p in {p for *_, p in parts}}
    gaps = [i["data"] for i in result["issues"] if i["rule"] == "S-01"]
    out = {"kg": sum(b["kgTotal"] for b in kind["bars"] if b["role"].lower().startswith("long")) / kind["piles"],
           "lap": s["lapLongitudinal"] * 32.0, "clear_lap": min(d["clear"] for d in gaps if d["from"] <= CHANGE + 1 < d["to"] and "lap" in d) if which == "size" else 0.0,
           "most": max(at(CHANGE + 700.0).values()),
           "twos": sum(1 for n in at(23500.0).values() if n == 2), "ones": sum(1 for n in at(23500.0).values() if n == 1),
           "even": 0.0}
    under = [d["clear"] for d in gaps if "lap" not in d and d["from"] >= CHANGE - 1]
    out["clear"] = min(under)
    return out


def question(model_path: pathlib.Path, v: Values) -> tuple[str, str, list[Option]]:
    size = computed(model_path, [Z03_OFF], measure, "size")
    place = computed(model_path, [Z03_OFF], measure, "places")
    for name, value in (("two", 2), ("n", 13), ("d1", 32), ("d2", 25), ("twenty", 20), ("change", CHANGE), ("least", 100)):
        v.put(f"case.{name}", value)
    for name, value in (("size_kg", size["kg"]), ("lap", size["lap"]), ("foot", CHANGE + size["lap"]), ("most", size["most"]),
                        ("size_clear", size["clear_lap"]), ("place_kg", place["kg"]), ("twos", place["twos"]), ("ones", place["ones"]),
                        ("place_clear", place["clear"])):
        v.put(f"A.{name}", value)
    v.put("B.kg", 0.0)
    s = lambda k, d=0: v.show(k, d)
    options = [
        Option("A", "يترسم مع تحذير، زي باقي الحالات",
               f"<b>القطر بيتغير:</b> السيخين يتوصلوا في نفس المكان عند {s('case.change')}، فيبقى فيه {s('A.most')} أسياخ جنب بعض، "
               f"والمسافة الصافية {s('A.size_clear', 1)} مم. <br>"
               f"<b>عدد الأماكن بيتغير:</b> الـ{s('case.twenty')} سيخ يفضلوا على نفس الـ{s('case.n')} مكان: "
               f"{s('A.twos')} أماكن فيها سيخين، و{s('A.ones')} فيها سيخ واحد، مش متوزعين بالتساوي. <br>"
               "والتحذير يقول السبب، وإيه اللي يتصلح في الجدول.",
               drawing(v, "A"), recommended=True,
               reason="ده تطبيق قاعدتك: الرسم ما يقفش، والمستخدم يشوف المشكلة وسببها."),
        Option("B", "يفضل مرفوض، زي ما اخترت الصبح",
               f"الأسياخ الرئيسية ما تتحسبش ({s('B.kg')} كجم) وما تترسمش، ورسالة بتقول السبب، لحد ما الجدول يتعدل.",
               drawing(v, "B")),
    ]
    title = "الأسياخ المزدوجة لما قطرها أو عدد أماكنها يتغير: نرسم ولا نرفض؟"
    lead = (f"الصبح اخترت إن RebarX يرفض الحالتين دول. وبعدها قلت إن مفيش حالة توقف الرسم غير تداخل الأسياخ. الإجابتين عكس بعض، فمحتاج أعرف أنهي فيهم. "
            f"المثال: فوق {s('case.n')} زوج قطر {s('case.d1')}. <b>الحالة الأولى:</b> تحت {s('case.n')} زوج قطر {s('case.d2')}. "
            f"<b>الحالة التانية:</b> تحت {s('case.twenty')} سيخ مفرد قطر {s('case.d1')}.")
    return title, lead, options


def drawing(v: Values, o: str) -> str:
    """At the left, three pairs through the change of size; at the right, the places under the change of places."""
    import math
    text = lambda x, at, t, anchor="middle", colour="ink": (
        f'<text x="{x:.1f}" y="{at:.1f}" text-anchor="{anchor}" style="fill:var(--{colour})">{t}</text>')
    c = lambda name: v.show(f"case.{name}", tag="tspan")
    out = [f'<svg viewBox="0 0 460 330" role="img" aria-label="option {o}">', text(120, 22, "BAR SIZE CHANGES"), text(340, 22, "PLACES CHANGE")]
    k, y = 0.042, lambda d: 50 + (d - 19000.0) * 0.042
    out.append(f'<rect class="concrete" x="70" y="{y(19000):.1f}" width="100" height="{5900 * k:.1f}"/>')
    out.append(f'<circle class="concrete" cx="340" cy="150" r="88"/>')
    out.append(text(62, y(CHANGE) + 4, c("change"), "end"))
    out.append(f'<path d="M66 {y(CHANGE):.1f}H174" stroke="var(--ink)" stroke-width="0.8" stroke-dasharray="4 3"/>')
    out.append(text(178, y(19600), c("n") + "×" + c("two") + " H" + c("d1"), "start"))
    out.append(text(178, y(24200), c("n") + "×" + c("two") + " H" + c("d2"), "start", "steel" if o == "A" else "measure"))
    if o == "A":
        foot = CHANGE + v.get("A.lap")
        out.append(f'<rect x="66" y="{y(CHANGE):.1f}" width="108" height="{(foot - CHANGE) * k:.1f}" fill="var(--measure)" fill-opacity="0.2"/>')
        for x in (86.0, 118.0, 150.0):
            for dx in (0.0, 4.0):
                out.append(f'<path d="M{x + dx - 4} {y(19000):.1f}V{y(foot):.1f}" stroke="var(--ink)" stroke-width="2.6"/>')
                out.append(f'<path d="M{x + dx + 4} {y(CHANGE):.1f}V{y(CAGE):.1f}" stroke="var(--steel)" stroke-width="2.2"/>')
        out.append(text(62, y(foot) + 4, v.show("A.foot", tag="tspan"), "end", "measure"))
        out.append(text(178, y(21700), v.show("A.size_clear", 1, tag="tspan") + " CLEAR", "start", "measure"))
        twos = int(v.get("A.twos"))
        for i in range(13):
            a = 2 * math.pi * i / 13 - math.pi / 2
            for t in ((-0.052, 0.052) if i < twos else (0.0,)):
                out.append(f'<circle cx="{340 + 72 * math.cos(a + t):.1f}" cy="{150 + 72 * math.sin(a + t):.1f}" r="3.6" fill="var(--ink)"/>')
        out.append(text(340, 155, c("twenty") + " H" + c("d1")))
        out.append(text(340, 262, v.show("A.twos", tag="tspan") + " PAIRS + " + v.show("A.ones", tag="tspan") + " SINGLE"))
        out.append(text(120, 322, v.show("A.size_kg", 1, tag="tspan") + " kg"))
        out.append(text(340, 322, v.show("A.place_kg", 1, tag="tspan") + " kg"))
    else:
        for x, at in ((120, 180), (340, 155)):
            out.append(text(x, at, "NO MAIN BARS", colour="measure"))
            out.append(text(x, 322, v.show("B.kg", tag="tspan") + " kg"))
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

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
    "own": "التوصية رأي الجلسة، مفيش بند كود بيحسمها.",
    "section": "الجزء {letter} في الصفحة.",
}


def measure(m: types.ModuleType, how: str) -> dict:
    """#1618's pile: an 18 m cage, 20H25 to 6,000, 10H25 to 6,500, 20H25 to the bottom, laps 40 diameters. `run` gives
    the ten lines no stop, which is 20H25 in all three zones; `lap` runs each stopped bar on to a full lap; `today` is
    the schedule as it is."""
    zones = {"run": ((0.0, 18000.0, 20, 25.0),)}.get(
        how, ((0.0, 6000.0, 20, 25.0), (6000.0, 6500.0, 10, 25.0), (6500.0, 18000.0, 20, 25.0)))
    more = dict(stopping="TypedLength", stopping_length=500.0) if how == "lap" else {}
    case = m.pile_1447(zones=zones, cage=18000.0, **more)
    case["preferences"].update(lapLongitudinal=40.0, projection=0.0)
    case["ring"] = []
    bars = [b for b in m.schedule(case)["types"][0]["bars"] if b["role"] == "longitudinal"]
    stop = {"run": 0.0, "lap": 6500.0, "today": 6000.0}[how]
    if stop:
        assert any(b["length"] == stop for b in bars), bars
    return {"kg": sum(b["length"] / 1000 * b["perPile"] * m.kg_per_m(b["bar"]) for b in bars),
            "count": sum(b["perPile"] for b in bars), "marks": len(bars), "full": 1000.0, "stop": stop,
            "overlap": max(0.0, stop - 5500.0), "z1": 6000.0, "z2": 6500.0, "many": 20, "few": 10, "bar": 25.0, "gap": 500.0}


def question(model_path: pathlib.Path, v: Values) -> tuple[str, str, list[Option]]:
    for o, how in (("A", "run"), ("B", "lap"), ("C", "today")):
        for name, value in computed(model_path, [], measure, how).items():
            v.put(f"{o}.{name}", value)
            if o == "C":
                v.put(f"case.{name}", value)
    v.put("A.less", v.get("C.kg") - v.get("A.kg"))
    v.put("B.more", v.get("B.kg") - v.get("C.kg"))
    s = lambda k, d=0: v.show(k, d)
    options = [
        Option("A", "السيخ يكمّل من غير ما يقف",
               f"السيخ يعدّي المنطقة القصيرة، فمفيش وصلة هناك أصلًا. المنطقة القصيرة يبقى فيها {s('A.many')} سيخ بدل {s('A.few')}. "
               f"الحديد الطولي {s('A.kg', 1)} كجم في {s('A.count')} قطعة، أقل من النهارده بـ {s('A.less', 1)} كجم. والبرنامج يكتبلك ملاحظة إنه عمل كده.",
               elevation(v, "A"), recommended=True,
               reason="أقل حديد وأقل قطع، ومفيش وصلة ناقصة."),
        Option("B", "السيخ يطول لحد وصلة كاملة",
               f"السيخ يقف بعد ما يعمل وصلة {s('B.overlap')} مم. الحديد الطولي {s('B.kg', 1)} كجم في {s('B.count')} قطعة، "
               f"أكتر من النهارده بـ {s('B.more', 1)} كجم.", elevation(v, "B")),
        Option("C", "تحذير بس",
               f"الحديد يفضل زي النهارده: التداخل {s('C.overlap')} مم والوصلة المطلوبة {s('C.full')}. {s('C.kg', 1)} كجم في {s('C.count')} قطعة. "
               "ويظهرلك تحذير، والتعديل عليك.", elevation(v, "C")),
    ]
    title = "السيخ وقف ورجع بعد مسافة أقصر من وصلة: نعمل إيه؟"
    lead = (f"المثال: {s('case.many')} سيخ قطر {s('case.bar')} لحد {s('case.z1')} مم، وبعدهم {s('case.few')} لحد {s('case.z2')}، "
            f"وبعدهم {s('case.many')} تاني. يعني العدد بيقل في {s('case.gap')} مم بس. الرسمة على سيخ واحد من اللي بيقفوا (الأزرق)، وجنبه سيخ مستمر.")
    return title, lead, options


def elevation(v: Values, o: str) -> str:
    """One bar line that stops, beside one that runs on, from 4,700 to 7,300, to scale down the pile."""
    k, top, x0, x1 = 0.15, 4700.0, 60.0, 380.0
    y = lambda at: 20 + (at - top) * k
    lab = lambda key: v.show(f"{o}.{key}", tag="tspan")
    foot = 7300.0
    out = [f'<svg viewBox="0 0 440 {y(foot) + 16:.0f}" role="img" aria-label="option {o}">',
           f'<rect class="concrete" x="{x0}" y="{y(top):.1f}" width="{x1 - x0}" height="{(foot - top) * k:.1f}"/>',
           f'<rect x="{x0}" y="{y(6000):.1f}" width="{x1 - x0}" height="{500 * k:.1f}" fill="var(--line)" opacity=".5"/>']
    for key in ("z1", "z2"):
        at = v.get(f"{o}.{key}")
        out.append(f'<line x1="{x0 - 8}" y1="{y(at):.1f}" x2="{x1 + 6}" y2="{y(at):.1f}" stroke="var(--mute)" stroke-dasharray="6 4"/>'
                   f'<text x="{x0 - 12}" y="{y(at) + 4:.1f}" text-anchor="end">{lab(key)}</text>')
    for at, key in ((5000, "many"), (6250, "few"), (7100, "many")):
        shown = "many" if o == "A" else key
        out.append(f'<text x="{x0 + 10}" y="{y(at) + 4:.1f}">{lab(shown)} H{lab("bar")}</text>')
    line = lambda x, a, b, c: f'<line x1="{x}" y1="{y(a):.1f}" x2="{x}" y2="{y(b):.1f}" stroke="var(--{c})" stroke-width="5"/>'
    out.append(line(160, top, foot, "mute"))
    stop = v.get(f"{o}.stop")
    if not stop:
        out.append(line(225, top, foot, "steel"))
    else:
        out += [line(225, top, stop, "steel"), line(233, 5500, foot, "steel")]
        colour = "measure" if v.get(f"{o}.overlap") < v.get(f"{o}.full") else "ink"
        out.append(f'<path d="M256 {y(5500):.1f}h12M256 {y(stop):.1f}h12M262 {y(5500):.1f}V{y(stop):.1f}" fill="none" stroke="var(--{colour})" stroke-width="1.5"/>'
                   f'<text x="274" y="{y((5500 + stop) / 2) - 8:.1f}" style="fill:var(--{colour})">LAP {lab("overlap")} mm</text>')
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

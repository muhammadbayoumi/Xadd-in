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
STOCK, TOP, BAR, LAP, STEP = 12000.0, -1700.0, 32.0, 1400.0, 25.0
STAGGER = math.ceil(1.3 * LAP / STEP) * STEP


def cut(bottoms: tuple[float, float], short: bool) -> tuple[list, list]:
    """The pieces of a pair's two bars, top down, and the cages they make. Both cut the second bar's first piece short by
    the stagger. Then each piece is a whole stock bar (A), or, with `short`, the bar that starts lower in a cage ends one
    stagger above the other, so that no cage is longer than a stock bar (B)."""
    bars = [[(TOP, TOP + STOCK)], [(TOP, TOP + STOCK - STAGGER)]]
    while any(b[-1][1] < bottom for b, bottom in zip(bars, bottoms)):
        starts = [b[-1][1] - LAP for b in bars]
        first = min(s for s, b, bottom in zip(starts, bars, bottoms) if b[-1][1] < bottom)
        for i, (bar, bottom) in enumerate(zip(bars, bottoms)):
            if bar[-1][1] >= bottom:
                continue
            end = starts[i] + STOCK
            if short:
                end = first + STOCK - (0.0 if starts[i] == first else STAGGER)
                if first + STOCK >= max(bottoms):
                    end = bottom
            bar.append((starts[i], min(end, bottom)))
    n = max(map(len, bars))
    cages = [(min(b[i][0] for b in bars if len(b) > i), max(b[i][1] for b in bars if len(b) > i)) for i in range(n)]
    for i in range(n - 1):                       # the laps of a pair stand a stagger apart, or more, at each joint
        ends = [b[i][1] for b in bars if len(b) > i + 1]
        assert len(ends) < 2 or abs(ends[0] - ends[1]) >= 1.3 * LAP
    return bars, cages


def measure(m: types.ModuleType) -> dict:
    """Case 16's pile: 13 pairs of H32 to 20,900, then 13 H32 to 24,900. The model's own bars are option A's, and B's
    are cut by the same laps and stagger. The deep pile is the same pair to 40,000."""
    source = m.d1000_count_drop()
    case = m.bundled(dict(source, preferences=dict(source["preferences"], roundAsCode=True)),
                     [(0.0, 20900.0, 26, BAR, 2), (20900.0, 24900.0, 13, BAR, 1)])
    result = m.schedule(case)
    assert not [i for i in result["issues"] if i["severity"] == "Error"]
    main = [b for b in result["types"][0]["bars"] if b["role"].lower().startswith("long")]
    out = {}
    for name, bottoms in (("", (24900.0, 20900.0)), ("deep_", (40000.0, 40000.0))):
        for o, short in (("A", False), ("B", True)):
            bars, cages = cut(bottoms, short)
            lengths = sorted((b - a for bar in bars for a, b in bar), reverse=True)
            assert max(lengths) <= STOCK
            if o == "A" and not name:
                theirs = sorted((x for b in main for x in [b["length"]] * (b["perPile"] // 13)), reverse=True)
                assert theirs == lengths, (theirs, lengths)
            steel = 13 * sum(lengths) / 1000.0 * m.kg_per_m(BAR)
            out[f"{o}.{name}steel"] = steel
            out[f"{o}.{name}cages"] = len(cages)
            out[f"{o}.{name}longest"] = max(b - a for a, b in cages)
            if not name:
                for i, (a, b) in enumerate(cages):
                    out[f"{o}.from{i}"], out[f"{o}.to{i}"], out[f"{o}.len{i}"] = a, b, b - a
                for j, bar in enumerate(bars):
                    out[f"{o}.n{j}"] = len(bar)
                    for i, (a, b) in enumerate(bar):
                        out[f"{o}.p{j}{i}a"], out[f"{o}.p{j}{i}b"] = a, b
    assert out["A.steel"] == out["B.steel"] and out["B.longest"] == out["B.deep_longest"] == STOCK
    return out


def question(model_path: pathlib.Path, v: Values) -> tuple[str, str, list[Option]]:
    for name, value in computed(model_path, [], measure).items():
        v.put(name, value)
    for name, value in (("pairs", 13), ("d", BAR), ("D", 1000), ("cage", 24900), ("limit", STOCK), ("lap", LAP),
                        ("stagger", STAGGER), ("deep", 40000), ("times", 1.3), ("steel", v.get("A.steel")),
                        ("extra", v.get("B.deep_steel") - v.get("A.deep_steel")), ("c0", 1), ("c1", 2), ("c2", 3),
                        ("zero", 0)):
        v.put(f"case.{name}", value)
    assert v.get("A.cages") == v.get("B.cages") == 3
    s = lambda k, d=0: v.show(k, d)
    lengths = lambda o: f"{s(o + '.len0')} و{s(o + '.len1')} و{s(o + '.len2')} مم"
    options = [
        Option("A", "أسياخ كاملة بطول المصنع، والقفص يطول، ومعاه تحذير",
               f"الأقفاص: {lengths('A')}. القفص اللي في النص أطول من الحد {s('case.limit')}، فـ RebarX <b>يحذر</b> ويقول الطول المطلوب، والرسم يكمل. <br>"
               f"لو الونش يقدر يشيله، المستخدم يكتب الحد الجديد والتحذير يختفي. <br>"
               f"في خازوق أعمق، قفصه {s('case.deep')} مم: {s('A.deep_cages')} أقفاص و{s('A.deep_steel')} كجم.",
               drawing(v, "A"), recommended=True,
               reason="ماشي مع كلامك يوم <time>21 ديسمبر</time> إن السيخ يفضل بطول المصنع وما يتقصش علشان القفص، وأقل حديد في الخوازيق العميقة."),
        Option("B", "سيخ من كل زوج يتقص أقصر، والقفص ما يعديش الحد",
               f"الأقفاص: {lengths('B')}. مفيش قفص أطول من {s('case.limit')}، ومفيش تحذير. <br>"
               f"الحديد هنا زي A، بس في الخازوق الأعمق {s('case.deep')} مم: {s('B.deep_cages')} أقفاص و{s('B.deep_steel')} كجم، "
               f"يعني {s('case.extra')} كجم زيادة في الخازوق.",
               drawing(v, "B")),
    ]
    title = "الأسياخ المزدوجة عند وصلة القفص: مين يتغير، القفص ولا السيخ؟"
    lead = (f"الكود ما بيسمحش إن سيخين في نفس الزوج يتوصلوا في نفس المكان، فلازم وصلة واحد تبعد عن التاني {s('case.stagger')} مم. "
            f"المثال: خازوق قطره {s('case.D')}، فيه {s('case.pairs')} زوج قطر {s('case.d')}، وقفصه {s('case.cage')} مم. "
            f"الأحمر هو مكان كل وصلة. الخط اليمين في كل زوج هو السيخ التاني. "
            f"الحديد الرئيسي واحد في الاختيارين: {s('case.steel', 1)} كجم للخازوق.")
    return title, lead, options


def drawing(v: Values, o: str) -> str:
    """One pair of bars, its pieces coloured by cage, each lap boxed, and each cage's reach beside it."""
    k, y0, xs = 0.0166, 46.0, (112.0, 156.0)
    g = lambda name: v.get(f"{o}.{name}")
    y = lambda depth: y0 + (depth - TOP) * k
    text = lambda x, at, t, anchor="start", colour="ink": (
        f'<text x="{x:.1f}" y="{at:.1f}" text-anchor="{anchor}" style="fill:var(--{colour})">{t}</text>')
    colours = ("ink", "steel", "ink")
    out = [f'<svg viewBox="0 0 440 510" role="img" aria-label="option {o}">',
           f'<rect class="concrete" x="84" y="{y(0):.1f}" width="104" height="{25000 * k:.1f}"/>',
           text(136, 24, "ONE PAIR", "middle"),
           text(76, y(0) + 4, v.show("case.zero", tag="tspan"), "end"),
           text(76, y(24900) + 4, v.show("case.cage", tag="tspan"), "end")]
    for j, x in enumerate(xs):
        for i in range(int(g(f"n{j}"))):
            a, b = g(f"p{j}{i}a"), g(f"p{j}{i}b")
            if i:
                over = g(f"p{j}{i - 1}b")
                out.append(f'<rect x="{x - 9}" y="{y(a):.1f}" width="22" height="{(over - a) * k:.1f}" fill="var(--measure)" '
                           f'fill-opacity="0.22" stroke="var(--measure)" stroke-width="1"/>')
            out.append(f'<path d="M{x + (4 if i % 2 else 0):.1f} {y(a):.1f}V{y(b):.1f}" stroke="var(--{colours[i]})" stroke-width="3"/>')
    for i in range(3):
        a, b, x = g(f"from{i}"), g(f"to{i}"), 214.0 + 30 * i
        colour = "measure" if b - a > STOCK else colours[i]
        out.append(f'<path d="M{x - 5:.1f} {y(a):.1f}H{x + 5:.1f}M{x:.1f} {y(a):.1f}V{y(b):.1f}M{x - 5:.1f} {y(b):.1f}H{x + 5:.1f}" '
                   f'fill="none" stroke="var(--{colour})" stroke-width="1.6"/>')
        middle = (y(a) + y(b)) / 2
        out.append(text(300, middle, "CAGE " + v.show(f"case.c{i}", tag="tspan"), colour=colour))
        out.append(text(300, middle + 16, v.show(f"{o}.len{i}", tag="tspan"), colour=colour))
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

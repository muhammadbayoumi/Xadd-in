"""#1523's question: how a cage shorter than its pile is drawn.

    python -P build.py --model model.json --work . --out index.html > question.json

model.json and crops/ are measure.py's, from the product's own scenes with each option patched in (patch.py, build.sh,
render.sh). The machinery is #1560's page's (docs/rebarx/pages/2026-12-23-legend-forms-1560/build.py), and every number
shown is checked.
"""

from __future__ import annotations

import argparse
import base64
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
        self.open: list[tuple[str, str | None, bool, bool]] = []
        self.found: list[tuple[str | None, str]] = []
        self.warnings: list[str] = []      # the text of each element marked data-warning

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        self.open.append((tag, attrs.get("data-key"), "data-warning" in attrs, "data-name" in attrs))
        if "data-warning" in attrs:
            self.warnings.append("")

    def handle_endtag(self, tag):
        for i in range(len(self.open) - 1, -1, -1):
            if self.open[i][0] == tag:
                del self.open[i:]
                return

    def handle_data(self, data):
        if any(warning for _, _, warning, _ in self.open):
            self.warnings[-1] += data          # the model's own words, checked as a whole
            return
        if any(tag in NOT_READ or name for tag, _, _, name in self.open):
            return
        key = next((key for _, key, _, _ in reversed(self.open) if key), None)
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
    brief: str = ""           # its line for the question tool, numbers through `show`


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
        for part in (o.title, o.outcome, o.drawing, o.reason, o.source, o.brief):
            for key in re.findall(r'data-key="([^"]*)"', part):
                owner = key.partition(".")[0]
                if owner in letters and owner != o.letter:
                    raise BuildError(f"option {o.letter} shows {key}, which is option {owner}'s")
        if f'data-key="{o.letter}.' not in o.outcome or f'data-key="{o.letter}.' not in o.brief:
            raise BuildError(f"option {o.letter} does not say with a number of its own, a key "
                             f"named {o.letter}.<name>, what the output becomes")


def card(o: Option) -> str:
    badge = f'<p class="badge">{WORDS["recommended"]}</p>' if o.recommended else ""
    why = ""
    if o.recommended:
        source = f"<cite>{o.source}</cite>" if o.source else WORDS["own"]
        why = f'<p class="why">{o.reason} {source}</p>'
    return (f'<article class="option{" recommended" if o.recommended else ""}" id="option-{o.letter}">'
            f'{badge}<h2>{o.letter} · {o.title}</h2><p class="brief">{o.brief}</p>{o.drawing}'
            f'<div class="outcome">{o.outcome}</div>{why}</article>')


def for_the_question(title: str, options: list[Option]) -> dict:
    def described(o: Option) -> str:
        """What the option gives, and for the recommended one, why and on what source."""
        why = f" {plain(o.reason)} {plain(o.source) or WORDS['own']}" if o.recommended else ""
        return f"{plain(o.brief)}{why} {WORDS['section'].format(letter=o.letter)}"

    return {"question": plain(title), "options": [
        {"label": f"{o.letter} · {plain(o.title)}"
                  + (f" ({WORDS['recommended']})" if o.recommended else ""),
         "description": described(o)}
        for o in options]}


# ---- QUESTION: #1523, a cage shorter than its pile ------------------------------------------------------------------

LANG, DIR = "ar", "rtl"
WORDS = {
    "recommended": "مُوصى به",
    "own": "توصية الجلسة: لا مصدر يحسمها.",
    "section": "القسم {letter} في الصفحة.",
}
MAIN = "57431699"


def nm(text: str) -> str:
    """A name in running text, or a source's own words: not a number the page puts."""
    return f'<span data-name="">{html.escape(text)}</span>'


def nm_svg(text: str) -> str:
    return f'<tspan data-name="">{html.escape(text)}</tspan>'


def L(text: str) -> str:
    return f'<span class="ltr" style="white-space:nowrap;unicode-bidi:isolate">{text}</span>'


def question(model_path: pathlib.Path, v: Values, work: pathlib.Path):
    model = json.loads(pathlib.Path(model_path).read_text(encoding="utf-8"))
    crops, opts = pathlib.Path(model_path).parent / "crops", model["options"]
    data = lambda o, name: base64.b64encode((crops / f"{o}-{name}.png").read_bytes()).decode("ascii")

    def img(o: str, name: str, times: float, words: str) -> str:
        width = model["crops"][name][0] * times
        return (f'<figure class="shot"><img alt="{html.escape(plain(words))}" style="width:{width:g}mm" '
                f'src="data:image/png;base64,{data(o, name)}"><figcaption>{words}</figcaption></figure>')

    def shown(o: str) -> str:
        foot = "" if o == "B" else img(o, "foot", 1.0, "أسفل الخازوق بمقاس الطباعة")
        whole = img(o, "whole", 0.45, "الخازوق كله، مصغّرًا") if o in "ABC" else ""
        return f'<div class="shots">{foot}{whole}</div>'

    def beside(names: list) -> str:
        """The forms side by side: each pile whole, in one drawing."""
        w, h = model["crops"]["whole"]
        body = []
        for i, (o, name) in enumerate(names):
            x = i * (w + 4)
            body.append(f'<text x="{x + w / 2:g}" y="21" text-anchor="middle" style="font-size:17px;font-weight:700">{nm_svg(name)}</text>'
                        f'<image x="{x:g}" y="28" width="{w:g}" height="{h:g}" href="data:image/png;base64,{data(o, "whole")}"/>')
        width, height = len(names) * (w + 4) - 4, h + 30
        return (f'<svg class="tb" style="max-width:none" viewBox="-2 -2 {width + 4:g} {height + 4:g}" role="img" aria-label="{", ".join(n for _, n in names)}">'
                f'<rect class="paper" x="-2" y="-2" width="{width + 4:g}" height="{height + 4:g}"/>{"".join(body)}</svg>')

    cage, gap = opts["T"]["cage"], opts["T"]["gap"]
    v.put("k.cage", cage / 1000)
    v.put("k.gap", gap / 1000)
    v.put("k.pile", (cage + gap) / 1000)
    v.put("k.height", opts["T"]["height"])
    v.put("k.long", (cage + opts["BL"]["gap"]) / 1000)
    v.put("k.more", (opts["D"]["gap"] - gap) / 1000)
    v.put("k.half", 6)
    v.put("k.piles", 12)
    if opts["A"]["height"] != opts["AL"]["height"]:
        raise BuildError("A's cage no longer keeps its height whatever the shaft's length")
    if opts["C"]["height"] != opts["T"]["height"]:
        raise BuildError("C's cage is no longer today's height")
    for o in "AB":
        v.put(f"{o}.height", opts[o]["height"])
        v.put(f"{o}.less", 100 * (1 - opts[o]["height"] / opts["T"]["height"]))
    v.put("B.long", opts["BL"]["height"])
    v.put("C.height", opts["C"]["height"])
    v.put("C.lines", 3)
    v.put("D.toes", 2)
    v.put("E.max", opts["E"]["gap"] / 1000)
    v.put("F.rows", 2)

    title = f"المشكلة {nm('#1523')}: قفص أقصر من خازوقه"
    lead = (f'<p>في الحالة {nm("CS-01")} الخازوق {v.show("k.pile")} م والقفص {v.show("k.cage")} م. لوحة {L(nm("Sheet 2"))} اليوم ترسم الخرسانة حتى '
            f'أسفل القفص وتتوقف، فيبدو الخازوق {v.show("k.cage")} م فقط. لا شيء عليها يقول إن {v.show("k.gap")} م من الخرسانة بلا حديد تحته، '
            f'ولا أين نهايته.</p><p>سؤالان: كيف يُرسم الجزء الذي بلا حديد (A وB وC)، وماذا يُكتب إذا اختلفت نهايات خوازيق النوع الواحد (D وE وF). '
            f'الرسوم من رسم RebarX نفسه ({L("main " + nm(MAIN))}).</p>')
    context = (
        "<h2>اليوم والخيارات جنبًا إلى جنب</h2>" + beside([("T", "TODAY"), ("A", "A"), ("B", "B"), ("C", "C")]) +
        "<h2>لماذا يهم</h2><ul>"
        f"<li>قد يقرأ أحد {L(nm('8.00'))} على أنه طول الخازوق.</li>"
        f"<li>القفص الجزئي مسموح في {L(nm('ACI 318M-25'))} ({nm('13.4.4.1.1(c)')})، لكن {nm('GEC 10')} ({nm('6.3')}) يوصي بحديد على كامل الطول. "
        "فالقفص القصير قرار مقصود، ويجب أن تقوله اللوحة.</li>"
        f"<li>{nm('EN 1536')} ({nm('8.1.2')}) يقيس منسوب أعلى القفص بعد الصب على قيمة اسمية، فلا بد أن يُعرف مكان القفص في الخازوق.</li></ul>"
        "<h2>ما هو مشترك</h2>"
        f"<p>هذا للقفص الأقصر من خازوقه فقط. القفص الذي يصل إلى الأسفل، وتحته غطاء الخرسانة وحده، يبقى رسمه كما هو. "
        f"وتفصيلة نهاية الخازوق ({nm('#1411')}) عمل منفصل.</p>")
    q1 = [
        Option("A", "جزء مقطوع بخط كسر، بمنسوبيه وطوله",
               outcome=(f"<p>الخرسانة تكتمل حتى نهاية الخازوق بخط كسر، وعليها {L(nm('CAGE BOTTOM'))} و{L(nm('TOE'))} و{L(nm('UNREINFORCED'))}. "
                        f"القفص يُطبع بارتفاع {v.show('A.height')} مم بدل {v.show('k.height')} (أقصر {v.show('A.less')}%)، "
                        f"ويبقى كذلك مهما طال الخازوق.</p>"),
               drawing=shown("A"), recommended=True,
               reason=("يرى القارئ أن الخازوق يستمر، ويبقى القفص، وهو موضوع اللوحة، كبيرًا. خط الكسر يقول إن الجزء مختصر، والرقم يقول طوله."),
               brief=f"خط كسر ومنسوبان وطول. القفص {v.show('A.height')} مم على الورق (أقصر {v.show('A.less')}%) مهما طال الخازوق."),
        Option("B", "الخازوق كله بمقياس القفص",
               outcome=(f"<p>النسبة بين القفص والخازوق حقيقية أمام العين. لكن القفص ينزل إلى {v.show('B.height')} مم (أقصر {v.show('B.less')}%)، "
                        f"ولو كان الخازوق {v.show('k.long')} م بالقفص نفسه لصار {v.show('B.long')} مم فقط، فتتزاحم لفات الحلزون والإشارات.</p>"),
               drawing=shown("B"),
               brief=f"النسبة حقيقية، لكن القفص {v.show('B.height')} مم (أقصر {v.show('B.less')}%)، و{v.show('B.long')} مم في خازوق {v.show('k.long')} م."),
        Option("C", "كلمات فقط بجانب أسفل القفص",
               outcome=(f"<p>{v.show('C.lines')} أسطر، والقفص يبقى {v.show('C.height')} مم. لكن الرسم نفسه ما زال يُظهر الخازوق منتهيًا مع القفص، "
                        "ومن لا يقرأ الأسطر يخطئ كما اليوم.</p>"),
               drawing=shown("C"),
               brief=f"{v.show('C.lines')} أسطر ولا يتغير الرسم: يظل الخازوق يبدو منتهيًا مع القفص."),
    ]
    q2 = [
        Option("D", "المدى: من أعلى نهاية إلى أعمقها",
               outcome=(f"<p>يُكتب المنسوبان ({v.show('D.toes')}) والطولان في السطر نفسه. القفص واحد لكل الخوازيق، فلا يحتاج الحدّاد أكثر من ذلك. "
                        "لكن اللوحة لا تقول أي خازوق ينتهي أين.</p>"),
               drawing=shown("D"), recommended=True,
               reason="صحيح لكل الخوازيق، وسطر واحد مهما كان عددها. نهاية كل خازوق بعينه مكانها مسقط الخوازيق من المصمم، لا لوحة حديد لنوع.",
               brief=f"المنسوبان ({v.show('D.toes')}) في سطر واحد، صحيح لكل الخوازيق مهما كان عددها."),
        Option("E", "الأعمق فقط",
               outcome=(f"<p>يُكتب الأعمق وحده، وأكبر طول بلا حديد، {v.show('E.max', 1)} م. أقصر نص، "
                        "لكن من يقرؤه قد يظن أن كل الخوازيق بهذا العمق.</p>"),
               drawing=shown("E"),
               brief=f"أقصر نص: الأعمق وأكبر طول {v.show('E.max', 1)} م، وقد يُفهم أنه لكل الخوازيق."),
        Option("F", "جدول: كل منسوب وخوازيقه",
               outcome=(f"<p>سطر لكل منسوب ({v.show('F.rows')} هنا) بأرقام خوازيقه، فتكتمل المعلومة على اللوحة. "
                        "لكن نوعًا بمناسيب كثيرة يحتاج جدولًا أطول من المكان بجانب الخازوق.</p>"),
               drawing=shown("F"),
               brief=f"سطر لكل منسوب ({v.show('F.rows')} هنا) بأرقام خوازيقه، ويطول إذا كثرت المناسيب."),
    ]
    note = (f'ماذا يُكتب إذا اختلفت نهايات الخوازيق؟')
    q2[0].drawing = (f'<p class="note">المثال مفترض: {v.show("k.half")} من {v.show("k.piles")} خازوقًا في {nm("CS-01")} أعمق بـ {v.show("k.more", 1)} م. '
                     f'الرسم هنا بالشكل A.</p>' + q2[0].drawing)
    tail = ('<h2>المصادر</h2><ul class="sources" dir="ltr">'
            "<li><cite>ACI CODE-318-25 (SI) 13.4.4.1.1(c); BS EN 1536:2010+A1:2015 8.1.2; FHWA-NHI-18-024 (GEC 10) 6.3 (your copies). "
            "None of them says how a drawing shows a partial cage; the forms are this session's.</cite></li>"
            "<li><cite>#1523 (the finding, CS-01 of #1513), #1411 (the toe's detail), #1412 (the levels), #1560 (no comma in thousands on the sheets).</cite></li>"
            f"<li><cite>The product's scenes on main {MAIN}, patched in a copy (patch.py).</cite></li></ul>")
    return title, lead, context, [("shaft", "كيف يُرسم الجزء الذي بلا حديد؟", q1), ("toes", note, q2)], tail



def build(model: pathlib.Path, out: pathlib.Path, work: pathlib.Path) -> dict:
    """Write the page, checked, and return the questions that go with it."""
    out = pathlib.Path(out)
    if out.suffix.lower() != ".html":
        raise BuildError(f"--out {out} is not an .html page")
    out.unlink(missing_ok=True)
    values = Values()
    with heard_from_the_model() as said:
        title, lead, context, questions, tail = question(model, values, pathlib.Path(work))
    heard = list(dict.fromkeys(str(w.message).strip() for w in said))
    sections = []
    for qid, qtitle, options in questions:
        check_options(options)
        sections.append(f'<section class="question" id="q-{qid}"><h2>{qtitle}</h2>'
                        f'<div class="options">{"".join(card(o) for o in options)}</div></section>')
    page = TEMPLATE.read_text(encoding="utf-8")
    for name, text in {
        "LANG": LANG, "DIR": DIR, "PAGE_TITLE": html.escape(plain(title)),
        "TITLE": title, "LEAD": lead, "CONTEXT": context, "OPTIONS": "".join(sections), "SOURCES": tail,
        "WARNINGS": "".join(f'<p class="warning" data-warning>{html.escape(m)}</p>' for m in heard),
        "LAYOUT_CHECK": LAYOUT_CHECK.read_text(encoding="utf-8").strip(),
    }.items():
        if "{{" + name + "}}" not in page:
            raise BuildError(f"the template has no {{{{{name}}}}}")
        page = page.replace("{{" + name + "}}", text)
    left = sorted(set(re.findall(r"\{\{\w+\}\}", page)))
    if left:
        raise BuildError(f"the template still holds {left}")
    count = check(page, values, heard)
    out.write_text(page, encoding="utf-8", newline="\n")
    print(f"{count} numbers checked", file=sys.stderr)
    return {"questions": [dict(for_the_question(qtitle, options), id=qid) for qid, qtitle, options in questions]}


def main(argv: list[str] | None = None) -> int:
    for stream in (sys.stdout, sys.stderr):
        if hasattr(stream, "reconfigure"):
            stream.reconfigure(encoding="utf-8")
    argv = sys.argv[1:] if argv is None else argv
    if argv == ["--measure"]:
        try:
            return _measure(sys.stdin.read())
        except BuildError as error:
            print(error, file=sys.stderr)
            return 1
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--model", type=pathlib.Path, required=True)
    parser.add_argument("--work", type=pathlib.Path, required=True)
    parser.add_argument("--out", type=pathlib.Path, required=True)
    args = parser.parse_args(argv)
    try:
        asked = build(args.model, args.out, args.work)
    except BuildError as error:
        print(f"no page written: {error}", file=sys.stderr)
        return 1
    print(json.dumps(asked, ensure_ascii=False, indent=1))
    return 0


if __name__ == "__main__":
    sys.exit(main())

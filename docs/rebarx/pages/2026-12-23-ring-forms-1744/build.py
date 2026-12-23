"""#1744's question: how the rings are detailed, spaced and marked.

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


# ---- QUESTION: #1744, #1746 and #1459, how the rings are drawn, spaced and marked ------------------------------------------

LANG, DIR = "ar", "rtl"
WORDS = {
    "recommended": "مُوصى به",
    "own": "توصية الجلسة: لا مصدر يحسمها.",
    "section": "القسم {letter} في الصفحة.",
}
MAIN = "edaece56"


def nm(text: str) -> str:
    """A name in running text, or a source's own words: not a number the page puts."""
    return f'<span data-name="">{html.escape(text)}</span>'


def nm_svg(text: str) -> str:
    return f'<tspan data-name="">{html.escape(text)}</tspan>'


def L(text: str) -> str:
    return f'<span class="ltr" style="white-space:nowrap;unicode-bidi:isolate">{text}</span>'


def question(model_path: pathlib.Path, v: Values, work: pathlib.Path):
    m = json.loads(pathlib.Path(model_path).read_text(encoding="utf-8"))
    crops = pathlib.Path(model_path).parent / "crops"
    data = lambda o: base64.b64encode((crops / f"{o}.png").read_bytes()).decode("ascii")

    def img(name: str, times: float, words: str) -> str:
        return (f'<figure class="shot"><img alt="{html.escape(plain(words))}" style="width:{m["crops"][name][0] * times:g}mm" '
                f'src="data:image/png;base64,{data(name)}"><figcaption>{words}</figcaption></figure>')

    def shots(*figures: str) -> str:
        return f'<div class="shots">{"".join(figures)}</div>'

    def said(form: str, case: str, words: str) -> None:
        if words not in m["words"][f"{form}-{case}"]:
            raise BuildError(f"{form}-{case} no longer writes {words}")

    def spaced(form: str) -> str:
        return shots(img(f"{form}-15-call0", 1, f"توزيع متساوٍ يقبل القسمة (الحالة {nm('15')})"),
                     img(f"{form}-15b-call0", 1, "توزيع متساوٍ لا يقبل القسمة (المسافة المكتوبة " + nm("1400") + ")"),
                     img(f"{form}-04-call0", 1, f"الوضع الافتراضي، آخر مسافة قصيرة (الحالة {nm('04')})"))

    def beside() -> str:
        w, h = m["crops"]["T-04-detail"]
        body = []
        for i, (o, name) in enumerate((("T", "TODAY"), ("A", "A"), ("B", "B"))):
            x = i * (w + 8)
            body.append(f'<text x="{x + 4:g}" y="11" style="font-size:9px;font-weight:700">{nm_svg(name)}</text>'
                        f'<image x="{x:g}" y="16" width="{w:g}" height="{h:g}" href="data:image/png;base64,{data(o + "-04-detail")}"/>')
        width = 3 * w + 16
        return (f'<svg class="tb" style="max-width:220mm" viewBox="-2 -2 {width + 4:g} {h + 22:g}" role="img" aria-label="case 04: TODAY, A, B">'
                f'<rect class="paper" x="-2" y="-2" width="{width + 4:g}" height="{h + 22:g}"/>{"".join(body)}</svg>')

    def schedule(rows: list) -> str:
        cells = lambda tag, values: "<tr>" + "".join(f'<{tag} style="padding:2px 10px;border:1px solid #999">{nm(str(x))}</{tag}>' for x in values) + "</tr>"
        return ('<div style="overflow-x:auto"><table dir="ltr" style="border-collapse:collapse;margin:8px 0">' + cells("th", ["Bar mark", "Type and size", "No. in each", "Total no.", "Length", "A", "B"])
                + "".join(cells("td", r) for r in rows) + "</table></div>")

    ring = lambda o: [r for r in m["bbs"][o] if r["Shape code"] == "75"]
    four, six = ring("T-04"), ring("T-06")
    row = lambda r: [r["Bar mark"], r["Type and size"], r["No. in each"], r["Total no."], r["Length"], r["A"], r["B"]]
    if any(six[0][k] != six[1][k] for k in ("Type and size", "Length", "A", "B")) or len(six) != 2 or len(four) != 2:
        raise BuildError("the cases' rings are no longer the ones the page describes")
    one = row(six[0]); one[2] += six[1]["No. in each"]; one[3] += six[1]["Total no."]
    for form, case, words in (("T", "15", "04 · 6 H20 @2000"), ("C", "15", "04 · 6 H20 @1800"), ("C", "15b", "04 · 8 H20 @1286"),
                              ("C", "04", "05, 06 · 6 H20 @2000, LAST 1000"), ("D", "15", "04 · 6 H20 EQUALLY SPACED, MAX. 2000"),
                              ("E", "15b", "04 · 8 H20 (7 SPACES @1285.7)"), ("F", "06", "04 · 4 H20 @1000"), ("F", "06", "04 · 3 H20 @2000")):
        said(form, case, words)

    v.put("k.rings", four[0]["No. in each"] + four[1]["No. in each"])
    v.put("k.lost", four[0]["No. in each"])
    v.put("k.small", four[0]["A"])
    v.put("k.big", four[1]["A"])
    v.put("k.typed", 2000)
    v.put("k.real", 1800)
    v.put("A.more", m["detail"]["A-04"] - m["detail"]["T-04"])
    v.put("B.more", m["detail"]["B-04"] - m["detail"]["T-04"])
    v.put("C.even", 1800)
    v.put("C.odd", 1286)
    v.put("C.over", 7 * 1286 - 9000)
    v.put("D.max", 2000)
    v.put("E.gap", 1285.7)
    v.put("F.count", one[2])
    v.put("F.rows", 1)
    v.put("G.rows", len(six))

    title = f"رسم الحلقات: {nm('#1744')} و{nm('#1746')} و{nm('#1459')}"
    lead = (f'<p>ثلاث مشاكل في حلقات القفص. <b>التفصيلة:</b> في الحالة {nm("04")} حلقتان مختلفتان، واللوحة ترسم واحدة فقط ({v.show("k.big")} مم). '
            f'{v.show("k.lost")} حلقات من {v.show("k.rings")} مقاسها {v.show("k.small")} مم، ولا يظهر على اللوحة. '
            f'<b>المسافة:</b> في الحالة {nm("15")} الحلقات مرسومة كل {v.show("k.real")} مم ومكتوب {v.show("k.typed")}. '
            f'<b>العلامة:</b> في الحالة {nm("06")} حلقة واحدة لها علامتان.</p>'
            f'<p>لكل مشكلة سؤال. الرسوم من RebarX نفسه ({L("main " + nm(MAIN))}).</p>')
    context = (
        f"<h2>التفصيلة في الحالة {nm('04')}: اليوم والخيارات</h2>" + beside() +
        "<h2>ما هو محسوم من قبل</h2><ul>"
        f"<li>للأسياخ الرئيسية اخترتَ «علامة واحدة» للسيخ المتطابق ({nm('#1459')}). السؤال الثالث هنا عن الحلقات والحلزون فقط.</li>"
        f"<li>الأطوال بلا فاصلة آلاف ({nm('#1560')}).</li></ul>")
    q1 = [
        Option("A", "تفصيلة واحدة وسطر لكل علامة",
               outcome=(f"<p>رسم واحد، وتحته سطر لكل علامة بمقاسها {L(nm('A'))} وطولها. يزيد الارتفاع {v.show('A.more')} مم فقط. "
                        "الثمن: الرسم بمقاس الحلقة الأكبر، والفرق يُقرأ من السطور.</p>"),
               drawing=shots(img("A-04-one", 0.8, f"الحالة {nm('04')}: مقاسان"), img("A-06-detail", 0.8, f"الحالة {nm('06')}: مقاس واحد وعلامتان")), recommended=True,
               reason="هكذا ترسم اللوحة الحلزون اليوم: تفصيلة واحدة وسطر لكل علامة. وكل حلقة تجد مقاسها.",
               brief=f"كل المقاسات مكتوبة، والارتفاع يزيد {v.show('A.more')} مم فقط. مثل تفصيلة الحلزون."),
        Option("B", "تفصيلة لكل علامة",
               outcome=(f"<p>كل حلقة برسمها ومقاسها، فلا لبس. لكنها تزيد الارتفاع {v.show('B.more')} مم لكل علامة، "
                        "وإذا لم يتسع العمود حذف RebarX كل التفاصيل من اللوحة.</p>"),
               drawing=shots(img("B-04-detail", 0.8, f"الحالة {nm('04')}")),
               brief=f"كل حلقة برسمها، لكن كل علامة تأخذ {v.show('B.more')} مم من ارتفاع اللوحة."),
    ]
    q2 = [
        Option("C", "المسافة المرسومة، بلا كسور، وآخر مسافة إن قصرت",
               outcome=(f"<p>{L(nm('@') + v.show('C.even'))} حين تتساوى، و{L(nm('@') + v.show('C.odd'))} حين لا تقبل القسمة (فرق {v.show('C.over')} مم على طول القفص كله)، "
                        f"و{L(nm('LAST 1000'))} لآخر مسافة قصيرة.</p>"),
               drawing=spaced("C"), recommended=True,
               reason=(f"رقم واحد يقيس به الحدّاد، في نفس صيغة اللوحة. و{L(nm('ACI MNL-66'))} (ص {nm('406')}) يقبل عدد القطع أو عدد المسافات ما دام واضحًا أيهما."),
               brief=f"المسافة الحقيقية: {v.show('C.even')}، أو {v.show('C.odd')} حين لا تقبل القسمة، ومعها آخر مسافة قصيرة."),
        Option("D", "المسافة المكتوبة حدًّا أقصى",
               outcome=(f"<p>{L(nm('EQUALLY SPACED, MAX. ') + v.show('D.max'))}. صحيح دائمًا، لكن الحدّاد يحسب المسافة بنفسه، والسطر أطول.</p>"),
               drawing=spaced("D"),
               brief=f"متساوية بحد أقصى {v.show('D.max')}. صحيح، لكن الحدّاد يحسب المسافة بنفسه."),
        Option("E", "عدد المسافات وطولها",
               outcome=(f"<p>الأدق: {L(nm('7 SPACES @') + v.show('E.gap', 1))}، ومجموعها طول القفص. "
                        f"هذه صيغة {L(nm('IStructE'))} و{L(nm('ACI MNL-66'))} لخط الأبعاد. لكن في السطر عددين قد يختلطان (الحلقات والمسافات)، وعُشر المليمتر لا يُقاس.</p>"),
               drawing=spaced("E"),
               brief=f"عدد المسافات وطولها ({v.show('E.gap', 1)}). الأدق، لكن في السطر عددين قد يختلطان."),
    ]
    marks = lambda form: shots(img(f"{form}-06-call0", 1, "المنطقة الأولى"), img(f"{form}-06-call1", 1, "المنطقة الثانية"))
    q3 = [
        Option("F", "علامة واحدة للمتطابق",
               outcome=(f"<p>سطر واحد في الجدول ({v.show('F.rows')}) بعدد {v.show('F.count')} حلقات للخازوق. وعلى الرسم تحمل المنطقتان العلامة {nm('04')}، ولكل منهما عددها ومسافتها. "
                        f"وينطبق هذا على الحلزون أيضًا (الحالة {nm('11')}).</p>"),
               drawing=marks("F") + schedule([one]), recommended=True,
               reason="هي قاعدتك نفسها للأسياخ الرئيسية: قطعة واحدة تُقص وتُربط مرة واحدة.",
               brief=f"{v.show('F.count')} حلقات في سطر واحد، مثل قرارك للأسياخ الرئيسية."),
        Option("G", "علامة لكل منطقة، كما هو اليوم",
               outcome=(f"<p>سطران في الجدول ({v.show('G.rows')}) لنفس الحلقة. العلامة تقول أين تُركّب، لكن المصنع يقص ويربط القطعة نفسها كصنفين.</p>"),
               drawing=marks("G") + schedule([row(r) for r in six]),
               brief=f"سطران ({v.show('G.rows')}) لنفس الحلقة. العلامة تقول أين تُركّب."),
    ]
    tail = ('<h2>المصادر</h2><ul class="sources" dir="ltr">'
            "<li><cite>ACI MNL-66(20), p. 406, the reprinted article's Example 3 and Fig. 4: a callout is clear when it says ties or spaces (your copy).</cite></li>"
            "<li><cite>IStructE, Standard Method of Detailing Structural Concrete, 3rd ed., p. 156, Fig. 7.32: spaces counted on a dimension line (your copy).</cite></li>"
            "<li><cite>#1744, #1746, #1459 (its answer for main bars, 2026-12-22), #1373 (which ring a detail draws), #1560 (no comma in thousands).</cite></li>"
            "<li><cite>Cases 04, 06 and 15 of docs/rebarx/cases (PRs #1750, #1751, #1753). The spacing that is not whole is case 15 with 1400 typed.</cite></li>"
            f"<li><cite>The prints: RebarX at main {MAIN}, patched in a copy (patch.py).</cite></li></ul>")
    return title, lead, context, [("detail", "كم تفصيلة للحلقات؟", q1), ("spacing", "كيف تُكتب المسافة بين الحلقات؟", q2),
                                  ("mark", "الحلقات والحلزون المتطابقة: علامة واحدة أم علامة لكل منطقة؟", q3)], tail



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

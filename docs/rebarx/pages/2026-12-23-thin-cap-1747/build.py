"""#1747's question: what RebarX says when main bars come out of a thin cap.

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


# ---- QUESTION: #1747, main bars that come out of a thin cap ---------------------------------------------------------------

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
    crops, prints = pathlib.Path(model_path).parent / "crops", m["prints"]
    data = lambda o: base64.b64encode((crops / f"{o}.png").read_bytes()).decode("ascii")

    def shot(o: str, words: str) -> str:
        return (f'<div class="shots"><figure class="shot"><img alt="{html.escape(plain(words))}" style="width:{m["crop"][0]}mm" '
                f'src="data:image/png;base64,{data(o)}"><figcaption>{words}</figcaption></figure></div>')

    def finding(level: str, title: str, detail: str) -> str:
        return ('<div dir="ltr" style="border:1px solid #888;border-radius:6px;padding:8px 12px;margin:8px 0;max-width:150mm;text-align:left">'
                f'<b>{nm(level)}</b> · {nm(title)}<br>{nm(detail)}</div>')

    def beside(names: list) -> str:
        w, h = m["crop"]
        body = []
        for i, (o, name) in enumerate(names):
            x, limit = i * (w + 5), prints[o]["limit"] + 14
            body.append(f'<text x="{x + w / 2:g}" y="9" text-anchor="middle" style="font-size:7px;font-weight:700">{nm_svg(name)}</text>'
                        f'<image x="{x:g}" y="14" width="{w:g}" height="{h:g}" href="data:image/png;base64,{data(o)}"/>'
                        f'<line x1="{x + 28:g}" x2="{x + w - 2:g}" y1="{limit:g}" y2="{limit:g}" style="stroke:#c0261d;stroke-width:.6;stroke-dasharray:3 2"/>')
        width, height = len(names) * (w + 5) - 5, h + 16
        return (f'<svg class="tb" style="max-width:none" viewBox="-2 -2 {width + 4:g} {height + 4:g}" role="img" aria-label="the pile\'s head: {", ".join(n for _, n in names)}">'
                f'<rect class="paper" x="-2" y="-2" width="{width + 4:g}" height="{height + 4:g}"/>{"".join(body)}</svg>')

    for key in ("thick", "embed", "bar", "proj", "cover", "up", "room", "out", "fits", "need", "fc", "fy", "compression", "tension"):
        v.put("k." + key, m[key])
    v.put("k.kg", prints["T"]["kg"])
    v.put("A.kg", prints["T"]["kg"])
    v.put("B.kg", prints["T"]["others"])
    v.put("C.fits", m["fits"])
    v.put("C.room", m["room"])
    v.put("D.from", prints["T"]["length"])
    v.put("D.to", prints["S"]["length"])
    v.put("D.less", prints["T"]["main"] - prints["S"]["main"])
    v.put("E.leg", m["leg"])
    v.put("E.times", m["leg"] / m["bar"])

    title = f"المشكلة {nm('#1747')}: أسياخ تخرج من أعلى القاعدة"
    lead = (f'<p>في الحالة {nm("14")} سمك القاعدة {v.show("k.thick")} مم، والأسياخ تدخلها {v.show("k.proj")} مرة القطر، أي {v.show("k.up")} مم. '
            f'فيخرج كل سيخ {v.show("k.out")} مم فوق سطح القاعدة. اللوحة ترسمه هكذا، والجدول يطلبه بهذا الطول، ولا ينبّه RebarX إلى شيء.</p>'
            f'<p>سؤالان: ما درجة التنبيه (A وB)، وماذا يقترح (C وD وE). الرسوم من RebarX نفسه ({L("main " + nm(MAIN))}).</p>')
    context = (
        "<h2>اليوم والخيارات جنبًا إلى جنب</h2>" + beside([("T", "TODAY"), ("S", "C, D"), ("E", "E")]) +
        f'<p class="note">الخط الأحمر المتقطع هو أعلى حد مسموح لطرف السيخ. أضفته أنا للصفحة وليس على اللوحة.</p>'
        "<h2>الحد نفسه محسوم من الكود</h2>"
        f"<p>طرف السيخ يقف تحت سطح القاعدة بغطاء {v.show('k.cover')} مم. هذا ما يطلبه {L(nm('ACI 318-19'))} (الجدول {nm('20.5.1.3.1')}) "
        f"و{L(nm('SBC 304-18'))} (الجدول {nm('20.6.1.3.1')}) لقاعدة تلامس التربة وسيخ قطره {v.show('k.bar')} مم. والأسياخ حتى {nm('16')} مم غطاؤها {nm('40')} مم.</p>"
        f"<p>فالمتاح هنا: {v.show('k.thick')} − {v.show('k.embed')} (دخول رأس الخازوق) − {v.show('k.cover')} = {v.show('k.room')} مم، أي {v.show('k.fits')} مرة القطر. "
        f"ولكي تتسع القاعدة لـ {v.show('k.proj')} مرة القطر يلزم سمك {v.show('k.need')} مم. حديد القاعدة العلوي لا يعرفه RebarX، وقد يقلل المتاح أكثر.</p>"
        "<h2>لماذا لا يكفي تقصير السيخ</h2>"
        f"<p>السيخ يدخل القاعدة ليثبت فيها. مثال: خرسانة {v.show('k.fc')} وحديد {v.show('k.fy')} {L(nm('MPa'))}. طول التثبيت حسب "
        f"{L(nm('ACI 318'))} نحو {v.show('k.compression')} مم في الضغط، فيكفيه المتاح. لكنه في الشد نحو {v.show('k.tension')} مم ({nm('25.4.2.3')} و{nm('25.4.9.2')})، فلا يكفيه. "
        "RebarX لا يعرف هل الخازوق في شد، فالقرار لمصمم المنشأ.</p>")
    words = "They project 1,000 mm above the cut-off (40Ø). The cap has room for 475 mm: 600 thick, less 75 embedment and 50 cover."
    q1 = [
        Option("A", f"تحذير ({L(nm('Warning'))})",
               outcome=(f"<p>التنبيه يظهر في النتائج، واللوحة والجدول ({v.show('A.kg')} كجم) يصدران كما هما. "
                        "الثمن: يمكن لأحد أن يتجاهل التحذير ويصدر لوحة لا تُنفّذ.</p>"),
               drawing=finding("Warning", "P1: main bars come out of the pile cap", words), recommended=True,
               reason=(f"هكذا يعامل RebarX الحالة الشبيهة: القفص الأطول من خازوقه تحذير ({nm('P-05')}). الأطوال محسوبة صح حسب المدخلات، "
                       "وغالبًا الخطأ في سمك القاعدة المكتوب."),
               brief=f"التنبيه يظهر، واللوحة والجدول ({v.show('A.kg')} كجم) يصدران كما هما، مثل القفص الأطول من خازوقه."),
        Option("B", f"خطأ ({L(nm('Error'))})",
               outcome=(f"<p>الأسياخ الرئيسية تخرج من الجدول، فيبقى {v.show('B.kg')} كجم من {v.show('k.kg')}، ولا تصدر {L(nm('Sheet 2'))} حتى يُصلح المدخل. "
                        "لا تخرج لوحة خطأ أبدًا، لكن من لم يصله سمك القاعدة النهائي يتوقف عمله.</p>"),
               drawing=finding("Error", "P1: main bars come out of the pile cap", words + " Sheet 2 is not made until this is fixed."),
               brief=f"لا لوحة حتى الإصلاح، والجدول بلا الأسياخ الرئيسية: {v.show('B.kg')} كجم من {v.show('k.kg')}."),
    ]
    q2 = [
        Option("C", "يقول أطول دخول ممكن، والقرار للمهندس",
               outcome=(f"<p>التنبيه يكتب أن المتاح {v.show('C.fits')} مرة القطر ({v.show('C.room')} مم)، وأن استخدامه يحتاج موافقة المصمم على التثبيت، أو تُزاد القاعدة. "
                        f"إذا كتب المهندس {nm('19')} في {L(nm('Settings'))} صارت اللوحة كما في الرسم.</p>"),
               drawing=finding("Suggestion", "Bar projection: 19Ø is the most that fits.", "Use it only if the designer confirms the anchorage, or use a thicker cap.")
               + shot("S", "بعد أن يختار المهندس المتاح"), recommended=True,
               reason="يعطي الرقم الجاهز، ولا يغيّر التثبيت دون علم أحد.",
               brief=f"يكتب المتاح: {v.show('C.fits')} مرة القطر ({v.show('C.room')} مم)، بشرط موافقة المصمم على التثبيت."),
        Option("D", "تقصير السيخ تلقائيًا",
               outcome=(f"<p>طول السيخ ينزل من {v.show('D.from')} إلى {v.show('D.to')} مم، والحديد يقل {v.show('D.less')} كجم. الرسم نفسه كما في C. "
                        "لكن التثبيت قلّ إلى أقل من النصف دون قرار من المصمم.</p>"),
               drawing=shot("S", "اللوحة مباشرة، بلا تغيير من المهندس"),
               brief=f"السيخ من {v.show('D.from')} إلى {v.show('D.to')} مم تلقائيًا، والتثبيت يقل دون قرار من المصمم."),
        Option("E", "المتاح الآن، والسيخ المثني لاحقًا",
               outcome=(f"<p>كل ما في C، ثم يُبنى سيخ بطرف مثني داخل القاعدة: رجل {v.show('E.leg')} مم ({v.show('E.times')} مرة القطر، {L(nm('ACI 318'))} الجدول {nm('25.3.1')}). "
                        "المثني يثبت في سمك أقل. لكنه شكل جديد في الرسم والجدول والوصلات، والثني يعيق صب الخازوق إذا نُفّذ قبله.</p>"),
               drawing=shot("E", "شكل مقترح، لا يرسمه RebarX اليوم"),
               brief=f"مثل C الآن، ثم شكل جديد برجل {v.show('E.leg')} مم داخل القاعدة. عمل أكبر."),
    ]
    tail = ('<h2>المصادر</h2><ul class="sources" dir="ltr">'
            "<li><cite>ACI 318-19 (the bilingual copy), 20.5.1.3.1 and Table 20.5.1.3.1; 13.2.8 (development in pile caps); 18.13.6.2 (SDC C to F: pile bars embedded a development length in the cap).</cite></li>"
            "<li><cite>SBC 304-CR-18, 20.6.1.3.1 and Table 20.6.1.3.1 (your library). It carries the same covers. The 2024 edition was not checked: its text could not be read by search.</cite></li>"
            "<li><cite>ACI CODE-318-25 (SI), 25.3.1, 25.4.2.3, 25.4.9.2. The anchorage example takes every factor as 1.0.</cite></li>"
            "<li><cite>#1747 (the finding), case 14 of docs/rebarx/cases (PR #1753), #923 (first seen).</cite></li>"
            f"<li><cite>The prints: RebarX at main {MAIN}. E is a patched copy (patch.py).</cite></li></ul>")
    return title, lead, context, [("level", "ما درجة التنبيه؟", q1), ("suggest", "ماذا يقترح التنبيه؟", q2)], tail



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

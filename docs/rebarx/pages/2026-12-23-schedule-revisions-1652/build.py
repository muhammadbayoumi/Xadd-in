"""#1652's question: how a revised schedule marks its changed lines.

    python -P build.py --model model.json --work . --out index.html > question.json

model.json is measure.py's, from the product's own schedules of one pile in four issues. The machinery is #1560's page's (docs/rebarx/pages/2026-12-23-legend-forms-1560/build.py), and every number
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
# ---- QUESTION: #1652, a revised schedule marks its changed lines ------------------------------------------------------------

LANG, DIR = "ar", "rtl"
WORDS = {
    "recommended": "مُوصى به",
    "own": "توصية الجلسة: لا مصدر يحسمها.",
    "section": "القسم {letter} في الصفحة.",
}
MAIN = "8139cd20"


def nm(text: str) -> str:
    """A name in running text, or a source's own words: not a number the page puts."""
    return f'<span data-name="">{html.escape(text)}</span>'


def nm_svg(text: str) -> str:
    return f'<tspan data-name="">{html.escape(text)}</tspan>'


def L(text: str) -> str:
    return f'<span class="ltr" style="white-space:nowrap;unicode-bidi:isolate">{text}</span>'


def question(model_path: pathlib.Path, v: Values, work: pathlib.Path):
    m = json.loads(pathlib.Path(model_path).read_text(encoding="utf-8"))
    issues, shift = m["issues"], m["shift"]
    COLS = (("Bar mark", 20), ("Type and size", 24), ("No. in each", 20), ("Total no.", 17), ("Length", 16), ("Shape code", 19), ("A", 13), ("B", 11))

    def schedule(rows, marks, name, note=None, typed=False):
        """One issue's lines with their Rev, a changed line shaded."""
        w = sum(c for _, c in COLS) + 13
        h, out, x = 6.4, [], 0
        for label, c in COLS + (("Rev", 13),):
            out.append(f'<text x="{x + 1.5:g}" y="4.6" style="font-size:3px;font-weight:700">{nm_svg(label)}</text>'); x += c
        for i, r in enumerate(rows):
            y = (i + 1) * h
            rev = marks[r["Bar mark"]]
            if rev:
                out.append(f'<rect x="0" y="{y:g}" width="{w}" height="{h}" fill="#f3e2b8"/>')
            x = 0
            for label, c in COLS:
                cell = "" if r[label] is None else f'{r[label]:g}' if isinstance(r[label], (int, float)) else r[label]
                out.append(f'<text x="{x + 1.5:g}" y="{y + 4.5:g}" style="font-size:3.2px;fill:#16202a">{nm_svg(cell)}</text>'); x += c
            if rev or typed:
                box = f'<rect x="{x + .8:g}" y="{y + .9:g}" width="11.4" height="{h - 1.8:g}" fill="#fff" stroke="#3b6fb5" stroke-width=".35"/>' if typed else ""
                out.append(box + (f'<text x="{x + 4.6:g}" y="{y + 4.5:g}" style="font-size:3.4px;font-weight:700;fill:#16202a">{nm_svg(rev)}</text>' if rev else ""))
        for i in range(len(rows) + 2):
            out.append(f'<path d="M0 {i * h:g}H{w}" stroke="#7a8791" stroke-width=".2"/>')
        x = 0
        for _, c in COLS + (("", 13),):
            out.append(f'<path d="M{x} 0V{(len(rows) + 1) * h:g}" stroke="#7a8791" stroke-width=".2"/>'); x += c
        out.append(f'<path d="M{x} 0V{(len(rows) + 1) * h:g}" stroke="#7a8791" stroke-width=".2"/>')
        height = (len(rows) + 1) * h
        svg = (f'<svg class="tb" style="max-width:{w * 1.05:g}mm;direction:ltr" viewBox="-1 -1 {w + 2} {height + 2:g}" role="img" aria-label="{html.escape(name)}">'
               f'<rect class="paper" x="-1" y="-1" width="{w + 2}" height="{height + 2:g}"/>{"".join(out)}</svg>')
        return f'<p class="cap">{note or name}</p><div style="overflow-x:auto" dir="ltr"><div style="min-width:560px">{svg}</div></div>'

    def frame(title, body, height, name):
        """A sketch of a small window, for where the user acts."""
        return (f'<div style="overflow-x:auto" dir="ltr"><div style="min-width:420px"><svg class="tb" style="max-width:130mm;direction:ltr" viewBox="0 0 130 {height}" role="img" aria-label="{html.escape(name)}">'
                f'<rect x=".3" y=".3" width="129.4" height="{height - .6}" rx="2" fill="#fff" stroke="#7a8791" stroke-width=".4"/>'
                f'<text x="4" y="7" style="font-size:4px;font-weight:700;fill:#16202a">{nm_svg(title)}</text>{body}</svg></div></div>')

    say = lambda x, y, words, more="": f'<text x="{x}" y="{y}" style="font-size:3.5px;fill:#16202a;{more}">{nm_svg(words)}</text>'
    button = lambda x, y, w, words: (f'<rect x="{x}" y="{y}" width="{w}" height="8" rx="1.5" fill="#2f5f9e"/>'
                                     f'<text x="{x + w / 2:g}" y="{y + 5.3:g}" text-anchor="middle" style="font-size:3.5px;font-weight:600;fill:#fff">{nm_svg(words)}</text>')

    last = issues[-1]
    changed = {i["rev"]: sum(1 for x in i["marks"].values() if x == i["rev"]) for i in issues[1:]}
    if last["marks"] != {"P1-01": "2", "P1-02": "1", "P1-03": "1", "P1-04": ""} or set(shift["marks"].values()) != {"3"}:
        raise BuildError("the issues no longer change the lines the page describes")
    ring_was, ring_is = last["rows"][-1], shift["rows"][-1]
    if ring_was["Length"] != ring_is["Length"] or ring_was["Bar mark"] == ring_is["Bar mark"]:
        raise BuildError("the last issue no longer renumbers an unchanged ring")
    pitch = [i["rows"][1]["B"] for i in issues]
    count = [i["rows"][0]["No. in each"] for i in issues]

    v.put("k.p0", pitch[0]); v.put("k.p1", pitch[1])
    v.put("k.c1", count[1]); v.put("k.c2", count[2])
    v.put("k.lines1", changed["1"])
    v.put("k.lines2", changed["2"])
    v.put("A.shift", len(shift["rows"]))
    v.put("A.stock", 9000)
    c = m["counts"]
    if (c["right"], c["overwritten"]) != (1, 0) or c["wrong_file"] <= c["right"]:
        raise BuildError("the wrong workbook and the trial export no longer do what the page says")
    v.put("A.right", c["right"])
    v.put("B.right", c["right"])
    v.put("B.wrong", c["wrong_file"])
    v.put("B.lost", c["older_lost"])
    v.put("C.typed", c["typed"])
    v.put("D.right", c["right"])
    v.put("E.right", c["right"])
    v.put("E.marked", c["overwritten"])

    title = f"المشكلة {nm('#1652')}: جدول مُعدَّل لا يُظهر الأسطر التي تغيّرت"
    lead = (f'<p>حين تُصدر الجدول مرة ثانية، يجب أن يعرف المصنع أي أسطر تغيّرت. {L(nm("BS 8666:2020"))} (البند {nm("5.3")}) يطلب علامة على كل سطر '
            'تأثّر بالتعديل. لكن RebarX لا يحفظ أسطر الإصدار السابق، فيبقى عمود Rev فارغًا.</p>'
            f'<p>المثال: الحالة {nm("01")} في ثلاثة إصدارات. الإصدار {nm("1")} غيّر خطوة الحلزون من {v.show("k.p0")} إلى {v.show("k.p1")} مم. '
            f'والإصدار {nm("2")} زاد الأسياخ الرئيسية من {v.show("k.c1")} إلى {v.show("k.c2")}. الأعداد من RebarX نفسه ({L("main " + nm(MAIN))}).</p>')
    context = (
        "<h2>ما سيظهر في الجدول: محسوم من المراجع</h2>"
        + schedule(last["rows"], last["marks"], "Case 01, issue 2", f"الإصدار {nm('2')} من جدول {nm('P1')}، والأسطر المعلَّمة مظللة هنا للشرح فقط")
        + "<ul>"
        f"<li>السطر الذي تغيّر يأخذ حرف الإصدار الجديد: {v.show('k.lines1')} في الإصدار {nm('1')}، و{v.show('k.lines2')} في الإصدار {nm('2')}.</li>"
        f"<li>السطر الذي لم يتغيّر يحتفظ بآخر إصدار غيّره، كما يوصي {L(nm('IStructE'))}. لذلك يبقى سطرا الحلزون على {nm('1')}.</li>"
        "<li>السطر الذي لم يتغيّر منذ الإصدار الأول يبقى فارغًا.</li></ul>"
        "<p>يبقى سؤالان: كيف يعرف RebarX ما كان في الإصدار السابق، ومتى يُعتبر الجدول صادرًا.</p>")
    typed = dict(last["marks"], **{"P1-03": ""})
    q1 = [
        Option("A", "RebarX يحفظ أسطر كل إصدار في ملف المشروع",
               outcome=("<p>عند كل إصدار تُحفظ أسطر الجدول داخل ملف Excel نفسه، ثم يقارن RebarX ويضع العلامات وحده. لا تكتب شيئًا، والملف يحمل تاريخه معه.</p>"
                        f"<p>انتبه: إذا أضاف تعديلٌ سيخًا جديدًا تحركت أرقام العلامات بعده. لو صار طول السيخ الخام {v.show('A.stock')} مم مثلًا، "
                        f"تتعلّم الأسطر الـ{v.show('A.shift')} كلها، حتى الحلقة التي لم يتغيّر مقاسها، لأن علامتها صارت {L(nm(ring_is['Bar mark']))} بدل {L(nm(ring_was['Bar mark']))}.</p>"),
               drawing=schedule(shift["rows"], shift["marks"], "Case 01, issue 3, marks renumbered", f"الإصدار {nm('3')}: علامة زادت، فتحركت كل العلامات بعدها"),
               recommended=True,
               reason="هي الوحيدة التي لا تعتمد على ذاكرة أحد: لا سطر يُنسى ولا ملف قديم يُطلب.",
               brief=f"المقارنة تلقائية من ملف المشروع نفسه. في الإصدار {nm('2')} تغيّر سطر واحد، فيعلّم {v.show('A.right')}."),
        Option("B", "تختار ملف الإصدار السابق ليقارن به",
               outcome=("<p>لا يُحفظ شيء في الملف. عند الإصدار تختار نسخة الملف السابقة، ويقارن RebarX الاثنين.</p>"
                        f"<p>لو اخترت في المثال نسخة الإصدار {nm('0')} بدل {nm('1')}، تتعلّم {v.show('B.wrong')} أسطر بدل {v.show('B.right')}، دون أن يعرف أحد. "
                        f"وملف واحد لا يخبر بالعلامات الأقدم، فيضيع Rev {nm('1')} عن {v.show('B.lost')} من الأسطر.</p>"),
               drawing=frame("Compare with the last issue", say(4, 16, "Last issue's workbook") + '<rect x="4" y="19" width="92" height="8" rx="1" fill="#fff" stroke="#7a8791" stroke-width=".35"/>'
                             + say(6, 24.4, "Tower A piles - Rev 1.xlsx") + button(100, 19, 26, "Choose"), 32, "Option B, a sketch"),
               brief=f"تختار النسخة السابقة كل مرة. في المثال نسخة خطأ تعلّم {v.show('B.wrong')} أسطر بدل {v.show('B.right')}."),
        Option("C", "تكتب Rev بيدك أمام كل سطر",
               outcome=(f"<p>عمود تكتب فيه الإصدار لكل علامة. هو الأبسط، لكن السطر المنسي لا ينبّه إليه أحد. في الصورة نُسي {L(nm('P1-03'))}، "
                        f"فقد يصنعه المصنع بالمقاس القديم. وإذا تحركت العلامات كما في A، تراجع الأسطر الـ{v.show('C.typed')} كلها بيدك.</p>"),
               drawing=schedule(last["rows"], typed, "Option C, typed by hand, one line missed", f"الإصدار {nm('2')} مكتوبًا باليد، وسطر منسي", typed=True),
               brief=f"الأبسط، لكن السطر المنسي لا ينبّه إليه أحد، وقد تكتب {v.show('C.typed')} أسطر في إصدار واحد."),
    ]
    q2 = [
        Option("D", "زر «Issue» تضغطه عند الإصدار",
               outcome=("<p>تضيف سطر الإصدار في جدول Revisions كما تفعل اليوم، ثم تضغط الزر مرة واحدة، فتُحفظ الأسطر باسم هذا الإصدار. "
                        f"كل تصدير قبله تجربة لا تُحفظ، فيبقى السطر المتغيّر في المثال ({v.show('D.right')}) معلَّمًا. وإذا أضفت إصدارًا جديدًا ولم تضغط الزر للسابق، ينبّهك RebarX.</p>"),
               drawing=frame("Issue Rev 2", say(4, 16, "1 line changed since Rev 1: P1-01.") + say(4, 22.5, "The schedule is kept as Rev 2 in this workbook.")
                             + button(98, 27, 28, "Issue"), 39, "Option D, a sketch"),
               recommended=True,
               reason="أنت وحدك تعرف متى خرج الجدول من المكتب، والنسيان هنا يظهر بتنبيه ولا يمر صامتًا.",
               brief=f"ضغطة لكل إصدار، والتصدير للتجربة لا يمحو علامة: يبقى السطر المتغيّر ({v.show('D.right')}) معلَّمًا."),
        Option("E", "كل تصدير PDF يُحفظ تلقائيًا",
               outcome=("<p>لا ضغطة إضافية: آخر تصدير باسم الإصدار هو الذي يُحفظ. لكن لو عدّلت بعد الإصدار ثم صدّرت للتجربة قبل أن تضيف الإصدار الجديد، "
                        f"تُستبدل الأسطر الصادرة بالمعدّلة. في المثال يتعلّم {v.show('E.marked')} سطر بدل {v.show('E.right')}، ودون تنبيه.</p>"),
               drawing=frame("Export PDF", say(4, 16, "Rev 2 was exported before. This export replaces what is kept for Rev 2.") + button(98, 21, 28, "Export"), 33, "Option E, a sketch"),
               brief=f"بلا ضغطة إضافية، لكن تصدير تجربة قد يمحو ما صدر فعلًا: {v.show('E.marked')} علامة بدل {v.show('E.right')}."),
    ]
    tail = ('<h2>ملاحظات</h2><p>السؤال الثاني يخص A. الصور الصغيرة في B وD وE رسوم توضيحية وليست تصميم النافذة. '
            'السحابة حول التعديل على اللوحات نفسها ليست في هذا السؤال.</p>'
            '<h2>المصادر</h2><ul class="sources" dir="ltr">'
            "<li><cite>BS 8666:2020, 5.3: the lines a revision affects are indicated on the schedule, and the reference's revision goes up in order (your copy).</cite></li>"
            "<li><cite>IStructE, Standard Method of Detailing Structural Concrete, 3rd ed., chapter 2, electronic data interchange: a mark keeps the revision it was last changed at (your copy).</cite></li>"
            "<li><cite>#1652 (this problem), #1649 (the A4 schedule and its Rev column), #1264 (the Revisions table, one for the project).</cite></li>"
            f"<li><cite>The rows: case 01 of docs/rebarx/cases at main {MAIN}, with the pitch, the count and the stock length changed in turn; the marks by rev1652.py.</cite></li></ul>")
    return title, lead, context, [("rows", "كيف يعرف RebarX ما تغيّر عن الإصدار السابق؟", q1), ("issue", "متى تُحفظ أسطر الإصدار؟", q2)], tail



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

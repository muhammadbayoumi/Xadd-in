"""#1522's question: how RebarX checks the bored-pile detailing rules the case studies break with no finding, and which
code a new project starts on.

    python -P build.py --model runs/out-y2020/review.json --work runs --out index.html > question.json

The model is #1513's case harness, run on main 5ae288f7 with BS 8666:2020 (patch2020.py, the owner's default on #1555),
and review.py, the study's clause checker, run on its facts:

    python -P review.py runs/out-y2020/facts.json runs/out-y2020/review.json

Every count on the page is made from review.json's verdicts: the checks that fail, by the source each names, less those
RebarX raises today ("flagged"). The machinery is #1560's page's (docs/rebarx/pages/2026-12-23-legend-forms-1560/build.py),
and every number shown is checked.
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


# ---- QUESTION: #1522, the bored-pile detailing rules RebarX does not check ----------------------------------------------

LANG, DIR = "ar", "rtl"
WORDS = {
    "recommended": "مُوصى به",
    "own": "توصية الجلسة: لا مصدر يحسمها.",
    "section": "القسم {letter} في الصفحة.",
}
MAIN = "5ae288f7"                       # main as the harness built on it
SHOW, SHOW_TYPE = "cs02", "P1"          # the case drawn: the 24 P1 piles of CS-02
# The three sets a project could pick, each by the sources review.py names for its checks.
CODES = [("aci", "ACI 318", ["ACI 318M-25"]),
         ("en", "EN 1536", ["EN 1536:2010+A1:2015"]),
         ("gec", "AASHTO + GEC 10", ["AASHTO LRFD 10th ed. (2024)", "FHWA GEC 10 (FHWA-NHI-18-024)"])]
SHORT = {"ACI 318M-25": "ACI 318M-25", "EN 1536:2010+A1:2015": "EN 1536", "AASHTO LRFD 10th ed. (2024)": "AASHTO",
         "FHWA GEC 10 (FHWA-NHI-18-024)": "GEC 10"}


def nm(text: str) -> str:
    """A name in running text, or a source's own words: not a number the page puts."""
    return f'<span data-name="">{html.escape(text)}</span>'


def nm_svg(text: str) -> str:
    return f'<tspan data-name="">{html.escape(text)}</tspan>'


def L(text: str) -> str:
    # One line, isolated: a short English run inside the Arabic, kept whole and in its own order.
    return f'<span class="ltr" style="white-space:nowrap;unicode-bidi:isolate">{text}</span>'


def _t(x: float, y: float, body: str, size: float, anchor: str = "start", bold: bool = False, cls: str = "") -> str:
    weight = 700 if bold else 400
    attrs = f'x="{x:.2f}" y="{y:.2f}" style="font-size:{size:g}px;font-weight:{weight}" text-anchor="{anchor}"'
    if cls:
        attrs += f' class="{cls}"'
    return f"<text {attrs}>{body}</text>"


def svg(name: str, width: float, height: float, body: list) -> str:
    return (f'<svg class="tb" viewBox="-2 -2 {width + 4:g} {height + 4:g}" role="img" aria-label="{html.escape(name)}">'
            f'<rect class="paper" x="-2" y="-2" width="{width + 4:g}" height="{height + 4:g}"/>' + "".join(body) + "</svg>")


# ---- the model: review.py's verdicts on the run ----------------------------------------------------------------------

def failing(review: dict) -> list:
    """Every check that fails, as (case, type, check): the run's breaks of the clauses read for #1513."""
    out = []
    for c in review["cases"]:
        for t in c["types"]:
            for k in t["checks"]:
                if k["verdict"] == "fails":
                    out.append((c["id"], t["mark"], k))
    return out


def code_of(check: dict) -> str:
    return next(key for key, _, sources in CODES if check["source"] in sources)


def messages(name: str, lines: list) -> str:
    """The window's Messages list for one pile type, as these warnings would read: each line its clause, the limit and
    the value. The wording is not decided: the drawing shows what each warning says, not its final words."""
    width, pitch = 150.0, 8.5
    body = [f'<rect class="rule" x="0" y="0" width="{width:g}" height="{max(1, len(lines)) * pitch + 9.5:g}"/>',
            _t(2, 5.0, nm_svg("MESSAGES · CS-02 · P1"), 2.6, cls="mut")]
    if not lines:
        body.append(_t(2, 13.0, "NO WARNING", 3.0, cls="mut"))
    for i, line in enumerate(lines):
        y = 13.0 + i * pitch
        body.append(f'<path style="fill:#b8860b" d="M2 {y:.2f} l1.9 -3.3 l1.9 3.3 z"/>')
        body.append(_t(6.5, y, line, 3.0))
    return svg(name, width, max(1, len(lines)) * pitch + 9.5, body)


def line_of(k: dict, v: Values, key: str) -> str:
    """A warning's words, every number in it tied to the model: what fails, the value against the limit, the clause."""
    value = re.sub(r"\d+(?:\.\d+)?", lambda m: f'<tspan data-key="{key}.v">{m.group(0)}</tspan>', html.escape(k["value"]), count=1)
    limit = re.sub(r"\d+(?:\.\d+)?", lambda m: f'<tspan data-key="{key}.l">{m.group(0)}</tspan>', html.escape(k["limit"]), count=1)
    v.put(key + ".v", float(re.search(r"\d+(?:\.\d+)?", k["value"]).group(0)))
    v.put(key + ".l", float(re.search(r"\d+(?:\.\d+)?", k["limit"]).group(0)))
    what = {"L": "LONGITUDINAL STEEL", "T": "SPIRAL CLEAR GAP", "C": "COVER", "P": "LAPS AT ONE LEVEL",
            "S": "BAR CLEAR GAP", "R": "CAGE LENGTH", "B": "BAR COUNT"}[k["id"][0]]
    return f"{nm_svg(what)} {value} · {nm_svg('LIMIT')} {limit} · {nm_svg(SHORT[k['source']] + ' ' + k['clause'])}"


# ---- the question ---------------------------------------------------------------------------------------------------

def question(model_path: pathlib.Path, v: Values, work: pathlib.Path):
    review = json.loads(pathlib.Path(model_path).read_text(encoding="utf-8"))
    fails = failing(review)
    new = [(c, t, k) for c, t, k in fails if not k.get("flagged")]      # what RebarX does not raise today
    types = sum(len(c["types"]) for c in review["cases"])
    v.put("k.cases", len(review["cases"]))
    v.put("k.types", types)
    v.put("k.fails", len(fails))
    v.put("k.new", len(new))
    v.put("k.flagged", len(fails) - len(new))
    per_code = {key: [(c, t, k) for c, t, k in new if code_of(k) == key] for key, _, _ in CODES}
    for key, _, _ in CODES:
        v.put(f"k.{key}", len(per_code[key]))
        v.put(f"k.{key}.types", len({(c, t) for c, t, _ in per_code[key]}))
    v.put("B.all", len(new))
    for key, _, _ in CODES:
        v.put(f"A.{key}", len(per_code[key]))
    v.put("C.silent", len(new))
    for letter, key in (("D", "aci"), ("E", "en"), ("F", "gec")):
        v.put(f"{letter}.n", len(per_code[key]))
        v.put(f"{letter}.types", len({(c, t) for c, t, _ in per_code[key]}))

    # The rows of the table: each check that fails somewhere, with the types it fails on.
    by_check = {}
    for c, t, k in new:
        by_check.setdefault(k["id"], {"k": k, "where": []})["where"].append(f"{c.upper().replace('CS', 'CS-')}/{t}")
    rows = []
    for i, (cid, row) in enumerate(sorted(by_check.items(), key=lambda x: (code_of(x[1]["k"]), x[0]))):
        k = row["k"]
        key = f"r{i}"
        v.put(key + ".n", len(row["where"]))
        where = [w + (f"{chr(0xA0)}×{row['where'].count(w)}" if row["where"].count(w) > 1 else "") for w in sorted(set(row["where"]))]
        rows.append(f"<tr><td>{nm(SHORT[k['source']] + ' ' + k['clause'])}</td><td>{nm(k['nature'])}</td>"
                    f"<td>{nm(k['requirement'])}</td><td>{v.show(key + '.n')}</td>"
                    f"<td><span dir=\"ltr\" style=\"unicode-bidi:isolate\">{nm(', '.join(where))}</span></td></tr>")
    table = ("<table class=\"grid\"><thead><tr><th>البند</th><th>نوعه</th><th>ما يطلبه</th><th>التنبيهات</th><th>أين</th>"
             "</tr></thead><tbody>" + "".join(rows) + "</tbody></table>")

    # CS-02's P1, the case drawn: its warnings under each set, and under all of them.
    show = [(c, t, k) for c, t, k in new if c == SHOW and t == SHOW_TYPE]
    lines = {key: [line_of(k, v, f"m.{key}.{i}") for i, (_, _, k) in enumerate(x for x in show if code_of(x[2]) == key)]
             for key, _, _ in CODES}
    union = [line_of(k, v, f"m.all.{i}") for i, (_, _, k) in enumerate(show)]
    for key, _, _ in CODES:
        v.put(f"k.show.{key}", len(lines[key]))
    v.put("k.show.all", len(union))
    if len(lines["aci"]) != 0 or len(lines["en"]) != 1:
        raise BuildError("CS-02 P1's warnings under ACI 318 or EN 1536 are no longer what options D and E say in words")
    cover = [k for _, _, k in show + [(SHOW, SHOW_TYPE, x) for c in review["cases"] if c["id"] == SHOW
             for t in c["types"] if t["mark"] == SHOW_TYPE for x in t["checks"]] if k["id"] == "C-ACI"]
    v.put("D.cover", float(re.search(r"\d+", cover[0]["limit"]).group(0)))
    gap = [k for _, _, k in show if k["id"] in ("T-EN-clear", "T-AASHTO")]
    if len(gap) != 2:
        raise BuildError("CS-02 P1 no longer breaks both spiral-gap rules the page names")
    v.put("k.gap", float(re.search(r"\d+", gap[0]["value"]).group(0)))
    v.put("k.gap.en", float(re.search(r"\d+", gap[0]["limit"]).group(0)))
    v.put("k.gap.us", float(re.search(r"\d+", gap[1]["limit"]).group(0)))

    draw_a = "".join(f'<p class="cap">{L(nm(name))}</p>' + messages(f"A {name}", lines[key]) for key, name, _ in CODES)
    draw_b = messages("B", union)
    draw_c = messages("C", [])
    draw_d, draw_e, draw_f = (messages(name, lines[key]) for key, name, _ in CODES)

    aci, en, gec = L(nm("ACI 318M-25")), L(nm("EN 1536")), L(nm("GEC 10"))
    title = f"المشكلة {nm('7')} · {nm('#1522')}: قواعد تفصيل الخوازيق التي لا يفحصها RebarX"
    lead = (f'<p>{nm("«مشكلة واحدة فى المرة»")}: هذه {nm("#1522")}. الحالات الدراسية ({v.show("k.cases")} حالة، '
            f'{v.show("k.types")} نوعًا من الخوازيق، على {L("main " + nm(MAIN))}) تكسر بنودًا من {nm("EN 1536")} '
            f'و{nm("ACI 318M-25")} و{nm("AASHTO")} و{nm("GEC 10")} في {v.show("k.new")} موضعًا، ولا يقول RebarX شيئًا. '
            f'وينبّه اليوم على غيرها بقاعدة {L(nm("S-01"))} (عددها {v.show("k.flagged")}).</p>'
            f'<p>سؤالان: كيف تُفحص هذه القواعد (A وB وC)، وبأي مرجع يبدأ المشروع الجديد (D وE وF).</p>')
    context = (
        "<h2>البنود المكسورة اليوم</h2>" + table +
        "<h2>لماذا لا تُفحص كلها معًا</h2><ul>"
        f"<li>المراجع تقيس الشيء نفسه بحدود مختلفة: الفجوة بين لفات الحلزون في {nm('CS-02')} هي "
        f"{v.show('k.gap')} مم، و{en} يطلب {v.show('k.gap.en')} مم على الأقل (البند {nm('7.5.3.2')})، "
        f"و{nm('AASHTO')} يطلب {v.show('k.gap.us')} مم ({nm('5.12.9.5.2')}).</li>"
        f"<li>{aci} يحدّ الفجوة في الحلزون بـ {nm('75')} مم في البند {nm('25.7.3.1(b)')}، لكن بند الخوازيق "
        f"{nm('13.4.4.1.1(e)')} يحيل إلى قطر الحلزون وتثبيته ({nm('25.7.3.4')}) لا إلى تباعده. قراءة الجلسة أن الحد "
        "لا يُلزم الخازوق؛ لو أُلزم لتناقضت التنبيهات.</li>"
        f"<li>قاعدة {L(nm('S-01'))} وحدّها في الإعدادات تبقى كما هي في كل خيار.</li></ul>")

    q1 = [
        Option("A", "مرجع واحد للتفصيل في الإعدادات",
               outcome=(f"<p>قيمة جديدة في الإعدادات «مرجع التفصيل»: لا تعمل إلا قواعده، وكل تنبيه يسمّي بنده. "
                        f"تنبيهات الحالات: {v.show('A.aci')} مع {L(nm('ACI 318'))}، و{v.show('A.en')} مع {L(nm('EN 1536'))}، "
                        f"و{v.show('A.gec')} مع {L(nm('AASHTO + GEC 10'))}؛ وعلى {nm('CS-02')} وحده: {v.show('k.show.aci')} "
                        f"و{v.show('k.show.en')} و{v.show('k.show.gec')} بالترتيب.</p>"),
               drawing=draw_a, recommended=True,
               reason="مجموعة واحدة متسقة لكل مشروع، فلا يحمل الشيء الواحد حدّين، وكل تنبيه يذكر مصدره.",
               source=f"{aci} و{en} و{gec} كما قرأتها الحالات الدراسية ({nm('#1513')}). الشكل رأي الجلسة.",
               brief=(f"«مرجع التفصيل» في الإعدادات. تنبيهات الحالات: {v.show('A.aci')} مع {L(nm('ACI 318'))}، "
                      f"و{v.show('A.en')} مع {L(nm('EN 1536'))}، و{v.show('A.gec')} مع {L(nm('AASHTO + GEC 10'))}.")),
        Option("B", "كل قواعد المراجع كلها",
               outcome=(f"<p>{v.show('B.all')} تنبيهًا على الحالات. على {nm('CS-02')} وحده {v.show('k.show.all')}، "
                        f"منها اثنان على فجوة الحلزون نفسها بحدّين: {v.show('k.gap.en')} و{v.show('k.gap.us')} مم.</p>"),
               drawing=draw_b,
               brief=f"{v.show('B.all')} تنبيهًا على الحالات، وحدّان للشيء الواحد."),
        Option("C", "بلا قواعد جديدة",
               outcome=(f"<p>لا تنبيه. تبقى المواضع ({v.show('C.silent')}) صامتة، ويراجعها المهندس بنفسه.</p>"),
               drawing=draw_c,
               brief=f"لا تنبيه: تبقى المواضع ({v.show('C.silent')}) صامتة."),
    ]
    q2 = [
        Option("D", f"{L(nm('ACI 318'))}",
               outcome=(f"<p>{v.show('D.n')} تنبيهات على الحالات في {v.show('D.types')} أنواع، "
                        f"و{nm('CS-02')} بلا تنبيه.</p>"),
               drawing=draw_d, recommended=True,
               reason=(f"الوصلة الفارغة في RebarX تأخذ وصلة {nm('ACI 318-19')} ({nm('#1368')})، والغطاء الافتراضي "
                       f"{v.show('D.cover')} مم هو حدّ {aci} للخازوق المصبوب على التربة (الجدول {nm('20.5.1.3.4')})؛ "
                       "فيبقى المشروع على مرجع واحد."),
               source=f"{nm('#1368')} و{aci} الجدول {nm('20.5.1.3.4')}؛ اختيار المرجع نفسه رأي الجلسة.",
               brief=f"{v.show('D.n')} تنبيهات على الحالات، و{nm('CS-02')} بلا تنبيه."),
        Option("E", f"{L(nm('EN 1536'))}",
               outcome=(f"<p>{v.show('E.n')} تنبيهًا في {v.show('E.types')} أنواع، وعلى {nm('CS-02')} وحده "
                        "تنبيه واحد، على فجوة الحلزون.</p>"),
               drawing=draw_e,
               brief=f"{v.show('E.n')} تنبيهًا على الحالات، و{nm('CS-02')} تنبيه على فجوة الحلزون."),
        Option("F", f"{L(nm('AASHTO + GEC 10'))}",
               outcome=(f"<p>{v.show('F.n')} تنبيهًا في {v.show('F.types')} نوعًا، وعلى {nm('CS-02')} وحده "
                        f"{v.show('k.show.gec')} تنبيهات.</p>"),
               drawing=draw_f,
               brief=f"{v.show('F.n')} تنبيهًا على الحالات، وعلى {nm('CS-02')} وحده {v.show('k.show.gec')} تنبيهات."),
    ]
    questions = [("how", "كيف يفحص RebarX قواعد تفصيل الخوازيق؟", q1),
                 ("default", "بأي مرجع يبدأ المشروع الجديد (إن كان A)؟", q2)]
    tail = ("<h2>المصادر</h2><ul class=\"sources\" dir=\"ltr\">"
            "<li><cite>BS EN 1536:2010+A1:2015 §7.5, §7.7.2 (your copy).</cite></li>"
            "<li><cite>ACI CODE-318-25 (SI) 13.4.4.1.1, 25.7.3, Table 20.5.1.3.4 (your copy).</cite></li>"
            "<li><cite>FHWA-NHI-18-024 (GEC 10) §6.3-6.9; AASHTO LRFD BDS 10th ed. 5.12.9.5.2 (your copies).</cite></li>"
            "<li><cite>#1513's harness and review.py, run on main " + MAIN + " with BS 8666:2020; #1368 (the lap defaults).</cite></li></ul>")
    return title, lead, context, questions, tail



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

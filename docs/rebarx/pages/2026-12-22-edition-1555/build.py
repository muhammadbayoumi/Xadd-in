"""#1555's question: which edition of BS 8666 RebarX's sheets follow.

    python -P build.py --model model.py --work runs --out index.html > question.json

The model is main's own C# code, run twice through #1513's case harness: out-y2005 is main as it is, out-y2020 an
exported copy with patch2020.py's three edits (shape 75's + 25 mm, the edition's name, the H note). model.py reads
both back. The machinery is the four-points page's (#1521), the mbi-ask skeleton; every number shown is checked.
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




# ---- QUESTION: #1555, which edition of BS 8666 RebarX's sheets follow ------------------------------------------------

LANG, DIR = "ar", "rtl"
WORDS = {
    "recommended": "مُوصى به",
    "own": "توصية الجلسة: لا مصدر يحسمها.",
    "section": "القسم {letter} في الصفحة.",
}
MAIN = "36195a5f"                       # main as the harness built on it, both runs
SHOW = ("cs02", "P1", "P1-09")          # the ring the drawings and crops show: CS-02's, cut to the 1 mm step
CASE = {f"cs{n:02d}": f"CS-{n:02d}" for n in range(1, 17)}


def nm(text: str) -> str:
    """A name in running text (CS-02, BS 8666:2020, #788): not a number the page shows."""
    return f'<span data-name="">{html.escape(text)}</span>'


def nm_svg(text: str) -> str:
    return f'<tspan data-name="">{html.escape(text)}</tspan>'


def L(text: str) -> str:
    return f'<span class="ltr">{text}</span>'


def _png(path: pathlib.Path) -> str:
    return "data:image/png;base64," + base64.b64encode(path.read_bytes()).decode("ascii")


def crop(src: str, caption: str, cls: str = "") -> str:
    return (f'<figure class="crop {cls}"><img src="{src}" alt="{html.escape(plain(caption))}">'
            f'<figcaption>{caption}</figcaption></figure>')


def card(o: Option) -> str:
    badge = f'<p class="badge">{WORDS["recommended"]}</p>' if o.recommended else ""
    why = ""
    if o.recommended:
        source = f"<cite>{o.source}</cite>" if o.source else WORDS["own"]
        why = f'<p class="why">{o.reason} {source}</p>'
    return (f'<article class="option{" recommended" if o.recommended else ""}" id="option-{o.letter}">'
            f'{badge}<h3>{nm(o.letter)} · {o.title}</h3><p class="brief">{o.brief}</p>{o.drawing}'
            f'<div class="outcome">{o.outcome}</div>{why}</article>')


def ring_svg(v: Values, lines: list) -> str:
    """CS-02's ring P1-09 to scale from the model's A, B and d, and beside it what the sheet prints under the option:
    `lines` holds (edition, formula, key of the length)."""
    A, B, d = v.get("k.A"), v.get("k.B"), v.get("k.d")
    R, cx, cy = 92.0, 112.0, 124.0
    s = 2 * R / A
    rl = R + 7.0                                    # the lap, drawn just outside the bar
    theta = B / ((A - d) / 2)                       # the lap's angle on the centre line, radians
    a0, a1 = -theta / 2, theta / 2
    p0 = (cx + rl * math.cos(a0), cy - rl * math.sin(a0))
    p1 = (cx + rl * math.cos(a1), cy - rl * math.sin(a1))
    large = 1 if theta > math.pi else 0
    out = [f'<circle class="outline" cx="{cx}" cy="{cy}" r="{R - d * s / 2:.2f}"/>',
           f'<path class="outline" d="M{p0[0]:.2f},{p0[1]:.2f} A{rl},{rl} 0 {large} 0 {p1[0]:.2f},{p1[1]:.2f}"/>',
           f'<line class="outline dashed" x1="{cx - R}" y1="{cy}" x2="{cx + R}" y2="{cy}"/>',
           f'<text x="{cx}" y="{cy - 7}" text-anchor="middle">A = {v.show("k.A", tag="tspan")}</text>',
           f'<text x="{cx + rl + 10}" y="{cy + 4}">B = {v.show("k.B", tag="tspan")} {nm_svg("(lap)")}</text>']
    y = 30.0
    for edition, formula, key in lines:
        out.append(f'<text x="250" y="{y}">{nm_svg(edition)}</text>')
        out.append(f'<text x="250" y="{y + 18}" class="measure">L = {formula} = {v.show(key, tag="tspan")}</text>')
        y += 46
    return (f'<svg class="ring" viewBox="0 0 520 250" role="img" aria-label="ring">'
            f'<rect class="paper" x="0" y="0" width="520" height="250"/>{"".join(out)}</svg>')


F05 = "π(A − d) + B"


def f20() -> str:
    return "π(A − d) + B " + nm_svg("+ 25")


def question(model_path: pathlib.Path, v: Values, work: pathlib.Path):
    m = load(model_path)
    old, new = m.bars(work, "y2005"), m.bars(work, "y2020")
    if old.keys() != new.keys():
        raise BuildError("the two runs hold different bars")
    changed = [k for k in old if old[k] != new[k]]
    if any(old[k]["shape"] != "75" for k in changed):
        raise BuildError("the 2020 run changed a bar that is not a ring")
    rings = [k for k in old if old[k]["shape"] == "75"]
    if sorted(changed) != sorted(rings):
        raise BuildError("a ring kept its length in the 2020 run")
    grow = {new[k]["length"] - old[k]["length"] for k in rings}
    if len(grow) != 1:
        raise BuildError(f"the rings grew by different lengths: {sorted(grow)}")
    for k in changed:
        if {f for f in old[k] if old[k][f] != new[k][f]} - {"length", "kg_total"}:
            raise BuildError(f"{k} changed more than its length and weight")
    t05, t20 = m.totals(work, "y2005"), m.totals(work, "y2020")
    cases = sorted(t05)
    v.put("k.cases", len(cases))
    v.put("k.bars", len(old))
    v.put("k.rings", len(rings))
    v.put("k.grow", grow.pop())
    pct = {c: 100 * (t20[c] / t05[c] - 1) for c in cases}
    v.put("k.pmin", round(min(pct.values()), 2))
    v.put("k.pmax", round(max(pct.values()), 2))

    cid, ptype, _ = SHOW
    r05, r20 = old[SHOW], new[SHOW]
    v.put("k.A", r05["a"]); v.put("k.B", r05["b"]); v.put("k.d", r05["bar"])
    v.put("k.l05", r05["length"]); v.put("k.l20", r20["length"])
    for who in ("A", "B", "C"):
        if who in ("A", "B"):
            v.put(f"{who}.l20", r20["length"]); v.put(f"{who}.kg20", round(t20[cid], 1))
            v.put(f"{who}.more", round(t20[cid] - t05[cid], 1)); v.put(f"{who}.pct", round(pct[cid], 2))
        if who in ("A", "C"):
            v.put(f"{who}.l05", r05["length"]); v.put(f"{who}.kg05", round(t05[cid], 1))

    rows = []
    for i, k in enumerate(rings):
        v.put(f"r.{i}.d", old[k]["bar"]); v.put(f"r.{i}.n", old[k]["total"])
        v.put(f"r.{i}.l05", old[k]["length"]); v.put(f"r.{i}.l20", new[k]["length"])
        rows.append(f'<tr><td>{nm(CASE[k[0]])}</td><td>{nm(k[2])}</td><td>{L("H" + v.show(f"r.{i}.d"))}</td>'
                    f'<td>{v.show(f"r.{i}.n")}</td><td>{v.show(f"r.{i}.l05")}</td><td>{v.show(f"r.{i}.l20")}</td></tr>')

    notes05 = m.notes(work, "y2005", cid, ptype)
    notes20 = m.notes(work, "y2020", cid, ptype)
    img = work / "img"
    img.mkdir(exist_ok=True)
    pics = {}
    for y in ("y2005", "y2020"):
        pdf = work / f"out-{y}" / cid / f"{cid}-{ptype}.pdf"
        title = next(s for s in m.spans(pdf) if s["text"] == "NOTES" and s["box"][0] > 600)
        m.picture(pdf, img / f"notes-{y}.png", 200, (681, 339.5, 770, title["box"][3] + 1.2))
        m.picture(pdf, img / f"ring-{y}.png", 110, (455, 25, 615, 152))
        pics[y] = (_png(img / f"notes-{y}.png"), _png(img / f"ring-{y}.png"))
    if not any("8666:2020" in line for line in notes20) or not any("8666:2005" in line for line in notes05):
        raise BuildError("the notes do not name the edition each run was built for")

    title = f"المشكلة {nm('1')} · {nm('#1555')}: أي طبعة من {nm('BS 8666')} تتبعها لوحات RebarX؟"
    lead = (f"اللوحة تكتب اليوم أنها تطابق {nm('BS 8666:2005')}. هذه الطبعة سُحبت، وحلّت محلها {nm('BS 8666:2020')} "
            f"من <time>31 ديسمبر 2020</time>. قرأت الطبعتين: RebarX يطابق {nm('2005')} تمامًا. هذه الصفحة تعرض ما "
            f"يتغير في اللوحة لو اتبعت {nm('2020')}، من كود RebarX نفسه، والحل الذي أوصي به.")
    context = (
        f'<h2>ما الفرق بين الطبعتين على لوحة RebarX</h2>'
        f'<p>شغّلت الحالات الـ{v.show("k.cases")} من كود RebarX نفسه ({nm("main " + MAIN)}) مرتين: مرة كما هو، ومرة '
        f'بعد تعديل ثلاثة أسطر في نسخة منفصلة لتتبع {nm("2020")}. من {v.show("k.bars")} سيخًا تغيّر '
        f'{v.show("k.rings")} فقط، وكلها حلقات ({nm("shape 75")})، وكل حلقة طالت {v.show("k.grow")} مم. '
        f'وزن كل حالة زاد بين {v.show("k.pmin", 2)}% و{v.show("k.pmax", 2)}%.</p>'
        f'<table><thead><tr><th>البند</th><th>{nm("BS 8666:2005")} (ما يفعله RebarX اليوم)</th>'
        f'<th>{nm("BS 8666:2020")}</th></tr></thead><tbody>'
        f'<tr><th>طول الحلقة ({nm("shape 75")})</th><td>{L("L = " + F05)}</td>'
        f'<td>{L("L = π(A − d) + B " + nm("+ 25"))}</td></tr>'
        f'<tr><th>معنى الحرف {L("H")}</th><td>{nm("B500A / B500B / B500C")} لكل الأقطار</td>'
        f'<td>حتى {nm("12")} مم كما هو؛ فوق {nm("12")} مم {nm("B500B / B500C")} فقط</td></tr>'
        f'<tr><th>الحلزون ({nm("shape 77")}) والسيخ المستقيم ({nm("shape 00")})</th><td colspan="2">نفس المعادلات</td></tr>'
        f'<tr><th>التقريب: الأبعاد لأقرب {nm("5")} مم والطول لأعلى {nm("25")} مم</th><td colspan="2">نفس الشيء، '
        f'وRebarX لا يطبقه كاملًا: {nm("#1556")}، المشكلة التالية</td></tr>'
        f'<tr><th>شكل جدول الأسياخ</th><td>الأعمدة {L("A … E, r")}</td><td>الأعمدة {L("A … F, R")} وعمود للوزن: '
        f'{nm("#788")}، تأتي لاحقًا</td></tr></tbody></table>'
        f'<h3>اللوحة نفسها: {nm(CASE[cid])}، الحلقة {nm("09")}</h3>'
        f'<div class="crops">'
        f'{crop(pics["y2005"][0], "اليوم: " + nm("BS 8666:2005"), "wide")}{crop(pics["y2020"][0], "بعد " + nm("BS 8666:2020"), "wide")}'
        f'{crop(pics["y2005"][1], "اليوم: " + L("L = " + v.show("k.l05")), "mid")}'
        f'{crop(pics["y2020"][1], "بعد " + nm("2020") + ": " + L("L = " + v.show("k.l20")), "mid")}'
        f'</div>'
        f'<h3>كل الحلقات في الحالات الـ{v.show("k.cases")}</h3>'
        f'<table><thead><tr><th>الحالة</th><th>الحلقة</th><th>القطر</th><th>العدد</th>'
        f'<th>الطول، {nm("2005")}</th><th>الطول، {nm("2020")}</th></tr></thead><tbody>{"".join(rows)}</tbody></table>')

    lines_a = [("BS 8666:2020 (default)", f20(), "A.l20"), ("BS 8666:2005 (if chosen)", F05, "A.l05")]
    options = [
        Option("A", "الطبعة إعداد للمشروع: " + nm("2020") + " افتراضيًا، و" + nm("2005") + " لمن تسمّيها مواصفاته",
               outcome=(f'<p>مشروع جديد يخرج على {nm("2020")}: الحلقة {nm("09")} في {nm(CASE[cid])} طولها '
                        f'{v.show("A.l20")} مم بدل {v.show("A.l05")}، ووزن الحالة {v.show("A.kg20", 1)} كجم '
                        f'(+{v.show("A.more", 1)}، {v.show("A.pct", 2)}%). الملاحظتان {nm("2")} و{nm("3")} تصيران كما '
                        f'في الصورة الثانية. ومشروع تسمّي مواصفاته {nm("2005")} يختارها، فيخرج كما اليوم تمامًا: '
                        f'{v.show("A.kg05", 1)} كجم.</p>'),
               drawing=ring_svg(v, lines_a),
               recommended=True,
               reason=(f'{nm("2020")} هي الطبعة السارية، وتمهيدها يقول إنها تحل محل {nm("2005")} التي سُحبت. '
                       f'وأثرها على اللوحة صغير: كل حلقة أطول {v.show("k.grow")} مم، والوزن يزيد '
                       f'{v.show("k.pmin", 2)}% إلى {v.show("k.pmax", 2)}%، وتتغير ملاحظة {L("H")}. '
                       f'وإبقاء {nm("2005")} اختيارًا هو رأي الجلسة: بعض المواصفات تذكر الطبعة بسنتها. '
                       f'وRebarX بُني من البداية ليقبل أكثر من مرجع ({nm("#669")}).'),
               source=(f'{nm("BS 8666:2020")}: التمهيد، والجدول {nm("1")}، والجدول {nm("5")} ({nm("shape 75")}). '
                       f'{nm("BS 8666:2005")}: الجدول {nm("1")} والجدول {nm("3")}. {nm("#669 issuecomment-7799899845")}.'),
               brief=(f'{nm("2020")} افتراضيًا: حلقة {nm(CASE[cid])} تصير {v.show("A.l20")} مم بدل {v.show("A.l05")}، '
                      f'والوزن +{v.show("A.more", 1)} كجم ({v.show("A.pct", 2)}%). و{nm("2005")} تبقى اختيارًا '
                      f'يعطي لوحة اليوم.')),
        Option("B", nm("2020") + " فقط، وتُحذف " + nm("2005"),
               outcome=(f'<p>كل مشروع يخرج على {nm("2020")} بنفس أرقام {nm("A")}: {v.show("B.l20")} مم و'
                        f'{v.show("B.kg20", 1)} كجم. ومشروع تسمّي مواصفاته {nm("2005")} لا يجد طبعته: حلقاته أطول من '
                        f'معادلة {nm("2005")}، واللوحة تقول {nm("2020")}.</p>'),
               drawing=ring_svg(v, [("BS 8666:2020", f20(), "B.l20")]),
               brief=(f'{nm("2020")} فقط: {v.show("B.l20")} مم كما في {nm("A")}، ولا طريق لمشروع تسمّي '
                      f'مواصفاته {nm("2005")}.')),
        Option("C", "تبقى " + nm("2005") + " فقط، كما اليوم",
               outcome=(f'<p>لا يتغير شيء: الحلقة {v.show("C.l05")} مم والوزن {v.show("C.kg05", 1)} كجم، والملاحظة '
                        f'{nm("2")} تبقى تقول إن اللوحة تطابق {nm("BS 8666:2005")}، وهي طبعة سُحبت.</p>'),
               drawing=ring_svg(v, [("BS 8666:2005", F05, "C.l05")]),
               brief=f'لا تغيير: {v.show("C.l05")} مم، واللوحة تبقى على طبعة سُحبت.'),
    ]
    tail = (f'<h2>المصادر</h2><ul>'
            f'<li>{nm("BS 8666:2020")}، نسخة المالك (صفحات مصوّرة، قُرئت بالتعرّف الضوئي وروجعت على صور الصفحات): '
            f'التمهيد، والجدول {nm("1")}، والجدول {nm("5")}.</li>'
            f'<li>{nm("BS 8666:2005")}، نسخة المالك: الجدول {nm("1")}، والجدول {nm("3")} ({nm("shape 75")} و'
            f'{nm("77")})، والبند {nm("7.1")}، والشكل {nm("1")}.</li>'
            f'<li>الكود: {nm("PileScheduleBuilder.RingLength")} و{nm("BarShapes")} و{nm("SheetNotes")} على '
            f'{nm("main " + MAIN)}. تعديل {nm("2020")} ({nm("patch2020.py")}) على نسخة مُصدّرة فقط؛ الكود نفسه لم يتغير.</li>'
            f'<li>السجل: {nm("#1555")}، ومراجعة الحالات {nm("#1513")}.</li></ul>')
    return title, lead, context, [("edition", "أي طبعة من " + nm("BS 8666") + " تتبعها لوحات RebarX؟", options)], tail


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

"""#1561's question: where the first ring and the first spiral turn sit below the pile head.

    python -P build.py --model model.py --work runs --out index.html > question.json

The model is main's own C# code, run through #1513's case harness on exported copies of main 36195a5f, each carrying
patch2020.py (BS 8666:2020, the owner's default on #1555): out-y2020 as it is (option C, today), out-yB75 with
patch1561.py and patch1561b.py (the first spiral and ring zones begin 75 mm below the head, and Z-01 accepts it: option
B's numbers), and out-y75-refused with patch1561.py alone (a user who types 75 today: Z-01 refuses it). model.py reads
them back. The machinery is #1555's page's; every number shown is checked.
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




# ---- QUESTION: #1561, where the first ring and the first spiral turn sit below the pile head ---------------------------

LANG, DIR = "ar", "rtl"
WORDS = {
    "recommended": "مُوصى به",
    "own": "توصية الجلسة: لا مصدر يحسمها.",
    "section": "القسم {letter} في الصفحة.",
}
MAIN = "36195a5f"                       # main as the harness built on it, every run
RUNS = {"B": "yB75", "C": "y2020"}      # C: today, on BS 8666:2020 (#1555); B: the first ring and turn GAP below the head
TYPED = "y75-refused"                   # today's code, every first spiral and ring zone typed from GAP: Z-01 refuses it
GAP = 75                                # ACI MNL-66(20), FND-150 item 9: not less than 3 in. from the top elevation
PITCH = 100                             # CS-02's first spiral zone, as its row types it
SHOW = ("cs02", "P1")                   # the sheet whose head is shown
STOCK_MARK, LAST_MARK = "P1-05", "P1-06"    # CS-02's first spiral zone: its full stock bars, then its last piece
CASE = {f"cs{n:02d}": f"CS-{n:02d}" for n in range(1, 17)}


def nm(text: str) -> str:
    """A name in running text (CS-02, FND-150, Z-01): not a number the page shows."""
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


def head_svg(v: Values, letter: str, gap_key: str | None, warn_key: str | None = None) -> str:
    """The pile head where it enters the cap, to scale (S px a mm): the cap down to its soffit, the pile's head inside it,
    the longitudinal bars running up into the cap, the first transverse bar (red) and the next turns at CS-02's pitch."""
    s, top, bottom, width = 0.9, 70.0, 300.0, 560
    embed = v.get("k.embed")
    gap = v.get(gap_key) if gap_key else 0.0
    soffit, first = top + embed * s, top + gap * s
    out = [f'<rect class="paper" x="0" y="0" width="{width}" height="{bottom + 8:.0f}"/>',
           f'<rect class="block" x="20" y="8" width="{width - 40}" height="{soffit - 8:.1f}"/>',
           f'<rect class="block" x="200" y="{soffit:.1f}" width="160" height="{bottom - soffit:.1f}"/>',
           f'<polyline class="outline dashed" points="200,{soffit:.1f} 200,{top:.1f} 360,{top:.1f} 360,{soffit:.1f}"/>',
           f'<line class="outline" x1="20" y1="{soffit:.1f}" x2="200" y2="{soffit:.1f}"/>',
           f'<line class="outline" x1="360" y1="{soffit:.1f}" x2="{width - 20}" y2="{soffit:.1f}"/>',
           f'<line class="outline" x1="200" y1="{soffit:.1f}" x2="200" y2="{bottom:.1f}"/>',
           f'<line class="outline" x1="360" y1="{soffit:.1f}" x2="360" y2="{bottom:.1f}"/>',
           '<line class="steel" x1="215" y1="14" x2="215" y2="300"/>',
           '<line class="steel" x1="345" y1="14" x2="345" y2="300"/>',
           f'<line class="steel first" x1="206" y1="{first:.1f}" x2="354" y2="{first:.1f}"/>']
    y = first + PITCH * s
    while y < bottom:
        out.append(f'<line class="steel" x1="206" y1="{y:.1f}" x2="354" y2="{y:.1f}"/>')
        y += PITCH * s
    out.append(f'<text x="192" y="{top + 4:.1f}" text-anchor="end">PILE HEAD {nm_svg("0.00")}</text>')
    out.append(f'<text x="192" y="{soffit + 16:.1f}" text-anchor="end">CAP SOFFIT</text>')
    if gap > 0:
        out += [f'<line class="dimline" x1="362" y1="{top:.1f}" x2="452" y2="{top:.1f}"/>',
                f'<line class="dimline" x1="362" y1="{first:.1f}" x2="452" y2="{first:.1f}"/>',
                f'<line class="dimline" x1="446" y1="{top:.1f}" x2="446" y2="{first:.1f}"/>',
                f'<text class="measure" x="456" y="{(top + first) / 2 + 5:.1f}">{v.show(gap_key, tag="tspan")} mm</text>',
                f'<text class="measure" x="372" y="{first + 18:.1f}">FIRST RING AND TURN</text>']
    else:
        out.append(f'<text class="measure" x="372" y="{top - 7:.1f}">FIRST RING AND TURN</text>')
    if warn_key:
        out += [f'<text class="measure" x="372" y="{top + 20:.1f}">WARNING: LESS THAN</text>',
                f'<text class="measure" x="372" y="{top + 38:.1f}">{v.show(warn_key, tag="tspan")} mm BELOW THE HEAD</text>']
    return (f'<svg class="head" viewBox="0 0 {width} {bottom + 8:.0f}" role="img" aria-label="head-{letter}">'
            f'{"".join(out)}</svg>')


def question(model_path: pathlib.Path, v: Values, work: pathlib.Path):
    m = load(model_path)
    f = {letter: m.facts(work, run) for letter, run in RUNS.items()}
    typed = m.facts(work, TYPED)

    def types(facts):
        return [(c["id"], t) for c in facts["cases"] for t in c["types"]]

    today, moved, refused = types(f["C"]), types(f["B"]), types(typed)
    if [(c, t["mark"]) for c, t in today] != [(c, t["mark"]) for c, t in moved] or \
            [(c, t["mark"]) for c, t in today] != [(c, t["mark"]) for c, t in refused]:
        raise BuildError("the runs do not hold the same types")
    for cid, t in today:
        if t["rings"][0]["at"] != 0 or t["spiral_zones"][0]["from"] != 0:
            raise BuildError(f"{cid} {t['mark']}: today's first ring or first spiral zone is not at the pile head")
    for (cid, a), (_, b) in zip(today, moved):
        if b["rings"][0]["at"] != GAP or b["spiral_zones"][0]["from"] != GAP:
            raise BuildError(f"{cid} {a['mark']}: option B's first ring or spiral zone is not {GAP} below the head")
        if len(b["rings"]) != len(a["rings"]) or b["rings"][-1]["at"] != a["rings"][-1]["at"]:
            raise BuildError(f"{cid} {a['mark']}: option B changed the ring count or the bottom ring")
    before, after = m.bars(work, RUNS["C"]), m.bars(work, RUNS["B"])
    for key, bar in before.items():
        if bar["shape"] not in ("75", "77") and after.get(key) != bar:
            raise BuildError(f"option B changed {key}, which is neither a ring nor a spiral")
    for ca, cb in zip(f["C"]["cases"], f["B"]["cases"]):
        if sorted(json.dumps(i, sort_keys=True) for i in ca["issues"]) != \
                sorted(json.dumps(i, sort_keys=True) for i in cb["issues"]):
            raise BuildError(f"{ca['id']}: option B changed the issues")
    z01 = [i for c in typed["cases"] for i in c["issues"] if i["rule"] == "Z-01"
           and i["data"].get("role") in ("spiral", "ring") and float(i["data"]["from"]) == 0
           and float(i["data"]["to"]) == GAP]
    if len(z01) != 2 * len(refused) or any(i["severity"] != "Error" for i in z01):
        raise BuildError("Z-01 does not refuse every typed type's spiral and rings as an Error")
    blocked = [t for _, t in refused if {"Spiral", "Ring"} <= set(t["blocked"])]

    n = len(today)
    for key in ("k.types", "A.types", "B.types", "C.types"):
        v.put(key, n)
    v.put("k.refused", len(blocked))
    for key in ("k.gap", "A.gap", "B.gap", "A.warn"):
        v.put(key, GAP)
    cid, mark = SHOW

    def pick(ts):
        return next(t for c, t in ts if c == cid and t["mark"] == mark)

    a, b, r = pick(today), pick(moved), pick(refused)
    v.put("k.embed", a["cap"]["embedment"])
    v.put("k.kg", a["kg_per_pile"]); v.put("k.kg0", r["kg_per_pile"])
    v.put("A.kg", a["kg_per_pile"]); v.put("A.kg0", r["kg_per_pile"])
    v.put("C.kg", a["kg_per_pile"]); v.put("C.ring1", a["rings"][0]["at"])
    v.put("B.was", a["rings"][0]["at"]); v.put("B.ring1", b["rings"][0]["at"])
    v.put("B.was2", a["rings"][1]["at"]); v.put("B.ring2", b["rings"][1]["at"])
    v.put("B.ringN", b["rings"][-1]["at"]); v.put("B.rings", len(b["rings"]))
    v.put("B.kgwas", a["kg_per_pile"]); v.put("B.kg", b["kg_per_pile"])

    def zone(t):
        return next(z for z in t["zones"] if z["table"] == "SpiralZones" and z["row"] == 0)

    if abs((zone(a)["turns"] - zone(b)["turns"]) - GAP / PITCH) > 1e-9:
        raise BuildError(f"the first spiral zone did not lose {GAP}/{PITCH} of a turn")
    v.put("B.turnswas", zone(a)["turns"]); v.put("B.turns", zone(b)["turns"])
    ba = {k[2]: x for k, x in before.items() if k[:2] == SHOW}
    bb = {k[2]: x for k, x in after.items() if k[:2] == SHOW}
    if ba[STOCK_MARK]["length"] != bb[STOCK_MARK]["length"]:
        raise BuildError("the first zone's full bars changed length")
    piles = a["piles"]
    v.put("B.stock", ba[STOCK_MARK]["length"])
    v.put("B.fullwas", ba[STOCK_MARK]["total"] / piles); v.put("B.full", bb[STOCK_MARK]["total"] / piles)
    v.put("B.lastwas", ba[LAST_MARK]["length"]); v.put("B.last", bb[LAST_MARK]["length"])
    v.put("B.totalwas", sum(c["kg_total"] for c in f["C"]["cases"]))
    v.put("B.total", sum(c["kg_total"] for c in f["B"]["cases"]))

    img = work / "img"
    img.mkdir(exist_ok=True)
    pics = {}
    for letter, run in RUNS.items():
        pdf = work / f"out-{run}" / cid / f"{cid}-{mark}.pdf"
        head = next(s for s in m.spans(pdf) if s["text"] == "0.00")
        y = (head["box"][1] + head["box"][3]) / 2
        m.picture(pdf, img / f"head-{run}.png", 400, (head["box"][0] - 4, y - 9, head["box"][0] + 62, y + 4))
        pics[letter] = _png(img / f"head-{run}.png")

    title = (f"المشكلة {nm('3')} · {nm('#1561')}: أين يقع أول حديد عرضي (أول حلقة وأول لفة سبايرال) تحت رأس "
             f"الخازوق؟")
    lead = (f"اليوم يضع RebarX أول حلقة وأول لفة من السبايرال على منسوب رأس الخازوق نفسه، في كل الحالات. ودليل "
            f"{nm('ACI MNL-66(20)')} (الشكل {nm('FND-150')}، البند {nm('9')}) يقول: أول حديد عرضي عند أعلى الخازوق، "
            f"على ألا يقل بعده عن منسوب أعلى الخازوق عن {v.show('k.gap')} مم. والسبب، كما تراه الجلسة: الخازوق يُصبّ "
            f"أعلى من منسوب القطع ثم يُكسَّر إليه، فالحديد الواقع على منسوب القطع نفسه يقع في مستوى التكسير ويتلف "
            f"بسهولة.")
    context = (
        f'<h2>أين المشكلة</h2>'
        f'<p>الحالات من {nm("CS-01")} إلى {nm("CS-16")} فيها {v.show("k.types")} نوع خوازيق. كل نوع يبدأ منطقة '
        f'السبايرال الأولى ومنطقة الحلقات من {nm("0")}، أي من رأس الخازوق، فتقع أول حلقة، واللفّة ونصف المسطّحة في '
        f'بداية السبايرال، على منسوب الرأس. وفي {nm("CS-02")} الرأس داخل القاعدة بعمق {v.show("k.embed")} مم، '
        f'فهذا الحديد يقع داخل القاعدة، فوق قاعها.</p>'
        f'<p><b>والمستخدم لا يستطيع إصلاح ذلك اليوم.</b> لو كتب {v.show("k.gap")} بدل {nm("0")} في بداية المنطقة '
        f'الأولى، يرفضها RebarX بخطأ {nm("Z-01")}: الجزء من الرأس إلى عمق {v.show("k.gap")} مم «غير مغطّى»، '
        f'فيُسقط السبايرال والحلقات من الجدول. جرّبتُ ذلك على الحالات كلها: رُفض في {v.show("k.refused")} من '
        f'{v.show("k.types")} نوعًا، ونزل وزن خازوق {nm("CS-02")} من {v.show("k.kg", 1)} إلى {v.show("k.kg0", 1)} '
        f'كجم، لأنه صار بلا حديد عرضي.</p>'
        f'<h3>رأس الخازوق في لوحة {nm("CS-02")} كما يرسمها RebarX</h3>'
        f'<p>الخط {nm("0.00")} هو رأس الخازوق، والخط الذي تحته مباشرة قاع القاعدة.</p>'
        f'<div class="crops">'
        f'{crop(pics["C"], nm("C") + " · اليوم: أول لفة على خط رأس الخازوق", "wide")}'
        f'{crop(pics["B"], nm("B") + " · أول لفة على عمق " + v.show("k.gap") + " مم، على خط قاع القاعدة", "wide")}'
        f'</div>')

    options = [
        Option("B", f"إعداد «أول حديد عرضي تحت رأس الخازوق»، افتراضيًا {v.show('B.gap')} مم",
               outcome=(f'<p>يضع RebarX أول حلقة وأول لفة سبايرال على عمق {v.show("B.gap")} مم تحت رأس الخازوق، '
                        f'في كل الأنواع ({v.show("B.types")})، ويبقى المستخدم يكتب مناطقه من {nm("0")} كما اليوم. في '
                        f'{nm("CS-02")}: الحلقة الأولى من {v.show("B.was")} إلى {v.show("B.ring1")}، والثانية من '
                        f'{v.show("B.was2")} إلى {v.show("B.ring2")}، والأخيرة تبقى عند {v.show("B.ringN")}، وعدد '
                        f'الحلقات {v.show("B.rings")} كما هو. ومنطقة السبايرال الأولى تنقص ثلاثة أرباع لفة '
                        f'({v.show("B.turnswas", 2)} لفة تصير {v.show("B.turns", 2)}): في كل خازوق، '
                        f'{v.show("B.fullwas")} أسياخ كاملة طول {v.show("B.stock")} وقطعة {v.show("B.lastwas")} مم '
                        f'تصير {v.show("B.full")} أسياخ كاملة وقطعة {v.show("B.last")} مم. ووزن خازوق {nm("CS-02")} '
                        f'من {v.show("B.kgwas", 1)} إلى {v.show("B.kg", 1)} كجم، والحالات كلها معًا من '
                        f'{v.show("B.totalwas", 1)} إلى {v.show("B.total", 1)} كجم. لا يتغير أي سيخ طولي، ولا يظهر '
                        f'أي تحذير جديد.</p>'),
               drawing=head_svg(v, "B", "B.gap"),
               recommended=True,
               reason=(f'البند {nm("9")} من {nm("FND-150")} يطلب ألا يقل أول حديد عرضي عن {v.show("B.gap")} مم '
                       f'تحت أعلى الخازوق. الإعداد يطبّقه على كل نوع تلقائيًا، كما يُطبَّق الغطاء الخرساني، فتخرج '
                       f'اللوحة صحيحة دون أن يكتب المستخدم شيئًا، والمشروع الذي يحتاج قيمة أخرى يغيّر رقمًا واحدًا. '
                       f'والعمق مقيس إلى محور السيخ، كما يعطي RebarX كل منسوب، لأن الدليل لا يقول محور السيخ أم '
                       f'وجهه. هذا القياس، وتفضيل الإعداد على التحذير ({nm("A")})، رأي الجلسة.'),
               source=(f'{nm("ACI MNL-66(20)")}: الشكل {nm("FND-150")} (الخازوق المحفور)، البند {nm("9")}. '
                       f'و{nm("ACI 336.3R-93")} لا يذكر موضع أول حديد عرضي؛ بحثت فيه.'),
               brief=(f'يضع RebarX أول حلقة وأول لفة على عمق {v.show("B.gap")} مم تحت الرأس في كل الأنواع '
                      f'({v.show("B.types")})، دون أن يغيّر المستخدم مناطقه. في {nm("CS-02")}: الحلقة الأولى من '
                      f'{v.show("B.was")} إلى {v.show("B.ring1")}، وعدد الحلقات {v.show("B.rings")} كما هو، ووزن '
                      f'الخازوق من {v.show("B.kgwas", 1)} إلى {v.show("B.kg", 1)} كجم.')),
        Option("A", "تحذير فقط، والمستخدم يحرّك بداية المنطقة بنفسه",
               outcome=(f'<p>يبقى الرسم كما اليوم، ويظهر تحذير على كل نوع أول حلقة أو أول لفة فيه على أقل من '
                        f'{v.show("A.gap")} مم تحت الرأس: {v.show("A.types")} من {v.show("A.types")} نوعًا اليوم. '
                        f'ليزول التحذير يكتب المستخدم {v.show("A.gap")} في بداية كل منطقة سبايرال وحلقات أولى. لكن '
                        f'RebarX يرفض ذلك اليوم بخطأ {nm("Z-01")} ويُسقط السبايرال والحلقات من الجدول (في '
                        f'{nm("CS-02")} ينزل وزن الخازوق من {v.show("A.kg", 1)} إلى {v.show("A.kg0", 1)} كجم)، فهذا '
                        f'الخيار يحتاج أيضًا أن يقبل {nm("Z-01")} منطقة تبدأ تحت الرأس. وبعد أن يكتبها المستخدم، '
                        f'تصير الأرقام أرقام {nm("B")}.</p>'),
               drawing=head_svg(v, "A", None, "A.warn"),
               brief=(f'تحذير على كل نوع حديده العرضي الأول على أقل من {v.show("A.gap")} مم تحت الرأس: اليوم '
                      f'{v.show("A.types")} من {v.show("A.types")}. ليزول، يكتب المستخدم {v.show("A.gap")} في بداية '
                      f'كل منطقة أولى، ويجب أن يقبلها {nm("Z-01")}، فهو اليوم يرفضها ويُسقط السبايرال والحلقات.')),
        Option("C", "كما اليوم",
               outcome=(f'<p>لا يتغير شيء: في كل الأنواع ({v.show("C.types")}) تبقى أول حلقة، واللفّة ونصف '
                        f'المسطّحة في بداية السبايرال، على منسوب رأس الخازوق (عمق {v.show("C.ring1")} مم). ولا '
                        f'يستطيع المستخدم إنزالها، لأن {nm("Z-01")} يرفض منطقة تبدأ تحت الرأس. ووزن خازوق '
                        f'{nm("CS-02")} يبقى {v.show("C.kg", 1)} كجم.</p>'),
               drawing=head_svg(v, "C", None),
               brief=(f'لا تغيير: أول حلقة وأول لفة على منسوب الرأس في {v.show("C.types")} من {v.show("C.types")} '
                      f'نوعًا، ولا يستطيع المستخدم إنزالها لأن {nm("Z-01")} يرفض منطقة تبدأ تحت الرأس.')),
    ]
    tail = (f'<h2>المصادر</h2><ul>'
            f'<li>{nm("ACI MNL-66(20)")}، نسخة المالك: الشكل {nm("FND-150")} (الخازوق المحفور)، البند {nm("9")}: أول '
            f'حديد عرضي عند أعلى الخازوق، على ألا يقل عن {v.show("k.gap")} مم من منسوب أعلاه.</li>'
            f'<li>{nm("ACI 336.3R-93")}، نسخة المالك: لا يذكر موضع أول حديد عرضي.</li>'
            f'<li>الكود: {nm("PileScheduleBuilder")} على {nm("main " + MAIN)} مع {nm("patch2020.py")} (افتراض '
            f'{nm("#1555")}). {nm("C")}: كما هو. {nm("B")}: نسخة تبدأ فيها المناطق الأولى للسبايرال والحلقات على عمق '
            f'{v.show("k.gap")} مم ({nm("patch1561.py")})، ويقبلها {nm("Z-01")} ({nm("patch1561b.py")})، فتعطي '
            f'أرقام الإعداد. وتجربة المستخدم: النسخة نفسها دون {nm("patch1561b.py")}. كلها نسخ مُصدّرة فقط.</li>'
            f'<li>السجل: {nm("#1561")}، ومراجعة الحالات {nm("#1513")}.</li></ul>')
    q = f"أين يقع أول حديد عرضي (أول حلقة وأول لفة سبايرال) تحت رأس الخازوق؟"
    return title, lead, context, [("head", q, options)], tail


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

"""#1521's four points: where each view of a pile type lands, and at which scale, after the owner chose A.

    python build.py --model model.py --work work --out index.html

The model is main's own C# code. harness/ runs it: #1513's cases, main's scenes, Placed, Holding and Check, every
constant read from main's assembly. The places come from a copy of Layout.Of that must give Of's own boxes for CS-02
and CS-15, and the heights Of's refusal states for CS-13, CS-03 and CS-14, or the harness stops. It writes facts.json
and a PDF per sheet. model.py reads them back and measures the texts in the details from the PDFs. This builder is the
mbi-ask skeleton (~/.claude/skills/mbi-ask/builder) with #1429's reading of names (data-name), carrying four questions.
Every number the page shows is checked against the facts.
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


# ---- QUESTIONS: #1521's four points, after the owner chose A ------------------------------------------------------

LANG, DIR = "ar", "rtl"
WORDS = {
    "recommended": "مُوصى به",
    "own": "توصية الجلسة: لا مصدر يحسمها.",
    "section": "القسم {letter} في الصفحة.",
}
MAIN = "b3b3c55f"         # main as the harness built on it (git rev-parse --short origin/main)
NAMES = {"cs02": "CS-02", "cs15": "CS-15", "cs13": "CS-13", "cs03": "CS-03", "cs14": "CS-14"}
LABEL = {"b1": "3", "b2": "2A", "b3": "2.1"}      # the sections sheet's number, as each numbering prints it
# Each option: the harness's plan that draws it, and the cases it is shown on.
OPTIONS = {
    "a1": ("rec", ("cs14", "cs15")), "a2": ("a2", ("cs14", "cs15")), "a3": ("a3", ("cs14", "cs15")),
    "b1": ("rec", ("cs14",)), "b2": ("b2", ("cs14",)), "b3": ("b3", ("cs14",)),
    "c1": ("rec", ("cs14", "cs15")), "c2": ("c2", ("cs14", "cs15")),
    "d1": ("rec", ("cs14", "cs15")), "d2": ("d2", ("cs14", "cs15")),
}


def nm(text: str) -> str:
    """A name in running text (CS-14, §4.7, #788, 2A): not a number the page shows."""
    return f'<span data-name="">{html.escape(text)}</span>'


def L(text: str) -> str:
    return f'<span class="ltr">{text}</span>'


def ratio(v: Values, key: str) -> str:
    return '<span class="ltr">' + nm("1:") + v.show(key) + "</span>"


def _png(path: pathlib.Path) -> str:
    return "data:image/png;base64," + base64.b64encode(path.read_bytes()).decode("ascii")


def _texts(m, work, s):
    areas = [u["details"] for u in s["units"] if u["details"]]
    return m.details_texts(pathlib.Path(work) / s["file"], areas) if areas else None


def measure(m: types.ModuleType, option: str, work: str) -> dict:
    """One option's numbers from the harness's facts and its sheets; "k" holds the cases and main's constants."""
    f = m.facts(work)
    cases = {c["id"]: c for c in f["cases"]}
    k = f["constants"]
    out = {}
    if option == "k":
        for name in ("inside_height", "row", "most_on_sheet2", "section_ratio", "coarser_ratio"):
            out[name] = k[name]
        for cid, c in cases.items():
            out[f"{cid}.d"], out[f"{cid}.cuts"], out[f"{cid}.elev"] = c["diameter"], c["cuts"], c["elevation_ratio"]
        for line in f["checked"]:
            cid, _, rest = line.partition(": ")
            number = float(re.search(r"([\d.]+) (?:mm|viewports)", rest).group(1))
            out[f"{cid}.{'refused' if 'refused' in rest else 'viewports'}"] = number
        for cid in ("cs02", "cs15"):
            out[f"{cid}.today"] = cases[cid]["plans"]["today"]["sheets"][0]["stack"]
        for cid in ("cs13", "cs03"):
            s = cases[cid]["plans"]["rec"]["sheets"][0]
            t = _texts(m, work, s)
            out[f"{cid}.rec"], out[f"{cid}.ratio"], out[f"{cid}.dratio"] = s["stack"], s["ratio"], s["details_ratio"]
            out[f"{cid}.details"], out[f"{cid}.overlaps"], out[f"{cid}.titles10"] = s["details_drawn"], t["overlaps"], t["scale_1_10"]
        return out
    plan, shown = OPTIONS[option]
    for cid in shown:
        p = cases[cid]["plans"][plan]
        out[f"{cid}.sheets"] = len(p["sheets"])
        for n, s in enumerate(p["sheets"], 1):
            for name in ("stack", "ratio", "details_ratio", "sections_drawn", "details_drawn"):
                out[f"{cid}.s{n}.{name}"] = s[name]
            t = _texts(m, work, s)
            if t is not None:
                out[f"{cid}.s{n}.overlaps"], out[f"{cid}.s{n}.titles10"] = t["overlaps"], t["scale_1_10"]
    if option.startswith("b"):
        out["of"] = 4
        out["sheet"] = 3 if option == "b1" else 2
    return out


def nm_svg(text: str) -> str:
    return f'<tspan data-name="">{html.escape(text)}</tspan>'


SS = 0.25                 # SVG units a sheet millimetre in the sheet plans


def sheets_svg(v: Values, f: dict, o: str, cid: str) -> str:
    """Option o's sheets for one case, side by side to scale: the frame, sheet 2's elevation and blocks column or the
    sections sheet's title block, the head/toe row, each section and each details box where the harness placed them."""
    plan, _ = OPTIONS[o]
    k = f["constants"]
    c = next(x for x in f["cases"] if x["id"] == cid)
    W, H = k["sheet_width"], k["sheet_height"]
    parts, x0 = [], 0.0

    def rect(cls, b, dx):
        return (f'<rect class="{cls}" x="{dx + b[0] * SS:.1f}" y="{30 + (H - b[3]) * SS:.1f}" '
                f'width="{(b[2] - b[0]) * SS:.1f}" height="{(b[3] - b[1]) * SS:.1f}"/>')

    sheets = c["plans"][plan]["sheets"]
    for n, s in enumerate(sheets, 1):
        label = "2" if s["sheet2"] else LABEL[s["numbering"]]
        parts.append(rect("paper", (0, 0, W, H), x0))
        parts.append(rect("outline", (k["margin"], k["margin"], W - k["margin"], H - k["margin"]), x0))
        if s["sheet2"]:
            parts.append(rect("block", (k["margin"], k["margin"], c["middle_x"] - 2, H - k["margin"]), x0))
            parts.append(rect("block", (k["blocks_left"], k["margin"], W - k["margin"], H - k["margin"]), x0))
        else:
            parts.append(rect("block", k["title_box"], x0))
        for b in s["row_slots"]:
            parts.append(rect("slot", b, x0))
        for u in s["units"]:
            if u["section"]:
                parts.append(rect("unit", u["section"], x0))
            if u["details"]:
                parts.append(rect("details", u["details"], x0))
            elif u["slot"]:
                parts.append(rect("slot", u["slot"], x0))
        mid = x0 + W * SS / 2
        parts.append(f'<text x="{mid:.1f}" y="20" text-anchor="middle">{nm_svg("SHEET " + label)}</text>')
        scale = nm_svg("sections ") + nm_svg("1:") + v.show(f"{o}.{cid}.s{n}.ratio", tag="tspan")
        if s["details_drawn"]:
            scale += nm_svg(" · details ") + nm_svg("1:") + v.show(f"{o}.{cid}.s{n}.details_ratio", tag="tspan")
        if not s["sections_drawn"] and not s["details_drawn"]:
            scale = nm_svg("no section")
        parts.append(f'<text x="{mid:.1f}" y="{30 + H * SS + 18:.1f}" text-anchor="middle">{scale}</text>')
        x0 += W * SS + 24
    return (f'<svg class="plan" viewBox="0 0 {x0 - 24:.1f} {30 + H * SS + 26:.1f}" role="img" '
            f'aria-label="option {o}: the sheets of {NAMES[cid]}">' + "".join(parts) + "</svg>")


# ---- pictures -----------------------------------------------------------------------------------------------------------

def pictures(model_path: pathlib.Path, work: pathlib.Path) -> dict:
    """The sheets' parts each option is judged by, cut from main's PDFs: sheet 2's middle column, a whole sections sheet,
    a details box near true size, and the title block."""
    m = load(model_path)
    f = m.facts(work)
    k = f["constants"]
    img = work / "img"
    img.mkdir(exist_ok=True)
    cases = {c["id"]: c for c in f["cases"]}
    got = {}

    def cut(name, file, dpi, box=None):
        m.picture(work / file, img / f"{name}.png", dpi, box)
        got[name] = _png(img / f"{name}.png")

    def middle(cid, plan, n=1):
        c = cases[cid]
        cut(f"{cid}-{plan}-mid", f"{cid}-{plan}-{n}.pdf", 30, (c["middle_x"] - 4, 8, k["blocks_left"] + 2, 586))

    def whole(cid, plan, n=2):
        cut(f"{cid}-{plan}-sheet", f"{cid}-{plan}-{n}.pdf", 16)

    def zoom(cid, plan, n, dpi=150):
        s = cases[cid]["plans"][plan]["sheets"][n - 1]
        boxes = [u["details"] for u in s["units"] if u["details"]]
        worst = max(boxes, key=lambda b: m.details_texts(work / s["file"], [b])["overlaps"])
        cut(f"{cid}-{plan}-zoom", s["file"], dpi, (worst[0] - 2, worst[1] - 2, worst[2] + 2, worst[3] + 2))

    middle("cs13", "rec"); zoom("cs13", "rec", 1); middle("cs03", "rec")
    whole("cs14", "rec"); zoom("cs14", "rec", 2, 120)
    whole("cs14", "a2"); zoom("cs14", "a2", 2)
    middle("cs14", "a3"); whole("cs14", "a3")
    t = k["title_box"]
    for plan in ("rec", "b2", "b3"):
        cut(f"cs14-{plan}-title", f"cs14-{plan}-2.pdf", 110, (t[0] - 1, t[1] - 1, t[2] + 1, t[3] + 1))
    middle("cs14", "rec"); middle("cs14", "c2"); whole("cs14", "c2")
    middle("cs15", "today"); middle("cs15", "rec"); whole("cs15", "rec")
    middle("cs14", "d2"); zoom("cs14", "d2", 1)
    return got


def crop(src: str, caption: str, cls: str = "") -> str:
    return (f'<figure class="crop {cls}"><img src="{src}" alt="{html.escape(plain(caption))}">'
            f'<figcaption>{caption}</figcaption></figure>')


# ---- the page --------------------------------------------------------------------------------------------------------

def card(o: Option) -> str:
    badge = f'<p class="badge">{WORDS["recommended"]}</p>' if o.recommended else ""
    why = ""
    if o.recommended:
        source = f"<cite>{o.source}</cite>" if o.source else WORDS["own"]
        why = f'<p class="why">{o.reason} {source}</p>'
    return (f'<article class="option{" recommended" if o.recommended else ""}" id="option-{o.letter}">'
            f'{badge}<h3>{nm(o.letter)} · {o.title}</h3><p class="brief">{o.brief}</p>{o.drawing}'
            f'<div class="outcome">{o.outcome}</div>{why}</article>')


def views(v: Values, f: dict, o: str, cid: str) -> str:
    """Where each of a case's views lands under option o: its sheet and its scale."""
    plan, _ = OPTIONS[o]
    c = next(x for x in f["cases"] if x["id"] == cid)
    rows = [("الواجهة والأسياخ الرئيسية", nm("2"), ratio(v, f"k.{cid}.elev"))]
    for n, s in enumerate(c["plans"][plan]["sheets"], 1):
        label = nm("2") if s["sheet2"] else nm(LABEL[s["numbering"]])
        secs = [u["cut"] for u in s["units"] if u["section"]]
        dets = [u["cut"] for u in s["units"] if u["details"]]
        if secs:
            rows.append((f'القطاعات {nm("".join(secs))}', label, ratio(v, f"{o}.{cid}.s{n}.ratio")))
        if dets:
            rows.append((f'التفاصيل {nm("".join(dets))}', label, ratio(v, f"{o}.{cid}.s{n}.details_ratio")))
    body = "".join(f"<tr><th>{a}</th><td>{b}</td><td>{c_}</td></tr>" for a, b, c_ in rows)
    return (f'<table class="views"><caption>{nm(NAMES[cid])}: أين يقع كل منظر</caption>'
            f'<thead><tr><th>المنظر</th><th>اللوحة</th><th>المقياس</th></tr></thead><tbody>{body}</tbody></table>')


def question(model_path: pathlib.Path, v: Values, work: pathlib.Path):
    for o in ("k",) + tuple(OPTIONS):
        for name, value in computed(model_path, [], measure, o, str(work)).items():
            v.put(f"{o}.{name}", value)
    m = load(model_path)
    f = m.facts(work)
    p = pictures(model_path, work)
    cs = {cid: nm(NAMES[cid]) for cid in NAMES}

    def mm(key, digits=2):
        return v.show(key, digits)

    def fig(*crops, tables=""):
        return f'<div class="drawings"><div class="crops">{"".join(crops)}</div>{tables}</div>'

    title = "اخترتَ A: أين تذهب القطاعات وتفاصيلها؟ أربع نقاط قبل البناء"
    lead = (f'ردك على {nm("#1521")} في {nm("2026-12-22")}: '
            f'<span class="quote">{nm("«الاختيار A الموصى به مع العلم ان التفاصيل يجب ان تكون بنفس scale والاخذ فى عين الاعتبار انه اذا عدد sections زاد عن 3 يتم عمل صفحة فقط مخصصة للسيكشن»")}</span> '
            f'هذه الصفحة ترسم ما تفعله كل إضافة على اللوحات، بمشاهد {nm("main")} نفسه ({nm(MAIN)})، على {cs["cs14"]} '
            f'(قطر {v.show("k.cs14.d")}، {v.show("k.cs14.cuts")} قطاعات، مرفوض اليوم) و{cs["cs15"]} (قطر {v.show("k.cs15.d")}، '
            f'{v.show("k.cs15.cuts")} قطاعات، يُطبع اليوم). كل سؤال يُرسم وباقي الأسئلة على توصيتها. وقبل أي رسم أعطت أداة الصفحة '
            f'أماكن {nm("Of")} نفسها في {cs["cs02"]} ({v.show("k.cs02.viewports")} مساحات رسم) و{cs["cs15"]} '
            f'({v.show("k.cs15.viewports")})، والارتفاعات التي يذكرها رفضه في {cs["cs13"]} و{cs["cs03"]} و{cs["cs14"]}.')

    context = (
        '<h2>ما حسمه ردك</h2>'
        f'<p>نوع بقطاعات حتى {v.show("k.most_on_sheet2")} يبقى على اللوحة {nm("2")}: بمقياس {ratio(v, "k.section_ratio")} إن اتسع، '
        f'وإلا {ratio(v, "k.coarser_ratio")}، والتفاصيل بمقياس قطاعاتها. {cs["cs13"]} يصير عموده {mm("k.cs13.rec")} مم من '
        f'{mm("k.inside_height", 0)} بدل رفضه ({mm("k.cs13.refused")} مم)، و{cs["cs03"]} {mm("k.cs03.rec")} مم بدل '
        f'{mm("k.cs03.refused")}. و{cs["cs02"]} لا يتغير ({mm("k.cs02.today")} مم بمقياس {ratio(v, "k.section_ratio")}).</p>'
        f'<p>لكن مشهد التفاصيل في {nm("main")} يُرسم بمقياس {ratio(v, "k.section_ratio")} وحده: مسافاته محسوبة بملّيمترات الورق '
        f'لهذا المقياس، وخطوطه وكتابته بملّيمترات الورق. إن وُضع كما هو بمقياس {ratio(v, "k.cs13.dratio")} تنكمش مسافاته ولا '
        f'تنكمش كتابته: في {cs["cs13"]} تتداخل {v.show("k.cs13.overlaps")} من كتابات الأسياخ، وفي {cs["cs03"]} '
        f'{v.show("k.cs03.overlaps")}، وتبقى عناوين التفاصيل تكتب {nm("1:10")} ({v.show("k.cs13.titles10")} عناوين في '
        f'{cs["cs13"]}). فالبناء يغيّر مشهد التفاصيل ليرسم بمقياس قطاعه: الشكل بالمقياس، والكتابة ومسافاتها بالورق، والعنوان '
        f'بمقياسه الصحيح. هذا ليس سؤالًا، بل ما يعنيه ردك.</p>'
        + fig(crop(p["cs13-rec-mid"], f'{cs["cs13"]} على اللوحة {nm("2")} بمقياس {ratio(v, "k.cs13.ratio")}'),
              crop(p["cs13-rec-zoom"], f'تفاصيل {cs["cs13"]} موضوعة كما هي بمقياس {ratio(v, "k.cs13.dratio")}: الكتابة تتداخل '
                                       f'والعنوان يكتب {nm("1:10")}', "zoom"),
              crop(p["cs03-rec-mid"], f'{cs["cs03"]} على اللوحة {nm("2")}، {mm("k.cs03.rec")} مم')))

    # ---- (a) ----
    a1 = Option(
        "a1", f'بجانب قطاعاتها على لوحة القطاعات، والاثنان {ratio(v, "a1.cs14.s2.ratio")}',
        f'<p>{cs["cs14"]}: القطاعات الأربعة وتفاصيلها على اللوحة {nm("3")}، عمودها {mm("a1.cs14.s2.stack")} مم من '
        f'{mm("k.inside_height", 0)}، ولا كتابة تتداخل ({v.show("a1.cs14.s2.overlaps")}). {cs["cs15"]}: {mm("a1.cs15.s2.stack")} مم. '
        f'اللوحة {nm("2")} تحتفظ بالواجهة والأسياخ الرئيسية وصف الرأس والقاع.</p>',
        fig(crop(p["cs14-rec-sheet"], f'لوحة القطاعات لـ {cs["cs14"]}'),
            crop(p["cs14-rec-zoom"], f'تفاصيل بمقياس {ratio(v, "a1.cs14.s2.details_ratio")}، كما يرسمها {nm("main")}', "zoom"),
            tables=f'<figure class="planfig">{sheets_svg(v, f, "a1", "cs14")}</figure>' + views(v, f, "a1", "cs14")),
        recommended=True,
        reason=(f'هذا ما قلته: التفاصيل بمقياس قطاعها. ولوحة القطاعات تتسع لهما بمقياس {ratio(v, "a1.cs14.s2.ratio")}، '
                f'المقياس الذي يرسم به {nm("main")} التفاصيل اليوم دون تداخل، فلا يحتاج مشهد التفاصيل تغييرًا لهذه الأنواع.'),
        source=(f'ردك على {nm("#1521")}؛ {nm("ACI 315R-18 §4.7")} و{nm("§4.9")} ({nm("MNL-66(20)")}): لوحة واحدة قد تجمع القطاعات '
                f'والتفاصيل، والمقياس الأكبر حين يحتاجه الوضوح؛ قياس هذه الصفحة.'),
        brief=(f'كل قطاع وتفاصيله معًا على اللوحة {nm("3")} بمقياس {ratio(v, "a1.cs14.s2.ratio")}: {cs["cs14"]} '
               f'{mm("a1.cs14.s2.stack")} مم من {mm("k.inside_height", 0)}، بلا تداخل.'))
    a2 = Option(
        "a2", f'بجانب قطاعاتها، والاثنان {ratio(v, "a2.cs14.s2.ratio")}',
        f'<p>{cs["cs14"]}: {mm("a2.cs14.s2.stack")} مم على اللوحة {nm("3")}، أي أصغر بالنصف ونصف اللوحة فارغ. ومشهد التفاصيل كما هو '
        f'تتداخل فيه {v.show("a2.cs14.s2.overlaps")} كتابات، وتكتب عناوينه {nm("1:10")} ({v.show("a2.cs14.s2.titles10")})؛ '
        f'وفي {cs["cs15"]} {v.show("a2.cs15.s2.overlaps")} تداخلات.</p>',
        fig(crop(p["cs14-a2-sheet"], f'لوحة القطاعات لـ {cs["cs14"]} بمقياس {ratio(v, "a2.cs14.s2.ratio")}'),
            crop(p["cs14-a2-zoom"], f'تفاصيل موضوعة كما هي بمقياس {ratio(v, "a2.cs14.s2.details_ratio")}', "zoom"),
            tables=f'<figure class="planfig">{sheets_svg(v, f, "a2", "cs14")}</figure>' + views(v, f, "a2", "cs14")),
        brief=(f'القطاعات والتفاصيل بمقياس {ratio(v, "a2.cs14.s2.ratio")} على اللوحة {nm("3")}: {mm("a2.cs14.s2.stack")} مم، '
               f'و{v.show("a2.cs14.s2.overlaps")} تداخلات حتى يُغيَّر مشهد التفاصيل.'))
    a3 = Option(
        "a3", f'التفاصيل تبقى على اللوحة {nm("2")}، والقطاعات وحدها على لوحة القطاعات',
        f'<p>{cs["cs14"]}: التفاصيل في العمود الأوسط للوحة {nm("2")} بمقياس {ratio(v, "a3.cs14.s1.details_ratio")} '
        f'({mm("a3.cs14.s1.stack")} مم)، والقطاعات على اللوحة {nm("3")} ({mm("a3.cs14.s2.stack")} مم). القطاع على لوحة وتفاصيله '
        f'على أخرى.</p>',
        fig(crop(p["cs14-a3-mid"], f'اللوحة {nm("2")}: التفاصيل مكان القطاعات'),
            crop(p["cs14-a3-sheet"], f'اللوحة {nm("3")}: القطاعات وحدها'), tables=f'<figure class="planfig">{sheets_svg(v, f, "a3", "cs14")}</figure>' + views(v, f, "a3", "cs14")),
        brief=(f'التفاصيل على اللوحة {nm("2")} بمقياس {ratio(v, "a3.cs14.s1.details_ratio")} ({mm("a3.cs14.s1.stack")} مم) '
               f'والقطاعات وحدها على اللوحة {nm("3")}: القطاع وتفاصيله على لوحتين.'))

    # ---- (b) ----
    b1 = Option(
        "b1", f'اللوحة {v.show("b1.sheet")} من {v.show("b1.of")}، بعنوان {nm("PILE TYPE F1: SECTIONS")}',
        f'<p>رقم الرسم من {nm("TitleBlock.DrawingNumber")} للوحة {v.show("b1.sheet")}، والمجموعة {v.show("b1.of")} لوحات. '
        f'وحين يحتاج جدول الأسياخ لوحة خاصة ({nm("#788")}) تأتي بعدها. وتحمل اللوحة {nm("2")} سطرًا يحيل إليها كما تحيل '
        f'إلى جدول الأسياخ ({nm("#788")}).</p>',
        fig(crop(p["cs14-rec-title"], f'خانة العنوان للوحة القطاعات', "title")),
        recommended=True,
        reason=('رقم صحيح كباقي لوحات النوع، فلا يتغير ترقيم الرسومات، والقطاعات قبل الجداول كما يرتّبها الدليل.'),
        source=(f'{nm("TitleBlock.DrawingNumber")} يرقّم لوحات النوع بأعداد صحيحة؛ {nm("ISO 7200:2004 §5.1.6")} و{nm("§5.1.7")}: '
                f'رقم اللوحة وعدد لوحات الوثيقة؛ {nm("ACI 315R-18 Table 4.3")}: القطاعات قبل الجداول؛ {nm("#788")}: لوحة '
                f'جدول الأسياخ وسطر الإحالة إليها.'),
        brief=(f'اللوحة {v.show("b1.sheet")} من {v.show("b1.of")}، عنوانها «{nm("PILE TYPE F1: SECTIONS")}»، وجدول الأسياخ '
               f'بعدها حين يحتاج لوحة.'))
    b2 = Option(
        "b2", f'اللوحة {nm("2A")} من {v.show("b2.of")}',
        f'<p>رقم ملحق باللوحة {v.show("b2.sheet")}، فلا يتغير رقم لوحة جدول الأسياخ. لكن {nm("TitleBlock.DrawingNumber")} '
        f'يأخذ عددًا صحيحًا، فيحتاج تغييرًا ليكتب الحرف.</p>',
        fig(crop(p["cs14-b2-title"], f'خانة العنوان برقم {nm("2A")}', "title")),
        brief=f'رقم {nm("2A")} من {v.show("b2.of")}، ملحق باللوحة {v.show("b2.sheet")}؛ يحتاج تغيير ترقيم الرسومات.')
    b3 = Option(
        "b3", f'اللوحة {nm("2.1")} من {v.show("b3.of")}',
        f'<p>الترقيم العشري داخل نوع اللوحة كما في {nm("ACI 315R-18 §4.3")}. ويحتاج {nm("TitleBlock.DrawingNumber")} تغييرًا '
        f'ليكتب الكسر، ورقم اللوحة {v.show("b3.sheet")} يبقى للوحة الأولى.</p>',
        fig(crop(p["cs14-b3-title"], f'خانة العنوان برقم {nm("2.1")}', "title")),
        brief=f'رقم {nm("2.1")} من {v.show("b3.of")} كترقيم {nm("ACI 315R-18 §4.3")} العشري؛ يحتاج تغيير ترقيم الرسومات.')

    # ---- (c) ----
    c1 = Option(
        "c1", f'لا قطاع على اللوحة {nm("2")}: كلها على لوحة القطاعات',
        f'<p>{cs["cs14"]}: العمود الأوسط للوحة {nm("2")} يحمل صف الرأس والقاع وحده ({mm("c1.cs14.s1.stack")} مم من '
        f'{mm("k.inside_height", 0)}، في الوسط كما يضعه {nm("main")})، والقطاعات {v.show("c1.cs14.s2.sections_drawn")} على '
        f'اللوحة {nm("3")}. وعلامات القطع في الواجهة تكتب رقم اللوحة التي رُسم عليها القطاع.</p>',
        fig(crop(p["cs14-rec-mid"], f'اللوحة {nm("2")}: الصف وحده'), crop(p["cs14-rec-sheet"], f'اللوحة {nm("3")}'),
            tables=f'<figure class="planfig">{sheets_svg(v, f, "c1", "cs14")}</figure>' + views(v, f, "c1", "cs14")),
        recommended=True,
        reason='كلامك: «صفحة فقط مخصصة للسيكشن»، وكل القطاعات في مكان واحد يقرؤها المنفّذ معًا.',
        source=(f'ردك على {nm("#1521")}؛ {nm("ACI 315R-18 §4.7")}: علامة القطع تذكر رقم القطاع ورقم اللوحة التي رُسم عليها.'),
        brief=(f'كل القطاعات ({v.show("c1.cs14.s2.sections_drawn")} في {cs["cs14"]}) على اللوحة {nm("3")}، والعمود الأوسط '
               f'للوحة {nm("2")} يحمل صف الرأس والقاع وحده.'))
    c2 = Option(
        "c2", f'أول {v.show("c2.cs14.s1.sections_drawn")} قطاعات تبقى على اللوحة {nm("2")}، والباقي على لوحة القطاعات',
        f'<p>{cs["cs14"]}: {v.show("c2.cs14.s1.sections_drawn")} قطاعات بتفاصيلها على اللوحة {nm("2")} '
        f'({mm("c2.cs14.s1.stack")} مم)، و{v.show("c2.cs14.s2.sections_drawn")} على اللوحة {nm("3")} '
        f'({mm("c2.cs14.s2.stack")} مم)، فلوحة كاملة لقطاع واحد، والقارئ يقلب بين اللوحتين.</p>',
        fig(crop(p["cs14-c2-mid"], f'اللوحة {nm("2")}'), crop(p["cs14-c2-sheet"], f'اللوحة {nm("3")}: قطاع واحد'),
            tables=f'<figure class="planfig">{sheets_svg(v, f, "c2", "cs14")}</figure>' + views(v, f, "c2", "cs14")),
        brief=(f'{v.show("c2.cs14.s1.sections_drawn")} قطاعات على اللوحة {nm("2")} و{v.show("c2.cs14.s2.sections_drawn")} '
               f'على اللوحة {nm("3")} في {cs["cs14"]}.'))

    # ---- (d) ----
    d1 = Option(
        "d1", f'دائمًا حين تزيد القطاعات عن {v.show("k.most_on_sheet2")}',
        f'<p>{cs["cs14"]} و{cs["cs15"]} على لوحة القطاعات ({mm("d1.cs14.s2.stack")} و{mm("d1.cs15.s2.stack")} مم). '
        f'و{cs["cs15"]} يُطبع اليوم على لوحة واحدة بمقياس {ratio(v, "k.section_ratio")} ({mm("k.cs15.today")} مم)، فيتغير.</p>',
        fig(crop(p["cs15-today-mid"], f'{cs["cs15"]} اليوم'), crop(p["cs15-rec-mid"], f'{cs["cs15"]}: اللوحة {nm("2")}'),
            crop(p["cs15-rec-sheet"], f'{cs["cs15"]}: اللوحة {nm("3")}'), tables=f'<figure class="planfig">{sheets_svg(v, f, "d1", "cs15")}</figure>' + views(v, f, "d1", "cs15")),
        recommended=True,
        reason='قاعدة واحدة يعرفها كل من يقرأ اللوحات: العدد وحده يحدد مكان القطاعات.',
        source=f'كلمات ردك على {nm("#1521")}: {nm("«اذا عدد sections زاد عن 3»")}.',
        brief=(f'عند أكثر من {v.show("k.most_on_sheet2")} قطاعات دائمًا: {cs["cs14"]} و{cs["cs15"]} على لوحة القطاعات '
               f'({mm("d1.cs15.s2.stack")} مم لـ {cs["cs15"]})، و{cs["cs15"]} يتغير عن اليوم.'))
    d2 = Option(
        "d2", f'فقط حين لا تتسع اللوحة {nm("2")} حتى بمقياس {ratio(v, "k.coarser_ratio")}',
        f'<p>{cs["cs14"]} يبقى على اللوحة {nm("2")} بمقياس {ratio(v, "d2.cs14.s1.ratio")} ({mm("d2.cs14.s1.stack")} مم)، '
        f'وفيه {v.show("d2.cs14.s1.overlaps")} تداخلات حتى يُغيَّر مشهد التفاصيل. و{cs["cs15"]} لا يتغير ({mm("d2.cs15.s1.stack")} مم). '
        f'ولوحة القطاعات لا تُعمل لأي حالة هنا.</p>',
        fig(crop(p["cs14-d2-mid"], f'{cs["cs14"]} على اللوحة {nm("2")} بمقياس {ratio(v, "d2.cs14.s1.ratio")}'),
            crop(p["cs14-d2-zoom"], 'التفاصيل موضوعة كما هي', "zoom"), tables=f'<figure class="planfig">{sheets_svg(v, f, "d2", "cs14")}</figure>' + views(v, f, "d2", "cs14")),
        brief=(f'{cs["cs14"]} على اللوحة {nm("2")} بمقياس {ratio(v, "d2.cs14.s1.ratio")} ({mm("d2.cs14.s1.stack")} مم)، و{cs["cs15"]} '
               f'كما هو؛ لوحة القطاعات فقط حين لا يتسع {ratio(v, "k.coarser_ratio")}.'))

    questions = [
        ("a", "(أ) أين تُرسم تفاصيل الحلزون والحلقة حين تنتقل القطاعات إلى لوحتها، وبأي مقياس؟", [a1, a2, a3]),
        ("b", "(ب) ما رقم لوحة القطاعات وعنوانها؟", [b1, b2, b3]),
        ("c", f"(ج) هل يبقى أي قطاع على اللوحة {nm('2')}؟", [c1, c2]),
        ("d", "(د) متى تُعمل لوحة القطاعات؟", [d1, d2]),
    ]
    tail = ('<h2>المصادر</h2><ul class="sources">'
            f'<li>ردك على {nm("#1521")} ({nm("2026-12-22")})، والتسجيل هناك؛ عرض العمود: {nm("#1541")}.</li>'
            f'<li>{nm("ACI MNL-66(20)")}، {nm("ACI 315R-18")}: {nm("§4.3")} و{nm("Table 4.3")} ترتيب اللوحات وترقيمها؛ '
            f'{nm("§4.7")} لوحات القطاعات وعلامة القطع؛ {nm("§4.8")} عنوان اللوحة بما تعرضه؛ {nm("§4.9")} لوحات التفاصيل.</li>'
            f'<li>{nm("ISO 7200:2004")}: {nm("§5.1.6")} رقم اللوحة، {nm("§5.1.7")} عدد اللوحات، {nm("Table 2")} العنوان.</li>'
            f'<li>{nm("#788")}: لوحة جدول الأسياخ حين لا يتسع لها سطح اللوحة {nm("2")}، وسطر الإحالة إليها. '
            f'{nm("#1406")}: لا تُنزع لوحة تُطبع.</li>'
            f'<li>الأداة والصفحة وملفات {nm("PDF")}: {L("<code>docs/rebarx/pages/2026-12-22-four-points-1521/</code>")}.</li></ul>')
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

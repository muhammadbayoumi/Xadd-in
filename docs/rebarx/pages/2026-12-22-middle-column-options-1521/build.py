"""#1521's page: sheet 2's middle column, and four ways to draw the pile types it refuses, drawn from main's code.

    python build.py --model model.py --work work --out index.html

The model is main's own C# code. harness/ runs it: the cases of #1513's harness, main's scenes and main's Check, every
constant read from main's assembly, and the middle column's places from a copy of Layout.Of that turns three things
(the sections' scale, the head/toe row, the columns). The copy must give Of's own boxes for CS-02 and CS-16, and the
heights Of's refusal states for CS-13, CS-14 and CS-03, or the harness stops. It writes facts.json and a PDF per option.
model.py reads them back; this builder is the mbi-ask skeleton (~/.claude/skills/mbi-ask/builder) with #1429's
reading of names (data-name), carrying #1521's question. Every number the page shows is checked against the facts.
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


# ---- QUESTION: #1521, the middle column of sheet 2 ---------------------------------------------------------------

LANG, DIR = "ar", "rtl"
WORDS = {
    "recommended": "مُوصى به",
    "own": "توصية الجلسة: لا مصدر يحسمها.",
    "section": "القسم {letter} في الصفحة.",
}

MAIN = "56112f8b"          # the commit of main the harness was built on (git rev-parse --short HEAD in the worktree)
REFUSED = ("cs13", "cs14", "cs03")      # the three #1521 found refused
DRAWN = ("cs02", "cs16")                # two main draws: the harness's check, and what C changes
OPTIONS = ("today", "A", "B", "C", "D")
NAMES = {"cs13": "CS-13", "cs14": "CS-14", "cs03": "CS-03", "cs02": "CS-02", "cs16": "CS-16"}


def nm(text: str) -> str:
    """A name in running text (CS-13, 1:20, #1406): not a number the page shows."""
    return f'<span data-name="">{html.escape(text)}</span>'


def nm_svg(text: str) -> str:
    return f'<tspan data-name="">{html.escape(text)}</tspan>'


def L(text: str) -> str:
    """A left-to-right run inside the Arabic text, kept in its own order."""
    return f'<span class="ltr">{text}</span>'


def ratio(v: Values, key: str, svg: bool = False) -> str:
    """A scale, 1:n, its n from the model."""
    if svg:
        return nm_svg("1:") + v.show(key, tag="tspan")
    return '<span class="ltr">' + nm("1:") + v.show(key) + "</span>"


def _png(path: pathlib.Path) -> str:
    return "data:image/png;base64," + base64.b64encode(path.read_bytes()).decode("ascii")


def measure(m: types.ModuleType, option: str, work: str) -> dict:
    """One option's numbers, from the facts the harness wrote; "today" also carries the cases and main's constants."""
    f = m.facts(work)
    out = {}
    for c in f["cases"]:
        cid, o = c["id"], c["options"][option]
        out[f"{cid}.drawn"] = 1 if o["drawn"] else 0
        if o["drawn"]:
            sheets = o["sheets"]
            out[f"{cid}.sheets"] = len(sheets)
            out[f"{cid}.ratio"] = sheets[0]["ratio"]
            out[f"{cid}.columns"] = sheets[0]["columns"]
            out[f"{cid}.details"] = sum(s["details_drawn"] for s in sheets)
            for n, s in enumerate(sheets, 1):
                out[f"{cid}.stack{n}"] = s["stack"]
                out[f"{cid}.units{n}"] = len(s["units"])
        else:
            out[f"{cid}.tried"] = o["tried"]
            out[f"{cid}.too_wide"] = 1 if o["step"].endswith("too wide") else 0
    for r in f["limits"]["rows"]:
        out[f"lim{r['cuts']}"] = r[option]
    if option == "today":
        k = f["constants"]
        for name in ("row", "inside_height", "unit_rest", "section_ratio", "coarser_ratio", "stack_gap", "blocks_left"):
            out[name] = k[name]
        out["lim_width"] = f["limits"]["middle_width"]
        out["lim_cover"] = f["limits"]["cover"]
        for c in f["cases"]:
            for name in ("diameter", "cuts", "details_assigned", "middle_width", "wide_10", "wide_20", "two_wide", "cover"):
                out[f"{c['id']}.{name}"] = c[name]
        for line in f["limits"]["checked"]:
            cid, _, rest = line.partition(": ")
            out[f"{cid}.viewports"] = int(rest.split()[0])
    return out


def pictures(model_path: pathlib.Path, work: pathlib.Path) -> dict:
    """The middle column of each sheet the options drew for CS-13 (and CS-03 under A), cut from main's PDF."""
    m = load(model_path)
    f = m.facts(work)
    img = work / "img"
    img.mkdir(exist_ok=True)
    right = f["constants"]["blocks_left"] + 2
    got = {}
    for name in ("cs13-A", "cs03-A", "cs13-B", "cs13-C", "cs13-D-1", "cs13-D-2"):
        c = m.case(work, name[:4])
        m.picture(work / f"{name}.pdf", img / f"{name}.png", 45, (c["middle_x"] - 4, 8, right, 586))
        got[name] = _png(img / f"{name}.png")
    return got


def crop(src: str, caption: str) -> str:
    return f'<figure class="crop"><img src="{src}" alt="{html.escape(plain(caption))}"><figcaption>{caption}</figcaption></figure>'


# ---- the drawing: each refused case's middle column, to scale, from the boxes the harness placed -----------------------

S = 0.5                  # SVG units a sheet millimetre
PANEL_TOP, PANEL_FOOT = 30, 44


def _sheet_column(f: dict, c: dict, sheet: dict, x0: float) -> str:
    """One sheet's middle column: the frame's height, the blocks column's edge, the row's slots, each section with its
    pile at the section's ratio, its details or its empty slot."""
    k = f["constants"]
    left, right = c["middle_x"], k["blocks_left"]
    top = 584.0                                   # the frame's inside top, sheet mm
    def X(x): return x0 + (x - left + 4) * S
    def Y(y): return PANEL_TOP + (top - y) * S
    parts = [f'<rect class="frame" x="{X(left - 4):.1f}" y="{Y(top):.1f}" width="{(right - left + 4) * S:.1f}" '
             f'height="{k["inside_height"] * S:.1f}"/>',
             f'<line class="edge" x1="{X(right):.1f}" y1="{Y(top):.1f}" x2="{X(right):.1f}" y2="{Y(top - k["inside_height"]):.1f}"/>']
    for b in sheet["row_slots"]:
        parts.append(f'<rect class="slot" x="{X(b[0]):.1f}" y="{Y(b[3]):.1f}" width="{(b[2] - b[0]) * S:.1f}" height="{(b[3] - b[1]) * S:.1f}"/>')
    r = c["diameter"] / 2 / sheet["ratio"]
    for u in sheet["units"]:
        b = u["section"]
        parts.append(f'<rect class="unit" x="{X(b[0]):.1f}" y="{Y(b[3]):.1f}" width="{(b[2] - b[0]) * S:.1f}" height="{(b[3] - b[1]) * S:.1f}"/>')
        cx = b[0] + k["unit_edge"] + k["unit_left"] + r
        cy = b[3] - (k["unit_edge"] + k["unit_top"] + r)
        parts.append(f'<circle class="pile" cx="{X(cx):.1f}" cy="{Y(cy):.1f}" r="{r * S:.1f}"/>')
        d = u["details"] or u["slot"]
        if d:
            parts.append(f'<rect class="{"details" if u["details"] else "slot"}" x="{X(d[0]):.1f}" y="{Y(d[3]):.1f}" '
                         f'width="{(d[2] - d[0]) * S:.1f}" height="{(d[3] - d[1]) * S:.1f}"/>')
    return "".join(parts)


def columns_svg(v: Values, f: dict, o: str) -> str:
    """The three refused cases under option `o`, side by side, each sheet's middle column to scale."""
    k = f["constants"]
    panels, x = [], 0.0
    for cid in REFUSED:
        c = next(x for x in f["cases"] if x["id"] == cid)
        opt = c["options"][o]
        width = (k["blocks_left"] - c["middle_x"] + 4) * S
        head = (f'<text x="{x + width / 2:.1f}" y="18" text-anchor="middle">{nm_svg(NAMES[cid] + " · Ø")}'
                f'{v.show(f"today.{cid}.diameter", tag="tspan")}{nm_svg(" · ")}{v.show(f"today.{cid}.cuts", tag="tspan")}'
                f'{nm_svg(" cuts")}</text>')
        foot_y = PANEL_TOP + k["inside_height"] * S + 26
        if opt["drawn"]:
            body = ""
            for n, sheet in enumerate(opt["sheets"]):
                body += _sheet_column(f, c, sheet, x + n * (width + 12))
            span = len(opt["sheets"]) * width + (len(opt["sheets"]) - 1) * 12
            stacks = nm_svg(" + ").join(v.show(f"{o}.{cid}.stack{n}", 2, tag="tspan") for n in range(1, len(opt["sheets"]) + 1))
            foot = (f'<text x="{x + span / 2:.1f}" y="{foot_y:.1f}" text-anchor="middle">{ratio(v, f"{o}.{cid}.ratio", True)}'
                    f'{nm_svg(" · ")}{stacks}{nm_svg(" mm")}</text>')
        else:
            span = width
            body = (f'<rect class="gone" x="{x:.1f}" y="{PANEL_TOP}" width="{width:.1f}" height="{k["inside_height"] * S:.1f}"/>'
                    f'<text class="refused" x="{x + width / 2:.1f}" y="{PANEL_TOP + k["inside_height"] * S / 2:.1f}" '
                    f'text-anchor="middle">{nm_svg("REFUSED")}</text>')
            if o == "today" or not opt["step"].endswith("too wide"):
                need = v.show(f"{o}.{cid}.tried", 2, tag="tspan") + nm_svg(" of ") + v.show("today.inside_height", tag="tspan") + nm_svg(" mm tall")
            elif o == "B":
                need = v.show(f"today.{cid}.two_wide", 2, tag="tspan") + nm_svg(" of ") + v.show(f"today.{cid}.middle_width", 2, tag="tspan") + nm_svg(" mm wide")
            else:
                need = v.show(f"today.{cid}.wide_10", 2, tag="tspan") + nm_svg(" of ") + v.show(f"today.{cid}.middle_width", 2, tag="tspan") + nm_svg(" mm wide")
            foot = f'<text class="refused" x="{x + width / 2:.1f}" y="{foot_y:.1f}" text-anchor="middle">{need}</text>'
        panels.append(head + body + foot)
        x += span + 24
    h = PANEL_TOP + k["inside_height"] * S + PANEL_FOOT
    return (f'<svg class="cols" viewBox="0 0 {x - 24:.1f} {h:.1f}" role="img" aria-label="option {o}: the middle column of CS-13, CS-14 and CS-03">'
            + "".join(panels) + "</svg>")


# ---- the page --------------------------------------------------------------------------------------------------------

def limits_table(v: Values) -> str:
    head = "".join(f"<th>{x}</th>" for x in ("عدد القطاعات", "اليوم", "A", "B", "C", "D"))
    body = ""
    for n in range(1, 6):
        cells = "".join(f'<td>{v.show(f"{o}.lim{n}", 1)}</td>' for o in OPTIONS)
        body += f'<tr><th>{v.show(f"today.cuts_{n}")}</th>{cells}</tr>'
    return f'<div class="scroll"><table><thead><tr>{head}</tr></thead><tbody>{body}</tbody></table></div>'


def question(model_path: pathlib.Path, v: Values, work: pathlib.Path):
    """The question, the line under it, the context, the options (the recommended one first), and the sources."""
    for o in OPTIONS:
        for name, value in computed(model_path, [], measure, o, str(work)).items():
            v.put(f"{o}.{name}", value)
    for n in range(1, 6):
        v.put(f"today.cuts_{n}", n)                # the table's rows: an input, the number of cuts
    m = load(model_path)
    f = m.facts(work)
    p = pictures(model_path, work)
    cs = {cid: nm(NAMES[cid]) for cid in NAMES}

    def mm(key, digits=2):
        return v.show(key, digits)

    title = (f'اللوحة الثانية ترفض خوازيق شائعة حين تكثر قطاعاتها: كيف يُرسم ما لا يتسع له العمود الأوسط؟')
    lead = (f'حالات الدراسة في {nm("#1513")} أظهرت أن {nm("RebarXSheet2")} يرفض ثلاثة أنواع خوازيق، فلا يكتب لها '
            f'{nm("PDF")} ولا {nm("CAD")} ({nm("#1521")}). هذه الصفحة ترسم الحالات الثلاث تحت كل خيار بكود {nm("main")} '
            f'نفسه ({nm(MAIN)}): المشاهد ({nm("ElevationScene")} و{nm("SectionScene")} و{nm("DetailsScene")})، وفحص '
            f'التداخل ({nm("Check")})، وكل ثابت، من الكود. الذي تضعه الصفحة هو أماكن العمود الأوسط لكل خيار، بنسخة من '
            f'{nm("Layout.Of")} لا يتغير فيها إلا ثلاثة: مقياس القطاعات، وحجز صف الرأس والقاع، وعدد الأعمدة. وقبل رسم '
            f'أي خيار أعطت هذه النسخة بإعدادات {nm("main")} أماكن {nm("Of")} نفسها في {cs["cs02"]} '
            f'({v.show("today.cs02.viewports")} مساحات رسم) و{cs["cs16"]} ({v.show("today.cs16.viewports")})، '
            f'والارتفاعات التي يذكرها رفضه في الحالات الثلاث.')

    context = (
        '<h2>ما يحدث اليوم</h2>'
        f'<p>العمود الأوسط ارتفاعه {mm("today.inside_height", 0)} مم داخل الإطار. يحجز {nm("main")} أعلاه صفًا '
        f'لتفصيلَي رأس الخازوق وقاعه ارتفاعه {mm("today.row")} مم ({nm("#1359")} و{nm("#1411")} لم يملآه بعد)، ثم '
        f'قطاعًا لكل قطع بمقياس {ratio(v, "today.section_ratio")} ارتفاعه {L(nm("D/") + v.show("today.section_ratio") + nm(" + ") + mm("today.unit_rest"))} مم، '
        f'بينها {mm("today.stack_gap", 0)} مم، وبجانب كل قطاع تفاصيل الحلزون والحلقة. إن زاد المجموع على '
        f'{mm("today.inside_height", 0)} مم تُحذف التفاصيل أولًا ({nm("#1406")})، فإن بقي أطول رُفض النوع كله. '
        f'وعرض العمود حتى عمود الخانات {mm("today.cs13.middle_width")} مم حين تكون للأسياخ الرئيسية مجموعتان، '
        f'كما في {cs["cs13"]} و{cs["cs03"]}.</p>'
        '<div class="scroll"><table><thead><tr><th>الحالة</th><th>القطر، مم</th><th>القطاعات</th>'
        f'<th>يحتاج من {mm("today.inside_height", 0)} مم</th><th>عرضه بمقياس {ratio(v, "today.section_ratio")} من عرض العمود</th></tr></thead><tbody>'
        + "".join(f'<tr><th>{cs[cid]}</th><td>{v.show(f"today.{cid}.diameter")}</td><td>{v.show(f"today.{cid}.cuts")}</td>'
                  f'<td>{mm(f"today.{cid}.tried")}</td><td>{mm(f"today.{cid}.wide_10")} من {mm(f"today.{cid}.middle_width")}</td></tr>'
                  for cid in REFUSED)
        + '</tbody></table></div>'
        f'<p>{cs["cs03"]} يُرفض بالعرض أيضًا: قطاعه بمقياس {ratio(v, "today.section_ratio")} مع خانة تفاصيله '
        f'{mm("today.cs03.wide_10")} مم والعمود {mm("today.cs03.middle_width")} مم، فلا يتسع ولو اتسع الارتفاع. '
        f'وهذا حدّ لم يذكره {nm("#1521")}: خازوق بمجموعتين من الأسياخ وغطاء {mm("today.lim_cover", 0)} مم لا يُرسم '
        f'اليوم فوق قطر {mm("today.lim1", 1)} مم مهما قلّت قطاعاته.</p>'
        '<h2>أعرض خازوق يُرسم، بعدد القطاعات</h2>'
        + limits_table(v)
        + f'<p class="note">محسوبة من ثوابت {nm("main")} لعمود أوسط عرضه {mm("today.lim_width")} مم (عرض '
          f'{cs["cs13"]}) وغطاء {mm("today.lim_cover", 0)} مم، والتفاصيل محذوفة حيث لا تتسع كما يفعل كل خيار في '
          f'خطوته الأخيرة. {nm("D")} بلا حدّ لعدد القطاعات، لأنه يضيف لوحات.</p>')

    def drawn(o, cid, more=""):
        """What option o draws for one case, in a line."""
        if not v.get(f"{o}.{cid}.drawn"):
            return None
        sheets = int(v.get(f"{o}.{cid}.sheets"))
        line = (f'{cs[cid]}: {ratio(v, f"{o}.{cid}.ratio")}، والعمود {mm(f"{o}.{cid}.stack1")} مم من '
                f'{mm("today.inside_height", 0)}، والتفاصيل {v.show(f"{o}.{cid}.details")} من {v.show(f"today.{cid}.details_assigned")}')
        if sheets > 1:
            line = (f'{cs[cid]}: على اللوحة الثانية {v.show(f"{o}.{cid}.units1")} من قطاعاته بتفاصيلها '
                    f'({mm(f"{o}.{cid}.stack1")} مم)، وعلى لوحة {nm("2A")} {v.show(f"{o}.{cid}.units2")} '
                    f'({mm(f"{o}.{cid}.stack2")} مم)')
        return line + more

    # ---- A ----
    a_brief = (f'القطاعات بمقياس {ratio(v, "today.coarser_ratio")} حين لا يتسع {ratio(v, "today.section_ratio")}: '
               f'الحالات الثلاث تُرسم بتفاصيلها، ولا تتغير لوحة تُطبع اليوم؛ حتى قطر {mm("A.lim3", 1)} مم بثلاثة قطاعات.')
    a_outcome = (
        f'<p>{drawn("A", "cs13")}. {drawn("A", "cs14")}. {drawn("A", "cs03")}؛ وهو الخيار الوحيد الذي يرسمه، '
        f'لأن عرضه بمقياس {ratio(v, "today.coarser_ratio")} {mm("today.cs03.wide_20")} مم من {mm("today.cs03.middle_width")}.</p>'
        f'<p>ما يُرسم اليوم لا يتغير: {cs["cs02"]} {mm("A.cs02.stack1")} مم و{cs["cs16"]} {mm("A.cs16.stack1")} مم، '
        f'كما هما. الحدّ: ثلاثة قطاعات حتى قطر {mm("A.lim3", 1)} مم (يحدّه العرض)، وأربعة حتى {mm("A.lim4", 1)}، '
        f'وخمسة حتى {mm("A.lim5", 1)}.</p>'
        f'<p>التفاصيل تبقى {ratio(v, "today.section_ratio")}، لأن {nm("DetailsScene")} يرسمها بهذا المقياس وحده، فتحمل '
        f'اللوحة مقياسين في العمود نفسه، ويحتاج كل قطاع أن يكتب مقياسه تحت عنوانه ({nm("#1412")}). البناء في '
        f'{nm("Layout.Of")}: خطوة قبل الرفض تجرّب {ratio(v, "today.coarser_ratio")}.</p>')
    a_reason = (f'قاعدة واحدة لأي قطر وأي عدد قطاعات، وكل قطاع وتفاصيله على اللوحة الثانية، ولا تتغير لوحة تُطبع '
                f'اليوم؛ وهو الخيار الوحيد الذي يرسم الحالات الثلاث.')
    a_source = (f'سلسلة مقاييس {nm("ISO 5455")} كما يستشهد بها {nm("#736")} لمخطط المفتاح، و{nm("KeyPlanScale.Largest")} '
                f'يختار أكبر مقياس يتسع بالطريقة نفسها؛ قرار المنسّق في {nm("#1406")} ألا تُنزع لوحة تُطبع؛ قياس هذه '
                f'الصفحة. لم تقرأ الجلسة {nm("ISO 5455")} نفسه، فهو ليس في مكتبتك.')

    # ---- B ----
    b_brief = (f'القطاعات في عمودين بمقياس {ratio(v, "today.section_ratio")} مكان التفاصيل، والتفاصيل محذوفة: '
               f'{cs["cs03"]} يبقى مرفوضًا؛ حتى قطر {mm("B.lim3", 1)} مم بثلاثة أو أربعة قطاعات.')
    b_outcome = (
        f'<p>{drawn("B", "cs13", "، في عمودين")}. {drawn("B", "cs14", "، في عمودين")}. {cs["cs03"]} مرفوض: العمودان يحتاجان '
        f'{mm("today.cs03.two_wide")} مم والعرض {mm("today.cs03.middle_width")}.</p>'
        f'<p>الثمن: لا تفاصيل للحلزون والحلقة في أي نوع يحتاج العمود الثاني. الحدّ: ثلاثة أو أربعة قطاعات حتى قطر '
        f'{mm("B.lim3", 1)} مم، وخمسة حتى {mm("B.lim5", 1)}.</p>')

    # ---- C ----
    c_brief = (f'صف الرأس والقاع لا يُحجز إلا حين يُرسم تفصيلهما، ولا نوع يرسمهما اليوم: تتغير كل لوحة، و{cs["cs03"]} '
               f'يبقى مرفوضًا، ويعود الرفض حين يُبنى {nm("#1359")} و{nm("#1411")}؛ حتى قطر {mm("C.lim3", 1)} مم بثلاثة قطاعات.')
    c_outcome = (
        f'<p>{drawn("C", "cs13")}. {drawn("C", "cs14")}. {cs["cs03"]} مرفوض: {mm("C.cs03.tried")} مم من '
        f'{mm("today.inside_height", 0)}، وعرضه {mm("today.cs03.wide_10")} من {mm("today.cs03.middle_width")}.</p>'
        f'<p>وتتغير كل لوحة تُطبع اليوم: {cs["cs02"]} يصير عموده {mm("C.cs02.stack1")} مم بدل {mm("today.cs02.stack1")}، '
        f'و{cs["cs16"]} تعود تفاصيله ({v.show("C.cs16.details")} من {v.show("today.cs16.details_assigned")}). حلّ مؤقت: '
        f'حين يُبنى {nm("#1359")} و{nm("#1411")} يعود الصف ويعود الرفض. الحدّ: ثلاثة قطاعات حتى قطر '
        f'{mm("C.lim3", 1)} مم، وأربعة حتى {mm("C.lim4", 1)}، وخمسة حتى {mm("C.lim5", 1)}.</p>')

    # ---- D ----
    d_brief = (f'ما لا يتسع ينتقل إلى لوحة تالية بمقياس {ratio(v, "today.section_ratio")} وبتفاصيله: لوحة إضافية لكل '
               f'نوع كثير القطاعات، و{cs["cs03"]} يبقى مرفوضًا بالعرض؛ حتى قطر {mm("D.lim3", 1)} مم بأي عدد من القطاعات.')
    d_outcome = (
        f'<p>{drawn("D", "cs13")}. {drawn("D", "cs14")}. {cs["cs03"]} مرفوض: قطاع واحد بتفاصيله عرضه '
        f'{mm("today.cs03.wide_10")} مم والعمود {mm("today.cs03.middle_width")}.</p>'
        f'<p>كل نوع كثير القطاعات يضيف لوحة شبه فارغة، ويتغير ترقيم المجموعة؛ {nm("#736")} و{nm("#788")} يسمحان '
        f'بلوحة تالية لجزء لا يتسع لخانته. الحدّ: أي عدد من القطاعات حتى قطر {mm("D.lim3", 1)} مم.</p>')

    def figure(o, crops):
        return f'<div class="drawings"><div class="crops">{"".join(crops)}</div><figure>{columns_svg(v, f, o)}</figure></div>'

    c13 = lambda o: (f'{cs["cs13"]} على لوحته الثانية بخيار {nm(o)}: العمود الأوسط كما يكتبه {nm("SheetPdf")}')
    options = [
        Option("A", f'القطاعات بمقياس {ratio(v, "today.coarser_ratio")} حين لا يتسع {ratio(v, "today.section_ratio")}',
               a_outcome, figure("A", [crop(p["cs13-A"], c13("A")), crop(p["cs03-A"], f'{cs["cs03"]} بخيار {nm("A")}')]),
               recommended=True, reason=a_reason, source=a_source, brief=a_brief),
        Option("B", f'القطاعات في عمودين، والتفاصيل محذوفة', b_outcome,
               figure("B", [crop(p["cs13-B"], c13("B"))]), brief=b_brief),
        Option("C", f'صف الرأس والقاع يُحجز حين يُرسم تفصيلهما فقط', c_outcome,
               figure("C", [crop(p["cs13-C"], c13("C"))]), brief=c_brief),
        Option("D", f'ما لا يتسع ينتقل إلى لوحة تالية', d_outcome,
               figure("D", [crop(p["cs13-D-1"], c13("D") + "، اللوحة الثانية"),
                            crop(p["cs13-D-2"], f'{cs["cs13"]} بخيار {nm("D")}: لوحة {nm("2A")}')]), brief=d_brief),
    ]
    tail = ('<h2>المصادر</h2><ul>'
            f'<li>{nm("#1521")}: الرفض وخياراته؛ {nm("#1513")}: حالات الدراسة.</li>'
            f'<li>{nm("#1406")}: قرار المنسّق ألا تُنزع لوحة تُطبع حين لا تتسع التفاصيل.</li>'
            f'<li>{nm("#736")} و{nm("#788")}: سلسلة المقاييس، واللوحة التالية لجزء لا يتسع.</li>'
            f'<li>{nm("#1359")} و{nm("#1411")}: تفصيلا الرأس والقاع؛ {nm("#1412")}: عنوان القطاع ومقياسه.</li>'
            f'<li>الصفحة وبانيها وأداة الرسم وملفات {nm("PDF")} محفوظة في '
            f'{L("<code>docs/rebarx/pages/2026-12-22-middle-column-options-1521/</code>")}.</li>'
            f'<li>لا يوجد في {nm("Xadd-in")} ملف {L("<code>.claude/mbi-ask-profile.md</code>")}؛ بُنيت الصفحة على '
            f'نموذج {nm("RebarX")} نفسه في {nm("main")}.</li></ul>')
    return title, lead, context, options, tail


def build(model: pathlib.Path, out: pathlib.Path, work: pathlib.Path) -> dict:
    """Write the page, checked, and return the question that goes with it."""
    out = pathlib.Path(out)
    if out.suffix.lower() != ".html":
        raise BuildError(f"--out {out} is not an .html page")
    if out.exists() and any(pathlib.Path(p).exists() and os.path.samefile(out, p)
                            for p in (model, TEMPLATE, LAYOUT_CHECK, __file__)):
        raise BuildError(f"--out {out} is the model or one of the builder's own files")
    out.unlink(missing_ok=True)
    values = Values()
    with heard_from_the_model() as said:
        title, lead, context, options, tail = question(model, values, pathlib.Path(work))
    heard = list(dict.fromkeys(str(w.message).strip() for w in said))
    check_options(options)
    page = TEMPLATE.read_text(encoding="utf-8")
    for name, text in {
        "LANG": LANG, "DIR": DIR, "PAGE_TITLE": html.escape(plain(title)),
        "TITLE": title, "LEAD": lead, "CONTEXT": context, "OPTIONS": "".join(card(o) for o in options),
        "SOURCES": tail,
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
    count = check(page, values, heard)
    out.write_text(page, encoding="utf-8", newline="\n")
    print(f"{count} numbers checked", file=sys.stderr)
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
    parser.add_argument("--model", type=pathlib.Path, required=True, help="model.py, beside this builder")
    parser.add_argument("--work", type=pathlib.Path, required=True, help="the harness's output folder")
    parser.add_argument("--out", type=pathlib.Path, required=True, help="the page to write")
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

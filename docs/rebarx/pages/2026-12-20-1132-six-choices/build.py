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


# ---- QUESTION: #1132, six groups of choices on one page -----------------------------------

LANG, DIR = "en", "ltr"
WORDS = {"recommended": "Recommended",
         "own": "The session's own recommendation: no source settles it.",
         "section": "Section {letter} of the page."}

E0, N0 = 670250.0, 2734100.0      # an example grid origin in UTM zone 38N, m (the session's own example)


def case_of(m, toe):
    """The study's example pile P1 (the model's case example-p1), its piles on a UTM-like grid, toe as given."""
    c = next(c for c in m.cases() if c["id"] == "example-p1")["input"]
    c = json.loads(json.dumps(c))
    c["piles"] = m.grid("P", "P1", 24, x0=E0, y0=N0, cut_off=-2.5, toe=toe)
    return c


def measure(m, toe):
    """The example pile, measured by the model: diameter, cover, cage, the spiral's inside, the bars, the piles."""
    c = case_of(m, toe)
    out = m.schedule(c)
    t = c["types"][0]
    ty = out["types"][0]
    lon = c["longitudinal"][0]
    v = {"D": t["diameter"], "cover": t["cover"], "cage": t["cageLength"], "Di": ty["spiralInsideDiameter"],
         "nbar": lon["count"], "bar": lon["bar"], "piles": ty["piles"], "spiral": c["spiral"][0]["bar"],
         "issues": len(out["issues"])}
    for i, p in enumerate(c["piles"][:4]):
        v[f"p{i}.E"], v[f"p{i}.N"], v[f"p{i}.cut"], v[f"p{i}.toe"] = p["x"], p["y"], p["cutOff"], p["toe"]
    return v


def tubes(D, per, least, most):
    return int(min(most, max(least, math.ceil(D / per - 1e-9))))


@dataclass
class Group:
    gid: str
    title: str
    lead: str
    options: list


def question(model_path, v):
    base = computed(model_path, [], measure, -21.0)
    for k, x in base.items():
        v.put("p." + k, x)
    D, Di, bar, cage = (v.get("p." + k) for k in ("D", "Di", "bar", "cage"))
    s = lambda k, d=0: v.show(k, d)
    t = lambda k, d=0: v.show(k, d, tag="tspan")
    groups = []

    # 1. CSL tubes ------------------------------------------------------------------------
    dias = [600.0, 1000.0, 1500.0, 2400.0]
    rules = {"A": (300.0, 4, 8), "B": (304.8, 2, 99)}
    for o, (per, least, most) in rules.items():
        v.put(f"{o}.per", per); v.put(f"{o}.least", least); v.put(f"{o}.most", most)
        for d in dias + [D]:
            v.put(f"{o}.csl{int(d)}", tubes(d, per, least, most))
    v.put("csl.tube", 50)
    v.put("csl.above", 1000)
    for d in dias:
        v.put(f"d{int(d)}", d)

    def csl_card(o):
        n = int(v.get(f"{o}.csl{int(D)}")) if o != "C" else 0
        return csl_section(v, o, n, D, Di, bar)

    def csl_outcome(o):
        if o == "C":
            v.put("C.cslnone", 0)
            return (f"The pile types table gains a tube count column; a blank cell is {s('C.cslnone')} tubes, "
                    "and no rule fills it.")
        return ("Tubes per pile: " + ", ".join(f"Ø{s('d%d' % d)} → {s(f'{o}.csl{int(d)}')}" for d in dias)
                + f"; the example Ø{s('p.D')} gets {s(f'{o}.csl{int(D)}')}. A typed count overrides it.")
    g1 = [Option("A", f"One tube per {s('A.per')} mm of diameter, at least {s('A.least')}, at most {s('A.most')}", csl_outcome("A"), csl_card("A"), True,
                 "The metric rule of a published CSL sample specification, and it matches the one-per-foot rule at the "
                 "usual sizes.", "PDI sample CSL specification (pile.com); ASTM D6760 points the same way (not read)."),
          Option("B", f"One tube per foot of diameter, at least {s('B.least')}", csl_outcome("B"), csl_card("B")),
          Option("C", "No rule: the engineer types the count per type", csl_outcome("C"), csl_card("C"))]
    groups.append(Group("csl", "CSL tubes: how many CSL tubes does a pile get?",
                        f"Example pile <code>P1</code>: Ø{s('p.D')}, cover {s('p.cover')}, spiral inside Ø{s('p.Di')}. "
                        f"Tubes are tied inside the longitudinal bars, evenly spaced, steel Ø{s('csl.tube')}, from the "
                        f"cage's bottom to {s('csl.above')} mm above the cut-off; both are Settings values the engineer "
                        "can change (session's own defaults). They get their own line in the schedule.", g1))

    # 2. Spacers --------------------------------------------------------------------------
    for o, (per_lvl, step) in {"A": ("rule", 2400.0), "B": (4, 3000.0)}.items():
        n = tubes(D, 304.8, 4, 99) if per_lvl == "rule" else per_lvl
        levels = math.ceil(cage / step - 1e-9) + 1
        v.put(f"{o}.sp.n", n)
        v.put(f"{o}.sp.step", step)
        v.put(f"{o}.sp.stepm", step / 1000)
        v.put(f"{o}.sp.levels", levels)
        v.put(f"{o}.sp.total", n * levels)
        v.put(f"{o}.sp.all", n * levels * v.get("p.piles"))

    def sp_outcome(o):
        return (f"{s(o + '.sp.n')} per level, levels at most {s(o + '.sp.step')} mm apart: {s(o + '.sp.levels')} levels, "
                f"{s(o + '.sp.total')} spacers a pile, {s(o + '.sp.all')} for the {s('p.piles')} piles. Each spacer's "
                f"size is the cover, {s('p.cover')} mm.")
    v.put("A.sp.least", 4)
    g2 = [Option("A", f"One per foot of diameter (at least {s('A.sp.least')}), levels ≤ {s('A.sp.stepm', 1)} m", sp_outcome("A"), spacer_elev(v, "A", cage),
                 True, "The only published clause found that gives both numbers.",
                 "A drilled-shaft contract clause (lawinsider.com, rollers at most 8 ft apart, one per foot, at least 4)."),
          Option("B", f"Always {s('B.sp.n')} per level, levels ≤ {s('B.sp.stepm', 1)} m", sp_outcome("B"), spacer_elev(v, "B", cage))]
    groups.append(Group("spacers", "Spacers: how are the spacers set out?",
                        "<cite>EN 1536 clause 8.3.5</cite> covers spacers and was not read. Both values become Settings "
                        "values, so the engineer can follow the project's specification.", g2))

    # 3. Levels: where the platform level is typed ------------------------------------------
    v.put("lv.plat1", 0.0)
    v.put("lv.plat2", -0.6)
    v.put("lv.over", 1000)
    v.put("lv.cut", v.get("p.p0.cut"))
    v.put("lv.toe", v.get("p.p0.toe"))
    v.put("lv.topconc", v.get("lv.cut") + v.get("lv.over") / 1000)
    v.put("lv.cagebot", v.get("lv.cut") - cage / 1000)
    v.put("lv.gap", round((v.get("lv.cagebot") - v.get("lv.toe")) * 1000, 6))
    for o in "AB":
        v.put(f"{o}.lv.empty1", v.get("lv.cut") - (v.get("lv.plat1") if o == "B" else v.get("lv.plat1")))
    v.put("A.lv.bore2", round(v.get("lv.plat2") - v.get("lv.toe"), 6))
    v.put("B.lv.bore2", round(v.get("lv.plat1") - v.get("lv.toe"), 6))
    g3 = [Option("A", "Per pile: a Platform column in the Piles table", 
                 f"Each pile keeps its own ground: pile <code>P2</code> bores {s('A.lv.bore2', 2)} m. A blank cell draws "
                 "no platform line.", levels_elev(v, "A"), True,
                 "Ground levels change across a site, and cut-off and toe are already per pile.", ""),
          Option("B", "One platform level for the project, in Settings",
                 f"Every pile is drawn from one level: pile <code>P2</code> is drawn boring {s('B.lv.bore2', 2)} m, "
                 "though its ground is lower.", levels_elev(v, "B"))]
    groups.append(Group("levels", "Levels: where is the working platform level typed?",
                        f"Over-casting is a Settings value, default {s('lv.over')} mm above the cut-off (session's own "
                        f"default). The gap from the cage's bottom to the toe is derived, never typed: here "
                        f"{s('lv.gap')} mm, and no new check is added (<code>P-05</code> already warns when the cage does not fit).",
                        g3))

    # 4. Tolerances -----------------------------------------------------------------------
    for o, plan, vert in (("A", 75.0, 75.0), ("B", 0.1 * D if D <= 1000 else 100.0, 50.0), ("C", 75.0, 100.0)):
        v.put(f"{o}.tol.plan", plan)
        v.put(f"{o}.tol.vert", vert)
        v.put(f"{o}.tol.toe", round(cage / vert))
    def tol_outcome(o):
        return (f"The notes print: position ±{s(o + '.tol.plan')} mm at the platform, verticality "
                f"<code>1:</code>{s(o + '.tol.vert')}, so the toe may stand {s(o + '.tol.toe')} mm off over the "
                f"{s('p.cage')} mm cage.")
    g4 = [Option("A", f"UK practice: ±{s('A.tol.plan')} mm, <code>1:</code>{s('A.tol.vert')}", tol_outcome("A"), tol_plan(v, "A", D), True,
                 "The figures UK piling specifications use; recalled, not read from the text.",
                 "ICE Specification for Piling and Embedded Retaining Walls, 3rd ed. (recalled)."),
          Option("B", "<cite>EN 1536</cite> figures (recalled)", tol_outcome("B"), tol_plan(v, "B", D)),
          Option("C", "The outside sketch's figures", tol_outcome("C"), tol_plan(v, "C", D))]
    groups.append(Group("tol", "Tolerances: which tolerances do the specification notes start with?",
                        "The other notes are Settings fields too: concrete grade, slump, steel grade, method and the "
                        "tests. They start blank, because they are the designer's, except the steel grade, which starts "
                        "as <code>B500B</code> to match the bar letter H of <cite>BS 8666</cite>. Every value can be changed.", g4))

    # 5. Test pile title ------------------------------------------------------------------
    v.put("tt.n", v.get("p.piles"))
    v.put("tt.cage", cage / 1000)
    for o in "AB":
        v.put(f"{o}.tt.n", v.get("p.piles"))
    def title_line(o):
        mid = f"<code>{'TEST PILE TYPE TP1' if o == 'A' else 'PILE TYPE TP1'}</code>"
        end = "" if o == "A" else " <code>(TEST PILE)</code>"
        return (f"<code>SHOP DRAWING:</code> {mid} <code>REINFORCEMENT</code>{end} — "
                f"{s(o + '.tt.n')} NO. Ø{s('p.D')}, CAGE {s('tt.cage', 1)} m")
    g5 = [Option("A", "“TEST PILE TYPE” in the title", title_line("A"), title_box(v, "A"), True,
                 "The test pile is named where the title names the type, as the title settled on <cite>#755</cite> reads.", ""),
          Option("B", "“(TEST PILE)” after the title", title_line("B"), title_box(v, "B"))]
    groups.append(Group("title", "Test piles: how does the sheet title name a test pile?",
                        "A test pile type is marked by a Yes/No column in the pile types table; nothing else on the "
                        "sheet changes <cite>(the owner's word on #1132)</cite>.", g5))

    # 6. Setting-out table ----------------------------------------------------------------
    for o in "ABC":
        pass
    v.put("A.so.rows", v.get("p.piles"))
    v.put("B.so.rows", v.get("p.piles") + 12)
    v.put("C.so.rows", v.get("p.piles"))
    v.put("so.other", 12)
    g6 = [Option("A", "The piles the key plan shows", 
                 f"A sheet lists the piles its key plan draws (the Key plan piles setting): {s('A.so.rows')} rows for "
                 f"<code>P1</code> by default.", so_table(v, "A"), True,
                 "The table and the key plan then always agree on which piles the sheet covers.", ""),
          Option("B", "Every pile of the project on every sheet",
                 f"With another type of {s('so.other')} piles, each sheet lists {s('B.so.rows')} rows.", so_table(v, "B")),
          Option("C", "Only the sheet's own type",
                 f"Always the type's piles: {s('C.so.rows')} rows, whatever the key plan shows.", so_table(v, "C"))]
    groups.append(Group("setout", "Setting-out: which piles does a sheet's setting-out table list?",
                        "Columns: mark, E, N, cut-off and toe, from the Piles table; E and N to the millimetre, levels "
                        "to the centimetre... the grid is named under the table as <code>WGS 84 / UTM zone 38N "
                        "(EPSG:32638)</code>, a Settings value. There is no benchmark row (the owner's word).", g6))
    return groups


# ---- drawings ---------------------------------------------------------------------------

def csl_section(v, o, n, D, Di, bar):
    k = 0.16
    cx = cy = D / 2 * k + 20
    W = D * k + 40
    rb = (Di - bar) / 2 * k
    nb = int(v.get("p.nbar"))
    tube = v.get("csl.tube")
    rt = (Di - 2 * bar - tube) / 2 * k
    parts = [f'<svg viewBox="0 0 {W + 120:.0f} {W:.0f}" role="img" aria-label="CSL {o}">',
             f'<circle class="concrete" cx="{cx:.1f}" cy="{cy:.1f}" r="{D / 2 * k:.1f}"/>',
             f'<circle class="link" cx="{cx:.1f}" cy="{cy:.1f}" r="{Di / 2 * k:.1f}" stroke-width="1.5"/>']
    parts += [f'<circle class="bar" cx="{cx + rb * math.cos(2 * math.pi * i / nb):.1f}" '
              f'cy="{cy + rb * math.sin(2 * math.pi * i / nb):.1f}" r="{bar / 2 * k:.1f}"/>' for i in range(nb)]
    parts += [f'<circle fill="none" stroke="var(--measure)" stroke-width="1.5" '
              f'cx="{cx + rt * math.cos(2 * math.pi * i / max(n, 1) + 0.3):.1f}" '
              f'cy="{cy + rt * math.sin(2 * math.pi * i / max(n, 1) + 0.3):.1f}" r="{tube / 2 * k + 1:.1f}"/>'
              for i in range(n)]
    label = (f'{v.show(f"{o}.csl{int(D)}", tag="tspan")} tubes' if o != "C" else "count typed")
    parts += [f'<text x="{W + 4:.0f}" y="{cy - 6:.0f}">{label}</text>',
              f'<text x="{W + 4:.0f}" y="{cy + 12:.0f}">Ø{v.show("p.D", tag="tspan")} pile</text>', "</svg>"]
    return "".join(parts)


def spacer_elev(v, o, cage):
    k = 0.012
    H = cage * k
    step = v.get(o + ".sp.step")
    parts = [f'<svg viewBox="0 0 300 {H + 40:.0f}" role="img" aria-label="spacers {o}">',
             f'<rect class="concrete" x="40" y="20" width="60" height="{H:.1f}"/>',
             f'<rect class="link" x="48" y="20" width="44" height="{H:.1f}"/>']
    levels = int(v.get(o + ".sp.levels"))
    for i in range(levels):
        y = 20 + min(i * step, cage) * k
        parts.append(f'<circle cx="46" cy="{y:.1f}" r="3" fill="var(--measure)"/>'
                     f'<circle cx="94" cy="{y:.1f}" r="3" fill="var(--measure)"/>')
    parts.append(f'<text x="110" y="{20 + step * k / 2 + 4:.1f}">≤ {v.show(o + ".sp.step", tag="tspan")} mm</text>')
    parts.append(f'<text x="110" y="{20 + H / 2 + 4:.1f}">{v.show(o + ".sp.levels", tag="tspan")} levels</text>')
    parts.append(f'<text x="110" y="{20 + H - 4:.1f}">{v.show(o + ".sp.n", tag="tspan")} a level</text>')
    parts.append(f'<line class="dim" x1="104" y1="20" x2="104" y2="{20 + step * k:.1f}"/></svg>')
    return "".join(parts)


def levels_elev(v, o):
    k = 14.0          # px per m
    top = v.get("lv.plat1") + 0.8
    Y = lambda lvl: 16 + (top - lvl) * k
    cut, toe, conc, cb = (v.get(x) for x in ("lv.cut", "lv.toe", "lv.topconc", "lv.cagebot"))
    p2 = v.get("lv.plat2") if o == "A" else v.get("lv.plat1")
    H = Y(toe) + 20
    parts = [f'<svg viewBox="0 0 360 {H:.0f}" role="img" aria-label="levels {o}">']
    for x0, plat, name in ((40, v.get("lv.plat1"), "P1"), (120, p2, "P2")):
        parts.append(f'<line class="dim" x1="{x0 - 20}" y1="{Y(plat):.1f}" x2="{x0 + 50}" y2="{Y(plat):.1f}"/>')
        parts.append(f'<rect class="concrete" x="{x0}" y="{Y(conc):.1f}" width="30" height="{Y(toe) - Y(conc):.1f}"/>')
        parts.append(f'<rect class="link" x="{x0 + 5}" y="{Y(cut):.1f}" width="20" height="{Y(cb) - Y(cut):.1f}"/>')
    def lab(lvl, key, what, slot):
        return (f'<line class="dim" x1="160" y1="{Y(lvl):.1f}" x2="186" y2="{slot - 4:.1f}"/>'
                f'<text x="190" y="{slot:.1f}">{what} {v.show(key, 2, tag="tspan")}</text>')
    upper = [(v.get("lv.plat1"), "lv.plat1", "platform")]
    if o == "A":
        upper.append((v.get("lv.plat2"), "lv.plat2", "second platform"))
    upper += [(conc, "lv.topconc", "top of concrete"), (cut, "lv.cut", "cut-off")]
    y0 = Y(v.get("lv.plat1")) + 4
    parts += [lab(l, key, w, y0 + 18 * i) for i, (l, key, w) in enumerate(upper)]
    parts += [lab(cb, "lv.cagebot", "cage bottom", Y(toe) - 16), lab(toe, "lv.toe", "toe", Y(toe) + 6)]
    parts.append("</svg>")
    return "".join(parts)


def tol_plan(v, o, D):
    k = 0.11
    plan, toe = v.get(o + ".tol.plan"), v.get(o + ".tol.toe")
    c = 20 + (D / 2 + 400) * k
    W = 2 * c
    return "".join([
        f'<svg viewBox="0 0 {W + 130:.0f} {W:.0f}" role="img" aria-label="tolerance {o}">',
        f'<circle class="concrete" cx="{c:.1f}" cy="{c:.1f}" r="{D / 2 * k:.1f}"/>',
        f'<circle fill="none" stroke="var(--measure)" stroke-dasharray="4 3" cx="{c:.1f}" cy="{c:.1f}" r="{plan * k:.1f}"/>',
        f'<circle fill="none" stroke="var(--accent)" stroke-dasharray="2 3" cx="{c:.1f}" cy="{c:.1f}" r="{toe * k:.1f}"/>',
        f'<text x="{W + 2:.0f}" y="{c - 8:.0f}">±{v.show(o + ".tol.plan", tag="tspan")} head</text>',
        f'<text x="{W + 2:.0f}" y="{c + 12:.0f}">{v.show(o + ".tol.toe", tag="tspan")} toe</text>',
        "</svg>"])


def title_box(v, o):
    one = v.show("so.mark0", tag="tspan")
    line = f"TEST PILE TYPE TP{one}" if o == "A" else f"PILE TYPE TP{one} (TEST PILE)"
    return "".join([f'<svg viewBox="0 0 340 70" role="img" aria-label="title {o}">',
                    '<rect class="concrete" x="4" y="4" width="332" height="62"/>',
                    '<text x="12" y="26">SHOP DRAWING:</text>', f'<text x="12" y="46">{line}</text>', "</svg>"])


def so_table(v, o):
    rows = []
    for i in range(3):
        rows.append(f'<text x="8" y="{44 + i * 18}"><tspan>P</tspan>{v.show(f"so.mark{i}", tag="tspan")}</text>'
                    f'<text x="44" y="{44 + i * 18}">{v.show(f"p.p{i}.E", 3, tag="tspan")}</text>'
                    f'<text x="140" y="{44 + i * 18}">{v.show(f"p.p{i}.N", 3, tag="tspan")}</text>'
                    f'<text x="240" y="{44 + i * 18}">{v.show(f"p.p{i}.cut", 2, tag="tspan")}</text>'
                    f'<text x="292" y="{44 + i * 18}">{v.show(f"p.p{i}.toe", 2, tag="tspan")}</text>')
    return "".join([f'<svg viewBox="0 0 340 120" role="img" aria-label="setting-out {o}">',
                    '<text x="8" y="22">Mark</text><text x="44" y="22">E</text><text x="140" y="22">N</text>'
                    '<text x="240" y="22">Cut-off</text><text x="292" y="22">Toe</text>', *rows,
                    f'<text x="8" y="112">… {v.show(o + ".so.rows", tag="tspan")} rows</text></svg>'])


# ---- writing it --------------------------------------------------------------------------

def build(model, out):
    out = pathlib.Path(out)
    out.unlink(missing_ok=True)
    values = Values()
    for i in range(3):
        values.put(f"so.mark{i}", i + 1)
    with heard_from_the_model() as said:
        groups = question(model, values)
    heard = list(dict.fromkeys(str(w.message).strip() for w in said))
    body, asked = [], []
    for g in groups:
        check_options(g.options)
        cards = "".join(card(o).replace(f'id="option-{o.letter}"', f'id="{g.gid}-{o.letter}"') for o in g.options)
        body.append(f'<section id="{g.gid}"><h2 class="group">{g.title}</h2><p class="lead">{g.lead}</p>'
                    f'<div class="options">{cards}</div></section>')
        q = for_the_question(g.title, g.options)
        for opt, o in zip(q["options"], g.options):
            opt["description"] = opt["description"].replace(f"Section {o.letter} of the page.",
                                                            f"Section {plain(g.title)[:1]}{o.letter} of the page.")
        asked.append(q)
    title = "RebarX: six choices before the build"
    lead = ("The example is the model's own pile <code>P1</code> (case <code>example-p1</code>), its piles placed on a "
            "UTM grid. Every number on this page comes from RebarX's model or from the option it belongs to.")
    page = TEMPLATE.read_text(encoding="utf-8")
    page = page.replace("main{max-width:1200px", "section{margin:0 0 34px}h2.group{font-size:22px}main{max-width:1200px")
    for name, text in {"LANG": LANG, "DIR": DIR, "PAGE_TITLE": html.escape(title), "TITLE": title, "LEAD": lead,
                       "OPTIONS": "".join(body),
                       "WARNINGS": "".join(f'<p class="warning" data-warning>{html.escape(m)}</p>' for m in heard),
                       "LAYOUT_CHECK": LAYOUT_CHECK.read_text(encoding="utf-8").strip()}.items():
        page = page.replace("{{" + name + "}}", text)
    page = page.replace('<div class="options"><section', "<div><section")
    check(page, values, heard)
    out.write_text(page, encoding="utf-8", newline="\n")
    return asked


def main(argv=None):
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
    p = argparse.ArgumentParser()
    p.add_argument("--model", type=pathlib.Path, required=True)
    p.add_argument("--out", type=pathlib.Path, required=True)
    a = p.parse_args(argv)
    try:
        asked = build(a.model, a.out)
    except BuildError as error:
        print(f"no page written: {error}", file=sys.stderr)
        return 1
    print(json.dumps(asked, ensure_ascii=False, indent=1))
    return 0


if __name__ == "__main__":
    sys.exit(main())

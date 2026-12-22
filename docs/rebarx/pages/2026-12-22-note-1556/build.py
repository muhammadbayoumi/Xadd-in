"""#1556's question: what sheet note 2 says at a length step that is not a multiple of 25 mm.

    python -P build.py --model model.py --work runs --out index.html > question.json

The model is main's own C# code, run through #1513's case harness on exported copies of main 36195a5f, each carrying
patch2020.py (BS 8666:2020, the owner's default on #1555): out-y2020 as it is (option C, today's note), out-yA and
out-yB with patch1556.py's option A or B. model.py reads them back. The machinery is #1555's page's; every number
shown is checked, and every run must give the same bars.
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




# ---- QUESTION: #1556's compliance note, at a length step that is not a multiple of 25 mm -----------------------------

LANG, DIR = "ar", "rtl"
WORDS = {
    "recommended": "مُوصى به",
    "own": "توصية الجلسة: لا مصدر يحسمها.",
    "section": "القسم {letter} في الصفحة.",
}
MAIN = "36195a5f"                       # main as the harness built on it, every run
RUNS = {"A": "yA", "B": "yB", "C": "y2020"}     # C keeps today's note, on BS 8666:2020, the owner's default (#1555)
SHOW = ("cs02", "P1")                   # the sheet whose notes are shown: CS-02's, cut to the 1 mm step
CASE = {f"cs{n:02d}": f"CS-{n:02d}" for n in range(1, 17)}


def nm(text: str) -> str:
    """A name in running text (CS-02, BS 8666:2020, #670): not a number the page shows."""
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


def notes_svg(lines: list, marked: set) -> str:
    """A sheet's notes as SheetNotes.Lines gave them to the harness, numbered as the sheet numbers them: a line that
    starts with a space carries on the note above it. The lines in `marked` are drawn in the measure colour."""
    out, n, y = [], 0, 22
    for i, line in enumerate(lines):
        if not line.startswith(" "):
            n += 1
            out.append(f'<text x="14" y="{y}">{nm_svg(f"{n}.")}</text>')
        cls = ' class="measure"' if i in marked else ""
        out.append(f'<text x="44" y="{y}"{cls}>{nm_svg(line.strip())}</text>')
        y += 19
    return (f'<svg class="notes" viewBox="0 0 780 {y + 2}" role="img" aria-label="notes">'
            f'<rect class="paper" x="0" y="0" width="780" height="{y + 2}"/>{"".join(out)}</svg>')


def question(model_path: pathlib.Path, v: Values, work: pathlib.Path):
    m = load(model_path)
    base = m.bars(work, RUNS["C"])
    for letter, run in RUNS.items():
        if m.bars(work, run) != base:
            raise BuildError(f"option {letter}'s run changed a bar: the note's options must change only the note")
    f = m.facts(work, RUNS["C"])
    sheets = [(c["id"], t["mark"], c["preferences"]["rounding"]) for c in f["cases"] for t in c["types"]
              if (t.get("export") or {}).get("file")]
    fine = [s for s in sheets if s[2] == "TwentyFiveMm"]
    one = [s for s in sheets if s[2] != "TwentyFiveMm"]
    if {s[2] for s in one} != {"OneMm"}:
        raise BuildError(f"a sheet has a step this page does not know: {sorted({s[2] for s in one})}")
    odd = [b for (cid, mark, _) in one for k, b in base.items() if k[0] == cid and k[1] == mark and b["length"] % 25]
    v.put("k.sheets", len(sheets)); v.put("k.one", len(one)); v.put("k.fine", len(fine)); v.put("k.odd", len(odd))
    v.put("k.ring", next(b["length"] for k, b in base.items() if k[:2] == SHOW and b["shape"] == "75"))

    def note2(run, cid, mark):
        lines = m.notes(work, run, cid, mark)
        return lines[1]

    changed = {}
    for letter, run in RUNS.items():
        moved = [s for s in sheets if note2(run, s[0], s[1]) != note2(RUNS["C"], s[0], s[1])]
        if letter != "C" and sorted(moved) != sorted(one):
            raise BuildError(f"option {letter} changes note 2 on other sheets than the 1 mm ones")
        changed[letter] = len(moved)
        v.put(f"{letter}.changed", len(moved)); v.put(f"{letter}.kept", len(sheets) - len(moved))
        v.put(f"{letter}.one", len(one)); v.put(f"{letter}.odd", len(odd))

    names = " و".join(nm(f"{CASE[c]} {t}") for c, t, _ in one)
    cid, mark = SHOW
    shown = {letter: m.notes(work, run, cid, mark) for letter, run in RUNS.items()}
    last = len(shown["C"]) - 1
    if not shown["C"][last].startswith("CUT LENGTHS ARE ROUNDED UP TO A MULTIPLE OF 1 mm"):
        raise BuildError("CS-02's last note is not the 1 mm rounding note")
    img = work / "img"
    img.mkdir(exist_ok=True)
    pics = {}
    for letter, run in RUNS.items():
        pdf = work / f"out-{run}" / cid / f"{cid}-{mark}.pdf"
        spans = m.spans(pdf)
        title = next(s for s in spans if s["text"] == "NOTES" and s["box"][0] > 600)
        rounding = next(s for s in spans if s["text"].startswith("CUT LENGTHS ARE ROUNDED"))
        m.picture(pdf, img / f"notes-{run}.png", 150, (681, rounding["box"][1] - 1.5, 806, title["box"][3] + 1.2))
        pics[letter] = _png(img / f"notes-{run}.png")

    title = f"المشكلة {nm('2')} · {nm('#1556')}: ماذا تقول الملاحظة {nm('2')} حين تُقرَّب الأطوال إلى {nm('1')} مم؟"
    lead = (f"المعيار يقرّب طول كل سيخ لأعلى إلى مضاعف {nm('25')} مم (البند {nm('7.2')} في {nm('2020')}، و{nm('7.1')} في "
            f"{nm('2005')}). RebarX يسمح أيضًا بالتقريب إلى {nm('1')} مم، بقرارك على {nm('#670')}. لكن الملاحظة {nm('2')} "
            f"تقول دائمًا إن الجدول يطابق {nm('BS 8666')}، حتى في لوحات الـ{nm('1')} مم. هذا السؤال عن هذه الجملة فقط.")
    context = (
        f'<h2>أين المشكلة</h2>'
        f'<p>الحالات من {nm("CS-01")} إلى {nm("CS-16")} تُخرج {v.show("k.sheets")} لوحة. {v.show("k.one")} منها '
        f'بتقريب {nm("1")} مم ({names})، وفيها {v.show("k.odd")} أطوال ليست من مضاعفات {nm("25")}، منها الحلقة في '
        f'{nm("CS-02")}: {v.show("k.ring")} مم. كل لوحة منها تقول في الملاحظة {nm("2")} إنها تطابق المعيار، وتقول في '
        f'ملاحظتها الأخيرة إن الأطوال مقرّبة إلى {nm("1")} مم. الجملتان متناقضتان. أما الـ{v.show("k.fine")} لوحة '
        f'الأخرى، بتقريب {nm("25")} مم، فصحيحة ولا تتغير في أي خيار.</p>'
        f'<p>الجزء الآخر من {nm("#1556")}، قطر الحلقة {L("A")} لأقرب {nm("5")} مم، خطأ ذهب مباشرة إلى قائمة الحسابات ولا '
        f'سؤال فيه. والأرقام هنا من كود RebarX ({nm("main " + MAIN)}) على {nm("BS 8666:2020")}، افتراضيك من '
        f'{nm("#1555")}: كل خيار شُغّل على الحالات كلها، ولم يتغير أي طول.</p>'
        f'<h3>ملاحظات {nm("CS-02")} كما يكتبها RebarX في كل خيار</h3>'
        f'<div class="crops">{crop(pics["A"], nm("A"), "wide")}{crop(pics["B"], nm("B"), "wide")}'
        f'{crop(pics["C"], nm("C") + " (اليوم)", "wide")}</div>')

    options = [
        Option("A", "لا تدّعي المطابقة: تذكر ما تأخذه من المعيار فقط",
               outcome=(f'<p>في كل لوحة بتقريب {nm("1")} مم ({v.show("A.one")} من {v.show("k.sheets")}) تصير الملاحظة '
                        f'{nm("2")}: {L(nm(shown["A"][1]))} أي إن رموز الأشكال وحرف الحديد {L("H")} من المعيار، دون '
                        f'ادعاء أن الجدول يطابقه. والملاحظة الأخيرة تبقى تذكر تقريب {nm("1")} مم. تتغير الملاحظة في '
                        f'{v.show("A.changed")} من اللوحات، وتبقى الـ{v.show("A.kept")} الأخرى كما هي، ولا يتغير أي '
                        f'طول.</p>'),
               drawing=notes_svg(shown["A"], {1, last}),
               recommended=True,
               reason=(f'البند {nm("7.2")} يجعل التقريب لأعلى إلى {nm("25")} مم من متطلبات الجدول، والبند '
                       f'{nm("5.1")} يطلب أن يقول الجدول إنه يطابق المعيار. لوحة بتقريب {nm("1")} مم لا تحقق '
                       f'{nm("7.2")}، فلا يصح أن تقول إنها تطابق. لكنها تأخذ من المعيار رموز الأشكال وحرف الحديد، '
                       f'فتقول ذلك فقط. أما الصياغة، وتفضيلها على المطابقة مع استثناء ({nm("B")})، فرأي الجلسة: '
                       f'عبارة المطابقة تُقرأ من أولها.'),
               source=(f'{nm("BS 8666:2020")}: البند {nm("5.1")}، والبند {nm("7.2")}، والشكل {nm("1")}. '
                       f'{nm("BS 8666:2005")}: البند {nm("7.1")}. قرارك على {nm("#670")}: الخطوة {nm("25")} مم أو '
                       f'{nm("1")} مم.'),
               brief=(f'في كل لوحة بتقريب {nm("1")} مم ({v.show("A.one")} من {v.show("k.sheets")}) تقول الملاحظة '
                      f'{nm("2")}: {L(nm(shown["A"][1]))} ولا تدّعي المطابقة. الـ{v.show("A.kept")} الأخرى كما هي، '
                      f'ولا يتغير أي طول.')),
        Option("B", "تدّعي المطابقة، وتذكر التقريب استثناءً",
               outcome=(f'<p>في كل لوحة بتقريب {nm("1")} مم ({v.show("B.one")} من {v.show("k.sheets")}) تصير الملاحظة '
                        f'{nm("2")}: {L(nm(shown["B"][1]))} تبقى تقول إنها تطابق، ثم تستثني التقريب. تتغير الملاحظة '
                        f'في {v.show("B.changed")} من اللوحات، وتبقى الـ{v.show("B.kept")} الأخرى.</p>'),
               drawing=notes_svg(shown["B"], {1, last}),
               brief=(f'في كل لوحة بتقريب {nm("1")} مم ({v.show("B.one")} من {v.show("k.sheets")}): «تطابق '
                      f'{nm("BS 8666:2020")}، إلا أن الأطوال مقرّبة إلى {nm("1")} مم وليس {nm("25")}». ادعاء مطابقة '
                      f'مع استثناء.')),
        Option("C", "تبقى كما اليوم",
               outcome=(f'<p>لا يتغير شيء: كل لوحة بتقريب {nm("1")} مم ({v.show("C.one")} من {v.show("k.sheets")}) '
                        f'تقول إنها تطابق المعيار، وفيها معًا {v.show("C.odd")} أطوال ليست من مضاعفات {nm("25")} مم. '
                        f'تتغير الملاحظة في {v.show("C.changed")} من اللوحات.</p>'),
               drawing=notes_svg(shown["C"], {1, last}),
               brief=(f'لا تغيير: كل لوحة بتقريب {nm("1")} مم ({v.show("C.one")} من {v.show("k.sheets")}) تقول إنها '
                      f'تطابق، وفيها {v.show("C.odd")} أطوال ليست من مضاعفات {nm("25")} مم.')),
    ]
    tail = (f'<h2>المصادر</h2><ul>'
            f'<li>{nm("BS 8666:2020")}، نسخة المالك (قُرئت بالتعرّف الضوئي وروجعت على صور الصفحات): البند {nm("5.1")}، '
            f'والبند {nm("7.2")}، والشكل {nm("1")} وسطر المطابقة في أسفله.</li>'
            f'<li>{nm("BS 8666:2005")}، نسخة المالك: البند {nm("7.1")}، والشكل {nm("1")}.</li>'
            f'<li>{nm("#670")}: قرار المالك أن تكون الخطوة {nm("25")} مم أو {nm("1")} مم.</li>'
            f'<li>الكود: {nm("SheetNotes.Lines")} على {nm("main " + MAIN)}، مع {nm("patch2020.py")} '
            f'(افتراض {nm("#1555")}) و{nm("patch1556.py")} لكل خيار، على نسخ مُصدّرة فقط.</li>'
            f'<li>السجل: {nm("#1556")}، ومراجعة الحالات {nm("#1513")}.</li></ul>')
    q = f"ماذا تقول الملاحظة {nm('2')} في لوحة بتقريب {nm('1')} مم؟"
    return title, lead, context, [("note", q, options)], tail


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

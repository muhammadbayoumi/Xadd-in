"""#1524's question: where a section is cut when it falls in a lap.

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


# ---- QUESTION: #1524, a section cut that falls in a lap ---------------------------------------------------------------

LANG, DIR = "ar", "rtl"
WORDS = {
    "recommended": "مُوصى به",
    "own": "توصية الجلسة: لا مصدر يحسمها.",
    "section": "القسم {letter} في الصفحة.",
}
MAIN = "89f7eed5"
CLEAR = 200        # mm from the lap's end: the session's own (patch.py, ClearOfLap)


def nm(text: str) -> str:
    """A name in running text, or a source's own words: not a number the page puts."""
    return f'<span data-name="">{html.escape(text)}</span>'


def nm_svg(text: str) -> str:
    return f'<tspan data-name="">{html.escape(text)}</tspan>'


def L(text: str) -> str:
    return f'<span class="ltr" style="white-space:nowrap;unicode-bidi:isolate">{text}</span>'


def question(model_path: pathlib.Path, v: Values, work: pathlib.Path):
    model = json.loads(pathlib.Path(model_path).read_text(encoding="utf-8"))
    crops = pathlib.Path(model_path).parent / "crops"
    data = lambda o, name: base64.b64encode((crops / f"{o}-{name}.png").read_bytes()).decode("ascii")

    def img(o: str, name: str, times: float, words: str) -> str:
        width = model["crops"][name][0] * times
        return (f'<figure class="shot"><img alt="{html.escape(plain(words))}" style="width:{width:g}mm" '
                f'src="data:image/png;base64,{data(o, name)}"><figcaption>{words}</figcaption></figure>')

    def shown(o: str) -> str:
        return ('<div class="shots">' + img(o, "section", 1.0, f"القطاع {nm('A')} في {nm('CS-04')} بمقاس الطباعة")
                + img(o, "level", 1.0, f"مكان القطاع على {L(nm('Elevation'))} بمقاس الطباعة")
                + img(o, "second", 0.6, f"مثال ثانٍ مصغّر: القطاع {nm('B')} في {nm('CS-03')}") + "</div>")

    def beside() -> str:
        w, h = model["crops"]["section"]
        body = []
        for i, o in enumerate("CAB"):
            name = "TODAY = C" if o == "C" else o
            body.append(f'<text x="{i * (w + 4) + 4:g}" y="9" style="font-size:9px;font-weight:700">{nm_svg(name)}</text>'
                        f'<image x="{i * (w + 4):g}" y="12" width="{w:g}" height="{h:g}" href="data:image/png;base64,{data(o, "section")}"/>')
        width = 3 * w + 8
        return (f'<svg class="tb" style="max-width:none" viewBox="-2 -2 {width + 4:g} {h + 18:g}" role="img" aria-label="TODAY = C, A, B">'
                f'<rect class="paper" x="-2" y="-2" width="{width + 4:g}" height="{h + 18:g}"/>{"".join(body)}</svg>')

    cut = {o: model["cuts"][f"{o}-C1"][0] for o in "CAB"}
    second = {o: next(c for c in model["cuts"][f"{o}-L1"] if c["letter"] == "B") for o in "CAB"}
    if cut["B"] != cut["C"] or cut["A"]["lapped"] or cut["A"]["bars"] != cut["A"]["lines"]:
        raise BuildError("the three cuts are no longer what the options say")
    if {h[0] for h in model["study"]["lapped"]} != {"cs03", "cs04"}:
        raise BuildError("the cuts in a lap are no longer CS-03's and CS-04's")
    v.put("k.cuts", model["study"]["cuts"])
    v.put("k.lapped", len(model["study"]["lapped"]))
    v.put("k.bars", cut["C"]["lines"])
    v.put("k.dots", cut["C"]["bars"])
    v.put("k.at", cut["C"]["at"] / 1000)
    v.put("A.dots", cut["A"]["bars"])
    v.put("A.at", cut["A"]["at"] / 1000)
    v.put("A.clear", CLEAR)
    v.put("A.second", second["A"]["bars"])
    v.put("A.move", (cut["A"]["at"] - cut["C"]["at"]) / 1000)
    v.put("B.dots", cut["B"]["bars"])
    v.put("B.second", second["B"]["bars"])
    v.put("C.dots", cut["C"]["bars"])
    v.put("C.bars", cut["C"]["lines"])

    title = f"المشكلة {nm('#1524')}: قطاع يقع داخل وصلة الأسياخ"
    lead = (f'<p>في الحالة {nm("CS-04")} القفص {v.show("k.bars")} سيخًا. لكن القطاع {nm("A")} يُقطع عند {v.show("k.at")} م، وهي داخل الوصلة '
            f'حيث يوجد سيخان في كل مكان، فيرسم {v.show("k.dots")} نقطة. ومن يعدّ الأسياخ من القطاع يعدّ الضعف.</p>'
            f'<p>في الحالات الدراسية يحدث هذا في {v.show("k.lapped")} قطاعات من {v.show("k.cuts")}، في {nm("CS-03")} و{nm("CS-04")}. '
            f'الرسوم من رسم RebarX نفسه ({L("main " + nm(MAIN))}).</p>')
    context = (
        "<h2>اليوم والخيارات جنبًا إلى جنب</h2>" + beside() +
        f'<p class="note">أسماء الأسياخ وعنوان القطاع مضافة لهذه الصفحة في كل الخيارات؛ البرنامج لا يكتبها على القطاعات بعد ({nm("#1328")}). '
        f'شكل الإشارة نفسه سؤال آخر ({nm("#1735")}).</p>'
        "<h2>ماذا تقول المراجع</h2><ul>"
        f"<li>{L(nm('IStructE Standard Method'))} ({nm('3.18')}): القطاع يُظهر ما في مستوى القطع فقط. فرسم السيخين داخل الوصلة صحيح.</li>"
        f"<li>لم أجد في {L(nm('IStructE'))} ولا {L(nm('ACI MNL-66'))} قاعدة تقول أين يُقطع القطاع بالنسبة للوصلة. "
        f"و{L(nm('MNL-66'))} يعرض قطاعات عند الوصلات (ص {nm('429')}) تحت عنوان يقول إنها عند الوصلات.</li></ul>")
    options = [
        Option("A", "القطاع يبتعد عن الوصلة",
               outcome=(f"<p>إذا وقع القطاع في وصلة، ينتقل إلى أقرب مكان خارجها في المنطقة نفسها، بعد طرفها بـ {v.show('A.clear')} مم. "
                        f"هنا من {nm('10')} إلى {v.show('A.at', 2)} م ({v.show('A.move', 2)} م)، فيرسم {v.show('A.dots')} نقطة؛ "
                        f"و{nm('CS-03')} يرسم {v.show('A.second')}. وإذا كانت المنطقة كلها وصلة، يبقى القطاع في منتصفها ويُكتب {L(nm('AT LAP'))}.</p>"
                        "<p>الثمن: القطاع لا يُظهر ازدحام الأسياخ داخل الوصلة.</p>"),
               drawing=shown("A"), recommended=True,
               reason="عدد النقاط يساوي عدد الأسياخ، والوصلة نفسها مرسومة ومكتوبة على Elevation.",
               brief=f"{v.show('A.dots')} نقطة، بعدد الأسياخ. القطاع ينتقل {v.show('A.move', 2)} م إلى خارج الوصلة."),
        Option("B", f"القطاع يبقى، ويُكتب {L(nm('AT LAP'))}",
               outcome=(f"<p>يبقى {v.show('B.dots')} نقطة في {nm('CS-04')} و{v.show('B.second')} في {nm('CS-03')}، والعنوان يشرح السبب. "
                        "يظهر الازدحام الحقيقي داخل الوصلة، لكن اللوحة لا تعرض القفص في مكانه العادي.</p>"),
               drawing=shown("B"),
               brief=f"{v.show('B.dots')} نقطة، والعنوان يقول إن القطاع عند الوصلة. يظهر ازدحام الوصلة."),
        Option("C", "كما هو اليوم",
               outcome=(f"<p>{v.show('C.dots')} نقطة لقفص من {v.show('C.bars')} سيخًا، ولا شيء في العنوان يشرح السبب.</p>"),
               drawing=shown("C"),
               brief=f"{v.show('C.dots')} نقطة لقفص من {v.show('C.bars')} سيخًا، بلا شرح."),
    ]
    tail = ('<h2>المصادر</h2><ul class="sources" dir="ltr">'
            "<li><cite>IStructE, Standard Method of Detailing Structural Concrete, 3rd ed., 3.18 (your copy).</cite></li>"
            "<li><cite>ACI MNL-66(20), p. 429, Fig. 10 of the reprinted article on column splices (your copy).</cite></li>"
            "<li><cite>#1524 (the finding), #404 (both bars of a lap are drawn), #1513 (the case studies, 19 pile types).</cite></li>"
            f"<li><cite>The product's scenes on main {MAIN}, patched in a copy (patch.py).</cite></li></ul>")
    return title, lead, context, [("cut", "أين يُقطع القطاع إذا وقع في وصلة؟", options)], tail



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

"""Build #1378's question page (stage 3): three questions to the owner, every number from RebarX's core.

    python -I build.py --dump dump.json --study stage2.md --out index.html

Started as a copy of the mbi-ask skeleton (the builder/ folder beside the skill), outside the repository. Xadd-in has
no mbi-ask profile, so the page names the model it was built from: RebarX's core in C#, at main c46d264a plus
probe.patch, run as the window runs it (RebarXDrawingTab.ReadOf) by the throwaway test DumpResults.cs, which writes
dump.json. The skeleton imports a Python model and measures each option in a process of its own; this model is C#,
so it is measured once, by that test, and this builder reads what it wrote. One run serves every option: the options
differ in what the window shows, never in what the core computes. The standard library only.

Every number the page shows comes from dump.json through `Values`: `put` keeps a value the core gave, or an input it
was given, and `show` writes it into an element that names it. Before anything is written, `check` reads the finished
page back and stops the build when a number differs from its value at the digits shown, or when a number stands on the
page with nothing tying it to a value. Text inside <cite>, <code> and <time> is a source, a name or a date, and is not
read for numbers. Three additions to the skeleton, each checked the same way:

- a name (a type's mark, a rule id, a bar mark) is written by `show_name` and must read exactly as the core gave it;
- the study's words (each question and each option, with its reason and its sources) are quoted from the study's
  stage 2 comment (stage2.md) and must stand in it word for word;
- each finding the core gave (PileSchedule.Issues) must be on the page, in an element that names it; a finding the
  page shows and the core never gave, or one it gave and the page leaves out, stops the build. They stand where the
  skeleton puts the model's warnings.

On success it prints the questions for the question tool, as JSON: each question's options in the page's order, the
recommended one first with its reason and its sources, each with its numbers and its section.
"""
from __future__ import annotations

import argparse
import html
import json
import math
import os
import pathlib
import re
import sys
from dataclasses import dataclass, field
from html.parser import HTMLParser

HERE = pathlib.Path(__file__).resolve().parent
TEMPLATE = HERE / "page.html"
LAYOUT_CHECK = HERE / "overlap.js"
MAIN = "c46d264a"


class BuildError(Exception):
    """Why the page was not written."""


# ---- the model ---------------------------------------------------------------------------
#
# dump.json, written by DumpResults.cs from RebarX's core (main c46d264a plus probe.patch). Nothing here computes a
# result: a number the page shows is either one the core gave there, or an input the core was given.

def load_dump(path: pathlib.Path) -> dict:
    dump = json.loads(pathlib.Path(path).read_text(encoding="utf-8"))
    for key in ("model", "inputs", "changes", "types", "issues", "probeCalls", "minClearSpacing"):
        if key not in dump:
            raise BuildError(f"{path} has no {key!r}: it is not DumpResults.cs's dump")
    if not dump["model"]["main"].startswith(MAIN):
        raise BuildError(f"the dump was made at {dump['model']['main']}, not main {MAIN}")
    if not dump["probeCalls"]:
        raise BuildError("the probe was never called, so the core's local values are missing")
    return dump


# ---- the numbers -------------------------------------------------------------------------

class Values:
    """Every number the page may show, by key, as the core gave it or was given it, and every name. A key that belongs
    to one option is named for it, `<question>.<letter>.<name>` (`Q1.A.turns`), and `check_options` reads the owner
    from it; a key that belongs to the whole page is named for what it is (`core.P1.S1.turns`, `in.S.P1.1.pitch`)."""

    def __init__(self) -> None:
        self._values: dict[str, float] = {}
        self._names: dict[str, str] = {}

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
            raise BuildError(f"{key} is drawn or written, and the core never gave it")
        return self._values[key]

    def show(self, key: str, digits: int = 0, tag: str = "span") -> str:
        """The value of `key` to `digits` places, in an element that names the key: a <span> in the page's text, a
        <tspan> inside an SVG <text>."""
        return f'<{tag} data-key="{key}">{self.get(key):,.{digits}f}</{tag}>'

    def name(self, key: str, text: str) -> str:
        if not isinstance(text, str) or not text:
            raise BuildError(f"{key} is {text!r}, not a name the page can show")
        if key in self._names and self._names[key] != text:
            raise BuildError(f"{key} is named twice: {self._names[key]!r} and {text!r}")
        self._names[key] = text
        return text

    def named(self, key: str) -> str:
        if key not in self._names:
            raise BuildError(f"{key} is written as a name, and the core never gave it")
        return self._names[key]

    def show_name(self, key: str, tag: str = "span") -> str:
        return f'<{tag} data-name="{key}">{html.escape(self.named(key))}</{tag}>'


NUMBER = re.compile(r"[-−]?\d[\d,]*(?:\.\d+)?")
NOT_READ = {"head", "script", "style", "cite", "code", "time"}


class _Numbers(HTMLParser):
    """Every number in the text of a finished page, with the key of the innermost element around it that names one;
    and every name, quote and finding, with the text each holds."""

    def __init__(self) -> None:
        super().__init__(convert_charrefs=True)
        self.open: list[tuple[str, dict]] = []
        self.found: list[tuple[str | None, str]] = []
        self.warnings: list[str] = []          # the text of each element marked data-warning
        self.names: list[list[str]] = []       # [key, text] of each element marked data-name
        self.quotes: list[list[str]] = []      # [key, text] of each element marked data-quote
        self.findings: list[str] = []          # the key of each element marked data-finding

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        self.open.append((tag, attrs))
        if "data-warning" in attrs:
            self.warnings.append("")
        if "data-name" in attrs:
            self.names.append([attrs["data-name"], ""])
        if "data-quote" in attrs:
            self.quotes.append([attrs["data-quote"], ""])
        if "data-finding" in attrs:
            self.findings.append(attrs["data-finding"])

    def handle_endtag(self, tag):
        for i in range(len(self.open) - 1, -1, -1):
            if self.open[i][0] == tag:
                del self.open[i:]
                return

    def _inside(self, attribute: str) -> bool:
        return any(attribute in attrs for _, attrs in self.open)

    def handle_data(self, data):
        if self._inside("data-warning"):
            self.warnings[-1] += data          # the model's own words, checked as a whole
            return
        if self._inside("data-quote"):
            self.quotes[-1][1] += data         # the study's words, checked against it as a whole
            return
        if self._inside("data-name"):
            self.names[-1][1] += data          # the core's name, checked as a whole
            return
        if any(tag in NOT_READ for tag, _ in self.open):
            return
        key = next((attrs["data-key"] for _, attrs in reversed(self.open) if "data-key" in attrs), None)
        self.found += [(key, match.group()) for match in NUMBER.finditer(data)]


def squeeze(text: str) -> str:
    return re.sub(r"\s+", " ", text).strip()


def check(page: str, values: Values, findings: dict[str, str], study: str, quotes: set[str]) -> int:
    """Stop the build unless every number on the page is a value the core gave, at the digits shown; every name reads as
    the core gave it; every quote stands word for word in the study; and every finding the core gave (`findings`, by key)
    is on the page, and no other. Returns how many numbers it read."""
    reader = _Numbers()
    reader.feed(page)
    reader.close()
    wrong = []
    wrong += [f"the page shows a warning the model never gave: {text.strip()!r}" for text in reader.warnings]
    for key, text in reader.found:
        if key is None:
            wrong.append(f"{text!r} stands on the page with nothing tying it to the core")
        elif key not in values:
            wrong.append(f"{text!r} names {key}, which the core never gave")
        else:
            shown = float(text.replace(",", "").replace("−", "-"))
            value = values.get(key)
            if abs(shown - value) > 0.5 * 10 ** -len(text.partition(".")[2]) + 1e-9 * max(1, abs(value)):
                wrong.append(f"{text!r} stands for {key}, and the core gives {value!r}")
    for key, text in reader.names:
        try:
            if text != values.named(key):
                wrong.append(f"the name {text!r} stands for {key}, and the core gives {values.named(key)!r}")
        except BuildError as error:
            wrong.append(str(error))
    told = squeeze(plain_md(study))
    for key, text in reader.quotes:
        if squeeze(text) not in told:
            wrong.append(f"the quote {key} is not the study's words: {squeeze(text)[:80]!r}")
    wrong += [f"the study's {key} is not quoted on the page" for key in sorted(quotes - {k for k, _ in reader.quotes})]
    shown_findings = set(reader.findings)
    wrong += [f"the core gave the finding {key} ({findings[key]}), and the page does not show it"
              for key in sorted(set(findings) - shown_findings)]
    wrong += [f"the page shows a finding the core never gave: {key}" for key in sorted(shown_findings - set(findings))]
    if not reader.found:
        wrong.append("the page shows no number, so nothing was checked")
    if wrong:
        raise BuildError("the page does not match the core:\n  " + "\n  ".join(wrong))
    return len(reader.found)


# ---- the study's words ---------------------------------------------------------------------

def plain_md(md: str) -> str:
    """The study's markdown as read: no code marks, no emphasis marks."""
    return md.replace("`", "").replace("**", "").replace("*", "")


def md_html(md: str) -> str:
    out = html.escape(md, quote=False)
    out = re.sub(r"`([^`]+)`", r"<code>\1</code>", out)
    out = re.sub(r"\*\*([^*]+)\*\*", r"<strong>\1</strong>", out)
    out = re.sub(r"\*([^*]+)\*", r"<em>\1</em>", out)
    return out


def study_questions(study: str) -> list[dict]:
    """Part 4 of the stage 2 comment: each question and its options, A, B and C, as the comment gives them."""
    lines = study.splitlines()
    try:
        start = next(i for i, line in enumerate(lines) if line.startswith("**4 · For the owner**"))
        end = next(i for i, line in enumerate(lines) if line.startswith("**Already settled"))
    except StopIteration:
        raise BuildError("the study has no part 4") from None
    questions = []
    for line in lines[start + 1:end]:
        m = re.match(r"^(\d)\. \*\*(.+)\*\*\s*$", line)
        if m:
            questions.append({"q": "Q" + m.group(1), "md": m.group(2), "options": {}})
            continue
        m = re.match(r"^\s+- \*\*([ABC])( \(recommended\))?:\*\* (.*)$", line)
        if m and questions:
            questions[-1]["options"][m.group(1)] = {"recommended": bool(m.group(2)), "md": m.group(3),
                                                   "head": f"**{m.group(1)}{m.group(2) or ''}:**"}
    if [q["q"] for q in questions] != ["Q1", "Q2", "Q3"] or any(sorted(q["options"]) != ["A", "B", "C"] for q in questions):
        raise BuildError("part 4 of the study does not hold three questions of three options each")
    for q in questions:
        if [o for o in q["options"] if q["options"][o]["recommended"]] != ["A"]:
            raise BuildError(f"{q['q']}: the study recommends another option than A")
    return questions


def reason_of(md: str) -> str:
    """The reason the study gives for an option: the words after *Reason:*."""
    return plain_md(md.partition("*Reason:*")[2]).strip()


# ---- the options -------------------------------------------------------------------------

@dataclass
class Option:
    q: str                    # its question, Q1 to Q3
    letter: str               # its section's id on the page, and what the question points at
    title: str                # what the option is
    quote: str                # the study's words for it, with its reason and its sources, as markdown
    head: str                 # the study's own head of the option, as markdown (**A (recommended):**)
    outcome: str              # what the output becomes, with its own numbers through `show`
    recommended: bool = False
    reason: str = ""          # why it is recommended, as the study gives it


def plain(fragment: str) -> str:
    return html.unescape(re.sub(r"<[^>]*>", "", fragment)).strip()


def check_options(q: str, options: list[Option]) -> None:
    letters = [o.letter for o in options]
    if not options or len(set(letters)) != len(letters):
        raise BuildError(f"{q}: each option needs a letter of its own: {letters}")
    if sum(o.recommended for o in options) != 1 or not options[0].recommended:
        raise BuildError(f"{q}: exactly one option is recommended, and it comes first")
    if not options[0].reason:
        raise BuildError(f"{q}: the recommended option carries its reason")
    for o in options:
        # A key that belongs to an option is named for it. Written on another option's card, it would show that
        # option's numbers there and still pass the check.
        for part in (o.title, o.outcome):
            for key in re.findall(r'data-key="([^"]*)"', part):
                owner = key.split(".")
                if owner[0] == q and len(owner) > 1 and owner[1] in letters and owner[1] != o.letter:
                    raise BuildError(f"{q} option {o.letter} shows {key}, which is option {owner[1]}'s")
        if f'data-key="{q}.{o.letter}.' not in o.outcome:
            raise BuildError(f"{q} option {o.letter} does not say with a number of its own, a key named "
                             f"{q}.{o.letter}.<name>, what the output becomes")


def card(o: Option) -> str:
    badge = f'<p class="badge">{WORDS["recommended"]}</p>' if o.recommended else ""
    return (f'<article class="option{" recommended" if o.recommended else ""}" id="{o.q}-{o.letter}">'
            f'{badge}<h3>{o.letter} · {o.title}</h3>'
            f'<blockquote data-quote="{o.q}.{o.letter}">{md_html(o.head)} {md_html(o.quote)}</blockquote>'
            f'<p class="outcome">{o.outcome}</p></article>')


def for_the_question(q: str, title: str, options: list[Option]) -> dict:
    def described(o: Option) -> str:
        why = f" {o.reason}" if o.recommended else ""
        return f"{plain(o.outcome)}{why} {WORDS['section'].format(q=q, letter=o.letter)}"

    return {"question": f"{q}: {plain(title)}", "options": [
        {"label": f"{o.letter} · {plain(o.title)}" + (f" ({WORDS['recommended']})" if o.recommended else ""),
         "description": described(o)}
        for o in options]}


# ---- the tables, drawn plainly -----------------------------------------------------------
#
# A table of the window drawn as an SVG, so the layout check measures every label in it. Its look is #1377's study,
# not this page's: rules, a header band, and From and To in italics as the window shows them today (#986).

PAD, ROW, HEAD = 8.0, 22.0, 64.0


def text_width(text: str, size: float = 12.0, bold: bool = False) -> float:
    """A generous estimate of a label's width in Segoe UI, so a column is never narrower than its text; the layout
    check measures the real boxes."""
    width = 0.0
    for ch in text:
        if ch.isdigit():
            width += 0.60
        elif ch.isupper():
            width += 0.70
        elif ch.islower():
            width += 0.57
        elif ch == " ":
            width += 0.30
        elif ch in "()[],.:;'’":
            width += 0.36
        else:
            width += 0.64
    return width * size * (1.08 if bold else 1.0)


@dataclass
class Col:
    head: str                                   # the header's words, as the window has them
    cells: list = field(default_factory=list)   # each row's text: html with its numbers and names keyed
    unit: str = ""
    align: str = "end"                          # end for a number, start for text
    style: str = ""                             # derived (italic, as the window shows From and To), none
    dots: list | None = None                    # each row's dot, ok or bad, as concept v26 draws its badge


@dataclass
class Group:
    title: str
    cols: list


def svg_table(label: str, groups: list[Group], rows: int) -> str:
    widths = []
    for g in groups:
        ws = []
        for c in g.cols:
            cells = [text_width(plain(x)) + (14 if c.dots and c.dots[i] else 0) for i, x in enumerate(c.cells) if x]
            ws.append(max([text_width(c.head, bold=True), text_width(c.unit, 11.0)] + cells) + 2 * PAD)
        need = text_width(plain(g.title), bold=True) + 2 * PAD
        if sum(ws) < need:
            ws[-1] += need - sum(ws)
        widths.append(ws)
    width = sum(sum(ws) for ws in widths) + 1
    height = HEAD + ROW * rows + 1
    out = [f'<svg viewBox="0 0 {width:.0f} {height:.0f}" width="{width:.0f}" height="{height:.0f}" role="img" '
           f'aria-label="{html.escape(label)}">',
           f'<rect class="frame" x="0.5" y="0.5" width="{width - 1:.1f}" height="{height - 1:.1f}"/>',
           f'<rect class="head" x="1" y="1" width="{width - 2:.1f}" height="{HEAD - 1:.1f}"/>']
    x = 0.5
    for gi, (g, ws) in enumerate(zip(groups, widths)):
        g_left = x
        if gi:
            out.append(f'<line class="split" x1="{x:.1f}" y1="0" x2="{x:.1f}" y2="{height:.0f}"/>')
        if g.title:
            out.append(f'<text class="grp" x="{g_left + sum(ws) / 2:.1f}" y="16" text-anchor="middle">{g.title}</text>')
            out.append(f'<line class="rule" x1="{g_left + 4:.1f}" y1="22" x2="{g_left + sum(ws) - 4:.1f}" y2="22"/>')
        for ci, (c, w) in enumerate(zip(g.cols, ws)):
            if ci:
                out.append(f'<line class="rule" x1="{x:.1f}" y1="24" x2="{x:.1f}" y2="{height:.0f}"/>')
            end = c.align == "end"
            tx, anchor = (x + w - PAD, "end") if end else (x + PAD, "start")
            head_class = "th none" if c.style == "none" else "th"
            out.append(f'<text class="{head_class}" x="{tx:.1f}" y="40" text-anchor="{anchor}">{html.escape(c.head)}</text>')
            if c.unit:
                out.append(f'<text class="unit" x="{tx:.1f}" y="56" text-anchor="{anchor}">{html.escape(c.unit)}</text>')
            for r, cell in enumerate(c.cells):
                if not cell:
                    continue
                base = HEAD + ROW * r + 16
                cx = tx
                if c.dots and c.dots[r]:
                    out.append(f'<circle class="dot-{c.dots[r]}" cx="{x + PAD + 4:.1f}" cy="{base - 4:.1f}" r="4"/>')
                    cx = x + PAD + 14
                klass = f' class="{c.style}"' if c.style in ("derived", "none") else ""
                out.append(f'<text{klass} x="{cx:.1f}" y="{base:.1f}" text-anchor="{anchor}">{cell}</text>')
            x += w
    out.append(f'<line class="rule" x1="0" y1="{HEAD:.0f}" x2="{width:.0f}" y2="{HEAD:.0f}"/>')
    for r in range(1, rows):
        y = HEAD + ROW * r
        out.append(f'<line class="rule" x1="0" y1="{y:.0f}" x2="{width:.0f}" y2="{y:.0f}"/>')
    out.append("</svg>")
    return "".join(out)


# ---- QUESTION: the decision at hand ------------------------------------------------------

LANG, DIR = "en", "ltr"
WORDS = {
    "recommended": "Recommended",
    "section": "Section {q} · {letter} of the page.",
}
TABLES = {"L": "LongitudinalZones", "S": "SpiralZones", "R": "RingZones"}
KG_DIGITS = 1        # the sheet's mass format, 0.0 (BbsMasses.cs:56-57)


def inputs(dump: dict, v: Values) -> dict:
    """The typed rows the core was given, by table and by type and No., each value put under `in.`."""
    typed = {}
    for short, table in (("T", "PileTypes"),) + tuple(TABLES.items()):
        t = dump["inputs"][table]
        heads = t["headers"]
        for row in t["rows"]:
            cells = dict(zip(heads, row))
            mark = cells["Type"]
            key = f"in.{short}.{mark}" + (f".{cells['No.']:g}" if short != "T" else "")
            v.name(key + ".type", mark)
            for head, value in cells.items():
                if isinstance(value, (int, float)) and not isinstance(value, bool):
                    v.put(f"{key}.{head}", value)
            typed[key] = cells
    settings = dict(zip(dump["inputs"]["Settings"]["headers"], dump["inputs"]["Settings"]["rows"][0]))
    v.put("in.settings.Cover", settings["Cover"])
    return typed


def question(dump: dict, study: list[dict], v: Values):
    """The page's title, its lead, and each question with its drawing, its notes and its options."""
    typed = inputs(dump, v)
    types = dump["types"]
    marks = [t["mark"] for t in types]
    v.put("core.types", len(types))
    v.put("core.minClear", dump["minClearSpacing"])
    for t in types:
        m = t["mark"]
        v.name(f"core.{m}", m)
        v.put(f"core.{m}.piles", t["piles"])
        v.put(f"core.{m}.inner", t["spiralInsideDiameter"])
        if t["blocked"]:
            raise BuildError(f"{m} is stopped ({t['blocked']}): this page draws no stopped type")
        for kind in ("longitudinal", "spiral", "rings"):
            for z in t[kind]:
                k = f"core.{m}.{kind[0].upper()}{z['no']:g}"
                for name in ("no", "from", "to", "windowFrom", "windowTo", "clear", "turns", "spiralLength", "bars",
                             "lastBar", "rings"):
                    if z.get(name) is not None:
                        v.put(f"{k}.{name}", z[name])
                for i, bar in enumerate(z.get("barList", []) + z.get("cuts", [])):
                    v.name(f"{k}.bar{i}.mark", bar["mark"])
                    v.put(f"{k}.bar{i}.length", bar["length"])
                    v.put(f"{k}.bar{i}.perPile", bar["perPile"])
                    if bar["c"] is not None:
                        v.put(f"{k}.bar{i}.c", bar["c"])
    if any(z["windowFrom"] != z["from"] or z["windowTo"] != z["to"]
           for t in types for kind in ("longitudinal", "spiral", "rings") for z in t[kind]):
        raise BuildError("the window's From and To differ from the core's")

    sections = []
    findings = {}
    for i, issue in enumerate(dump["issues"]):
        findings[f"issue.{i}"] = f"{issue['rule']} {issue['severity']} {issue['data']}"
    sections.append(q1(dump, study[0], v))
    sections.append(q2(dump, study[1], v))
    sections.append(q3(dump, study[2], v, findings))

    title = "RebarX's results on its input pages: three questions"
    changed = dump["changes"]
    change = (f"No input was changed: {v.show_name('core.P2')}'s findings give the third question a finding to show."
              if not changed else
              " ".join(f"{c['type']}'s {c['column']} raised from {c['from']:g} to {c['to']:g} to show a finding."
                       for c in changed))
    if changed:
        raise BuildError("an input was changed: tie its numbers before showing them")
    lead = (
        '<p class="lead">Every number below is RebarX\'s core\'s, printed from <code>dump.json</code> by '
        '<code>build.py</code> and asserted against it; the typed values are the core\'s inputs. Xadd-in has no '
        'mbi-ask profile, so this page names the model it was built from.</p>'
        '<ul class="lead">'
        '<li><strong>Model:</strong> RebarX\'s core at main <code>c46d264a</code> plus <code>probe.patch</code> '
        '(<code>PileScheduleProbe</code>, called where the core keeps three values local: '
        '<cite>PileScheduleBuilder.cs:873, 1156-1157</cite>), run as the window runs it '
        '(<cite>RebarXDrawingTab.ReadOf, RebarXDrawingTab.cs:178-186</cite>) by the throwaway test '
        '<code>DumpResults.cs</code>; the sheet\'s masses by the sheet\'s own code '
        '(<cite>BbsSchedule.Of, BbsMasses.Of</cite>).</li>'
        '<li><strong>Inputs:</strong> the gallery\'s samples, typed in the test from '
        '<cite>tools/gallery/TableEditorSamples.cs:35-71, 145-150</cite> and '
        '<cite>tools/gallery/RebarXScenarios.cs:172-185</cite>, read through the platform\'s own read path. '
        f'{change}</li>'
        '<li><strong>Study:</strong> <cite>#1378, the stage 3 comment (the questions, corrected by the core’s numbers), part 4</cite>. '
        'Each option below is the comment\'s own text, with its reason and its sources.</li>'
        '</ul>'
        '<p class="lead">The tables are drawn plainly. Their look is <cite>#1377</cite>\'s study, not this '
        'page\'s: the italics, the alignment, where the unit goes (the units row here stands for the description '
        'line), and the thousands separators (<cite>#1395</cite>).</p>')
    return title, lead, sections, findings


def zone_table(dump, v, m, kind, groups_of, label):
    """One zone table of type `m` as the Cage page shows it: Type, No., Length, then From and To worked out
    (RebarXDerived.ZoneSpans), then its two typed columns, then each option's result columns."""
    t = next(t for t in dump["types"] if t["mark"] == m)
    zones = t[kind]
    short = kind[0].upper()
    second = {"L": ("Count", "Bar"), "S": ("Bar", "Pitch"), "R": ("Bar", "Spacing")}[short]
    units = {"Count": "", "Bar": "mm", "Pitch": "mm", "Spacing": "mm"}

    def typed(z, head):
        return v.show(f"in.{short}.{m}.{z['no']:g}.{head}", 0, "tspan")

    def core(z, name, digits=0):
        return v.show(f"core.{m}.{short}{z['no']:g}.{name}", digits, "tspan")

    cols = [Col("Type", [v.show_name(f"in.{short}.{m}.{z['no']:g}.type", "tspan") for z in zones], align="start"),
            Col("No.", [typed(z, "No.") for z in zones]),
            Col("Length", [typed(z, "Length") for z in zones], unit="mm"),
            Col("From", [core(z, "windowFrom") for z in zones], unit="mm", style="derived"),
            Col("To", [core(z, "windowTo") for z in zones], unit="mm", style="derived")]
    cols += [Col(h, [typed(z, h) for z in zones], unit=units[h]) for h in second]
    groups = [Group("As the Cage page shows it today", cols)] + groups_of(zones)
    return svg_table(label, groups, len(zones))


def q1(dump, q, v):
    """Q1: which results the Cage page's zone tables show, drawn for P1, the type the Cage page has chosen."""
    m = "P1"
    t = next(t for t in dump["types"] if t["mark"] == m)
    columns = {"A": ["Clear spacing", "Turns", "Spiral length", "Bars", "Rings", "Cut length"],
               "B": ["Bars", "Rings", "Cut length"], "C": []}
    for letter, cols in columns.items():
        v.put(f"Q1.{letter}.columns", len(cols))     # what the option sets: the result columns it adds

    def key(letter, kind, z, name):
        """An option's copy of a core value, so its column and its card each name their option."""
        k = f"Q1.{letter}.{m}.{kind}{z['no']:g}.{name}"
        v.put(k, v.get(f"core.{m}.{kind}{z['no']:g}.{name}"))
        return k

    def cell(letter, kind, z, name, digits=0, tag="tspan"):
        return v.show(key(letter, kind, z, name), digits, tag)

    def bars(letter, z, tag="tspan"):
        return f"{cell(letter, 'S', z, 'bars', 0, tag)} (last {cell(letter, 'S', z, 'lastBar', 0, tag)})"

    def cuts(letter, z, tag="tspan"):
        n = len(z["cuts"])
        return ", ".join(cell(letter, "R", z, f"bar{i}.length", 0, tag) for i in range(n))

    def none(n):
        return [Col("none", [""] * n, align="start", style="none")]

    def l_groups(zones):
        return [Group("A · recommended", [Col("Clear spacing", [cell("A", "L", z, "clear") for z in zones], unit="mm")]),
                Group("B", none(len(zones))), Group("C", none(len(zones)))]

    def s_groups(zones):
        return [Group("A · recommended", [Col("Turns", [cell("A", "S", z, "turns", 1) for z in zones]),
                                          Col("Spiral length", [cell("A", "S", z, "spiralLength") for z in zones], unit="mm"),
                                          Col("Bars", [bars("A", z) for z in zones], unit="last bar in mm")]),
                Group("B", [Col("Bars", [bars("B", z) for z in zones], unit="last bar in mm")]),
                Group("C", none(len(zones)))]

    def r_groups(zones):
        return [Group("A · recommended", [Col("Rings", [cell("A", "R", z, "rings") for z in zones]),
                                          Col("Cut length", [cuts("A", z) for z in zones], unit="mm")]),
                Group("B", [Col("Rings", [cell("B", "R", z, "rings") for z in zones]),
                            Col("Cut length", [cuts("B", z) for z in zones], unit="mm")]),
                Group("C", none(len(zones)))]

    drawing = "".join([
        "<figure><figcaption>Longitudinal</figcaption>",
        zone_table(dump, v, m, "longitudinal", l_groups, "Q1 longitudinal zones"),
        "</figure><figure><figcaption>Spiral</figcaption>",
        zone_table(dump, v, m, "spiral", s_groups, "Q1 spiral zones"),
        "</figure><figure><figcaption>Rings</figcaption>",
        zone_table(dump, v, m, "rings", r_groups, "Q1 ring zones"),
        "</figure>"])

    s1, s2 = t["spiral"][0], t["spiral"][1]
    smallest = min(((x["mark"], z) for x in dump["types"] for z in x["longitudinal"]), key=lambda mz: mz[1]["clear"])
    if smallest[1]["clear"] < dump["minClearSpacing"]:
        raise BuildError("a sample zone is under the minimum clear spacing: the note on B and C no longer holds")
    sm, sz = smallest
    first = s1["barList"]
    notes = (
        '<ul class="note">'
        f'<li><strong>Turns:</strong> the core counts the spiral\'s end turns in its zones '
        f'(<cite>PileScheduleBuilder.cs:1147, 1156</cite>). No. {v.show(f"core.{m}.S1.no")} runs '
        f'{v.show(f"in.S.{m}.1.Length")} mm at a pitch of {v.show(f"in.S.{m}.1.Pitch")} mm and gets '
        f'{v.show(f"core.{m}.S1.turns", 1)} turns; No. {v.show(f"core.{m}.S2.no")} runs {v.show(f"in.S.{m}.2.Length")} mm '
        f'at {v.show(f"in.S.{m}.2.Pitch")} mm and gets {v.show(f"core.{m}.S2.turns", 1)}. Concept <cite>v26</cite> '
        f'counts a zone\'s length over its pitch alone (<cite>v26.html:288</cite>), so its turns are fewer.</li>'
        f'<li><strong>Clear spacing:</strong> the core measures it on the chord between neighbouring bars, on the '
        f'circle of the spiral\'s inside diameter less the bar (<cite>PileScheduleBuilder.cs:873</cite>); '
        f'{v.show_name(f"core.{m}")}\'s inside diameter is {v.show(f"core.{m}.inner")} mm. Concept <cite>v26</cite> '
        f'measures it along the arc (<cite>v26.html:284</cite>), so its spacing is larger.</li>'
        f'<li><strong>Under B and C, no clear spacing reaches the window.</strong> <code>S-01</code> keeps one only in its '
        f'finding, when it is under Settings\' minimum, {v.show("core.minClear")} mm '
        f'(<cite>PileScheduleBuilder.cs:874-879</cite>). No sample zone is under it: the smallest is '
        f'{v.show_name(f"core.{sm}")}\'s No. {v.show(f"core.{sm}.L{sz["no"]:g}.no")}, '
        f'{v.show(f"core.{sm}.L{sz["no"]:g}.clear")} mm.</li>'
        f'<li><strong>The sheet\'s column C is not a zone\'s turns</strong> (<cite>BbsSchedule.cs:90</cite>). '
        f'Column C gives each spiral bar\'s own turns, its laps included: in No. {v.show(f"core.{m}.S1.no")}, '
        f'{v.show_name(f"core.{m}.S1.bar0.mark")} is {v.show(f"core.{m}.S1.bar0.perPile")} bars of '
        f'{v.show(f"core.{m}.S1.bar0.c", 2)} turns and {v.show_name(f"core.{m}.S1.bar1.mark")} '
        f'{v.show(f"core.{m}.S1.bar1.perPile")} bar of {v.show(f"core.{m}.S1.bar1.c", 2)}, where the zone has '
        f'{v.show(f"core.{m}.S1.turns", 1)} turns.</li>'
        '</ul>')
    if len(first) != 2:
        raise BuildError("P1's first spiral zone no longer has two bar marks: rewrite the note on column C")

    def outcome(letter):
        if letter == "C":
            return f'{v.show("Q1.C.columns")} result columns on Cage: its three tables stay as they are today.'
        if letter == "B":
            return (f'{v.show("Q1.B.columns")} result columns. For {v.show_name(f"core.{m}")}: bars '
                    f'{bars("B", s1, "span")} and {bars("B", s2, "span")}; {cell("B", "R", t["rings"][0], "rings", 0, "span")} '
                    f'rings cut to {cuts("B", t["rings"][0], "span")} mm. No clear spacing, turns or spiral length.')
        l1, l2 = t["longitudinal"]
        return (f'{v.show("Q1.A.columns")} result columns. For {v.show_name(f"core.{m}")}: clear spacing '
                f'{cell("A", "L", l1, "clear", 0, "span")} and {cell("A", "L", l2, "clear", 0, "span")} mm; turns '
                f'{cell("A", "S", s1, "turns", 1, "span")} and {cell("A", "S", s2, "turns", 1, "span")}; spiral length '
                f'{cell("A", "S", s1, "spiralLength", 0, "span")} and {cell("A", "S", s2, "spiralLength", 0, "span")} mm; '
                f'bars {bars("A", s1, "span")} and {bars("A", s2, "span")}; {cell("A", "R", t["rings"][0], "rings", 0, "span")} '
                f'rings cut to {cuts("A", t["rings"][0], "span")} mm.')

    titles = {"A": "Six results", "B": "The three the core gives today", "C": "None"}
    return section(q, drawing, notes, outcome, titles,
                   f'Drawn for {v.show_name(f"core.{m}")}, the type chosen on the Cage page, which shows its zones '
                   f'alone (<cite>RebarXContent.cs:531-534</cite>). From and To are worked out as the window works them '
                   f'out (<cite>RebarXDerived.ZoneSpans</cite>). Each option\'s result columns follow the typed ones, '
                   f'side by side as A, B and C.', v)


def type_cols(dump, v, prefix):
    """Pile types as the window shows them: a blank Cover shows Settings' Cover, and a blank Pile count the type's
    rows in Piles, both in italics (RebarXDerived.TypeFallbacks)."""
    types = dump["types"]
    rows = [v.show_name(f"in.T.{t['mark']}.type", "tspan") for t in types]

    def typed_or(t, head, fallback):
        k = f"in.T.{t['mark']}.{head}"
        return (v.show(k, 0, "tspan"), "") if k in v else (v.show(fallback, 0, "tspan"), "derived")

    covers = [typed_or(t, "Cover", "in.settings.Cover") for t in types]
    counts = [typed_or(t, "Pile count", f"core.{t['mark']}.piles") for t in types]
    cols = [Col("Type", rows, align="start"),
            Col("Diameter", [v.show(f"in.T.{t['mark']}.Diameter", 0, "tspan") for t in types], unit="mm"),
            Col("Cover", [c for c, _ in covers], unit="mm"),
            Col("Cage length", [v.show(f"in.T.{t['mark']}.Cage length", 0, "tspan") for t in types], unit="mm"),
            Col("Pile count", [c for c, _ in counts])]
    # The italic fallbacks are drawn as one column each: a cell typed or worked out, as the window draws it.
    return cols, covers, counts


def q2(dump, q, v):
    """Q2: the words and the units of the masses, on Pile types; and the spiral length's, on Cage."""
    types = dump["types"]
    marks = [t["mark"] for t in types]
    for t in types:
        m = t["mark"]
        v.put(f"core.{m}.massPerPile", t["sheet"]["massPerPile"])
        v.put(f"core.{m}.mass", t["sheet"]["mass"])
        for letter in "ABC":
            v.put(f"Q2.{letter}.{m}.perPile", t["sheet"]["massPerPile"])
        v.put(f"Q2.A.{m}.mass", t["sheet"]["mass"])
        v.put(f"Q2.C.{m}.mass", t["sheet"]["mass"])
        v.put(f"Q2.B.{m}.tonnes", t["sheet"]["mass"] / 1000)     # v26's unit: the same mass, in t
    p1 = next(t for t in types if t["mark"] == "P1")
    for z in p1["spiral"]:
        v.put(f"Q2.A.P1.S{z['no']:g}.mm", z["spiralLength"])
        v.put(f"Q2.B.P1.S{z['no']:g}.m", z["spiralLength"] / 1000)  # v26's unit: the same length, in m

    cols, covers, counts = type_cols(dump, v, "Q2")
    cols = [Col(c.head, c.cells, unit=c.unit, align=c.align) for c in cols]
    _italics(cols, covers, counts)

    def masses(letter, per, total, unit_per, unit_total, total_key, digits):
        return Group("A · recommended" if letter == "A" else letter,
                     [Col(per, [v.show(f"Q2.{letter}.{m}.perPile", KG_DIGITS, "tspan") for m in marks], unit=unit_per),
                      Col(total, [v.show(f"Q2.{letter}.{m}.{total_key}", digits, "tspan") for m in marks], unit=unit_total)])

    groups = [Group("As the Pile types page shows it today", cols),
              masses("A", "Mass per pile", "Mass", "kg", "kg", "mass", KG_DIGITS),
              masses("B", "Steel per pile (kg)", "Total (t)", "", "", "tonnes", 2),
              masses("C", "Steel per pile", "Steel", "kg", "kg", "mass", KG_DIGITS)]
    drawing = "<figure><figcaption>Pile types</figcaption>" + svg_table("Q2 pile types", groups, len(types)) + "</figure>"

    p3 = next(t for t in types if t["mark"] == "P3")
    notes = (
        '<ul class="note">'
        f'<li>{v.show_name("core.P3")} has {v.show("core.P3.piles")} pile, yet its Mass is '
        f'{v.show("core.P3.mass", KG_DIGITS)} kg and its Mass per pile {v.show("core.P3.massPerPile", KG_DIGITS)} kg: '
        f'the sheet adds its bars\' printed masses for Mass (<cite>BbsMasses.cs:107</cite>) and rounds Mass per pile '
        f'once (<cite>BbsMasses.cs:111</cite>, <cite>BbsSchedule.cs:159</cite>). Every option shows these two numbers; '
        f'B shows the second in t.</li>'
        '<li>B\'s t and m are the same numbers as A\'s kg and mm, converted on this page.</li>'
        '</ul>')
    if p3["piles"] != 1 or p3["sheet"]["mass"] == p3["sheet"]["massPerPile"]:
        raise BuildError("P3's masses no longer differ: rewrite the note on them")

    def outcome(letter):
        per = ", ".join(f'{v.show_name(f"core.{m}")} {v.show(f"Q2.{letter}.{m}.perPile", KG_DIGITS)}' for m in marks)
        if letter == "B":
            total = ", ".join(f'{v.show(f"Q2.B.{m}.tonnes", 2)}' for m in marks)
            return (f'“Steel per pile (kg)”: {per}. “Total (t)”: {total}. On Cage, the spiral\'s “Length (m)” of '
                    f'{v.show_name("core.P1")}\'s zones: {v.show("Q2.B.P1.S1.m", 2)} and {v.show("Q2.B.P1.S2.m", 2)}.')
        total = ", ".join(f'{v.show(f"Q2.{letter}.{m}.mass", KG_DIGITS)}' for m in marks)
        if letter == "C":
            return f'“Steel per pile”: {per} kg. “Steel”: {total} kg, the sheet\'s own masses under v26\'s noun.'.replace(
                "v26", "<cite>v26</cite>")
        return (f'“Mass per pile”: {per} kg. “Mass”: {total} kg, as the sheet prints them. On Cage, the spiral\'s '
                f'“Spiral length” of {v.show_name("core.P1")}\'s zones: {v.show("Q2.A.P1.S1.mm")} and '
                f'{v.show("Q2.A.P1.S2.mm")} mm.')

    titles = {"A": "The sheet's words and kg", "B": "<cite>v26</cite>'s words, with t and m",
              "C": "<cite>v26</cite>'s noun with kg"}
    return section(q, drawing, notes, outcome, titles,
                   'The Pile types table with every sample type, its result columns after Pile count, in the sheet\'s '
                   'order (<cite>RebarXTables.cs:200-209</cite>, <cite>BbsMasses.cs:54-60</cite>), in each option\'s '
                   'words and units. A blank Cover and a blank Pile count show in italics what the core takes for them.', v)


def _italics(cols, covers, counts):
    """Marks the Cover and Pile count cells the window shows in italics: drawn as a derived column cell by cell."""
    for col, styles in ((cols[2], [s for _, s in covers]), (cols[4], [s for _, s in counts])):
        col.cells = [f'<tspan font-style="italic">{c}</tspan>' if s else c for c, s in zip(col.cells, styles)]


def q3(dump, q, v, findings):
    """Q3: what a type's Checks cell says."""
    types = dump["types"]
    marks = [t["mark"] for t in types]
    severities = ("Error", "Warning", "Info")
    words = {"Error": ("error", "errors"), "Warning": ("warning", "warnings"), "Info": ("info", "info")}
    a_cells, b_cells, b_dots, c_cells = [], [], [], []
    for t in types:
        m = t["mark"]
        found = t["findings"]
        counts = {s: sum(1 for f in found if f["severity"] == s) for s in severities}
        parts = []
        for s in severities:
            if counts[s]:
                v.put(f"Q3.A.{m}.{s}", counts[s])
                parts.append(f'{v.show(f"Q3.A.{m}.{s}", 0, "tspan")} {words[s][counts[s] != 1]}')
        a_cells.append(", ".join(parts))
        # v26's badge: "OK", or the count of its checks with one word, "error" (v26.html:327).
        if found:
            v.put(f"Q3.B.{m}.count", len(found))
            b_cells.append(f'{v.show(f"Q3.B.{m}.count", 0, "tspan")} error')
            b_dots.append("bad")
        else:
            b_cells.append("OK")
            b_dots.append("ok")
        # The rule ids, each once, in the order of the core's issues, as the sheet joins them (BbsMasses.cs:125-131).
        ids = list(dict.fromkeys(f["rule"] for f in found))
        for i, rule in enumerate(ids):
            v.name(f"Q3.C.{m}.rule{i}", rule)
        c_cells.append(", ".join(v.show_name(f"Q3.C.{m}.rule{i}", "tspan") for i in range(len(ids))))
        v.put(f"Q3.C.{m}.ids", len(ids))
    if not any(t["findings"] for t in types):
        raise BuildError("no sample type has a finding, so the third question has nothing to show")

    cols, covers, counts = type_cols(dump, v, "Q3")
    _italics(cols, covers, counts)
    groups = [Group("As the Pile types page shows it today", cols),
              Group("A · recommended", [Col("Checks", a_cells, align="start")]),
              Group("B", [Col("Checks", b_cells, align="start", dots=b_dots)]),
              Group("C", [Col("Checks", c_cells, align="start")])]
    drawing = "<figure><figcaption>Pile types</figcaption>" + svg_table("Q3 pile types", groups, len(types)) + "</figure>"

    # Every finding the core gave, each in its own element, with its data as the core gave it.
    items = []
    for i, issue in enumerate(dump["issues"]):
        k = f"issue.{i}"
        v.name(f"{k}.rule", issue["rule"])
        v.name(f"{k}.severity", issue["severity"])
        data = []
        for name, value in issue["data"].items():
            try:
                number = float(value)
            except ValueError:
                v.name(f"{k}.{name}", value)
                data.append(f"<code>{html.escape(name)}</code> {v.show_name(f'{k}.{name}')}")
                continue
            v.put(f"{k}.{name}", number)
            data.append(f"<code>{html.escape(name)}</code> {v.show(f'{k}.{name}', len(value.partition('.')[2]))}")
        blocks = f" · stops {', '.join(issue['blocks'])}" if issue["blocks"] else ""
        items.append(f'<li class="finding" data-finding="{k}">{v.show_name(f"{k}.rule")} · '
                     f'{v.show_name(f"{k}.severity")} · {" · ".join(data)}{html.escape(blocks)}</li>')
    for t in types:
        for f in t["findings"]:
            if f not in dump["issues"]:
                raise BuildError(f"{t['mark']}'s finding {f['rule']} is not among the core's issues")
    notes = (
        '<p class="note">The core\'s findings on the samples, all of them, with their data as the core gives it; each '
        'belongs to the type its <code>type</code> names, or to the types its Errors stop '
        '(<cite>BbsSchedule.cs:161-168</cite> picks a type\'s Errors the same way). Their words are <cite>#870</cite>\'s '
        'Issues tab\'s.</p>'
        f'<ul class="note">{"".join(items)}</ul>'
        '<ul class="note">'
        '<li><strong>B:</strong> concept <cite>v26</cite>\'s badge says “OK”, or its checks\' count with one word, '
        '“error” (<cite>v26.html:327</cite>). It has no word for a warning, so '
        f'{v.show_name("core.P2")}\'s warnings read “{v.show("Q3.B.P2.count")} error”.</li>'
        '<li><strong>C:</strong> the sheet\'s Not calculated column holds the ids of the Errors that stop a type '
        '(<cite>BbsSchedule.cs:127, 161-168</cite>); on the samples it is empty for all '
        f'{v.show("core.types")} types. C\'s cell would show ids of warnings, which the sheet never prints.</li>'
        '</ul>')

    def outcome(letter):
        rest = [m for m in marks if not next(t for t in types if t["mark"] == m)["findings"]]
        rest_names = " and ".join(v.show_name(f"core.{m}") for m in rest)
        if letter == "A":
            said = "; ".join(f'{v.show_name(f"core.{m}")}: “{c}”' for m, c in zip(marks, a_cells) if c)
            return f'{said.replace("tspan", "span")}. {rest_names}: empty, since the core found nothing on them.'
        if letter == "B":
            said = "; ".join(f'{v.show_name(f"core.{m}")}: “{c}” with a red dot' for m, c, d in zip(marks, b_cells, b_dots)
                             if d == "bad")
            return f'{said.replace("tspan", "span")}. {rest_names}: “OK” with a green dot.'
        said = "; ".join(f'{v.show_name(f"core.{m}")}: “{c}”, {v.show(f"Q3.C.{m}.ids")} ids'
                         for m, c in zip(marks, c_cells) if c)
        return f'{said.replace("tspan", "span")}. {rest_names}: empty.'

    titles = {"A": "Counts by severity, in words", "B": "<cite>v26</cite>'s badge", "C": "The rule ids"}
    return section(q, drawing, notes, outcome, titles,
                   'The Pile types rows, each option\'s Checks cell after the typed columns.', v)


def section(q: dict, drawing: str, notes: str, outcome, titles: dict, lead: str, v: Values):
    name = q["q"]
    options = []
    for letter in "ABC":
        o = q["options"][letter]
        options.append(Option(name, letter, titles[letter], o["md"], o["head"], outcome(letter),
                              recommended=o["recommended"], reason=reason_of(o["md"])))
    check_options(name, options)
    v.name(f"page.{name}", name)
    title_html = (f'<h2 id="{name}">{v.show_name(f"page.{name}")} · <q data-quote="{name}">{md_html(q["md"])}</q></h2>')
    body = (f'<section class="question">{title_html}<p class="lead">{lead}</p>{drawing}{notes}'
            f'<div class="options">{"".join(card(o) for o in options)}</div></section>')
    return name, plain(md_html(q["md"])), body, options


# ---- writing it --------------------------------------------------------------------------

def build(dump_path: pathlib.Path, study_path: pathlib.Path, out: pathlib.Path) -> list[dict]:
    """Write the page, checked, and return the questions that go with it."""
    out = pathlib.Path(out)
    # A build that fails leaves no page, since the layout pass and the publish read this path; so what is there is
    # removed first, and only once it is known to be a page.
    if out.suffix.lower() != ".html":
        raise BuildError(f"--out {out} is not an .html page")
    if out.exists() and any(pathlib.Path(p).exists() and os.path.samefile(out, p)
                            for p in (dump_path, study_path, TEMPLATE, LAYOUT_CHECK, __file__)):
        raise BuildError(f"--out {out} is the dump, the study or one of the builder's own files")
    out.unlink(missing_ok=True)
    dump = load_dump(dump_path)
    study_text = pathlib.Path(study_path).read_text(encoding="utf-8")
    study = study_questions(study_text)
    values = Values()
    title, lead, sections, findings = question(dump, study, values)
    quotes = {q["q"] for q in study} | {f"{q['q']}.{letter}" for q in study for letter in "ABC"}
    page = TEMPLATE.read_text(encoding="utf-8")
    for name, text in {
        "LANG": LANG, "DIR": DIR, "PAGE_TITLE": html.escape(plain(title)),
        "TITLE": title, "LEAD": lead, "QUESTIONS": "".join(body for _, _, body, _ in sections),
        "WARNINGS": "",
        "LAYOUT_CHECK": LAYOUT_CHECK.read_text(encoding="utf-8").strip(),
    }.items():
        if "{{" + name + "}}" not in page:
            raise BuildError(f"the template has no {{{{{name}}}}}")
        page = page.replace("{{" + name + "}}", text)
    left = sorted(set(re.findall(r"\{\{\w+\}\}", page)))
    if left:
        raise BuildError(f"the template still holds {left}")
    counted = check(page, values, findings, study_text, quotes)
    out.write_text(page, encoding="utf-8", newline="\n")
    print(f"checked {counted} numbers, {len(findings)} findings", file=sys.stderr)
    return [for_the_question(name, title_q, options) for name, title_q, _, options in sections]


def main(argv: list[str] | None = None) -> int:
    for stream in (sys.stdout, sys.stderr):
        if hasattr(stream, "reconfigure"):
            stream.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--dump", type=pathlib.Path, default=HERE / "dump.json",
                        help="what DumpResults.cs wrote from RebarX's core")
    parser.add_argument("--study", type=pathlib.Path, default=HERE / "stage2.md",
                        help="the study's stage 2 comment on #1378, as gh gives its body")
    parser.add_argument("--out", type=pathlib.Path, required=True, help="the page to write, beside this builder")
    args = parser.parse_args(argv)
    try:
        asked = build(args.dump, args.study, args.out)
    except BuildError as error:
        print(f"no page written: {error}", file=sys.stderr)
        return 1
    print(json.dumps(asked, ensure_ascii=False, indent=1))
    return 0


if __name__ == "__main__":
    sys.exit(main())

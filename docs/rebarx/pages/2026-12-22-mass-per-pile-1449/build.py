"""Build #1449's owner page: one question, every number from RebarX's core.

    python -I build.py --dump dump.json --out index.html            # the page and question.json, checked
    python -I build.py --dump dump.json --out index.html --plant    # and each planted error must stop the check

Adapted from #1378's builder (docs/rebarx/pages/2026-12-22-results-on-input-pages/build.py), itself a copy of the
mbi-ask skeleton. Xadd-in has no mbi-ask profile, so the page names the model it was built from: RebarX's core in C#
at main 8c1770f6, run as the window runs it (RebarXDrawingTab.ReadOf) by the throwaway test DumpMasses1449.cs, which
writes dump.json. The masses are the BBS sheet's own (BbsSchedule.Of, then BbsMasses.Of). #1449's option 1, Mass ÷
piles, and every product and difference on the page are worked out in that test, with the sheet's rounding
(BbsSchedule.Kg). This builder computes no mass: it shows the dump's values, and counts the dump's own flags to pick
the recommendation. The standard library only.

Every number the page shows comes from dump.json through `Values`, and `check` reads the finished page back before it
is written. It stops the build when:
- a number differs from its value at the digits shown, or stands with nothing tying it to a value;
- a name (a mark, a bar mark, a size, a column's header, a block's title, a rule id, a line the sheet writes) does not
  read as the core gave it;
- a quote does not stand word for word in its source, #1449 (1449.md), #659 (659.md), #1378 (1378.md) or #1377
  (1377.md), or a quote the page needs is missing, as each of #1449's three options is, and the owner's answer on the
  window's units (#1377 Q2);
- a mark (✓ multiplies out, ✗ does not, – nothing shown) is not the dump's flag, or a flag the dump gave is not shown;
- a finding the core gave on a run the page describes is missing, or one it never gave is shown;
- a place that shows Mass per pile (the BBS sheet, Pile types, Cage's type line) is not named;
- the page's own words use a code term, such as a field's or an exception's name, where a reader needs plain words;
- a number carries a thousands separator: the page writes numbers as RebarX prints them, and the sheet's formats
  (dump.json's byTypeFormats and bbsFormats) group none;
- a block that speaks of thousands separators does not give them to #1395, whose question they are in the window
  (#1378 -7943814720);
- a block calls the window's look #1377's study, or puts the unit in the description line: the owner has answered
  #1377, with the units in the window's headers (#1377 -7954101384, -7954919905).
The words option B would add are this page's draft. `b_words` checks them before they are drawn: they name the core's
columns as the core heads them, hold no number, and the window's fit Excel's input message (ColumnTip).
Before any of that, `model` refuses a dump the page's words do not fit: among others, a column format that groups
thousands or has other digits than the page draws, and a typed 0 that the three types do not answer alike under an
option, since one mark there speaks for all three.

`--plant` then plants errors in the finished page (a wrong value, a typed number, a dropped option, an altered quote,
an altered name, a flipped mark, A's output at 0 piles dropped, Cage's type line left unnamed, a code term, a thousands
separator on the sheet, the separators given to #1377, the look called #1377's open study again, the owner's #1377
answer dropped), gives B's window words one character over Excel's limit, puts
a number in B's sheet line, drops an option from the question, reads a dump whose Mass format groups thousands, one
where a type answers a typed 0 otherwise than the others under B, and a dump of another main, and fails unless each is
refused. On success the page is
written with question.json beside it: the question in the question tool's form, its options in the page's order, the
recommended one first with its reason, each with its numbers and its section.
"""
from __future__ import annotations

import argparse
import copy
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
MAIN = "8c1770f6"
# Each quote's source, by the part of its key before the colon: the record, saved word for word.
SOURCES = {"1449": HERE / "1449.md", "659": HERE / "659.md", "1378": HERE / "1378.md", "1377": HERE / "1377.md"}


class BuildError(Exception):
    """Why the page was not written."""


# ---- the model ---------------------------------------------------------------------------
#
# dump.json, written by DumpMasses1449.cs from RebarX's core at main 8c1770f6. Nothing here computes a mass: a number
# the page shows is one the core gave, one the test worked out with the sheet's rounding, or an input the core was given.

RUNS = ("sample", "concept", "typed0", "blank")


def load_dump(path) -> dict:
    dump = json.loads(pathlib.Path(path).read_text(encoding="utf-8"))
    for key in ("model", "byTypeColumns", "bbsColumns", "byTypeFormats", "bbsFormats", "sheet", "inputs", "runs", "sweep",
                "sweepSummary"):
        if key not in dump:
            raise BuildError(f"{path} has no {key!r}: it is not DumpMasses1449.cs's dump")
    if not dump["model"]["main"].startswith(MAIN):
        raise BuildError(f"the dump was made at {dump['model']['main']}, not main {MAIN}")
    for run in RUNS:
        if run not in dump["runs"]:
            raise BuildError(f"the dump has no {run} run")
    return dump


# ---- the numbers, the names and the marks --------------------------------------------------

FLAG_MARKS = {"ok": "✓", "off": "✗", "blank": "–"}


class Values:
    """Every number the page may show, by key, as the core gave it or was given it; every name; and every flag, ok, off
    or blank. A key that belongs to one option is named for it, `Q1.<letter>.<name>` (`Q1.A.s.P3.perPile`), and
    `check_options` reads the owner from it; a key that belongs to the whole page is named for what it is
    (`s.P3.mass`, `sweep.n.24`)."""

    def __init__(self) -> None:
        self._values: dict[str, float] = {}
        self._names: dict[str, str] = {}
        self._flags: dict[str, str] = {}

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
        <tspan> inside an SVG <text>. No thousands separator: the sheet's formats group none (`model` checks them), and
        the window's are #1395's question."""
        return f'<{tag} data-key="{key}">{self.get(key):.{digits}f}</{tag}>'

    def show_signed(self, key: str, digits: int = 0, tag: str = "span") -> str:
        """A difference, signed: + over, − under (a minus sign, which the check reads as one), none at zero."""
        value = self.get(key)
        sign = "+" if value > 0 else "−" if value < 0 else ""
        return f'<{tag} data-key="{key}">{sign}{abs(value):.{digits}f}</{tag}>'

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

    def flag(self, key: str, state: str) -> str:
        if state not in FLAG_MARKS:
            raise BuildError(f"{key} is flagged {state!r}, which is no mark")
        if key in self._flags and self._flags[key] != state:
            raise BuildError(f"{key} is flagged twice: {self._flags[key]} and {state}")
        self._flags[key] = state
        return state

    def flagged(self, key: str) -> str:
        if key not in self._flags:
            raise BuildError(f"{key} is marked, and the core never flagged it")
        return self._flags[key]

    def flags(self) -> set[str]:
        return set(self._flags)

    def show_flag(self, key: str, tag: str = "span") -> str:
        return f'<{tag} data-flag="{key}">{FLAG_MARKS[self.flagged(key)]}</{tag}>'


NUMBER = re.compile(r"[-−]?\d[\d,]*(?:\.\d+)?")
NOT_READ = {"head", "script", "style", "cite", "code", "time"}
# The elements whose whole text, citations and quotes included, is read as one block: a paragraph, an item, a caption,
# a heading, a quote, or one line of a drawing.
BLOCKS = {"p", "li", "figcaption", "h1", "h2", "h3", "blockquote", "text"}
_BLOCK = "\x00block"


class _Numbers(HTMLParser):
    """Every number in the text of a finished page, with the key of the innermost element around it that names one;
    and every name, quote, mark and finding, with the text each holds; and each block's whole text."""

    def __init__(self) -> None:
        super().__init__(convert_charrefs=True)
        self.open: list[tuple[str, dict]] = []
        self.found: list[tuple[str | None, str]] = []
        self.warnings: list[str] = []          # the text of each element marked data-warning
        self.names: list[list[str]] = []       # [key, text] of each element marked data-name
        self.quotes: list[list[str]] = []      # [key, text] of each element marked data-quote
        self.flags: list[list[str]] = []       # [key, text] of each element marked data-flag
        self.findings: list[str] = []          # the key of each element marked data-finding
        self.surfaces: list[str] = []          # the key of each element marked data-surface
        self.words: list[str] = []             # the page's own words: no code, cite, quote or name of the core's
        self.blocks: list[str] = []            # each block's whole text, as it closes

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        if tag in BLOCKS:
            attrs[_BLOCK] = []
        self.open.append((tag, attrs))
        if "data-surface" in attrs:
            self.surfaces.append(attrs["data-surface"])
        if "data-warning" in attrs:
            self.warnings.append("")
        if "data-name" in attrs:
            self.names.append([attrs["data-name"], ""])
        if "data-quote" in attrs:
            self.quotes.append([attrs["data-quote"], ""])
        if "data-flag" in attrs:
            self.flags.append([attrs["data-flag"], ""])
        if "data-finding" in attrs:
            self.findings.append(attrs["data-finding"])

    def handle_endtag(self, tag):
        for i in range(len(self.open) - 1, -1, -1):
            if self.open[i][0] == tag:
                self.blocks += ["".join(attrs[_BLOCK]) for _, attrs in reversed(self.open[i:]) if _BLOCK in attrs]
                del self.open[i:]
                return

    def close(self):
        super().close()
        self.blocks += ["".join(attrs[_BLOCK]) for _, attrs in reversed(self.open) if _BLOCK in attrs]
        self.open = []

    def _inside(self, attribute: str) -> bool:
        return any(attribute in attrs for _, attrs in self.open)

    def handle_data(self, data):
        for _, attrs in self.open:
            if _BLOCK in attrs:
                attrs[_BLOCK].append(data)     # every block around it reads it, citations and quotes included
        if self._inside("data-warning"):
            self.warnings[-1] += data          # the model's own words, checked as a whole
            return
        if self._inside("data-quote"):
            self.quotes[-1][1] += data         # the record's words, checked against it as a whole
            return
        if self._inside("data-name"):
            self.names[-1][1] += data          # the core's name, checked as a whole
            return
        if self._inside("data-flag"):
            self.flags[-1][1] += data          # a mark, checked against the dump's flag
            return
        if any(tag in NOT_READ for tag, _ in self.open):
            return
        self.words.append(data)
        key = next((attrs["data-key"] for _, attrs in reversed(self.open) if "data-key" in attrs), None)
        self.found += [(key, match.group()) for match in NUMBER.finditer(data)]


def squeeze(text: str) -> str:
    return re.sub(r"\s+", " ", text).strip()


def check(page: str, values: Values, findings: dict[str, str], sources: dict[str, str], quotes: set[str],
          surfaces: dict[str, str]) -> dict:
    """Stop the build unless every number on the page is a value the core gave, at the digits shown; every name reads as
    the core gave it; every quote stands word for word in its source, and each one the page needs is there; every mark
    is the dump's flag, and every flag is shown; every finding the core gave (`findings`, by key) is on the page, and
    no other; every place that shows Mass per pile (`surfaces`, by key) is named; and the page's own words use no code
    term (`JARGON`). Returns what it read, counted."""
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
        # The page writes numbers as RebarX prints them: the sheet's formats group no thousands (`model` checks them).
        if re.search(r"\d,\d", text):
            wrong.append(f"{text!r} has a thousands separator, which the sheet's formats do not print")
    # In the window, thousands separators are #1395's question, as #1378's map says; so a block that speaks of them
    # names #1395 (an earlier build of this page gave them to #1377).
    for block in reader.blocks:
        told_block = squeeze(block)
        if re.search(r"separator", told_block, re.I) and "#1395" not in told_block:
            wrong.append(f"a block speaks of thousands separators and does not give them to #1395: {told_block[:90]!r}")
        # The window's look is #1377's, and the owner has answered it: Q2 «A: headers only (Rec.)», the units in the
        # window's headers (#1377 -7954101384), unchanged when he changed Q1 and Q3 (-7954919905). An earlier build of
        # this page, written from #1378's map, which still waited on them, called the look #1377's study and put the
        # unit in the description line.
        if re.search(r"#1377['’]?s study|description line", told_block, re.I):
            wrong.append(f"a block calls the window's look #1377's study or puts the unit in the description line, and "
                         f"the owner has answered #1377, with the units in the window's headers: {told_block[:90]!r}")
    for key, text in reader.names:
        try:
            if text != values.named(key):
                wrong.append(f"the name {text!r} stands for {key}, and the core gives {values.named(key)!r}")
        except BuildError as error:
            wrong.append(str(error))
    told = {name: squeeze(plain_md(text)) for name, text in sources.items()}
    for key, text in reader.quotes:
        source = key.partition(":")[0]
        if source not in told:
            wrong.append(f"the quote {key} names no source")
        elif squeeze(text) not in told[source]:
            wrong.append(f"the quote {key} is not #{source}'s words: {squeeze(text)[:80]!r}")
    wrong += [f"#{key.partition(':')[0]}'s {key.partition(':')[2]} is not quoted on the page"
              for key in sorted(quotes - {k for k, _ in reader.quotes})]
    for key, text in reader.flags:
        try:
            state = values.flagged(key)
        except BuildError as error:
            wrong.append(str(error))
            continue
        if text.strip() != FLAG_MARKS[state]:
            wrong.append(f"the mark {text.strip()!r} stands for {key}, and the core gives {state} ({FLAG_MARKS[state]})")
    wrong += [f"the core flagged {key}, and the page does not show it"
              for key in sorted(values.flags() - {k for k, _ in reader.flags})]
    shown_findings = set(reader.findings)
    wrong += [f"the core gave the finding {key} ({findings[key]}), and the page does not show it"
              for key in sorted(set(findings) - shown_findings)]
    wrong += [f"the page shows a finding the core never gave: {key}" for key in sorted(shown_findings - set(findings))]
    wrong += [f"the page does not name {surfaces[key]}, a place that shows Mass per pile ({key})"
              for key in sorted(set(surfaces) - set(reader.surfaces))]
    wrong += [f"the page names a place it was never told of: {key}" for key in sorted(set(reader.surfaces) - set(surfaces))]
    said = squeeze(" ".join(reader.words))
    wrong += [f"the page's own words use the code term {term!r}: say it in plain words" for term in JARGON if term in said]
    if not reader.found:
        wrong.append("the page shows no number, so nothing was checked")
    if wrong:
        raise BuildError("the page does not match the core:\n  " + "\n  ".join(wrong))
    return {"numbers": len(reader.found), "names": len(reader.names), "quotes": len(reader.quotes),
            "marks": len(reader.flags), "findings": len(shown_findings), "surfaces": len(set(reader.surfaces))}


# Code terms a reader of the page should never meet in its own words: the core's field, block and data names, and the
# names of what a computation throws. A citation (<cite>) or a file (<code>) may still name code, and a name the core
# gives the user is read as a name. The words for each are the page's: Pile count, blank, the bars a finding stops.
JARGON = ("NaN", "Exception", "decimal", "PileCount", "KgPerPile", "LongitudinalBars", "SpiralBars", "RingBars",
          "cutOff", "length1", "piles1", "whole true")


# ---- the record's words --------------------------------------------------------------------

def plain_md(md: str) -> str:
    """The record's markdown as read: no code marks, no emphasis marks."""
    return md.replace("`", "").replace("**", "").replace("*", "")


def md_html(md: str) -> str:
    out = html.escape(md, quote=False)
    out = re.sub(r"`([^`]+)`", r"<code>\1</code>", out)
    out = re.sub(r"\*\*([^*]+)\*\*", r"<strong>\1</strong>", out)
    out = re.sub(r"\*([^*]+)\*", r"<em>\1</em>", out)
    return out


def issue_options(text: str) -> list[str]:
    """#1449's three options, word for word, from its body's Options list."""
    lines = text.splitlines()
    try:
        start = next(i for i, line in enumerate(lines) if line.startswith("**Options**"))
    except StopIteration:
        raise BuildError("1449.md has no Options list") from None
    options = []
    for line in lines[start + 1:]:
        if line.startswith("- "):
            options.append(line[2:].strip())
        elif options:
            break
    if len(options) != 3:
        raise BuildError(f"#1449 offers {len(options)} options here, not three")
    return options


# ---- the options -------------------------------------------------------------------------

@dataclass
class Option:
    number: int               # its place in #1449's list, which the quote's key and its cite name
    letter: str               # its section's id on the page, and what the question points at
    title: str                # what the option is, with its own numbers through `show`
    quote: str                # #1449's words for it, as markdown
    outcome: str              # what the output becomes, with its own numbers through `show`
    recommended: bool = False
    reason: str = ""          # why it is recommended, and whose reading that is


def plain(fragment: str) -> str:
    """A fragment as text: a quote in the marks the page shows it in, the tags dropped."""
    fragment = re.sub(r"<q\b[^>]*>", "“", fragment).replace("</q>", "”")
    return html.unescape(re.sub(r"<[^>]*>", "", fragment)).strip()


def check_options(q: str, options: list[Option]) -> None:
    letters = [o.letter for o in options]
    if letters != ["A", "B", "C"] or sorted(o.number for o in options) != [1, 2, 3]:
        raise BuildError(f"{q}: the question offers #1449's three options, as A, B and C: "
                         f"{[(o.letter, o.number) for o in options]}")
    if sum(o.recommended for o in options) != 1 or not options[0].recommended:
        raise BuildError(f"{q}: exactly one option is recommended, and it comes first")
    if not options[0].reason:
        raise BuildError(f"{q}: the recommended option carries its reason")
    for o in options:
        # A key that belongs to an option is named for it. Written on another option's card, it would show that
        # option's numbers there and still pass the check.
        for part in (o.title, o.outcome, o.reason):
            for key in re.findall(r'data-(?:key|flag)="([^"]*)"', part):
                owner = key.split(".")
                if owner[0] == q and len(owner) > 1 and owner[1] in letters and owner[1] != o.letter:
                    raise BuildError(f"{q} option {o.letter} shows {key}, which is option {owner[1]}'s")
        if f'data-key="{q}.{o.letter}.' not in o.outcome or f'data-key="{q}.{o.letter}.' not in o.title:
            raise BuildError(f"{q} option {o.letter} does not say with numbers of its own, keys named "
                             f"{q}.{o.letter}.<name>, what the output becomes")


def card(q: str, o: Option) -> str:
    badge = f'<p class="badge">{WORDS["recommended"]}</p>' if o.recommended else ""
    reason = f'<p class="why">{o.reason}</p>' if o.recommended else ""
    return (f'<article class="option{" recommended" if o.recommended else ""}" id="{q}-{o.letter}">'
            f'{badge}<h3>{o.letter} · {o.title}</h3>'
            f'<blockquote><span data-quote="1449:option{o.number}">{md_html(o.quote)}</span> '
            f'<cite>#1449, option {o.number}</cite></blockquote>'
            f'<p class="outcome">{o.outcome}</p>{reason}</article>')


def for_the_question(q: str, title: str, options: list[Option]) -> dict:
    def described(o: Option) -> str:
        why = f" {plain(o.reason)}" if o.recommended else ""
        return f"{plain(o.outcome)}{why} {WORDS['section'].format(q=q, letter=o.letter)}"

    return {"question": f"{q}: {plain(title)}", "options": [
        {"label": f"{o.letter} · {plain(o.title)}" + (f" ({WORDS['recommended']})" if o.recommended else ""),
         "description": described(o)}
        for o in options]}


# ---- the tables, drawn plainly -----------------------------------------------------------
#
# A table of the window drawn as an SVG, so the layout check measures every label in it. The window's look is #1377's,
# which the owner has answered (#1377 -7954101384, -7954919905), and the lead says so; these tables are drawn plainly:
# rules, a header band, numbers on the right with their headers, a units row for the unit the window's header carries,
# and a count worked out from the rows in Piles in italics, as the window shows it today (RebarXDerived.TypeFallbacks).

PAD, ROW, LINE = 8.0, 22.0, 20.0
BLANK_CELL = '<tspan font-style="italic" style="fill:var(--mute)">–</tspan>'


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
    head: str                                   # the header, as html: the core's own words through `show_name`
    cells: list = field(default_factory=list)   # each row's text: html with its numbers and names keyed
    unit: str = ""
    align: str = "end"                          # end for a number, start for text
    style: str = ""                             # derived (italic, as the window shows a count worked out), none
    dots: list | None = None                    # each row's dot, ok or bad, beside its mark
    wrap: int = 0                               # put the header on two lines, after this many words; 0 keeps one


@dataclass
class Group:
    title: str
    cols: list


def _split_head(head: str, words: int) -> tuple[str, str, str]:
    """A header that goes on two lines: it is one name of the core's, broken after `words` words."""
    found = re.fullmatch(r'<tspan data-name="([^"]+)">([^<]+)</tspan>', head)
    if not found:
        raise BuildError(f"a header on two lines is one name of the core's: {head}")
    key, text = found.groups()
    parts = text.split(" ")
    if not 0 < words < len(parts):
        raise BuildError(f"{key} cannot break after {words} words")
    return key, " ".join(parts[:words]), " ".join(parts[words:])


def _two_lines(head: str, words: int, x: float, end: bool) -> str:
    """The header on two lines, still one name: its text reads whole, with the space between the lines kept on the side
    away from the column's edge, so both lines align on it."""
    key, first, rest = _split_head(head, words)
    if end:
        return f'<tspan data-name="{key}">{first}<tspan x="{x:.1f}" dy="14"> {rest}</tspan></tspan>'
    return f'<tspan data-name="{key}">{first} <tspan x="{x:.1f}" dy="14">{rest}</tspan></tspan>'


def svg_table(label: str, groups: list[Group], rows: int, above: tuple = (), below: tuple = ()) -> str:
    """A table drawn plainly: group titles when a group has one, headers on one line or, where a column asks, on two,
    a units row when a column has a unit, then the rows. `above` and `below` are lines of words outside the table, each
    (html, class): a sheet block's title and the line under it, or the description a window shows under its table."""
    titled = any(g.title for g in groups)
    two = any(c.wrap for g in groups for c in g.cols)
    units = any(c.unit for g in groups for c in g.cols)
    top = LINE * len(above)
    head_last = top + (24.0 if titled else 2.0) + 16 + (14 if two else 0)   # the headers' last line
    unit_base = head_last + 16
    body = (unit_base if units else head_last) + 8                         # where the rows start
    bottom = body + ROW * rows
    widths = []
    for g in groups:
        ws = []
        for c in g.cols:
            heads = list(_split_head(c.head, c.wrap)[1:]) if c.wrap else [plain(c.head)]
            cells = [text_width(plain(x)) + (14 if c.dots and c.dots[i] else 0) for i, x in enumerate(c.cells) if x]
            ws.append(max([text_width(h, bold=True) for h in heads] + [text_width(c.unit, 11.0)] + cells) + 2 * PAD)
        need = text_width(plain(g.title), bold=True) + 2 * PAD
        if sum(ws) < need:
            ws[-1] += need - sum(ws)
        widths.append(ws)
    table_w = sum(sum(ws) for ws in widths) + 1
    words_w = max([text_width(plain(t), bold=k == "th") + 2 * PAD for t, k in (*above, *below)], default=0.0)
    width = max(table_w, words_w)
    height = bottom + 1 + (LINE * len(below) + 6 if below else 0)
    out = [f'<svg viewBox="0 0 {width:.0f} {height:.0f}" width="{width:.0f}" height="{height:.0f}" role="img" '
           f'aria-label="{html.escape(label)}">']
    for i, (text, klass) in enumerate(above):
        out.append(f'<text class="{klass}" x="{PAD:.1f}" y="{LINE * i + 14:.1f}">{text}</text>')
    out += [f'<rect class="frame" x="0.5" y="{top + 0.5:.1f}" width="{table_w - 1:.1f}" height="{bottom - top:.1f}"/>',
            f'<rect class="head" x="1" y="{top + 1:.1f}" width="{table_w - 2:.1f}" height="{body - top - 1:.1f}"/>']
    x = 0.5
    for gi, (g, ws) in enumerate(zip(groups, widths)):
        g_left = x
        if gi:
            out.append(f'<line class="split" x1="{x:.1f}" y1="{top:.0f}" x2="{x:.1f}" y2="{bottom + 1:.0f}"/>')
        if g.title:
            out.append(f'<text class="grp" x="{g_left + sum(ws) / 2:.1f}" y="{top + 16:.0f}" text-anchor="middle">'
                       f'{g.title}</text>')
            out.append(f'<line class="rule" x1="{g_left + 4:.1f}" y1="{top + 22:.0f}" x2="{g_left + sum(ws) - 4:.1f}" '
                       f'y2="{top + 22:.0f}"/>')
        for ci, (c, w) in enumerate(zip(g.cols, ws)):
            if ci:
                out.append(f'<line class="rule" x1="{x:.1f}" y1="{top + (24 if titled else 0):.0f}" x2="{x:.1f}" '
                           f'y2="{bottom + 1:.0f}"/>')
            end = c.align == "end"
            tx, anchor = (x + w - PAD, "end") if end else (x + PAD, "start")
            head_class = "th none" if c.style == "none" else "th"
            head, head_y = (_two_lines(c.head, c.wrap, tx, end), head_last - 14) if c.wrap else (c.head, head_last)
            out.append(f'<text class="{head_class}" x="{tx:.1f}" y="{head_y:.0f}" text-anchor="{anchor}">{head}</text>')
            if c.unit:
                out.append(f'<text class="unit" x="{tx:.1f}" y="{unit_base:.0f}" text-anchor="{anchor}">'
                           f'{html.escape(c.unit)}</text>')
            for r, cell in enumerate(c.cells):
                if not cell:
                    continue
                base = body + ROW * r + 16
                cx = tx
                if c.dots and c.dots[r]:
                    # The dot stands at the cell's start; a text that starts there moves past it, and one that ends
                    # at the cell's end stays, since the column's width already holds the dot.
                    out.append(f'<circle class="dot-{c.dots[r]}" cx="{x + PAD + 4:.1f}" cy="{base - 4:.1f}" r="4"/>')
                    if not end:
                        cx = x + PAD + 14
                klass = f' class="{c.style}"' if c.style in ("derived", "none") else ""
                out.append(f'<text{klass} x="{cx:.1f}" y="{base:.1f}" text-anchor="{anchor}">{cell}</text>')
            x += w
    for r in range(rows):
        y = body + ROW * r
        out.append(f'<line class="rule" x1="0" y1="{y:.0f}" x2="{table_w:.0f}" y2="{y:.0f}"/>')
    for i, (text, klass) in enumerate(below):
        out.append(f'<text class="{klass}" x="{PAD:.1f}" y="{bottom + 1 + LINE * i + 16:.1f}">{text}</text>')
    out.append("</svg>")
    return "".join(out)


# One option's strip of counts, a row for each type: each count's mark in text, ✓, ✗ or –, its dot in colour under
# it, and a box around each type's counts the tables above draw.

# A cell 18 px wide holds a two-digit count with room on each side, so 40 counts and their sums fit a figure at a
# window 1,024 px wide (render.mjs measures it).
CELL, STRIP_ROW, STRIP_TOP = 18.0, 30.0, 26.0


def svg_strip(label: str, letter: str, rec: bool, marks: list[str], counts: list[int], drawn: dict[str, set[int]],
              v: Values) -> str:
    sums = []
    for m in marks:
        k = f"{Q}.{letter}.sweep.{m}"
        parts = [f'{v.show(k + ".ok", 0, "tspan")} ✓', f'{v.show(k + ".off", 0, "tspan")} ✗']
        if v.get(k + ".blank"):
            parts.append(f'{v.show(k + ".blank", 0, "tspan")} –')
        sums.append(" · ".join(parts))
    label_w = max([text_width(v.named(f"core.{m}"), bold=True) for m in marks] + [text_width(letter, bold=True)]) + 2 * PAD
    sum_w = max(text_width(plain(s)) for s in sums) + 2 * PAD
    right = label_w + CELL * len(counts)
    width = right + sum_w + 1
    height = STRIP_TOP + STRIP_ROW * len(marks) + 1
    out = [f'<svg viewBox="0 0 {width:.0f} {height:.0f}" width="{width:.0f}" height="{height:.0f}" role="img" '
           f'aria-label="{html.escape(label)}">',
           f'<rect class="frame" x="0.5" y="0.5" width="{width - 1:.1f}" height="{height - 1:.1f}"/>',
           f'<rect class="head" x="1" y="1" width="{width - 2:.1f}" height="{STRIP_TOP - 1:.1f}"/>',
           f'<line class="split" x1="{label_w:.1f}" y1="0" x2="{label_w:.1f}" y2="{height:.0f}"/>',
           f'<line class="split" x1="{right:.1f}" y1="0" x2="{right:.1f}" y2="{height:.0f}"/>',
           f'<text class="{"grp" if rec else "th"}" x="{PAD:.1f}" y="18">{letter}</text>']
    for i, n in enumerate(counts):
        out.append(f'<text x="{label_w + CELL * i + CELL / 2:.1f}" y="18" text-anchor="middle">'
                   f'{v.show(f"sweep.n.{n}", 0, "tspan")}</text>')
    out.append(f'<line class="rule" x1="0" y1="{STRIP_TOP:.0f}" x2="{width:.0f}" y2="{STRIP_TOP:.0f}"/>')
    for j, m in enumerate(marks):
        top = STRIP_TOP + STRIP_ROW * j
        if j:
            out.append(f'<line class="rule" x1="0" y1="{top:.0f}" x2="{width:.0f}" y2="{top:.0f}"/>')
        out.append(f'<text class="th" x="{PAD:.1f}" y="{top + 19:.1f}">{v.show_name(f"core.{m}", "tspan")}</text>')
        for i, n in enumerate(counts):
            key = f"{Q}.{letter}.sweep.{m}.{n}"
            state = v.flagged(key)
            left = label_w + CELL * i
            cx = left + CELL / 2
            if n in drawn[m]:
                out.append(f'<rect class="split" fill="none" x="{left + 2:.1f}" y="{top + 2:.1f}" width="{CELL - 4:.1f}" '
                           f'height="{STRIP_ROW - 4:.1f}" rx="3"/>')
            klass = ' class="none"' if state == "blank" else ""
            out.append(f'<text{klass} x="{cx:.1f}" y="{top + 15:.1f}" text-anchor="middle">{v.show_flag(key, "tspan")}</text>')
            if state != "blank":
                out.append(f'<circle class="dot-{"ok" if state == "ok" else "bad"}" cx="{cx:.1f}" cy="{top + 23:.1f}" r="3.5"/>')
        out.append(f'<text x="{right + PAD:.1f}" y="{top + 19:.1f}">{sums[j]}</text>')
    out.append("</svg>")
    return "".join(out)


# ---- QUESTION: the decision at hand ------------------------------------------------------

LANG, DIR = "en", "ltr"
WORDS = {
    "recommended": "Recommended",
    "section": "Section {q} · {letter} of the page.",
}
Q = "Q1"
KG = 1                 # the sheet's mass format, 0.0 (BbsMasses.cs:57-58)
# What each of #1449's options shows, by the dump's name for it: option 2 keeps today's figures, and adds words.
FIGURE = {1: "option1", 2: "today", 3: "option3"}
DRAWN = (("s", "sample"), ("c", "concept"))
SHORT = {"sample": "s", "concept": "c", "typed0": "z", "blank": "b"}

# The words #1449's option 2 adds, "say on the sheet and in the window which one sums the printed rows": this page's
# draft, so the owner sees the size of the change. #1378 part 2 settles them (#1378 -7943814720, row 17: the words follow
# its Q2; #296 stays paused). They hold no number, so they stay true at every count.
# On the sheet: a line under the by-type block's title, as the schedule's title has its units line (RebarXBbs.cs:73, 75).
B_SHEET = ("Mass adds up the bar masses as printed. Mass per pile is rounded on its own, so Mass per pile × "
           "No. of members can differ from Mass.")
# In the window: the Mass column's description, under the table and in the header's tooltip (row 17), which is Excel's
# input message too, so it keeps that message's limits (ColumnTip, TableEditorParts.cs:79-108).
B_WINDOW = ("The bar masses as printed on the BBS sheet, added up, in kg. Mass per pile is rounded on its own, so "
            "Mass per pile × Pile count can differ from Mass.")
TIP_TITLE, TIP_TEXT = 32, 255           # ColumnTip.TitleLimit and TextLimit (TableEditorParts.cs:86, 89)
BLOCK_WORDS = {"LongitudinalBars": "longitudinal bars", "SpiralBars": "spiral bars", "RingBars": "rings"}  # Issues.cs:52-62


def b_words(v: Values, sheet: str = B_SHEET, window: str = B_WINDOW) -> None:
    """B's words name the columns as the core heads them, on the sheet and in the window, hold no number, and fit."""
    for where, words, heads in (("sheet", sheet, ("col.perPile", "col.mass", "col.members")),
                                ("window", window, ("col.perPile", "col.mass", "col.pileCount"))):
        missing = [v.named(k) for k in heads if v.named(k) not in words]
        if missing:
            raise BuildError(f"B's {where} words do not name {missing} as the core heads them")
        if re.search(r"\d", words):
            raise BuildError(f"B's {where} words hold a number: {words!r}")
    if len(window) > TIP_TEXT or len(v.named("col.mass")) > TIP_TITLE:
        raise BuildError(f"B's window words take {len(window)} characters, and Excel's input message takes {TIP_TEXT}")


def recommend(dump: dict) -> tuple[int, dict, int, int]:
    """The option to recommend, by the counts drawn: option 1, unless another multiplies out on more of the drawn rows
    (the brief's rule). Counts the dump's own flags; works out nothing."""
    ok = {number: 0 for number in FIGURE}
    rows = blank = 0
    for _, run in DRAWN:
        for t in dump["runs"][run]["types"]:
            rows += 1
            for number, figure in FIGURE.items():
                check_ = t[figure]
                ok[number] += bool(check_ and check_["ok"])
                blank += check_ is None
    best = max(ok.values())
    chosen = 1 if ok[1] >= best else min(n for n in ok if ok[n] == best)
    return chosen, ok, rows, blank


def joined(parts: list[str]) -> str:
    return parts[0] if len(parts) == 1 else ", ".join(parts[:-1]) + " and " + parts[-1]


def model(dump: dict, v: Values, letter_of: dict) -> dict:
    """Puts every value, name and flag the page shows, and checks the dump against itself where the page's words lean
    on it. Returns what the page is built on."""
    sample = dump["runs"]["sample"]
    marks = [t["mark"] for t in sample["types"]]
    for run in RUNS:
        if [t["mark"] for t in dump["runs"][run]["types"]] != marks:
            raise BuildError(f"the {run} run's types are not the sample's")
    for m in marks:
        v.name(f"core.{m}", m)
    by_type, bbs = dump["byTypeColumns"], dump["bbsColumns"]
    if by_type[2:4] != ["Mass per pile", "Mass"]:
        raise BuildError(f"the sheet's mass columns read {by_type[2:4]}: rewrite the page's words")
    for i, key in enumerate(("member", "members", "perPile", "mass", "notCalculated")):
        v.name(f"col.{key}", by_type[i])
    heads = dump["inputs"]["PileTypes"]["headers"]
    if heads[0] != "Type" or heads[4] != "Pile count":
        raise BuildError(f"Pile types' columns read {heads}: rewrite the page's words")
    v.name("col.type", heads[0])
    v.name("col.pileCount", heads[4])
    for i in (0, 1, 2, 4, 6, 11):
        v.name(f"col.bbs.{i}", bbs[i])

    # The sheet's own formats for every column the page draws from it: the page draws each number to the format's
    # places, and with no thousands separator, since none of them groups ("0.0" writes 1845.5, "#,##0.0" 1,845.5).
    if len(dump["byTypeFormats"]) != len(by_type) or len(dump["bbsFormats"]) != len(bbs):
        raise BuildError("the dump's formats do not match its columns")
    drawn_formats = {by_type[1]: (dump["byTypeFormats"][1], 0), by_type[2]: (dump["byTypeFormats"][2], KG),
                     by_type[3]: (dump["byTypeFormats"][3], KG), bbs[4]: (dump["bbsFormats"][4], 0),
                     bbs[6]: (dump["bbsFormats"][6], 0), f"the schedule's {bbs[11]}": (dump["bbsFormats"][11], KG)}
    for head, (fmt, places) in drawn_formats.items():
        if not isinstance(fmt, str) or not re.fullmatch(r"0(?:\.0+)?", fmt) or len(fmt.partition(".")[2]) != places:
            raise BuildError(f"the sheet writes {head} in format {fmt!r}: the page draws it to {places} "
                             f"place{'' if places == 1 else 's'}, with no thousands separator")
    v.name("fmt.mass", dump["byTypeFormats"][3])

    # The BBS sheet as the sample's press writes it: its name, and its blocks' titles. B's line goes under the by-type
    # block's title, which has none today, the way the schedule's title has its units line.
    sheet = dump["sheet"]
    v.name("sheet.name", sheet["name"])
    titles = {b["table"]: b for b in sheet["blocks"]}
    by_block, schedule_block = titles.get("RebarX_MassByType"), titles.get("RebarX_BBS")
    if not by_block or not schedule_block or sheet["blocks"][-1] is not by_block:
        raise BuildError("the sheet's by-type block is not its last: rewrite where B's line goes")
    if by_block["lines"] or len(schedule_block["lines"]) != 1:
        raise BuildError("the by-type block has a line already, or the schedule's units line is gone: rewrite B's place")
    v.name("sheet.byType", by_block["title"])
    v.name("sheet.schedule", schedule_block["title"])
    v.name("sheet.summary", sheet["blocks"][0]["title"])
    b_words(v)

    # The issue's case: the one type with one pile at the sample's counts, whose two figures differ.
    ones = [t for t in sample["types"] if t["piles"] == 1]
    if len(ones) != 1 or ones[0]["mass"] == ones[0]["perPile"]:
        raise BuildError("the sample no longer has one type of one pile whose Mass and Mass per pile differ")
    case = ones[0]["mark"]

    if sample["pileRows"] != {m: t["piles"] for m, t in zip(marks, (t for t in sample["types"]))} or any(sample["typedCount"].values()):
        raise BuildError("the sample's counts are not counted from its rows in Piles")
    concept = dump["runs"]["concept"]
    if any(concept["pileRows"].values()) or [concept["typedCount"][m] for m in marks] != [t["piles"] for t in concept["types"]]:
        raise BuildError("concept v26's counts are not typed, with no rows in Piles")

    for short, run in DRAWN:
        r = dump["runs"][run]
        v.name(f"{short}.totalWord", r["byTypeTotal"][0])
        v.put(f"{short}.total", r["byTypeTotal"][3])
        for t in r["types"]:
            m, k = t["mark"], f"{short}.{t['mark']}"
            if t["blocked"] or t["today"] is None:
                raise BuildError(f"{m} is left out at the {run} counts: this page draws no left-out type")
            if t["row"] != [m, t["piles"], t["perPile"], t["mass"], None] or t["today"]["perPile"] != t["perPile"]:
                raise BuildError(f"{m}'s row at the {run} counts is not the sheet's: {t['row']}")
            for name in ("piles", "perPile", "mass", "kgPerPile", "kgTotal"):
                v.put(f"{k}.{name}", t[name])
            v.put(f"{k}.todayDiff", t["today"]["diff"])
            if (t["option3"] is None) != (t["piles"] <= 1) or (t["option3"] is not None and t["option3"] != t["today"]):
                raise BuildError(f"{m} at the {run} counts: option 3 is not today's figure over one pile, and blank at one")
            for number, figure in FIGURE.items():
                k2 = f"{Q}.{letter_of[number]}.{short}.{m}"
                v.put(f"{k2}.mass", t["mass"])
                v.put(f"{k2}.piles", t["piles"])
                found = t[figure]
                if found is None:
                    v.flag(k2, "blank")
                    continue
                for name in ("perPile", "product", "diff"):
                    v.put(f"{k2}.{name}", found[name])
                v.flag(k2, "ok" if found["ok"] else "off")
            # The notes: wherever today's figure multiplies out, Mass ÷ piles is that same figure.
            if t["today"]["ok"] and not (t["option1"]["ok"] and t["option1"]["perPile"] == t["today"]["perPile"]):
                raise BuildError(f"{m} at the {run} counts: today's figure multiplies out and option 1's is another")
    # v26's caption: there, option 1's figures are today's, and no option multiplies out.
    if any(t["option1"]["perPile"] != t["today"]["perPile"] or t["option1"]["ok"] or t["today"]["ok"]
           for t in concept["types"]):
        raise BuildError("at v26's counts option 1's figures are not today's, or one multiplies out: rewrite the caption")
    # The outcomes say that at the sample's counts only the case's row changes, under option 1 and under option 3.
    for t in sample["types"]:
        if t["mark"] != case and not (t["option1"] == t["today"] == t["option3"]):
            raise BuildError(f"{t['mark']} at the sample's counts is not today's under options 1 and 3: rewrite the outcomes")

    # #1449's option 1 names its figures for the sample: they must be the test's, Mass ÷ piles, type by type.
    quoted = issue_options(SOURCES_TEXT["1449"])[0]
    said = [float(x) for x in re.findall(r"\d+\.\d", quoted)]
    by_mark = {t["mark"]: t["option1"]["perPile"] for t in sample["types"]}
    order = sorted(by_mark, key=lambda m: by_mark[m])
    if said != [by_mark[m] for m in order]:
        raise BuildError(f"#1449's option 1 names {said}, and Mass ÷ piles at the sample's counts gives "
                         f"{[by_mark[m] for m in order]}")

    # P3's bars at one pile, as the BBS sheet prints them.
    bars = next(t for t in sample["types"] if t["mark"] == case)["bars"]
    for i, b in enumerate(bars):
        k = f"s.{case}.bar{i}"
        v.name(f"{k}.mark", b["mark"])
        v.name(f"{k}.size", b["size"])
        for name in ("inEach", "length", "mass", "kgTotal"):
            v.put(f"{k}.{name}", b[name])

    # The sweep: every count from one up, through the core.
    sweep = dump["sweep"]
    counts = [int(s["n"]) for s in sweep]
    if counts != list(range(1, len(counts) + 1)) or len(counts) != int(dump["model"]["swept"]):
        raise BuildError("the sweep does not run every count from one up")
    for s in sweep:
        n = int(s["n"])
        v.put(f"sweep.n.{n}", s["n"])
        if s["issues"]:
            raise BuildError(f"the sweep's run at {n} piles gave findings: show them")
        for t in s["types"]:
            m = t["mark"]
            today, one, three = t["today"], t["option1"], t["option3"]
            if t["piles"] != n:
                raise BuildError(f"{m} has {t['piles']} piles in the sweep's run at {n}")
            if today["ok"] and not (one["ok"] and one["perPile"] == today["perPile"]):
                raise BuildError(f"{m} at {n}: today's figure multiplies out and option 1's does not: rewrite the notes")
            if (three is None) != (n <= 1) or (three is not None and three != today):
                raise BuildError(f"{m} at {n}: option 3 is not today's figure over one pile, and blank at one")
            for number, figure in FIGURE.items():
                found = t[figure]
                v.flag(f"{Q}.{letter_of[number]}.sweep.{m}.{n}",
                       "blank" if found is None else "ok" if found["ok"] else "off")
            v.put(f"sw.option1.{m}.{n}.perPile", one["perPile"])
            v.put(f"sw.today.{m}.{n}.perPile", today["perPile"])
            if today["perPile"] != v.get(f"s.{m}.perPile"):
                raise BuildError(f"{m}'s Mass per pile today moves with the count: rewrite the notes")
    for m in marks:
        by = dump["sweepSummary"][m]
        for number, figure in FIGURE.items():
            k = f"{Q}.{letter_of[number]}.sweep.{m}"
            for state in ("ok", "off", "blank"):
                v.put(f"{k}.{state}", by[figure][state + "Count"])
                if sum(1 for n in counts if v.flagged(f"{k}.{n}") == state) != by[figure][state + "Count"]:
                    raise BuildError(f"{m}'s sweep summary for {figure} does not count its own flags")
            if by[figure]["okCount"] == len(counts):
                raise BuildError(f"{figure} multiplies out at every count for {m}: rewrite the notes")
        if 1 not in by["option1"]["ok"]:
            raise BuildError(f"option 1 does not multiply out at one pile for {m}: rewrite the reason")
    if len({dump["sweepSummary"][m]["option3"]["blankCount"] for m in marks}) != 1:
        raise BuildError("option 3 leaves a different number of counts blank for each type: rewrite its outcome")

    # No pile: a typed 0, and a blank count with no rows.
    zero = dump["runs"]["typed0"]
    for t in zero["types"]:
        m, k = t["mark"], f"z.{t['mark']}"
        one = t["option1"]
        # #1449's option 1 has no figure at no pile: Mass ÷ piles is 0.0 ÷ 0, which the test finds has no value.
        if not one or "throws" not in one or one.get("dividend") != 0 or one.get("divisor") != 0:
            raise BuildError(f"{m} at a typed 0: option 1 is not 0.0 ÷ 0 with no value: rewrite the notes")
        if (t["piles"] != 0 or t["row"] != [m, 0, t["perPile"], t["mass"], None] or t["mass"] != 0
                or not t["today"]["ok"] or t["option3"] is not None):
            raise BuildError(f"{m} at a typed 0 is not written as the notes say: row {t['row']}, today's figure "
                             f"{t['today']}, option 3 {t['option3']}")
        for name in ("piles", "perPile", "mass"):
            v.put(f"{k}.{name}", t[name])
        v.put(f"{k}.product", t["today"]["product"])
        v.put(f"{k}.dividend", one["dividend"])
        v.put(f"{k}.divisor", one["divisor"])
    # What each option shows there, one mark for every type, since every type is written alike: B today's figure, which
    # multiplies out; C none, since the count is not over one; and A none, where option 1 has no value: this page's
    # addition, as the notes say. A type written otherwise would need a mark of its own, so the build stops.
    for number, figure in FIGURE.items():
        k2 = f"{Q}.{letter_of[number]}.z"
        alike = set()
        for t in zero["types"]:
            found = t[figure]
            if found is None or "throws" in found:
                alike.add(("blank", t["piles"], t["mass"], None, None))
            else:
                alike.add(("ok" if found["ok"] else "off", t["piles"], t["mass"], found["product"], found["diff"]))
        if len(alike) != 1:
            raise BuildError(f"at a typed 0, option {number} does not write every type alike: {sorted(alike, key=str)}: "
                             f"give each type a mark of its own")
        state, piles, mass, product, diff = alike.pop()
        v.flag(k2, state)
        v.put(f"{k2}.piles", piles)
        v.put(f"{k2}.mass", mass)
        if state != "blank":
            v.put(f"{k2}.product", product)
            v.put(f"{k2}.diff", diff)
        # Each type's own figures there, for Cage's type line, which shows one type's: its count, and its Mass per pile
        # where the option shows one.
        for t in zero["types"]:
            v.put(f"{k2}.{t['mark']}.piles", t["piles"])
            if state != "blank":
                v.put(f"{k2}.{t['mark']}.perPile", t[figure]["perPile"])
    blank = dump["runs"]["blank"]
    for t in blank["types"]:
        if t["row"][1:4] != [None, None, None] or not t["row"][4] or t["today"] is not None:
            raise BuildError(f"{t['mark']} with a blank count and no rows is not left out: {t['row']}")
        v.name(f"b.{t['mark']}.notCalculated", t["row"][4])
        # The line the sheet's Summary writes for it (BbsSummary.Lines, BbsSummary.cs:41).
        line = f"{t['mark']} is not written: {t['row'][4]}."
        if line not in blank["summary"]:
            raise BuildError(f"the sheet's Summary does not say {line!r}: rewrite the note on a blank count")
        v.name(f"b.{t['mark']}.notWritten", line)
    v.name("b.totalWord", blank["byTypeTotal"][0])

    # Every finding the core gave on the runs the page describes, each in its own element.
    findings = {}
    for run in RUNS:
        for i, issue in enumerate(dump["runs"][run]["issues"]):
            k = f"find.{SHORT[run]}.{i}"
            findings[k] = f"{issue['rule']} {issue['severity']} {issue['data']}"
            v.name(f"{k}.rule", issue["rule"])
            v.name(f"{k}.severity", issue["severity"])
            for name, value in issue["data"].items():
                try:
                    number = float(value)
                except ValueError:
                    number = math.nan
                if math.isfinite(number):
                    v.put(f"{k}.{name}", number)
                else:
                    v.name(f"{k}.{name}", value)
            for j, block in enumerate(issue["blocks"]):
                v.name(f"{k}.block{j}", block)
    return {"marks": marks, "case": case, "counts": counts, "findings": findings, "bars": bars}


def _count(v: Values, key: str, one: str, many: str, tag: str = "span") -> str:
    return f'{v.show(key, 0, tag)} {one if v.get(key) == 1 else many}'


def finding_words(dump: dict, run: str, issue: dict, k: str, v: Values) -> str:
    """A finding in plain words: what its rule means (Issues.cs:139-144, 209-212, 223-228, 238-251) with the data the
    core gave, each number through `show`. The words lean on the data, so each is checked first."""
    rule, data, m = issue["rule"], issue["data"], issue["data"].get("type")
    t = v.show_name(f"{k}.type")
    if rule == "P-05":
        # "cage": the cage is longer than cut-off − toe, the pile's length in mm (Issues.cs:223-228).
        if (set(data) != {"type", "pile", "problem", "cutOff", "toe", "cage", "length"} or data["problem"] != "cage"
                or round((float(data["cutOff"]) - float(data["toe"])) * 1000) != round(float(data["length"]))
                or float(data["cage"]) <= float(data["length"])):
            raise BuildError(f"{k}: P-05's data is not a cage longer than cut-off − toe: {data}")
        return (f'pile {v.show_name(f"{k}.pile")} of {t} runs {v.show(f"{k}.length")} mm from its cut-off at '
                f'{v.show_signed(f"{k}.cutOff", 1)} m to its toe at {v.show_signed(f"{k}.toe", 1)} m, shorter than '
                f'{t}\'s cage of {v.show(f"{k}.cage")} mm, so its levels do not hold the cage')
    if rule == "P-07":
        n = int(data["lengths"])
        if set(data) != {"type", "lengths"} | {f"{p}{i}" for p in ("length", "piles") for i in range(1, n + 1)}:
            raise BuildError(f"{k}: P-07's data is not its lengths, each with its piles: {data}")
        kinds = [f'{_count(v, f"{k}.piles{i}", "pile", "piles")} of {v.show(f"{k}.length{i}")} mm' for i in range(1, n + 1)]
        return (f'{t}\'s piles are not all one length, {v.show(f"{k}.lengths")} lengths: {joined(kinds)}, so one cage '
                f'does not suit them all')
    if rule == "P-03":
        if set(data) != {"type"} or run != "typed0" or v.get(f"z.{m}.piles") != 0:
            raise BuildError(f"{k}: P-03 is not on a type typed with no pile: {data}")
        return (f'{t}\'s number of piles is {v.show(f"z.{m}.piles")}, so its bars are listed for one pile, with totals '
                f'of zero')
    if rule == "V-01":
        # The core writes the finding on the cell of Pile count, and says its value is empty (BbsSummary.Item).
        on_cell = any(line.endswith(f"{v.named('col.pileCount')}: {issue['item']}") for line in dump["runs"][run]["summary"])
        kinds = [b.partition(":") for b in issue["blocks"]]
        if (set(data) != {"type", "field", "value", "min", "max", "whole"} or data["field"] != "PileCount"
                or not on_cell or "value empty" not in issue["item"]
                or data.get("whole") != "true" or [kind for kind, _, _ in kinds] != list(BLOCK_WORDS)
                or any(subject != m for _, _, subject in kinds)):
            raise BuildError(f"{k}: V-01 is not a blank Pile count that stops the type's bars: {issue['item']}")
        return (f'{t}\'s {v.show_name("col.pileCount")} is blank, and it must be a whole number from '
                f'{v.show(f"{k}.min")} to {v.show(f"{k}.max")}. The core stops {t}\'s '
                f'{joined([BLOCK_WORDS[kind] for kind, _, _ in kinds])}, and the sheet\'s {v.show_name("sheet.summary")} '
                f'says «{v.show_name(f"b.{m}.notWritten")}»')
    raise BuildError(f"{k}: the page has no words for {rule}: write them from what Issues.cs says it means")


def finding_items(dump: dict, run: str, v: Values) -> str:
    items = []
    for i, issue in enumerate(dump["runs"][run]["issues"]):
        k = f"find.{SHORT[run]}.{i}"
        items.append(f'<li class="finding" data-finding="{k}">{v.show_name(f"{k}.rule")} · '
                     f'{v.show_name(f"{k}.severity")}: {finding_words(dump, run, issue, k, v)}.</li>')
    return f'<ul class="note">{"".join(items)}</ul>'


def question(dump: dict, options_md: list[str], v: Values):
    """The page's title, its lead, and the question with its drawings, its notes and its options."""
    chosen, drawn_ok, drawn_rows, drawn_blank = recommend(dump)
    order = [chosen] + [n for n in FIGURE if n != chosen]
    letter_of = dict(zip(order, "ABC"))
    base = model(dump, v, letter_of)
    marks, case, counts = base["marks"], base["case"], base["counts"]
    for number in FIGURE:
        v.put(f"drawn.ok.{number}", drawn_ok[number])
    v.put("drawn.rows", drawn_rows)
    v.put("drawn.blank", drawn_blank)
    first, last = counts[0], counts[-1]

    def mark(m: str) -> str:
        return v.show_name(f"core.{m}")

    def n(count: int, tag: str = "span") -> str:
        return v.show(f"sweep.n.{count}", 0, tag)

    A, B, C = (letter_of[1], letter_of[2], letter_of[3])
    pp, mass, piles = (v.show(f"s.{case}.perPile", KG), v.show(f"s.{case}.mass", KG), v.show(f"s.{case}.piles"))

    title = "RebarX: a pile type's Mass per pile against its Mass, one question"
    q_title = (f'With one pile, {mark(case)}\'s row shows {v.show_name("col.perPile")} {pp} kg and '
               f'{v.show_name("col.mass")} {mass} kg, and {pp} × {piles} is not {mass}. '
               f'What should {v.show_name("col.perPile")} show?')

    intro = (
        f'<p>{mark(case)} has one pile in the sample, counted from its row in Piles. The BBS sheet prints its row in the '
        f'Mass by pile type table (<cite>RebarXBbs.cs:51, 75</cite>) as {v.show_name("col.member")} {mark(case)}, '
        f'{v.show_name("col.members")} {piles}, {v.show_name("col.perPile")} {pp} kg and {v.show_name("col.mass")} '
        f'{mass} kg (<cite>BbsMasses.cs:106-111</cite>). <cite>#1378 part 2</cite> would show the same two figures '
        f'after Pile count on the window\'s Pile types page (<cite>#1378 Q2</cite>). Multiplied out, {pp} × {piles} '
        f'is off from {mass} by {v.show(f"s.{case}.todayDiff", KG)} kg. <cite>#1449</cite>: '
        f'<q data-quote="1449:seen">A checker may read that as a wrong sum.</q></p>')

    # Why: the bars as the sheet prints them, and the type's row.
    bars = base["bars"]
    bar_cols = [
        Col(v.show_name("col.bbs.0", "tspan"), [mark(case).replace("span", "tspan")] * len(bars) + ["Added up"], align="start"),
        Col(v.show_name("col.bbs.1", "tspan"), [v.show_name(f"s.{case}.bar{i}.mark", "tspan") for i in range(len(bars))] + [""],
            align="start"),
        Col(v.show_name("col.bbs.2", "tspan"), [v.show_name(f"s.{case}.bar{i}.size", "tspan") for i in range(len(bars))] + [""],
            align="start"),
        Col(v.show_name("col.bbs.4", "tspan"), [v.show(f"s.{case}.bar{i}.inEach", 0, "tspan") for i in range(len(bars))] + [""]),
        Col(v.show_name("col.bbs.6", "tspan"), [v.show(f"s.{case}.bar{i}.length", 0, "tspan") for i in range(len(bars))] + [""],
            unit="mm"),
        Col(v.show_name("col.bbs.11", "tspan"), [v.show(f"s.{case}.bar{i}.mass", KG, "tspan") for i in range(len(bars))]
            + [v.show(f"s.{case}.mass", KG, "tspan")], unit="kg, as printed"),
        Col("Unrounded", [v.show(f"s.{case}.bar{i}.kgTotal", 3, "tspan") + "…" for i in range(len(bars))]
            + [v.show(f"s.{case}.kgTotal", 3, "tspan") + "…"], unit="kg, the core's"),
    ]
    row_cols = [
        Col(v.show_name("col.member", "tspan"), [mark(case).replace("span", "tspan")], align="start"),
        Col(v.show_name("col.members", "tspan"), [v.show(f"s.{case}.piles", 0, "tspan")]),
        Col(v.show_name("col.perPile", "tspan"), [v.show(f"s.{case}.perPile", KG, "tspan")], unit="kg"),
        Col(v.show_name("col.mass", "tspan"), [v.show(f"s.{case}.mass", KG, "tspan")], unit="kg"),
    ]
    adds = " + ".join(v.show(f"s.{case}.bar{i}.mass", KG) for i in range(len(bars)))
    why = (
        f'<figure><figcaption>{mark(case)} at one pile on the BBS sheet: its bars, then its row in the Mass by pile '
        f'type table</figcaption>'
        + svg_table(f"{case} bars at one pile", [Group("", bar_cols)], len(bars) + 1)
        + '<p></p>'
        + svg_table(f"{case} mass by type at one pile", [Group("", row_cols)], 1)
        + '</figure>'
        f'<div class="why"><p><strong>Why the two differ.</strong> Mass adds {mark(case)}\'s bars as the sheet prints '
        f'them: {adds} = {mass} kg (<cite>BbsMasses.cs:107</cite>). That is the rule the owner chose in '
        f'<cite>#610, step 4, Q4</cite>, which <cite>#659</cite> settled: <q data-quote="659:rule">Every total is the sum '
        f'of the rows as printed, so a checker who adds a column gets the printed total.</q> '
        f'<q data-quote="659:byType">The by-type table follows the same rule.</q> Mass per pile rounds the pile\'s '
        f'unrounded mass once: {v.show(f"s.{case}.kgPerPile", 3)}… kg prints as {pp} kg (<cite>BbsMasses.cs:110; '
        f'BbsSchedule.Kg, BbsSchedule.cs:159, to 0.1 kg, half away from zero</cite>). The two words and the unit are '
        f'<cite>#1378 Q2</cite>\'s: <span data-quote="1378:q2">«BBS words, kg (Recommended)». "Mass per pile" and '
        f'"Mass" in kg.</span></p></div>')

    def tspan_mark(m: str) -> str:
        return v.show_name(f"core.{m}", "tspan")

    def derived(cell: str) -> str:
        return f'<tspan font-style="italic">{cell}</tspan>'

    # The options on Pile types, at the drawn counts: Mass once, since no option changes it, then each option's Mass
    # per pile and the check a reader makes.
    def option_cols(letter: str, short: str) -> list[Col]:
        per, product, off, dots = [], [], [], []
        for m in marks:
            k = f"{Q}.{letter}.{short}.{m}"
            state = v.flagged(k)
            if state == "blank":
                per.append(BLANK_CELL)
                product.append(BLANK_CELL)
                off.append(v.show_flag(k, "tspan"))
                dots.append(None)
                continue
            per.append(v.show(f"{k}.perPile", KG, "tspan"))
            product.append(v.show(f"{k}.product", KG, "tspan"))
            off.append(f'{v.show_flag(k, "tspan")} {v.show_signed(f"{k}.diff", KG, "tspan")}')
            dots.append("ok" if state == "ok" else "bad")
        return [Col(v.show_name("col.perPile", "tspan"), per, unit="kg", wrap=1),
                Col("× count", product, unit="kg"),
                Col("Off by", off, unit="kg", dots=dots)]

    def pile_types(short: str, italic: bool, label: str) -> str:
        count_cells = [v.show(f"{short}.{m}.piles", 0, "tspan") for m in marks]
        if italic:
            count_cells = [derived(c) for c in count_cells]
        today = Group("Pile types today",
                      [Col(v.show_name("col.type", "tspan"), [tspan_mark(m) for m in marks], align="start"),
                       Col(v.show_name("col.pileCount", "tspan"), count_cells)])
        every = Group("Every option", [Col(v.show_name("col.mass", "tspan"),
                                           [v.show(f"{short}.{m}.mass", KG, "tspan") for m in marks], unit="kg")])
        groups = [today, every] + [Group(f"{letter} · recommended" if letter == "A" else letter,
                                         option_cols(letter, short)) for letter in "ABC"]
        return svg_table(label, groups, len(marks))

    def counts_of(short: str) -> str:
        return joined([f"{mark(m)} {v.show(f'{short}.{m}.piles')}" for m in marks])

    others = [m for m in marks if m != marks[0]]
    tables = (
        f'<p class="lead">Each option drawn on Pile types: {v.show_name("col.type")} and '
        f'{v.show_name("col.pileCount")} as the window shows them today; then {v.show_name("col.mass")}, drawn once '
        f'because no option changes it (on the sheet, and in the window after <cite>#1378 Q2</cite>, it comes after '
        f'{v.show_name("col.perPile")}); then each option\'s {v.show_name("col.perPile")} and the check a reader makes: '
        f'“× count” is Mass per pile × Pile count, rounded to the sheet\'s digits, and “Off by” is how far that is from '
        f'Mass. Two sets of counts, the sample\'s and concept <cite>v26</cite>\'s, neither from a real project, with A, B '
        f'and C side by side.</p>'
        f'<figure><figcaption>At the sample\'s counts: {counts_of("s")}, each counted from its rows in Piles '
        f'(<cite>TableEditorSamples.cs:64-71</cite>), so the window shows the count in italics '
        f'(<cite>RebarXDerived.TypeFallbacks</cite>).</figcaption>'
        + pile_types("s", True, "Pile types at the sample's counts") + '</figure>'
        f'<figure><figcaption>At concept <cite>v26</cite>\'s counts, typed: {counts_of("c")} '
        f'(<cite>v26.html:276-278</cite>). {mark(marks[0])}\'s count is also the one in '
        f'<cite>tools/rebarx/pile_model.py:571-581</cite> and <cite>tests/RebarX.UI.Tests/Fixtures.cs:103, 136</cite>. '
        f'Only {mark(marks[0])}\'s cage is <cite>v26</cite>\'s own: <cite>v26</cite>\'s '
        f'{joined([mark(m) for m in others])} are other cages (<cite>v26.html:277-278</cite>), so the page draws the '
        f'gallery\'s cages at <cite>v26</cite>\'s counts. Here {A}\'s figures are today\'s, and none of the three '
        f'multiplies out: {A}\'s fit at the sample\'s counts does not carry over, as <cite>#1449 -7948604416</cite> says: '
        f'<q data-quote="1449:holds">Option 1 holds for this data only.</q></figcaption>'
        + pile_types("c", False, "Pile types at concept v26's counts") + '</figure>')

    # What B adds, drawn where it would go: its line on the sheet, and Mass's description in the window. The columns'
    # names in its words are shown as the core heads them.
    names = {v.named(k): k for k in ("col.perPile", "col.mass", "col.members", "col.pileCount")}
    name_pattern = "|".join(re.escape(x) for x in sorted(names, key=len, reverse=True))

    def named_words(text: str) -> str:
        out, at = [], 0
        for found in re.finditer(name_pattern, text):
            out += [html.escape(text[at:found.start()]), v.show_name(names[found.group()], "tspan")]
            at = found.end()
        return "".join(out + [html.escape(text[at:])])

    def wrapped(text: str, width: float) -> list[str]:
        """The words in lines of at most `width` px, never broken inside a column's name."""
        lines = []
        for token in re.findall(rf"(?:{name_pattern})\S*|\S+", text):
            if lines and text_width(f"{lines[-1]} {token}") <= width:
                lines[-1] += f" {token}"
            else:
                lines.append(token)
        if " ".join(lines) != text:
            raise BuildError(f"B's words do not wrap back to themselves: {text!r}")
        return lines

    sheet_cols = [
        Col(v.show_name("col.member", "tspan"), [tspan_mark(m) for m in marks] + [v.show_name("s.totalWord", "tspan")],
            align="start"),
        Col(v.show_name("col.members", "tspan"), [v.show(f"s.{m}.piles", 0, "tspan") for m in marks] + [""]),
        Col(v.show_name("col.perPile", "tspan"), [v.show(f"{Q}.{B}.s.{m}.perPile", KG, "tspan") for m in marks] + [""]),
        Col(v.show_name("col.mass", "tspan"), [v.show(f"s.{m}.mass", KG, "tspan") for m in marks]
            + [v.show("s.total", KG, "tspan")]),
        Col(v.show_name("col.notCalculated", "tspan"), [""] * (len(marks) + 1), align="start"),
    ]
    window_cols = [
        Col(v.show_name("col.type", "tspan"), [tspan_mark(m) for m in marks], align="start"),
        Col(v.show_name("col.pileCount", "tspan"), [derived(v.show(f"s.{m}.piles", 0, "tspan")) for m in marks]),
        Col(v.show_name("col.perPile", "tspan"), [v.show(f"{Q}.{B}.s.{m}.perPile", KG, "tspan") for m in marks], unit="kg"),
        Col(v.show_name("col.mass", "tspan"), [v.show(f"s.{m}.mass", KG, "tspan") for m in marks], unit="kg"),
    ]
    tip = wrapped(f'{v.named("col.mass")}: {B_WINDOW}', 560)
    tip[0] = tip[0].partition(": ")[2]
    tip_lines = [(f'<tspan font-weight="600" font-style="normal">{v.show_name("col.mass", "tspan")}:</tspan> '
                  f'{named_words(tip[0])}', "added")] + [(named_words(line), "added") for line in tip[1:]]
    b_figure = (
        f'<p class="lead">What {B} adds, drawn where it would go, at the sample\'s counts. The words are this page\'s '
        f'draft, so the size of the change shows; <cite>#1378 part 2</cite> settles them, as its map says: '
        f'<q data-quote="1378:words">the words follow Q2. #296 stays paused.</q> (<cite>#1378 -7943814720</cite>) They '
        f'hold no number, so they stay true at every count, and they name the columns as the core heads them. {B}\'s '
        f'words are in colour and in italics.</p>'
        f'<figure><figcaption>On the BBS sheet: a line under the {v.show_name("sheet.byType")} title, as the '
        f'{v.show_name("sheet.schedule")} title has its units line (<cite>RebarXBbs.cs:73, 75; a block\'s lines, '
        f'ResultSheet.cs:145</cite>). Today that block has no line.</figcaption>'
        + svg_table("B's line on the BBS sheet", [Group("", sheet_cols)], len(marks) + 1,
                    above=((v.show_name("sheet.byType", "tspan"), "th"), (named_words(B_SHEET), "added")))
        + '</figure>'
        f'<figure><figcaption>In the window, on Pile types: the words become {v.show_name("col.mass")}\'s description, '
        f'which <cite>#1378</cite>\'s map puts <q data-quote="1378:description">Under the table, and in the header\'s '
        f'tooltip (title up to 32 characters, text up to 255)</q> (<cite>#1378 -7943814720, row 17</cite>), and they '
        f'fit (<cite>ColumnTip, TableEditorParts.cs:79-108</cite>). Today every description there reads '
        f'<code>[words pending #296]</code> (<cite>TableEditorParts.cs:15</cite>). Of today\'s columns only '
        f'{v.show_name("col.type")} and {v.show_name("col.pileCount")} are drawn, the counts in italics as worked out '
        f'from the rows in Piles.</figcaption>'
        + svg_table("B's words in the window", [Group("", window_cols)], len(marks), below=tuple(tip_lines))
        + '</figure>')

    # Cage's type line, the third place: #1299's part c line, with Mass per pile at its end where #1378's map puts it.
    def line_cell(letter: str, short: str, italic: bool) -> str:
        k = f"{Q}.{letter}.{short}.{case}"
        count = _count(v, f"{k}.piles", "pile", "piles", "tspan")
        cell = f'{tspan_mark(case)} · … · {derived(count) if italic else count}'
        # At a typed 0 every type is written alike, so the option's one mark there says whether the figure shows.
        if v.flagged(f"{Q}.{letter}.z" if short == "z" else k) != "blank":
            cell += f' · {v.show(f"{k}.perPile", KG, "tspan")} kg per pile'
        return cell

    line_cols = [Col("Option", list("ABC"), align="start")]
    for short, italic, head in (("s", True, f"{tspan_mark(case)} at the sample's count"),
                                ("c", False, f"{tspan_mark(case)} at the concept's count"),
                                ("z", False, f'{tspan_mark(case)} at a typed {v.show(f"z.{case}.piles", 0, "tspan")}')):
        line_cols.append(Col(head, [line_cell(letter, short, italic) for letter in "ABC"], align="start"))
    cage_figure = (
        f'<p class="lead">Cage\'s type line under each option, for {mark(case)}. The line is <cite>#1299</cite>\'s part '
        f'c, drawn today only in its mock, with Mass per pile added at its end where <cite>#1378</cite>\'s map puts it '
        f'(see the notes). “…” stands for the type\'s Diameter, Cover and Cage length, as in the map\'s own example; '
        f'a count worked out from the rows in Piles is in italics (<cite>11b775ec, RebarXContent.cs:972-1008; '
        f'ChoiceRow.cs:234</cite>). Where an option shows no Mass per pile, the line leaves the part out, as it leaves '
        f'out a blank Cage length; that is this page\'s reading. {A} is the recommended option.</p>'
        f'<figure><figcaption>{mark(case)}\'s line, as each option ends it</figcaption>'
        + svg_table(f"{case} Cage type line", [Group("", line_cols)], 3) + '</figure>')

    # The sweep: a strip for each option, recommended first, a row for each type.
    drawn = {m: {int(v.get(f"{short}.{m}.piles")) for short, _ in DRAWN} for m in marks}
    boxed = "; ".join(f'{mark(m)} {joined([v.show(f"{short}.{m}.piles") for short, _ in DRAWN])}' for m in marks)
    named = {1: "Mass ÷ piles", 2: "as today, with a line on why they differ", 3: "only over one pile"}
    strips = [
        f'<p class="lead">Every count from {n(first)} to {n(last)}, typed for all three types with no rows in Piles, '
        f'each run through the core: a strip for each option, a row for each type. ✓ multiplies out at the digits '
        f'shown, ✗ does not, and – shows no Mass per pile; the dots repeat ✓ and ✗ in colour. A box marks a type\'s '
        f'count drawn in the tables above: {boxed}.</p>']
    for number in order:
        letter = letter_of[number]
        rec = number == chosen
        strips.append(
            f'<figure><figcaption><strong>{letter}</strong> · {named[number]}{" · recommended" if rec else ""}'
            f'</figcaption>'
            + svg_strip(f"{letter} counts {first} to {last}", letter, rec, marks, counts, drawn, v) + '</figure>')

    z1 = marks[0]
    pick = [m for m in (marks[0], case)]
    moves = "; ".join(
        f'{mark(m)} reads ' + joined([f'{v.show(f"sw.option1.{m}.{c}.perPile", KG)} kg at {n(c)}' for c in counts[:3]]) + ' piles'
        for m in dict.fromkeys(pick))
    keeps = joined([f'{mark(m)} {v.show(f"sw.today.{m}.{first}.perPile", KG)}' for m in dict.fromkeys(pick)])
    notes = (
        '<ul class="note">'
        f'<li><strong>No option multiplies out at every count.</strong> <cite>#1449 -7948604416</cite> says so of any '
        f'rounding: <q data-quote="1449:noRounding">No rounding of Mass per pile multiplies out at every count.</q> '
        f'The strips show it for each option. {A}\'s figure is Mass ÷ piles, so it moves with the count: {moves}. {B} and {C} keep one figure wherever they show one: {keeps} kg. And, this '
        f'page\'s own reading, checked on every drawn row and every count of the sweep: wherever {B}\'s figure '
        f'multiplies out, {A}\'s is that same figure, since if Mass per pile × Pile count is Mass, then Mass ÷ Pile '
        f'count is that Mass per pile.</li>'
        f'<li><strong>At {v.show(f"z.{z1}.piles")} piles.</strong> A Pile count typed {v.show(f"z.{z1}.piles")} is '
        f'taken, with an Info for each type ({v.show_name("find.z.0.rule")}), and the sheet writes each type with '
        f'{v.show_name("col.mass")} {v.show(f"z.{z1}.mass", KG)} kg. {B}, as today, writes '
        f'{v.show_name("col.perPile")} {joined([v.show(f"z.{m}.perPile", KG) for m in marks])} kg beside it, and '
        f'{v.show(f"z.{z1}.perPile", KG)} × {v.show(f"z.{z1}.piles")} = {v.show(f"z.{z1}.product", KG)} multiplies '
        f'out. <cite>#1449, option 1</cite> gives no figure there: {v.show(f"z.{z1}.dividend", KG)} ÷ '
        f'{v.show(f"z.{z1}.divisor")} has no value, and <cite>#1449</cite> does not say what to show. This page adds '
        f'it: {A} shows no Mass per pile at {v.show(f"z.{z1}.piles")} piles, as {C} does, in the form the results '
        f'already use for a value the core cannot give. On the sheet the cell stays empty, as a stopped type\'s masses '
        f'are, and in the window <q data-quote="1378:dash">An en dash, muted, on the right.</q> (<cite>#1378 '
        f'-7943814720, row 15</cite>) {C} shows none, as the count is not over one. A blank Pile count with no rows in '
        f'Piles is refused under every option ({v.show_name("find.b.0.rule")}, an Error): the sheet leaves the type '
        f'out, with only {v.show_name(f"b.{z1}.notCalculated")} in {v.show_name("col.notCalculated")}, and its total '
        f'row reads {v.show_name("b.totalWord")}.</li>'
        f'<li><strong>Where Mass per pile shows.</strong> In three places, and each option changes all three alike. '
        f'<span data-surface="sheet">The BBS sheet</span>, {v.show_name("sheet.name")}, in its '
        f'{v.show_name("sheet.byType")} table (<cite>RebarXBbs.cs:17, 51, 75</cite>), which Calculate writes '
        f'(<cite>RebarXCalculate.cs:135-136</cite>): its {v.show_name("s.totalWord")} row adds the Mass column, '
        f'{v.show("s.total", KG)} kg at the sample\'s counts and {v.show("c.total", KG)} kg at <cite>v26</cite>\'s, and '
        f'no option changes it. <span data-surface="pileTypes">The window\'s Pile types page</span>, once <cite>#1378 '
        f'part 2</cite> adds the two columns after Pile count (<cite>#1378 Q2</cite>); today they are drawn only in '
        f'<cite>#1377</cite>\'s mock, which found the pair and never merges (<cite>mock/1377-grid-look-2 at 127d0e31, '
        f'RebarXContent.cs:690-693</cite>). <span data-surface="cageLine">Cage\'s type line</span>, which '
        f'<cite>#1378</cite> took back into its study (<cite>#1378 -7942198879</cite>; <cite>#1299 -7942744940</cite>), '
        f'with Mass per pile <q data-quote="1378:row4">At the end of 1299c\'s line, e.g. “… · 24 piles · 1,700.0 kg per '
        f'pile”</q> (<cite>#1378 -7943814720, row 4</cite>), once <cite>#1299</cite>\'s part c merges: the line shows '
        f'the figure beside the count with no Mass, so a reader multiplies it out against the sheet; drawn above for '
        f'{mark(case)}. Not on the '
        f'window\'s Bar schedule page, which shows each bar\'s Mass (<cite>BbsTable.cs:17-21</cite>), nor on the '
        f'drawing sheet, which prints mass by size only (<cite>#610, step 4, Q3</cite>).</li>'
        f'<li><strong>One rule for all three.</strong> For the window\'s two places <cite>#1378</cite>\'s map plans '
        f'<q data-quote="1378:helper">One helper rounds them as the sheet does</q> (<cite>#1378 -7943814720</cite>). '
        f'This page\'s reading, which no record settles: whichever option is chosen, that helper takes Mass per pile '
        f'from the sheet\'s one rule (<cite>BbsMasses.cs:110</cite>) and does not round the core\'s figure again. A '
        f'helper that rounds on its own is a second rule: a build that changed the sheet\'s rule alone, to {A}\'s figure, '
        f'would leave {mark(case)} at {v.show(f"s.{case}.perPile", KG)} kg on Pile types and on Cage\'s type line while the '
        f'sheet shows {v.show(f"{Q}.{A}.s.{case}.perPile", KG)} kg.</li>'
        f'<li><strong>The core\'s findings on each run</strong>, all of them: the rule and its level as the core names '
        f'them, then what the rule means (<cite>Issues.cs:139-144, 209-212, 223-228, 238-251</cite>) with the data the '
        f'core gave. At the sample\'s counts, on {mark(marks[1])}\'s pile levels, which change no mass:'
        + finding_items(dump, "sample", v)
        + f'At <cite>v26</cite>\'s counts, and at every count of the sweep: none. At {v.show(f"z.{z1}.piles")} piles, '
        f'typed:' + finding_items(dump, "typed0", v)
        + 'With Pile count blank and no rows in Piles:' + finding_items(dump, "blank", v) + '</li>'
        '</ul>')
    if dump["runs"]["concept"]["issues"]:
        raise BuildError("v26's counts gave findings: show them")
    if any(i["rule"] != dump["runs"]["typed0"]["issues"][0]["rule"] for i in dump["runs"]["typed0"]["issues"]) or \
            any(i["rule"] != dump["runs"]["blank"]["issues"][0]["rule"] for i in dump["runs"]["blank"]["issues"]):
        raise BuildError("the no-pile runs gave more than one rule: rewrite the note on them")
    if any(i["data"].get("type") != marks[1] for i in dump["runs"]["sample"]["issues"]):
        raise BuildError("the sample's findings are not all on one type's piles: rewrite the note on them")

    # Each option's outcome, short, since the owner reads it again in the question tool: the case's row at the sample's
    # counts (the only row an option changes there), the sweep's count for each type, and one clause for 0 piles. The
    # rows at v26's counts, alike under every option, are drawn in the tables; the three places are named once, in the
    # notes.
    def case_row(letter: str) -> str:
        k = f"{Q}.{letter}.s.{case}"
        state = v.flagged(k)
        if state == "blank":
            return (f'no {v.show_name("col.perPile")} ({v.show_flag(k)}) beside {v.show_name("col.mass")} '
                    f'{v.show(f"{k}.mass", KG)}')
        text = f'{v.show(f"{k}.perPile", KG)} × {v.show(f"{k}.piles")} = {v.show(f"{k}.product", KG)}'
        return f'{text} {v.show_flag(k)}' if state == "ok" else f'{text} against {v.show(f"{k}.mass", KG)} {v.show_flag(k)}'

    def swept(letter: str) -> str:
        # Each option's misses beside its hits (ask-rules R2-1 of round 2): a hit alone reads as a fix, and the
        # owner answers from these lines. A blank count is said, and tied to the one count the model leaves blank.
        k = f"{Q}.{letter}.sweep"
        text = (f'Over counts {n(first)} to {n(last)} it multiplies out at {joined([v.show(f"{k}.{m}.ok") for m in marks])} '
                f'counts for {joined([mark(m) for m in marks])} and is off at '
                f'{joined([v.show(f"{k}.{m}.off") for m in marks])}')
        blanks = [v.get(f"{k}.{m}.blank") for m in marks]
        if any(blanks):
            if set(blanks) != {1} or any(v.flagged(f"{k}.{m}.{first}") != "blank" for m in marks):
                raise BuildError(f"{letter} leaves a count other than {first} blank: rewrite its sweep line")
            text += f', showing none at {n(first)} pile'
        return text

    def at_zero(letter: str) -> str:
        k = f"{Q}.{letter}.z"
        if v.flagged(k) == "blank":
            return (f'At {v.show(f"{k}.piles")} piles no type shows a {v.show_name("col.perPile")} '
                    f'({v.show_flag(k)}), beside {v.show_name("col.mass")} {v.show(f"{k}.mass", KG)}')
        return (f'At {v.show(f"{k}.piles")} piles every type reads {v.show_name("col.perPile")} × '
                f'{v.show(f"{k}.piles")} = {v.show(f"{k}.product", KG)} {v.show_flag(k)}')

    def outcome(number: int, letter: str) -> str:
        if number == 1:
            return (f'Mass per pile becomes Mass ÷ Pile count, rounded as the sheet rounds. At the sample\'s counts only '
                    f'{mark(case)} changes: {case_row(letter)}. {swept(letter)}. {at_zero(letter)}: this page\'s '
                    f'addition, as <cite>#1449</cite> gives none.')
        if number == 2:
            return (f'Both figures stay as today, and one line of words says why they differ, on the sheet and in the '
                    f'window (this page\'s draft, drawn on the page). {mark(case)} stays {case_row(letter)}. '
                    f'{swept(letter)}. {at_zero(letter)}.')
        return (f'Mass per pile is left blank where Pile count is not over one, and stays as today elsewhere. At the '
                f'sample\'s counts only {mark(case)} changes: {case_row(letter)}. {swept(letter)}. {at_zero(letter)}.')

    def titled(number: int, letter: str) -> str:
        k = f"{Q}.{letter}.s.{case}"
        if number == 1:
            return (f'Mass ÷ piles: {mark(case)} reads {v.show(f"{k}.perPile", KG)} × {v.show(f"{k}.piles")} = '
                    f'{v.show(f"{k}.product", KG)} kg')
        if number == 2:
            return (f'As today, with a line on why they differ: {mark(case)} reads {v.show(f"{k}.perPile", KG)} × '
                    f'{v.show(f"{k}.piles")} against {v.show(f"{k}.mass", KG)} kg')
        return f'Only over one pile: {mark(case)} shows no Mass per pile beside {v.show(f"{k}.mass", KG)} kg'

    if chosen == 1:
        moved = joined([v.show(f"sw.option1.{case}.{c}.perPile", KG) for c in counts[:3]])
        reason = (
            f'<strong>Why {A}</strong>, this session\'s own reading: it multiplies out on {v.show("drawn.ok.1")} of the '
            f'{v.show("drawn.rows")} drawn rows, {B} on {v.show("drawn.ok.2")}, and {C} on {v.show("drawn.ok.3")} with '
            f'{v.show("drawn.blank")} left blank. From {n(first)} to '
            f'{n(last)} piles it multiplies out at every count where {B} does, and at one pile too: <q data-quote="1449:oneExact">Option 1 '
            f'makes every one-pile row exact, since Mass ÷ 1 = Mass.</q> (<cite>#1449 -7948604416</cite>) Both its '
            f'figures come from the printed masses, as Mass does under <cite>#659</cite>. Its cost: the figure moves '
            f'with the count, {mark(case)} reading {moved} kg at {joined([n(c) for c in counts[:3]])} piles.')
        if v.get("drawn.ok.2") != v.get("drawn.ok.3"):
            raise BuildError("B and C multiply out on different numbers of drawn rows: rewrite the reason")
        c_blank = sum(1 for _, run in DRAWN for t in dump["runs"][run]["types"] if t[FIGURE[3]] is None)
        if c_blank != v.get("drawn.blank") or c_blank != 1:
            raise BuildError("the drawn blanks are not C's one row: rewrite the reason")
    else:
        reason = (
            f'<strong>Why {A}</strong>, this session\'s own reading of the counts drawn here; no record decides it. At '
            f'the drawn counts it multiplies out on {v.show(f"drawn.ok.{chosen}")} of {v.show("drawn.rows")} rows, '
            f'and the option that makes Mass per pile Mass ÷ piles on {v.show("drawn.ok.1")}.')

    options = []
    for number in order:
        letter = letter_of[number]
        options.append(Option(number, letter, titled(number, letter), options_md[number - 1], outcome(number, letter),
                              recommended=number == chosen, reason=reason if number == chosen else ""))
    check_options(Q, options)

    v.name(f"page.{Q}", Q)
    body = (f'<section class="question"><h2 id="{Q}">{v.show_name(f"page.{Q}")} · {q_title}</h2>{intro}{why}{tables}'
            f'{b_figure}{cage_figure}{"".join(strips)}{notes}<div class="options">{"".join(card(Q, o) for o in options)}</div></section>')

    lead = (
        '<p class="lead">Every number below is RebarX\'s core\'s, printed from <code>dump.json</code> by '
        '<code>build.py</code> and asserted against it. Only the pile counts change between the runs. Xadd-in has no '
        'mbi-ask profile, so this page names the model it was built from.</p>'
        '<ul class="lead">'
        '<li><strong>Model:</strong> RebarX\'s core at main <code>8c1770f6</code>, run as the window runs it '
        '(<cite>RebarXDrawingTab.ReadOf, RebarXDrawingTab.cs:178-186</cite>) by the throwaway test '
        '<code>DumpMasses1449.cs</code>; the masses by the sheet\'s own code (<cite>BbsSchedule.Of, BbsMasses.Of</cite>), '
        'each rounded by <cite>BbsSchedule.Kg, BbsSchedule.cs:159</cite>. The figure of <cite>#1449, option 1</cite>, '
        'Mass ÷ piles, and every product and difference below, are worked out in that test with the same rounding, '
        'never on this page.</li>'
        '<li><strong>Inputs:</strong> the gallery\'s samples, typed in the test from '
        '<cite>tools/gallery/TableEditorSamples.cs:35-71, 145-150</cite> and '
        '<cite>tools/gallery/RebarXScenarios.cs:189-195</cite>, read through the platform\'s own read path. The counts: '
        'the sample\'s own, each type counted from its rows in Piles; concept <cite>v26</cite>\'s Pile count; and every '
        f'count from {n(first)} to {n(last)}. A count is typed into Pile count with the type\'s rows in Piles removed, '
        'since a type with rows there is counted from them (<cite>PileScheduleBuilder.cs:213-230</cite>).</li>'
        '<li><strong>Record:</strong> <cite>#1449</cite>, its body and comments word for word in <code>1449.md</code>; '
        'the options below are its three, quoted. The choice is <cite>#1378 part 2</cite>\'s, which waits on it '
        '(<cite>#1378 -7948605751</cite>).</li>'
        '</ul>'
        '<p class="lead">The tables are drawn plainly. Their look in the window is <cite>#1377</cite>\'s, and the owner '
        'has answered it (<cite>#1377 -7954101384, -7954919905</cite>). A derived value, such as a count worked out from '
        'the rows in Piles or a result, is italic and muted, and a number sits on the right, under its header '
        '(<cite>#1377 row 9, -7955937015</cite>). The unit '
        'goes in the header, <span data-quote="1377:q2">«A: headers only (Rec.)»</span> (<cite>#1377 Q2</cite>), so '
        '<cite>#1378</cite>\'s two columns read <span data-quote="1377:headers">«Mass per pile (kg)», «Mass (kg)»</span> '
        '(<cite>#1377 -7952938895, row 16</cite>); <q data-quote="1377:excel">Excel\'s headers stay words.</q> Here a '
        'worked-out count is in italics, as the window shows it today, and every other value is upright. A units row '
        'stands for the unit in the window\'s header, and on the sheet for the line under the '
        f'{v.show_name("sheet.schedule")} title (<cite>RebarXBbs.cs:45, 73</cite>).</p>'
        f'<p class="lead">Numbers are written as RebarX prints them: the sheet\'s masses in its format '
        f'{v.show_name("fmt.mass", "code")}, with no thousands separator (<cite>BbsMasses.cs:57-58</cite>). In the '
        'window, separators are <cite>#1395</cite>\'s question, which so far names only the mm columns: '
        '<q data-quote="1378:separators">Thousands separators belong to #1395.</q> (<cite>#1378 -7943814720</cite>)</p>')
    return title, lead, (Q, plain(q_title), body, options), base["findings"]


# ---- writing it --------------------------------------------------------------------------

SOURCES_TEXT: dict[str, str] = {}


def render(dump: dict) -> tuple[str, Values, dict, tuple]:
    """The finished page, unchecked, with what it was built from."""
    for name, path in SOURCES.items():
        SOURCES_TEXT[name] = pathlib.Path(path).read_text(encoding="utf-8")
    options_md = issue_options(SOURCES_TEXT["1449"])
    values = Values()
    title, lead, section, findings = question(dump, options_md, values)
    page = TEMPLATE.read_text(encoding="utf-8")
    for name, text in {
        "LANG": LANG, "DIR": DIR, "PAGE_TITLE": html.escape(plain(title)),
        "TITLE": title, "LEAD": lead, "QUESTIONS": section[2],
        "WARNINGS": "",
        "LAYOUT_CHECK": LAYOUT_CHECK.read_text(encoding="utf-8").strip(),
    }.items():
        if "{{" + name + "}}" not in page:
            raise BuildError(f"the template has no {{{{{name}}}}}")
        page = page.replace("{{" + name + "}}", text)
    left = sorted(set(re.findall(r"\{\{\w+\}\}", page)))
    if left:
        raise BuildError(f"the template still holds {left}")
    return page, values, findings, section


QUOTES = {"1449:option1", "1449:option2", "1449:option3", "1449:seen", "1449:holds", "1449:noRounding", "1449:oneExact",
          "659:rule", "659:byType", "1378:q2", "1378:dash", "1378:description", "1378:words", "1378:row4", "1378:helper",
          "1378:separators", "1377:q2", "1377:headers"}
# Every place that shows Mass per pile, which the page must name (#1378 -7943814720, rows 1, 2 and 4; -7942198879).
SURFACES = {"sheet": "the BBS sheet's Mass by pile type table", "pileTypes": "the window's Pile types page",
            "cageLine": "Cage's type line"}


def check_page(page: str, values: Values, findings: dict) -> dict:
    return check(page, values, findings, SOURCES_TEXT, QUOTES, SURFACES)


def build(dump_path: pathlib.Path, out: pathlib.Path) -> tuple[list[dict], dict]:
    """Write the page and question.json, checked, and return the question and what the check read."""
    out = pathlib.Path(out)
    asked_path = out.with_name("question.json")
    # A build that fails leaves no page, since the layout pass and the publish read this path; so what is there is
    # removed first, and only once it is known to be a page.
    if out.suffix.lower() != ".html":
        raise BuildError(f"--out {out} is not an .html page")
    builder_files = [dump_path, TEMPLATE, LAYOUT_CHECK, __file__, *SOURCES.values()]
    for target in (out, asked_path):
        if target.exists() and any(pathlib.Path(p).exists() and os.path.samefile(target, p) for p in builder_files):
            raise BuildError(f"{target} is the dump, a source or one of the builder's own files")
    out.unlink(missing_ok=True)
    asked_path.unlink(missing_ok=True)
    dump = load_dump(dump_path)
    page, values, findings, section = render(dump)
    counted = check_page(page, values, findings)
    name, q_title, _, options = section
    asked = [for_the_question(name, q_title, options)]
    out.write_text(page, encoding="utf-8", newline="\n")
    asked_path.write_text(json.dumps(asked, ensure_ascii=False, indent=1) + "\n", encoding="utf-8", newline="\n")
    return asked, counted


# ---- planted errors ------------------------------------------------------------------------
#
# Each plant changes the finished page, the options or the dump in one place, and the check must refuse it.

def _once(page: str, old: str, new: str) -> str:
    if page.count(old) < 1:
        raise BuildError(f"the plant found nothing to change: {old!r}")
    return page.replace(old, new, 1)


def _drop_all(page: str, pattern: str) -> str:
    changed, count = re.subn(pattern, "", page)
    if not count:
        raise BuildError(f"the plant found nothing to drop: {pattern}")
    return changed


def _drop_card(page: str, letter: str) -> str:
    found = re.search(rf'<article class="option[^"]*" id="{Q}-{letter}">.*?</article>', page)
    if not found:
        raise BuildError(f"the plant found no card {letter}")
    return page[:found.start()] + page[found.end():]


def plant(dump_path: pathlib.Path) -> list[str]:
    dump = load_dump(dump_path)
    page, values, findings, section = render(dump)
    check_page(page, values, findings)
    key = f'data-key="{Q}.A.s.P3.perPile">'
    shown = re.search(re.escape(key) + r"([^<]*)<", page).group(1)
    wrong = "177.2" if shown != "177.2" else "177.3"
    plants = [
        ("a wrong value", lambda p: _once(p, key + shown + "<", key + wrong + "<")),
        ("a typed number", lambda p: _once(p, '<div class="options">', '<p>The two tables weigh 5166.0 kg.</p><div class="options">')),
        ("a dropped option", lambda p: _drop_card(p, "C")),
        ("an altered quote", lambda p: _once(p, "from the printed masses", "from the rounded masses")),
        ("an altered name", lambda p: _once(p, 'data-name="core.P3">P3<', 'data-name="core.P3">P4<')),
        ("a flipped mark", lambda p: _once(p, f'data-flag="{Q}.A.s.P3">✓<', f'data-flag="{Q}.A.s.P3">✗<')),
        ("A's output at 0 piles dropped", lambda p: _drop_all(p, rf'<span data-flag="{Q}\.A\.z">[^<]*</span>')),
        ("Cage's type line left unnamed", lambda p: _once(p, ' data-surface="cageLine"', "")),
        ("a code term", lambda p: _once(p, '<div class="options">', '<p>The count reads value NaN.</p><div class="options">')),
        ("a thousands separator on the sheet",
         lambda p: _once(p, 'data-key="s.total">5166.0</tspan>', 'data-key="s.total">5,166.0</tspan>')),
        ("the separators given to #1377 again",
         lambda p: _once(p, '<div class="options">', '<p>The thousands separators are <cite>#1377</cite>\'s study.</p>'
                                                    '<div class="options">')),
        # The earlier build's words, which the owner's #1377 answers overtook (#1377 -7954101384, -7954919905).
        ("the look called #1377's open study again",
         lambda p: _once(p, '<div class="options">', '<p>Their look is <cite>#1377</cite>\'s study, not this page\'s: '
                                                    'the italics, the alignment, and where the unit goes (the units row '
                                                    'here stands for the description line).</p><div class="options">')),
        ("the owner's #1377 answer dropped", lambda p: _drop_all(p, r'<span data-quote="1377:q2">[^<]*</span>')),
    ]
    told = []
    failed = []
    for name, change in plants:
        try:
            check_page(change(page), values, findings)
        except BuildError as error:
            told.append(f"{name}: refused: {str(error).splitlines()[-1].strip() if len(str(error).splitlines()) == 2 else ' | '.join(l.strip() for l in str(error).splitlines()[1:])}")
            continue
        failed.append(name)
    # B's words before they are drawn: one character over Excel's input message, and a number in the sheet's line.
    for name, words in (("B's window words one character over Excel's limit",
                         {"window": B_WINDOW.ljust(TIP_TEXT + 1, ".")}),
                        ("a number in B's sheet line", {"sheet": B_SHEET + f" {values.get('s.P3.perPile'):.1f}"})):
        try:
            b_words(values, **words)
        except BuildError as error:
            told.append(f"{name}: refused: {error}")
        else:
            failed.append(name)
    # An option dropped from the question itself, before any page is drawn.
    options = section[3]
    try:
        check_options(Q, options[:2])
    except BuildError as error:
        told.append(f"an option dropped from the question: refused: {error}")
    else:
        failed.append("an option dropped from the question")
    # A sheet whose Mass column groups thousands: the page would draw separators the sheet prints, so it must stop.
    grouped = copy.deepcopy(dump)
    grouped["byTypeFormats"][grouped["byTypeColumns"].index("Mass")] = "#,##0.0"
    try:
        render(grouped)
    except BuildError as error:
        told.append(f"a sheet format that groups thousands: refused: {error}")
    else:
        failed.append("a sheet format that groups thousands")
    # At a typed 0 one mark speaks for every type under each option: a type written otherwise must stop the build, not
    # hide behind the others' mark. Here P2's figure under B no longer multiplies out.
    odd = copy.deepcopy(dump)
    p2 = next(t for t in odd["runs"]["typed0"]["types"] if t["mark"] == "P2")
    p2["today"] = {**p2["today"], "ok": False, "product": 0.1, "diff": 0.1}
    try:
        render(odd)
    except BuildError as error:
        told.append(f"one type written otherwise at a typed 0: refused: {error}")
    else:
        failed.append("one type written otherwise at a typed 0")
    # A dump of another main.
    other = copy.deepcopy(dump)
    other["model"]["main"] = "0" * 40
    probe = HERE / "plant-dump.json"
    probe.write_text(json.dumps(other), encoding="utf-8")
    try:
        load_dump(probe)
    except BuildError as error:
        told.append(f"a dump of another main: refused: {error}")
    else:
        failed.append("a dump of another main")
    finally:
        probe.unlink(missing_ok=True)
    if failed:
        raise BuildError("these plants passed the check: " + ", ".join(failed))
    return told


def main(argv: list[str] | None = None) -> int:
    for stream in (sys.stdout, sys.stderr):
        if hasattr(stream, "reconfigure"):
            stream.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--dump", type=pathlib.Path, default=HERE / "dump.json",
                        help="what DumpMasses1449.cs wrote from RebarX's core")
    parser.add_argument("--out", type=pathlib.Path, required=True, help="the page to write, beside this builder")
    parser.add_argument("--plant", action="store_true", help="also plant errors, each of which the check must refuse")
    args = parser.parse_args(argv)
    try:
        asked, counted = build(args.dump, args.out)
        print(f"checked {counted['numbers']} numbers, {counted['names']} names, {counted['quotes']} quotes, "
              f"{counted['marks']} marks, {counted['findings']} findings, {counted['surfaces']} places")
        recommended = asked[0]["options"][0]["label"]
        print(f"wrote {args.out.name} and question.json; recommended: {recommended}")
        if args.plant:
            for line in plant(args.dump):
                print(f"plant {line}")
            print("every plant refused")
    except BuildError as error:
        print(f"no page written: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())

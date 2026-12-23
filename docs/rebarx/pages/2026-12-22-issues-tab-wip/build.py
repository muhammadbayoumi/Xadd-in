"""#1438's owner page (mbi-design stage 6): RebarX's Issues tab, six questions, concept v26's five differences the
owner judges (#1644), and the rows to review.

    python -I build.py --shots shots --record record --extra extra --mock "mock/1438-issues at <sha>" --out index.html

The model is the window itself. Every picture is a gallery capture of the mock-up branch (mock/1438-issues, never
merges), composed by compose.py into shots/ with shots.json, which names the captures each image was made of. Every
question, option, sheet row and review line is quoted from the study's record on #1438, copied word for word into
record/ (one file per comment, named in RECORD). The extra folder holds the pictures that are not gallery states:
Q5's and Q6's close-ups, cut from the same captures at their own pixels (crop_q5.py, q6_supabase.py), and the concept
pairs, v26's render beside the same captures (concept-v26/compose.py).

It writes no page while a check fails:
  - every picture shots.json lists is on the page, every picture on the page is in shots.json, each made of both
    sizes, all captured at one scale;
  - every quoted passage stands word for word in the record file it names;
  - every number in the page's own words is tied to a value the builder read (data-v) and shows that value;
  - there are six questions and the five differences D3, D8, D9, D10 and D11, each with the recommended option first and
    only one recommended;
  - every close-up and concept picture is on the page, once;
  - every row the page shows for review exists in the reference sheet.
"""
from __future__ import annotations

import argparse
import html
import json
import pathlib
import re
import sys
from html.parser import HTMLParser

HERE = pathlib.Path(__file__).resolve().parent
TEMPLATE = HERE / "page.html"
LAYOUT_CHECK = HERE / "overlap.js"

# The record's comments on #1438, copied word for word (gh api repos/muhammadbayoumi/Xadd-in/issues/comments/<id>).
RECORD = {
    "stage12": "stages 1 and 2, the intake and the reference map, -7954925170",
    "stage4": "stage 4, the mock-up and the reference sheet, -7957193458",
    "stage5": "stage 5, the review and the questions, -7981731815",
}
# The reference sheet's rows as they stand after round 7 (full_sheet.py): round 3 added 4a to 4c, round 4 split 5, 19
# and 20, round 6 added 31, and round 7 added 6a and folded row 7 into row 2.
SHEET_ROWS = ["1", "2", "3", "4", "4a", "4b", "4c", "5a", "5b", "6", "6a", "8", "9", "10", "11", "12", "13", "14", "15",
              "16", "17", "18", "19a", "19b", "20a", "20b", "21", "22", "23", "24", "25", "26", "27", "28", "29", "30", "31"]
THEMES = [("clay-light", "Clay light"), ("clay-dark", "Clay dark"), ("mint-light", "Mint light"), ("mint-dark", "Mint dark"),
          ("contrast", "the contrast theme")]
# Each composed state, as its caption names it. The option states name the question and the option's letter as the
# record gives them (OPTION_PICTURES below), so a caption and its section agree.
STATES = {
    "list": "the list, as #1599 builds it", "empty": "no issues", "long": "the longest text",
    "checking": "while the checks run (Q6 A)", "failed": "the checks failed",
    "failed-values": "the checks failed, over a finding of the tables' own checks",
    "failed-none": "the checks failed, nothing listed", "today-failed": "today, when the checks fail (to compare)",
    "no-answer": "the checks taking long", "keys-no-answer-x": "that note closed from the keys",
    "never-read": "the tables never read",
    "press-keyless": "a row with a blank key pressed", "note-edit": "a press while a typed value is refused",
    "note-hidden": "a press on a Cage row whose type is blank",
    "note-hidden-real": "the same, after a type is deleted from Pile types",
    "cage-note": "a press on a zone while Pile types holds no type", "saved": "the status line with Saved",
    "thousand": "a thousand findings", "many": "three hundred findings", "many-edit": "three hundred findings, after an edit",
    "tick": "focus on a row, before a fix in the table",
    "tick-fixed": "the same, after the fix: focus stays in the list",
    "tick-none": "the last listed issue fixed: focus goes to the Issues tab",
    "press": "a row pressed: its cell selected", "press-expanded": "a row pressed in the widened pane",
    "gone": "a press whose row is gone", "counts": "the counts' words", "hover": "a hovered row",
    "keys": "the keys on the list: Down, Up, End, Home", "keys-enter": "Enter on a row: its cell",
    "keys-space": "Space on a row: its cell", "keys-shift-tab": "Shift+Tab from the list",
    "keys-check-again": "Check again from the keys",
    "q1b": "Q1 B, Supabase's rows", "q1b-detail": "Q1 B, a row's detail open",
    "q1c": "Q1 C, the concept's table", "q1c-wide": "Q1 C, in the widened pane",
    "q2a": "Q2 A, no count: Claude's tabs", "q2c": "Q2 C, Fluent's InfoBadge, in red",
    "q2d": "Q2 D, the count in Supabase's words",
    "q3b": "Q3 B, the counts with Info", "q3b-counts": "Q3 B, its longest status",
    "q3c": "Q3 C, errors only", "q3c-stock": "Q3 C, warnings alone give no count",
    "q4b": "Q4 B, words written for the window", "native": "Q5 B, the grid's own drawing",
    "native-focused": "Q5 B, focused, with the focus cues shown", "q6b": "Q6 B, Windows' own progress bar",
    "q6c": "Q6 C, the Advisor panel's three bars",
    "d8-tip": "D8 B, the first row's sign with its tooltip open", "d8-line": "D8 A, concept v26's phrase on every row",
    "d9-source": "D9 A, D8 A's line and the rule's source on every row",
    "d8-none": "D8 A at an Error that stops no output (the minimum clear spacing typed out of its range)",
    "warnings": "D3 A with Warnings alone: the status's Warning sign and its words",
    "d11a": "D11 A, Fluent's success colour", "d11b": "D11 B, v26's own green", "d11c": "D11 C, Clay's info sign",
    "marked": "the list, marked", "empty-marked": "no issues, marked", "checking-marked": "while the checks run, marked",
    "failed-marked": "the checks failed, marked",
}
PLAIN = {
    "q1": ("How each issue is shown in the list.", "Every issue in full, wrapped over several lines. Fewer fit on the screen, and nothing is cut or hidden."),
    "q2": ("Whether the Issues tab shows a number.", "No number on the tab. The status line at the bottom always says how many there are."),
    "q3": ("What the number counts.", "Errors and Warnings. Notes marked Info are listed and not counted. The Checks column on Pile types follows the same answer."),
    "q4": ("Whose words the issues use.", "The checks' own words for now, code names included, until the paused wording plan resumes."),
    "q5": ("Whether we draw the rows or Windows does.", "We draw them, so they match the rest of the window and long lists open without a freeze."),
    "q6": ("What shows while the checks run.", "The same grey bars the pages show while they load."),
    "d3": ("How the status line counts.", "Errors and Warnings, each named, with a sign for the worse of the two."),
    "d11": ("Whether \"no errors\" gets a green mark.", "Yes, a green check sign, in Windows' own green."),
    "d8": ("Whether each issue says what happens if you leave it.", "Yes, one line on each, such as \"Stops the outputs it feeds\"."),
    "d9": ("Whether each issue names its rule's source.", "Yes, one more line on each. The sources are still to be written."),
    "d10": ("How you go from an issue to its cell.", "Click anywhere on the issue. The concept has a button at the end of each row."),
}
TITLES = {"1": "The rows", "2": "The tab's count", "3": "What the counts count", "4": "The titles' words",
          "5": "How the rows are drawn", "6": "While the checks run"}
HEADERS = {"1": "Q1 Rows", "2": "Q2 Count", "3": "Q3 Counts", "4": "Q4 Words", "5": "Q5 Drawing", "6": "Q6 Loading"}  # the question tool's chips, 12 at most
# The Clay light pictures each option is drawn on (the option's letter as the record gives it).
OPTION_PICTURES = {
    ("1", "A"): ["list", "long"], ("1", "B"): ["q1b", "q1b-detail"], ("1", "C"): ["q1c", "q1c-wide"],
    ("2", "A"): ["q2a"], ("2", "B"): ["list"], ("2", "C"): ["q2c"], ("2", "D"): ["q2d"],
    ("3", "A"): ["list", "counts"], ("3", "B"): ["q3b", "q3b-counts"], ("3", "C"): ["q3c", "q3c-stock"],
    ("4", "A"): ["list"], ("4", "B"): ["q4b"],
    ("5", "A"): ["list", "hover"], ("5", "B"): ["native", "native-focused"],
    ("6", "A"): ["checking"], ("6", "B"): ["q6b"], ("6", "C"): ["q6c"],
}
# Rows shown for review, each with the states it is seen in.
REVIEW = [("11", ["empty"]), ("13", ["failed-none"]), ("17", ["long"]), ("18", ["list"]), ("24", ["no-answer"]),
          ("26", ["tick-none"]), ("29", ["never-read"]), ("30", ["counts"])]
MARKED = ["marked", "empty-marked", "checking-marked", "failed-marked"]
# Close-ups shown under a question's words (extra/), each with its caption. No digits in the words: a number on the page
# must be a value the builder read.
CLOSE_UPS = {
    "5": [("q5-crop.png", "Q5 at the capture's own pixels, Z-02's row focused: A's ring on the left, B's dotted "
                          "rectangle on the right")],
    "6": [("q6-supabase.png", "Q6 C side by side: Supabase's Advisor bars as they shimmer, drawn from its CSS in Clay "
                              "light's colours, then C as captured")],
}
# The concept check's pictures (#1644): v26 on the left, #1599 on the right, at the same size and scale.
CONCEPT = [("concept-issues-light-1100x640.webp", "Clay light", "big"),
           ("concept-issues-light-600x400.webp", "Clay light", "small"),
           ("concept-issues-dark-1100x640.webp", "Clay dark", "big"),
           ("concept-empty-light-1100x640.webp", "Clay light, no issues", "big")]
CONCEPT_HEADING = "## Concept v26's differences"
DIFFS = ["3", "11", "8", "9", "10"]
DIFF_TITLES = {"3": "The status line's count", "11": "v26's green", "8": "If it stands", "9": "Source", "10": "The row's action"}
DIFF_HEADERS = {"3": "D3 Status", "11": "D11 Green", "8": "D8 Stands", "9": "D9 Source", "10": "D10 Action"}
# The Clay light pictures a difference's option is drawn on, where the concept pairs above don't draw it in the rows' form.
DIFF_PICTURES = {("3", "A"): ["warnings"], ("8", "A"): ["d8-line", "d8-none"], ("8", "B"): ["d8-tip"], ("9", "A"): ["d9-source"],
                 ("11", "A"): ["d11a"], ("11", "B"): ["d11b"], ("11", "C"): ["d11c"], ("11", "D"): ["empty"]}


def squeeze(text: str) -> str:
    return re.sub(r"\s+", " ", text).strip()


def plain_md(md: str) -> str:
    """The words of a markdown passage as a reader sees them: no emphasis marks, no code ticks."""
    return re.sub(r"\*\*|`", "", md)


def inline(md: str) -> str:
    out = html.escape(md, quote=False)
    out = re.sub(r"`([^`]+)`", r"<code>\1</code>", out)
    return re.sub(r"\*\*(.+?)\*\*", r"<strong>\1</strong>", out)


def quote(md: str, src: str, tag: str = "span") -> str:
    return '<%s class="quote" data-src="%s">%s</%s>' % (tag, src, inline(md), tag)


def blocks(md: str) -> list[str]:
    return [b.strip("\n") for b in re.split(r"\n\s*\n", md) if b.strip()]


def render(block: str, src: str) -> str:
    """One markdown block of the record as HTML: a table, a list (two levels) or a paragraph, each passage quoted."""
    lines = block.splitlines()
    first_item = next((i for i, l in enumerate(lines) if l.startswith("- ")), None)
    if first_item:  # a lead line, such as "**Classes:**", then its list
        return render("\n".join(lines[:first_item]), src) + render("\n".join(lines[first_item:]), src)
    if lines[0].startswith("|"):
        rows = [[c.strip() for c in l.strip().strip("|").split(" | ")] for l in lines if not re.match(r"^\|[-| ]+\|$", l)]
        head = "".join("<th>%s</th>" % quote(c, src) for c in rows[0])
        body = "".join("<tr>%s</tr>" % "".join("<td>%s</td>" % quote(c, src) for c in r) for r in rows[1:])
        return '<div class="scroll"><table><thead><tr>%s</tr></thead><tbody>%s</tbody></table></div>' % (head, body)
    if lines[0].startswith("- "):
        out, open_inner = ["<ul>"], False
        for l in lines:
            if l.startswith("  - "):
                if not open_inner:
                    out[-1] = out[-1][:-5] + "<ul>"
                    open_inner = True
                out.append("<li>%s</li>" % quote(l[4:], src))
            elif l.startswith("- "):
                if open_inner:
                    out.append("</ul></li>")
                    open_inner = False
                out.append("<li>%s</li>" % quote(l[2:], src))
            else:
                out[-1] = out[-1][:-12] + " " + inline(l.strip()) + "</span></li>"
        if open_inner:
            out.append("</ul></li>")
        out.append("</ul>")
        return "".join(out)
    return "<p>%s</p>" % quote(" ".join(l.strip() for l in lines), src)


def passage(md: str, start: str, count: int) -> list[str]:
    """The block of the record that starts with `start`, and the count - 1 blocks after it."""
    found = blocks(md)
    for i, b in enumerate(found):
        if b.startswith(start):
            return found[i:i + count]
    raise SystemExit("not in the record: " + start)


def section_blocks(md: str, heading: str) -> list[str]:
    """The blocks under a "## " heading of the record, up to the next heading or the signature line."""
    found = blocks(md)
    start = next((i for i, b in enumerate(found) if b == heading), None)
    if start is None:
        raise SystemExit("not in the record: " + heading)
    out = []
    for b in found[start + 1:]:
        if b.startswith("## ") or b.startswith("\U0001f916"):
            break
        out.append(b)
    return out


def sheet_rows(md: str) -> dict[str, list[str]]:
    rows = {}
    for line in md.splitlines():
        m = re.match(r"^\| (\d+[a-z]?) \| (.+) \|$", line)
        if m:
            rows[m[1]] = [m[1]] + [c.strip() for c in m[2].split(" | ")]
    return rows


def asks(md: str, letter: str) -> list[dict]:
    """The record's choices of one kind, Q (the questions) or D (concept v26's differences), each with its options.

        - **Q1. The ask?** What the question needs said first.
          - **A, recommended. The option's name.** Its words, with its numbers.
            - A point of the option, such as one of its costs.
          - **B. ...** ...
          - A note on the question, after its options.

    An option belongs to the choice above it, and a point to the option above it; another kind's heading ends them."""
    found, current = [], None
    for line in md.splitlines():
        m = re.match(r"^- \*\*([QD])(\d+)\. (.+?)\*\*(?: (.+))?$", line)
        if m:
            current = ({"n": m[2], "ask": m[3], "intro": m[4] or "", "options": [], "notes": []}
                       if m[1] == letter else None)
            if current is not None:
                found.append(current)
            continue
        if current is None or not line.strip():
            continue
        if not line.startswith(" "):  # a line at the margin, such as the next heading, ends the choice
            current = None
            continue
        m = re.match(r"^  - \*\*([A-Z])(, recommended)?\. (.+?)\*\* (.+)$", line)
        if m:
            current["options"].append({"key": m[1], "recommended": bool(m[2]), "label": m[3], "text": m[4], "points": []})
            continue
        m = re.match(r"^    - (.+)$", line)
        if m and current["options"] and not current["notes"]:
            current["options"][-1]["points"].append(m[1])
            continue
        m = re.match(r"^  - (.+)$", line)
        if m and current["options"]:
            current["notes"].append(m[1])
            continue
        raise SystemExit("%s%s: a line the page would drop: %s" % (letter, current["n"], line[:80]))
    for q in found:
        flags = [o["recommended"] for o in q["options"]]
        if len(flags) < 2 or not flags[0] or sum(flags) != 1:
            raise SystemExit("%s%s: the recommended option must come first, and only one" % (letter, q["n"]))
    return found


def questions(md: str) -> list[dict]:
    found = asks(md, "Q")
    if [q["n"] for q in found] != ["1", "2", "3", "4", "5", "6"]:
        raise SystemExit("the record holds %r, not Q1 to Q6" % [q["n"] for q in found])
    return found


def differences(md: str) -> list[dict]:
    found = asks(md, "D")
    if [d["n"] for d in found] != DIFFS:
        raise SystemExit("the record holds %r, not concept v26's differences %r" % ([d["n"] for d in found], DIFFS))
    return found


class Values:
    def __init__(self) -> None:
        self.v: dict[str, str] = {}

    def put(self, key: str, text) -> str:
        self.v[key] = str(text)
        return self.v[key]

    def show(self, key: str) -> str:
        return '<span data-v="%s">%s</span>' % (key, html.escape(self.v[key]))


class Shots:
    def __init__(self, folder: pathlib.Path, v: Values) -> None:
        self.folder = folder
        self.all = json.loads((folder / "shots.json").read_text(encoding="utf-8"))
        self.used: set[str] = set()
        scales = {s["scale"] for s in self.all.values()}
        if len(scales) != 1:
            raise SystemExit("shots at more than one scale: %r" % scales)
        for name, s in self.all.items():
            if [f["size"] for f in s["from"]] != ["1100x640", "600x400"] or not (folder / name).exists():
                raise SystemExit("not both sizes, or missing: " + name)
        v.put("scale", scales.pop())
        v.put("big", "1100 × 640")
        v.put("small", "600 × 400")
        v.put("pictures", sum(len(s["from"]) for s in self.all.values()))
        v.put("images", len(self.all))
        for theme, _ in THEMES:
            v.put("count-" + theme, sum(1 for s in self.all.values() if s["theme"] == theme))

    def figure(self, theme: str, state: str) -> str:
        name = "%s-%s.webp" % (theme, state)
        if name not in self.all:
            raise SystemExit("no such picture: " + name)
        self.used.add(name)
        words = "%s: %s" % (dict(THEMES)[theme].capitalize(), STATES[state])
        s = self.all[name]
        return ('<figure><button type="button" aria-label="Open at full size: %s"><img src="shots/%s" width="%d" height="%d" '
                'loading="lazy" alt="%s"></button><figcaption>%s</figcaption></figure>'
                % (html.escape(words), name, s["width"], s["height"], html.escape(words), html.escape(words)))


class Extra:
    """The pictures that are not gallery states, in extra/: the close-ups and the concept pairs. Each is shown once."""

    def __init__(self, folder: pathlib.Path) -> None:
        from PIL import Image
        self.sizes: dict[str, tuple[int, int]] = {}
        self.used: list[str] = []
        for name in [n for pics in CLOSE_UPS.values() for n, _ in pics] + [n for n, _, _ in CONCEPT]:
            if not (folder / name).exists():
                raise SystemExit("no such picture: extra/" + name)
            with Image.open(folder / name) as im:
                self.sizes[name] = im.size

    def figure(self, name: str, alt: str, caption: str) -> str:
        """caption is HTML: a value it names is shown through Values.show."""
        self.used.append(name)
        w, h = self.sizes[name]
        return ('<figure><button type="button" aria-label="Open at full size: %s"><img src="extra/%s" width="%d" height="%d" '
                'loading="lazy" alt="%s"></button><figcaption>%s</figcaption></figure>'
                % (html.escape(alt), name, w, h, html.escape(alt), caption))


class Reader(HTMLParser):
    """Reads the page as its reader would, to tie every number to a value and every quote to the record."""
    SKIP = {"head", "script", "style", "code", "cite", "time", "title"}
    VOID = {"img", "br", "meta", "link", "input", "hr", "source", "wbr"}
    NUMBER = re.compile(r"(?<![\w#\-/.])\d+(?:[.,]\d+)*(?!\w)")

    def __init__(self) -> None:
        super().__init__(convert_charrefs=True)
        self.stack: list[tuple[str, object, list[str]]] = []
        self.done: list[tuple[object, str]] = []
        self.loose: list[str] = []

    def handle_starttag(self, tag, attrs):
        if tag in self.VOID:
            return
        a = dict(attrs)
        kind = None
        if tag in self.SKIP:
            kind = "skip"
        elif "data-v" in a:
            kind = ("v", a["data-v"])
        elif "quote" in (a.get("class") or "").split():
            kind = ("q", a.get("data-src"))
        self.stack.append((tag, kind, []))

    def handle_endtag(self, tag):
        while self.stack:
            t, kind, text = self.stack.pop()
            if kind not in (None, "skip"):
                self.done.append((kind, "".join(text)))
            if t == tag:
                return

    def handle_data(self, data):
        holder = next((e for e in reversed(self.stack) if isinstance(e[1], tuple)), None)
        if holder is not None:
            holder[2].append(data)
            return
        if any(e[1] == "skip" for e in self.stack):
            return
        self.loose += self.NUMBER.findall(data)


def check(page: str, v: Values, record: dict[str, str], shots: Shots) -> int:
    reader = Reader()
    reader.feed(page)
    wrong = ["a number with no value behind it: " + n for n in reader.loose]
    flat = {k: squeeze(plain_md(t)) for k, t in record.items()}
    quotes = 0
    for (kind, key), text in reader.done:
        if kind == "v" and text != v.v.get(key):
            wrong.append("%s shows %r, not %r" % (key, text, v.v.get(key)))
        if kind == "q":
            quotes += 1
            if squeeze(text) not in flat.get(key, ""):
                wrong.append("not word for word in %s: %s" % (key, squeeze(text)[:120]))
    unused = sorted(set(shots.all) - shots.used)
    if unused:
        wrong.append("pictures not on the page: %s" % unused)
    if wrong:
        raise SystemExit("no page written:\n  " + "\n  ".join(wrong))
    return quotes


def ask(q: dict) -> str:
    """A choice's question, then what it needs said first, each quoted from the stage 5 record."""
    return quote(q["ask"], "stage5", "strong") + (" " + quote(q["intro"], "stage5") if q["intro"] else "")


def points(items: list[str]) -> str:
    return "<ul>%s</ul>" % "".join("<li>%s</li>" % quote(i, "stage5") for i in items) if items else ""


def build(args) -> str:
    v = Values()
    record = {k: (args.record / (k + ".md")).read_text(encoding="utf-8") for k in RECORD if (args.record / (k + ".md")).exists()}
    shots = Shots(args.shots, v)
    extra = Extra(args.extra)
    sheet_src = "stage5" if "stage5" in record and sheet_rows(record["stage5"]) else "stage4"
    rows = sheet_rows(record[sheet_src])
    if list(rows) != SHEET_ROWS:
        raise SystemExit("the sheet's rows are not the %d rows as they stand: %r" % (len(SHEET_ROWS), list(rows)))
    qs = questions(record["stage5"])
    for q in qs:
        for o in q["options"]:
            if (q["n"], o["key"]) not in OPTION_PICTURES:
                raise SystemExit("no pictures for Q%s %s" % (q["n"], o["key"]))
    clay = lambda state: shots.figure("clay-light", state)
    ds = differences(record["stage5"])
    # A picture whose caption names an option sits under that option and no other (round 8, review A should 1 and B
    # should 3: D8's pictures stood under each other's letters).
    for kind, table in (("Q", OPTION_PICTURES), ("D", DIFF_PICTURES)):
        for (n, key), states in table.items():
            for state in states:
                named = re.match(r"([QD])(\d+) ([A-D])\b", STATES[state])
                if named and named.groups() != (kind, n, key):
                    raise SystemExit("%s%s %s shows %s, whose caption names %s" % (kind, n, key, state, " ".join(named.groups())))
    nav = [("short", "In short")] + [("q%s" % q["n"], "Q%s · %s" % (q["n"], TITLES[q["n"]])) for q in qs]
    nav += [("concept", "Concept v26"), ("review", "For review"), ("sheet", "The reference sheet"), ("contrast", "Contrast"), ("cost", "The cost"),
            ("findings", "The review"), ("every", "Every picture")]
    # The choices in plain words, each with what the recommended option gives (no digits: they stand in the sections).
    ids = {("q%s" % q["n"]) for q in qs} | {("d%s" % d["n"]) for d in ds}
    if ids != set(PLAIN):
        raise SystemExit("the short version misses a choice: %r" % sorted(ids ^ set(PLAIN)))
    body = ['<section id="short"><h2>In short</h2><p>Each line is one choice, and what you get if you take the recommended '
            'option. Follow a link for the pictures and the other options.</p><div class="scroll"><table><thead><tr><th>Choice</th>'
            '<th>What it decides</th><th>What the recommended option gives</th></tr></thead><tbody>%s</tbody></table></div></section>'
            % "".join('<tr><td><a href="#%s">%s</a></td><td>%s</td><td>%s</td></tr>' % (k, k.upper(), html.escape(x), html.escape(y))
                      for k, (x, y) in PLAIN.items())]
    for q in qs:
        part = ['<section id="q%s"><h2>Q%s · %s</h2>' % (q["n"], q["n"], TITLES[q["n"]]), "<p>%s</p>" % ask(q)]
        part += [extra.figure(name, words, html.escape(words)) for name, words in CLOSE_UPS.get(q["n"], [])]
        for o in q["options"]:
            pictures = "".join(clay(s) for s in OPTION_PICTURES[(q["n"], o["key"])])
            part.append('<div class="option%s" id="q%s-%s">%s<h3>%s · %s</h3>%s<p>%s</p>%s</div>' % (
                " recommended" if o["recommended"] else "", q["n"], o["key"].lower(),
                '<span class="badge">Recommended</span>' if o["recommended"] else "", o["key"], quote(o["label"], "stage5"),
                pictures, quote(o["text"], "stage5"), points(o["points"])))
        body.append("".join(part) + points(q["notes"]) + "</section>")
    # Concept v26's differences the owner judges (#1644): the record's words before them, the pairs once, then each.
    intro = [b for b in section_blocks(record["stage5"], CONCEPT_HEADING) if not b.startswith("- **D")]
    count = {3: "three", 4: "four", 5: "five", 6: "six"}[len(ds)]
    part = ['<section id="concept"><h2>Concept v26: %s more choices</h2>' % count] + [render(b, "stage5") for b in intro]
    pairs = []
    for name, scheme, size in CONCEPT:
        words = "Concept v26 on the left, #1599 on the right: %s, " % scheme
        pairs.append(extra.figure(name, words + v.v[size], html.escape(words) + v.show(size)))
    part.append('<div class="gallery">%s</div>' % "".join(pairs))
    for d in ds:
        part.append('<div class="diff" id="d%s"><h3>D%s · %s</h3><p>%s</p>' % (d["n"], d["n"], DIFF_TITLES[d["n"]], ask(d)))
        for o in d["options"]:
            part.append('<div class="option%s" id="d%s-%s">%s<h3>%s · %s</h3>%s<p>%s</p>%s</div>' % (
                " recommended" if o["recommended"] else "", d["n"], o["key"].lower(),
                '<span class="badge">Recommended</span>' if o["recommended"] else "", o["key"], quote(o["label"], "stage5"),
                "".join(clay(s) for s in DIFF_PICTURES.get((d["n"], o["key"]), [])), quote(o["text"], "stage5"),
                points(o["points"])))
        part.append(points(d["notes"]) + "</div>")
    body.append("".join(part) + "</section>")
    if sorted(extra.used) != sorted(extra.sizes):
        raise SystemExit("close-ups and concept pictures not on the page once: %r" % sorted(extra.used))
    for n in rows:
        v.put("row-" + n, rows[n][0])

    def row_block(n: str, states: list[str]) -> str:
        r = rows[n]
        return ('<div class="row" id="row-%s"><h3>Row %s</h3><p>%s</p><p class="why">%s</p><p><cite>Class: </cite>%s</p>%s</div>'
                % (n, v.show("row-" + n), quote(r[1], sheet_src), quote(r[2], sheet_src), quote(r[3], sheet_src),
                   "".join(clay(s) for s in states)))

    body.append('<section id="review"><h2>For review: settled by the sources</h2><p>These rows are not questions: the '
                "design system, the window's own parts or your earlier answers settle them. Each is shown with its source "
                "and the state it is seen in. Every other row is in the reference sheet below.</p>"
                + "".join(row_block(n, s) for n, s in REVIEW) + "</section>")
    sheet_block = next(b for b in blocks(record[sheet_src]) if b.startswith("| # |"))
    body.append('<section id="sheet"><h2>The reference sheet</h2>%s%s%s</section>' % (
        "".join(render(b, sheet_src) for b in passage(record[sheet_src], "**Classes:**", 2))
        + render(passage(record[sheet_src], "**The reference sheet.**", 1)[0], sheet_src),
        render(sheet_block, sheet_src), "".join(clay(s) for s in MARKED)))
    # The contrast and the cost as round 5 measured them, from the stage 5 record (the sheet's "Measured").
    contrast = passage(record["stage5"], "**Contrast as drawn.**", 3)
    body.append('<section id="contrast"><h2>Contrast</h2>%s</section>' % "".join(render(b, "stage5") for b in contrast))
    cost = passage(record["stage5"], "**The cost**", 3)
    body.append('<section id="cost"><h2>The cost</h2>%s</section>' % "".join(render(b, "stage5") for b in cost))
    body.append('<section id="findings"><h2>The review</h2>%s</section>' % "".join(
        render(b, "stage5") for b in section_blocks(record["stage5"], "## The review's result")))
    every = []
    for theme, words in THEMES:
        states = [s["state"] for n, s in shots.all.items() if s["theme"] == theme]
        every.append("<details><summary>%s · %s pictures</summary><div class=\"gallery\">%s</div></details>" % (
            words.capitalize(), v.show("count-" + theme), "".join(shots.figure(theme, s) for s in states)))
    body.append('<section id="every"><h2>Every picture</h2><p>Every state at both sizes, in every theme drawn: '
                "%s images, %s pictures.</p>%s</section>" % (v.show("images"), v.show("pictures"), "".join(every)))
    lead = ('<p class="lead">#1438 adds an Issues tab to RebarX\'s window: the side pane lists what the checks found, '
            "the tab and the status line count it, and choosing an issue goes to its cell. Six questions are yours, each "
            "with the recommended option first and its source. Five of concept v26's differences follow, for you to "
            "judge the same way, and then the points the sources settle, for review.</p>"
            '<p class="lead">Every picture is the real window, drawn by the add-in\'s own code on a mock-up branch that '
            "never merges, at %s and at the minimum %s, at %s %%. Click a picture to see it at full size. "
            "The pink dashed frames and round marks are the capture tool's, not the window's. The first version is built, "
            "and nothing merges before your answers.</p>" % (v.show("big"), v.show("small"), v.show("scale")))
    footer = ("<p><strong>How this page was built.</strong> Its pictures are the gallery's captures of the mock-up, "
              "<code>%s</code>. The close-ups are cut from the same captures at their own pixels, and the concept pairs put "
              "concept v26's render beside them; "
              "its words are quoted from #1438's record (%s). <code>build.py</code> checks every quote against the record, "
              "every number against what it read and every picture against its captures, and writes no page while one "
              "fails. Xadd-in has no <code>mbi-ask</code> profile yet (#685), so the page follows the skill's own defaults.</p>"
              % (args.mock, "; ".join("<cite>%s: %s</cite>" % (k, RECORD[k]) for k in record)))
    page = TEMPLATE.read_text(encoding="utf-8")
    title = "RebarX's Issues tab: six questions and five concept differences"
    search = ("A decision page for the RebarX window's Issues tab: six design questions with the recommended option "
              "first, each drawn as screenshots of the real window at two sizes, then five differences from concept v26 "
              "to judge. It also shows the points settled by "
              "the design system for review, the reference sheet, contrast, the review's result and every picture in "
              "every theme.")
    for key, text in {"PAGE_TITLE": title, "SEARCH": search, "TITLE": title, "LEAD": lead,
                      "NAV": "".join('<a href="#%s">%s</a>' % (a, html.escape(t)) for a, t in nav),
                      "BODY": "\n".join(body), "FOOTER": footer,
                      "LAYOUT_CHECK": LAYOUT_CHECK.read_text(encoding="utf-8")}.items():
        page = page.replace("{{%s}}" % key, text)
    quotes = check(page, v, record, shots)
    print("checked: %d quotes, %d values, %d of %d images" % (quotes, len(v.v), len(shots.used), len(shots.all)))
    # The same questions in the question tool's form, for the session that asks them: each option's words are the
    # record's, and each points at its section of the page.
    asked = [{"question": "Q%s: %s" % (q["n"], plain_md(q["ask"])), "header": HEADERS[q["n"]], "multiSelect": False,
              "options": [{"label": "%s · %s%s" % (o["key"], plain_md(o["label"]), " (Recommended)" if o["recommended"] else ""),
                           "description": "%s Section Q%s · %s of the page." % (plain_md(o["text"]), q["n"], o["key"])}
                          for o in q["options"]]} for q in qs]
    asked += [{"question": "D%s: %s" % (d["n"], plain_md(d["ask"])), "header": DIFF_HEADERS[d["n"]], "multiSelect": False,
               "options": [{"label": "%s · %s%s" % (o["key"], plain_md(o["label"]), " (Recommended)" if o["recommended"] else ""),
                            "description": "%s Section D%s · %s of the page." % (plain_md(o["text"]), d["n"], o["key"])}
                           for o in d["options"]]} for d in ds]
    (args.out.parent / "question.json").write_text(json.dumps(asked, indent=1, ensure_ascii=False), encoding="utf-8")
    return page


def main(argv):
    p = argparse.ArgumentParser()
    p.add_argument("--shots", type=pathlib.Path, required=True)
    p.add_argument("--record", type=pathlib.Path, required=True)
    p.add_argument("--extra", type=pathlib.Path, required=True)
    p.add_argument("--mock", required=True)
    p.add_argument("--out", type=pathlib.Path, required=True)
    args = p.parse_args(argv)
    args.out.write_text(build(args), encoding="utf-8")


if __name__ == "__main__":
    main(sys.argv[1:])

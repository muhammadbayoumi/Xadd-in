"""#1377's owner page (mbi-design stage 6): the RebarX grid's look, four questions and the rows to review.

    python -I build.py --shots shots --record record --repo <Xadd-in checkout> --out index.html

The model is the window itself. Every picture is a gallery capture of the mock-up branch (mock/1377-grid-look-2, never
merges), composed by compose.py into shots/ with shots.json, which names the captures each image was made of. Every
question, option, sheet row and review line is quoted from the study's record on #1377, copied word for word into
record/ (one file per comment, named in RECORD). The one number read from code is today's row header width
(TableEditor.cs, RowHeaderWidth).

It writes no page while a check fails:
  - every picture shots.json lists is on the page, every picture on the page is in shots.json, each made of both
    sizes, all captured at one scale;
  - every quoted passage stands word for word in the record file it names;
  - every number in the page's own words is tied to a value the builder read (data-v) and shows that value;
  - there are four questions, each with the recommended option first and only one recommended;
  - every row the page shows for review exists in the reference sheet, with the pictures its markers are on.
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

# The record's comments on #1377, copied word for word (gh api repos/muhammadbayoumi/Xadd-in/issues/comments/<id>).
RECORD = {
    "stage12": "stages 1 and 2, the intake and the reference map, -7939565963",
    "stage4": "stage 4, the mock-up and the reference sheet, -7948501815",
    "stage5": "stage 5, the review and the questions, -7952938895",
}
THEMES = [("clay-light", "Clay light"), ("clay-dark", "Clay dark"), ("mint-light", "Mint light"), ("mint-dark", "Mint dark"),
          ("contrast", "the contrast theme")]
LOOKS = {"today": "Today", "rec": "The recommendation", "q1b": "Q1 B", "q1c": "Q1 C", "q2b": "Q2 B", "q3a": "Q3 A",
         "q4a": "Q4 A", "lines-rows": "Lines between rows only", "header-flat": "The light header drawn flat",
         "marked": "The recommendation, marked"}
PAGES = {"types": "Pile types", "cage": "Cage", "piles": "Piles", "cage-menu": "Cage, the row menu open",
         "cage-star": "Cage, a cell of the new row current", "new-types": "Pile types in a new workbook",
         "cage-loading": "Cage while its tables are read", "piles-marks": "Piles with two marks",
         "schedule": "Bar schedule", "results-types": "Pile types with its results",
         "cage-list": "Cage, a Bar cell current and one Bar off the list", "refused": "Piles, a refused value in its editor",
         "selected": "Piles, a row selected", "deleting": "Piles, a row waiting to be deleted"}
TITLES = {"1": "Values", "2": "Units", "3": "The row header", "4": "The new row"}
HEADERS = {"1": "Q1 Values", "2": "Q2 Units", "3": "Q3 Row head", "4": "Q4 New row"}  # the question tool's chips, 12 at most
# The Clay light pictures each option is drawn on (the option's letter as the record gives it).
OPTION_PICTURES = {
    ("1", "A"): ["rec-cage", "rec-results-types"], ("1", "B"): ["q1b-cage", "q1b-types"], ("1", "C"): ["q1c-cage", "q1c-types"],
    ("2", "A"): ["rec-cage"], ("2", "B"): ["q2b-cage"],
    ("3", "B"): ["rec-piles-marks", "rec-refused", "rec-cage-menu"],
    ("3", "A"): ["q3a-piles-marks", "q3a-refused", "q3a-cage-menu"],
    ("4", "B"): ["rec-cage", "rec-cage-star"], ("4", "A"): ["q4a-cage", "q4a-cage-star"],
}
# Rows shown for review: the row, then the pictures beside it (the marked one first, then the alternative drawn).
REVIEW = [("9", ["marked-cage"]), ("10", ["marked-cage-menu"]), ("13", ["marked-cage"]),
          ("14", ["rec-cage", "lines-rows-cage"]), ("15", ["rec-cage", "header-flat-cage"])]
RESULTS = [("16", ["today-types", "marked-results-types"]), ("17", ["marked-results-types"]),
           ("18", ["today-schedule", "marked-schedule"]), ("19", ["marked-schedule"])]
MARKED = ["marked-cage", "marked-results-types", "marked-cage-menu", "marked-piles-marks", "marked-schedule",
          "marked-cage-list"]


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
        m = re.match(r"^\| (\d+) \| (.+) \|$", line)
        if m:
            rows[m[1]] = [m[1]] + [c.strip() for c in m[2].split(" | ")]
    return rows


def questions(md: str) -> list[dict]:
    found = []
    for line in md.splitlines():
        m = re.match(r"^- \*\*Q(\d)\. (.+?)\*\*\s*$", line)
        if m:
            found.append({"n": m[1], "ask": m[2], "options": []})
            continue
        m = re.match(r"^  - \*\*([A-Z])(, recommended)?\. (.+?)\*\* (.+)$", line)
        if m and found:
            found[-1]["options"].append({"key": m[1], "recommended": bool(m[2]), "label": m[3], "text": m[4]})
    if [q["n"] for q in found] != ["1", "2", "3", "4"]:
        raise SystemExit("the record holds %r, not Q1 to Q4" % [q["n"] for q in found])
    for q in found:
        flags = [o["recommended"] for o in q["options"]]
        if len(flags) < 2 or not flags[0] or sum(flags) != 1:
            raise SystemExit("Q%s: the recommended option must come first, and only one" % q["n"])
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
        look = next(k for k in sorted(LOOKS, key=len, reverse=True) if state.startswith(k + "-"))
        words = "%s: %s, %s" % (dict(THEMES)[theme].capitalize(), LOOKS[look], PAGES[state[len(look) + 1:]])
        s = self.all[name]
        return ('<figure><button type="button" aria-label="Open at full size: %s"><img src="shots/%s" width="%d" height="%d" '
                'loading="lazy" alt="%s"></button><figcaption>%s</figcaption></figure>'
                % (html.escape(words), name, s["width"], s["height"], html.escape(words), html.escape(words)))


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


def build(args) -> str:
    v = Values()
    record = {k: (args.record / (k + ".md")).read_text(encoding="utf-8") for k in RECORD if (args.record / (k + ".md")).exists()}
    shots = Shots(args.shots, v)
    code = (args.repo / "platform/mbi.platform/Window/Table/TableEditor.cs").read_text(encoding="utf-8")
    v.put("row-header", re.search(r"const int RowHeaderWidth = (\d+);", code)[1])
    sheet_src = "stage5" if "stage5" in record and sheet_rows(record["stage5"]) else "stage4"
    rows = sheet_rows(record[sheet_src])
    if sorted(rows, key=int) != [str(n) for n in range(1, len(rows) + 1)]:
        raise SystemExit("the sheet's rows are not numbered 1 to n")
    qs = questions(record["stage5"])
    clay = lambda state: shots.figure("clay-light", state)

    nav = [("q%s" % q["n"], "Q%s · %s" % (q["n"], TITLES[q["n"]])) for q in qs]
    nav += [("review", "For review"), ("results", "Result tables"), ("sheet", "The reference sheet"),
            ("findings", "The review"), ("every", "Every picture")]
    body = []
    for q in qs:
        part = ['<section id="q%s"><h2>Q%s · %s</h2>' % (q["n"], q["n"], TITLES[q["n"]]), "<p>%s</p>" % quote(q["ask"], "stage5")]
        for o in q["options"]:
            pictures = "".join(clay(s) for s in OPTION_PICTURES[(q["n"], o["key"])])
            part.append('<div class="option%s" id="q%s-%s">%s<h3>%s · %s</h3>%s<p>%s</p></div>' % (
                " recommended" if o["recommended"] else "", q["n"], o["key"].lower(),
                '<span class="badge">Recommended</span>' if o["recommended"] else "", o["key"], quote(o["label"], "stage5"),
                pictures, quote(o["text"], "stage5")))
        if q["n"] == "1":
            part.append('<div class="why">%s%s</div>' % (
                "".join(render(b, "stage12") for b in passage(record["stage12"], "**Contrast against each pack's background", 2)),
                "".join(render(b, sheet_src) for b in passage(record[sheet_src], "**Contrast:**", 1))))
        if q["n"] == "3":
            part.append("<p>Today's row header is %s logical px wide, scaled with the display "
                        "<cite>(TableEditor.cs, RowHeaderWidth)</cite>.</p>" % v.show("row-header"))
        body.append("".join(part) + "</section>")

    for n in rows:
        v.put("row-" + n, rows[n][0])

    def row_block(n: str, states: list[str]) -> str:
        r = rows[n]
        return ('<div class="row" id="row-%s"><h3>Row %s</h3><p>%s</p><p class="why">%s</p><p><cite>Class: </cite>%s</p>%s</div>'
                % (n, v.show("row-" + n), quote(r[1], sheet_src), quote(r[2], sheet_src), quote(r[3], sheet_src),
                   "".join(clay(s) for s in states)))

    alternatives = [n for n, states in REVIEW if len(states) > 1]
    body.append('<section id="review"><h2>For review: settled by the sources</h2><p>These rows are not questions: the '
                "design system or your earlier answers settle them. Each is shown with its source; rows %s draw the "
                "alternative beside today's look, so you can reopen either.</p>"
                % " and ".join(v.show("row-" + n) for n in alternatives)
                + "".join(row_block(n, s) for n, s in REVIEW) + "</section>")
    # The masses in these pictures are the core's, and one pair of them is another study's open question (#1449): the
    # note says so where the pictures are, so the owner does not take it for part of the look.
    note = '<div class="note">%s</div>' % "".join(render(b, "stage5") for b in passage(
        record["stage5"], "**The masses in the result pictures.**", 1))
    body.append('<section id="results"><h2>Result tables</h2><p>How the window draws values it only shows: the results '
                "another study adds to Pile types, and the Bar schedule.</p>" + note
                + "".join(row_block(n, s) for n, s in RESULTS) + "</section>")
    sheet_block = next(b for b in blocks(record[sheet_src]) if b.startswith("| # |"))
    body.append('<section id="sheet"><h2>The reference sheet</h2>%s%s%s%s</section>' % (
        "".join(render(b, sheet_src) for b in passage(record[sheet_src], "**Classes:**", 2)), render(sheet_block, sheet_src),
        "".join(render(b, sheet_src) for b in passage(record[sheet_src], "**The keyboard walk.**", 2)),
        "".join(clay(s) for s in MARKED)))
    body.append('<section id="findings"><h2>The review</h2>%s</section>' % "".join(
        render(b, "stage5") for b in section_blocks(record["stage5"], "## The review's result")))
    every = []
    for theme, words in THEMES:
        states = [s["state"] for n, s in shots.all.items() if s["theme"] == theme]
        every.append("<details><summary>%s · %s pictures</summary><div class=\"gallery\">%s</div></details>" % (
            words.capitalize(), v.show("count-" + theme), "".join(shots.figure(theme, s) for s in states)))
    body.append('<section id="every"><h2>Every picture</h2><p>Every state at both sizes, in every theme drawn: '
                "%s images, %s pictures.</p>%s</section>" % (v.show("images"), v.show("pictures"), "".join(every)))

    lead = ('<p class="lead">#1377 asks how RebarX\'s data grid draws the values in it: typed, inherited and derived, '
            "with their units, its row header and its new row. Four questions are yours, each with the recommended "
            "option first and its source. The points the sources settle follow them, for review.</p>"
            '<p class="lead">Every picture is the real window, drawn by the add-in\'s own code on a mock-up branch that '
            "never merges, at %s and at the minimum %s, at %s %%. Click a picture to see it at full size. Nothing is "
            "built before your answers.</p>" % (v.show("big"), v.show("small"), v.show("scale")))
    footer = ("<p><strong>How this page was built.</strong> Its pictures are the gallery's captures of the mock-up, "
              "<code>%s</code>; "
              "its words are quoted from #1377's record (%s). <code>build.py</code> checks every quote against the record, "
              "every number against what it read and every picture against its captures, and writes no page while one "
              "fails. Xadd-in has no <code>mbi-ask</code> profile yet (#685), so the page follows the skill's own defaults.</p>"
              % (args.mock, "; ".join("<cite>%s: %s</cite>" % (k, RECORD[k]) for k in record)))
    page = TEMPLATE.read_text(encoding="utf-8")
    title = "RebarX's grid: four questions on how its values look"
    search = ("A decision page for the RebarX window's data grid: four design questions with the recommended option "
              "first, each drawn as screenshots of the real window at two sizes. It also shows the points settled by "
              "the design system for review, the reference sheet, the review's result and every picture in every theme.")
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
    (args.out.parent / "question.json").write_text(json.dumps(asked, indent=1, ensure_ascii=False), encoding="utf-8")
    return page


def main(argv):
    p = argparse.ArgumentParser()
    p.add_argument("--shots", type=pathlib.Path, required=True)
    p.add_argument("--record", type=pathlib.Path, required=True)
    p.add_argument("--repo", type=pathlib.Path, required=True)
    p.add_argument("--mock", default="mock/1377-grid-look-2 at 7c4c036a")
    p.add_argument("--out", type=pathlib.Path, required=True)
    args = p.parse_args(argv)
    args.out.write_text(build(args), encoding="utf-8")


if __name__ == "__main__":
    main(sys.argv[1:])

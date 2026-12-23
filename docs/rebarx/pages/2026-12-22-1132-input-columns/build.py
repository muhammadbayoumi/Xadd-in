"""Build #1132 step 3's owner page: Q1 (the Test pile title list's words), Q2 (when the new inputs show), what the
study settled, to confirm, and Q3 (whether a row copied from Excel pastes across a column that takes no input, in Pile types and the zone tables).

    python -I build.py --shots shots --model <cap-A>/model-1132.json --model-b <cap-B>/model-1132.json
                       --model-c <cap-C>/model-1132.json --record record --mock <sha> --main <sha> --out index.html

The model is the window itself and its code: the gallery's captures of the mock-up branch mock/1132-step3-columns
(shots/, composed by compose.py, described by shots.json) and the words the mock-up's code gives (model-1132.json,
dumped by the same captures under MBIX_DUMP, one per Q1 option). The record is #1132's comments, copied word for word
into record/: stage123.md (-7955014568), stage4.md (-7956352109), stage4-r15.md (-7981167302), dispositions-r1.md
(-7958658008), dispositions-r2.md (-7961218563), dispositions-r3.md (-7964026691), dispositions-r4.md (-7966465997), dispositions-r5.md (-7968717133), dispositions-r6.md (-7969940328), dispositions-r7.md (-7971276235), dispositions-r8.md (-7972702364), dispositions-r9.md (-7973127462), dispositions-r10.md (-7974170255), dispositions-r11.md (-7975258874), dispositions-r12.md (-7976075921), dispositions-r13.md (-7977118443), dispositions-r14.md (-7978361277), v26-check-1132.md (-7974516739), probe-1643.md (#1643 -7970715628), stage5.md (the review, written by record/make_stage5.py) and answers.md (-7955839136).

It writes no page while any check fails:
- every quote stands word for word in the record file it names;
- every number in the page's own words is tied to a value read from the models, shots.json or the counts computed from
  them; issue and comment numbers and dates are names, not values;
- every picture in shots.json is on the page, once;
- each question has exactly one recommended option, and it comes first.
It also writes question.json, the questions in the question tool's form. The template (page.html) and the layout check
(overlap.js) are grid-look's (docs/rebarx/pages/2026-12-22-grid-look).
"""
from __future__ import annotations

import argparse
import html
import json
import pathlib
import re
import sys
import textwrap
from html.parser import HTMLParser

HERE = pathlib.Path(__file__).resolve().parent
TEMPLATE = HERE / "page.html"
LAYOUT_CHECK = HERE / "overlap.js"
RECORD = {"probe-1643.md": "#1643 -7970715628", "stage123.md": "#1132 -7955014568", "stage4.md": "#1132 -7956352109", "stage4-r15.md": "#1132 -7981167302",
          "dispositions-r1.md": "#1132 -7958658008", "dispositions-r2.md": "#1132 -7961218563", "dispositions-r3.md": "#1132 -7964026691", "dispositions-r4.md": "#1132 -7966465997", "dispositions-r5.md": "#1132 -7968717133", "dispositions-r6.md": "#1132 -7969940328", "dispositions-r7.md": "#1132 -7971276235", "dispositions-r8.md": "#1132 -7972702364", "dispositions-r9.md": "#1132 -7973127462", "dispositions-r10.md": "#1132 -7974170255", "dispositions-r11.md": "#1132 -7975258874", "dispositions-r12.md": "#1132 -7976075921", "dispositions-r13.md": "#1132 -7977118443", "dispositions-r14.md": "#1132 -7978361277", "dispositions-r15.md": "#1132 -7981118821", "v26-check-1132.md": "#1132 -7974516739", "stage5.md": "#1132, stage 5", "answers.md": "#1132 -7955839136"}
THEMES = [("clay-light", "Clay light"), ("clay-dark", "Clay dark")]
STATES = {
    "settings-new-design": "Settings, a new project's row: Design and code's new rows",
    "settings-new-detailing": "Settings, a new project's row: Detailing and fabrication's new rows",
    "settings-new-sheet": "Settings, a new project's row: Drawing sheet's new rows",
    "settings-blank-design": "Settings, every new value blank: Design and code",
    "settings-blank-detailing": "Settings, every new value blank: Detailing and fabrication",
    "settings-blank-sheet": "Settings, every new value blank: Drawing sheet",
    "settings-problems-top": "Settings with mistakes: the list above the sections",
    "settings-problems-design": "Settings with mistakes and the longest text: Design and code",
    "settings-problems-detailing": "Settings with mistakes: Detailing and fabrication",
    "settings-problems-sheet": "Settings with mistakes: Drawing sheet",
    "pile-types": "Pile types as it opens; at the minimum size CSL tube count and Test pile are out of view, and at the larger one only Test pile's edge shows",
    "pile-types-problems": "Pile types with mistakes, scrolled to Test pile",
    "piles": "Piles",
    "old-top": "A workbook made before #1132: Settings' warnings",
    "old-design": "A workbook made before #1132: Design and code",
    "old-pile-types": "A workbook made before #1132: Pile types, scrolled to Test pile",
    "settings-editing": "Settings: the editor open on the longest text, its text selected to show its extent",
    "settings-sheet-filled": "Settings: the Drawing sheet's texts filled in (samples)",
    "settings-filled-design": "Settings, a project named (sample texts): Design and code from #1534's first row",
    "settings-picked-detailing": "Settings, a list on its second choice: Ring distribution on Even with both ends",
    "settings-picked-sheet": "Settings, the Test pile title on its other choice",
    "settings-refused-sheet": "Settings, a Test pile title the list refuses, typed as the option allows",
    "settings-new-top": "Settings, a new project's row: Design and code from its top",
    "settings-notes-editing": "Settings: the editor open on Project notes",
    "old-piles": "A workbook made before #1132: Piles",
    "settings-loading": "Settings: the platform's loading state, which the host does not use today",
    "marked-settings-top": "Marked: Settings' first section",
    "marked-settings-design": "Marked: Design and code's new rows",
    "marked-settings-detailing": "Marked: Detailing and fabrication's new rows",
    "marked-settings-sheet": "Marked: Drawing sheet's new rows",
    "marked-settings-problems": "Marked: mistakes and the longest text",
    "marked-pile-types": "Marked: Pile types, scrolled to Test pile",
    "marked-piles": "Marked: Piles",
    "v26-settings": "Concept v26's Settings above the mock's Design and code rows",
    "v26-pile-types": "Concept v26's Pile types above the mock's",
    "v26-piles": "Concept v26's Piles above the mock's",
    "v26-settings-whole": "Concept v26's Settings page, whole, at 1100 wide",
}
VARIANT = {"A": "", "B": ", Q1's option B", "C": ", Q1's option C", "before": ", before #1504"}


def esc(text) -> str:
    return html.escape(str(text), quote=True)


def squeeze(text: str) -> str:
    return re.sub(r"\s+", " ", text).strip()


# ---- The record's markdown, as grid-look renders it: every passage is a quote of its file. ----

def inline(md: str) -> str:
    out = html.escape(md, quote=False)
    out = re.sub(r"`([^`]+)`", r"<code>\1</code>", out)
    return re.sub(r"\*\*(.+?)\*\*", r"<strong>\1</strong>", out)


def quoted(md: str, src: str, tag: str = "span") -> str:
    return '<%s class="quote" data-src="%s">%s</%s>' % (tag, src, inline(md), tag)


def blocks(md: str) -> list[str]:
    return [b.strip("\n") for b in re.split(r"\n\s*\n", md) if b.strip()]


def render(block: str, src: str) -> str:
    """One markdown block: a table, a list (any depth) or a paragraph; a heading line is dropped."""
    lines = [l for l in block.splitlines() if not l.startswith("#")]
    if not lines:
        return ""
    # A block after a blank line inside an item keeps its form: its own indent is taken off first (R15-5).
    if lines[0].startswith("  "):
        lines = textwrap.dedent("\n".join(lines)).splitlines()
    first_item = next((i for i, l in enumerate(lines) if l.startswith("- ")), None)
    if first_item:
        return render("\n".join(lines[:first_item]), src) + render("\n".join(lines[first_item:]), src)
    if lines[0].startswith("|"):
        rows = [[c.strip() for c in l.strip().strip("|").split(" | ")] for l in lines if not re.match(r"^\|[-| ]+\|$", l)]
        head = "".join("<th>%s</th>" % quoted(c, src) for c in rows[0])
        body = "".join("<tr>%s</tr>" % "".join("<td>%s</td>" % quoted(c, src) for c in r) for r in rows[1:])
        return '<div class="scroll"><table><thead><tr>%s</tr></thead><tbody>%s</tbody></table></div>' % (head, body)
    if lines[0].startswith("- "):
        # Any depth, two spaces a level (round 2's review nests three levels).
        out, depth = [], 0
        for l in lines:
            m = re.match(r"^( *)- (.*)$", l)
            # A line under an item, indented as deep as the item's words, goes on with that item (round 14's review).
            # One that starts another form (a table, a fence, an ordered item, a quote, a heading) still stops the build (R15-4).
            if (not m and depth and l.strip() and len(l) - len(l.lstrip(" ")) >= 2 * depth
                    and not re.match(r"\s*(\||```|\d+\. |>|\* |\+ |#)", l)):
                out.append("<br>%s" % quoted(l.strip(), src))
                continue
            if not m or len(m.group(1)) % 2:
                raise SystemExit("a list line the renderer does not know: " + l)
            level = len(m.group(1)) // 2 + 1
            if level > depth + 1:
                raise SystemExit("a list line skips a level: " + l)
            if level > depth:
                out.append("<ul>")
                depth = level
            else:
                out.append("</li>")
                while depth > level:
                    out.append("</ul></li>")
                    depth -= 1
            out.append("<li>%s" % quoted(m.group(2), src))
        out.append("</li>")
        while depth > 1:
            out.append("</ul></li>")
            depth -= 1
        return "".join(out) + "</ul>"
    return "<p>%s</p>" % quoted(" ".join(l.strip() for l in lines), src)


# ---- The page's parts ----

class Page:
    """Every picture and quote the page uses, so the checks can see them."""

    def __init__(self, shots: dict, record: dict[str, str]):
        self.shots = shots
        self.record = record
        self.used: list[str] = []
        self.quotes: list[tuple[str, str]] = []

    def caption(self, name: str) -> str:
        s = self.shots[name]
        return "%s: %s%s" % (dict(THEMES)[s["theme"]], STATES[s["state"]], VARIANT[s["q1"]])

    def figure(self, name: str) -> str:
        if name not in self.shots:
            raise SystemExit("no such picture: " + name)
        s = self.shots[name]
        self.used.append(name)
        words = self.caption(name)
        return ('<figure><button type="button" aria-label="Open at full size: %s"><img src="shots/%s" width="%d" height="%d" '
                'loading="lazy" alt="%s"></button><figcaption>%s</figcaption></figure>'
                % (esc(words), esc(name), s["width"], s["height"], esc(words), esc(words)))

    def quote(self, text: str, src: str) -> str:
        self.quotes.append((text, src))
        return '<q class="quote" data-src="%s">%s</q>' % (src, esc(text))


def build(args) -> tuple[str, dict]:
    shots = json.loads((pathlib.Path(args.shots) / "shots.json").read_text(encoding="utf-8"))
    model = json.loads(pathlib.Path(args.model).read_text(encoding="utf-8"))
    models = {"A": model, "B": json.loads(pathlib.Path(args.model_b).read_text(encoding="utf-8")),
              "C": json.loads(pathlib.Path(args.model_c).read_text(encoding="utf-8"))}
    for letter, m in models.items():
        if m["q1"] != letter:
            raise SystemExit("model %s holds Q1's option %s" % (letter, m["q1"]))
    record = {name: (pathlib.Path(args.record) / name).read_text(encoding="utf-8") for name in RECORD}
    page = Page(shots, record)
    tables = {t["id"]: t for t in model["tables"]}
    news = model["newColumns"]
    counts = {"all": sum(len(v) for v in news.values()), "settings": len(news["Settings"]),
              "types": len(news["PileTypes"]), "piles": len(news["Piles"])}
    section_of = {r["header"]: s["title"] for s in model["settingsPage"] for r in s["rows"] if r.get("header")}
    per_section = {s["title"]: sum(1 for h in news["Settings"] if section_of.get(h) == s["title"]) for s in model["settingsPage"]}
    if sum(per_section.values()) != counts["settings"]:
        raise SystemExit("a new Settings column is in no section")
    mock_shots = [s for s in shots.values() if not s["state"].startswith("v26-")]
    scale = {s["scale"] for s in shots.values()}
    sizes = sorted({f["size"] for s in mock_shots for f in s["from"]}, key=lambda z: -int(z.split("x")[0]))
    if len(scale) != 1 or len(sizes) != 2:
        raise SystemExit("the pictures are not one scale at two sizes")
    scale = scale.pop()
    wide, narrow = (z.replace("x", " \u00d7 ") for z in sizes)
    rule = model["cslRule"]

    def title_words(m):
        return next(c for c in m["tables"][0]["columns"] if c["header"] == "Test pile title")["choices"]

    q1 = {k: title_words(m) for k, m in models.items()}
    body, nav = [], []

    # ---- The record's columns, measured on the captures (measure.py) ----
    # Round 4 (#1132 stage 5 round 3, F1): Value, Unit and Source in Design and code at both sizes, under each option
    # and with a project named. The page states only what follows from them.
    measured = json.loads(pathlib.Path(args.measure).read_text(encoding="utf-8"))

    def widths(key, size):
        g = measured["states"][key][size]
        return {"value": g[2] - g[1], "unit": g[3] - g[2], "source": g[4] - g[3]}

    sizes = ("1100x640", "600x400")
    for size in sizes:
        a, b, c, named = (widths(k, size) for k in ("A", "B", "C", "A-named"))
        if not a == c == named:
            raise SystemExit("the columns differ under A, C and a named project at %s: %r %r %r" % (size, a, c, named))
        if b["unit"] != a["unit"] or b["value"] - a["value"] != a["source"] - b["source"]:
            raise SystemExit("B moves more than Value and Source at %s: %r against %r" % (size, b, a))
    more = {widths("B", size)["value"] - widths("A", size)["value"] for size in sizes}
    if len(more) != 1:
        raise SystemExit("B widens Value by a different amount at each size: %r" % more)
    more = more.pop()
    # Round 5 (#1132 stage 5 round 4, R4-1): no pick and no refused value moves a column.
    for size in sizes:
        for option in ("A", "B", "C"):
            for state in ("picked", "refused"):
                if widths(option + "-" + state, size) != widths(option, size):
                    raise SystemExit("%s's %s title moves a column at %s" % (option, state, size))
        if widths("A-picked-detailing", size) != widths("A", size):
            raise SystemExit("a pick in Detailing moves a column at %s" % size)
    # Round 6 (#1132 stage 5 round 5, R5-2): the line counts Q1's costs state, and the Sources B cuts, as measured.
    lines_said = {"A-blank-sheet": (1, 2), "A-picked-sheet": (2, 2), "A-refused-sheet": (1, 3),
                  "B-blank-sheet": (1, 2), "B-picked-sheet": (1, 2), "B-refused-sheet": (1, 3),
                  "C-blank-sheet": (1, 1), "C-picked-sheet": (1, 1), "C-refused-sheet": (1, 2)}
    for key, said in lines_said.items():
        for size in sizes:
            got = measured["titles"][key][size]
            if (got["value"], got["unit"]) != said:
                raise SystemExit("%s at %s: the title row holds %d and %d lines in Value and Unit, not %d and %d"
                                 % (key, size, got["value"], got["unit"], said[0], said[1]))
    # B's cost names three: Spiral lap's and Ring lap's from the top, at 600 and at 1100, and Verticality
    # tolerance's at the new rows at 600. The names were read from the pictures; the counts are checked here.
    b_said = {("top", "600x400"): 1, ("top", "1100x640"): 1, ("design", "600x400"): 1, ("design", "1100x640"): 0}
    for (state, size), said in b_said.items():
        a, b, c = (measured["cuts"]["%s-%s" % (option, state)][size] for option in "ABC")
        if not a["rows"] == b["rows"] == c["rows"]:
            raise SystemExit("settings-new-%s: the rows differ between the options at %s" % (state, size))
        if a["cut"] != c["cut"] or not set(a["cut"]) <= set(b["cut"]):
            raise SystemExit("settings-new-%s at %s: C cuts other Sources than A, or B keeps one whole" % (state, size))
        if len(set(b["cut"]) - set(a["cut"])) != said:
            raise SystemExit("settings-new-%s at %s: B cuts %d Sources A shows whole, not %d"
                             % (state, size, len(set(b["cut"]) - set(a["cut"])), said))

    # ---- Q1 ----
    # Round 2 (#1132 -7958658008, S11): each option with its reason, its source and its cost.
    q1_why = {
        "A": ("The words the drawing states, with <type> standing for the type, as #755 writes the sheet's title.",
              "#755; row 7; #669",
              "In Excel a choice is typed exactly as written, <type> included: a title typed with the type's own name in place "
              "of <type> is refused, as any value that is none of the choices is. Picking it from Excel's list works. Its other "
              "choice takes two lines in Unit, and its row grows by a line. Picked, the other title takes two lines in Value, "
              "broken inside (TEST PILE); a refused title shows both titles in Unit, on three lines. No pick and no refused "
              "title changes a column's width."),
        "B": ("The names the six-choices page gave the two titles, which you kept from it.",
              "docs/rebarx/pages/2026-12-20-1132-six-choices; #1132 -7953441146",
              "Its curly quotes cannot be typed: a value typed with straight quotes is refused, as a choice must match exactly. "
              "Picking it from Excel's list works. Its first title, as a blank shows it, is the widest value, so Value is %d px "
              "wider than under A and C at both sizes, and Source %d px narrower on every row. Of the Sources these pictures "
              "draw, that cuts three that A and C show whole: Spiral lap's at 600 and Ring lap's at 1100 (the third picture, Design and code from its top), "
              "and Verticality tolerance's at 600, one of #1132's own (the second picture). Its other choice takes two lines in "
              "Unit. Picked, the other title fits Value on one line; a refused title shows both titles in Unit, on three lines." % (more, more)),
        "C": ("The core's names in words, as Setting-out piles' and Key plan piles' lists are.", "row 7; #310 answer 3",
              "\u201cPile type test pile\u201d does not read as English, and neither choice shows the title's words. No column changes width; a "
              "refused title shows both titles in Unit, on two lines."),
    }
    # Round 4 (#1132 stage 5 round 3, F1): each option's Drawing sheet rows and its Design and code.
    # Round 5 (#1132 stage 5 round 4, R4-1): and its other title picked, and a title it refuses.
    pictures = {letter: ["clay-light-settings-%s%s.webp" % (state, suffix)
                         for state in ("blank-sheet", "new-design", "new-top", "picked-sheet", "refused-sheet")]
                for letter, suffix in (("A", ""), ("B", "-q1b"), ("C", "-q1c"))}
    lengths = {k: [len(w) for w in q1[k]] for k in q1}
    options = []
    for letter in ("A", "B", "C"):
        first, second = q1[letter]
        rec = letter == "A"
        options.append(
            '<div class="option%s" id="q1-%s">%s<h3>Option %s: \u201c%s\u201d and \u201c%s\u201d</h3>'
            '<p class="why">%s <cite>Source: %s.</cite></p><p class="why"><strong>Cost:</strong> %s They are %d and %d '
            "characters long.</p>%s</div>"
            % (" recommended" if rec else "", letter.lower(), '<p class="badge">Recommended</p>' if rec else "", letter,
               esc(first), esc(second), esc(q1_why[letter][0]), esc(q1_why[letter][1]), esc(q1_why[letter][2]),
               lengths[letter][0], lengths[letter][1], "".join(page.figure(n) for n in pictures[letter])))
    body.append(
        '<section id="q1"><h2>Q1 \u00b7 Which words should the Test pile title list hold?</h2>'
        "<p>Settings' Test pile title is a list of the two titles you kept, %s. A blank cell takes the first. Excel offers "
        "the list's words in the cell's menu. The window shows the chosen title under Value, in italics with its \u00ab\u2193\u00bb while the cell "
        "is blank, and the other under Unit. The title the sheet prints is the same with every option: only the list's "
        "words change.</p>%s</section>"
        % (page.quote("Keep the two (Rec.)", "stage123.md"), "".join(options)))
    nav.append(("q1", "Q1"))

    # ---- Q2 (round 2, M2) ----
    q2 = {
        "A": ("Developer build first",
              "They show in a Developer build (a Debug build, or one with the diagnostic switch on), and reach a release "
              "with the first output that reads them.",
              "the project's rule for unfinished work, %s" % page.quote(
                  "an unfinished feature merges hidden (Developer-only or unwired)", "dispositions-r1.md"),
              "One switch, set at start from the build, where RebarXTables defines the tables: a release build defines "
              "the three tables without the %d columns, so a new workbook, the window and the warnings all leave them out. "
              "It is tested both ways, and taken out when the first output reads them. Your Excel runs the Developer build "
              "(use-addin -Dev), where A looks exactly like B: they differ only in a release build. A workbook made by a "
              "release build before then lacks the columns, and lists their warnings once they reach a release."
              % counts["all"]),
        "B": ("Everyone now",
              "They show in every build from the UI PR on, as an exception to the rule that an unfinished feature "
              "merges hidden.", "",
              "A value typed there changes no sheet yet, in every build."),
        "C": ("Hold the UI PR",
              "The UI PR waits for the first output that reads them; the core PR merges now.", "",
              "The UI PR waits on #1111 and #1106 and is rebased until then, and you see none of it before."),
    }
    q2_options = []
    for letter in ("A", "B", "C"):
        name, what, source, cost = q2[letter]
        rec = letter == "A"
        q2_options.append(
            '<div class="option%s" id="q2-%s">%s<h3>Option %s: %s</h3><p class="why">%s%s</p>'
            '<p class="why"><strong>Cost:</strong> %s</p></div>'
            % (" recommended" if rec else "", letter.lower(), '<p class="badge">Recommended</p>' if rec else "", letter,
               esc(name), esc(what), (" <cite>Source: %s.</cite>" % source) if source else "", esc(cost)))
    body.append(
        '<section id="q2"><h2>Q2 \u00b7 When should the %d new inputs show?</h2>'
        "<p>Nothing reads them yet: the core keeps them for outputs still to come, the schedule's CSL line and the sheet's "
        "title, table and notes. Whenever they show, a workbook made before #1132 has none of their columns: Settings then "
        "lists a warning for each of its %d (the first picture; their words are filed as #1548), and Pile types and Piles "
        "show their new columns with no mark (the second and the fourth; filed as #1531). A workbook made before #1626, as "
        "yours are, also lacks its Round as the code says, which main already lists: one warning more. Nothing in the "
        "add-in adds the "
        "columns to an old workbook. Your Excel runs the Developer build, where options A and B look the same; they "
        "differ only in what a release build shows.</p>"
        '%s<div class="gallery">%s</div></section>'
        % (counts["all"], counts["settings"], "".join(q2_options),
           page.figure("clay-light-old-top.webp") + page.figure("clay-light-old-pile-types.webp")
           + page.figure("clay-light-old-design.webp") + page.figure("clay-light-old-piles.webp")))
    nav.append(("q2", "Q2"))

    # ---- To confirm ----
    starts = {c["header"]: c for c in tables["Settings"]["columns"]}
    sources = {r["header"]: r.get("source") or "" for s in model["settingsPage"] for r in s["rows"] if r.get("header")}

    def kind(c):
        if c["type"] == "Choice":
            return "List: " + " \u00b7 ".join(c["choices"])
        return c["type"]

    rows = []
    for header in news["Settings"]:
        c = starts[header]
        start = c["start"] if c["start"] is not None else "blank"
        rows.append(("Settings", header, kind(c), c["unit"] or "", start, section_of[header], sources[header]))
    for table, key in (("Pile types", "PileTypes"), ("Piles", "Piles")):
        for header in news[key]:
            c = next(c for c in tables[key]["columns"] if c["header"] == header)
            rows.append((table, header, kind(c), c["unit"] or "", "blank", "", ""))
    table_a = ('<div class="scroll"><table><thead><tr><th>Table</th><th>Header</th><th>Kind</th><th>Unit</th>'
               "<th>A new project starts with</th><th>Settings section</th><th>Source, in the window</th></tr></thead><tbody>"
               + "".join("<tr>%s</tr>" % "".join("<td>%s</td>" % esc(x) for x in r) for r in rows) + "</tbody></table></div>")
    lines = {s["title"]: s["line"] for s in model["settingsPage"]}
    csl = next(c["header"] for c in tables["PileTypes"]["columns"] if c["header"].startswith("CSL"))
    confirm = [
        ("c-where", "Where each value goes",
         "<p>The %d Settings values are rows of the page's three sections, by who decides each, as you chose for Settings "
         "(%s, #1291): %d under Design and code, %d under Detailing and fabrication, and %d under Drawing sheet, after Key "
         "plan piles. No source says who decides the piling method, the over-casting or the CSL tube projection on every "
         "project: their place is the study's own reading, and their Sources name no one, only what a blank takes. If "
         "someone other than the engineer decides them, say who under the last question. Design and code's new rows "
         "come after Bars past zone change and Length past zone change, which #1534 added after Embedment: no row that "
         "is there already moves, and the specification's values, from the materials to the testing, follow the "
         "code's bar rules as one block (the last picture).</p>"
         % (counts["settings"], page.quote("By who decides (Recommended)", "stage123.md"), per_section["Design and code"],
            per_section["Detailing and fabrication"], per_section["Drawing sheet"]),
         ["clay-light-marked-settings-design.webp", "clay-light-marked-settings-detailing.webp",
          "clay-light-settings-new-sheet.webp", "clay-light-settings-filled-design.webp"]),
        ("c-words", "The words, units and starting values",
         "<p>Each of the %d new columns, as the code names it. A blank number takes the value a new project starts with; a "
         "blank text prints nothing; a blank list takes its first choice. Every new column is optional.</p>%s"
         % (counts["all"], table_a), ["clay-light-settings-new-detailing.webp"]),
        ("c-design-line", "Design and code's line names the specification",
         "<p>The tolerances, the tests and the over-casting come from the project's specification, so the line becomes "
         "\u201c%s\u201d Today's line names the code and the design drawings only.</p>" % esc(lines["Design and code"]),
         ["clay-light-marked-settings-top.webp"]),
        ("c-sheet-line", "Drawing sheet's line",
         "<p>Today's line is %s That is untrue of Key plan piles, already in the section, and of the new Setting-out piles: "
         "both choose what the sheet draws. The UI PR keeps today's line, as the pictures show, and the line becomes %s "
         "once the sheet prints the section's three new rows.</p>"
         % (page.quote("What every drawing sheet prints in its title block and notes.", "stage4.md"),
            page.quote("What every drawing sheet prints.", "stage4.md")),
         ["clay-light-marked-settings-sheet.webp"]),
        ("c-csl", "A blank %s shows the rule's count" % csl,
         "<p>A blank %s shows the count the rule gives for the row's Diameter, in the look of a value worked out, as "
         "Pile count's (#1562): in italics and the muted colour, with no \u00ab\u2193\u00bb. The rule is one tube "
         "per %g mm, at least %d "
         "and at most %d. It shows nothing while the Diameter is blank, not a number, 0 or less, or above %g mm, V-01's "
         "limit (P4 and P5 in the second picture). A typed 0 means none.</p>"
         % (esc(csl), rule["perTube"], rule["fewest"], rule["most"], rule["maxDiameter"]),
         ["clay-light-marked-pile-types.webp", "clay-light-pile-types-problems.webp"]),
        ("c-long", "A long text wraps",
         "<p>Today one long text, such as a full Pile tests line, widens the Value column of every section: Source goes from "
         "every row, and at %s the numbers are pushed past the edge (the first picture). With the fix, Value takes the "
         "width of every value but those of the three columns that hold a title, sentences or lines: Project, Pile tests "
         "and Project notes, "
         "each measured on one line, and at most half of what Column and Unit leave. A text wider than Value wraps within "
         "it and its row grows (the second picture), so the value is never cut and a keyboard reads it whole; a sentence "
         "or a title never moves a column. A choice counts in Value as its first, typed or as a blank shows it (in "
         "italics, with its \u00ab\u2193\u00bb), and "
         "Unit takes its width from the table's columns: every unit; in a list of three or more choices, its other "
         "choices whole; and every word. So no pick and no refused value moves a column. A choice wider than its "
         "column, such as a two-choice list's other one, wraps at its spaces and its row grows, and no line in Unit "
         "starts with a \u201c\u00b7\u201d (the last picture: "
         "Ring distribution on Even with both ends). v26 keeps every row on one line, so Against concept v26 puts this "
         "to you as better, with its sources and the session's own weighing (Long values). The editor opens in the Value cell and wraps within it (the third picture: its "
         "text is selected only so the picture shows the editor's extent; F2 puts the caret at the end). No value takes "
         "a typed line break in the window: Enter and Shift+Enter both keep the value, as today. A paste is read as the "
         "grid reads Excel's: a row of cells keeps its tabs, without the line break Excel ends a copy with, and only "
         "Project notes keep a pasted text's lines; Ctrl+Z takes it back, and a clipboard another program holds "
         "refuses it, with the grid's words. Notes are still "
         "typed in Excel, one per line (the fourth and the fifth pictures, with sample texts). The fix is built in "
         "#1132's UI PR: %s (#1504).</p>"
         % (esc(narrow), page.quote("In #1132's UI PR", "answers.md")),
         ["clay-light-settings-problems-design-before.webp", "clay-light-settings-problems-design.webp",
          "clay-light-settings-editing.webp", "clay-light-settings-sheet-filled.webp",
          "clay-light-settings-notes-editing.webp", "clay-light-marked-settings-problems.webp",
          "clay-light-settings-picked-detailing.webp"]),
        ("c-loading", "The platform's loading state",
         "<p>The platform can show the values as the loading skeleton while a workbook is read: the new rows with the "
         "rest, and the Sources show. Here no column changes width when the values arrive: Unit counts the table's "
         "columns, and Value's widest value is a choice, which counts as its first. The host does not use this state "
         "today; nothing in the add-in starts it.</p>",
         ["clay-light-settings-loading.webp"]),
    ]
    parts = []
    for anchor, heading, text, pics in confirm:
        parts.append('<section id="%s"><h3>%s</h3>%s<div class="gallery">%s</div></section>'
                     % (anchor, esc(heading), text, "".join(page.figure(p) for p in pics)))
    descriptions = "".join("<li><strong>%s</strong> (%d characters): %s</li>"
                           % (esc(t["id"]), len(t["description"]), esc(t["description"])) for t in model["tables"])
    parts.append('<section id="c-excel"><h3>The Excel tables</h3><p>Only the coordinator loads a build into your Excel, so '
                 "this mock-up has no picture of Excel's tables. They are checked in the coordinator's Excel pass on the UI "
                 "PR. Their headers and lists are the words above, and each sheet's description line reads:</p><ul>%s</ul>"
                 "</section>" % descriptions)
    parts.append('<section id="c-filed"><h3>Found and filed, not asked here</h3><ul>'
                 "<li>#1527: a new project's blank laps are worked out for fy 420, but it starts with Steel grade B500B.</li>"
                 "<li>#1528: a cut Source can be read only by hovering; the keyboard has no way to its whole text.</li>"
                 "<li>#1531: a missing optional column shows no mark on a grid page.</li>"
                 "<li>#1548: the missing-column warnings say what is missing, not what to do, and a long list of them "
                 "fills the first screen at the smallest size.</li>"
                 "<li>#1610: a refused value, typed or pasted, says nothing to a screen reader.</li>"
                 "<li>#1509: the gallery's own sample trips P-05; this page's pictures use the mock-up's own toes instead."
                 "</li></ul></section>")
    body.append('<section id="confirm"><h2>To confirm</h2><p>The study settled these from the sources and your earlier '
                "answers; you review them. Each comes with its pictures. Rows 16 to 19 and 21 of the reference sheet follow "
                "code already shipped, each naming its line; \u201cAs drawn\u201d takes them too.</p>%s</section>"
                % "".join(parts))
    nav.append(("confirm", "To confirm"))

    # ---- Q3: a row copied from Excel across a column that takes no input, in Pile types and the zone tables (the coordinator's ruling, #1132 -7971711132; #1658) ----
    # Pile types' inputs in the Excel table's order, as the model holds them: what a row copied from Excel carries.
    inputs = [c["header"] for c in tables["PileTypes"]["columns"]]
    # The window's results and their place, as the mock's code has them (RebarXResults.cs: MassPerPile, Mass and Checks,
    # right after Pile count, the study's row 11; a zone table's results sit after its last column, so only Pile types'
    # sit between inputs).
    results, anchor = ["Mass per pile", "Mass", "Checks"], "Pile count"
    after = inputs.index(anchor) + 1
    drawn = inputs[:after] + results + inputs[after:]
    results_last = inputs + results

    def paste(order, start, width):
        # TableEditor.Input.cs, PasteText: the block covers `width` visible columns from the cell it starts in, and is
        # refused whole at the first one that takes no input, or when it runs past the last column.
        at = order.index(start)
        targets = order[at:at + width]
        for k, header in enumerate(targets):
            if header in results:
                return False, "Refused at %s, where %s's value would land; nothing is written." % (
                    header, inputs[inputs.index(start) + k])
        if len(targets) < width:
            return False, "Refused: it runs past the last column."
        return True, "Taken"

    cases = [  # what is copied, its first and last column in Excel, the rows, and where it is pasted
        ("A whole row", inputs[0], inputs[-1], 1, "on the new row"),
        ("A whole row from a workbook made before #1132", inputs[0], inputs[after], 1, "on the new row"),
        ("Whole rows of three types", inputs[0], inputs[-1], 3, "on the new row"),
        ("The row's first part", inputs[0], anchor, 1, "over a type"),
        ("The row's second part", inputs[after], inputs[-1], 1, "over a type"),
        ("The cage's sizes", inputs[1], inputs[3], 1, "over a type"),
        ("A type's values without its name, from a workbook made before #1132", inputs[1], inputs[after], 1,
         "over a type"),
        ("Two columns side by side in Excel", anchor, inputs[after], 1, "over a type"),
        ("One value", anchor, anchor, 1, "over a type"),
        ("One column of three types", inputs[1], inputs[1], 3, "over three types"),
    ]
    # #1643's probe in the window (-7970715628, record/probe-1643.md), at #1607's head, before #1132's two inputs: four
    # of the cases above, by their place in the list, as drawn; with the old anchor, the results after the inputs, all
    # four were applied.
    probe = {1: False, 6: False, 7: False, 8: True}
    paste_rows, taken_drawn, taken_last, paste_numbers = [], 0, 0, set()
    for i, (name, first, final, lines, where) in enumerate(cases):
        width = inputs.index(final) - inputs.index(first) + 1
        ok_drawn, said_drawn = paste(drawn, first, width)
        ok_last, said_last = paste(results_last, first, width)
        if i in probe and (ok_drawn != probe[i] or not ok_last):
            raise SystemExit("Q3: %r does not do what #1643's probe saw" % name)
        taken_drawn += ok_drawn
        taken_last += ok_last
        paste_numbers |= {str(width), str(lines)}
        values = ("1 value" if width == 1 and lines == 1 else "%d values" % width if lines == 1
                  else "%d rows of 1 value" % lines if width == 1 else "%d rows of %d values" % (lines, width))
        paste_rows.append((name, "%s to %s" % (first, final) if width > 1 else first, values, where, said_drawn, said_last))
    refused = len(cases) - taken_drawn
    paste_numbers |= {str(len(cases)), str(taken_drawn), str(refused), str(taken_last), str(len(probe))}
    counts_said = "As drawn, the window takes %d of these %d pastes from Excel and refuses %d." % (
        taken_drawn, len(cases), refused)
    last_said = "all %d" % len(cases) if taken_last == len(cases) else "%d of the %d" % (taken_last, len(cases))
    paste_table = ('<div class="scroll"><table><thead><tr><th>Copied from Excel</th><th>Its columns</th><th>Values</th>'
                   "<th>Pasted</th><th>As drawn</th><th>Had the results come after the inputs</th></tr></thead><tbody>"
                   + "".join("<tr>%s</tr>" % "".join("<td>%s</td>" % esc(x) for x in r) for r in paste_rows)
                   + "</tbody></table></div>")
    # The zone tables (#1658 -7974463452 read #1665's code at 7f3c4f0e, whose paste rule and zone columns are the
    # mock's; no probe has run on them). Excel's zone
    # table holds Type, No., Length and the zone's two inputs (RebarXTables.ZoneColumns); the window puts From–to right
    # after Length (RebarXDerived.ZoneSpans) and the results after the last column (RebarXResults.ZoneColumns). Where a
    # type is chosen, as one is once Pile types holds a type, Type and No. are the page's to fill and closed to a paste
    # (RebarXContent.ZoneFillOf, TableView.SetFilled).
    span = "From–to"
    zone_inputs = [("the longitudinal bars", ("Count", "Bar")), ("the spiral", ("Bar", "Pitch")),
                   ("the rings", ("Bar", "Spacing"))]
    z_excel = ["Type", "No.", "Length"] + list(zone_inputs[0][1])
    z_drawn = z_excel[:3] + [span] + z_excel[3:]
    z_moved = z_excel + [span]
    z_filled = z_excel[:2]

    def zone_paste(order, start, width, filled=None):
        # The grid's rule, as for Pile types: refused whole at the first column that takes no input, a column the page
        # fills among them, or when it runs past the last column.
        at = order.index(start)
        targets = order[at:at + width]
        for k, header in enumerate(targets):
            if header == span:
                return False, "Refused at %s, where %s's value would land; nothing is written." % (
                    header, z_excel[z_excel.index(start) + k])
            if header in (z_filled if filled is None else filled):
                return False, "Refused at %s, which the page fills; nothing is written." % header
        if len(targets) < width:
            return False, "Refused: it runs past the last column."
        return True, "Taken"

    z_cases = [  # what is copied, its first and last column in Excel, the rows, and where it is pasted
        ("A whole zone row", z_excel[0], z_excel[-1], 1, "on the new row"),
        ("Whole rows of a type's three zones", z_excel[0], z_excel[-1], 3, "on the new row"),
        ("A zone's sizes", z_excel[2], z_excel[-1], 1, "over a zone"),
        ("The zone's two inputs", z_excel[3], z_excel[-1], 1, "over a zone"),
        ("One value", z_excel[2], z_excel[2], 1, "over a zone"),
        ("One column of three zones", z_excel[2], z_excel[2], 3, "over three zones"),
    ]
    # #1658 -7974463452 read four of these, naming no state: a whole row and a zone's sizes refused at From–to, the two
    # inputs and a Length alone applied. The session's own reading of ZoneFillOf and CageShowsTypes (R10-2, R13-1):
    # those are the outcomes where no type is chosen, which is only while Pile types is not in the workbook or could not
    # be read (Unread's words, R14-1); where a type is chosen, the page fills Type and No., so a whole row is refused at
    # Type wherever From–to sits.
    z_read = {0: False, 2: False, 3: True, 4: True}
    z_rows, z_taken, z_taken_moved, z_free_moved, z_free_drawn = [], 0, 0, 0, 0
    for i, (name, first, final, lines, where) in enumerate(z_cases):
        width = z_excel.index(final) - z_excel.index(first) + 1
        ok_drawn, said_drawn = zone_paste(z_drawn, first, width)
        ok_moved, said_moved = zone_paste(z_moved, first, width)
        ok_free, said_free = zone_paste(z_drawn, first, width, ())
        ok_free_moved, _ = zone_paste(z_moved, first, width, ())
        if i in z_read and (ok_free != z_read[i] or ok_drawn != z_read[i]):
            raise SystemExit("Q3: %r does not give the outcome #1658 -7974463452 read" % name)
        if i == 0 and not said_free.startswith("Refused at " + span):
            raise SystemExit("Q3: #1658 -7974463452 reads a whole zone row as refused at From–to")
        if i == 0 and ok_moved:
            raise SystemExit("Q3: a whole zone row would be taken with From–to moved, against the session's reading")
        z_free_moved += ok_free_moved
        z_free_drawn += ok_free
        z_taken += ok_drawn
        z_taken_moved += ok_moved
        paste_numbers |= {str(width), str(lines)}
        values = ("1 value" if width == 1 and lines == 1 else "%d values" % width if lines == 1
                  else "%d rows of 1 value" % lines if width == 1 else "%d rows of %d values" % (lines, width))
        z_rows.append((name, "%s to %s" % (first, final) if width > 1 else first, values, where, said_drawn, said_moved))
    z_refused = len(z_cases) - z_taken
    z_gained = z_taken_moved - z_taken
    if z_free_moved != len(z_cases):
        raise SystemExit("Q3: with no type chosen, From–to after the inputs no longer takes every zone paste")
    if z_free_drawn != z_taken:
        raise SystemExit("Q3: as drawn, the zone tables no longer take as many pastes with no type chosen as with one")
    paste_numbers |= {str(len(z_cases)), str(z_taken), str(z_refused), str(z_taken_moved), str(z_gained)}
    z_others = ", and ".join("%s and %s for %s" % (a, b, where) for where, (a, b) in zone_inputs[1:])
    z_table = ('<div class="scroll"><table><thead><tr><th>Copied from Excel</th><th>Its columns</th><th>Values</th>'
               "<th>Pasted</th><th>As drawn, a type chosen</th><th>Had From–to come after the inputs, a type chosen</th>"
               "</tr></thead><tbody>"
               + "".join("<tr>%s</tr>" % "".join("<td>%s</td>" % esc(x) for x in r) for r in z_rows)
               + "</tbody></table></div>")
    paste_table += (
        "<p>The three zone tables refuse the same way (#1658 -7974463452, read from the code; no probe has run on them). "
        "Excel's zone table holds its columns side by side: %s for %s, with %s, in place of %s and %s. In the window, "
        "From–to sits right after %s, and the results after the last column. Where a type is chosen, as one is "
        "whenever Pile types is read and holds a type, the page fills %s and %s and closes them to a paste. #1658 "
        "reads a whole row as refused at From–to: that is where no type is chosen, which is only while Pile types is "
        "not in the workbook or could not be read. While Pile types is read and holds no type, Cage shows the Pile "
        "types table and no zone table. Where no type is chosen and a zone table is read, "
        "From–to after the inputs would take all %d; while Excel is busy no table is read, and none takes a paste. Excel's zone table has no From–to at all. Where a type is "
        "chosen, the last column moves From–to after the inputs only to show that it would not be enough: "
        "a whole row would still be refused, at %s.</p><p>As drawn, the zone tables take %d of these %d pastes and "
        "refuse %d, whether a type is chosen or not; with From–to after the inputs, they would take %d where a type "
        "is chosen. The table gives each paste where a type is chosen.</p>%s"
        % (", ".join(z_excel), zone_inputs[0][0], z_others, z_excel[3], z_excel[4], z_excel[2], z_filled[0],
           z_filled[1], len(z_cases), z_excel[0], z_taken, len(z_cases), z_refused, z_taken_moved, z_table))
    refusal = "Error: [words pending #296]"
    said_refusal = esc("\u00ab%s\u00bb" % refusal)
    zones = "the three zone tables, for the longitudinal bars, the spiral and the rings"
    q3 = {
        "A": ("Refuse it, as today",
              "As today, %d of Pile types' %d pastes are refused, each whole, with nothing written. A type, or many, "
              "goes in as two copies and two pastes: %s to %s, then %s to %s. In the zone tables, %d of their %d are "
              "refused: a zone goes in as two copies and two pastes, %s, then its two inputs, while the page fills %s and "
              "%s itself."
              % (refused, len(cases), inputs[0], anchor, inputs[after], inputs[-1], z_refused, len(z_cases),
                 z_excel[2], z_filled[0], z_filled[1]),
              "#147's row 28, which the grid's study settled from the sources (#147 -7761004514) and you reviewed with its "
              "pictures (#147 -7768873517); the zone tables, which already refuse a row across From\u2013to (#1643 "
              "-7970715628; #1658 -7974463452, read from the code); and v26's order (#1644; the coordinator's ruling, #1132 -7970605970). A keeps both rules "
              "as they stand. No source weighs a second paste against a study: that weighing is the session's own",
              "None to build. A refused paste reads \u00ab%s\u00bb on Mass per pile, in the paste's first row. #296's "
              "words would say why; #296 is paused, so they have no date (#1658). A row copied in the window itself "
              "does not paste back whole either: today's copy starts with a blank field and holds the \u00d7 and the "
              "results (#1664, open). Once #1664 lands, it holds Excel's columns in Excel's order, so under A it too "
              "goes back in two pastes." % refusal),
        "B": ("Take it, after a study",
              "Once the study lands, the window takes %s of Pile types' pastes, each value still checked against its "
              "column; until then, as A. The study decides how a block lands in the inputs on either side of a column "
              "that takes no input. It reaches Pile types and %s: their From\u2013to, and their Type and No. where a "
              "type is chosen. There, moving From–to after the zone's inputs would take only %d more of their %d pastes: "
              "the page fills Type and No., so a whole zone row is taken only if the paste skips the columns the page "
              "fills, and the study decides what a pasted Type and No. do."
              % (last_said, zones, z_gained, len(z_cases)),
              "",
              "An mbi-design study, then a change to the paste in the platform's grid (TableEditor.Input.cs), which "
              "every module's tables share: its own piece of work, outside RebarX's four tracks. The core PR and the UI "
              "PR do not wait for it."),
    }
    if said_refusal not in esc(q3["A"][3]):
        raise SystemExit("Q3: A's cost does not quote the refusal")
    quoted_refusal = page.quote(refusal, "probe-1643.md")
    q3_options = []
    for letter in ("A", "B"):
        name, what, source, cost = q3[letter]
        rec = letter == "A"
        q3_options.append(
            '<div class="option%s" id="q3-%s">%s<h3>Option %s: %s</h3><p class="why">%s%s</p>'
            '<p class="why"><strong>Cost:</strong> %s</p></div>'
            % (" recommended" if rec else "", letter.lower(), '<p class="badge">Recommended</p>' if rec else "", letter,
               esc(name), esc(what), (" <cite>Source: %s.</cite>" % esc(source)) if source else "",
               esc(cost).replace(said_refusal, quoted_refusal)))
    body.append(
        '<section id="q3"><h2>Q3 \u00b7 Should a row copied from Excel paste across a column that takes no input?</h2>'
        "<p>Pile types now shows its results right after %s, as v26 does. So in the window its inputs no longer sit "
        "side by side: %s, then the results %s, then %s. The \u00d7 after Type takes no value, and a paste passes over "
        "it. This order is not asked here: the coordinator ruled it, to match v26 under your rule (#1644; #1132 "
        "-7970605970). Excel's Pile types table holds only the inputs, side by side: %s. A paste covers as many "
        "columns as it has values, from the cell it starts in. One that reaches a column that takes no input, such as a "
        "result, is refused whole, with nothing written: #147's row 28, which the grid's study settled from the sources and "
        "you reviewed with its pictures (#147 -7761004514, -7768873517), as the platform's grid applies it "
        "(TableEditor.Input.cs). The zone tables do the same; their pastes follow Pile types' below.</p>"
        "<p>%s Had the results come after the inputs, as #1607 first drew them, it would take %s; the last column shows "
        "that order only to compare. Taken means the block reaches no column that takes no input: each value is still "
        "checked against its column, as a typed one is. The table applies the grid's paste rule to the order the Pile "
        "types pictures draw. #1643 ran %d of these pastes in the window, at #1607's head, before #1132's two inputs: "
        "the older workbook's row, %s to %s; its values without the name, %s to %s; %s to %s; and one value, %s. Each "
        "did as the table says (-7970715628).</p>%s"
        "<p>Two settled rules meet here. #147's row 28 refuses a paste over a column that takes no input, and v26's "
        "order puts the results between the inputs. No source says which gives way. The coordinator ruled that you "
        "hear it (#1658).</p>%s"
        "</section>"
        % (anchor, ", ".join(inputs[:after]), ", ".join(results), ", ".join(inputs[after:]), ", ".join(inputs),
           counts_said, last_said, len(probe), inputs[0], inputs[after], inputs[1], inputs[after], anchor,
           inputs[after], anchor, paste_table, "".join(q3_options)))
    nav.append(("q3", "Q3"))

    # ---- Against concept v26 (the owner's rule of 2026-12-23, #1644) ----
    def names(title):
        rows = next(s["rows"] for s in model["settingsPage"] if s["title"] == title)
        return ", ".join(r["header"] for r in rows if r.get("header") in news["Settings"])

    titles = [s["title"] for s in model["settingsPage"]]
    v26_map = [
        ("Settings: " + names(titles[0]), "Settings, Project specs: the project's own values, which a pile type may override. v26 keeps Cover there, and its drawing's notes say the steel grade comes from the project.", "%s, by who decides" % titles[0]),
        ("Settings: " + names(titles[1]), "Settings, Bars: stock, laps, and how the bars are cut and placed.", "%s, by who decides" % titles[1]),
        ("Settings: " + names(titles[2]), "None: v26's Settings has no rows for the sheet, whose title block v26 draws on its Drawing page. The rows follow v26's table, but the Test pile title's other choice wraps, where v26 keeps every row on one line (Long values, below).", "%s, after Key plan piles" % titles[2]),
        ("Pile types: " + ", ".join(news["PileTypes"]), "Pile types: Mark, Diameter, Cover, Cage, Piles, then Steel per pile and Total, one per pile and one per type, and Checks, then the inputs v26 adds later. Inputs that nothing reads yet sit there, after Checks.", "After Checks, with Bottom cover: #1607's results, on main since #1654, follow Pile count (the last item below)"),
        ("Piles: " + ", ".join(news["Piles"]), "Piles: Pile, Type, Easting, Northing, Cut-off, Toe, Cap top. A level, so beside Cut-off, Toe and Cap top, in metres to two decimals.", "After Toe, with the levels; in metres to two decimals, as Cut-off and Toe"),
    ]
    v26_table = ('<div class="scroll"><table><thead><tr><th>New inputs</th><th>Concept v26\'s screen, and where '
                 "they would sit there</th><th>The mock</th></tr></thead><tbody>"
                 + "".join("<tr>%s</tr>" % "".join("<td>%s</td>" % esc(x) for x in r) for r in v26_map)
                 + "</tbody></table></div>")
    v26_diffs = [
        ("Later marks", "v26 marks an input that nothing reads yet: Later, with its issue, beside its name in Settings' Project specs, and as a note on Pile types. The %d new inputs carry no such mark, and nothing reads them yet (Q2). Main's record and grid draw no badge at all: v26's fixed and decided badges are missing too." % counts["all"],
         "Filed on #1289: a badge in the record and the grid, Later among them. Until it lands, a release build shows none of the %d under Q2's recommended A, and the Developer build shows them without the mark; under B, every build does." % counts["all"]),
        ("The sections", "v26 groups Settings as From the code, Bars and Project specs; the mock keeps main's three, by who decides.",
         "Settled by your answer on #1291 -7904100550, given after v26 was drawn: no change."),
        ("Platform's place", "v26 keeps the levels together: Cut-off, Toe, Cap top. The mock first put Platform last, after Cap, because RebarXTables appends every new column.",
         "Matched: Platform now follows Toe, by the coordinator's ruling under your rule; RebarX UI quality's read recommends it too. On key plan and Cap move one column to the right in a new workbook; the code reads Piles by name, so no reader moves."),
        ("The record's third header", "v26 calls it Unit or other choices; main's record calls it Unit, and shows a list's other choices under it, as the Test pile title does (Q1).",
         "Filed on #1289: one header for every record page, main's and not step 3's."),
        ("The record's look", "v26 sets larger type on taller rows, the section's line beside its title, and Source in grey; it also has the SETTINGS chip, the reference card and the laps and cover sketch beside the table.",
         "On #1289: the chip, the card and the sketch are on its concept-gap list already; the type, the line and the grey Source are filed now."),
        ("Long values", ("html", "In v26, " + page.quote("Every record row is one line, 34 CSS px, which is 51 at 150 %", "v26-check-1132.md")
          + ", and main keeps one line too. The mock wraps a value, or a list's other choices, where it is wider than its "
          "column, and the row grows: " + page.quote("Ring distribution's Unit takes two lines, \"Even with both ends ·\" and \"From top\". The row is 61, rule to rule", "v26-check-1132.md")
          + ", in a new project's Settings; the Test pile title's other choice takes two lines the same way; and "
          + page.quote("A Pile tests line of 122 characters takes five lines in Value. The row is 121, rule to rule", "v26-check-1132.md") + "."),
         ("html", "For you to judge as better, as To confirm's «A long text wraps» asks: wrapping cuts nothing in Value or "
          "Unit, and no pick moves a column. Supabase's table (<code>table.mdx@86c813ec:57-61</code>) and Windows' "
          "typography let a cell's text wrap (the sheet's row 24); no source weighs a taller row against v26's one "
          "line and a cut Source at " + narrow + ": that weighing is the session's own. One line would take its "
          "room from Source: "
          + page.quote("Unit needs about 236 px (Ring distribution) to 241 px (Test pile title). Today it is 167 (964–1130), so it would grow by about 70.", "v26-check-1132.md")
          + " " + page.quote("At 600 × 400 those 70 px come out of Source, which is 273 wide (652–924). That leaves about 203.", "v26-check-1132.md")
          + " " + page.quote("The longest new Source, \"The engineer; blank = 75, for 1:75\", has 235 px of ink (656–890), so it would be cut.", "v26-check-1132.md"))),
        ("The grids' look", "v26 separates thousands, draws a true minus and groups a coordinate's digits; main shows the numbers as Windows writes them. Units in the headers are main's since #1665, by your answer to #1377's second question, headers only. v26 has them in Pile types; in Piles its headers have none, and the line above the table names the metres. v26 also draws the grid on white, in its own type sizes and cell insets, on taller rows.",
         "#1377 holds much of the grid's look, and #1395 the thousands separators; the true minus and the grouped digits are filed on #1289. No issue held the white ground, the type size, the header's type or the cell inset: #1644's checklist asks you about the first three, and not about the inset. All four are filed on #1289 now. The row height is your answer on #147; the checklist asks you again whether v26's taller rows should replace it. #1705, a draft, brings v26's font, header band, row lines and taller rows to these tables. Once it merges, the window will look different from these pictures, and each size will cut the columns elsewhere; no question here changes."),
        ("Pile types' two inputs", "v26 draws the inputs it adds later, which nothing reads yet, after the results and Checks. CSL tube count and Test pile are such inputs. #1607 adds the results to Pile types, now right after Pile count.",
         "Matched: the coordinator ruled that a new input with no place in v26 goes after Checks, and that Pile types' results sit right after Pile count. Main has those results since #1654, which reapplied #1607 after its revert, and the mock holds main: Mass per pile, Mass and Checks follow Pile count, and CSL tube count and Test pile follow Bottom cover, after Checks. The rule has two costs. A block pasted across the results, from Excel or not, is refused whole, so a Pile types row copied from another workbook no longer pastes in one piece; the two inputs widen that, with two more columns beyond the results, and Q3 asks whether such a paste should be taken. And at " + narrow + ", as the table opens, both are out of view, as the Pile types comparison below shows; at " + wide + " CSL tube count is whole and only Test pile's edge shows. A scroll brings them in."),
    ]
    v26_cite = {"Long values": "#1132 -7974516739, miss 1 of the check against RebarX UI quality's checklist (#1644 -7973478070)",
                "The grids' look": "#1377 -7954101384, your answer on the units; #1132 -7974516739, note 1; #1289 -7974525279, the gaps filed now; #1644 -7973465530, "
                                   "open questions 1, 2, 3 and 7, and -7973459433, open questions 1 and 13",
                "Platform's place": "#1132 -7969869990, the ruling word for word; #1132 -7969736447, the read",
                "Pile types' two inputs": "#1132 -7970605970, the ruling word for word; #1607 -7969865190, #1607's order; #1643 -7970715628, the paste"}
    v26_html = lambda x: x[1] if isinstance(x, tuple) else esc(x)
    v26_list = "".join("<li><strong>%s.</strong> %s%s <em>%s</em></li>" % (esc(a), v26_html(b), (" <cite>Source: %s.</cite>" % esc(v26_cite[a])) if a in v26_cite else "", v26_html(c)) for a, b, c in v26_diffs)
    body.append(
        '<section id="v26"><h2>Against concept v26</h2>'
        "<p>Your rule of 2026-12-23 (#1644): each piece of the window is put beside concept v26 before it merges, "
        "like it or better. v26 has no row for any of the %d new inputs: it was drawn before #1132. So each is "
        "mapped to the v26 screen where it would sit, and takes that screen's look. Their look against the design "
        "system is the reference sheet's, row by row, below.</p>%s"
        "<p>The differences, each settled one of four ways: matched in the mock, settled by your answer, left "
        "to the issue that holds it, #1289, #1377 or #1395, when it is bigger than step 3, or put to you as better. Two are matched in the mock, Platform's place and Pile "
        "types' two inputs, and one is yours to judge, Long values; "
        "each of the others is main's own, bigger than step 3, or settled already.</p><ol>%s</ol>"
        "<p>v26 is drawn from its own page by headless Edge at 150 %%, opened on each page as its own review pins "
        "open it, at the mock's two sizes, above the mock in Clay light. RebarX UI quality read them apart from "
        "this study (#1132 -7969736447): it agrees with the rest, and its two corrections are the last two items. Its checklist (#1644 "
        "-7973478070) was then measured, row by row, on the new inputs' pictures (#1132 -7974516739): every row "
        "matches, is held elsewhere or does not apply, but for Long values; and four gaps of the grids' look that this "
        "page had said #1377 holds were held by no issue (The grids' look).</p>"
        '<div class="gallery">%s</div></section>'
        % (counts["all"], v26_table, v26_list,
           page.figure("clay-light-v26-settings.webp") + page.figure("clay-light-v26-pile-types.webp")
           + page.figure("clay-light-v26-piles.webp") + page.figure("clay-light-v26-settings-whole.webp")))
    nav.append(("v26", "Against v26"))

    # ---- The record: stage 4's sheet and stage 5's review, word for word ----
    body.append('<section id="sheet"><h2>The mock-up and its reference sheet</h2><p>Stage 4\'s record on #1132, as drawn '
                "a fifteenth time, after the review's fifteenth round, word for word.</p>%s</section>"
                % "".join(render(b, "stage4-r15.md") for b in blocks(record["stage4-r15.md"])))
    nav.append(("sheet", "Reference sheet"))
    body.append('<section id="review"><h2>The review</h2><p>Stage 5\'s record on #1132, word for word.</p>%s</section>'
                % "".join(render(b, "stage5.md") for b in blocks(record["stage5.md"])))
    nav.append(("review", "The review"))

    # ---- Every other picture ----
    every, every_counts = [], []
    for theme, words in THEMES:
        names = [n for n in shots if shots[n]["theme"] == theme and n not in page.used]
        names.sort(key=lambda n: (list(STATES).index(shots[n]["state"]), n))
        every_counts.append(len(names))
        every.append('<details><summary>%s \u00b7 %d images</summary><div class="gallery">%s</div></details>'
                     % (words, len(names), "".join(page.figure(n) for n in names)))
    body.append('<section id="every"><h2>Every other picture</h2><p>The other states, at both sizes, in both themes.</p>%s</section>'
                % "".join(every))
    nav.append(("every", "Every picture"))

    lead = ('<p class="lead">#1132 adds %d inputs to RebarX: %d in Settings, %d in Pile types and %d in Piles. This page '
            "asks three questions, Q1, Q2 and Q3, and shows the rest for you to confirm, each with its pictures.</p>"
            '<p class="lead">Every picture is the real window, drawn by the add-in\'s own code on a mock-up branch that never '
            "merges, at %s and at the minimum %s, side by side, at %s %%. Click a picture to see it at full size. Nothing is "
            "built before your answers.</p>"
            '<p class="lead">The pictures were taken just before main merged #1702. So Settings\' Embedment row shows 75 with no '
            "Source here, and the window now starts a new project at 100, with a Source. It is not one of #1132's inputs, and "
            "no question here turns on it.</p>"
            % (counts["all"], counts["settings"], counts["types"], counts["piles"], esc(wide), esc(narrow), scale))
    footer = ("<p><strong>How this page was built.</strong> Its pictures are the gallery's captures of the mock-up, "
              "<code>mock/1132-step3-columns</code> at <code>%s</code>, which holds main at <code>%s</code>, with "
              "#1607's result columns (#1654) and #1626's box; its words are read from that code or quoted from "
              "the record (%s). <code>build.py</code> checks every quote against the record and every number against "
              "what it read, and writes no page while one fails. Xadd-in has no <code>mbi-ask</code> profile yet (#685), so "
              "the page follows the skill's own defaults.</p>"
              % (esc(args.mock), esc(args.main),
                 "; ".join("<cite>%s: %s</cite>" % (esc(k), esc(v)) for k, v in RECORD.items())))
    title = "RebarX: #1132's new inputs, three questions and what to confirm"
    search = ("A decision page for RebarX's #1132 inputs: the Test pile title list's words as three drawn options, when "
              "the new inputs show, and whether a row copied from Excel pastes across a column that takes no input, the "
              "recommended first, and the placements, words and long-text wrap to confirm, as "
              "screenshots of the real window at two sizes, with the reference sheet, the review and a side-by-side check "
              "against the module's concept.")
    template = TEMPLATE.read_text(encoding="utf-8")
    for key, text in {"PAGE_TITLE": title, "SEARCH": search, "TITLE": title, "LEAD": lead,
                      "NAV": "".join('<a href="#%s">%s</a>' % (a, esc(t)) for a, t in nav),
                      "BODY": "\n".join(body), "FOOTER": footer,
                      "LAYOUT_CHECK": LAYOUT_CHECK.read_text(encoding="utf-8")}.items():
        template = template.replace("{{%s}}" % key, text)
    if "{{" in template:
        raise SystemExit("a placeholder is left: " + re.search(r"\{\{\w+\}\}", template).group(0))

    questions = {"questions": [
        {"header": "Q1 Title list", "multiSelect": False,
         "question": "Which words should Settings' Test pile title list hold? (page, Q1)",
         "options": [{"label": "Option %s%s" % (k, " (Recommended)" if k == "A" else ""),
                      "description": "\u201c%s\u201d and \u201c%s\u201d. %s Cost: %s"
                                     % (q1[k][0], q1[k][1], q1_why[k][0], q1_why[k][2])} for k in ("A", "B", "C")]},
        {"header": "Q2 Inputs", "multiSelect": False,
         "question": "When should the %d new inputs show? (page, Q2)" % counts["all"],
         "options": [{"label": "%s%s" % (q2[k][0], " (Recommended)" if k == "A" else ""),
                      "description": "%s Cost: %s" % (q2[k][1], q2[k][3])} for k in ("A", "B", "C")]},
        {"header": "The rest", "multiSelect": False,
         "question": "Do the placements, the words, the two section lines, the derived CSL count and the long-text wrap "
                     "stand as drawn? (page, To confirm)",
         "options": [{"label": "As drawn (Recommended)",
                      "description": "Build the core PR and the UI PR as the page shows. Piling method, Over-casting and "
                                     "CSL tube projection stay in Design and code, their Sources naming no one."},
                     {"label": "Keep today's two lines",
                      "description": "As drawn, but Design and code's line stays as it is today, and Drawing sheet's "
                                     "line keeps today's words after the sheet prints its new rows."}]},
        {"header": "Q3 Paste", "multiSelect": False,
         "question": "Should a row copied from Excel paste across a column that takes no input, such as Pile types' results or a zone table's From–to? (page, Q3)",
         "options": [{"label": "%s%s" % (q3[k][0], " (Recommended)" if k == "A" else ""),
                      "description": "%s Cost: %s" % (q3[k][1], q3[k][3])} for k in ("A", "B")]},
    ]}
    allowed = numbers(json.dumps(models, ensure_ascii=False)) | numbers(json.dumps(shots)) | numbers(args.mock) | numbers(args.main)
    allowed |= {str(v) for v in counts.values()} | {str(v) for v in per_section.values()} | {str(c) for c in every_counts}
    allowed |= {str(n) for k in lengths for n in lengths[k]}
    allowed |= {str(len(t["description"])) for t in model["tables"]}
    allowed |= {str(more)}
    allowed |= paste_numbers
    return template, {"page": page, "shots": shots, "questions": questions, "record": record, "allowed": allowed}


def numbers(text: str) -> set[str]:
    found = set(re.findall(r"\d+(?:\.\d+)?", text))
    return found | {n[:-2] for n in found if n.endswith(".0")}


class OwnWords(HTMLParser):
    """The page's own words: everything a reader sees but the record's quotes, code, citations and the head."""
    SKIP = {"head", "script", "style", "code", "cite", "title"}
    VOID = {"img", "br", "meta", "link", "input", "hr"}

    def __init__(self):
        super().__init__()
        self.stack: list[bool] = []
        self.text: list[str] = []

    def handle_starttag(self, tag, attrs):
        if tag in self.VOID:
            return
        skip = tag in self.SKIP or "quote" in (dict(attrs).get("class") or "").split()
        self.stack.append(skip or (self.stack[-1] if self.stack else False))

    def handle_endtag(self, tag):
        if tag in self.VOID:
            return
        if self.stack:
            self.stack.pop()

    def handle_data(self, data):
        if not (self.stack and self.stack[-1]):
            self.text.append(data)


def check(page_html: str, built: dict) -> int:
    page: Page = built["page"]
    record = built["record"]
    errors = []
    for text, src in page.quotes:
        if squeeze(text) not in squeeze(record[src]):
            errors.append("quote not word for word in %s: %r" % (src, text))
    for name in built["shots"]:
        if name not in page.used:
            errors.append("picture not on the page: " + name)
    if len(page.used) != len(set(page.used)):
        errors.append("a picture is on the page twice")
    reader = OwnWords()
    reader.feed(page_html)
    text = " ".join(reader.text)
    text = re.sub(r"#\d+(?: -\d+)?", " ", text)
    text = re.sub(r"-\d{9,}", " ", text)
    text = re.sub(r"\d{4}-\d{2}-\d{2}", " ", text)
    # Names, not values: a check's code (V-01), a row of the reference map, an answer's number, a question's.
    text = re.sub(r"\b[A-Z]-\d{2}\b", " ", text)
    text = re.sub(r"\b[Rr]ows? \d+(?:(?:, | and | to )\d+)*", " ", text)
    text = re.sub(r"\banswer \d+", " ", text)
    text = re.sub(r"\bQ\d\b", " ", text)
    for n in sorted(numbers(text)):
        if n not in built["allowed"]:
            errors.append("a number tied to no value: " + n)
    for q in built["questions"]["questions"]:
        rec = [i for i, o in enumerate(q["options"]) if "(Recommended)" in o["label"]]
        if rec != [0]:
            errors.append("a question without exactly one recommended option, first: " + q["header"])
    for e in errors:
        print("CHECK:", e)
    return len(errors)


def main(argv):
    parser = argparse.ArgumentParser()
    for name in ("--shots", "--model", "--model-b", "--model-c", "--measure", "--record", "--mock", "--main", "--out"):
        parser.add_argument(name, required=True)
    args = parser.parse_args(argv)
    page_html, built = build(args)
    if check(page_html, built):
        raise SystemExit("no page written: the checks failed")
    out = pathlib.Path(args.out)
    out.write_text(page_html, encoding="utf-8")
    (out.parent / "question.json").write_text(json.dumps(built["questions"], indent=1, ensure_ascii=False), encoding="utf-8")
    print("%s: %d KB, %d pictures, %d quotes, checks clean" % (out, len(page_html) // 1024, len(built["page"].used),
                                                              len(built["page"].quotes)))


if __name__ == "__main__":
    main(sys.argv[1:])

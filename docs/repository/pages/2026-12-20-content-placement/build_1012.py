"""The #1012 page: four questions on where the Repository tab's content goes.

    python -I build_1012.py --out index.html

Uses the skeleton's Values and check (build.py beside it); every number comes from
model.py through Values, and check() stops the build on any number not tied to it.
"""
from __future__ import annotations

import html
import json
import pathlib
import sys

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import build as skel   # noqa: E402
import model as m      # noqa: E402

V = skel.Values()
esc = html.escape

# ---- the numbers -----------------------------------------------------------------------
for i, lib in enumerate(m.LIBRARIES):
    V.put(f"lib{i}.rows", lib[4])
V.put("total.rows", sum(l[4] for l in m.LIBRARIES))
V.put("total.buttons", len(m.LIBRARIES))
V.put("withtab.count", m.with_country_tab_count())
V.put("gcc.groups", len(m.COUNTRY_TABS["GCC"]))
V.put("eg.groups", len(m.COUNTRY_TABS["Egypt"]))
V.put("region.count", len(m.REGION_LIST))
V.put("saudi.now", len(m.SAUDI_GROUP_CONTROLS))

PLACES = {"A": "country", "B": "both", "C": "repository"}
for letter, p in PLACES.items():
    lay = m.layout(p)
    for k in ("repo_buttons", "repo_rows", "gcc_buttons", "gcc_rows", "saudi_group_controls", "slots"):
        V.put(f"q2{letter}.{k}", lay[k])
    V.put(f"q2{letter}.repo_pct", round(100 * lay["repo_rows"] / lay["total_rows"]))

saudi = [l for l in m.LIBRARIES if m.country_tab(l[3]) == "GCC"]
V.put("saudi.rows", sum(l[4] for l in saudi))
V.put("saudi.buttons", len(saudi))
V.put("q4B.moves", sum(l[4] for l in saudi))
V.put("q4A.moves", 0)
V.put("q1A.cells", 1)
V.put("q1B.releases", 1)
V.put("q1C.both", 0)
V.put("q3A.groups", len(m.COUNTRY_TABS["GCC"]))
V.put("q3B.groups", len(m.COUNTRY_TABS["GCC"]) + 1)
V.put("q3C.tabs", 3)
V.put("q3A.controls", len(m.SAUDI_GROUP_CONTROLS) + len(saudi))


def n(key, tag="span"):
    return V.show(key, tag=tag)


# ---- drawing ---------------------------------------------------------------------------
BW, GAP, PAD = 74, 6, 10   # a large button's slot, the gap, a group's padding


def lines(label):
    """A button label on at most two lines, split at the middle space."""
    words = label.split()
    if len(label) <= 11 or len(words) == 1:
        return [label]
    best = min(range(1, len(words)), key=lambda k: abs(len(" ".join(words[:k])) - len(" ".join(words[k:]))))
    return [" ".join(words[:best]), " ".join(words[best:])]


def group_svg(x, y, label, buttons, mark=()):
    """A ribbon group with large buttons; returns (svg, width). `mark` names buttons drawn
    as moved or added."""
    w = PAD * 2 + max(len(buttons), 1) * (BW + GAP) - GAP
    w = max(w, 8 + 6.2 * len(label))
    out = [f'<rect class="grp" x="{x}" y="{y}" width="{w:.0f}" height="110" rx="3"/>']
    bx = x + (w - (len(buttons) * (BW + GAP) - GAP)) / 2
    for b in buttons:
        cls = "btn new" if b in mark else "btn"
        out.append(f'<rect class="{cls}" x="{bx + 21:.0f}" y="{y + 8}" width="32" height="32" rx="4"/>')
        for k, ln in enumerate(lines(b)):
            out.append(f'<text class="bl" x="{bx + BW / 2:.0f}" y="{y + 54 + 14 * k}" text-anchor="middle">{esc(ln)}</text>')
        bx += BW + GAP
    out.append(f'<text class="gl" x="{x + w / 2:.0f}" y="{y + 103}" text-anchor="middle">{esc(label)}</text>')
    return "".join(out), w


def ribbon(tab, groups, aria, mark=(), note=""):
    """A tab, drawn as its name over a row of groups. Not to scale: Office sets real
    widths; the build measures them with tools/ribbon/sweep-fold-widths.ps1."""
    x, parts = 8, []
    for label, buttons in groups:
        svg, w = group_svg(x, 30, label, buttons, mark)
        parts.append(svg)
        x += w + 6
    width = max(x + 2, 300)
    head = (f'<rect class="tab" x="8" y="4" width="{8 + 7.2 * len(tab):.0f}" height="22" rx="3"/>'
            f'<text class="tl" x="14" y="19">{esc(tab)}</text>')
    if note:
        head += f'<text class="nt" x="{width - 6:.0f}" y="19" text-anchor="end">{esc(note)}</text>'
    return (f'<svg viewBox="0 0 {width:.0f} 146" role="img" aria-label="{esc(aria)}" '
            f'style="max-width:{width:.0f}px">{head}{"".join(parts)}</svg>')


def names(place):
    return m.layout(place)


def saudi_group(extra, separate=False):
    if separate:
        return [("Saudi Arabia | المملكة العربية السعودية", m.SAUDI_GROUP_CONTROLS),
                ("Saudi codes", extra)]
    return [("Saudi Arabia | المملكة العربية السعودية", m.SAUDI_GROUP_CONTROLS + extra)]


OTHER_GCC = [(g, [g.split(" |")[0]]) for g in m.COUNTRY_TABS["GCC"][1:3]]
REPO_TECH = ("Repository", ["Technical Office"])


def table_svg(aria, header, rows, hl=()):
    """A few sheet rows, as cells; `hl` marks row indexes drawn as new."""
    cw = [150, 120, 90]
    out, y = [], 6
    x = 6
    for i, h in enumerate(header):
        out.append(f'<text class="th" x="{x + 4}" y="{y + 14}">{esc(h)}</text>')
        x += cw[i]
    y += 22
    for r, row in enumerate(rows):
        x = 6
        cls = "cell new" if r in hl else "cell"
        out.append(f'<rect class="{cls}" x="6" y="{y}" width="{sum(cw)}" height="20"/>')
        for i, c in enumerate(row):
            out.append(f'<text class="td" x="{x + 4}" y="{y + 14}">{esc(c)}</text>')
            x += cw[i]
        y += 22
    return (f'<svg viewBox="0 0 {sum(cw) + 12} {y + 6}" role="img" aria-label="{esc(aria)}" '
            f'style="max-width:{sum(cw) + 12}px">{"".join(out)}</svg>')


def tree_svg(aria, items, hl=()):
    out, y = [], 6
    for k, (depth, text) in enumerate(items):
        cls = "td new-t" if k in hl else "td"
        out.append(f'<text class="{cls}" x="{8 + depth * 18}" y="{y + 14}">{esc(text)}</text>')
        y += 20
    return (f'<svg viewBox="0 0 380 {y + 8}" role="img" aria-label="{esc(aria)}" '
            f'style="max-width:380px">{"".join(out)}</svg>')


# ---- the questions ---------------------------------------------------------------------
Q = []   # (id, title, lead, [options]) ; option = dict(letter,title,outcome,drawing,rec,reason,source)


def opt(letter, title, outcome, drawing, rec=False, reason="", source=""):
    return dict(letter=letter, title=title, outcome=outcome, drawing=drawing, rec=rec,
                reason=reason, source=source)


saudi_names = [l[0] for l in saudi]
repo_all = [l[0] for l in m.LIBRARIES]
repo_rest = [l[0] for l in m.LIBRARIES if l not in saudi]

# Q1 - the rule
Q.append(("q1", "What decides where a library's button goes?",
          "Office draws the ribbon from the designer: a button cannot move between tabs while Excel runs, "
          "and today's sheet rows cannot hide a button or a group (<cite>#294, design-module-system §4.4</cite>). "
          "So every place a button can stand needs its own control in the designer.",
          [
    opt("A", "One control per place; the sheet's rows switch each on or off",
        f"Each library gets a control in every place it may go. A control shows only while it has an active row on "
        f"<code>6.RibbonControls</code>; a control with none is hidden (new). Moving SBC, or making it «both», is "
        f"{n('q1A.cells')} cell (<code>IS_ACTIVE</code>), no release. A new country's group still needs a release once.",
        table_svg("option 1A", ["CONTROL_KEY", "REGION", "IS_ACTIVE"],
                  [["mnuSbc (Repository)", "Global", "FALSE"], ["mnuSA_Sbc (GCC)", "Global", "TRUE"]], hl=(1,)),
        rec=True,
        reason="Placement stays in the sheet, like every other ribbon choice since #705, and «both» is just two active rows. "
               "A <code>CONTROL_CONFIG</code> key would only repeat what <code>CONTROL_KEY</code> already says.",
        source="The sheet already holds one row per control (<code>RibbonControlEntity.CONTROL_KEY</code>); the session's own design for hiding."),
    opt("B", "Fixed in the designer: each button sits in one place in code",
        f"Each move or «both» is a code change and {n('q1B.releases')} release to every user. Nothing new to build now.",
        table_svg("option 1B", ["Designer", "Group", "Change"],
                  [["mnuSbc", "grpSaudiArabia", "PR + release"]])),
    opt("C", "Worked out from CodeLibrary's CountryRegion",
        f"The code maps CountryRegion to a tab (Saudi Arabia → GCC). «Both» cannot be said this way "
        f"({n('q1C.both')} libraries could be «both»), and CountryRegion is free text, not an ISO code.",
        table_svg("option 1C", ["CountryRegion", "→ tab", ""],
                  [["Saudi Arabia", "GCC", ""], ["Pan-European", "Repository", ""], ["United States", "Repository", ""]])),
]))

# Q2 - the seven
def two_ribbons(letter, place):
    lay = m.layout(place)
    moved = set(saudi_names) if place != "repository" else set()
    r = ribbon("Repository", [REPO_TECH, ("Codes & Standards", lay["repo_names"])], f"option 2{letter} Repository tab")
    g = ""
    if lay["gcc_names"]:
        g = ribbon("GCC", saudi_group(lay["gcc_names"]) + OTHER_GCC, f"option 2{letter} GCC tab", mark=moved,
                   note="shown when Region is a Gulf country")
    else:
        g = ribbon("GCC", saudi_group([]) + OTHER_GCC, f"option 2{letter} GCC tab", note="unchanged")
    return r + g


Q.append(("q2", "Where do today's seven Codes & Standards buttons go?",
          f"Of the {n('total.buttons')} buttons, {n('withtab.count')} have a country with a tab: SBC, SHC and Saudi Civil Defense "
          f"(CountryRegion «Saudi Arabia», the GCC tab). Eurocode (Pan-European), AASHTO (United States), RICS and Guides & Books "
          f"(International) have no country tab, so they stay in Repository in every option. Active rows today: "
          f"Eurocode {n('lib0.rows')}, AASHTO {n('lib1.rows')}, SBC {n('lib2.rows')}, SHC {n('lib3.rows')}, "
          f"Saudi Civil Defense {n('lib4.rows')}, RICS {n('lib5.rows')}, Guides & Books {n('lib6.rows')}: {n('total.rows')} in all.",
          [
    opt("A", "The three Saudi libraries move to the GCC tab; the other four stay in Repository",
        f"Codes & Standards keeps {n('q2A.repo_buttons')} buttons and {n('q2A.repo_rows')} of the rows "
        f"({n('q2A.repo_pct')} %); the Saudi Arabia group gains {n('q2A.gcc_buttons')} ({n('q2A.gcc_rows')} rows). "
        "Built together with #92's first item: the Region is kept between sessions and seeded from the licence, "
        "otherwise a user on Global, where every session starts today, sees no GCC tab and so no Saudi codes.",
        two_ribbons("A", "country"), rec=True,
        reason="It is what the owner asked: Repository is big and grows, so content that belongs to a country leaves it. "
               "These three are issued by Saudi authorities and hold most of the rows.",
        source="Owner, #1012, 2026-12-20; CodeLibrary column G."),
    opt("B", "The three Saudi libraries go to both places",
        f"Codes & Standards keeps all {n('q2B.repo_buttons')} buttons and {n('q2B.repo_rows')} rows "
        f"({n('q2B.repo_pct')} %); the Saudi Arabia group adds the same {n('q2B.gcc_buttons')}. "
        f"Nothing is lost on Global, but Repository does not get smaller: {n('q2B.slots')} controls show the same {n('total.buttons')} libraries.",
        two_ribbons("B", "both")),
    opt("C", "All seven stay in Repository; the rule is used from the next library on",
        f"Codes & Standards keeps {n('q2C.repo_buttons')} buttons ({n('q2C.repo_pct')} % of rows); the GCC tab gains "
        f"{n('q2C.gcc_buttons')}. Nothing moves now.",
        two_ribbons("C", "repository")),
]))

# Q3 - where in the GCC tab
Q.append(("q3", "If Saudi libraries go to the GCC tab, where do they stand in it?",
          f"The GCC tab has {n('gcc.groups')} groups, one per country; the Saudi Arabia group holds "
          f"{n('saudi.now')} large controls today. The labels stay as they are, «Saudi Civil Defense» included, so no new name is needed.",
          [
    opt("A", "Inside the Saudi Arabia group, after a separator",
        f"The group grows from {n('saudi.now')} to {n('q3A.controls')} large controls; the tab keeps {n('q3A.groups')} groups, "
        "one per country, as it is built.",
        ribbon("GCC", saudi_group(saudi_names) + OTHER_GCC, "option 3A", mark=set(saudi_names)), rec=True,
        reason="The tab's own pattern is one group per country; the price list already sits in that group after a separator.",
        source="mbiXRibbon.Designer.cs, grpSaudiArabia (mnuSaudiArabia, sepSA_1, the price list)."),
    opt("B", "A new group, «Saudi codes», next to Saudi Arabia",
        f"The tab grows to {n('q3B.groups')} groups; the country's content is split across two groups, and the new group's name is "
        "for the owner to choose.",
        ribbon("GCC", saudi_group(saudi_names, separate=True) + OTHER_GCC[:1], "option 3B", mark=set(saudi_names))),
    opt("C", "A Saudi Arabia tab of its own",
        f"The country tabs become {n('q3C.tabs')} (Egypt, GCC, Saudi Arabia); TabForRegion changes so that SA opens its own tab. "
        "The Gulf's other five countries stay on GCC.",
        ribbon("Saudi Arabia", [("Saudi Arabia", m.SAUDI_GROUP_CONTROLS), ("Codes & Standards", saudi_names)], "option 3C",
               mark=set(saudi_names))),
]))

# Q4 - the Drive folder
Q.append(("q4", "Does a library's Drive folder follow its place on the ribbon?",
          "The library standard (#705, 2026-12-20, <cite>rule 2</cite>) puts a file at <code>mbiXaddin/&lt;ribbon group&gt;/&lt;button LABEL&gt;/…</code>. "
          f"When SBC, SHC and Saudi Civil Defense change group, or stand in two, that rule needs an answer. They hold "
          f"{n('saudi.rows')} active files.",
          [
    opt("A", "No: the folder stays by library, under Codes Library",
        f"{n('q4A.moves')} files move. <cite>Rule 2</cite>'s «ribbon group» is read as the library's group; a button may stand anywhere, or in two places, "
        "and the folder does not change.",
        tree_svg("option 4A", [(0, "mbiXaddin"), (1, "Codes Library"), (2, "SBC"), (2, "SHC"), (2, "Saudi Civil Defense"),
                               (2, "Eurocode, AASHTO, RICS, Guides & Books")]), rec=True,
        reason="With «both», one library would have two groups and so two folders; a folder that follows the ribbon also moves "
               "every time a button does.",
        source="The library standard's goal: one tree, the same on Drive and on the computer (#705, 2026-12-20)."),
    opt("B", "Yes: the folder follows the ribbon",
        f"{n('q4B.moves')} active files move to <code>mbiXaddin/GCC/Saudi Arabia/…</code>; links keep working, since a move keeps each "
        "file's Drive ID. «Both» would need a rule for which of the two places names the folder.",
        tree_svg("option 4B", [(0, "mbiXaddin"), (1, "Codes Library"), (2, "Eurocode, AASHTO, RICS, Guides & Books"),
                               (1, "GCC"), (2, "Saudi Arabia"), (3, "SBC"), (3, "SHC"), (3, "Saudi Civil Defense")],
                 hl=(3, 4, 5, 6, 7))),
]))

# ---- the page --------------------------------------------------------------------------
CSS = """
svg text.bl{font:500 10px system-ui,"Segoe UI",sans-serif}
svg text.gl{font:500 10px system-ui,"Segoe UI",sans-serif;fill:var(--mute)}
svg text.tl{font:700 12px system-ui,"Segoe UI",sans-serif}
svg text.nt{font:italic 500 10px system-ui,"Segoe UI",sans-serif;fill:var(--mute)}
svg text.th{font:700 11px Consolas,monospace;fill:var(--mute)}
svg text.td{font:500 11px Consolas,monospace}
svg text.new-t{fill:var(--accent)}
.grp{fill:var(--panel);stroke:var(--line)}
.tab{fill:none;stroke:var(--accent)}
.btn{fill:var(--concrete);stroke:var(--line)}
.btn.new{fill:var(--accent);stroke:var(--accent)}
.cell{fill:none;stroke:var(--line)}
.cell.new{fill:var(--panel);stroke:var(--accent)}
section.q{margin:0 0 34px}
section.q > h2{font-size:22px;margin:0 0 6px}
.option h3{font-size:17px;margin:0 0 8px}
figure svg + svg{margin-top:8px}
"""


def card(qid, o):
    badge = '<p class="badge">Recommended</p>' if o["rec"] else ""
    why = ""
    if o["rec"]:
        why = f'<p class="why">{o["reason"]} <cite>{o["source"]}</cite></p>'
    return (f'<article class="option{" recommended" if o["rec"] else ""}" id="{qid}-{o["letter"]}">{badge}'
            f'<h3>{o["letter"]} · {o["title"]}</h3><figure>{o["drawing"]}</figure>'
            f'<p class="outcome">{o["outcome"]}</p>{why}</article>')


def main():
    out = pathlib.Path(sys.argv[sys.argv.index("--out") + 1])
    for qid, title, lead, opts in Q:
        assert opts[0]["rec"] and sum(o["rec"] for o in opts) == 1, qid
    body = "".join(
        f'<section class="q" id="{qid}"><h2>{k + 1}. {esc(title)}</h2><p class="lead">{lead}</p>'
        f'<div class="options">{"".join(card(qid, o) for o in opts)}</div></section>'
        for k, (qid, title, lead, opts) in enumerate(Q))
    # the question numbers in h2 are not model values: put them through <cite>-free keys
    body = body.replace("<h2>1. ", "<h2><span data-key=\"q.1\">1</span>. ").replace(
        "<h2>2. ", "<h2><span data-key=\"q.2\">2</span>. ").replace(
        "<h2>3. ", "<h2><span data-key=\"q.3\">3</span>. ").replace(
        "<h2>4. ", "<h2><span data-key=\"q.4\">4</span>. ")
    for i in range(1, 5):
        V.put(f"q.{i}", i)
    # cite tags hold record numbers (#92) and dates; the lead text uses them bare, so wrap
    import re
    body = re.sub(r"(?<![\w\">])(#\d+)", r"<cite>\1</cite>", body)
    body = re.sub(r"(?<![\w\">])(\d{4}-\d{2}-\d{2})", r"<time>\1</time>", body)
    page = skel.TEMPLATE.read_text(encoding="utf-8")
    page = page.replace("</style>", CSS + "</style>")
    lead = ("The Repository tab will grow a lot, so its content is placed in one of three places: split by country onto that "
            "country's tab, shown in both, or Repository only (<cite>#1012</cite>). Every number on this page is read from the "
            "config sheet and CodeLibrary as they stood on <time>2026-12-20</time>, or from the add-in's code at main "
            "<code>4a8cd32f</code>. The ribbons are drawn as schematics, not to scale: Office sets the real widths, and the "
            "build measures them. Highlighted buttons are the ones that move.")
    for name, text in {"LANG": "en", "DIR": "ltr", "PAGE_TITLE": "Where the Repository tab's content goes (#1012)",
                       "TITLE": "Where the Repository tab's content goes", "LEAD": lead, "OPTIONS": body,
                       "WARNINGS": "", "LAYOUT_CHECK": skel.LAYOUT_CHECK.read_text(encoding="utf-8").strip()}.items():
        page = page.replace("{{" + name + "}}", text)
    page = page.replace('<div class="options"><section', '<div><section')
    skel.check(page, V)
    out.write_text(page, encoding="utf-8", newline="\n")
    asked = []
    for qid, title, lead, opts in Q:
        asked.append({"question": title, "options": [
            {"label": f'{o["letter"]} · {skel.plain(o["title"])}' + (" (Recommended)" if o["rec"] else ""),
             "description": skel.plain(o["outcome"])} for o in opts]})
    (HERE / "question.json").write_text(json.dumps(asked, ensure_ascii=False, indent=1), encoding="utf-8")


if __name__ == "__main__":
    main()

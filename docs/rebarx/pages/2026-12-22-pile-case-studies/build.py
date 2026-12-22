"""Build the #1513 case-study page: sheet pictures, finding crops and index.html, from review.json and the sheets.

usage: python build.py <harness output folder>
The folder is the one Harness.exe writes (<case>/<case>-<type>.pdf); review.json is review.py's output beside
this file. Needs PyMuPDF and Pillow. Every number on the page comes from review.json or from the sheet
composer's constants quoted in #1521; nothing is typed by hand except the findings' one-line summaries.
"""
import html
import json
import pathlib
import shutil
import sys

import pymupdf
from PIL import Image

HERE = pathlib.Path(__file__).resolve().parent
OUT = pathlib.Path(sys.argv[1]).resolve()
IMG = HERE / "img"
PDF = HERE / "pdf"
REPO = "https://github.com/muhammadbayoumi/Xadd-in"
MAIN = "e0b1119a"
PDFS = REPO + "/blob/main/docs/rebarx/pages/2026-12-22-pile-case-studies/pdf"   # a page cannot serve a PDF itself
PT = 72.0 / 25.4
e = html.escape


def render(pdf, name, dpi, box=None):
    """A sheet, or a clip of it in sheet mm (origin bottom left), as a small PNG under img/."""
    page = pymupdf.open(pdf)[0]
    h = page.rect.height / PT
    clip = None if box is None else pymupdf.Rect(box[0] * PT, (h - box[3]) * PT, box[2] * PT, (h - box[1]) * PT)
    pix = page.get_pixmap(dpi=dpi, clip=clip, alpha=False)
    img = Image.frombytes("RGB", (pix.width, pix.height), pix.samples).quantize(colors=48)
    img.save(IMG / name, optimize=True)
    return "img/" + name, pix.width, pix.height


# ---- the middle column's limit (#1521): RebarXSheet2's constants -------------------------------------------
ROW, GAP, ROOM = 114.25, 2.0, 574.0


def widest(n):
    """The widest pile whose n section units at 1:10 fit under the head/toe row: ROW + GAP + n(D/10 + 30.25) + GAP(n-1) <= ROOM."""
    return 10 * ((ROOM - ROW - GAP - GAP * (n - 1)) / n - 30.25)


# ---- the findings ------------------------------------------------------------------------------------------
NEW = [
    (1521, "Three section cuts refuse piles over Ø1210, four over Ø826",
     "The head/toe row and one 1:10 unit per cut stack down a 574 mm column; past it the type gets no PDF or CAD. "
     "CS-03, CS-13 and CS-14 are refused. Recommended: sections at 1:20 where 1:10 does not fit.", None),
    (1522, "Bored-pile detailing rules RebarX does not check",
     "Least steel (EN 1536 Table 3, ACI 13.4.4.1.1(b)), bar spacing ≤ 400 mm, the spiral's clear gap (EN 1536 7.5.3.2, "
     "AASHTO 5.12.9.5.2), spiral end turns and lap (ACI 25.7.3.4, 25.7.3.6), splices at one level (GEC 10 §6.5). "
     "The codes disagree on the spiral, so the owner picks a governing code.", None),
    (1523, "A partial cage is drawn as if the pile ended with it",
     "CS-01: an 8 m cage in a 12 m pile; the elevation stops at 8.00 and shows neither the 4 m of shaft below nor the toe.",
     ("cs01/cs01-S1.pdf", "f-1523.png", 60, (30, 10, 247, 140))),
    (1524, "A section cut can fall in a lap and draw 48 bars for a 24-bar cage",
     "CS-04: the one cut sits at the zone's middle, 10.00 m, inside the lap from 8.80 to 10.72 m.",
     ("cs04/cs04-C1.pdf", "f-1524.png", 90, (254.7, 198.2, 391.7, 318.4))),
    (1525, "A long project name runs off the sheet",
     "CS-09: 99 characters on one line at 4.2 mm cross the PROJECT block and the sheet's edge; the block has two free lines.",
     ("cs09/cs09-A.pdf", "f-1525.png", 90, (640, 190, 841, 220))),
]
COMMENTED = [
    (1340, "#1340's «D600 to D1800 draw» holds for one or two cuts only.", None),
    (1407, "CS-16 (Ø1800): the details are dropped for height while the right half of the column stays empty beside the two sections.",
     ("cs16/cs16-L3.pdf", "c-1407.png", 30, (253, 10, 680, 584))),
    (1460, "CS-12 at 1:35: the projecting bars cross «CAP TOP» and «SOFFIT»; «SEE DETAIL 1» meets the break line.",
     ("cs12/cs12-V1.pdf", "c-1460.png", 200, (120, 535, 190, 565))),
    (1421, "CS-09 with the whole project on the key plan: the drawn type's own marks run together.",
     ("cs09/cs09-A.pdf", "c-1421.png", 120, (679, 480, 790, 525))),
    (1132, "Sheet 2 does not yet print the model's test-pile title, grades, spacers, CSL tubes or tolerances; "
           "EN 1536 8.1's tolerances as a source for the defaults.", None),
]
FILED = [
    ((1412, 674), "sections with no title, scale, callouts, diameter or cover; no levels or dimension chain in the elevation"),
    ((1361,), "the developer caption under the elevation"),
    ((1359,), "«SEE DETAIL 1» points to an empty slot"),
    ((1411,), "the toe detail"),
    ((1458, 1469), "text sizes"),
    ((1447,), "CS-02's bar 04, 2,000 mm long with a 1,500 mm lap"),
    ((1410,), "fixed notes"),
    ((788, 1106), "the bar schedule and sheets 1 and 3 are not built yet"),
    ((755, 1413), "the DATE cell and «1 PILE», both fixed by #1502 before this run"),
]
SOUND = [
    "CAD: the DWG and DXF are AC1032 with units in mm ($INSUNITS 4) and metric measurement.",
    "Refusal: CS-11's Z-01 Error stops the export with its reason.",
    "Notes: they follow the options (CS-06's laps, end turns and rounding).",
    "Spiral detail: A is the spiral's outside diameter (D − 2 × cover), B its pitch.",
    "Revision table: five rows, newest at the top; the date is the newest revision's.",
    "Sheet frame: the grid reference zones and the key plan's north arrow are printed.",
    "Cover: EN 1536 7.7.2 and ACI Table 20.5.1.3.4 are met in every case.",
    "Spacers: the model's spacers meet EN 1536 8.3.5.1.",
]
# ---- the second pass: drawing conventions (2026-12-22), against the standards the owner added that day ------------
CONVENTIONS = [
    (1555, "BS 8666:2020 replaces the 2005 edition the sheet names",
     "Note 2 claims BS 8666:2005, which the 2020 edition withdrew. Under 2020, H over 12 mm is B500B or B500C only (note 3 "
     "adds B500A), and a ring, shape 75, is 25 mm longer: CS-02's ring 09 goes from 4,204 to 4,229. The edition is the owner's choice.",
     ("cs02/cs02-P1.pdf", "v-1555.png", 150, (682, 311, 832, 363))),
    (1556, "Ring A is not rounded to 5 mm, and a 1 mm step still claims BS 8666",
     "BS 8666 7.2: each dimension to the nearest 5 mm, each length up to 25 mm. Ring A is 976, 398, 662 or 776 on 7 of 14 sheets; "
     "CS-02 and CS-06 round lengths to 1 mm under the compliance note.",
     ("cs02/cs02-P1.pdf", "v-1556.png", 110, (455, 31, 612, 152))),
    (1557, "The title block against ISO 7200:2004",
     "No document type field and no named legal owner, both mandatory. The title is 35 characters where 25 to 30 are recommended, "
     "the supplementary title 74 where 60 are, and the revision index is only in the revisions table.",
     ("cs02/cs02-P1.pdf", "v-1557.png", 110, (682, 9, 832, 53))),
    (1560, "No legend, and one thing written two ways",
     "ACI 315R-18 §4.11 asks a foundation sheet for an abbreviation and notation legend. The sheet writes 60d and 60Ø, 1,500 and 1500, "
     "10 H25 and 10H25, @2000 in mm and @ 2.00 m; SEE DETAIL 1 names no sheet.",
     ("cs02/cs02-P1.pdf", "v-1560.png", 110, (15, 194, 80, 294))),
    (1561, "The first spiral turn sits on the pile head",
     "ACI MNL-66(20) FND-150, item 9, starts the first transverse bar at least 75 mm below the top; every case's spiral, end turns "
     "included, starts at 0.00.",
     ("cs02/cs02-P1.pdf", "v-1561.png", 200, (150, 494, 250, 532))),
]
CONV_COMMENTED = [
    (788, "BS 8666:2020's schedule for the BBS sheet: Figure 1's columns and header, sheets near A4, the schedule reference, the Excel "
          "BBS as an electronic file. Sheet 2's subtitle and note 2 name a schedule it does not carry.", None),
    (1521, "Source corrected: the sections sheet's title rests on ACI 315R-18 Table 4.3, not on §4.8.", None),
]
CONV_FILED = [
    ((1132,), "the concrete grade and slump in the notes (ACI 315R-18 §4.4.4): #1132's specification notes"),
    ((1469,), "title-block text sizes, beside ISO 7200's field lengths"),
]
CONV_SOUND = [
    "BS 8666:2020 5.1: bar marks are simple consecutive numbers (01, 02 …), six characters at most.",
    "BS 8666:2020 5.1: a bar's type and size is its letter, then its size (H25).",
    "BS 8666:2020 Table 5, shape 77: the helix is cut on its exact length, never shorter than the table's Cπ(A − d).",
    "BS 8666:2020 7.2: lengths round up to 25 mm by default (#670).",
    "ISO 7200 5.1.3 to 5.1.7: the drawing number (11 of 16 characters), the ISO 8601 date and the sheet as n OF m.",
    "ISO 7200 5.3.4 and 5.3.5: drawn and approved are named, with reviewed between them.",
    "MNL-66 FND-150 items 3 and 8 (cover, spiral laps) were met in the first pass's checks.",
]
READ = ["BS EN 1536:2010+A1:2015", "ACI CODE-318-25 (SI)", "FHWA-NHI-18-024 (GEC 10)", "AASHTO LRFD BDS 10th ed. (2024)",
        "BS 8004:2015", "FHWA-HIF-07-03 (CFA)", "ACI 117-10",
        "BS 8666:2020, ACI MNL-66(20) with ACI 315R-18, ISO 7200:2004 (added 2026-12-22, second pass)"]
MISSING = ["BS 8666:2005 as BSI published it (RebarX's tables come from a supplier's guide)", "ISO 3766, 4066, 5455, 5457",
           "ISO 128-2 and 128-3, 3098-1, 129-1, 9431", "IStructE Standard Method of Detailing Structural Concrete, 3rd ed.",
           "ICE SPERW, 3rd ed.", "ACI PRC-543 and PRC-336.3"]


def sect(k, short=False):
    """A check's source and clause as the page cites them; GEC 10's clauses are its sections."""
    src, cl = k["source"].split(" (")[0], k["clause"]
    if short:
        src, cl = src.split(":")[0], cl.split(",")[0].split(" (")[0].split(";")[0]
    return "%s %s%s" % (src, "§" if src.startswith("FHWA GEC") else "", cl)


def issue(n):
    return '<a href="%s/issues/%d">#%d</a>' % (REPO, n, n)


def main():
    review = json.loads((HERE / "review.json").read_text(encoding="utf-8"))
    for d in (IMG, PDF):
        shutil.rmtree(d, ignore_errors=True)
        d.mkdir()

    types = [(c, t) for c in review["cases"] for t in c["types"]]
    drawn = [(c, t) for c, t in types if t["exported"]]
    refused_column = [(c, t) for c, t in types if t["refused"] and "middle column" in t["refused"]]
    silent = sorted({k["id"] for _, t in types for k in t["checks"] if k["verdict"] == "fails" and not k.get("flagged")})

    # Sheets: a picture of each, and the PDF beside the page.
    shots = {}
    for c, t in drawn:
        src = OUT / t["exported"]
        shutil.copy(src, PDF / src.name)
        shots[(c["id"], t["mark"])] = render(src, "%s-%s.png" % (c["id"], t["mark"]), 24)

    # The limit picture: one row per cut count, on a 0 to 2,000 mm scale.
    rows = []
    for n in range(1, 6):
        w = widest(n)
        pct = min(w, 2000) / 20.0
        marks, notes = [], {}
        for c, t in types:
            if t.get("cuts") != n:
                continue
            ok = bool(t["exported"])
            marks.append('<i class="%s" style="left:%.2f%%" title="%s"></i>' % ("ok" if ok else "no", t["diameter"] / 20.0,
                                                                              e("%s %s Ø%d" % (c["id"].upper(), t["mark"], t["diameter"]))))
            notes.setdefault(t["diameter"], []).append("%s %s%s" % (c["id"].upper().replace("CS", "CS-"), t["mark"], "" if ok else " refused"))
        cap = "draws up to Ø%s" % ("{:,.0f}".format(w) if w < 2000 else "2,000+ (#1340 limits the width)")
        rows.append('<div class="lim"><b>%d cut%s</b><div class="bar"><span style="width:%.2f%%"></span>%s</div><small>%s%s</small></div>'
                    % (n, "" if n == 1 else "s", pct, "".join(marks), e(cap),
                       "".join(" · Ø%d: %s" % (d, e(", ".join(v))) for d, v in sorted(notes.items()))))

    # Findings.
    def card(n, title, text, crop, new=True):
        pic = ""
        if crop:
            src, name, dpi, box = crop
            path, w, h = render(OUT / src, name, dpi, box)
            pic = '<img src="%s" width="%d" height="%d" alt="%s">' % (path, w, h, e(title))
        return '<article>%s<h3>%s %s</h3><p>%s</p></article>' % (pic, issue(n), e(title) if new else "", e(text))

    news = "".join(card(n, t, x, c) for n, t, x, c in NEW)
    comments = "".join(card(n, "", x, c, new=False) for n, x, c in COMMENTED)
    conv = "".join(card(n, t, x, c) for n, t, x, c in CONVENTIONS)
    conv_comments = "".join(card(n, "", x, c, new=False) for n, x, c in CONV_COMMENTED)

    # Cases.
    cases = []
    for c in review["cases"]:
        figs, lines = [], []
        for t in c["types"]:
            key = (c["id"], t["mark"])
            fails = sorted({sect(k, True) for k in t["checks"] if k["verdict"] == "fails"})
            if key in shots:
                path, w, h = shots[key]
                figs.append('<a href="%s/%s-%s.pdf"><img src="%s" width="%d" height="%d" alt="Sheet 2 of %s %s" loading="lazy"></a>'
                            % (PDFS, c["id"], t["mark"], path, w, h, c["id"].upper(), t["mark"]))
                state = "drawn" + (", spiral and ring details left out" if t["details_left_out"] else "")
            elif t["refused"]:
                state = "refused: " + t["refused"].split(": ", 1)[-1]
            else:
                state = "not exported (the case exports R1 only)"
            lines.append("<li><b>%s</b> Ø%d, cage %s mm, %s section cut%s: %s%s</li>"
                         % (e(t["mark"]), t["diameter"], "{:,.0f}".format(t["cage"]), t["cuts"] if t["cuts"] else "no",
                            "" if t["cuts"] == 1 else "s", e(state),
                            ("<br><small>Breaks: %s</small>" % e("; ".join(fails))) if fails else ""))
        rule = sorted({"%s %s" % (i["rule"], i["severity"]) for i in c["issues"]})
        cases.append('<article class="case"><h3>%s · %s</h3><p>%s</p>%s<ul>%s</ul><p class="rx">RebarX: %s</p></article>'
                     % (c["id"].upper().replace("CS", "CS-"), e(c["title"]), e(c["purpose"]), "".join(figs), "".join(lines),
                        e(", ".join("%s ×%d" % (r, sum(1 for i in c["issues"] if "%s %s" % (i["rule"], i["severity"]) == r)) for r in rule) or "no finding")))

    # Standards table: one row per check, one column per type.
    order, meta = [], {}
    for _, t in types:
        for k in t["checks"]:
            if k["id"] not in meta:
                order.append(k["id"])
                meta[k["id"]] = k
    head = "".join("<th>%s<br>%s</th>" % (c["id"].upper().replace("CS", "CS-"), e(t["mark"])) for c, t in types)
    body = []
    for cid in order:
        k = meta[cid]
        cells = []
        for _, t in types:
            got = [x for x in t["checks"] if x["id"] == cid]
            if not got:
                cells.append("<td>–</td>")
                continue
            v = "fails" if any(x["verdict"] == "fails" for x in got) else got[0]["verdict"]
            tip = e("; ".join("%s: %s" % (x["requirement"], x["value"]) for x in got))
            cells.append('<td class="%s" title="%s">%s</td>' % (v.replace(" ", "-"), tip,
                                                                {"fails": "✗", "meets": "✓"}.get(v, "n/m")))
        req = k["requirement"].split(" (")[0]
        body.append("<tr><th>%s <small>%s</small><br><small>%s</small></th>%s</tr>"
                    % (e(sect(k)), e(k["nature"]), e(req), "".join(cells)))

    page = TEMPLATE.format(
        n_cases=len(review["cases"]), n_drawn=len(drawn), n_col=len(refused_column), n_new=len(NEW), n_silent=len(silent),
        limits="".join(rows), news=news, comments=comments,
        filed="".join("<li>%s: %s</li>" % (" and ".join(issue(n) for n in ns), e(t)) for ns, t in FILED),
        sound="".join("<li>%s</li>" % e(s) for s in SOUND),
        conv=conv, conv_comments=conv_comments, conv_sound="".join("<li>%s</li>" % e(s) for s in CONV_SOUND),
        conv_filed="".join("<li>%s: %s</li>" % (" and ".join(issue(n) for n in ns), e(t)) for ns, t in CONV_FILED),
        cases="".join(cases), head=head, body="".join(body),
        read="".join("<li>%s</li>" % e(s) for s in READ), missing="".join("<li>%s</li>" % e(s) for s in MISSING),
        main=MAIN, repo=REPO)
    (HERE / "index.html").write_text(page, encoding="utf-8")
    print("index.html", len(page), "bytes;", len(drawn), "sheets;", len(silent), "checks broken with no finding:", ", ".join(silent))


TEMPLATE = """<!DOCTYPE html>
<html lang="en"><head><meta charset="utf-8">
<title>RebarX pile case studies</title>
<meta name="claude:search" content="A review of RebarX's pile reinforcement sheet against EN 1536, ACI 318M-25, FHWA GEC 10 and AASHTO LRFD. Sixteen bored-pile case studies run through the export, with a picture of each sheet, the clauses each case breaks, and the findings filed. Reads like an audit report with a chart of where sheets are refused.">
<meta name="viewport" content="width=device-width, initial-scale=1">
<link rel="preconnect" href="https://fonts.googleapis.com"><link rel="preconnect" href="https://fonts.gstatic.com" crossorigin>
<link href="https://fonts.googleapis.com/css2?family=Inter+Tight:wght@700&family=Inter:wght@400;600&display=swap" rel="stylesheet">
<style>
:root{{color-scheme:light dark;--bg:light-dark(#fff,#0f1714);--ink:light-dark(#14201c,#e9f0ec);--mute:light-dark(#55635d,#9fb0a8);--line:light-dark(#dfe6e2,#2a3833);--deep:#00463c;--lime:#e6f5c8;--coral:#ff6f59;--ok:light-dark(#1f7a4d,#8fd6a8)}}
:root[data-theme=light]{{color-scheme:light}}:root[data-theme=dark]{{color-scheme:dark}}
*{{box-sizing:border-box;min-width:0}}
body{{margin:0;background:var(--bg);color:var(--ink);font:16px/1.55 Inter,system-ui,sans-serif;overflow-x:clip}}
h1,h2,h3{{font-family:"Inter Tight",Inter,sans-serif;line-height:1.1;margin:0 0 .5em}}
h1{{font-size:clamp(32px,5vw,50px)}}h2{{font-size:clamp(24px,3vw,32px)}}h3{{font-size:18px}}
a{{color:inherit}}img{{max-width:100%;height:auto;display:block}}small{{color:var(--mute);font-size:13px}}
.band{{padding:clamp(28px,4vw,56px) max(5vw,16px)}}.in{{max-width:1240px;margin:0 auto}}
header{{background:var(--deep);color:#fff}}header p{{max-width:70ch;font-size:17px}}header small{{color:var(--lime)}}
.figs{{display:flex;flex-wrap:wrap;gap:12px 40px;margin:24px 0 32px}}.figs b{{display:block;font:700 clamp(30px,4vw,44px)/1 "Inter Tight",sans-serif;color:var(--lime)}}.figs .bad b{{color:var(--coral)}}
.lim{{display:grid;grid-template-columns:5.5em minmax(0,1fr);gap:4px 12px;margin:14px 0;align-items:center}}.lim small{{grid-column:2;color:var(--lime)}}
.bar{{position:relative;height:18px;background:var(--coral);border-radius:3px}}.bar span{{position:absolute;inset:0 auto 0 0;background:var(--lime);border-radius:3px 0 0 3px}}
.bar i{{position:absolute;top:50%;width:12px;height:12px;margin:-6px 0 0 -6px;border-radius:50%;background:var(--deep);border:2px solid var(--deep)}}.bar i.no{{background:#fff;border-color:#000}}
.scale{{display:flex;justify-content:space-between;margin-left:calc(5.5em + 12px);font-size:13px;color:var(--lime)}}
nav{{display:flex;gap:20px;overflow-x:auto;border-bottom:1px solid var(--line);padding:12px max(5vw,16px);white-space:nowrap}}
.grid{{display:grid;grid-template-columns:repeat(auto-fill,minmax(min(100%,360px),1fr));gap:20px}}
article{{border-top:3px solid var(--ink);padding-top:12px}}article img{{margin:6px 0 10px;border:1px solid var(--line)}}
.case{{border-top-color:var(--line)}}.case ul{{padding-left:18px}}.rx{{font-weight:600}}
ul.plain{{padding-left:18px}}.cols{{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,320px),1fr));gap:24px}}
.scroll{{overflow-x:auto}}table{{border-collapse:collapse;font-size:13px}}th,td{{border-bottom:1px solid var(--line);padding:6px 8px;text-align:center;vertical-align:top}}
tbody th{{text-align:left;min-width:16em;font-weight:600}}td.fails{{background:var(--coral);color:#000;font-weight:700}}td.meets{{color:var(--ok)}}td.not-modelled{{color:var(--mute)}}
footer{{border-top:1px solid var(--line)}}
</style></head><body>
<header class="band"><div class="in">
<h1>{n_col} of {n_cases} pile cases are refused a sheet, and {n_silent} kinds of detailing check fail unflagged</h1>
<p>Sixteen bored-pile cases went through RebarX's Export, from a Ø600 partial cage to a Ø1800 pile 36 m long. Each sheet was read against EN 1536, ACI 318M-25, FHWA GEC 10 and AASHTO LRFD. The sheet's middle column refuses common piles with three or four section cuts (<a href="{repo}/issues/1521">#1521</a>). The cases break detailing clauses that RebarX does not check (<a href="{repo}/issues/1522">#1522</a>).</p>
<div class="figs"><div><b>{n_cases}</b>cases</div><div><b>{n_drawn}</b>sheets drawn</div><div class="bad"><b>{n_col}</b>refused for the column's height</div><div class="bad"><b>{n_new}</b>new issues</div><div class="bad"><b>{n_silent}</b>kinds of check broken, none flagged by RebarX</div></div>
<h2>Where sheet 2 stops drawing</h2>
<p>Widest pile that draws, by the number of section cuts. A filled dot is a case that drew; a hollow one was refused.</p>
{limits}
<div class="scale"><span>0</span><span>500</span><span>1,000</span><span>1,500</span><span>2,000 mm</span></div>
<small>Head/toe row 114.25 mm, plus one 1:10 unit of D/10 + 30.25 mm per cut, 2 mm apart, in a 574 mm column (RebarXSheet2, main {main}).</small>
</div></header>
<nav><a href="#findings">Findings</a><a href="#conventions">Conventions</a><a href="#cases">Cases</a><a href="#standards">Standards</a><a href="#sources">Sources</a></nav>
<section class="band" id="findings"><div class="in">
<h2>Five new findings, filed</h2><div class="grid">{news}</div>
<h2 style="margin-top:40px">Evidence added to open issues</h2><div class="grid">{comments}</div>
<div class="cols" style="margin-top:40px"><div><h3>Seen, already filed</h3><ul class="plain">{filed}</ul></div><div><h3>Sound, as checked</h3><ul class="plain">{sound}</ul></div></div>
</div></section>
<section class="band" id="conventions"><div class="in">
<h2>Second pass: drawing conventions, five findings filed</h2>
<p>On 2026-12-22 the owner added BS 8666:2020, ACI MNL-66(20) with ACI 315R-18, and ISO 7200:2004 to the library. The same sheets were read against them. The sheets come from main {main}, and the code behind each finding is unchanged on main e87a8009. BS 8666:2020 is a scan, read by OCR and checked against its page images.</p>
<div class="grid">{conv}</div>
<h2 style="margin-top:40px">Added to open issues</h2><div class="grid">{conv_comments}</div>
<div class="cols" style="margin-top:40px"><div><h3>Seen, already filed</h3><ul class="plain">{conv_filed}</ul></div><div><h3>Sound, as checked</h3><ul class="plain">{conv_sound}</ul></div></div>
</div></section>
<section class="band" id="cases"><div class="in">
<h2>The sixteen cases</h2><p>Each picture opens, on GitHub, the PDF the export wrote. The clauses are in the table below.</p>
<div class="grid">{cases}</div>
</div></section>
<section class="band" id="standards"><div class="in">
<h2>Each type against the clauses read</h2>
<p>✗ the case breaks the clause; ✓ it meets it; n/m RebarX does not model it. RQ is a requirement and RC a recommendation, as each source states it. Hover a cell for the values. Of these checks, only EN 1536 7.5.2.6's 100 mm clear spacing has a RebarX rule today (S-01).</p>
<div class="scroll"><table><thead><tr><th></th>{head}</tr></thead><tbody>{body}</tbody></table></div>
</div></section>
<section class="band" id="sources"><div class="in cols">
<div><h3>Read, from the owner's library</h3><ul class="plain">{read}</ul><small>Cited by clause and paraphrased; nothing is quoted. ACI SPEC-336.1-24 is a scan with no text layer, so it was not read.</small></div>
<div><h3>Not in the owner's library</h3><ul class="plain">{missing}</ul><small>The conventions these hold, such as ISO 3766's bar symbols, ISO 128's lines and IStructE's detailing, stay unchecked until they arrive.</small></div>
</div></section>
<footer class="band"><div class="in"><small>Built from main {main} by the harness, review.py and build.py in docs/rebarx/pages/2026-12-22-pile-case-studies, for <a href="{repo}/issues/1513">#1513</a>.</small></div></footer>
</body></html>
"""

if __name__ == "__main__":
    main()

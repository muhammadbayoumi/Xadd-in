"""Builds the window audit page (#809) from audit.json, and checks it before writing.

Run:  python -I build.py            (writes index.html beside this file)
Every window must carry a verdict for every check, every gap must cite evidence and an issue,
and every issue a gap cites must be listed in the issue table. The run fails loudly otherwise.
"""
import html
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
CHECKS = ["colours", "dark", "frame", "office_theme", "modality", "keyboard", "dpi", "rtl", "buttons", "close", "ui_thread"]
VERDICTS = {"pass", "gap", "n/a", "native"}


def load():
    with open(os.path.join(HERE, "audit.json"), encoding="utf-8") as f:
        return json.load(f)


def check(data):
    errors = []
    issues = {str(i["number"]) for i in data["issues"]}
    labels = {c["id"] for c in data["checks"]}
    if labels != set(CHECKS):
        errors.append(f"checks in audit.json {sorted(labels)} != builder's {sorted(CHECKS)}")
    seen = set()
    for w in data["windows"]:
        if w["id"] in seen:
            errors.append(f"duplicate window id {w['id']}")
        seen.add(w["id"])
        for k in ("name", "tech", "opened_by", "path"):
            if not w.get(k):
                errors.append(f"{w['id']}: missing {k}")
        for c in CHECKS:
            cell = w["cells"].get(c)
            if cell is None:
                errors.append(f"{w['id']}: no verdict for {c}")
                continue
            if cell["v"] not in VERDICTS:
                errors.append(f"{w['id']}.{c}: unknown verdict {cell['v']}")
            if cell["v"] == "gap":
                if not cell.get("ev"):
                    errors.append(f"{w['id']}.{c}: gap without evidence")
                if not cell.get("issue"):
                    errors.append(f"{w['id']}.{c}: gap without an issue")
                elif str(cell["issue"]) not in issues:
                    errors.append(f"{w['id']}.{c}: issue #{cell['issue']} not in the issue table")
    for i in data["issues"]:
        if not any(str(cell.get("issue")) == str(i["number"]) for w in data["windows"] for cell in w["cells"].values()):
            errors.append(f"issue #{i['number']} is cited by no gap")
    return errors


def counts(data):
    gaps = sum(1 for w in data["windows"] for c in CHECKS if w["cells"][c]["v"] == "gap")
    passes = sum(1 for w in data["windows"] for c in CHECKS if w["cells"][c]["v"] == "pass")
    return passes, gaps


def render(data):
    e = html.escape
    repo = data["repo"]
    passes, gaps = counts(data)
    rows = []
    for w in data["windows"]:
        cells = []
        for c in CHECKS:
            cell = w["cells"][c]
            v = cell["v"]
            tip = cell.get("ev", "")
            link = ""
            if cell.get("issue"):
                link = f' <a href="https://github.com/{repo}/issues/{cell["issue"]}">#{cell["issue"]}</a>'
            word = {"pass": "✓", "gap": "فجوة", "n/a": "—", "native": "Windows"}[v]
            cells.append(f'<td class="{v.replace("/", "")}" title="{e(tip)}">{word}{link}</td>')
        rows.append(
            f'<tr><th scope="row"><b>{e(w["name"])}</b><br><span class="m">{e(w["tech"])} · {e(w["path"])}</span>'
            f'<br><code>{e(w["opened_by"])}</code></th>{"".join(cells)}</tr>')
    head = "".join(f'<th scope="col">{e(c["ar"])}<br><span class="m">{e(c["en"])}</span></th>' for c in data["checks"])
    issue_rows = "".join(
        f'<tr><td><a href="https://github.com/{repo}/issues/{i["number"]}">#{i["number"]}</a></td>'
        f'<td>{e(i["title"])}</td><td>{e(i["windows"])}</td></tr>' for i in data["issues"])
    evidence = []
    for w in data["windows"]:
        items = "".join(
            f'<li><b>{e(next(x["en"] for x in data["checks"] if x["id"] == c))}</b> ({w["cells"][c]["v"]}): '
            f'{e(w["cells"][c].get("ev", ""))}</li>' for c in CHECKS if w["cells"][c].get("ev"))
        evidence.append(f'<details><summary>{e(w["name"])}</summary><ul dir="ltr">{items}</ul></details>')
    options = "".join(
        f'<div class="opt{" rec" if o.get("recommended") else ""}"><h3>{e(o["title"])}</h3><p>{e(o["body"])}</p></div>'
        for o in data["options"])
    return f"""<!DOCTYPE html>
<html lang="ar" dir="rtl"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>مراجعة نوافذ Xadd-in مقابل Oxygen و mbi-window</title>
<meta name="claude:search" content="An audit table of every window an Excel add-in shows, each checked against its design system for colours, dark mode, DPI, keyboard, button order and ownership. Rows are windows, columns are checks, cells say pass or gap with the evidence and the issue that tracks it. Ends with four plan options, the recommended one first.">
<style>
:root{{--bg:#FAF9F5;--fg:#141413;--muted:#3D3D3A;--line:#1F1E1D26;--gap:#7F2C28;--gapbg:#F6E3E1;--pass:#1E5B3A;--passbg:#E2F1E8;--na:#5A5A56}}
@media (prefers-color-scheme:dark){{:root:not([data-theme=light]){{--bg:#262624;--fg:#FAF9F5;--muted:#C2C0B6;--line:#DEDCD126;--gap:#EE8884;--gapbg:#3A2524;--pass:#7FD1A2;--passbg:#1F3328;--na:#9C9A92}}}}
body{{background:var(--bg);color:var(--fg);font:15px/1.6 "Segoe UI",system-ui,sans-serif;margin:0 auto;max-width:1400px;padding:24px}}
h1{{font-size:22px}} h2{{font-size:18px;margin-top:32px}} .m{{color:var(--muted);font-size:12px}}
table{{border-collapse:collapse;width:100%;font-size:13px}} th,td{{border:1px solid var(--line);padding:6px;vertical-align:top}}
td{{text-align:center}} th[scope=row]{{text-align:start;min-width:220px}} code{{font-size:11px;direction:ltr;unicode-bidi:embed}}
td.gap{{background:var(--gapbg);color:var(--gap);font-weight:600}} td.pass{{background:var(--passbg);color:var(--pass)}}
td.na,td.native{{color:var(--na)}} .wrap{{overflow-x:auto}}
.opt{{border:1px solid var(--line);border-radius:8px;padding:12px 16px;margin:10px 0}} .opt.rec{{border:2px solid #D97757}}
.opt h3{{margin:0 0 6px;font-size:16px}} details{{margin:4px 0}} summary{{cursor:pointer}}
.kpi{{display:flex;gap:24px;flex-wrap:wrap}} .kpi div{{border:1px solid var(--line);border-radius:8px;padding:8px 14px}}
:root[data-theme=dark]{{--bg:#262624;--fg:#FAF9F5;--muted:#C2C0B6;--line:#DEDCD126;--gap:#EE8884;--gapbg:#3A2524;--pass:#7FD1A2;--passbg:#1F3328;--na:#9C9A92}}
</style></head><body>
<h1>مراجعة كل نوافذ Xadd-in مقابل Oxygen و mbi-window</h1>
<p class="m">#{data["issue"]} · main عند <code>{e(data["main"])}</code> · Oxygen {e(data["oxygen"])} · {e(data["date"])}</p>
<p>{e(data["summary_ar"])}</p>
<div class="kpi"><div><b>{len(data["windows"])}</b> نافذة/عائلة</div><div><b>{passes}</b> ناجح</div><div><b>{gaps}</b> فجوة</div><div><b>{len(data["issues"])}</b> issue</div></div>
<h2>المرجعان</h2><p>{e(data["references_ar"])}</p>
<h2>الجدول: كل نافذة × كل فحص</h2>
<p class="m">✓ = يطابق · فجوة = لا يطابق (مرّر المؤشر للدليل، والرقم هو الـ issue) · Windows = نافذة Windows الأصلية، تُرسم كما هي · — = لا ينطبق</p>
<div class="wrap"><table><thead><tr><th>النافذة</th>{head}</tr></thead><tbody>{"".join(rows)}</tbody></table></div>
<h2>الصور (سطح مكتب مخفي، 150٪)</h2><p>{e(data["captures_ar"])}</p>
<h2>الفجوات كـ issues (مجمّعة حيث يغطي إصلاح واحد عدة نوافذ)</h2>
<table><thead><tr><th>Issue</th><th>الفجوة</th><th>النوافذ</th></tr></thead><tbody>{issue_rows}</tbody></table>
<h2>الاختيارات</h2>{options}
<h2>الأدلة لكل نافذة</h2>{"".join(evidence)}
</body></html>"""


def main():
    data = load()
    errors = check(data)
    if errors:
        print("FAIL")
        print("\n".join(errors))
        sys.exit(1)
    out = os.path.join(HERE, "index.html")
    with open(out, "w", encoding="utf-8", newline="\n") as f:
        f.write(render(data))
    p, g = counts(data)
    print(f"OK {len(data['windows'])} windows x {len(CHECKS)} checks: {p} pass, {g} gap, {len(data['issues'])} issues -> {out}")


if __name__ == "__main__":
    main()

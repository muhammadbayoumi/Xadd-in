"""Print the cases: each workbook through RebarX as it is in this checkout, into the case's now/ folder.

usage: python -X utf8 run.py [case ...] [--freeze] [--why TEXT]        no case prints them all

A case is a folder named NN-words holding one .xlsx and expected.json. now/ is written again at each run: every sheet as
PDF and PNG, and result.md with RebarX's findings, its bar schedule against expected.json, and the clauses of the case
studies' review.py. --freeze also keeps this print as before/, the picture of a problem that is still open; an existing
before/ is never replaced. After the fix, a plain run gives now/ to set beside it.
Exit code 1 when a case does not match its expected.json.
"""
import argparse
import datetime
import filecmp
import hashlib
import importlib.util
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile

from openpyxl import load_workbook

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
REVIEW = os.path.join(REPO, "docs", "rebarx", "pages", "2026-12-22-pile-case-studies", "review.py")
PNG_WIDTH = 2400


def value2(v):
    """A cell as Excel's Value2 gives it: a date is its serial number."""
    if isinstance(v, (datetime.date, datetime.datetime)):
        d = v if isinstance(v, datetime.datetime) else datetime.datetime(v.year, v.month, v.day)
        return (d - datetime.datetime(1899, 12, 30)).total_seconds() / 86400
    return v


def tables_of(path):
    book = load_workbook(path, data_only=True)
    tables = {}
    for ws in book:
        for table in ws.tables.values():
            cells = [[value2(c.value) for c in row] for row in ws[table.ref]]
            rows = cells[1:]
            if len(rows) == 1 and all(v is None for v in rows[0]):
                rows = []
            tables[table.name] = {"headerRow": ws[table.ref][0][0].row, "headers": cells[0], "rows": rows}
    return tables


def bbs_rows(facts):
    return [dict(zip(facts["bbs"]["headers"], row)) for row in facts["bbs"]["rows"]]


def compare(expected, facts):
    """What differs from expected.json: its findings (rule ids), refused sheets, and every BBS value it gives."""
    wrong = []
    findings = sorted(f["rule"] for f in facts["findings"])
    if findings != sorted(expected.get("findings", [])):
        wrong.append("findings: expected %s, got %s" % (sorted(expected.get("findings", [])), findings))
    refused = sorted(s["name"] for t in facts["types"] for s in t["sheets"] if s["refused"])
    if refused != sorted(expected.get("refused", [])):
        wrong.append("refused sheets: expected %s, got %s" % (sorted(expected.get("refused", [])), refused))
    rows = {r["Bar mark"]: r for r in bbs_rows(facts)}
    want = {r["Bar mark"]: r for r in expected["bbs"]}
    if list(rows) != list(want):
        wrong.append("bar marks: expected %s, got %s" % (list(want), list(rows)))
    for mark, row in want.items():
        for column, value in row.items():
            got = rows.get(mark, {}).get(column)
            same = abs(got - value) < 1e-6 if isinstance(value, (int, float)) and isinstance(got, (int, float)) else got == value
            if not same:
                wrong.append("%s %s: expected %s, got %s" % (mark, column, value, got))
    return wrong


def clauses(facts):
    spec = importlib.util.spec_from_file_location("review", REVIEW)
    review = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(review)
    case = {"preferences": facts["preferences"], "issues": [], "inputs": {"types": facts["types"]}}
    return [(t["mark"], k) for t in facts["types"] for k in review.checks_of(case, t)]


def cell(v):
    return "" if v is None else ("%.10g" % v if isinstance(v, float) else str(v)).replace("|", "\\|")


def result_md(name, facts, wrong, checks, commit):
    out = ["# %s: printed by RebarX at `%s`" % (name, commit), ""]
    out += ["**Against expected.json: %s**" % ("matches" if not wrong else "%d differences" % len(wrong)), ""]
    out += ["- " + w for w in wrong] + ([""] if wrong else [])
    out += ["## Sheets", ""]
    for t in facts["types"]:
        for s in t["sheets"]:
            out.append("- %s: refused, %s" % (s["name"], s["refused"]) if s["refused"]
                       else "- %s: [PDF](<%s.pdf>), [PNG](<%s.png>)" % ((s["name"],) * 3))
        if t["details_left_out"]:
            out.append("- %s: the spiral and ring details are left out. %s" % (t["mark"], t["details_left_out"]))
    out += ["", "## RebarX's findings", ""]
    out += ["- %s %s: %s. %s" % (f["severity"], f["rule"], f["title"].rstrip("."), f["detail"] or "") for f in facts["findings"]] or ["None."]
    headers = facts["bbs"]["headers"]
    out += ["", "## Bar bending schedule", "", "Lengths in mm, masses in kg.", "", "| " + " | ".join(headers) + " |", "|" + "---|" * len(headers)]
    out += ["| " + " | ".join(cell(v) for v in row) + " |" for row in facts["bbs"]["rows"]]
    count = {v: sum(1 for _, k in checks if k["verdict"] == v) for v in ("meets", "fails", "not modelled")}
    out += ["", "## Clauses", "", "%d met, %d failed, %d not modelled." % (count["meets"], count["fails"], count["not modelled"]), "",
            "| Type | Check | Source | Kind | Limit | Value | Verdict |", "|---|---|---|---|---|---|---|"]
    out += ["| %s | %s | %s, %s | %s | %s | %s | %s |" % (m, cell(k["requirement"]), k["source"], cell(k["clause"]), k["nature"], cell(k["limit"]),
                                                       cell(k["value"]), k["verdict"]) for m, k in checks]
    return "\n".join(out) + "\n"


REVS = os.path.join(HERE, "pdf")
REV_ROW = re.compile(r"^\| \[(.+) - rev (\d+)\.pdf\]")


def keep_rev(name, sheet, pdf, commit, why):
    """Keeps a sheet's PDF in pdf/ as its next revision, when it differs from its last one."""
    stem = "%s - %s" % (name, sheet)
    revs = [int(m.group(1)) for m in (re.fullmatch(re.escape(stem) + r" - rev (\d+)\.pdf", f) for f in os.listdir(REVS)) if m]
    if revs and filecmp.cmp(pdf, os.path.join(REVS, "%s - rev %d.pdf" % (stem, max(revs))), shallow=False):
        return None
    rev = max(revs) + 1 if revs else 0
    file = "%s - rev %d.pdf" % (stem, rev)
    shutil.copy(pdf, os.path.join(REVS, file))
    log = os.path.join(REVS, "README.md")
    with open(log, encoding="utf-8") as fh:
        lines = fh.read().splitlines()
    rows = [l for l in lines if REV_ROW.match(l)]
    head = [l for l in lines if not REV_ROW.match(l)]
    rows.append("| [%s](<%s>) | `%s` | %s |" % (file, file, commit, why or "First print"))
    rows.sort(key=lambda l: (REV_ROW.match(l).group(1), int(REV_ROW.match(l).group(2))))
    with open(log, "w", encoding="utf-8", newline="\n") as fh:
        fh.write("\n".join(head + rows) + "\n")
    return file


def run(exe, name, freeze, commit, why):
    import pymupdf

    folder = os.path.join(HERE, name)
    books = [f for f in os.listdir(folder) if f.endswith(".xlsx") and not f.startswith("~$")]
    if len(books) != 1:
        sys.exit("%s holds %d workbooks, not one." % (name, len(books)))
    before = os.path.join(folder, "before")
    if freeze and os.path.exists(before):
        sys.exit("%s has a before/ already." % name)
    with open(os.path.join(folder, "expected.json"), encoding="utf-8") as fh:
        expected = json.load(fh)
    with tempfile.TemporaryDirectory() as tmp:
        tables = os.path.join(tmp, "tables.json")
        with open(tables, "w", encoding="utf-8") as fh:
            json.dump(tables_of(os.path.join(folder, books[0])), fh)
        out = os.path.join(tmp, "out")
        subprocess.run([exe, "run", tables, out], check=True)
        with open(os.path.join(out, "facts.json"), encoding="utf-8") as fh:
            facts = json.load(fh)
        now = os.path.join(folder, "now")
        shutil.rmtree(now, ignore_errors=True)
        os.makedirs(now)
        for t in facts["types"]:
            for s in t["sheets"]:
                if s["refused"]:
                    continue
                pdf = os.path.join(now, s["name"] + ".pdf")
                shutil.copy(os.path.join(out, s["name"] + ".pdf"), pdf)
                with pymupdf.open(pdf) as doc:
                    zoom = PNG_WIDTH / doc[0].rect.width
                    doc[0].get_pixmap(matrix=pymupdf.Matrix(zoom, zoom)).save(pdf[:-4] + ".png")
                file = keep_rev(name, s["name"], pdf, commit, why)
                if file:
                    print("new revision: " + file)
    wrong = compare(expected, facts)
    with open(os.path.join(now, "result.md"), "w", encoding="utf-8", newline="\n") as fh:
        fh.write(result_md(name, facts, wrong, clauses(facts), commit))
    if freeze:
        shutil.copytree(now, before)
    print("%s: %s" % (name, "matches" if not wrong else "\n  ".join(["DIFFERS"] + wrong)))
    return not wrong


def build_folder(repo):
    path = os.path.normcase(os.path.realpath(repo))
    key = hashlib.sha256(os.fsencode(path)).hexdigest()[:16]
    return os.path.join(tempfile.gettempdir(), "rebarx-cases-bin-" + key)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("cases", nargs="*")
    ap.add_argument("--freeze", action="store_true")
    ap.add_argument("--why", default="", help="what changed, for the log of a new revision in pdf/")
    args = ap.parse_args()
    names = args.cases or sorted(d for d in os.listdir(HERE) if d[:2].isdigit() and os.path.isdir(os.path.join(HERE, d)))
    names = [n.strip("/\\") for n in names]
    bin_dir = build_folder(REPO)
    os.makedirs(bin_dir, exist_ok=True)
    # Hold the Windows lock through the writes to now/ and the shared PDF revision log.
    import msvcrt
    with open(os.path.join(bin_dir, "run.lock"), "a+b") as lock:
        try:
            msvcrt.locking(lock.fileno(), msvcrt.LK_NBLCK, 1)
        except OSError as error:
            sys.exit(f"Cannot lock this checkout. Is run.py already running? {error}")
        print_cases(args, names, bin_dir)


def print_cases(args, names, bin_dir):
    subprocess.run(["dotnet", "build", os.path.join(HERE, "harness", "Cases.csproj"), "-p:REPO=" + REPO, "-o", bin_dir,
                    "-v", "q", "-nologo", "-clp:ErrorsOnly"], check=True)
    git = lambda *a: subprocess.run(["git", "-C", REPO, *a], check=True, capture_output=True, text=True).stdout.strip()
    commit = git("rev-parse", "--short=8", "HEAD") + (" + changes" if git("status", "--porcelain", "--", "modules", "platform") else "")
    done = [run(os.path.join(bin_dir, "Cases.exe"), n, args.freeze, commit, args.why) for n in names]
    sys.exit(0 if all(done) else 1)


if __name__ == "__main__":
    main()

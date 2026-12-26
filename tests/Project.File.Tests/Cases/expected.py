"""Writes expected.txt: what openpyxl, a reader that shares no code with ours, finds in each workbook beside it.

    python -X utf8 tests/Project.File.Tests/Cases/expected.py

One line for each table and each of its rows. The workbooks are RebarX's 21 pile cases as docs/rebarx/cases held them on
2026-12-26. They are frozen here: a file of today opens for good. Run it again only when a workbook is added.
"""
import datetime
import glob
import os

from openpyxl import load_workbook

HERE = os.path.dirname(os.path.abspath(__file__))
EPOCH = datetime.datetime(1899, 12, 30)


def value(v):
    if v is None:
        return ""
    if isinstance(v, bool):
        return "b:" + str(v).upper()
    if isinstance(v, datetime.date):
        v = v if isinstance(v, datetime.datetime) else datetime.datetime(v.year, v.month, v.day)
        v = (v - EPOCH).total_seconds() / 86400
    if isinstance(v, (int, float)):
        return "n:" + format(float(v), ".17g")
    return "s:" + v.replace("\\", "\\\\").replace("\n", "\\n").replace("\r", "\\r").replace("|", "\\p")


def main():
    lines = []
    for path in sorted(glob.glob(os.path.join(HERE, "*.xlsx"))):
        lines.append("# " + os.path.basename(path))
        for sheet in load_workbook(path, data_only=True):
            for table in sheet.tables.values():
                cells = [[value(c.value) for c in row] for row in sheet[table.ref]]
                body = cells[1:]
                while body and not any(body[-1]):
                    body.pop()
                lines.append("= %s|%d" % (table.displayName, sheet[table.ref][0][0].row))
                lines.append("|".join(cells[0]))
                lines += ["|".join(row) for row in body]
    with open(os.path.join(HERE, "expected.txt"), "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines) + "\n")
    print(len(lines), "lines")


main()

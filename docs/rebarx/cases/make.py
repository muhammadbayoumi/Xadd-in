"""Write a case's workbook: RebarX's ten input tables, on the sheets and under the names Choose element > Pile gives them.

usage: python -X utf8 make.py <schema.json> <rows.json> <workbook.xlsx>

schema.json is `Cases.exe schema`'s. rows.json maps a table's name to its rows, each a {header: value}; Settings starts
from a new project's values. The workbook is the case from then on: edit it in Excel, not here.
"""
import json
import os
import sys

from openpyxl import Workbook
from openpyxl.styles import Alignment, Font
from openpyxl.utils import get_column_letter
from openpyxl.worksheet.datavalidation import DataValidation
from openpyxl.worksheet.table import Table, TableStyleInfo

HEADER_ROW = 4      # TableSheetLayout.HeaderRow


def main(schema_path, rows_path, out):
    if os.path.exists(out):
        sys.exit(out + " exists: edit it in Excel, or delete it first.")
    with open(schema_path, encoding="utf-8") as fh:
        schema = json.load(fh)
    with open(rows_path, encoding="utf-8") as fh:
        given = json.load(fh)
    unknown = set(given) - {t["name"] for t in schema}
    if unknown:
        sys.exit("No such table: " + ", ".join(sorted(unknown)))
    book = Workbook()
    book.remove(book.active)
    for t in schema:
        ws = book.create_sheet(t["sheet"])
        headers = [c["header"] for c in t["columns"]]
        rows = given.get(t["name"], [])
        if t["name"] == "RebarX_Settings":
            rows = [dict({c["header"]: c["start"] for c in t["columns"]}, **(rows[0] if rows else {}))]
        ws["A1"], ws["A2"] = t["title"], t["description"]
        ws["A1"].font = Font(bold=True, size=14)
        ws.append([])
        for c, header in enumerate(headers, 1):
            ws.cell(HEADER_ROW, c, header).alignment = Alignment(wrap_text=True, vertical="top")
            ws.column_dimensions[get_column_letter(c)].width = max(12, min(26, len(header) + 4))
        for r, row in enumerate(rows, HEADER_ROW + 1):
            if set(row) - set(headers):
                sys.exit("%s has no column %s" % (t["name"], sorted(set(row) - set(headers))))
            for c, column in enumerate(t["columns"], 1):
                cell = ws.cell(r, c, row.get(column["header"]))
                if column["format"]:
                    cell.number_format = column["format"]
        last = HEADER_ROW + max(1, len(rows))       # Excel keeps one blank row in an empty table.
        for c, column in enumerate(t["columns"], 1):
            if column["choices"]:
                choices = DataValidation(type="list", formula1='"%s"' % ",".join(column["choices"]), allow_blank=True)
                choices.add("%s%d:%s%d" % (get_column_letter(c), HEADER_ROW + 1, get_column_letter(c), last))
                ws.add_data_validation(choices)
        table = Table(displayName=t["name"], ref="A%d:%s%d" % (HEADER_ROW, get_column_letter(len(headers)), last))
        table.tableStyleInfo = TableStyleInfo(name="TableStyleMedium2", showRowStripes=True)
        ws.add_table(table)
        ws.page_setup.orientation = "landscape"
        ws.sheet_properties.pageSetUpPr.fitToPage = True
        ws.page_setup.fitToHeight = 0
    book.save(out)


if __name__ == "__main__":
    main(*sys.argv[1:])

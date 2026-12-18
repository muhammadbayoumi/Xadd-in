"""Builds the page that shows the Diesel button's two shapes (Xadd-in #836).

It reads four published tables from one folder, as read on 2026-12-18:
- diesel.tsv: the live diesel sheet the add-in reads (kept by hand on that date);
- countries.tsv: the add-in's region list;
- rules.tsv: the config's column rules (headers, order, formats, tiers);
- defs.tsv: the config's table definitions (the sheet's name).

Every real value on the page comes from these files, as JSON the page renders. The History
rows older than each country's newest row are a random sample, which the page draws itself
and marks cell by cell. The sheet the add-in reads has no history yet: mbi-lab's store holds
the price changes, not yet written to it.

    python -I -X utf8 build.py <folder>    writes index.html beside this file
"""
import csv
import html
import json
import pathlib
import sys
from datetime import datetime

HERE = pathlib.Path(__file__).resolve().parent
READ_ON = "2026-12-18"
ENTITY = "T_DIESEL"


class BuildError(Exception):
    pass


def table(path):
    with open(path, encoding="utf-8", newline="") as f:
        raw = list(csv.reader(f, delimiter="\t"))
    head = [h.strip() for h in raw[0]]
    return [dict(zip(head, (v.strip() for v in row))) for row in raw[1:]]


def number(text):
    return float(text.replace(",", "")) if text else None


def iso_date(text):
    """The feed's free-text date as yyyy-mm-dd, and whether it named the month only."""
    if not text:
        return None, False
    for form, month_only in (("%b %d, %Y", False), ("%B %d, %Y", False), ("%Y-%m-%d", False),
                             ("%B %Y", True), ("%b %Y", True)):
        try:
            return datetime.strptime(text, form).strftime("%Y-%m-%d"), month_only
        except ValueError:
            pass
    raise BuildError(f"effective_date {text!r} is in no known form")


def model(inputs):
    feed = table(inputs / "diesel.tsv")
    active = [r for r in feed if r["IsActive"].upper() == "TRUE"]
    unpriced = [r for r in feed if not r["current_price"]]
    priced_inactive = [r for r in feed if r["current_price"] and r["IsActive"].upper() != "TRUE"]

    regions = [r for r in table(inputs / "countries.tsv") if r["IsActive"].upper() == "TRUE"]
    if sorted(r["CountryKey"] for r in regions) != sorted(r["CountryKey"] for r in active):
        raise BuildError("the active region list and the active diesel rows name different countries")

    rows = []
    for r in active:
        date, month_only = iso_date(r["effective_date"])
        rows.append({
            "key": r["CountryKey"], "country": r["Country"], "currency": r["CurrencyCode"],
            "unit": r["unit_of_measure"], "price": number(r["current_price"]),
            "prev": number(r["previous_price"]), "change": number(r["percentage_change"]),
            "date": date, "monthOnly": month_only,
        })
    rows.sort(key=lambda x: x["country"])

    rules = [r for r in table(inputs / "rules.tsv") if r["ENTITY_KEY"] == ENTITY and r["IS_VISIBLE"].upper() != "FALSE"]
    rules.sort(key=lambda r: int(r["ORDINAL_POS"]))
    cols = []
    for r in rules:
        ux = json.loads(r["UX_CONFIG"]) if r["UX_CONFIG"] else {}
        cols.append({"key": r["ATTRIBUTE_KEY"], "header": r["DISPLAY_HEADER"], "type": r["DATA_TYPE"],
                     "fmt": ux.get("Format", ""), "tier": r["LICENSE_TIER"]})
    known = {"Country", "unit_of_measure", "current_price", "CurrencyCode",
             "percentage_change", "previous_price", "effective_date"}
    if {c["key"] for c in cols} != known:
        raise BuildError(f"the visible columns changed: {[c['key'] for c in cols]}")

    sheet = next(r["DISPLAY_NAME"] for r in table(inputs / "defs.tsv") if r["ENTITY_KEY"] == ENTITY)
    by_key = {r["CountryKey"]: r for r in regions}
    return {
        "readOn": READ_ON, "sheet": sheet, "rows": rows, "cols": cols,
        "regions": [{"key": "GLOBAL", "label": "Global"}] +
                   [{"key": x["key"], "label": by_key[x["key"]]["CommonName"]} for x in rows],
        "total": len(feed), "active": len(active), "unpriced": len(unpriced),
        "pricedInactive": [{"country": r["Country"], "price": number(r["current_price"]),
                            "currency": r["CurrencyCode"], "date": r["effective_date"]} for r in priced_inactive],
        "premium": [c["header"] for c in cols if c["tier"] == "Premium"],
        "monthOnly": [x["country"] for x in rows if x["monthOnly"]],
        "undated": [x["country"] for x in rows if not x["date"]],
    }


def check(m):
    """The facts the page states in its fixed text, checked against the tables."""
    want = {"total": 60, "active": 5, "unpriced": 54}
    for key, value in want.items():
        if m[key] != value:
            raise BuildError(f"{key} is {m[key]}, the page's text says {value}")
    if [x["country"] for x in m["pricedInactive"]] != ["Kuwait"]:
        raise BuildError("the page names Kuwait as the one inactive row with a price")
    if m["monthOnly"] != ["Saudi Arabia", "United Arab Emirates"] or m["undated"] != ["Iraq", "Libya"]:
        raise BuildError("the dates the notes name changed")
    if m["premium"] != ["Percentage Change", "Previous Price", "Effective Date"]:
        raise BuildError("the Premium columns the notes name changed")


def page(m):
    esc = html.escape
    regions = "".join(
        f'<button type="button" id="r-{esc(r["key"])}" data-r="{esc(r["key"])}" aria-pressed="false">{esc(r["label"])}</button>'
        for r in m["regions"])
    kw = m["pricedInactive"][0]
    out = (HERE / "template.html").read_text(encoding="utf-8")
    out = out.replace("%%REGIONS%%", regions)
    out = out.replace("%%TOTAL%%", str(m["total"]))
    out = out.replace("%%UNPRICED%%", str(m["unpriced"]))
    out = out.replace("%%ACTIVE%%", str(m["active"]))
    out = out.replace("%%KW%%", f'{esc(kw["country"])} ({kw["price"]:g} {esc(kw["currency"])}, {esc(kw["date"])})')
    out = out.replace("%%SHEET%%", esc(m["sheet"]))
    out = out.replace("%%DATA%%", json.dumps(m, ensure_ascii=False).replace("</", "<\\/"))
    if "%%" in out:
        raise BuildError("a placeholder is left in the page")
    return out


def main():
    if len(sys.argv) != 2:
        raise SystemExit("usage: build.py <folder with diesel.tsv, countries.tsv, rules.tsv, defs.tsv>")
    m = model(pathlib.Path(sys.argv[1]))
    check(m)
    (HERE / "index.html").write_text(page(m), encoding="utf-8")
    print(f"index.html: {m['active']} countries, {len(m['cols'])} columns, sheet {m['sheet']!r}")
    return 0


if __name__ == "__main__":
    sys.exit(main())

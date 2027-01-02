"""One item, mechanical excavation, in RateX's item tables, and what the picker shows from them.
Usage: python -I -X utf8 build.py. Codes, sources and texts are made up. Writes index.html beside this file."""
import json, pathlib
HERE = pathlib.Path(__file__).parent
A = lambda key, code, method, default, ar, en, unit, inc, exc, rule, words: dict(ASSEMBLY_KEY=key, ASSEMBLY_CODE=code, METHOD=method, IS_DEFAULT=default, NAME_AR=ar, NAME_EN=en, UNIT_CODE=unit, INCLUDES=inc, EXCLUDES=exc, MEASUREMENT_RULE=rule, SEARCH_WORDS=words)
DIG = ("الحفر الميكانيكي في تربة عادية شامل التحميل", "Mechanical excavation, common soil, loaded", "M3", "الحفر والتحميل", "النقل والتشوين", "الحجم في الطبيعة", "حفريات، باكلودر، digging, excavator")
ASSEMBLIES = [A("RX-31-001.BACKHOE", "RX-31-001", "BACKHOE", True, *DIG), A("RX-31-001.EXCAVATOR", "RX-31-001", "EXCAVATOR", False, *DIG),
              A("RX-31-002", "RX-31-002", "", True, "الحفر في تربة صخرية", "Excavation in rock", "M3", "التكسير والحفر", "التحميل والنقل", "الحجم في الطبيعة", "حفر صخر، rock")]
COMPONENTS = [("RX-31-001.BACKHOE", "EQP-BACKHOE"), ("RX-31-001.EXCAVATOR", "EQP-EXCAVATOR")]      # RX-31-002 has no recipe yet
C = lambda key, system, code, parent, name, unit="", place="", edition="", licence="": dict(CODE_KEY=key, SYSTEM_CODE=system, CODE=code, PARENT_KEY=parent, NAME=name, UNIT_CODE=unit, LOCATION_CODE=place, EDITION=edition, LICENCE=licence)
CODES = [
    C("RATEX", "RATEX", "", "", "RateX", licence="بتاعنا"), C("RATEX/31", "RATEX", "31", "RATEX", "أعمال الحفر والردم"), C("RATEX/31-1", "RATEX", "31-1", "RATEX/31", "حفر"),
    C("EG-X", "EG-X", "", "", "مواصفات مصر (مثال)", place="EG", edition="2026", licence="تتراجع"), C("EG-X/2-1-1", "EG-X", "2-1-1", "EG-X", "الحفر بالمعدات في تربة عادية مع تحميل الناتج", "M3"),
    C("SA-X", "SA-X", "", "", "مواصفات السعودية (مثال)", place="SA", edition="2025", licence="تتراجع"), C("SA-X/203.04", "SA-X", "203.04", "SA-X", "حفر التربة العادية وتحميلها ونقلها", "M3"),
    C("AE-X", "AE-X", "", "", "مواصفات الإمارات (مثال)", place="AE", edition="2026", licence="تتراجع"), C("AE-X/EW-101", "AE-X", "EW-101", "AE-X", "Excavation in common material", "M3"),
    C("BILL-X", "BILL-X", "", "", "مقايسة عميل (مثال)", licence="ملف الشركة"), C("BILL-X/7.3", "BILL-X", "7.3", "BILL-X", "حفر يدوي بجوار مواسير قائمة", "M3")]
L = lambda code, item, match, diff="": dict(CODE_KEY=code, ASSEMBLY_CODE=item, MATCH=match, DIFFERENCE=diff)
LINKS = [L("RATEX/31-1", "RX-31-001", "CATEGORY"), L("RATEX/31-1", "RX-31-002", "CATEGORY"), L("EG-X/2-1-1", "RX-31-001", "SAME"),
         L("SA-X/203.04", "RX-31-001", "WIDER", "فيه نقل الناتج، وسعرنا من غيره"), L("AE-X/EW-101", "RX-31-001", "NARROWER", "مش كاتب التحميل، وسعرنا فيه")]

code, items = {c["CODE_KEY"]: c for c in CODES}, {}
assert len(code) == len(CODES)
for c in CODES:
    assert (c["PARENT_KEY"] in code) if c["CODE"] else not c["PARENT_KEY"]
for a in ASSEMBLIES:                                     # two methods of one item say one thing
    same = {k: a[k] for k in ("NAME_AR", "NAME_EN", "UNIT_CODE", "INCLUDES", "EXCLUDES", "MEASUREMENT_RULE", "SEARCH_WORDS")}
    assert items.setdefault(a["ASSEMBLY_CODE"], same) == same, a["ASSEMBLY_KEY"]
for l in LINKS:
    assert l["CODE_KEY"] in code and l["ASSEMBLY_CODE"] in items and bool(l["DIFFERENCE"]) == (l["MATCH"] in ("WIDER", "NARROWER"))
priced = {a["ASSEMBLY_CODE"] for a in ASSEMBLIES if a["ASSEMBLY_KEY"] in {k for k, _ in COMPONENTS}}
STATE = {"SAME": "نفس الشغل", "WIDER": "أوسع من بندنا", "NARROWER": "أضيق من بندنا"}


def root(c):
    while c["PARENT_KEY"]:
        c = code[c["PARENT_KEY"]]
    return c


def picker(system):
    """The rows the user sees when they read in one source."""
    if system == "RATEX":
        return [dict(code=k, name=i["NAME_AR"], unit=i["UNIT_CODE"], item=k, state="جاهز للتسعير" if k in priced else "No rate yet", warn="", words=i["SEARCH_WORDS"] + i["NAME_EN"]) for k, i in items.items()]
    out = []
    for c in CODES:
        if c["SYSTEM_CODE"] == system and c["CODE"]:
            l = next((x for x in LINKS if x["CODE_KEY"] == c["CODE_KEY"]), None)
            item = l["ASSEMBLY_CODE"] if l else ""
            out.append(dict(code=c["CODE"], name=c["NAME"], unit=c["UNIT_CODE"], item=item, state=STATE[l["MATCH"]] if item in priced else "No rate yet", warn=l["DIFFERENCE"] if l else "", words=items[item]["SEARCH_WORDS"] + items[item]["NAME_EN"] if item else ""))
    return out


systems = [c for c in CODES if not c["CODE"]]
view = {c["SYSTEM_CODE"]: picker(c["SYSTEM_CODE"]) for c in systems}
assert [r["state"] for s in ("RATEX", "EG-X", "SA-X", "AE-X", "BILL-X") for r in view[s]] == ["جاهز للتسعير", "No rate yet", "نفس الشغل", "أوسع من بندنا", "أضيق من بندنا", "No rate yet"]
data = dict(systems=[[c["SYSTEM_CODE"], c["NAME"]] for c in systems], view=view, scope={k: [i["INCLUDES"], i["EXCLUDES"], i["MEASUREMENT_RULE"]] for k, i in items.items()})


def table(rows, cols, new=()):
    val = lambda v: {True: "TRUE", False: "FALSE"}.get(v, v) if isinstance(v, bool) else v
    return '<div class="s"><table><thead><tr>' + "".join(f'<th class="{"new" if c in new else ""}">{c}</th>' for c in cols) + "</tr></thead><tbody>" + "".join("<tr>" + "".join(f"<td>{val(r[c])}</td>" for c in cols) + "</tr>" for r in rows) + "</tbody></table></div>"


page = (HERE / "template.html").read_text("utf8")
for k, v in {"T1": table(ASSEMBLIES, ["ASSEMBLY_CODE", "METHOD", "IS_DEFAULT", "NAME_AR", "UNIT_CODE", "INCLUDES", "EXCLUDES", "SEARCH_WORDS"], ["SEARCH_WORDS"]),
             "T2": table(CODES, ["CODE_KEY", "PARENT_KEY", "CODE", "NAME", "UNIT_CODE", "LOCATION_CODE", "EDITION", "LICENCE"]),
             "T3": table(LINKS, ["CODE_KEY", "ASSEMBLY_CODE", "MATCH", "DIFFERENCE"]), "DATA": json.dumps(data, ensure_ascii=False).replace("</", "<\\/")}.items():
    assert "{{" + k + "}}" in page
    page = page.replace("{{" + k + "}}", v)
(HERE / "index.html").write_text(page, "utf8", newline="\n")
print("ok", len(page))

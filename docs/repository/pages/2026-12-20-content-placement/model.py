"""The model the #1012 page is drawn from: the Repository tab's Codes & Standards buttons,
the country tabs, and the rule that places each library.

Inputs, read 2026-12-20 on main 4a8cd32f:
- LIBRARIES: 6.RibbonControls rows btn_Eurocode .. btn_Guides (ACTION_TAG, LABEL), the
  5.ExportViews WHERE_FILTER of each V_CODES_* view, and CodeLibrary columns C
  (GoverningBodyCode), E (Category), G (CountryRegion) and P (IsActive), rows 2-400.
- COUNTRY_TABS: mbiXRibbon.cs TabForRegion and GccCodes (EG -> tabEgypt; SA, AE, KW, QA, BH,
  OM -> tabGCC), and the groups mbiXRibbon.Designer.cs adds to each tab.
- REGION_LIST: the Region drop-down on RateX offers Global, AE, EG, SA (#854); the region
  starts at Global every session and Global shows no country tab (#92).
Everything else here is computed.
"""

# name, view, the filter's key, CountryRegion, active rows (IsActive TRUE), all rows
LIBRARIES = [
    ("Eurocode",            "V_CODES_EC",     "GoverningBodyCode=EC",     "Pan-European",  50, 64),
    ("AASHTO",              "V_CODES_AASHTO", "GoverningBodyCode=AASHTO", "United States",  3, None),
    ("SBC",                 "V_CODES_SBC",    "GoverningBodyCode=SBC",    "Saudi Arabia",  89, 89),
    ("SHC",                 "V_CODES_SHC",    "GoverningBodyCode=RGA",    "Saudi Arabia",  25, 25),
    ("Saudi Civil Defense", "V_CODES_SCD",    "GoverningBodyCode=SCD",    "Saudi Arabia",  28, 28),
    ("RICS",                "V_CODES_RICS",   "GoverningBodyCode=RICS",   "International",  2, 3),
    ("Guides & Books",      "V_CODES_GUIDES", "Category=Guides_Books",    "International",  1, 1),
]

# CountryRegion (as CodeLibrary writes it) -> ISO code; only countries are listed.
COUNTRY_ISO = {"Saudi Arabia": "SA", "Egypt": "EG", "United States": "US"}

GCC = {"SA", "AE", "KW", "QA", "BH", "OM"}

COUNTRY_TABS = {
    "Egypt": ["Egypt | مصر", "وزارة الاسكان والمرافق والمجتمعات العمرانية", "Compensation Rates"],
    "GCC": ["Saudi Arabia | المملكة العربية السعودية", "UAE | الإمارات", "Kuwait | الكويت",
            "Qatar | قطر", "Bahrain | البحرين", "Oman | عُمان"],
}
# The large controls in the Saudi Arabia group today: mnuSaudiArabia, mnuSA_BuildingMaterialsPriceList.
SAUDI_GROUP_CONTROLS = ["Saudi Arabia", "Building materials price list"]
REPOSITORY_GROUPS = ["Repository", "Codes & Standards"]

REGION_LIST = ["Global", "AE", "EG", "SA"]


def tab_for_region(code):
    """mbiXRibbon.TabForRegion, as the code holds it."""
    if code == "EG":
        return "Egypt"
    if code in GCC:
        return "GCC"
    return None


def country_tab(country_region):
    """The country tab a library's CountryRegion points at, or None when no tab holds it."""
    iso = COUNTRY_ISO.get(country_region)
    return tab_for_region(iso) if iso else None


def place(lib, saudi_place):
    """Where a library goes: 'country', 'both' or 'repository'. A library whose country has
    no tab stays in Repository whatever is chosen for the ones that have one."""
    if country_tab(lib[3]) is None:
        return "repository"
    return saudi_place


def layout(saudi_place):
    """The buttons each place holds, and the active rows behind them."""
    repo, gcc = [], []
    for lib in LIBRARIES:
        p = place(lib, saudi_place)
        if p in ("repository", "both"):
            repo.append(lib)
        if p in ("country", "both"):
            gcc.append(lib)
    return {
        "repo_buttons": len(repo),
        "repo_rows": sum(l[4] for l in repo),
        "gcc_buttons": len(gcc),
        "gcc_rows": sum(l[4] for l in gcc),
        "total_rows": sum(l[4] for l in LIBRARIES),
        "saudi_group_controls": len(SAUDI_GROUP_CONTROLS) + len(gcc),
        "slots": len(repo) + len(gcc),
        "repo_names": [l[0] for l in repo],
        "gcc_names": [l[0] for l in gcc],
    }


def with_country_tab_count():
    return sum(1 for l in LIBRARIES if country_tab(l[3]) is not None)

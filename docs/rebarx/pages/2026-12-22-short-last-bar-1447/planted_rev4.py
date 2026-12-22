"""Planted errors for revision 4: each must stop the build. python -I -B planted_rev4.py (from this folder).

It reads the model and Inputs.cs as build_rev4.py does: at its MODEL_AT with git, or the copies --model and --inputs
name. Six errors are planted in the page's text, where build.py's check must refuse them, and two in what the page is
built from, where build_rev4.py's own checks must stop the build.
"""
from __future__ import annotations

import argparse
import pathlib
import re
import sys
import tempfile

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import build as b  # noqa: E402
import build_rev4 as B4  # noqa: E402
import model_rev4 as R  # noqa: E402


def page_of(model: pathlib.Path, inputs: pathlib.Path) -> tuple:
    title, lead, body, asked, V, N, issues = B4.build_page(model, inputs)
    page = B4.TEMPLATE.read_text(encoding="utf-8")
    for name, text in {"LANG": "en", "DIR": "ltr", "PAGE_TITLE": "t", "TITLE": title, "REVS": B4.REVISIONS,
                       "LEAD": lead, "BODY": body, "LAYOUT_CHECK": ""}.items():
        page = page.replace("{{" + name + "}}", text)
    return page, V, N, issues


def drop(page: str, attribute: str) -> str:
    """The page without any element that carries `attribute`, each cut from its opening tag to its own closing tag."""
    while (start := page.find(attribute)) >= 0:
        start = page.rfind("<", 0, start)
        tag = re.match(r"<(\w+)", page[start:]).group(1)
        depth, at = 0, start
        for m in re.finditer(rf"<(/?){tag}\b[^>]*>", page[start:]):
            depth += -1 if m.group(1) else 1
            if depth == 0:
                at = start + m.end()
                break
        else:
            raise ValueError(f"<{tag}> carrying {attribute} is never closed")
        page = page[:start] + page[at:]
    return page


def stops(what: str, build) -> bool:
    try:
        build()
    except b.BuildError as error:
        print(f"caught {what}: {str(error).strip().splitlines()[-1].strip()}")
        return True
    print(f"NOT CAUGHT: {what}")
    return False


def main() -> int:
    sys.stdout.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--model", type=pathlib.Path)
    parser.add_argument("--inputs", type=pathlib.Path)
    args = parser.parse_args()
    failed = 0
    with tempfile.TemporaryDirectory() as folder:
        model = args.model or B4.from_git(B4.MODEL, pathlib.Path(folder))
        inputs = args.inputs or B4.from_git(B4.INPUTS, pathlib.Path(folder))
        page, V, N, issues = page_of(model, inputs)
        b.check(page, V, N, issues)                     # the clean page passes

        planted = {
            "a wrong value": page.replace('data-key="I.dkg">−35.1<', 'data-key="I.dkg">−35.2<', 1),
            "a code figure off by 0.1": page.replace('data-key="aci.c2.short">38.1<',
                                                     'data-key="aci.c2.short">38.2<', 1),
            "a typed number": page.replace("<h2>Also checked</h2>", "<h2>Also checked, 2 cases</h2>", 1),
            "a dropped notice": drop(page, 'data-issue="T:n1"'),           # under its drawing and in the table
            "a wrong mark": page.replace('data-name="mark:T">p-04<', 'data-name="mark:T">p-07<', 1),
            "a key never given": page.replace('data-key="T.kg"', 'data-key="T.kgx"', 1),
        }
        for what, bad in planted.items():
            if bad == page:
                print(f"NOT PLANTED: {what}")
                failed += 1
            elif not stops(what, lambda bad=bad: b.check(bad, V, N, issues)):
                failed += 1

        original = R.with_changes                       # the owner's ideas ignored: every case cut as today's rule
        R.with_changes = lambda model_, at: model_.runs
        try:
            failed += not stops("the ideas ignored", lambda: B4.build_page(model, inputs))
        finally:
            R.with_changes = original

        text = inputs.read_text(encoding="utf-8-sig")   # #1368's large-bar lap at 50 bar diameters, not 60
        changed = re.sub(r"(public const double DefaultLapLongitudinalLarge = )60;", r"\g<1>50;", text, count=1)
        if changed == text:
            print("NOT PLANTED: a lap constant changed")
            failed += 1
        else:
            planted_inputs = pathlib.Path(folder) / "Inputs-planted.cs"
            planted_inputs.write_text(changed, encoding="utf-8")
            failed += not stops("a lap constant changed", lambda: B4.build_page(model, planted_inputs))
    print(f"{len(planted) + 2} planted errors, {failed} not caught")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())

"""Checks a sorted batch: python docs/rebarx/sort/check.py <batch>

Every point of out/<batch>.json must carry a proof that can be read back: a file, a line and the text on it, or a name
that is nowhere in the code any more. A verdict is an opinion; this script only refuses one whose proof is not there.
"""
import json
import pathlib
import re
import subprocess
import sys

HERE = pathlib.Path(__file__).resolve().parent
ROOT = HERE.parents[2]
VERDICTS = ("done", "elsewhere", "native", "user", "small", "unclear")
# What goes when RebarX has left the native window, and what stays, since the web window or the add-in's dialogs use it.
GOES = re.compile(
    r"^(platform/mbi\.platform/(Window|Drawing)/|platform/mbi\.platform/Hosting/Shell(Host|View|Window)\.cs"
    r"|modules/rebarx/mbi\.rebarx\.ui/(RebarXContent|RebarXDrawingTab|RebarXIssuesTab|Settings/JointChoice)\.cs"
    r"|tools/gallery/(Canvas\w*|RebarXScenarios|TableEditor\w*|TableViewScenarios|WindowScenarios|ScenarioHost|Native)\.cs"
    r"|mbiXaddin/PlatformBridge/NativeControlThemeApi\.cs)")
STAYS = re.compile(
    r"^platform/mbi\.platform/Window/(AlertCard|CardAnswers|LucideIcons|IWindowFrameApi|ThemeSignalSource|WindowTheme"
    r"|Table/ExcelClipboard|Table/TableNumberFormat)\.cs")


def read(path):
    return (ROOT / path).read_text(encoding="utf-8-sig", errors="replace").splitlines()


def squeeze(text):
    return re.sub(r"\s+", " ", text).strip()


def proof(at, path, line, quote):
    if not isinstance(path, str) or path.startswith("docs/") or not (ROOT / path).is_file():
        return [f"{at}: no such code file: {path}"]
    if not isinstance(quote, str) or len(squeeze(quote)) < 12:
        return [f"{at}: the quote needs 12 characters or more of the line"]
    lines = read(path)
    if not isinstance(line, int) or not 1 <= line <= len(lines):
        return [f"{at}: {path} has no line {line}"]
    if squeeze(quote) not in squeeze(lines[line - 1]):
        near = [i + 1 for i, text in enumerate(lines) if squeeze(quote) in squeeze(text)]
        return [f"{at}: the quote is not on {path}:{line}" + (f"; it is on line {near[0]}" if near else "; it is nowhere in that file")]
    return []


def absent(at, name):
    if not isinstance(name, str) or len(name) < 4:
        return [f"{at}: 'gone' names nothing"]
    found = subprocess.run(["git", "grep", "-l", "-F", "-e", name, "--", ".", ":!docs"], cwd=ROOT, capture_output=True, text=True)
    if found.returncode > 1:
        return [f"{at}: git grep failed: {found.stderr.strip()}"]
    return [f"{at}: '{name}' is still in {found.stdout.splitlines()[0]}"] if found.returncode == 0 else []


def check(batch):
    numbers = json.loads((HERE / "batches.json").read_text(encoding="utf-8"))[batch]
    got = json.loads((HERE / "out" / f"{batch}.json").read_text(encoding="utf-8"))
    wrong = [f"#{n}: missing" for n in numbers if str(n) not in got] + [f"#{n}: not in this batch" for n in got if int(n) not in numbers]
    for n, points in got.items():
        if not isinstance(points, list) or not points:
            wrong.append(f"#{n}: no points")
            continue
        text = (HERE / "in" / f"{n}.md").read_text(encoding="utf-8")
        for i, p in enumerate(points, 1):
            at, verdict = f"#{n} point {i}", p.get("verdict")
            if verdict not in VERDICTS:
                wrong.append(f"{at}: verdict is one of {', '.join(VERDICTS)}")
            for key, most in (("point", 140), ("why", 300)):
                if not isinstance(p.get(key), str) or not 8 <= len(p[key]) <= most:
                    wrong.append(f"{at}: '{key}' needs 8 to {most} characters")
            if verdict == "elsewhere":
                if not re.search(rf"(#|issues/|pull/){p.get('issue')}\b", text):
                    wrong.append(f"{at}: 'issue' is a number that the issue's own text names")
                continue
            if verdict == "unclear":
                continue
            if verdict == "done" and p.get("gone"):
                wrong += absent(at, p["gone"])
                continue
            wrong += proof(at, p.get("file"), p.get("line"), p.get("quote"))
            if verdict == "native":
                path = p.get("file") or ""
                if not GOES.match(path) or STAYS.match(path):
                    wrong.append(f"{at}: {path} does not go with the native window" + ("; for a test, give the line of the code it tests" if path.startswith("tests/") else ""))
                web = p.get("web")
                if web != "none":
                    wrong += proof(f"{at}, web", *(web.get(k) for k in ("file", "line", "quote"))) if isinstance(web, dict) else [f"{at}: 'web' is a file, a line and a quote, or \"none\""]
    return wrong


if __name__ == "__main__":
    faults = check(sys.argv[1])
    print("\n".join(faults) or f"{sys.argv[1]}: every proof is there")
    sys.exit(1 if faults else 0)

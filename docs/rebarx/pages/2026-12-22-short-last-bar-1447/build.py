"""Build the page that puts #1447's message to the owner (2026-12-22), drawn from RebarX's core.

    python -I build.py --dump dump.json --out index.html

`dump.json` is written by `DumpShortLastBar1447.cs`, a throwaway xunit test that runs RebarX's core on the owner's
example and on each change the page draws (README.md says how). Every number the page shows is put from the dump
through `Values` and checked against it before anything is written: a number with no key, a key the dump never gave, or
a value off at the digits shown stops the build. So do a warning the core gave that the page leaves out, a mark or a rule
id the core never gave, a change whose typed input does not follow from the owner's numbers, and a question whose
recommended option is not first. Text in <cite>, <code>, <time> and <q> is a source, a name, a date or the owner's own
words, and is not read for numbers; a name is checked against the core instead. The standard library only.
"""
from __future__ import annotations

import argparse
import html
import json
import math
import pathlib
import re
import sys
from dataclasses import dataclass
from html.parser import HTMLParser

HERE = pathlib.Path(__file__).resolve().parent
TEMPLATE = HERE / "page.html"
LAYOUT_CHECK = HERE / "overlap.js"
TOL = 1e-6
OWNER_ASKED = ("عاوزك تشوف المثال دا يوجد سيخين رئيسين barmark 2 , 4 اريد اولا تفتح جلسة لماذا ظهروا ثم نحاول نحل "
               "المشكلة ددى بتنبيه المستخدم لعرض حلول وااقتراحات افضل واكثر منطقية")
RULING_1222 = ("طريقة أ: نحدد الأقفاص الأول، وبعدين نقطع الأسياخ جوه كل قفص مستحيل نعملها لانها تهلك احنا عندنا "
               "constrain واضح طول السيخ المصنع اومضعافاته")


class BuildError(Exception):
    """Why the page was not written."""


# ---- the numbers and the names ------------------------------------------------------------------------------------

class Values:
    """Every number the page may show, by key, as the core gave it, or as the page's own arithmetic on the core's."""

    def __init__(self) -> None:
        self._values: dict[str, float] = {}

    def __contains__(self, key: str) -> bool:
        return key in self._values

    def put(self, key: str, value) -> float:
        try:
            number = float(value)
        except (TypeError, ValueError):
            raise BuildError(f"{key} is {value!r}, not a number the page can show") from None
        if isinstance(value, bool) or not math.isfinite(number):
            raise BuildError(f"{key} is {value!r}, not a number the page can show")
        if key in self._values and self._values[key] != number:
            raise BuildError(f"{key} is given twice: {self._values[key]!r} and {number!r}")
        self._values[key] = number
        return number

    def get(self, key: str) -> float:
        if key not in self._values:
            raise BuildError(f"{key} is drawn or written, and the core never gave it")
        return self._values[key]

    def show(self, key: str, digits: int = 0, tag: str = "span", sign: bool = False) -> str:
        value = self.get(key)
        text = f"{abs(value):,.{digits}f}"
        if value < 0 and float(text.replace(",", "")) != 0:
            text = "−" + text
        elif sign and value > 0:
            text = "+" + text
        return f'<{tag} data-key="{key}">{text}</{tag}>'


class Names:
    """Every name the page may show, by kind: a variant's marks and rule ids as the core gave them."""

    def __init__(self) -> None:
        self.known: dict[str, set[str]] = {}

    def add(self, kind: str, name: str) -> None:
        self.known.setdefault(kind, set()).add(name)

    def show(self, kind: str, name: str, tag: str = "code") -> str:
        if name not in self.known.get(kind, set()):
            raise BuildError(f"{name!r} is written as a {kind}, and the core never gave it")
        cls = ' class="id"' if tag == "code" else ""
        return f'<{tag}{cls} data-name="{kind}">{html.escape(name)}</{tag}>'


NUMBER = re.compile(r"[-−]?\d[\d,]*(?:\.\d+)?")
NOT_READ = {"head", "script", "style", "cite", "code", "time", "q"}


class _Read(HTMLParser):
    """Every number in the text of a finished page with the key around it, every name with its kind, and every
    core warning the page carries."""

    def __init__(self) -> None:
        super().__init__(convert_charrefs=True)
        self.open: list[tuple[str, str | None, str | None]] = []
        self.found: list[tuple[str | None, str]] = []
        self.names: list[tuple[str, str]] = []
        self.issues: set[str] = set()

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        self.open.append((tag, attrs.get("data-key"), attrs.get("data-name")))
        if "data-issue" in attrs:
            self.issues.add(attrs["data-issue"])

    def handle_endtag(self, tag):
        for i in range(len(self.open) - 1, -1, -1):
            if self.open[i][0] == tag:
                del self.open[i:]
                return

    def handle_data(self, data):
        kind = next((k for _, _, k in reversed(self.open) if k), None)
        if kind:
            self.names.append((kind, data))
            return
        if any(tag in NOT_READ for tag, _, _ in self.open):
            return
        key = next((k for _, k, _ in reversed(self.open) if k), None)
        self.found += [(key, match.group()) for match in NUMBER.finditer(data)]


def check(page: str, values: Values, names: Names, issues: set[str]) -> tuple[int, int]:
    """Stop the build unless every number on the page is a value put, at the digits shown, every name is one the
    core gave, and every warning the core gave is on the page. Returns how many numbers and names it read."""
    reader = _Read()
    reader.feed(page)
    reader.close()
    wrong = []
    for key, text in reader.found:
        if key is None:
            wrong.append(f"{text!r} stands on the page with nothing tying it to the core")
        elif key not in values:
            wrong.append(f"{text!r} names {key}, which the core never gave")
        else:
            shown = float(text.replace(",", "").replace("−", "-"))
            value = values.get(key)
            if abs(shown - value) > 0.5 * 10 ** -len(text.partition(".")[2]) + 1e-9 * max(1, abs(value)):
                wrong.append(f"{text!r} stands for {key}, and the core gives {value!r}")
    for kind, text in reader.names:
        if text.strip() not in names.known.get(kind, set()):
            wrong.append(f"{text!r} is shown as a {kind}, and the core never gave it")
    wrong += [f"the core warned ({issue}), and the page does not say so" for issue in sorted(issues - reader.issues)]
    wrong += [f"the page shows a warning the core never gave ({issue})" for issue in sorted(reader.issues - issues)]
    if not reader.found:
        wrong.append("the page shows no number, so nothing was checked")
    if wrong:
        raise BuildError("the page does not match the core:\n  " + "\n  ".join(wrong))
    return len(reader.found), len(reader.names)


# ---- reading the core's answer ------------------------------------------------------------------------------------

def longitudinal(v: dict) -> list[dict]:
    return [b for b in v["bars"] if b["role"] == "Longitudinal"]


def runs_of(line: dict) -> list[list[dict]]:
    """A line's runs: its bars of one size in a row, each lapping the next."""
    runs: list[list[dict]] = []
    for b in line["bars"]:
        if runs and runs[-1][-1]["bar"] == b["bar"] and b["from"] < runs[-1][-1]["to"] - TOL:
            runs[-1].append(b)
        else:
            runs.append([b])
    return runs


def last_bars(v: dict) -> dict[str, dict]:
    """Each bar that continues a run, by mark: the bar, the bar it laps, the lap, and its run."""
    found: dict[str, dict] = {}
    for line in v["lines"]:
        for run in runs_of(line):
            for prev, b in zip(run, run[1:]):
                found.setdefault(b["mark"], {"bar": b, "prev": prev, "lap": prev["to"] - b["from"], "run": run,
                                             "line": line})
    return found


def flags_half_lap(v: dict) -> set[str]:
    """Question 1 A: half or more of a run's last bar is lap."""
    return {m for m, d in last_bars(v).items() if 2 * d["lap"] >= d["bar"]["to"] - d["bar"]["from"] - TOL}


def flags_lap_on_lap(v: dict) -> dict[str, tuple[float, float, dict]]:
    """Question 1 B: the last bar's lap has a third bar beside it on the line. By mark: where, and the third bar."""
    found = {}
    for m, d in last_bars(v).items():
        lo, hi = d["bar"]["from"], d["prev"]["to"]
        for c in d["line"]["bars"]:
            if c is d["bar"] or c is d["prev"]:
                continue
            f, t = max(lo, c["from"]), min(hi, c["to"])
            if t - f > TOL:
                found.setdefault(m, (f, t, c))
    return found


def flags_every_joint(v: dict) -> set[str]:
    """Question 1 C: every bar of every run that takes more than one stock bar."""
    return {b["mark"] for line in v["lines"] for run in runs_of(line) if len(run) > 1 for b in run}


def couplers(v: dict) -> int:
    """Bars of two sizes joined end to end on a line, a coupler each, counted over the lines."""
    n = 0
    for line in v["lines"]:
        for a, b in zip(line["bars"], line["bars"][1:]):
            if a["bar"] != b["bar"] and abs(b["from"] - a["to"]) < TOL:
                n += int(line["count"])
    return n


def put_variant(V: Values, N: Names, key: str, v: dict, base_kg: float) -> None:
    if v["blocked"]:
        raise BuildError(f"{key}: the core blocked {v['blocked']}")
    for i, z in enumerate(v["inputs"]["zones"], 1):
        for f in ("from", "to", "count", "bar"):
            V.put(f"{key}.z{i}.{f}", z[f])
        V.put(f"{key}.z{i}.len", z["to"] - z["from"])     # the Length the window's zone table takes
    V.put(f"{key}.stock", v["inputs"]["stock"])
    V.put(f"{key}.kg", v["kgPerPile"])
    V.put(f"{key}.dkg", v["kgPerPile"] - base_kg)
    by_mark = {b["mark"]: b for b in longitudinal(v)}
    for m, b in by_mark.items():
        N.add(f"mark:{key}", m)
        for f in ("bar", "length", "perPile", "from", "to"):
            V.put(f"{key}.{m}.{f}", b[f])
    for i, line in enumerate(v["lines"]):
        V.put(f"{key}.line{i}.count", line["count"])
        for b in line["bars"]:
            if b["mark"] not in by_mark:
                raise BuildError(f"{key}: a line holds {b['mark']}, which the schedule does not list")
    for m, d in last_bars(v).items():
        if abs((d["bar"]["to"] - d["bar"]["from"]) - by_mark[m]["length"]) > TOL:
            raise BuildError(f"{key}: {m} stands {d['bar']['to'] - d['bar']['from']} long, and is cut "
                             f"{by_mark[m]['length']}")
        V.put(f"{key}.{m}.lap", d["lap"])
    for i, issue in enumerate(v["issues"]):
        if issue["rule"] != "S-01" or issue["severity"] != "Warning" or issue["data"].get("lap") != "pairs":
            raise BuildError(f"{key}: the page words only S-01 at laps counted as pairs, and the core gave {issue}")
        N.add(f"rule:{key}", issue["rule"])
        for f in ("from", "to", "count", "clear", "minimum"):
            V.put(f"{key}.issue{i}.{f}", float(issue["data"][f]))


def same_except(v: dict, base: dict, changed: dict) -> None:
    """A change moves only the inputs it names, to the values given."""
    for name in ("stock", "lapPosition", "coupler", "zones"):
        want = changed.get(name, base["inputs"][name])
        if v["inputs"][name] != want:
            raise BuildError(f"a change's {name} is {v['inputs'][name]!r}, and should be {want!r}")


# ---- the drawing --------------------------------------------------------------------------------------------------

W, X0, X1 = 960, 66, 944
D0, D1 = -1500.0, 30500.0
ROW = 50


def X(mm: float) -> float:
    return X0 + (mm - D0) * (X1 - X0) / (D1 - D0)


def strip(V: Values, N: Names, key: str, v: dict, flagged: set[str], label: str,
          excess: tuple = (), warn: bool = True) -> str:
    """One pile's main bars, side on, top of the cage on the left: the zones, then each kind of bar line with its
    stock bars, laps shaded, the flagged bars in red; under them, the excess of a run, and where S-01 warns."""
    zones = v["inputs"]["zones"]
    lines = v["lines"]
    y_lines = 54
    bottom = y_lines + ROW * len(lines)
    y = bottom
    excess_y = y
    if excess:
        y += 30
    s01 = list(enumerate(v["issues"])) if warn else []
    s01_y = y
    if s01:
        y += 26
    out = [f'<svg viewBox="0 0 {W} {y + 6}" role="img" aria-label="{html.escape(label)}">']
    for i, z in enumerate(zones, 1):
        x1, x2 = X(z["from"]), X(z["to"])
        out.append(f'<rect class="zone" x="{x1:.1f}" y="26" width="{x2 - x1:.1f}" height="18"/>')
        bar, count = V.show(f"{key}.z{i}.bar", tag="tspan"), V.show(f"{key}.z{i}.count", tag="tspan")
        out.append(f'<text x="{(x1 + x2) / 2:.1f}" y="39" text-anchor="middle">T{bar} ×{count}</text>')
    bounds = [(zones[0]["from"], f"{key}.z1.from")] + [(z["to"], f"{key}.z{i}.to") for i, z in enumerate(zones, 1)]
    for mm, k in bounds:
        out.append(f'<line class="cut" x1="{X(mm):.1f}" y1="21" x2="{X(mm):.1f}" y2="{bottom:.1f}"/>')
        out.append(f'<text class="small" x="{X(mm):.1f}" y="17" text-anchor="middle">{V.show(k, tag="tspan")}</text>')
    for i, issue in s01:
        f, t = float(issue["data"]["from"]), float(issue["data"]["to"])
        out.append(f'<rect class="s01" x="{X(f):.1f}" y="{y_lines - 2}" width="{X(t) - X(f):.1f}" '
                   f'height="{bottom - y_lines:.1f}"/>')
    for li, line in enumerate(lines):
        top = y_lines + ROW * li
        out.append(f'<text x="6" y="{top + 30}">×{V.show(f"{key}.line{li}.count", tag="tspan")}</text>')
        bars = line["bars"]
        placed: list[tuple[int, float, float]] = []
        subs = []
        for b in bars:
            k = 0
            while any(s == k and b["from"] < t - TOL and f < b["to"] - TOL for s, f, t in placed):
                k += 1
            placed.append((k, b["from"], b["to"]))
            subs.append(k)
        for i in range(len(bars)):
            for j in range(i + 1, len(bars)):
                f, t = max(bars[i]["from"], bars[j]["from"]), min(bars[i]["to"], bars[j]["to"])
                if t - f > TOL:
                    out.append(f'<rect class="lapzone" x="{X(f):.1f}" y="{top + 13}" width="{X(t) - X(f):.1f}" '
                               f'height="{10 + 9 * max(subs)}"/>')
        for b, k in zip(bars, subs):
            cls = "bar flag" if b["mark"] in flagged else "bar"
            out.append(f'<rect class="{cls}" x="{X(b["from"]):.1f}" y="{top + 15 + 9 * k}" '
                       f'width="{X(b["to"]) - X(b["from"]):.1f}" height="6"/>')
            mark = N.show(f"mark:{key}", b["mark"], tag="tspan")
            length = V.show(f"{key}.{b['mark']}.length", tag="tspan")
            cx = (X(b["from"]) + X(b["to"])) / 2
            out.append(f'<text x="{cx:.1f}" y="{top + 10}" text-anchor="middle">{mark} {length}</text>')
        for (a, ka), (c, kc) in zip(zip(bars, subs), list(zip(bars, subs))[1:]):
            if a["bar"] != c["bar"] and abs(c["from"] - a["to"]) < TOL:
                out.append(f'<circle class="coupler" cx="{X(a["to"]):.1f}" cy="{top + 18 + 4.5 * (ka + kc):.1f}" '
                           'r="4"/>')
    for f, t, k in excess:
        yy = excess_y + 6
        out.append(f'<line class="dim" x1="{X(f):.1f}" y1="{yy}" x2="{X(t):.1f}" y2="{yy}"/>')
        for mm in (f, t):
            out.append(f'<line class="dim" x1="{X(mm):.1f}" y1="{yy - 4}" x2="{X(mm):.1f}" y2="{yy + 4}"/>')
        out.append(f'<text class="measure" x="{(X(f) + X(t)) / 2:.1f}" y="{yy + 18}" text-anchor="middle">'
                   f'{V.show(k, tag="tspan", sign=True)} over the stock</text>')
    for i, issue in s01:
        f, t = float(issue["data"]["from"]), float(issue["data"]["to"])
        rule = N.show(f"rule:{key}", issue["rule"], tag="tspan")
        clear = V.show(f"{key}.issue{i}.clear", 1, tag="tspan")
        out.append(f'<text class="measure" x="{(X(f) + X(t)) / 2:.1f}" y="{s01_y + 18}" text-anchor="middle">'
                   f'{rule}: {clear} mm clear</text>')
    out.append("</svg>")
    return "".join(out)


# Revision 2: the pile standing, so that piles side by side compare at one scale.
PW = 300                 # a standing pile's width, in its own units
PX = 0.018               # units a mm, the same for every standing pile
TOP = 30                 # where D0 sits
COLS = (86, 192)         # the x of each kind of bar line
STEP = 6                 # how far a bar beside another moves over


def Yd(mm: float) -> float:
    return TOP + (mm - D0) * PX


def sub_rows(bars: list[dict]) -> list[int]:
    """Each bar's place on its line: a bar that overlaps one already placed moves over, as in strip()."""
    placed: list[tuple[int, float, float]] = []
    subs = []
    for b in bars:
        k = 0
        while any(s == k and b["from"] < t - TOL and f < b["to"] - TOL for s, f, t in placed):
            k += 1
        placed.append((k, b["from"], b["to"]))
        subs.append(k)
    return subs


def standing(V: Values, N: Names, key: str, v: dict, flagged: set[str], label: str) -> str:
    """One pile's main bars standing, the cut-off at 0, each kind of bar line a column: the zones on the left with
    their bounds, each bar with its mark and length, a run's last bar with its lap under, laps shaded, the flagged
    bars in red, couplers as circles, and where S-01 warns."""
    zones, lines = v["inputs"]["zones"], v["lines"]
    if len(lines) > len(COLS):
        raise BuildError(f"{key}: {len(lines)} kinds of bar line, and a standing pile has room for {len(COLS)}")
    laps = last_bars(v)
    out = [f'<svg class="pile" viewBox="0 0 {PW} {Yd(D1) + 6:.0f}" role="img" aria-label="{html.escape(label)}">']
    for i, z in enumerate(zones, 1):
        y1, y2 = Yd(z["from"]), Yd(z["to"])
        out.append(f'<rect class="zone" x="60" y="{y1:.1f}" width="12" height="{y2 - y1:.1f}"/>')
        bar, count = V.show(f"{key}.z{i}.bar", tag="tspan"), V.show(f"{key}.z{i}.count", tag="tspan")
        out.append(f'<text x="54" y="{(y1 + y2) / 2 + 4:.1f}" text-anchor="end">T{bar} ×{count}</text>')
    bounds = [(zones[0]["from"], f"{key}.z1.from")] + [(z["to"], f"{key}.z{i}.to") for i, z in enumerate(zones, 1)]
    for mm, k in bounds:
        y = Yd(mm)
        out.append(f'<line class="cut" x1="76" y1="{y:.1f}" x2="{PW - 4}" y2="{y:.1f}"/>')
        out.append(f'<text class="small" x="54" y="{y + 4:.1f}" text-anchor="end">{V.show(k, tag="tspan")}</text>')
    for issue in v["issues"]:
        f, t = float(issue["data"]["from"]), float(issue["data"]["to"])
        out.append(f'<rect class="s01" x="80" y="{Yd(f):.1f}" width="{PW - 84}" height="{Yd(t) - Yd(f):.1f}"/>')
    for li, line in enumerate(lines):
        x0, bars = COLS[li], line["bars"]
        subs = sub_rows(bars)
        wide = STEP * max(subs) + 4
        out.append(f'<text x="{x0 - 3}" y="20">×{V.show(f"{key}.line{li}.count", tag="tspan")}</text>')
        for i in range(len(bars)):
            for j in range(i + 1, len(bars)):
                f, t = max(bars[i]["from"], bars[j]["from"]), min(bars[i]["to"], bars[j]["to"])
                if t - f > TOL:
                    out.append(f'<rect class="lapzone" x="{x0 - 3}" y="{Yd(f):.1f}" width="{wide + 6}" '
                               f'height="{Yd(t) - Yd(f):.1f}"/>')
        for b, k in zip(bars, subs):
            m = b["mark"]
            red = m in flagged
            out.append(f'<rect class="bar{" flag" if red else ""}" x="{x0 + STEP * k}" y="{Yd(b["from"]):.1f}" '
                       f'width="4" height="{Yd(b["to"]) - Yd(b["from"]):.1f}"/>')
            mid, x = (Yd(b["from"]) + Yd(b["to"])) / 2, x0 + wide + 4
            cls = ' class="measure"' if red else ""
            words = f'{N.show(f"mark:{key}", m, tag="tspan")} {V.show(f"{key}.{m}.length", tag="tspan")}'
            if m in laps:
                lap = V.show(f"{key}.{m}.lap", tag="tspan")
                out.append(f'<text{cls} x="{x}" y="{mid - 5:.1f}">{words}</text>')
                out.append(f'<text{cls} x="{x}" y="{mid + 12:.1f}">{lap} lap</text>')
            else:
                out.append(f'<text{cls} x="{x}" y="{mid + 4:.1f}">{words}</text>')
        for (a, ka), (c, kc) in zip(zip(bars, subs), list(zip(bars, subs))[1:]):
            if a["bar"] != c["bar"] and abs(c["from"] - a["to"]) < TOL:
                out.append(f'<circle class="coupler" cx="{x0 + STEP * ka + 2}" cy="{Yd(a["to"]):.1f}" r="4"/>')
    out.append("</svg>")
    return "".join(out)


# ---- the words ----------------------------------------------------------------------------------------------------

def bar_list(V: Values, N: Names, key: str, v: dict) -> str:
    parts = []
    for b in longitudinal(v):
        m = b["mark"]
        parts.append(f'{N.show(f"mark:{key}", m)} T{V.show(f"{key}.{m}.bar")} {V.show(f"{key}.{m}.length")} '
                     f'×{V.show(f"{key}.{m}.perPile")}')
    return " · ".join(parts)


def warnings_of(V: Values, N: Names, key: str, v: dict) -> str:
    if not v["issues"]:
        return "<p>The core gives no warning.</p>"
    out = []
    for i, issue in enumerate(v["issues"]):
        k = f"{key}.issue{i}"
        out.append(f'<p class="warning" data-issue="{key}:{i}">{N.show(f"rule:{key}", issue["rule"])} Warning: from '
                   f'{V.show(k + ".from")} to {V.show(k + ".to")}, the {V.show(k + ".count")} bar lines, each '
                   f"line's lapped bars counted as one bar, have {V.show(k + '.clear', 1)} mm clear, under the "
                   f"minimum of {V.show(k + '.minimum')} mm.</p>")
    return "".join(out)


def last_bar_line(V: Values, N: Names, key: str, v: dict) -> str:
    found = last_bars(v)
    if not found:
        return "<p>Every run is one stock bar.</p>"
    half = flags_half_lap(v)
    parts = []
    for m in found:
        tail = " (half or more)" if m in half else ""
        parts.append(f'{N.show(f"mark:{key}", m)} {V.show(f"{key}.{m}.length")}, {V.show(f"{key}.{m}.lap")} of it '
                     f"lap{tail}")
    return "<p>A run's last bar: " + "; ".join(parts) + ".</p>"


def same_bars(v: dict) -> list[list[str]]:
    """Marks that are one bar: the same size and length (every main bar is straight)."""
    seen: dict[tuple, list[str]] = {}
    for b in longitudinal(v):
        seen.setdefault((b["bar"], b["length"]), []).append(b["mark"])
    return [marks for marks in seen.values() if len(marks) > 1]


def same_bar_note(V: Values, N: Names, key: str, v: dict) -> str:
    out = []
    for marks in same_bars(v):
        names = " and ".join(N.show(f"mark:{key}", m) for m in marks)
        out.append(f'<p>{names} are the same bar, T{V.show(f"{key}.{marks[0]}.bar")} '
                   f'{V.show(f"{key}.{marks[0]}.length")}, each under its own mark: the core marks each run '
                   'group apart <cite>(#1459)</cite>.</p>')
    return "".join(out)


SESSIONS_OWN = "The session's own: no source settles it."


@dataclass
class Option:
    question: str
    letter: str
    title: str
    outcome: str
    drawing: str = ""
    recommended: bool = False
    reason: str = ""
    source: str = ""


def plain(fragment: str) -> str:
    fragment = re.sub(r'<span class="sev"[^>]*>.*?</span>', "", fragment)   # a message's icon is not words
    fragment = re.sub(r'<p class="cell">(.*?)</p>', r" \1. ", fragment)      # nor is the cell line a heading
    fragment = re.sub(r"</(p|li|div|h[1-6])>", " ", fragment)     # a block ends with a space
    return re.sub(r"\s+", " ", html.unescape(re.sub(r"<[^>]*>", "", fragment))).strip()


def check_options(options: list[Option]) -> None:
    ids = [o.question + o.letter for o in options]
    if len(set(ids)) != len(ids):
        raise BuildError(f"each option needs an id of its own: {ids}")
    for q in dict.fromkeys(o.question for o in options):
        mine = [o for o in options if o.question == q]
        if sum(o.recommended for o in mine) != 1 or not mine[0].recommended:
            raise BuildError(f"question {q}: exactly one option is recommended, and it comes first")
        if not plain(mine[0].reason):
            raise BuildError(f"question {q}: the recommended option carries its reason")
    for o in options:
        own = o.question + o.letter
        for part in (o.title, o.outcome, o.drawing, o.reason, o.source):
            for key in re.findall(r'data-key="([^"]*)"', part):
                owner = key.partition(".")[0]
                if owner in ids and owner != own:
                    raise BuildError(f"option {own} shows {key}, which is option {owner}'s")
        if f'data-key="{own}.' not in o.outcome:
            raise BuildError(f"option {own} does not say with a number of its own what the output becomes")


def card(o: Option) -> str:
    badge = '<p class="badge">Recommended</p>' if o.recommended else ""
    why = ""
    if o.recommended:
        source = f"<cite>{o.source or SESSIONS_OWN}</cite>"
        why = f'<p class="why">{o.reason} {source}</p>'
    figure = f"<figure>{o.drawing}</figure>" if o.drawing else ""
    cls = "option recommended" if o.recommended else "option"
    return (f'<article class="{cls}" id="q{o.question}-{o.letter}">{badge}<h3>{o.letter} · {o.title}</h3>'
            f'{figure}<div class="outcome">{o.outcome}</div>{why}</article>')


def for_the_question(questions: list[tuple[str, str]], options: list[Option]) -> list[dict]:
    asked = []
    for q, title in questions:
        mine = [o for o in options if o.question == q]
        asked.append({"question": f"Question {q}: {plain(title)}", "options": [
            {"label": f"{o.letter} · {plain(o.title)}" + (" (Recommended)" if o.recommended else ""),
             "description": plain(o.outcome) + (f" {plain(o.reason)} {plain(o.source) or SESSIONS_OWN}" if o.recommended else "")
             + f" Section Question {q} · {o.letter} of the page."}
            for o in mine]})
    return asked


# ---- the page -----------------------------------------------------------------------------------------------------

CHANGES = ("zone1", "stock12500", "zone2", "stock13200", "zones", "lowerUp", "coupler")
# Every revision stays beside the page (the owner's rule of 2026-12-21): revision 1 as it was published, rev-1.html.
REVISIONS = ('<nav class="revs" aria-label="Revisions"><cite>Revision 2 · 2026-12-22 · question 2 in detail</cite>'
             '<a href="rev-1.html"><cite>Revision 1 · the page as first asked</cite></a></nav>')


def build(dump: dict) -> tuple:
    V, N = Values(), Names()
    variants = dump["variants"]
    base = variants["base"]
    proj = dump["project"]
    for f in ("diameter", "cage", "projection", "minClear", "lapLarge", "largeBarFrom"):
        V.put(f"in.{f}", proj[f])
    base_kg = base["kgPerPile"]
    for key, v in variants.items():
        put_variant(V, N, key, v, base_kg)
    issues = {f"{key}:{i}" for key, v in variants.items() for i in range(len(v["issues"]))}
    Z1, Z2 = '<code class="id">zone 1</code>', '<code class="id">zone 2</code>'
    RULE = N.show("rule:base", "S-01")

    # Why: the two runs, as the core laid them on a line.
    cont = last_bars(base)
    if set(cont) != {"p-02", "p-04"}:
        raise BuildError(f"the owner's pile's last bars are {sorted(cont)}, not p-02 and p-04")
    stock = base["inputs"]["stock"]
    z = base["inputs"]["zones"]
    why = {}
    for name, mark, zi in (("t25", "p-02", 0), ("t20", "p-04", 1)):
        d = cont[mark]
        run = d["run"]
        length = run[-1]["to"] - run[0]["from"]
        why[name] = {"run": length, "zone": z[zi]["to"] - z[zi]["from"], "past": run[-1]["to"] - z[zi]["to"],
                     "excess": length - stock, "from": run[0]["from"], "to": run[-1]["to"]}
        if abs(why[name]["excess"] - ((d["bar"]["to"] - d["bar"]["from"]) - d["lap"])) > TOL:
            raise BuildError(f"{mark}: the run's excess is not its new length")
        if abs(why[name]["past"] - proj["lapLarge"] * z[zi]["bar"]) > TOL:
            raise BuildError(f"{mark}: the run's lap past its zone is not {proj['lapLarge']} bars")
        for f, value in why[name].items():
            V.put(f"why.{name}.{f}", value)
    cap = 0 - why["t25"]["from"]
    if abs(cap - proj["projection"] * z[0]["bar"]) > TOL:
        raise BuildError("the T25 run does not start one projection above the cut-off")
    V.put("why.t25.cap", cap)
    three = flags_lap_on_lap(base)
    if set(three) != {"p-02"}:
        raise BuildError(f"three bars stand on a line beside {sorted(three)}, not p-02 alone")
    f3, t3, third = three["p-02"]
    V.put("why.three.from", f3)
    V.put("why.three.to", t3)
    if base["issues"][0]["data"]["minimum"] != str(int(proj["minClear"])) and \
            float(base["issues"][0]["data"]["minimum"]) != proj["minClear"]:
        raise BuildError("S-01's minimum is not the project's")

    # The changes: each typed input must follow from the owner's numbers.
    zone1, zone2 = variants["zone1"]["inputs"]["zones"], variants["zone2"]["inputs"]["zones"]
    if zone1[0]["to"] != z[0]["to"] - why["t25"]["excess"] or zone1[1]["from"] != zone1[0]["to"]:
        raise BuildError("change a does not end zone 1 higher by the T25 run's excess")
    if zone2[1]["to"] != z[1]["to"] - why["t20"]["excess"] or zone2[2]["from"] != zone2[1]["to"]:
        raise BuildError("change c does not end zone 2 higher by the T20 run's excess")
    a_last = last_bars(variants["zone1"])
    a_t20 = next(d for d in a_last.values() if d["bar"]["bar"] == z[1]["bar"])
    a_excess = (a_t20["bar"]["to"] - a_t20["bar"]["from"]) - a_t20["lap"]
    zz = variants["zones"]["inputs"]["zones"]
    if zz[0]["to"] != zone1[0]["to"] or zz[1]["to"] != z[1]["to"] - a_excess:
        raise BuildError("change e does not end zone 2 higher by the T20 run's excess after change a")
    same_except(variants["zone1"], base, {"zones": zone1})
    same_except(variants["zone2"], base, {"zones": zone2})
    same_except(variants["zones"], base, {"zones": zz})
    same_except(variants["stock12500"], base, {"stock": why["t25"]["run"]})
    same_except(variants["stock13200"], base, {"stock": why["t20"]["run"]})
    same_except(variants["lowerUp"], base, {"lapPosition": "LowerBarsRunUp"})
    same_except(variants["coupler"], base, {"coupler": True})
    V.put("zone1.shift", base["inputs"]["zones"][0]["to"] - zone1[0]["to"])
    V.put("zone2.shift", base["inputs"]["zones"][1]["to"] - zone2[1]["to"])
    V.put("zones.shift2", base["inputs"]["zones"][1]["to"] - zz[1]["to"])
    V.put("coupler.couplers", couplers(variants["coupler"]))
    doubled = {key for key, v in variants.items() if same_bars(v)}
    if doubled != {"lowerUp", "coupler"}:
        raise BuildError(f"one bar under two marks in {sorted(doubled)}, and #1459 names changes f and g")
    for key in variants:
        if key != "coupler" and couplers(variants[key]):
            raise BuildError(f"{key} joins two sizes end to end, and only change g has couplers")

    def s(key: str, digits: int = 0, sign: bool = False) -> str:
        return V.show(key, digits, sign=sign)

    def mk(key: str, mark: str) -> str:
        return N.show(f"mark:{key}", mark)

    excess = ((why["t25"]["from"] + stock, why["t25"]["to"], "why.t25.excess"),
              (why["t20"]["from"] + stock, why["t20"]["to"], "why.t20.excess"))
    title = f'RebarX: why {mk("base", "p-02")} and {mk("base", "p-04")}, and what RebarX should tell the user'
    lead = (
        f'<p class="lead">Your example of <time>2026-12-22</time>: one pile type, Ø{s("in.diameter")}, cage '
        f'{s("in.cage")}; zones T{s("base.z1.bar")} ×{s("base.z1.count")} to {s("base.z1.to")}, '
        f'T{s("base.z2.bar")} ×{s("base.z2.count")} to {s("base.z2.to")}, T{s("base.z3.bar")} ×{s("base.z3.count")} '
        f'to {s("base.z3.to")}; stock bars of {s("base.stock")}; the laps blank, so {s("in.lapLarge")}Ø from T{s("in.largeBarFrom")} up '
        f'<cite>(ACI 318-19, #1368)</cite>; the projection {s("in.projection")}Ø. All lengths are in mm. You asked: '
        f'<q lang="ar" dir="rtl">{OWNER_ASKED}</q></p>'
        f'<p class="lead">This page shows why the core cut those two bars, what seven changes give, what the sources '
        f'already settle, and two questions for the message RebarX will show. <code class="id">Question 1</code> is '
        f'answered. <code class="id">Question 2</code> is drawn <a href="#q2-detail">in detail</a> before it is asked '
        f'again. Every number is RebarX\'s core\'s '
        f'(<code>main 4977fb49</code>), run on your inputs; change g runs on the core with a one-line probe, as the '
        f'core has no coupler. The record is <cite>#1447</cite>.</p>')

    flagged = flags_half_lap(base)
    body = []
    body.append(
        '<section id="why"><h2>Why the core cut them</h2>'
        f'<figure>{strip(V, N, "base", base, flagged, "your pile", excess)}</figure>'
        f'<p>{bar_list(V, N, "base", base)}. {s("base.kg", 1)} kg a pile, all bars.</p>'
        "<ul>"
        "<li>The core cuts each run of bars from the top: whole stock bars, each lapped by the next, and the last bar is "
        "what is left plus one lap <cite>(Results.cs:148, BarCutting.Cut)</cite>.</li>"
        f'<li>The T{s("base.z1.bar")} run is {s("why.t25.run")}: {s("why.t25.cap")} into the cap, {Z1}\'s '
        f'{s("why.t25.zone")}, and {s("why.t25.past")} past its end to lap the T{s("base.z2.bar")}. That is '
        f'{s("why.t25.excess")} more than one stock bar of {s("base.stock")}, so each line gets {mk("base", "p-01")} '
        f'and {mk("base", "p-02")}, {s("base.p-02.length")} long, of which {s("base.p-02.lap")} laps '
        f'{mk("base", "p-01")}.</li>'
        f'<li>The T{s("base.z2.bar")} run is {s("why.t20.run")}: {Z2}\'s {s("why.t20.zone")} and '
        f'{s("why.t20.past")} past its end, to lap the T{s("base.z3.bar")} on {s("base.line1.count")} lines and to '
        f'anchor the {s("base.line0.count")} lines that stop. That is {s("why.t20.excess")} more than one stock bar, '
        f'so each line gets {mk("base", "p-03")} and {mk("base", "p-04")}, {s("base.p-04.length")} long, of which '
        f'{s("base.p-04.lap")} laps {mk("base", "p-03")}.</li>'
        f'<li>From {s("why.three.from")} to {s("why.three.to")}, {mk("base", "p-01")}, {mk("base", "p-02")} and '
        f'{mk("base", "p-03")} stand on one line: that is where the core\'s {RULE} comes from.</li>'
        "</ul>"
        f'{warnings_of(V, N, "base", base)}'
        '<p class="why">So nothing is computed wrong: the rules give these bars, and the laps they carry are needed. '
        "But a bar that is mostly lap is a poor way to add half a metre or a metre, no message tells the user why it "
        f"is there, and the lap on a lap is what brings {RULE}.</p></section>")

    legend = ('<p><span class="swatch" style="background:var(--steel)"></span>a stock bar '
              '<span class="swatch" style="background:var(--measure)"></span>a last bar half or more lap '
              '<span class="swatch" style="background:var(--steel);opacity:.25"></span>a lap '
              f'<span class="swatch" style="background:var(--measure);opacity:.35"></span>where {RULE} warns. The top '
              "of the cage is on the left; each row is one kind of bar line, with how many there are.</p>")
    heads = {
        "zone1": (f'a · End {Z1} at {s("zone1.z1.to")}, {s("zone1.shift")} higher', "the designer's call"),
        "stock12500": (f'b · Stock bars of {s("stock12500.stock")}', "the supplier's call"),
        "zone2": (f'c · End {Z2} at {s("zone2.z2.to")}, {s("zone2.shift")} higher', "the designer's call"),
        "stock13200": (f'd · Stock bars of {s("stock13200.stock")}', "the supplier's call"),
        "zones": (f'e · End {Z1} at {s("zones.z1.to")} and {Z2} at {s("zones.z2.to")}, {s("zones.shift2")} '
                  "higher", f"the designer's call: a then c, as the T{s('base.z2.bar')} run grows"),
        "lowerUp": ("f · Lower bars run up", "a setting, for every pile type"),
        "coupler": ("g · A coupler where the size changes", "not in the core: a one-line probe drops the size "
                    "change's lap"),
    }
    blocks = []
    for key in CHANGES:
        v = variants[key]
        head, who = heads[key]
        extra = ""
        if key == "coupler":
            extra = (f' And {s("coupler.couplers")} couplers a pile, the circles, which the schedule does not count: the core has '
                     "no coupler yet.")
        blocks.append(
            f'<div class="change" id="change-{key}"><h3>{head} <cite>({who})</cite></h3>'
            f'<figure>{strip(V, N, key, v, flags_half_lap(v), head.partition(" · ")[0] + " " + key)}</figure>'
            f'<p class="outcome">{bar_list(V, N, key, v)}. {s(key + ".kg", 1)} kg a pile, all bars: '
            f'{s(key + ".dkg", 1)} kg against yours.{extra}</p>'
            f'{last_bar_line(V, N, key, v)}{same_bar_note(V, N, key, v)}{warnings_of(V, N, key, v)}</div>')
    body.append('<section id="changes"><h2>What each change gives</h2>' + legend + "".join(blocks) + "</section>")

    # Settled by the sources: shown, not asked.
    eq_each = (why["t25"]["run"] + cont["p-02"]["lap"]) / 2
    V.put("eq.each", eq_each)
    V.put("eq.left", stock - eq_each)
    V.put("eq.lapFrom", why["t25"]["to"] - eq_each)
    V.put("eq.lapTo", why["t25"]["from"] + eq_each)
    N.add("rule:proposed", "K-04")
    N.add("mark:zone1", "p-03")
    settled = (
        '<section id="settled"><h2>Settled by the sources, not asked</h2><ul>'
        f'<li>The message is an Info. Nothing here breaks a code, and the core\'s Info is "information to act on" '
        f"<cite>(Issues.cs:15)</cite>. Where the short bar crowds the bars, {RULE} already warns.</li>"
        f'<li>Its rule id is {N.show("rule:proposed", "K-04")}, after the three cutting rules '
        "<cite>(Issues.cs:181-193, K-01 to K-03)</cite>. Like every rule, it points at its cells: the zone's To "
        "and Settings' Stock <cite>(Issue.Cells)</cite>.</li>"
        f'<li>Equal bars are not offered: both bars would be cut to fit, off the stock length, which your ruling '
        'rules out: '
        f'<q lang="ar" dir="rtl">{RULING_1222}</q> <cite>(#1222 -7906274309, 2026-12-21)</cite>. Here the '
        f'T{s("base.z1.bar")} run would be two bars of {s("eq.each")}, each leaving {s("eq.left")} of a stock bar, '
        f'with their lap at {s("eq.lapFrom")} to {s("eq.lapTo")}, in the middle of the zone instead of beside its '
        "end.</li>"
        f'<li>The stock lap already sits at the lowest part of each run, beside the size change, where the zones '
        'step the steel down because the demand drops: '
        f'{mk("base", "p-01")} and {mk("base", "p-02")} lap from {s("base.p-02.from")} to {s("base.p-01.to")}, with '
        f'the change at {s("base.z1.to")}; {mk("base", "p-03")} and {mk("base", "p-04")} from {s("base.p-04.from")} '
        f'to {s("base.p-03.to")}, with the change at {s("base.z2.to")}. The core cuts whole bars from the top, so '
        '"moving the lap to a lower-stress zone" is already what it does.</li>'
        f'<li>A setting is not suggested: it changes every pile type. Here "Lower bars run up" removes '
        f'{mk("base", "p-02")}, and gives the T{s("base.z2.bar")} two last bars of {s("lowerUp.p-03.length")} and '
        f'{s("lowerUp.p-05.length")} (change f).</li>'
        "</ul></section>")
    body.append(settled)

    # Question 1: when the message appears.
    options: list[Option] = []
    lap_on_lap = flags_lap_on_lap(base)
    every = flags_every_joint(base)
    for k, value in (("1A.p02.length", "base.p-02.length"), ("1A.p02.lap", "base.p-02.lap"),
                     ("1A.p04.length", "base.p-04.length"), ("1A.p04.lap", "base.p-04.lap")):
        V.put(k, V.get(value))
    V.put("1A.after.length", a_t20["bar"]["to"] - a_t20["bar"]["from"])
    V.put("1A.after.lap", a_t20["lap"])
    options.append(Option(
        "1", "A", "When half or more of a run's last bar is lap",
        f'Here it speaks on {mk("base", "p-02")} ({s("1A.p02.lap")} of its {s("1A.p02.length")} is lap) and '
        f'{mk("base", "p-04")} ({s("1A.p04.lap")} of its {s("1A.p04.length")}). After change a, the '
        f'T{s("base.z2.bar")}\'s last bar is {s("1A.after.length")} with {s("1A.after.lap")} of lap, and gets no '
        "message.",
        strip(V, N, "base", base, flags_half_lap(base), "question 1 A", warn=False), True,
        f"These are the bars that exist mostly to lap, the two you asked about, and moving one zone end by no more "
        f'than a lap removes each ({s("why.t25.excess")} and {s("why.t20.excess")} here). A last bar that is mostly '
        "new length is a real bar."))
    V.put("1B.three.from", lap_on_lap["p-02"][0])
    V.put("1B.three.to", lap_on_lap["p-02"][1])
    V.put("1B.clear", float(base["issues"][0]["data"]["clear"]))
    V.put("1B.p04.length", V.get("base.p-04.length"))
    options.append(Option(
        "1", "B", "Only when the last bar laps two bars at once",
        f'Here it speaks on {mk("base", "p-02")} only: from {s("1B.three.from")} to {s("1B.three.to")} it stands '
        f'beside {mk("base", "p-01")} and {mk("base", third["mark"])}, where {RULE} already warns at {s("1B.clear", 1)} '
        f'mm clear. {mk("base", "p-04")} ({s("1B.p04.length")}) gets no message.',
        strip(V, N, "base", base, set(lap_on_lap), "question 1 B", warn=False)))
    V.put("1C.runs", len({(run[0]["bar"], run[0]["from"], run[-1]["to"]) for line in base["lines"]
                          for run in runs_of(line) if len(run) > 1}))
    V.put("1C.bars", sum(b["perPile"] for b in longitudinal(base) if b["mark"] in every))
    options.append(Option(
        "1", "C", "Whenever a run takes more than one stock bar",
        f'Here it speaks on both runs: {mk("base", "p-01")} with {mk("base", "p-02")}, and '
        f'{mk("base", "p-03")} with {mk("base", "p-04")}, {s("1C.bars")} bars a pile. On a pile with longer runs '
        "it speaks at every joint, even where the last bar is mostly new length.",
        strip(V, N, "base", base, every, "question 1 C", warn=False)))

    # Question 2 in detail (revision 2, the owner's «طلبت شرحح مفصل»): the three ways, each drawn before and after on
    # the owner's pile, with what each case's words claim checked first.
    N.add("rule:proposed", "K-05")
    N.add("rule:proposed", "K-06")
    K04, K05, K06 = (N.show("rule:proposed", r) for r in ("K-04", "K-05", "K-06"))
    Z3 = '<code class="id">zone 3</code>'
    t25, t20 = z[0]["bar"], z[1]["bar"]

    def last_of(key: str, bar: float) -> tuple[str, dict]:
        found = [(m, d) for m, d in last_bars(variants[key]).items() if d["bar"]["bar"] == bar]
        if len(found) != 1:
            raise BuildError(f"{key}: the T{bar:g} runs have {len(found)} last bars, and the page words one")
        return found[0]

    def run_length(d: dict) -> float:
        return d["run"][-1]["to"] - d["run"][0]["from"]

    def one_bar(key: str, bar: float) -> float:
        """The length of a size's bar, where every run of that size is one bar."""
        if any(d["bar"]["bar"] == bar for d in last_bars(variants[key]).values()):
            raise BuildError(f"{key}: a T{bar:g} run takes two bars, and the page says one")
        lengths = {b["to"] - b["from"] for line in variants[key]["lines"] for b in line["bars"] if b["bar"] == bar}
        if len(lengths) != 1:
            raise BuildError(f"{key}: the T{bar:g} bars are {sorted(lengths)} long, and the page words one length")
        return lengths.pop()

    if zone1[1]["to"] != z[1]["to"] or zone2[2]["to"] != z[2]["to"] or zone2[0] != z[0]:
        raise BuildError("a zone end moved, and the zone under it does not take up the length")
    if flags_half_lap(variants["zone1"]) or variants["zone1"]["issues"]:
        raise BuildError("change a leaves a last bar half lap, or a warning")
    am, ad = last_of("zone1", t20)
    if flags_every_joint(variants["zone1"]) != {b["mark"] for b in ad["run"]}:
        raise BuildError("after change a, C's notice does not speak on the T20 run alone")
    for key in ("zones", "stock13200"):
        if flags_every_joint(variants[key]) or variants[key]["issues"]:
            raise BuildError(f"{key}: a run still takes two bars, or a warning stands")
    bm, bd = last_of("stock12500", t20)
    if flags_half_lap(variants["stock12500"]) != {bm} or len(variants["stock12500"]["issues"]) != 1:
        raise BuildError("change b does not leave the T20's last bar half lap, with one S-01")
    gm, gd = last_of("coupler", t20)
    if flags_half_lap(variants["coupler"]) != {gm} or variants["coupler"]["issues"]:
        raise BuildError("change g does not leave the T20's last bar half lap alone")
    gl = next(i for i, line in enumerate(variants["coupler"]["lines"]) if line is gd["line"])
    V.put("d.a.t25", one_bar("zone1", t25))
    V.put("d.a.t20run", run_length(ad))
    V.put("d.b.t25", one_bar("stock12500", t25))
    V.put("d.b.t20run", run_length(bd))
    V.put("d.g.t25", one_bar("coupler", t25))
    V.put("d.g.t20run", run_length(gd))
    if V.get("d.b.t25") != why["t25"]["run"] or V.get("d.b.t20run") != why["t20"]["run"]:
        raise BuildError("change b's runs are not your pile's runs")

    def figure(case: str, key: str, head: str) -> str:
        v = variants[key]
        kg = f'{s(key + ".kg", 1)} kg a pile'
        if key != "base":
            kg += f', {s(key + ".dkg", 1, sign=True)}'
        warns = "".join(f'<p class="foot">{RULE}: {s(f"{key}.issue{i}.clear", 1)} mm clear, from '
                        f'{s(f"{key}.issue{i}.from")} to {s(f"{key}.issue{i}.to")}</p>'
                        for i in range(len(v["issues"]))) or f'<p class="foot">No {RULE}</p>'
        drawing = standing(V, N, key, v, flags_half_lap(v), f"{case}, {plain(head)}")
        return f'<figure><figcaption>{head}</figcaption>{drawing}<p class="foot">{kg}</p>{warns}</figure>'

    T25, T20 = f'T{s("base.z1.bar")}', f'T{s("base.z2.bar")}'
    before = "Before · yours"
    cases = [
        ("zone", "Move the zone end", "the designer's call", [
            ("base", before),
            ("zone1", f'After <b>a</b> · {Z1} Length {s("zone1.z1.len")}, {Z2} {s("zone1.z2.len")}'),
            ("zones", f'After <b>e</b> · Lengths {s("zones.z1.len")}, {s("zones.z2.len")}, {s("zones.z3.len")}'),
        ], [
            f'<b>a</b>: the {T25} run becomes {s("d.a.t25")}, one stock bar. {mk("base", "p-02")} goes, and so does '
            f"{RULE}.",
            f'The {T20} run grows to {s("d.a.t20run")}, so its last bar, {mk("zone1", am)}, is '
            f'{s(f"zone1.{am}.length")}, only {s(f"zone1.{am}.lap")} of it lap: no message, only the notice {K06}.',
            f'<b>e</b>: as a, and {Z2} ends {s("zones.shift2")} higher too. Both runs are one bar each: '
            f'{s("zones.dkg", 1)} kg a pile.',
            "Each move changes where the bar size changes, so it is the designer's call.",
        ]),
        ("stock", "A longer stock bar", "the supplier's call", [
            ("base", before),
            ("stock12500", f'After <b>b</b> · Stock length {s("stock12500.stock")}'),
            ("stock13200", f'After <b>d</b> · Stock length {s("stock13200.stock")}'),
        ], [
            f'<b>b</b>: the {T25} run, {s("d.b.t25")}, fits one bar. {mk("base", "p-02")} goes.',
            f'The {T20} run stays {s("d.b.t20run")}, so its last bar, {mk("stock12500", bm)}, is '
            f'{s(f"stock12500.{bm}.length")}, {s(f"stock12500.{bm}.lap")} of it lap: the message stays. {RULE} now warns '
            f'at {s("stock12500.issue0.clear", 1)} mm clear.',
            f'<b>d</b>: both runs fit one bar each. No message and no {RULE}: {s("stock13200.dkg", 1)} kg a pile.',
            "The design stays as it is. Only the bars bought change, so it is the supplier's call.",
        ]),
        ("coupler", "A coupler where the size changes", "not in RebarX yet", [
            ("base", before),
            ("coupler", "After <b>g</b> · couplers"),
        ], [
            f'<b>g</b>: a coupler joins a bar to the next size end to end, with no lap: {s("coupler.couplers")} '
            "a pile.",
            f'The {T25} run becomes {s("d.g.t25")}, one bar. {mk("base", "p-02")} goes, and so does {RULE}.',
            f'On the {s(f"coupler.line{gl}.count")} lines that stop, the {T20} still runs {s("d.g.t20run")}, so its '
            f'last bar, {mk("coupler", gm)}, stays {s(f"coupler.{gm}.length")}, {s(f"coupler.{gm}.lap")} of it lap. '
            "The message stays there.",
            f'{s("coupler.dkg", 1)} kg of bars a pile; the couplers are not counted. RebarX has no coupler yet: '
            "this is drawn with a one-line probe of its core.",
        ]),
    ]
    legend2 = ('<p><span class="swatch" style="background:var(--steel)"></span>a bar '
               '<span class="swatch" style="background:var(--measure)"></span>a last bar half or more lap, the '
               'message '
               '<span class="swatch" style="background:var(--steel);opacity:.25"></span>a lap '
               f'<span class="swatch" style="background:var(--measure);opacity:.35"></span>where {RULE} warns. '
               "Each pile stands with the cut-off at the top of the first zone, depths in mm. Each column is one kind "
               "of bar line, with how many there are. The circles are couplers.</p>")
    detail = [f'<section id="q2-detail"><h2><code class="id">Question 2</code> in detail: three ways to make it one '
              "bar</h2>"
              f'<p>The message on {mk("base", "p-02")} and {mk("base", "p-04")} will suggest how to cut each run as one '
              "bar. There are three ways. Each is drawn on your pile, before on the left and after on the right.</p>"
              + legend2]
    for cid, ctitle, who, piles, bullets in cases:
        detail.append(f'<div class="case" id="case-{cid}"><h3>{ctitle} <cite>({who})</cite></h3>'
                      f'<div class="piles">{"".join(figure(ctitle, k, h) for k, h in piles)}</div>'
                      "<ul>" + "".join(f"<li>{b}</li>" for b in bullets) + "</ul></div>")
    detail.append("</section>")

    # Question 2: what the message suggests, as the window would list it.
    for q in ("2A", "2B", "2C"):
        V.put(f"{q}.p02.z1", V.get("zone1.z1.len"))
        V.put(f"{q}.p02.z2", V.get("zone1.z2.len"))
        V.put(f"{q}.p02.kg", V.get("zone1.dkg"))
        V.put(f"{q}.p04.z2", V.get("zone2.z2.len"))
        V.put(f"{q}.p04.z3", V.get("zone2.z3.len"))
        V.put(f"{q}.p04.kg", V.get("zone2.dkg"))
    for q in ("2A", "2C"):
        V.put(f"{q}.p02.stock", V.get("stock12500.stock"))
        V.put(f"{q}.p02.stockkg", V.get("stock12500.dkg"))
        V.put(f"{q}.p04.stock", V.get("stock13200.stock"))
        V.put(f"{q}.p04.stockkg", V.get("stock13200.dkg"))
    V.put("2B.stock", V.get("base.stock"))
    V.put("2C.couplers", V.get("coupler.couplers"))
    V.put("2C.couplerkg", V.get("coupler.dkg"))

    def message(title: str, line: str, fix: str, cell: str) -> str:
        return (f'<div class="msg"><p class="row"><span class="sev" role="img" aria-label="Info">i</span>'
                f'<span class="title">{title}</span></p><p class="more">{line}</p><p class="more">{fix}</p>'
                f'<p class="cell">Goes to longitudinal {cell}, Length</p></div>')

    def messages(q: str, stock: bool, coupler: bool) -> str:
        fix02 = (f"To cut them as one bar, set longitudinal {Z1}'s Length to {s(q + '.p02.z1')} and {Z2}'s to "
                 f"{s(q + '.p02.z2')} ({s(q + '.p02.kg', 1)} kg a pile)")
        fix04 = (f"To cut them as one bar, set longitudinal {Z2}'s Length to {s(q + '.p04.z2')} and {Z3}'s to "
                 f"{s(q + '.p04.z3')} ({s(q + '.p04.kg', 1)} kg a pile)")
        if stock:
            fix02 += f", or set Stock length to {s(q + '.p02.stock')} or more ({s(q + '.p02.stockkg', 1)} kg a pile)"
            fix04 += f", or set Stock length to {s(q + '.p04.stock')} or more ({s(q + '.p04.stockkg', 1)} kg a pile)"
        fix02, fix04 = fix02 + ".", fix04 + "."
        if coupler:
            fix02 += (f" Or use couplers where the bar size changes ({s(q + '.couplers')} a pile, "
                      f"{s(q + '.couplerkg', 1)} kg of bars, couplers not counted).")
        return (message(f'Bar {mk("base", "p-02")} adds only {s("why.t25.excess")} mm: {s("base.p-02.lap")} of its '
                        f'{s("base.p-02.length")} mm is lap.',
                        f'The {T25} bars run {s("why.t25.run")} mm with {s("base.stock")} mm stock bars.', fix02, Z1)
                + message(f'Bar {mk("base", "p-04")} adds only {s("why.t20.excess")} mm: {s("base.p-04.lap")} of its '
                          f'{s("base.p-04.length")} mm is lap.',
                          f'The {T20} bars run {s("why.t20.run")} mm with {s("base.stock")} mm stock bars.', fix04, Z2))

    options.append(Option(
        "2", "A", "The zone end and the stock length",
        messages("2A", True, False) + "<p>Behind each number: changes a, b, c and d above. The kg are a pile's, all "
                                      "bars.</p>",
        recommended=True,
        reason="Each suggestion moves one input the user owns, and the core re-runs the schedule with it, so the "
               "message gives the steel it saves before anyone changes a cell. The zone end is the designer's call; "
               "the stock is the supplier's, and a longer stock still cuts whole bars, as your ruling asks.",
        source="Your request of 2026-12-22 and your ruling on #1222 (2026-12-21); the pair is the session's own."))
    options.append(Option(
        "2", "B", "The zone end only",
        messages("2B", False, False) + f'<p>The stock length is never suggested: {s("2B.stock")} stays fixed.</p>'))
    options.append(Option(
        "2", "C", "All three: the zone end, the stock length and couplers",
        messages("2C", True, True) + f'<p>RebarX needs a coupler input first: its core has none. {mk("base", "p-04")} '
        f'gets no coupler line, since a coupler leaves it on the {s(f"coupler.line{gl}.count")} lines that stop.</p>'))
    check_options(options)
    questions = [("1", "When does RebarX speak?"), ("2", "What does the message suggest?")]
    intro = {
        "1": f'<p class="answered">Answered on <time>2026-12-22</time>: A, with B and C as notices, «Build as proposed '
             f"(Rec.)». They are being built as {K04}, {K05} and {K06} <cite>(#1447)</cite>.</p>"
             "<p>In each drawing, red marks the bars the message speaks on.</p>",
        "2": f"<p>Each card holds {K04}'s two messages on your pile, word for word, as the window's Issues tab would "
             "list them: the icon, the title, the line under it, the suggestion, and the cell it goes to.</p>"
             "<p>The Issues tab is <cite>#1438</cite>, not built yet. Its plan shows the icon, the title and the cell, "
             "so the line and the suggestion need a place there too. Info marks no cell in the tables.</p>",
    }
    for q, qtitle in questions:
        if q == "2":
            body.append("".join(detail))
        cards = "".join(card(o) for o in options if o.question == q)
        body.append(f'<section id="question-{q}"><h2><code class="id">Question {q}</code> · {qtitle}</h2>'
                    f'{intro[q]}<div class="options">{cards}</div></section>')
    asked = for_the_question([qq for qq in questions if qq[0] == "2"], options)
    return title, lead, "".join(body), asked, V, N, issues


def write(dump_path: pathlib.Path, out: pathlib.Path, asked_out: pathlib.Path) -> tuple[int, int]:
    if out.suffix.lower() != ".html":
        raise BuildError(f"--out {out} is not an .html page")
    out.unlink(missing_ok=True)
    dump = json.loads(dump_path.read_text(encoding="utf-8"))
    title, lead, body, asked, V, N, issues = build(dump)
    page = TEMPLATE.read_text(encoding="utf-8")
    for name, text in {"LANG": "en", "DIR": "ltr", "PAGE_TITLE": html.escape(plain(title)), "TITLE": title,
                       "REVS": REVISIONS, "LEAD": lead, "BODY": body,
                       "LAYOUT_CHECK": LAYOUT_CHECK.read_text(encoding="utf-8").strip()}.items():
        if "{{" + name + "}}" not in page:
            raise BuildError(f"the template has no {{{{{name}}}}}")
        page = page.replace("{{" + name + "}}", text)
    left = sorted(set(re.findall(r"\{\{\w+\}\}", page)))
    if left:
        raise BuildError(f"the template still holds {left}")
    counted = check(page, V, N, issues)
    out.write_text(page, encoding="utf-8", newline="\n")
    asked_out.write_text(json.dumps(asked, ensure_ascii=False, indent=1) + "\n", encoding="utf-8", newline="\n")
    return counted


def main(argv: list[str] | None = None) -> int:
    for stream in (sys.stdout, sys.stderr):
        if hasattr(stream, "reconfigure"):
            stream.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--dump", type=pathlib.Path, required=True)
    parser.add_argument("--out", type=pathlib.Path, required=True)
    parser.add_argument("--question", type=pathlib.Path, default=HERE / "question.json")
    args = parser.parse_args(argv)
    try:
        numbers, names = write(args.dump, args.out, args.question)
    except BuildError as error:
        print(f"no page written: {error}", file=sys.stderr)
        return 1
    print(f"page written: {numbers} numbers and {names} names checked against the core")
    return 0


if __name__ == "__main__":
    sys.exit(main())

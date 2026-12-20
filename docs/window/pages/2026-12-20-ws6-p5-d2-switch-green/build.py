"""Build a page that puts one decision to the owner, drawn from the project's own model.

    python -I build.py --model <the model's .py file> --out index.html

A skeleton. A page starts as a copy of this folder, outside the repository; mbi-record
keeps the finished page. The part marked QUESTION is then rewritten for the decision at
hand, and the rest stays as it is. The standard library only.

Every number the page shows comes from the model through `Values`: `put` keeps a value
the model gave, or was given, and `show` writes it into an element that names it. Before
anything is written, `check` reads the finished page back and stops the build when a
number differs from its value at the digits shown, or when a number stands on the page
with nothing tying it to the model. A number typed into the page is the defect this
exists for, even when it happens to be right: nothing keeps it right when the model
changes. Text inside <cite>, <code> and <time> is a source, a name or a date, and is not
read for numbers.

Each option is measured in a Python process of its own, by `measure` in the QUESTION
part, so that no option reads another option's model. This file is that process too,
when it runs as `build.py --measure`.

On success it prints the question for the question tool, as JSON: the options in the
page's order, the recommended one first with its reason and its source, each with its
numbers and its section. A warning the model gives while the options are computed goes
on the page, in the model's words, and `check` stops the build when one is missing.
"""
from __future__ import annotations

import argparse
import contextlib
import html
import importlib.util
import json
import math
import os
import pathlib
import re
import subprocess
import sys
import tempfile
import types
import warnings
from dataclasses import dataclass
from html.parser import HTMLParser

HERE = pathlib.Path(__file__).resolve().parent
TEMPLATE = HERE / "page.html"
LAYOUT_CHECK = HERE / "overlap.js"


class BuildError(Exception):
    """Why the page was not written."""


# ---- the model ---------------------------------------------------------------------------
#
# Each option is measured in a Python process of its own: `computed` starts it, and
# `_measure` runs in it. In one process, two variants of a model share every module they
# import, and what one sets the other reads: through a helper that imports the model when
# it is called, a package's attribute, or a module outside the model's folder. A process
# of its own shares nothing, whatever the model's shape.

def load(path: pathlib.Path, edits: list[tuple[str, str]] = ()) -> types.ModuleType:
    """The project's model, imported from its file under its own name, with `edits` made
    in memory for an option the model does not hold yet; its file is never written. It is
    registered before it runs, as Python's own import does: a model's dataclasses look
    their module up there, and fail without it.

    Each edit replaces one whole line, which must stand in the model exactly once. An edit
    that matched nothing would patch nothing, and one that matched inside another name
    would patch that name; either way the page would draw another model under the
    option's name."""
    path = pathlib.Path(path).resolve()
    if str(path.parent) not in sys.path:
        sys.path.insert(0, str(path.parent))   # the model's own imports of its neighbours
    source = path.read_text(encoding="utf-8")
    for old, new in edits:
        line = re.compile(r"(?m)^([ \t]*)" + re.escape(old.strip()) + r"[ \t]*$")
        count = len(line.findall(source))
        if count != 1:
            raise BuildError(f"the patch {old!r} matches {count} whole lines in the model, "
                             f"not one")
        source = line.sub(lambda m: m.group(1) + new.strip(), source)
    spec = importlib.util.spec_from_file_location(path.stem, path)
    if spec is None:
        raise BuildError(f"cannot import a model from {path.name}")
    module = importlib.util.module_from_spec(spec)
    sys.modules[spec.name] = module
    exec(compile(source, f"{path} (patched)" if edits else str(path), "exec"), module.__dict__)
    return module


@contextlib.contextmanager
def heard_from_the_model():
    """The warnings given inside, as a list: what the model says about its numbers, every
    time it says it. What a library says about its own code is left out."""
    with warnings.catch_warnings(record=True) as said:
        warnings.simplefilter("always")
        for about_code in (DeprecationWarning, PendingDeprecationWarning, ImportWarning,
                           ResourceWarning):
            warnings.simplefilter("ignore", about_code)
        yield said


def computed(model: pathlib.Path, edits: list[tuple[str, str]], measure, *inputs) -> dict:
    """What `measure(m, *inputs)` returns for one option, where `m` is the model with
    `edits` made in memory, imported and measured in a Python process of its own. That
    process writes the numbers and the model's warnings to a file of its own, which nothing
    the model prints can reach. The warnings are given here again, so that they reach the
    page; what the model printed goes to stderr, as it printed it."""
    if globals().get(measure.__name__) is not measure:
        raise BuildError(f"{measure.__qualname__} is not defined at the top of build.py, "
                         f"where the process that measures an option looks for it")
    named = f"{measure.__name__}{tuple(inputs)!r} on the model{' as patched' if edits else ''}"
    with tempfile.TemporaryDirectory() as folder:
        answer = pathlib.Path(folder) / "answer.json"
        try:
            request = json.dumps({"model": str(pathlib.Path(model).resolve()),
                                  "edits": [list(edit) for edit in edits],
                                  "measure": measure.__name__, "inputs": list(inputs),
                                  "answer": str(answer)})
        except TypeError as error:
            raise BuildError(f"the inputs {inputs!r} cannot be sent to {measure.__name__}'s "
                             f"process: {error}") from None
        flags = ["-I"] if sys.flags.isolated else []
        run = subprocess.run(
            [sys.executable, *flags, "-B", str(pathlib.Path(__file__).resolve()), "--measure"],
            input=request, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
            text=True, encoding="utf-8", errors="replace")
        if run.returncode != 0:
            raise BuildError(f"{named} failed:\n{run.stdout.strip()}")
        sys.stderr.write(run.stdout)
        if not answer.exists():
            raise BuildError(f"{named} ended without its numbers")
        measured = json.loads(answer.read_text(encoding="utf-8"))
    for message in measured["warnings"]:
        warnings.warn(message, stacklevel=2)
    return measured["values"]


def _measure(request: str) -> int:
    """The process `computed` starts for one option: load the model, measure it, and write
    the numbers and the model's warnings, as JSON, to the file `computed` reads."""
    asked = json.loads(request)
    with heard_from_the_model() as said:
        model = load(asked["model"], [tuple(edit) for edit in asked["edits"]])
        values = globals()[asked["measure"]](model, *asked["inputs"])
    if not isinstance(values, dict):
        raise BuildError(f"{asked['measure']} returned {values!r}, not a dict of names and "
                         f"numbers")
    pathlib.Path(asked["answer"]).write_text(
        json.dumps({"values": values, "warnings": [str(w.message).strip() for w in said]}),
        encoding="utf-8")
    return 0


# ---- the numbers -------------------------------------------------------------------------

class Values:
    """Every number the page may show, by key, as the model gave it or was given it. A key
    that belongs to one option is named for it, `<letter>.<name>` (`A.gap`), and
    `check_options` reads the owner from it; a key that belongs to the whole question is
    named for what it is (`beam.width`)."""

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
            raise BuildError(f"{key} is drawn or written, and the model never gave it")
        return self._values[key]

    def show(self, key: str, digits: int = 0, tag: str = "span") -> str:
        """The value of `key` to `digits` places, in an element that names the key: a
        <span> in the page's text, a <tspan> inside an SVG <text>."""
        return f'<{tag} data-key="{key}">{self.get(key):,.{digits}f}</{tag}>'


NUMBER = re.compile(r"[-−]?\d[\d,]*(?:\.\d+)?")
NOT_READ = {"head", "script", "style", "cite", "code", "time"}


class _Numbers(HTMLParser):
    """Every number in the text of a finished page, with the key of the innermost element
    around it that names one."""

    def __init__(self) -> None:
        super().__init__(convert_charrefs=True)
        self.open: list[tuple[str, str | None, bool]] = []
        self.found: list[tuple[str | None, str]] = []
        self.warnings: list[str] = []      # the text of each element marked data-warning

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        self.open.append((tag, attrs.get("data-key"), "data-warning" in attrs))
        if "data-warning" in attrs:
            self.warnings.append("")

    def handle_endtag(self, tag):
        for i in range(len(self.open) - 1, -1, -1):
            if self.open[i][0] == tag:
                del self.open[i:]
                return

    def handle_data(self, data):
        if any(warning for _, _, warning in self.open):
            self.warnings[-1] += data          # the model's own words, checked as a whole
            return
        if any(tag in NOT_READ for tag, _, _ in self.open):
            return
        key = next((key for _, key, _ in reversed(self.open) if key), None)
        self.found += [(key, match.group()) for match in NUMBER.finditer(data)]


def check(page: str, values: Values, heard: list[str] | tuple[str, ...] = ()) -> int:
    """Stop the build unless every number on the page is a value the model gave, at the
    digits shown, and unless the page carries every warning the model gave (`heard`), and
    no other. Returns how many numbers it read."""
    reader = _Numbers()
    reader.feed(page)
    reader.close()
    wrong = []
    warned = [text.strip() for text in reader.warnings]
    wrong += [f"the page shows a warning the model never gave: {text!r}"
              for text in warned if text not in heard]
    wrong += [f"the model warned, and the page does not say so: {message!r}"
              for message in heard if message not in warned]
    for key, text in reader.found:
        if key is None:
            wrong.append(f"{text!r} stands on the page with nothing tying it to the model")
        elif key not in values:
            wrong.append(f"{text!r} names {key}, which the model never gave")
        else:
            shown = float(text.replace(",", "").replace("−", "-"))
            value = values.get(key)
            if abs(shown - value) > 0.5 * 10 ** -len(text.partition(".")[2]) + 1e-9 * max(1, abs(value)):
                wrong.append(f"{text!r} stands for {key}, and the model gives {value!r}")
    if not reader.found:
        wrong.append("the page shows no number, so nothing was checked")
    if wrong:
        raise BuildError("the page does not match the model:\n  " + "\n  ".join(wrong))
    return len(reader.found)


# ---- the options -------------------------------------------------------------------------

@dataclass
class Option:
    letter: str               # its section's id on the page, and what the question points at
    title: str                # what the option is; numbers through `show`
    outcome: str              # what the output becomes, with its own numbers through `show`
    drawing: str              # its drawing: an SVG, numbers through `show(..., tag="tspan")`
    recommended: bool = False
    reason: str = ""          # why it is recommended
    source: str = ""          # what the recommendation rests on; empty, the session's own


def plain(fragment: str) -> str:
    return html.unescape(re.sub(r"<[^>]*>", "", fragment)).strip()


def check_options(options: list[Option]) -> None:
    letters = [o.letter for o in options]
    if not options or len(set(letters)) != len(letters):
        raise BuildError(f"each option needs a letter of its own: {letters}")
    if sum(o.recommended for o in options) != 1 or not options[0].recommended:
        raise BuildError("exactly one option is recommended, and it comes first")
    if not plain(options[0].reason):
        raise BuildError("the recommended option carries its reason")
    for o in options:
        # A key that belongs to an option is named for it, `<letter>.<name>`. Written on
        # another option's card, it would show that option's numbers there and still pass
        # the check; and an outcome keyed some other way would escape this check unseen.
        for part in (o.title, o.outcome, o.drawing, o.reason, o.source):
            for key in re.findall(r'data-key="([^"]*)"', part):
                owner = key.partition(".")[0]
                if owner in letters and owner != o.letter:
                    raise BuildError(f"option {o.letter} shows {key}, which is option {owner}'s")
        if f'data-key="{o.letter}.' not in o.outcome:
            raise BuildError(f"option {o.letter} does not say with a number of its own, a key "
                             f"named {o.letter}.<name>, what the output becomes")


def card(o: Option) -> str:
    badge = f'<p class="badge">{WORDS["recommended"]}</p>' if o.recommended else ""
    why = ""
    if o.recommended:
        source = f"<cite>{o.source}</cite>" if o.source else WORDS["own"]
        why = f'<p class="why">{o.reason} {source}</p>'
    return (f'<article class="option{" recommended" if o.recommended else ""}" id="option-{o.letter}">'
            f'{badge}<h2>{o.letter} · {o.title}</h2><figure>{o.drawing}</figure>'
            f'<p class="outcome">{o.outcome}</p>{why}</article>')


def for_the_question(title: str, options: list[Option]) -> dict:
    def described(o: Option) -> str:
        """What the option gives, and for the recommended one, why and on what source."""
        why = f" {plain(o.reason)} {plain(o.source) or WORDS['own']}" if o.recommended else ""
        return f"{plain(o.outcome)}{why} {WORDS['section'].format(letter=o.letter)}"

    return {"question": plain(title), "options": [
        {"label": f"{o.letter} · {plain(o.title)}"
                  + (f" ({WORDS['recommended']})" if o.recommended else ""),
         "description": described(o)}
        for o in options]}


# ---- QUESTION: rewrite this part for the decision at hand --------------------------------
# D2, W-S6 part 5b (muhammadbayoumi/Xadd-in#961): the on-fill of the mbi window's drawn
# Settings switch in the Mint look. The model is model.py beside this file: Oxygen's packs,
# parsed from a copy of Xadd-in's generated OxygenTokens.g.cs, and the WCAG 2.2 contrast
# ratio. The only typed inputs are below, each with its source.

LANG, DIR = "en", "ltr"
WORDS = {
    "recommended": "Recommended",
    "own": "The session's own recommendation: no source settles it.",
    "section": "Section {letter} of the page.",
}

# Typed inputs, each cited.
KNOB = "#FFFFFF"                 # Supabase Switch thumb `bg-white` (switch.tsx@86c813ec:26)
MIN_RATIO = 3                    # WCAG 2.2 SC 1.4.11 Non-text Contrast
SWITCH_W, SWITCH_H, INSET = 36, 20, 2   # the drawn switch, Oxygen row app-window-drawn-switch
CLAY_BLUE = "#257DE0"            # Clay's on-fill, owner's answer 7, Oxygen decision 0032
SCALES = (1, 4)                  # drawn at 1x and enlarged 4x for reading
MODES = (("light", "SupabaseLight"), ("dark", "SupabaseDark"))

# Each option: the track's colour in each mode, a token (pack, name) or an input.
OPTION_TRACKS = {
    "A": {"light": ["SupabaseLight", "brand600"], "dark": ["SupabaseLight", "brand600"]},
    "B": {"light": ["SupabaseLight", "brandDefault"], "dark": ["SupabaseDark", "brandDefault"]},
    "C": {"light": CLAY_BLUE, "dark": CLAY_BLUE},
}


def measure(m: types.ModuleType, tracks: dict, knob: str) -> dict:
    """One option's colours and ratios, read from the model `m`. Keys starting `c.` are
    colours (0xAARRGGBB), not numbers for the page."""
    def colour(spec) -> int:
        return m.rgb_of(spec) if isinstance(spec, str) else m.token(*spec)

    white = m.rgb_of(knob)
    out = {"c.knob": white}
    for mode, pack in MODES:
        bg = m.token(pack, "background")
        track = colour(tracks[mode])
        out.update({
            f"c.{mode}.bg": bg, f"c.{mode}.fg": m.token(pack, "foreground"),
            f"c.{mode}.mute": m.token(pack, "mutedForeground"),
            f"c.{mode}.off": m.token(pack, "borderControlHover"),
            f"c.{mode}.track": track,
            f"{mode}.track_bg": m.contrast(track, bg),
            f"{mode}.knob_track": m.contrast(white, track),
        })
    # The step before brand600 on Supabase's light scale, to show why brand600 is the first.
    b500 = m.token("SupabaseLight", "brand500")
    out["c.b500"] = b500
    out["b500.track_bg"] = m.contrast(b500, m.token("SupabaseLight", "background"))
    out["b500.knob_track"] = m.contrast(white, b500)
    return out


COLOURS: dict[str, int] = {}


def hexed(key: str) -> str:
    return f"<code>#{COLOURS[key] & 0xFFFFFF:06X}</code>"


def css(key: str) -> str:
    return f"#{COLOURS[key] & 0xFFFFFF:06X}"


def question(model_path: pathlib.Path, v: Values) -> tuple[str, str, list[Option]]:
    v.put("wcag.min", MIN_RATIO)
    v.put("one", 1)
    v.put("sw.w", SWITCH_W)
    v.put("sw.h", SWITCH_H)
    v.put("sw.inset", INSET)
    v.put("sw.knob", SWITCH_H - 2 * INSET)
    v.put("scale.small", SCALES[0])
    v.put("scale.large", SCALES[1])
    shared = {}
    for o, tracks in OPTION_TRACKS.items():
        for name, value in computed(model_path, [], measure, tracks, KNOB).items():
            if name.startswith("c."):
                plain_name = name[2:]
                if plain_name.split(".")[0] in ("light", "dark") and not plain_name.endswith("track"):
                    if shared.setdefault(plain_name, value) != value:
                        raise BuildError(f"{plain_name} differs between options")
                    COLOURS[plain_name] = value
                elif plain_name in ("knob", "b500"):
                    COLOURS[plain_name] = value
                else:
                    COLOURS[f"{o}.{plain_name}"] = value
            elif name.startswith("b500."):
                if o == "A":
                    v.put(f"A.{name}", value)
            else:
                v.put(f"{o}.{name}", value)

    def ok(o: str, mode: str, part: str) -> bool:
        return v.get(f"{o}.{mode}.{part}") >= v.get("wcag.min")

    # What the page says in words is asserted from the numbers.
    if not all(ok("A", md, p) for md, _ in MODES for p in ("track_bg", "knob_track")):
        raise BuildError("option A no longer meets 3:1 everywhere")
    if v.get("A.b500.track_bg") >= MIN_RATIO:
        raise BuildError("brand500 reaches 3:1; brand600 is not the first step that does")
    if all(ok("B", md, p) for md, _ in MODES for p in ("track_bg", "knob_track")):
        raise BuildError("option B meets 3:1 everywhere; the page calls it a departure")
    if not all(ok("C", md, p) for md, _ in MODES for p in ("track_bg", "knob_track")):
        raise BuildError("option C no longer meets 3:1 everywhere")
    if COLOURS["A.light.track"] != COLOURS["A.dark.track"] or \
            COLOURS["C.light.track"] != COLOURS["C.dark.track"]:
        raise BuildError("options A and C use one value in both modes")

    def ratio(key: str) -> str:
        return f"{v.show(key, 2)}:{v.show('one')}"

    def threshold() -> str:
        return f"{v.show('wcag.min')}:{v.show('one')}"

    def verdict(o: str, mode: str, part: str) -> str:
        return ('<b class="pass">passes</b>' if ok(o, mode, part)
                else '<b class="fail">fails</b>')

    def outcome(o: str, more: str) -> str:
        parts = []
        for mode, _ in MODES:
            parts.append(f"Mint {mode}: track on background {ratio(f'{o}.{mode}.track_bg')} "
                         f"({verdict(o, mode, 'track_bg')}), white knob on track "
                         f"{ratio(f'{o}.{mode}.knob_track')} ({verdict(o, mode, 'knob_track')}).")
        return " ".join(parts) + " " + more

    def table(o: str) -> str:
        rows = "".join(
            f'<tr><th scope="row">Mint {mode}</th><td>{hexed(f"{o}.{mode}.track")}</td>'
            f'<td>{ratio(f"{o}.{mode}.track_bg")} {verdict(o, mode, "track_bg")}</td>'
            f'<td>{ratio(f"{o}.{mode}.knob_track")} {verdict(o, mode, "knob_track")}</td></tr>'
            for mode, _ in MODES)
        return (f'<table><thead><tr><th>Look</th><th>Track (on)</th>'
                f'<th>Track on background, need {threshold()}</th>'
                f'<th>Knob {hexed("knob")} on track, need {threshold()}</th></tr></thead>'
                f'<tbody>{rows}</tbody></table>')

    sources = {
        "A": "Supabase brand scale as Oxygen's supabase pack holds it: SupabaseLight.brand600, "
             "brand500, brandDefault (OxygenTokens.g.cs, Oxygen v0.1.0 d6a085c, Xadd-in origin/main "
             "6d2ebe6e). WCAG 2.2 SC 1.4.11 Non-text Contrast. The step choice is the session's own.",
        "B": "Supabase Switch: data-[state=checked]:bg-brand, white thumb (supabase "
             "packages/ui/src/components/shadcn/ui/switch.tsx@86c813ec:10,26); bg-brand = "
             "--brand-default = SupabaseLight/SupabaseDark.brandDefault in OxygenTokens.g.cs. "
             "Mint follows Supabase (Xadd-in#306 -7800605080).",
        "C": "Clay's on-fill: owner's answer 7, Oxygen mandate row app-window-drawn-switch, "
             "decision 0032 (one value in light and dark).",
    }

    def drawing(o: str) -> str:
        return (section(v, o) + table(o) +
                f'<p class="sources"><cite>Sources: {sources[o]}</cite></p>')

    options = [
        Option("A", f"Supabase's darker green, <code>brand600</code> {hexed('A.light.track')}, one value in "
                    f"both modes",
               outcome("A", "Mint stays green, and both modes meet <cite>WCAG 1.4.11</cite>."),
               drawing("A"), recommended=True,
               reason=(f"Keeps Mint green and meets {threshold()} in both modes. It is the first step of "
                       f"Supabase's own brand scale, from the default toward dark, that reaches "
                       f"{threshold()} on Mint light: the step before it, <code>brand500</code> {hexed('b500')}, gives "
                       f"{ratio('A.b500.track_bg')} for the track and "
                       f"{ratio('A.b500.knob_track')} for the knob. One value in both modes, as "
                       f"Clay's blue is."),
               source=("WCAG 2.2 SC 1.4.11; Supabase's brand scale as Oxygen's supabase pack "
                       "holds it; the step choice is the session's own.")),
        Option("B", f"Supabase's green as it is, <code>brandDefault</code> ({hexed('B.light.track')} light, "
                    f"{hexed('B.dark.track')} dark)",
               outcome("B", f"Below {threshold()} is a departure from <cite>WCAG 1.4.11</cite> "
                            "that only the owner can approve."),
               drawing("B")),
        Option("C", f"Clay's blue {hexed('C.light.track')} in Mint too, one value in both modes",
               outcome("C", "Mint loses its green: the switch is the one blue control in a green "
                            "look."),
               drawing("C")),
    ]
    title = ("Which colour fills the Mint switch when it is on? "
             "<cite>(D2, W-S6 part 5b, Xadd-in#961)</cite>")
    lead = (f"The Settings switch of the mbi window: {v.show('sw.w')} × {v.show('sw.h')} px, round "
            f"track, round knob {v.show('sw.knob')} px inset {v.show('sw.inset')} px. Clay's on-fill "
            f"is settled; this asks Mint's. <cite>WCAG 2.2 SC 1.4.11</cite> asks {threshold()} for the parts "
            f"that show the state: the track against the page, and the knob against the track. Each "
            f"option is drawn on Mint light and Mint dark, at {v.show('scale.small')}× (true size) "
            f"and {v.show('scale.large')}× for reading. Every colour and ratio here is computed from "
            f"Xadd-in's generated Oxygen tokens; the OFF state is drawn the same in every option "
            f"(track outline and knob in the pack's <code>borderControlHover</code>) and is not part of this "
            f"question.")
    return title, lead, options


FOOTER = ("Xadd-in has no <code>.claude/mbi-ask-profile.md</code>, so this page is served on the mbi-ask "
          "skill's defaults; the model is Oxygen's Supabase packs from Xadd-in's "
          "<code>OxygenTokens.g.cs</code> (copy beside the builder).")


def section(v: Values, o: str) -> str:
    """The switch ON and OFF, at 4x and 1x, on Mint light and Mint dark, to scale."""
    w, h, inset = v.get("sw.w"), v.get("sw.h"), v.get("sw.inset")
    small, large = v.get("scale.small"), v.get("scale.large")
    pad, gap = 16.0, 16.0
    panel_w = pad + w * large + gap + w * large + gap + w * small + 12 + w * small + pad
    top = 36.0
    panel_h = top + h * large + 48
    knob = v.get("sw.knob")

    def label(key: str) -> str:
        return v.show(key, tag="tspan")

    def switch(x: float, y: float, k: float, on: bool, mode: str) -> str:
        r_track = h * k / 2
        r_knob = knob * k / 2
        cx = x + (w - inset - knob / 2) * k if on else x + (inset + knob / 2) * k
        cy = y + h * k / 2
        if on:
            track = (f'<rect x="{x:.1f}" y="{y:.1f}" width="{w * k:.1f}" height="{h * k:.1f}" '
                     f'rx="{r_track:.1f}" fill="{css(f"{o}.{mode}.track")}"/>')
            dot = f'<circle cx="{cx:.1f}" cy="{cy:.1f}" r="{r_knob:.1f}" fill="{css("knob")}"/>'
        else:
            sw = k
            track = (f'<rect x="{x + sw / 2:.1f}" y="{y + sw / 2:.1f}" width="{w * k - sw:.1f}" '
                     f'height="{h * k - sw:.1f}" rx="{r_track - sw / 2:.1f}" fill="none" '
                     f'stroke="{css(f"{mode}.off")}" stroke-width="{sw:.1f}"/>')
            dot = (f'<circle cx="{cx:.1f}" cy="{cy:.1f}" r="{r_knob - k:.1f}" '
                   f'fill="{css(f"{mode}.off")}"/>')
        return track + dot

    parts = []
    for i, (mode, _) in enumerate(MODES):
        x0 = i * (panel_w + gap)
        fg, mute = css(f"{mode}.fg"), css(f"{mode}.mute")
        y = top
        xs = [x0 + pad, x0 + pad + w * large + gap]
        x1a = xs[1] + w * large + gap
        x1b = x1a + w * small + 12
        y1 = y + (h * large - h * small) / 2
        ly = y + h * large + 20
        parts += [
            f'<rect x="{x0:.1f}" y="0" width="{panel_w:.1f}" height="{panel_h:.1f}" rx="6" '
            f'fill="{css(f"{mode}.bg")}"/>',
            f'<text x="{x0 + pad:.1f}" y="22" style="fill:{fg}">Mint {mode}</text>',
            switch(xs[0], y, large, True, mode),
            switch(xs[1], y, large, False, mode),
            switch(x1a, y1, small, True, mode),
            switch(x1b, y1, small, False, mode),
            f'<text x="{xs[0] + w * large / 2:.1f}" y="{ly:.1f}" text-anchor="middle" '
            f'style="fill:{mute}">ON {label("scale.large")}×</text>',
            f'<text x="{xs[1] + w * large / 2:.1f}" y="{ly:.1f}" text-anchor="middle" '
            f'style="fill:{mute}">OFF {label("scale.large")}×</text>',
            f'<text x="{x1a + w * small / 2:.1f}" y="{ly:.1f}" text-anchor="middle" '
            f'style="fill:{mute}">ON</text>',
            f'<text x="{x1b + w * small / 2:.1f}" y="{ly:.1f}" text-anchor="middle" '
            f'style="fill:{mute}">OFF</text>',
            f'<text x="{(x1a + x1b + w * small) / 2:.1f}" y="{ly + 18:.1f}" text-anchor="middle" '
            f'style="fill:{mute}">{label("scale.small")}×</text>',
        ]
    total_w = 2 * panel_w + gap
    return (f'<svg viewBox="0 0 {total_w:.0f} {panel_h:.0f}" role="img" '
            f'aria-label="option {o}" style="width:{total_w:.0f}px;max-width:100%;height:auto">'
            + "".join(parts) + "</svg>")


# ---- writing it --------------------------------------------------------------------------

def build(model: pathlib.Path, out: pathlib.Path) -> dict:
    """Write the page, checked, and return the question that goes with it."""
    out = pathlib.Path(out)
    # A build that fails leaves no page, since the layout pass and the publish read this
    # path; so what is there is removed first, and only once it is known to be a page.
    if out.suffix.lower() != ".html":
        raise BuildError(f"--out {out} is not an .html page")
    if out.exists() and any(pathlib.Path(p).exists() and os.path.samefile(out, p)
                            for p in (model, TEMPLATE, LAYOUT_CHECK, __file__)):
        raise BuildError(f"--out {out} is the model or one of the builder's own files")
    out.unlink(missing_ok=True)
    values = Values()
    with heard_from_the_model() as said:
        title, lead, options = question(model, values)
    heard = list(dict.fromkeys(str(w.message).strip() for w in said))
    check_options(options)
    page = TEMPLATE.read_text(encoding="utf-8")
    for name, text in {
        "LANG": LANG, "DIR": DIR, "PAGE_TITLE": html.escape(plain(title)),
        "TITLE": title, "LEAD": lead, "OPTIONS": "".join(card(o) for o in options),
        "WARNINGS": "".join(f'<p class="warning" data-warning>{html.escape(m)}</p>'
                            for m in heard),
        "FOOTER": FOOTER,
        "LAYOUT_CHECK": LAYOUT_CHECK.read_text(encoding="utf-8").strip(),
    }.items():
        if "{{" + name + "}}" not in page:
            raise BuildError(f"the template has no {{{{{name}}}}}")
        page = page.replace("{{" + name + "}}", text)
    left = sorted(set(re.findall(r"\{\{\w+\}\}", page)))
    if left:
        raise BuildError(f"the template still holds {left}")
    check(page, values, heard)
    out.write_text(page, encoding="utf-8", newline="\n")
    return for_the_question(title, options)


def main(argv: list[str] | None = None) -> int:
    for stream in (sys.stdout, sys.stderr):
        if hasattr(stream, "reconfigure"):
            stream.reconfigure(encoding="utf-8")
    argv = sys.argv[1:] if argv is None else argv
    if argv == ["--measure"]:                  # the process `computed` starts for one option
        try:
            return _measure(sys.stdin.read())
        except BuildError as error:
            print(error, file=sys.stderr)
            return 1
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--model", type=pathlib.Path, required=True,
                        help="the model's .py file, as the project's profile names it")
    parser.add_argument("--out", type=pathlib.Path, required=True,
                        help="the page to write, beside this builder")
    args = parser.parse_args(argv)
    try:
        asked = build(args.model, args.out)
    except BuildError as error:
        print(f"no page written: {error}", file=sys.stderr)
        return 1
    print(json.dumps(asked, ensure_ascii=False, indent=1))
    return 0


if __name__ == "__main__":
    sys.exit(main())

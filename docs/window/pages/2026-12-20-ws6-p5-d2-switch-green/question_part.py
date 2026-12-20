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
                f'<th>Track on background, need {ratio("wcag.min")}</th>'
                f'<th>Knob {hexed("knob")} on track, need {ratio("wcag.min")}</th></tr></thead>'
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
        Option("A", f"Supabase's darker green, brand600 {hexed('A.light.track')}, one value in "
                    f"both modes",
               outcome("A", "Mint stays green, and both modes meet WCAG 1.4.11."),
               drawing("A"), recommended=True,
               reason=(f"Keeps Mint green and meets 3:1 in both modes. It is the first step of "
                       f"Supabase's own brand scale, from the default toward dark, that reaches "
                       f"3:1 on Mint light: the step before it, brand500 {hexed('b500')}, gives "
                       f"{ratio('A.b500.track_bg')} for the track and "
                       f"{ratio('A.b500.knob_track')} for the knob. One value in both modes, as "
                       f"Clay's blue is."),
               source=("WCAG 2.2 SC 1.4.11; Supabase's brand scale as Oxygen's supabase pack "
                       "holds it; the step choice is the session's own.")),
        Option("B", f"Supabase's green as it is, brandDefault ({hexed('B.light.track')} light, "
                    f"{hexed('B.dark.track')} dark)",
               outcome("B", "Below 3:1 is a departure from WCAG 1.4.11 that only the owner can "
                            "approve."),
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
            f"is settled; this asks Mint's. WCAG 2.2 SC 1.4.11 asks {ratio('wcag.min')} for the parts "
            f"that show the state: the track against the page, and the knob against the track. Each "
            f"option is drawn on Mint light and Mint dark, at {v.show('scale.small')}× (true size) "
            f"and {v.show('scale.large')}× for reading. Every colour and ratio here is computed from "
            f"Xadd-in's generated Oxygen tokens; the OFF state is drawn the same in every option "
            f"(track outline and knob in the pack's borderControlHover) and is not part of this "
            f"question.")
    return title, lead, options


FOOTER = ("Xadd-in has no .claude/mbi-ask-profile.md, so this page is served on the mbi-ask "
          "skill's defaults; the model is Oxygen's Supabase packs from Xadd-in's "
          "OxygenTokens.g.cs.")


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
            f'<text x="{(x1a + x1b + w * small) / 2:.1f}" y="{ly + 16:.1f}" text-anchor="middle" '
            f'style="fill:{mute}">{label("scale.small")}×</text>',
        ]
    total_w = 2 * panel_w + gap
    return (f'<svg viewBox="0 0 {total_w:.0f} {panel_h:.0f}" role="img" '
            f'aria-label="option {o}" style="width:{total_w:.0f}px;max-width:100%;height:auto">'
            + "".join(parts) + "</svg>")



"""Contrast of every colour pair the mbi window draws, read from the pinned Oxygen tokens.

Reads platform/mbi.platform/DesignSystem/Generated/OxygenTokens.g.cs (Oxygen v0.1.0, pinned by #626) and the
Clay light and dark packs in it, so no colour is typed here. Composites as WindowTheme.From does: a translucent
role over the background (or over the popover for the menu). Run from the repository root:

    python -I docs/platform/pages/2026-12-16-ws6-p1-stage4/contrast.py
"""
import re
import sys
from pathlib import Path

TOKENS = Path("platform/mbi.platform/DesignSystem/Generated/OxygenTokens.g.cs")
PACKS = {"light": "ClayLight", "dark": "ClayDark"}


def pack(source, name):
    start = source.index("public static readonly Pack " + name + " ")
    end = source.index("));", start)
    body = source[start:end]
    return {k: int(v, 16) for k, v in re.findall(r"(\w+):\s*0x([0-9A-Fa-f]{8})", body)}


def over(under, top):
    a = ((top >> 24) & 255) / 255
    return tuple(round(((under >> s) & 255) + (((top >> s) & 255) - ((under >> s) & 255)) * a) for s in (16, 8, 0))


def packed(c):
    return 0xFF000000 | (c[0] << 16) | (c[1] << 8) | c[2]


def lum(c):
    def f(v):
        v /= 255
        return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4
    return 0.2126 * f(c[0]) + 0.7152 * f(c[1]) + 0.0722 * f(c[2])


def ratio(a, b):
    hi, lo = sorted([lum(a), lum(b)], reverse=True)
    return (hi + 0.05) / (lo + 0.05)


def hexed(c):
    return "#%02X%02X%02X" % c


def main():
    source = TOKENS.read_text(encoding="utf-8")
    failed = False
    for label, name in PACKS.items():
        p = pack(source, name)
        bg = over(0xFF000000, p["background"])
        pop = over(p["background"], p["popover"])
        # A2.2, Supabase's primary Button (Button.tsx@86c813ec:30-37), as WindowTheme.From draws it (question 15).
        dark = label == "dark"
        main_name = "brand-500" if dark else "brand-400"
        main_fill = over(0xFF000000, p["brand500"] if dark else p["brand400"])
        # Clay takes Fluent's accent button (#306 -7800817477): hover the fill at 0.9, pressed at 0.8 (dark keeps 0.9).
        fill_at = lambda alpha: over(p["background"], (alpha << 24) | (p["brand500"] if dark else p["brand400"]) & 0xFFFFFF)
        main_hover = fill_at(230)
        main_pressed = fill_at(230 if dark else 204)
        fluent_pressed = fill_at(204)
        icon_disabled = over(p["background"], (128 << 24) | (p["tertiaryForeground"] & 0xFFFFFF))
        rows = [
            ("foreground on background (title, icons, words)", over(0xFF000000, p["foreground"]), bg, 4.5),
            ("foreground on hover, pressed or on (accent over background)", over(0xFF000000, p["foreground"]), over(p["background"], p["accent"]), 4.5),
            ("muted-foreground on background (E1, E2)", over(0xFF000000, p["mutedForeground"]), bg, 4.5),
            ("warning on background (3 issues)", over(0xFF000000, p["warning"]), bg, 4.5),
            ("tertiary-foreground on background (inactive)", over(0xFF000000, p["tertiaryForeground"]), bg, 4.5),
            ("foreground on popover (More's items)", over(0xFF000000, p["foreground"]), pop, 4.5),
            ("foreground on popover hover", over(0xFF000000, p["foreground"]), over(packed(pop), p["accent"]), 4.5),
            ("destructive-foreground on destructive (Close under the pointer)", over(0xFF000000, p["destructiveForeground"]), over(p["background"], p["destructive"]), 4.5),
            ("ring over background vs background (focus ring)", over(p["background"], p["ring"]), bg, 3.0),
            ("border-control-hover vs on (a toggle that is on)", over(p["background"], p["borderControlHover"]), over(p["background"], p["accent"]), 3.0),
            ("brand-fill-foreground on the main action's fill (%s)" % main_name, over(0xFF000000, p["brandFillForeground"]), main_fill, 4.5),
            ("brand-fill-foreground on the main action under the pointer (fill at 0.9, Fluent)", over(0xFF000000, p["brandFillForeground"]), main_hover, 4.5),
            ("brand-fill-foreground on the main action pressed (light 0.8, dark 0.9)", over(0xFF000000, p["brandFillForeground"]), main_pressed, 4.5),
        ]
        if dark:
            rows.append(("brand-fill-foreground on Fluent's own pressed, 0.8 (stage 6, not used)", over(0xFF000000, p["brandFillForeground"]), fluent_pressed, "unused"))
        rows += [
            ("tertiary-foreground on popover (More's unavailable item, round 3 must 3)", over(0xFF000000, p["tertiaryForeground"]), pop, "inactive"),
            ("tertiary-foreground on background (E2 Calculate while it runs, round 3 must 3)", over(0xFF000000, p["tertiaryForeground"]), bg, "inactive"),
            ("icons at rest, tertiary-foreground on background (Supabase foreground-lighter)", over(0xFF000000, p["tertiaryForeground"]), bg, 3.0),
            ("icons under the pointer, muted-foreground on accent (foreground-light)", over(0xFF000000, p["mutedForeground"]), over(p["background"], p["accent"]), 3.0),
            ("icons inactive, tertiary at 0.5 on background (WCAG 1.4.11 exempts inactive)", icon_disabled, bg, "inactive"),
            ("foreground on the main action's fill (Supabase's text-foreground, not used)", over(0xFF000000, p["foreground"]), main_fill, "unused"),
            ("the main action's fill vs background (its words name it; 1.4.11 asks no edge)", main_fill, bg, "no edge needed"),
            ("border over background vs background (lines, the edge)", over(p["background"], p["border"]), bg, "decorative"),
        ]
        print("## %s: background %s, edge %s" % (label, hexed(bg), hexed(over(p["background"], p["border"]))))
        print("| Pair | Colours | Ratio | Needs |")
        print("|---|---|---|---|")
        for what, a, b, need in rows:
            r = ratio(a, b)
            verdict = "" if isinstance(need, str) else ("pass" if r >= need else "FAIL")
            failed |= verdict == "FAIL"
            print("| %s | %s on %s | %.2f:1 | %s %s |" % (what, hexed(a), hexed(b), r, need, verdict))
        print()
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())

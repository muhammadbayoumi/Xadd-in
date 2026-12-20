"""The model for D2 (#961): Oxygen's Supabase packs, as Xadd-in generates them, and the
WCAG 2.2 contrast ratio.

The packs are read from the repository's own
platform/mbi.platform/DesignSystem/Generated/OxygenTokens.g.cs (Oxygen v0.1.0, d6a085c when
the page was drawn). No colour is typed here.
"""
from __future__ import annotations

import pathlib
import re

HERE = pathlib.Path(__file__).resolve().parent
TOKENS = HERE.parents[3] / "platform" / "mbi.platform" / "DesignSystem" / "Generated" / "OxygenTokens.g.cs"

_PACK = re.compile(
    r"public static readonly Pack (\w+) = new Pack\((.*?)\)\);", re.S)
_FIELD = re.compile(r"(\w+):\s*0x([0-9A-Fa-f]{8})")


def packs() -> dict[str, dict[str, int]]:
    """Every pack in the token file: name -> {token: 0xAARRGGBB}."""
    text = TOKENS.read_text(encoding="utf-8")
    found = {name: {k: int(v, 16) for k, v in _FIELD.findall(body)}
             for name, body in _PACK.findall(text)}
    if not found:
        raise ValueError(f"no Pack in {TOKENS.name}")
    return found


def token(pack: str, name: str) -> int:
    """One token of one pack, as 0xAARRGGBB; it must be opaque to be measured."""
    value = packs()[pack][name]
    if value >> 24 != 0xFF:
        raise ValueError(f"{pack}.{name} is not opaque: {value:#010x}")
    return value


def hex_of(argb: int) -> str:
    return f"#{argb & 0xFFFFFF:06X}"


def rgb_of(text: str) -> int:
    """An opaque colour from '#RRGGBB', for the inputs that are not tokens."""
    return 0xFF000000 | int(text.lstrip("#"), 16)


def luminance(argb: int) -> float:
    """WCAG 2.2 relative luminance (sRGB)."""
    def lin(c: int) -> float:
        s = c / 255
        return s / 12.92 if s <= 0.04045 else ((s + 0.055) / 1.055) ** 2.4
    r, g, b = (argb >> 16) & 0xFF, (argb >> 8) & 0xFF, argb & 0xFF
    return 0.2126 * lin(r) + 0.7152 * lin(g) + 0.0722 * lin(b)


def contrast(a: int, b: int) -> float:
    """WCAG 2.2 contrast ratio, (L1 + 0.05) / (L2 + 0.05)."""
    la, lb = sorted((luminance(a), luminance(b)), reverse=True)
    return (la + 0.05) / (lb + 0.05)

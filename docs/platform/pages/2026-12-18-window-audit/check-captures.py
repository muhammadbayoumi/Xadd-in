"""Reads the hidden-desktop captures (#809) and asserts what the audit page says about their colours.

Run:  python -I check-captures.py captures
Exits 1 if any assertion fails. Pink marker pixels (the gallery's numbered frames) are skipped.
"""
import os
import sys
from collections import Counter
from PIL import Image

PACK_BG = {"clay.light": (0xFA, 0xF9, 0xF5), "clay.dark": (0x26, 0x26, 0x24),
           "supabase.light": (0xFD, 0xFD, 0xFD), "supabase.dark": (0x13, 0x14, 0x13)}
PRIMARY = {"clay": (0xD9, 0x77, 0x57), "supabase": (0x45, 0xCD, 0x8E)}
DIALOG_ACCENTS = {"#217346", "#0078D4", "#F0A400", "#DA3232"}
BACKDROP = (0xDE, 0xDE, 0xDE)


def d(a, b):
    return sum(abs(x - y) for x, y in zip(a, b))


def hexc(c):
    return "#%02X%02X%02X" % c


def main(folder):
    fails, n = [], 0
    for f in sorted(os.listdir(folder)):
        if not f.endswith(".png"):
            continue
        im = Image.open(os.path.join(folder, f)).convert("RGB")
        c = Counter(im.getdata())
        bg = next(k for k, _ in c.most_common() if k != BACKDROP)
        prim = {p: sum(v for k, v in c.items() if d(k, rgb) <= 12) for p, rgb in PRIMARY.items()}
        line = f"{f}: background {hexc(bg)}, clay-primary px {prim['clay']}, supabase-primary px {prim['supabase']}"
        if f.startswith("ModernDialog"):
            n += 3
            accent = next((hexc(k) for k, _ in c.most_common(8) if hexc(k) in DIALOG_ACCENTS), None)
            line += f", accent {accent}"
            if bg != (255, 255, 255): fails.append(f"{f}: dialog background {hexc(bg)} != #FFFFFF")
            if accent is None: fails.append(f"{f}: no DialogTheme accent among the top colours")
            if prim["clay"] or prim["supabase"]: fails.append(f"{f}: an Oxygen primary appears")
        elif f.startswith("WindowView-clay-"):
            n += 1
            want = PACK_BG["clay.dark" if "-dark-" in f else "clay.light"]
            if bg != want: fails.append(f"{f}: window background {hexc(bg)} != Clay {hexc(want)}")
        print(line)
    print(f"{n} assertions, {len(fails)} failed")
    for x in fails:
        print("FAIL", x)
    sys.exit(1 if fails else 0)


if __name__ == "__main__":
    main(sys.argv[1])

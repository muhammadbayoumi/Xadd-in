"""SX-367 round 2 (#778): lays the captured pictures out as the two sheets the owner compares.

    python -I compose-r2.py <capture folder> <output folder>

Sheet 1, the icon (open point A) and the states; sheet 2, the fallback (open point B) and the destructive tone (C).
Each picture is pasted at its own pixels (150 %, 144 DPI), never scaled, under a caption.
"""
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

SHEETS = {
    "sx367-r2-sheet1-icon-and-states.png": [
        ("Today: Yes / No (Yes applies the settings)", "ModernDialog-Confirm-r2-today-Yes-No.png"),
        ("A1 no icon (recommended)", "ModernDialog-Confirm-r2-A1-no-icon.png"),
        ("A2 the family's \"?\" icon", "ModernDialog-Confirm-r2-A2-family-icon.png"),
        ("A1, pointer on the action", "ModernDialog-Confirm-r2-A1-hover-on-action.png"),
        ("A1, Tab moved the focus to the action", "ModernDialog-Confirm-r2-A1-focus-on-action.png"),
        ("Arabic message, today: the whole dialog mirrors", "ModernDialog-Confirm-r2-A1-Arabic-message-today-s-mirror.png"),
        ("Arabic message, proposed: only the message is right to left", "ModernDialog-Confirm-r2-A1-Arabic-message-proposed.png"),
        ("A1, a 32-character label, the most the contract takes", "ModernDialog-Confirm-r2-A1-32-character-label.png"),
        ("The bound's proof: 32 of the widest glyph still fit", "ModernDialog-Confirm-r2-bound-32-widest-glyphs.png"),
    ],
    "sx367-r2-sheet2-fallback-and-tone.png": [
        ("C1, what every confirm gets today", "ModernDialog-Confirm-r2-C1-destructive-primary.png"),
        ("C2, Supabase's danger button: recommended for a destructive action", "ModernDialog-Confirm-r2-C2-destructive-danger.png"),
        ("C2, pointer on the action", "ModernDialog-Confirm-r2-C2-danger-hover.png"),
        ("B level 2: Windows TaskDialog, if ModernDialog fails", "NativeConfirm-Confirm-r2-B-level-2-TaskDialog.png"),
        ("B level 3: MessageBox OK / Cancel, if TaskDialog fails", "NativeConfirm-Confirm-r2-B-level-3-MessageBox.png"),
    ],
}

NOTE = "Illustrative sentences and labels: no module calls Confirm yet. Captured at 150 % on a hidden desktop."


def compose(captures, out):
    font = ImageFont.truetype("segoeui.ttf", 22)
    small = ImageFont.truetype("segoeui.ttf", 18)
    for name, items in SHEETS.items():
        pics = [(caption, Image.open(captures / f).convert("RGB")) for caption, f in items]
        col_w = max(p.width for _, p in pics)
        cols = 2
        rows = [pics[i:i + cols] for i in range(0, len(pics), cols)]
        cap_h, gap = 40, 24
        height = 60 + sum(cap_h + max(p.height for _, p in r) + gap for r in rows)
        sheet = Image.new("RGB", (cols * col_w + (cols + 1) * gap, height), "white")
        draw = ImageDraw.Draw(sheet)
        draw.text((gap, 18), NOTE, fill=(90, 90, 90), font=small)
        y = 60
        for r in rows:
            x = gap
            for caption, p in r:
                draw.text((x, y + 6), caption, fill=(20, 20, 20), font=font)
                sheet.paste(p, (x, y + cap_h))
                x += col_w + gap
            y += cap_h + max(p.height for _, p in r) + gap
        sheet.save(out / name)
        print(out / name, sheet.size)


if __name__ == "__main__":
    compose(Path(sys.argv[1]), Path(sys.argv[2]))

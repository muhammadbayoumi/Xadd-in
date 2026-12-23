"""#1132 step 3 against concept v26 (the owner's rule of 2026-12-23, #1644): each of v26's screens above the mock's.

    python -I compose_v26.py --v26 <render.py's out folder> --capture <run A's folder> --shots shots

render.py draws v26's own page by headless Edge at the mock's two sizes, at 150 %, so each pixel is the gallery's. For
Settings (the mock's settings-new-design, where Design and code's new rows are), Pile types and Piles, it writes one image: v26 at 1100 x 640 and 600 x 400
above the mock at the same sizes, in Clay light, kept at three quarters as compose.py keeps Clay light. It also writes
v26's Settings page whole, at 1100 wide. Each image is added to shots/shots.json, so build.py places it once.
"""
import argparse
import json
import pathlib
import sys

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
from compose import BACKDROP, compose  # noqa: E402  (this folder's own compose.py)
from PIL import Image  # noqa: E402

SCREENS = [("settings", "settings-new-design", "v26-settings"), ("types", "pile-types", "v26-pile-types"),
           ("piles", "piles", "v26-piles")]
SIZES = ("1100x640", "600x400")
KEEP = 0.75


def main(argv):
    parser = argparse.ArgumentParser()
    for name in ("--v26", "--capture", "--shots"):
        parser.add_argument(name, required=True)
    args = parser.parse_args(argv)
    v26, capture, shots = pathlib.Path(args.v26), pathlib.Path(args.capture), pathlib.Path(args.shots)
    index = json.loads((shots / "shots.json").read_text(encoding="utf-8"))
    for screen, state, name in SCREENS:
        concept = [Image.open(v26 / ("v26-%s-%s.png" % (screen, size))) for size in SIZES]
        mock_files = ["RebarX-clay-light-1132-%s-%s.png" % (state, size) for size in SIZES]
        mock = [Image.open(capture / f) for f in mock_files]
        top = compose(concept[0], concept[1], ["Concept v26, %s at 150 %%" % s.replace("x", " \u00d7 ") for s in SIZES], 1.0)
        bottom = compose(mock[0], mock[1], ["The mock, %s at 150 %%" % s.replace("x", " \u00d7 ") for s in SIZES], 1.0)
        sheet = Image.new("RGB", (max(top.width, bottom.width), top.height + bottom.height), BACKDROP)
        sheet.paste(top, (0, 0))
        sheet.paste(bottom, (0, top.height))
        sheet = sheet.resize((round(sheet.width * KEEP), round(sheet.height * KEEP)), Image.LANCZOS)
        out = "clay-light-%s.webp" % name
        sheet.save(shots / out, quality=82)
        index[out] = {"theme": "clay-light", "state": name, "q1": "A", "scale": 150, "composedAt": KEEP,
                      "width": sheet.width, "height": sheet.height,
                      "from": [{"file": "v26-%s-%s.png" % (screen, s), "size": s, "markers": 0} for s in SIZES]
                      + [{"file": f, "size": s, "markers": 0} for f, s in zip(mock_files, SIZES)]}
        print(out, sheet.size)
    whole = Image.open(v26 / "v26-settings-whole.png").convert("RGB")
    whole = whole.resize((round(whole.width * KEEP / 1.5), round(whole.height * KEEP / 1.5)), Image.LANCZOS)
    out = "clay-light-v26-settings-whole.webp"
    whole.save(shots / out, quality=82)
    index[out] = {"theme": "clay-light", "state": "v26-settings-whole", "q1": "A", "scale": 150, "composedAt": KEEP / 1.5,
                  "width": whole.width, "height": whole.height,
                  "from": [{"file": "v26-settings-whole.png", "size": "1100x3400", "markers": 0}]}
    print(out, whole.size)
    (shots / "shots.json").write_text(json.dumps(index, indent=1, ensure_ascii=False), encoding="utf-8")


if __name__ == "__main__":
    main(sys.argv[1:])

"""The Issues list's loading bars against the pane, at full colour and at the pulse's lightest point (round 6, review A
optional 3), in every pack and in Windows' four contrast themes.

    python -I bars-contrast.py <capture e> <capture f> <out.json>

- The packs: the bars and the pane's background are read from the "checking" captures, which round 7's mock-up holds at
  full colour. In the region of the pane where the bars stand, the most common colour is the background and the next
  is the bars.
- Windows' contrast themes: the bars are GrayText on Window (PageColours.Contrast), read from Windows' .theme files, as
  hc-contrast.py reads them. The stand-in is the contrast capture's own pixels, this machine's system colours.
- The lightest point is the bars' colour at half over the background, as Skeleton.Shade draws it at 1,000 ms
  (PackColours.Over with an alpha of 128).

WCAG 2.2 relative luminance, unrounded.
"""
import collections
import configparser
import json
import pathlib
import sys

from PIL import Image

THEMES = [('hc1.theme', 'Dusk'), ('hc2.theme', 'Night sky'), ('hcblack.theme', 'Aquatic'), ('hcwhite.theme', 'Desert')]
FOLDER = pathlib.Path(r'C:/Windows/Resources/Ease of Access Themes')
PACKS = [('clay-light', 'Clay light'), ('clay-dark', 'Clay dark'), ('mint-light', 'Mint light'), ('mint-dark', 'Mint dark'),
         ('contrast', "this machine's system colours (the stand-in)")]


def lum(c):
    def lin(v):
        v /= 255.0
        return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4
    r, g, b = (lin(x) for x in c)
    return 0.2126 * r + 0.7152 * g + 0.0722 * b


def ratio(a, b):
    hi, lo = sorted((lum(a), lum(b)), reverse=True)
    return (hi + 0.05) / (lo + 0.05)


def half(bars, back):
    # PackColours.Over(back, Color.FromArgb(128, bars)): each channel back + (bars - back) * 128 / 255, rounded.
    return tuple(int(round(k + (f - k) * 128 / 255.0)) for f, k in zip(bars, back))


def from_capture(folders, pack):
    for folder in folders:
        meta = json.loads((folder / 'capture.json').read_text(encoding='utf-8'))
        for e in meta['scenarios']:
            if e['state'] == pack + '-issues-checking' and e['size'] == '1100x640':
                assert e['result'] == 'captured' and e['settled'], e['file']
                img = Image.open(folder / e['file']).convert('RGB')
                w, h = img.size
                region = img.crop((int(w * 0.72), int(h * 0.25), int(w * 0.97), int(h * 0.42)))
                common = collections.Counter(region.getdata()).most_common(2)
                (back, n_back), (bars, n_bars) = common
                assert n_bars > 0.15 * (n_back + n_bars), (pack, common)
                return bars, back, e['file']
    raise SystemExit('no checking capture of ' + pack)


def theme(file):
    raw = (FOLDER / file).read_bytes()
    text = raw.decode('utf-16') if raw[:2] in (b'\xff\xfe', b'\xfe\xff') else raw.decode('utf-8', errors='replace')
    cp = configparser.ConfigParser(strict=False, interpolation=None)
    cp.optionxform = str
    cp.read_string(text)
    section = cp[[s for s in cp.sections() if s.endswith('Colors')][0]]
    return tuple(int(x) for x in section['GrayText'].split()), tuple(int(x) for x in section['Window'].split())


def main():
    folders = [pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])]
    out = []
    for pack, name in PACKS:
        bars, back, file = from_capture(folders, pack)
        out.append(dict(look=name, bars='#%02x%02x%02x' % bars, back='#%02x%02x%02x' % back, lightest='#%02x%02x%02x' % half(bars, back),
                        full=ratio(bars, back), at_lightest=ratio(half(bars, back), back), source=file))
    for file, name in THEMES:
        bars, back = theme(file)
        out.append(dict(look=name, bars='#%02x%02x%02x' % bars, back='#%02x%02x%02x' % back, lightest='#%02x%02x%02x' % half(bars, back),
                        full=ratio(bars, back), at_lightest=ratio(half(bars, back), back), source=file))
    pathlib.Path(sys.argv[3]).write_text(json.dumps(out, indent=1), encoding='utf-8')
    for row in out:
        print('{look}: {bars} on {back}, {full:.2f}:1; at the lightest {lightest}, {at_lightest:.2f}:1'.format(**row))


main()

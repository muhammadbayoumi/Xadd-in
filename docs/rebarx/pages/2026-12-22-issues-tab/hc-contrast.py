"""Round 3 (reviewer A, should fix 4): the contrast pairs the window draws in a contrast theme, measured in Windows' own four
contrast themes (C:/Windows/Resources/Ease of Access Themes) and in the system colours this machine has (the stand-in).
WCAG 2.2 relative luminance, unrounded: a pair passes only at 4.5:1 (text) or 3:1 (signs, rings) or more, never by rounding.
The window's contrast theme takes Windows' colours (WindowTheme.Contrast): Background Window, Foreground WindowText,
Hover and Pressed Highlight, HoverForeground HighlightText, InactiveForeground GrayText, and every sign WindowText."""
import configparser, json, pathlib, sys


def cut(ratio, places):
    """A ratio cut to its places: never rounded up across 3.0, 4.5 or 7.0."""
    scale = 10 ** places
    return ('%.' + str(places) + 'f') % (int(ratio * scale) / scale)

THEMES = [('hc1.theme', 'Dusk'), ('hc2.theme', 'Night sky'), ('hcblack.theme', 'Aquatic'), ('hcwhite.theme', 'Desert')]
FOLDER = pathlib.Path(r'C:/Windows/Resources/Ease of Access Themes')
STAND_IN = {'Window': (255, 255, 255), 'WindowText': (0, 0, 0), 'Hilight': (0, 120, 215), 'HilightText': (255, 255, 255),
            'GrayText': (109, 109, 109)}   # this machine's system colours, as colours-r3.json measured them

def colours(file):
    raw = (FOLDER / file).read_bytes()
    text = raw.decode('utf-16') if raw[:2] in (b'\xff\xfe', b'\xfe\xff') else raw.decode('utf-8', errors='replace')
    cp = configparser.ConfigParser(strict=False, interpolation=None)
    cp.optionxform = str
    cp.read_string(text)
    section = cp[[s for s in cp.sections() if s.endswith('Colors')][0]]
    return {k: tuple(int(x) for x in section[k].split()) for k in STAND_IN}

def lum(c):
    def lin(v):
        v /= 255.0
        return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4
    r, g, b = c
    return 0.2126 * lin(r) + 0.7152 * lin(g) + 0.0722 * lin(b)

def ratio(a, b):
    la, lb = lum(a), lum(b)
    hi, lo = max(la, lb), min(la, lb)
    return (hi + 0.05) / (lo + 0.05)

# (row, needs, fore, back)
PAIRS = [
    ('A row\'s title', 4.5, 'WindowText', 'Window'),
    ('The count on the open tab', 4.5, 'HilightText', 'Hilight'),
    # Round 9: Q2 D is the count in words (it was C), and Q2 C is Fluent's Critical InfoBadge, whose fill in high contrast is
    # WindowText (SystemFillColorCriticalBrush, Common_themeresources_any.xaml@1e1fac1a:511) under the window's colour.
    ('Q2 D\'s words on the open tab (they take the hover foreground there)', 4.5, 'HilightText', 'Hilight'),
    ('Q2 D\'s words on another tab', 4.5, 'GrayText', 'Window'),
    ('Q2 C\'s badge: its value on its fill (Window on WindowText)', 4.5, 'Window', 'WindowText'),
    ('Q2 C\'s badge on the page (WindowText on Window)', 3.0, 'WindowText', 'Window'),
    # Round 9: a row's lines and its chevron take WindowText in a contrast theme (LinesInk, ChevronInk), and a hovered row's
    # take HighlightText, as its title does.
    ('A row\'s lines and its chevron (WindowText on Window)', 4.5, 'WindowText', 'Window'),
    ('A hovered row\'s lines and chevron (HighlightText on Highlight)', 4.5, 'HilightText', 'Hilight'),
    # D11: whichever mark the owner picks, a contrast theme draws it in WindowText on the status line's Window.
    ('D11\'s mark in a contrast theme (WindowText on Window)', 3.0, 'WindowText', 'Window'),
    ('A hovered row\'s title, and Q5 B\'s selected words', 4.5, 'HilightText', 'Hilight'),
    ('A sign or the ring on a hovered row, before the Ink rule (WindowText on Highlight)', 3.0, 'WindowText', 'Hilight'),
    ('Q5 B\'s chevron on the selected row (GrayText on Highlight)', 3.0, 'GrayText', 'Hilight'),
    ('Q5 B\'s sign on the selected row (WindowText on Highlight)', 3.0, 'WindowText', 'Hilight'),
    ('A banner\'s words, and Q1 B\'s badge', 4.5, 'WindowText', 'Window'),
    # Round 4, A should 1: Q5 B's focused row before Windows shows focus cues: only its selection fill marks it.
    ("Q5 B's focused row without the cues: its selection fill on the page (Highlight on Window)", 3.0, 'Hilight', 'Window'),
]

looks = [(name, colours(f)) for f, name in THEMES] + [("this machine's system colours (the stand-in)", STAND_IN)]
out = []
for row, needs, fore, back in PAIRS:
    cells = []
    for name, c in looks:
        r = ratio(c[fore], c[back])
        cells.append({'look': name, 'ratio': r, 'passes': r >= needs})
    out.append({'row': row, 'needs': needs, 'cells': cells})
json.dump(out, open('hc-contrast.json', 'w', encoding='utf-8'), indent=1)
head = '| What | ' + ' | '.join(n for n, _ in looks) + ' | Needs |'
print(head)
print('|' + '---|' * (len(looks) + 2))
for o in out:
    # Cut, never rounded, so no ratio reads above its value: Desert's 6.9988 reads 6.99, not 7.00 (round 8, review A optional 4).
    print('| ' + o['row'] + ' | ' + ' | '.join((cut(c['ratio'], 2) if c['passes'] else '**%s**' % cut(c['ratio'], 4)) for c in o['cells']) + ' | %g |' % o['needs'])

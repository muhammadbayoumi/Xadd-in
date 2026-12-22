# WCAG 2.x contrast ratio between colours given as #RRGGBB, pairwise for the arguments.
import sys, itertools
def lum(h):
    h = h.lstrip('#')
    c = [int(h[i:i+2], 16) / 255 for i in (0, 2, 4)]
    c = [v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in c]
    return 0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2]
def ratio(a, b):
    la, lb = sorted((lum(a), lum(b)), reverse=True)
    return (la + 0.05) / (lb + 0.05)
if __name__ == '__main__':
    cols = sys.argv[1:]
    for a, b in itertools.combinations(cols, 2):
        print(a, b, '%.2f' % ratio(a, b))

"""The numbers of the pier's choices. The bridge is an example, typed here once; laps, stock and mass follow RebarX's own
rules (LapGrades: 420 steel, f'c 30). It is the study's model, not RebarX's: no product code reads it."""
import math, pathlib, sys
sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[4] / "tools" / "rebarx"))
import pile_model as pm

ROUND, COVER, HEIGHTS = 1500., 50., (8000., 9500., 9500., 8000.)      # the bridge pictures' pier, mm
COUNT, BAR, HOOP, ENDS, TIGHT, WIDE = 24, 32., 16., 2000., 100., 150.
INTO_CAP_BEAM, LEG, STARTER_FOOT = 1000., 400., 1500. - 100. - 2 * 25.  # an example; the cap study's leg; the cap's top to its mat
STOCK, LAP, RING_LAP = 12000., 60 * BAR, 48 * HOOP                    # RebarX's blank laps: 60d from 20 mm, 48d for a hoop
LONG, SHORT, ON_LONG, ON_SHORT = 2000., 1200., 9, 5                   # a rectangle with the same 24 bars


def kg(n, length, d):
    return n * length / 1000 * pm.kg_per_m(d)


def bent(a, leg, d):                                    # shape 11, as the cap study: A + B - 0.5r - d, r = 3.5d
    return pm.ceil_mm(a + leg - 0.5 * 3.5 * d - d, 25)


def lap(height, start):                                 # starters and bars, with the lap's lower end at `start`
    s, b = bent(STARTER_FOOT + start + LAP, LEG, BAR), pm.ceil_mm(height - start + INTO_CAP_BEAM, 25)
    return dict(start=start, stands=start + LAP, starter=s, bar=b, kg=kg(COUNT, s + b, BAR))


def middle(height):                                     # the lap in the middle, and ACI 318-25 18.7.4.4's centre half
    start = (height - LAP) / 2
    assert height / 4 <= start and start + LAP <= 3 * height / 4
    return start


def whole(height):                                      # no lap: one bar from the cap's mat to the cap beam
    n = bent(STARTER_FOOT + height + INTO_CAP_BEAM, LEG, BAR)
    return dict(length=n, fits=n <= STOCK)


def levels(height):
    ends = [z for z in range(50, int(ENDS), int(TIGHT))]
    room = height - 2 * ends[-1]
    n = math.ceil(room / WIDE) - 1
    return 2 * len(ends) + n


def hoops(height):
    n, length = levels(height), pm.ceil_mm(math.pi * (ROUND - 2 * COVER - HOOP) + RING_LAP, 25)
    return dict(n=n, L=length, kg=kg(n, length, HOOP))


def rectangle():                                        # ACI 318-25 25.7.2.3: no bar over 150 mm clear from a tied one
    x, y = LONG - 2 * COVER - 2 * HOOP - BAR, SHORT - 2 * COVER - 2 * HOOP - BAR
    clear = [x / (ON_LONG - 1) - BAR, y / (ON_SHORT - 1) - BAR]
    assert min(clear) > 150                             # so every bar needs a tie's corner or a cross tie
    return dict(x=x, y=y, clear=clear, cross=(ON_LONG - 2) + (ON_SHORT - 2), bars=2 * (ON_LONG + ON_SHORT) - 4)


if __name__ == "__main__":
    for h in sorted(set(HEIGHTS)):
        print(h, lap(h, 0), lap(h, middle(h)), whole(h), hoops(h))
    print(rectangle(), COUNT * pm.math.pi * BAR**2 / 4 / (math.pi * ROUND**2 / 4))

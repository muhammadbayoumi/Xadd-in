"""RebarX v0.1, piles: an independent model of the bar schedule, and the generator of the core's test vectors.

It is written apart from the C# core (modules/rebarx/mbi.rebarx.core) and shares no code with it. The vector file
tests/RebarX.Core.Tests/vectors/pile_schedule.json is this script's output, committed unchanged, and the core
must reproduce it. The study and its records: muhammadbayoumi/Xadd-in#231.

Units: mm for every length and bar size. Zones are measured down from the top of the cage.

    python -I tools/rebarx/pile_model.py                  prints the workbook check and the example pile
    python -I tools/rebarx/pile_model.py --vectors FILE   writes the vector file

The rules of v0.1, as this model and the core both apply them:
- one lap per bar type, in bar diameters (the project's number), or where it is blank the code's for the project's steel and
  concrete (#1368, #1527, #1800; lap_mm); stock bars of one length;
- the spiral is wound on the longitudinal bars, so the largest spiral bar sets the cage: inner diameter
  Di = D - 2 cover - 2 ds_max; a spiral zone of bar ds has centre-line Di + ds and outside diameter A = Di + 2 ds
  (BS 8666:2005 shape 77: A, B the pitch, C the turns); one turn is the exact helix sqrt((pi dc)^2 + B^2), the 2005
  Table 3 length for B > A/5;
- each spiral zone is its own run of bars (the owner's answer on #231); the spiral's top zone and its bottom zone each
  take 1.5 extra turns for that end, and a change of pitch is no end (the SpiralEndTurns option, #231
  issuecomment-7550283817); where two spiral zones meet, one runs on by a spiral lap, measured along its bar (#1214
  issuecomment-7890592237): with one bar the lower zone starts a lap up, and where the bar size changes the lap's bar and
  side are the longitudinal bars' (BarPastSizeChange);
- longitudinal bars of size dl sit on the circle Di - dl; each zone has its own count and bar (#231
  issuecomment-7517656844). Bar line i runs wherever a zone has more than i bars: where it stops above the cage
  bottom it ends at the end of its last zone, as the design drawing gives it, or runs past it one lap of its own bar
  or a typed length (the BarsPastZoneChange option, #1494 -7954944071: «A · عند حد الـ zone (موصى به)»); a typed
  length is 0 to 5000 mm (V-01, the session's own range), read only when chosen, when a blank one is refused too, and
  refused while read it stops the longitudinal bars, and the rings where the size changes, of every type whose count
  drops. Added bars start at the zone top by default or one lap above by choice (#1511). A same-size bar whose
  two ends would be less than a lap apart continues across the intervening zones (#1618, #1716). Z-04 reports
  the entered and actual counts. Where the bar size changes the line ends and goes on in the
  new size, lapped by the larger bar's lap: the larger or the smaller bar runs on by it into the other's zone, down or
  up (BarPastSizeChange, the owner's answer on #1558), and the other stops at the change; no run starts above the top, but for the projection below, or
  ends past the bottom. The options left blank take the first choice;
- a zone may bundle its bars, 2 or 3 to a bundle side by side (#1501, the owner's «A · حزم بوصلات متخالفة (موصى به)»,
  #1494 -7955087371): its count is still the number of bars, and its places are count / bundle. The bars are placed
  bundle rank by rank: bar line i of a zone with P places is the (i // P)th bar of the bundle at place i % P. Where
  two neighbouring zones meet and either bundles, Z-03 warns if a continuing bar would have to move or change size.
  Continuing bars keep their places and a size change uses the usual lap (#1579). The bars lap level at cage joints. Inside a cage a bundle's bar after its first is staggered when stock allows it: its run's first stock bar ends one stagger,
  rounded down to the step, above where the bar before it in the bundle ends its own, 1.3 laps (EN 1992-1-1
  §8.9.3(3), the default) or one lap (ACI 318-19 §25.6.1.7) (the BundleLapStagger option); where such a bar starts
  below the top, its first stock bar ends where the bars of its rank end, counted from the top of the run of the
  bundle's first bar, more than a lap below its own top;
- S-01 keeps continuing places spread around the circle when the count drops and fills existing spaces when
  singles are added (#1692). It checks each zone's bar or bundle width and
  every lap, where a bar line's pieces overlap (a stock-length lap, or the lap where the bar size changes), with
  every bar there: each place's bars as one bar as wide as they are together, or each bar alone (the LapClearSpacing
  option). With the default minimum of 100 mm, a known maximum aggregate size up to 20 mm allows 80 mm along laps;
- the first ring and spiral turn start 75 mm below the pile head by default (ACI MNL-66(20), FND-150 item 9).
  Clearing transverseBelowHead starts them at 0 with Z-11. Z-01 always checks coverage from 0. A zone ending
  at the first level can hold a ring but no turn. Even rings are spread from that level;
- rings sit inside the longitudinal bars, centre-line Di - 2 dl - dr, cut length pi dcr + one lap, dl being the
  largest bar present where the ring sits (where two sizes lap, the larger); a ring zone's rings run from its top at
  its spacing with a ring at its bottom where the spacing leaves none (but none at the cage's end where little is left there,
  Z-13, #298), or evenly with a ring at each end, or from its
  top alone (the RingDistribution option); a ring at a zone boundary is counted once, with the zone above; a ring
  zone has a mark for each stretch of one largest bar its rings sit in; under BS 8666:2020 (the BarShapeReference
  option, #1555) a ring's cut length takes 25 mm more, before the step rounds it;
- a run longer than a stock bar is cut into stock bars lapped by one lap, full stock bars from the run's top and the
  last bar, taking the rest, at its bottom;
- the cutting notices, each Info (#1447, the owner's «Build as proposed (Rec.)», issuecomment-7950120655): a run cut
  from more than one stock bar gets K-04 when its last bar, as cut, is two laps long or less, so half of it or more is
  lap, else K-06, with where each lap runs (a staggered bundle bar's run names its first bar, its whole stock bars and
  its last, #1501); and where its last bar's lap with the bar above it in its run has a third
  bar beside it, on some bar line, the run gets K-05 once: the overlap that starts highest, then the shorter, then the
  third bar first in mark order (#1447's row B is a run's last bar: a full bar's lap is left to S-01). K-04 suggests,
  for a run whose every bar line changes size at a zone's end, the upper bars running down, how far to raise that lap
  so the run is cut from one stock bar fewer, the zones' Lengths as typed (the owner's lap rise, #1447 -7965792946, as a
  suggestion, -7965930660): by the run's length past where its last bar but one ends, a stock bar for a run of two,
  rounded up to the step, at most the whole lap, and not so far that the lap starts at the cut-off or above it
  (lap_rise). The type built again so gives the change in its kg a pile, and each other run the rise cuts from more
  stock bars is named (question 3, -7958877657; #1595's review), with the stock bars it then takes; there is none where
  the rise would cut another run that ends at that lap from fewer whole stock bars (the owner's answer, #1447
  -7979059092). A run whose lines stop or reach the cage bottom, past its zone end too (#1547), gets none;
- the schedule rounds as its bar-shapes reference says, or not (the RoundAsCode box, ticked in a new project; #1556,
  the owner's answers issuecomment-7964274316 and -7964322326, in the place of #670's 25 or 1 mm). Ticked, cut lengths
  are rounded up to a multiple of 25 mm (BS 8666:2005 7.1) and the bending dimensions to 5 mm (its Figure 1): a ring's
  A down, so it stays inside the bars (976 is 975); a spiral's A up, so it still goes round them; a pitch down, so the
  turns are never further apart than the zone says, but left as given where that would take it to the bar or below
  (its check asks only that it be more than the bar); a ring's lap up, so it is never short. A straight bar's A is its
  length; a helix's turns and length, and a ring's centre line and length, follow from the rounded A and B. Not
  ticked, cut lengths are rounded up to the whole mm and no dimension is rounded. A bar's count is cut at the whole
  mm, whatever the step; a stock length that is not a whole number of steps is refused (V-01, with the step; #697
  issuecomment-7833210681): it stops every bar of every type, and S-01 at the laps then finds only the laps where the
  bar size changes;
  weight is rho pi (d / 1000)^2 / 4 kg per metre, rho = 7850 kg/m^3 (the owner's exact formula, #1024; the workbook
  took d^2 / 162);
- the inputs sit on levels, the project's preferences first (#310 issuecomment-7747486697): a type whose cover is left
  out takes the preferences' cover; a type with rows in the piles table has as many piles as it has rows there, with or
  without coordinates and levels, and a number typed for it that differs is warned (P-06); a type with no rows has the
  number typed for it;
- the piles table is also for the shop drawing: a type whose piles it gives coordinates for (x and y, both finite) in
  another number than its piles is warned (P-04), a type with no coordinates at all is not;
- each pile's levels hold its type's cage: a toe above the cut-off, or a cage whose length plus its bottom cover is more
  than cut-off - toe (levels in m), is warned (P-05); a pile whose levels are not both given is not checked;
- the bottom cover, the clear distance from the cage's bottom to the toe (#1304): a type's own, or the preferences',
  which takes 75 mm when blank; each must be 0 to 500 mm (V-01, the preferences' checked once when a type takes it), and
  a refused one stops only P-05's cage check of its types;
- a type's piles are one length, cut-off - toe: piles of more than one length are warned once for the type, each length
  with its number of piles, from the shortest (P-07, #592: «طول الخازوق (مُوصى به)»);
- the longitudinal bars project into the pile cap (#788 item 3, the owner's «اوافق على الموصى» on #660
  issuecomment-7834487602): each run that starts at the top of the cage, the cut-off, starts the project's projection,
  in bar diameters or mm, above it, and the longer run is cut from stock bars again (#344, "split that run into
  stock pieces again"); a blank uses tension development length from the cut-off. A typed zero projects nothing.
  The cage's top stays the zones' origin;
- the pile caps (#788, the owner's «جدول Pile caps (مُوصى به)», issuecomment-7836615841): the piles table names each
  pile's cap, the caps table gives each cap its thickness once, and Settings the embedment of the piles' heads in their
  caps (blank is none). A cap row with no name is warned and left out (C-01); rows that share a name, trimmed and
  ignoring case, are warned once and the first counts (C-02); each named row's thickness must be above 0 and at most
  10000 mm, and the embedment 0 to 1000 mm (V-01, the session's own ranges), a refused value stopping no bar; a pile
  naming a cap the table lacks is warned and stands under none (C-03). A type's piles under caps of more than one
  thickness are warned, each thickness with its piles, from the thinnest (C-04, P-07's shape); the type's cap is the
  thickness most of its piles stand under, of two as common the one whose first pile comes first, with the embedment;
  none when no pile has a thickness, or the embedment is refused;
- #1132's inputs (#1488), held and read by nothing yet: Settings gives the CSL tubes' diameter (10 to 200 mm) and
  height above the cut-off (0 to 3000 mm), the spacers' fewest per level (1 to 12, whole) and level spacing (500 to
  6000 mm), the over-casting (0 to 3000 mm), the position tolerance (0 to 500 mm) and the verticality tolerance's N
  (10 to 1000); a type its CSL tube count (0 to 16, whole); a pile its working platform level (a level's range, m). A
  typed value out of its range is refused (V-01, the session's own ranges around the owner's values) and stops nothing;
  a blank one takes its default.
"""
import json
import math
import re
import sys

TOL = 1e-6          # mm: positions closer than this are one; a length this close above a step is that step
# Each bar-shapes reference's steps while the schedule rounds as it says (#1556): cut lengths up to the first, mm,
# dimensions to the second. 25 mm: BS 8666:2020 7.2 and 2005 7.1; 5 mm: 2020 7.2 and 2005 Figure 1. Not ticked,
# (1, 0): the whole mm, no dimension.
STEPS = {"Bs8666Of2020": (25, 5), "Bs8666Of2005": (25, 5)}
# The BarShapeReference option (#669, #1555): each reference's shape codes; the first is the default, a new project's
# (#1555 -7963703376). BS 8666:2005 Table 3: 00 straight, 77 a helix, 75 a lapped circle (A the outside diameter, B the
# lap, L = pi (A - d) + B); BS 8666:2020 Table 5 keeps the three codes and adds 25 mm to 75's L (RING_EXTRA, mm).
SHAPE_CODES = {"Bs8666Of2020": {"straight": "00", "helix": "77", "ring": "75"},
               "Bs8666Of2005": {"straight": "00", "helix": "77", "ring": "75"}}
RING_EXTRA = {"Bs8666Of2020": 25.0, "Bs8666Of2005": 0.0}
SCHEMA = "rebarx-pile-vectors/31"
# The BundleLapStagger option (#1501): the stagger between the laps of a bundle's bars, in laps; the first is the default.
BUNDLE_STAGGER = {"OnePointThreeLaps": 1.3, "OneLap": 1.0}
RHO = 7850.0           # kg/m^3: the steel's density, the owner's exact formula (#1024)
# #1132's inputs in Settings (#1488): the field, its range and whether it is whole; V-01 refuses a typed value outside.
MODEL_FIELDS = (("CslTubeDiameter", 10.0, 200.0, False), ("CslAboveCutOff", 0.0, 3000.0, False),
                ("SpacerFewest", 1.0, 12.0, True), ("SpacerSpacing", 500.0, 6000.0, False),
                ("OverCasting", 0.0, 3000.0, False), ("PositionTolerance", 0.0, 500.0, False),
                ("VerticalityTolerance", 10.0, 1000.0, False))
ROLES = ("longitudinal", "spiral", "ring")


def kg_per_m(d):
    """The owner's exact formula (#1024): rho pi (d / 1000)^2 / 4 kg per metre. The workbook took d*d/162 (cell P45)."""
    return RHO * math.pi * (d / 1000.0) ** 2 / 4.0


def ceil_mm(x, step=1):
    """A length rounded up to a multiple of `step` mm; a length within TOL above a multiple is that multiple."""
    return int(math.ceil((x - TOL) / step)) * step


def pieces(total, stock, lap, step=1):
    """Cuts a run of `total` mm from `stock` bars lapped by `lap`: (bars, full stock bars, last bar's length rounded
    up to `step`).

    The count uses TOL, in mm, like every position; when the division loses an excess the subtraction keeps, the last
    bar would be longer than its stock, and one bar more is taken."""
    if total <= stock + TOL:
        return 1, 0, ceil_mm(total, step)
    n = int(math.ceil((total - lap - TOL) / (stock - lap)))
    last = total - (n - 1) * (stock - lap)
    if ceil_mm(last) > ceil_mm(stock):
        n += 1
        last = total - (n - 1) * (stock - lap)
    return n, n - 1, ceil_mm(last, step)


def floor_mm(x, step=1):
    """A length rounded down to a multiple of `step` mm; a length within TOL below a multiple is that multiple."""
    return int(math.floor((x + TOL) / step)) * step


# The end the full stock bars start from (#1222, the FullStockBars option), set by schedule for its case.
# "step" is the step of the cut lengths and "uncut" the longest lap that stopped a cut (#2190).
CUT = {"bottom": False, "step": 1, "uncut": 0}


def uncut_lap(a, b, stock, lap, first=None):
    """The lap that stops the cut of a run from its top, mm; 0 where none does."""
    CUT["uncut"] = 0
    top_cut(a, b, stock, lap, first)
    return CUT["uncut"]


def stock_pieces(a, b, stock, lap, first=None):
    """The run from `a` to `b` cut as its bars are, as (from, to), top down. From the bottom it is the cut from the top of the
    pile turned over, each level x at -x, and turned back; `first` is then the lowest bar's length."""
    if not CUT["bottom"]:
        return top_cut(a, b, stock, lap, first)
    return [(0.0 - y, 0.0 - x) for x, y in reversed(top_cut(-b, -a, stock, getattr(lap, "turned", lap), first))]


def as_cut(a, b, stock, lap, first=None):
    """stock_pieces in the order they are cut, the run's shorter bar last."""
    return stock_pieces(a, b, stock, lap, first)[::-1 if CUT["bottom"] else 1]


class TurnedLaps:
    """MainLaps of the pile turned over."""

    def __init__(self, laps):
        self.laps = laps

    def on(self, bar, start, end):
        lap = self.laps.on(bar, -end, -start)
        return getattr(lap, "turned", lap)

    def ending(self, bar, end):
        return self.laps.starting(bar, 0.0 - end)


def top_cut(a, b, stock, lap, first=None):
    """The run from `a` to `b` cut from its top, as (from, to): full stock bars from its top, each lapped by the next,
    the last at its bottom; with `first`, a staggered bundle bar's run, its first bar is `first` long and the rest is
    cut so from that bar's lap (#1501). The core's StockPieces: lap_spacing and cutting_notices both read it (#1492's
    gate)."""
    if callable(lap):       # the lap depends on where it stands (MainLaps.on, #1580)
        cut, end = [], a + (stock if first is None else first)
        while first is not None or b - a > stock + TOL:
            cut.append((a, end))
            length = lap(end)
            if floor_mm(stock - length, CUT["step"]) < CUT["step"]:       # as long as the stock bar: no next bar reaches further (#2190)
                CUT["uncut"] = max(CUT["uncut"], length)
                a = end
                break
            a, first = end - length, None
            end = a + stock
        return cut + [(a, b)]
    if first is not None:
        return [(a, a + first)] + top_cut(a + first - lap, b, stock, lap)
    n = pieces(b - a, stock, lap)[0]
    return [(a + j * (stock - lap), b if j == n - 1 else a + j * (stock - lap) + stock) for j in range(n)]


def bundle_of(z):
    """A longitudinal zone's bars per bundle: a blank is 1, single bars (#1501)."""
    return int(z.get("bundle") or 1)


def first_piece(a, b, anchor, rank, stock, lap, stagger, step):
    """The length of the first stock bar of a bundle's bar of `rank` (1 for its second bar) whose run goes from `a` to
    `b` (#1501). Each rank's bars end their first stock bar one stagger, rounded down to `step`, above the rank before
    it, counted from the top of the run of the bundle's first bar, at `anchor`, whose first stock bar is a full one; a
    stock bar less its lap further on, the next rank's laps follow. The first bar ends at the first such end more than
    a lap below `a`. None when the run is one bar, or the lap leaves no room to cut it (K-01's half a stock bar)."""
    lap_at, lap = (lap, lap.longest) if callable(lap) else (None, lap)
    if b - a <= stock + TOL or not lap < stock / 2:
        return None
    firsts = [float(stock)]
    for _ in range(rank):
        firsts.append(float(floor_mm(firsts[-1] - stagger, step)))
    p = stock - lap
    end = anchor + firsts[rank]
    if lap_at:              # the same ends, each as far above an end of the bundle's first bar, whose laps differ (#1580)
        above, end = float(stock) - firsts[rank], anchor + stock
        while end - above <= a + lap_at(end - above) + TOL:
            end += stock - lap_at(end)
        # The anchor's pitch can be longer than this run's when the lap length changes.
        return min(float(stock), end - above - a)
    n = math.floor((a + lap - end + TOL) / p) + 1
    return end + n * p - a


def bundle_stretches(bars):
    """Group staggered runs by overlap, including touching runs and chains of overlaps (#1726)."""
    stretches, end = [], -math.inf
    for i in sorted((i for i, bar in enumerate(bars) if bar[4] is not None), key=lambda i: bars[i][1]):
        _, a, b, _, _ = bars[i]
        if a >= end + TOL:
            stretches.append(set())
        stretches[-1].add(i)
        end = max(end, b)
    return stretches


def bundle_firsts(bars, stock, lap_of, stagger, step, joints=()):
    """Find immovable joins in line order before separating the stretches. Plain runs accompany every stretch."""
    fixed = [(line, [(a, min(end, b) - a)]) for (before, _, end, *_), (line, a, b, *_) in zip(bars, bars[1:])
             if line == before and a + TOL < min(end, b)]

    def score(runs, cuts):
        """Compare movable laps with other lines once, always using measured joints."""
        laid, worst, total, count = list(fixed), 0.0, 0.0, 0
        for (line, a, b, d, _), first in zip(runs, cuts):
            laps = inside_laps(a, b, stock, lap_of.on(d, a, b), first, joints)
            for x, own in laps:
                for y, other in (lap for beside, found in laid if beside != line for lap in found):
                    upper = own if x < y else other
                    short = max(0.0, upper + (stagger - 1.0) * max(own, other) - abs(x - y))
                    worst = max(worst, short)
                    total += short
            laid.append((line, laps))
            count += len(laps)
        return round(worst, 3), round(total, 3), count

    firsts = [None] * len(bars)
    for stretch in bundle_stretches(bars):
        indices = [i for i, bar in enumerate(bars) if bar[4] is None or i in stretch]
        runs = [bars[i] for i in indices]
        cuts = bundle_stretch(runs, stock, lap_of, stagger, step, fixed, joints)
        if fixed and (measured := score(runs, cuts))[0] > TOL:
            unmeasured = [(line, [(a, 0.0)]) for line, [(a, _)] in fixed]
            previous = bundle_stretch(runs, stock, lap_of, stagger, step, unmeasured, joints)
            if score(runs, previous) <= measured:
                cuts = previous
        for i, cut in zip(indices, cuts):
            if i in stretch:
                firsts[i] = cut
    return firsts


def inside_laps(a, b, stock, lap, first, joints):
    cut = top_cut(a, b, stock, lap, first)
    return [(below[0], above[1] - below[0]) for above, below in zip(cut, cut[1:]) if all(abs(above[1] - x) > TOL for x in joints)]


def bundle_stretch(bars, stock, lap_of, stagger, step, fixed, joints, plain=True):
    """The first stock bar of each run at one place, as first_piece gives it, or None where the run is cut plainly, a
    whole stock bar first (#1624, the owner's «A · نقطّعه عادي (موصى به)» and «A · نقصّر أول قطعة في التالت (موصى به)»).
    `bars` are one stretch's runs and the plain runs as (line, a, b, bar, grid), the bundle's first bar first.
    `grid` is the run's first_piece. Each is cut in turn so that its laps start a stagger or more from every lap of the bars before it in the bundle, as they
    are cut, and from every lap between two runs of another of its bars, where that bar changes size or comes back, which
    no cut moves. When lap lengths change, try a grid-first pass and then refit the suffix with one
    earlier choice changed (#1846)."""
    def apart(upper, lower):
        """From the start of a lap to the start of the one below: the upper lap, and the stagger's part past one lap of the
        longer (#1580); a stagger of equal laps."""
        return stagger * upper if upper >= lower else upper + (stagger - 1.0) * lower

    def options(run, laid):
        line, a, b, d, grid = run
        if grid is None:
            yield None
            return
        lap = lap_of.on(d, a, b)
        others = [y for other, ys in laid if other != line for y in ys]

        def clears(length):
            return all(abs(x - y) >= (stagger * own if not other else apart(own, other) if x < y else apart(other, own)) - TOL
                       for x, own in inside_laps(a, b, stock, lap, length, joints) for y, other in others)

        if plain and clears(None):
            yield None
        if clears(grid):
            yield grid
        # The longest that clears has a lap just a stagger above one of theirs.
        if callable(lap):       # back up the run from that lap, each lap as long as it is where it stands (#1580)
            near, tried = set(), [(y - apart(own, other), own) for y, other in others for own in lap.lengths]
            tried += lap.jumps(step)
            while tried:
                top, own = tried.pop()
                end = top + own
                if end <= a or lap(end) != own:
                    continue
                near.add(float(floor_mm(end - a, step)))
                tried += [(end - stock, above) for above in lap.lengths]
            near = {x for x in near if x > lap(a + x) + TOL}
        else:
            p = stock - lap
            near = {float(floor_mm(y - apart(lap, other) + lap - a - n * p, step))
                    for y, other in others for n in range(math.ceil((b - a) / p) + 1)}
            near = {x for x in near if x > lap + TOL}
        yield from (x for x in sorted(near, reverse=True) if x < stock and x != grid and clears(x))

    def choose(prefix):
        laid, selected = list(fixed), []
        for i, run in enumerate(bars):
            line, a, b, d, _ = run
            if i < len(prefix):
                first = prefix[i]
            else:
                choices = options(run, list(laid))
                first = next(choices, False)
                if first is False:
                    break
                if not prefix:
                    remaining.append(choices)
            selected.append(first)
            laid.append((line, inside_laps(a, b, stock, lap_of.on(d, a, b), first, joints)))
        return selected

    remaining = []
    cuts = choose([])
    if len(cuts) == len(bars):
        return cuts
    if plain:
        if any(callable(lap_of.on(d, a, b)) for _, a, b, d, _ in bars):
            return bundle_stretch(bars, stock, lap_of, stagger, step, fixed, joints, plain=False)
    else:
        for i in reversed(range(len(cuts))):
            if bars[i][0] == bars[len(cuts)][0]:
                continue
            for other in remaining[i]:
                changed = choose(cuts[:i] + [other])
                if len(changed) == len(bars):
                    return changed
    return [bar[4] for bar in bars]


def own_first(first, full, stock, step):
    """Whether a run's staggered first stock bar has a mark of its own (#1501): not where it is cut as long as a whole
    stock bar, rounded up to `step`, and the rest of its run takes `full` whole stock bars too; it is one of them, under
    their mark, so no two marks are one bar, and its place and its laps stay where the stagger puts them (#1582's
    review)."""
    return first is not None and not (full and ceil_mm(first, step) == ceil_mm(stock, step))


def same_first(one, other):
    return one is None and other is None or one is not None and other is not None and abs(one - other) < TOL


def group_order(g):
    """Runs from the top first, the longest first, the larger bar first, the longest first bar first: a projection into
    the cap is ordered as starting at the top, so it renumbers no mark (#808), and a run whose first bar is a full
    stock bar comes before a staggered one (#1501). Two alike but for where they start in the cap: the higher first (#1222)."""
    return max(0.0, g[0]), -g[1], -g[2], -(g[4] if g[4] is not None else math.inf), g[0]


def bundle_changes(zones, mark):
    """Z-03 (#1579): warn about bundle alignment and size changes while keeping the bars."""
    found = []
    for above, below in zip(zones, zones[1:]):
        ba, bb = bundle_of(above), bundle_of(below)
        if ba == 1 and bb == 1:
            continue
        ca, cb = int(above["count"]), int(below["count"])
        if above["bar"] != below["bar"]:
            problem = "size"
        elif ca // ba != cb // bb and min(ca, cb) > min(ca // ba, cb // bb):
            problem = "places"
        else:
            continue
        found.append(issue("Z-03", "Warning", type=mark, problem=problem, above=ca, aboveBundle=ba, below=cb,
                           belowBundle=bb, **{"from": below["from"]}))
    return found


def workbook_spiral(D, c, d, B, dist, L, lap_phi):
    """The workbook's own formulas (sheet 'Shape Code 77'), cell by cell, kept as the record of what it computes."""
    A = D - c - c                                      # D28
    turns_per_bar = L / (math.pi * (D - c - c - d))    # D30 simplifies to this
    H = round((L * B) / (math.pi * (D - c - c - d)))   # D33
    lap = lap_phi * d                                  # D25
    n_cell = 1 if dist <= H else 1 + math.floor(((L * dist / H) - lap) / (L - lap))   # D38
    one = int((dist / H) + (((dist / H) - 1) * lap) / L) <= 0                         # the IF in M45..O46
    if one:
        bbs = [(1, math.ceil(dist * (L / H)))]
    else:
        k = math.floor(((L * dist / H) - lap) / (L - lap))
        bbs = [(k, L), (1, math.ceil((L * dist / H) + k * lap - k * L))]
    return dict(A=A, C=turns_per_bar, H=H, lap=lap, D38=n_cell, bbs=bbs)


def key(mark):
    return mark.strip().upper()


def has_coordinates(pile):
    """P-04 counts a pile's coordinates when its x and y are both given and finite."""
    x, y = pile.get("x"), pile.get("y")
    return x is not None and y is not None and math.isfinite(x) and math.isfinite(y)


def kinds(values):
    """P-07's and C-04's kinds of a type's per-pile values: from the smallest, a value within TOL of the first, smallest,
    of the current kind is that kind. Each kind is [first value, piles, index of its first pile in values]."""
    found = []
    for first, value in sorted(enumerate(values), key=lambda f: f[1]):
        if found and value - found[-1][0] <= TOL:
            found[-1][1] += 1
            found[-1][2] = min(found[-1][2], first)
        else:
            found.append([value, 1, first])
    return found


def kinds_data(mark, count_key, value_key, found):
    """The data of P-07 and C-04: the type, the number of kinds, then each kind's first value and piles."""
    data = {"type": mark, count_key: len(found)}
    for i, (value, n, _) in enumerate(found, 1):
        data["%s%d" % (value_key, i)], data["piles%d" % i] = value, n
    return data


def issue(rule, severity, **data):
    return {"rule": rule, "severity": severity, "data": data}


def refuse(issues, value, lo, hi, whole, **data):
    """V-01 on a typed value that stops nothing (#1488): a blank one, None, is not checked."""
    if value is None or (lo <= value <= hi and (not whole or value == math.floor(value))):
        return
    extra = {"whole": "true"} if whole else {}
    issues.append(issue("V-01", "Warning", value=value, min=lo, max=hi, **data, **extra))


def usable(case):
    """The project as it can be scheduled, and the Warnings of what was taken in place of what was typed (#1839, the owner's
    rule: a finding warns and the bars are still made; the spec, issuecomment-7991362830). A setting that cannot be used is
    read as blank, a stock length off the step goes down to it, a cover or a lap over its range is used as typed, a cover
    that is none is the project's, a count that is not whole goes up, bars per bundle that do not fit are laid single, and a
    zone past the cage's end retains its length."""
    s, found = dict(case["preferences"]), []

    def took(value, used, lo, hi, whole=False, above=False, **data):
        extra = dict(({"whole": "true"} if whole else {}), **({"above": "true"} if above else {}))
        found.append(issue("V-01", "Warning", value=value, min=lo, max=hi, used="blank" if used is None else used, **data, **extra))
        return used

    if s.get("transverseBelowHead") is not None and not isinstance(s["transverseBelowHead"], bool):
        took(-1, 1, 0, 1, whole=True, field="TransverseBelowHead")
        s["transverseBelowHead"] = True
    step = steps(s)[0]
    stock = s["stockLength"]
    if not 1000.0 <= stock <= 30000.0:
        s["stockLength"] = took(stock, 12000.0, 1000.0, 30000.0, field="StockLength")
    elif abs(stock / step - round(stock / step)) * step > TOL:
        s["stockLength"] = float(math.floor(stock / step) * step)
        found.append(issue("V-01", "Warning", field="StockLength", value=stock, step=step, used=s["stockLength"]))
    for name, role in (("lapLongitudinal", "longitudinal"), ("lapSpiral", "spiral"), ("lapRing", None)):
        lap = s[name]
        if lap is not None and not 0.0 <= lap <= 200.0:
            # Over the range, K-01 judges the main bars' and the spiral's against the stock; a ring's is read as blank.
            keep = role is not None and lap > 200.0
            works = keep and (not case[role] or any(cuts(s, lap * z["bar"]) for z in case[role]))
            took(lap, lap if works else None, 0.0, 200.0, field=name[0].upper() + name[1:])
            s[name] = lap if keep else None
    if not 0.0 <= s["minClearSpacing"] <= 1000.0:
        s["minClearSpacing"] = took(s["minClearSpacing"], 100.0, 0.0, 1000.0, field="MinClearSpacing")
    fixed = s.get("projectionUnit") == "Millimetres"
    maximum = 12000.0 if fixed else 200.0
    if s.get("projection") is not None and not 0 <= s["projection"] <= maximum:
        s["projection"] = took(s["projection"], 0, 0, maximum, field="Projection", **({"unit": "mm"} if fixed else {}))
    length = s.get("spiralIntoCapLength")
    if length is not None and not 0 < length <= 12000:
        s["spiralIntoCapLength"] = took(length, None, 0, 12000, above=True, field="SpiralIntoCapLength")
        if not s.get("spiralIntoCap"):                  # nothing uses it while the box is off (#2416)
            found[-1]["data"]["used"] = "unused"
    for name, hi in (("maxLiftedCageLength", 200000.0), ("embedment", 1000.0)):
        if s.get(name) is not None and not 0.0 <= s[name] <= hi:
            s[name] = took(s[name], None, 0.0, hi, field=name[0].upper() + name[1:])
    length = s.get("barsPastZoneChangeLength")          # #1500: blank or refused while read, the bars that stop run none
    if (length is not None or s.get("barsPastZoneChange") == "TypedLength") and not (length is not None and 0.0 <= length <= 5000.0):
        s["barsPastZoneChangeLength"] = took("NaN" if length is None else length, 0.0, 0.0, 5000.0, field="BarsPastZoneChangeLength")

    types = []
    for t in case["types"]:
        cover = t.get("cover")
        if cover is not None and not 0.0 <= cover <= 500.0:
            t = dict(t, cover=took(cover, cover if cover > 500.0 else s["cover"], 0.0, 500.0, type=t["mark"].strip(), field="Cover"),
                     coverRefused=cover < 0.0)
        types.append(t)
    out = dict(case, preferences=s, types=types)
    for role in ROLES:
        out[role] = []
        for row, z in enumerate(case[role]):
            z, mark = dict(z, row=row), z["type"].strip()
            if 0.0 < z["bar"] < 4.0:
                took(z["bar"], z["bar"], 4.0, 60.0, type=mark, field="Bar")
            if role == "longitudinal":
                count = z["count"]
                if z["count"] != math.ceil(z["count"]):
                    z["count"] = took(z["count"], math.ceil(z["count"]), 1.0, 1000.0, whole=True, type=mark, field="Count")
                bundle = z.get("bundle")
                if bundle is not None and bundle not in (1, 2, 3):
                    z["bundle"] = took(bundle, 1, 1.0, 3.0, whole=True, type=mark, field="BarsPerBundle")
                elif bundle is not None and z["count"] % bundle:
                    found.append(issue("V-01", "Warning", type=mark, field="Count", value=count, bundle=bundle, used=1))
                    z["bundle"] = 1
                up = z.get("raise")
                if up is not None and not 0.0 <= up < math.inf:
                    z["raise"] = took(up, None, 0.0, 200000.0, type=mark, field="RaiseLapBy")
            out[role].append(z)
    return out, found


def cuts(s, lap):
    """A lap must leave at least 300 mm of each stock bar (#1903)."""
    return s["stockLength"] - lap >= 300.0 - TOL


def in_bundle(s, z, typed=False):
    """How much longer a zone's main lap is for its bundle (#1580): 1.2 for three bars where the lap is a blank's, one taken in
    a typed lap's place included (#1839), unless `typed` asks for the lap as typed."""
    return 1.2 if bundle_of(z) == 3 and blank_main_lap(s, z["bar"], typed) else 1.0


def blank_main_lap(s, bar, typed=False):
    lap = s["lapLongitudinal"]
    return lap is None or not typed and not cuts(s, lap * bar)


def lap_findings(s, zones, role, mark, issues, level):
    """K-03, a typed lap under 300 mm, and K-01, a lap of half a stock bar or more: Warnings (#1839). A lap leaving
    less than 300 mm takes the blank lap. Return whether the bars are left out and any replacement to check against the finished laps."""
    if role == "ring" or not zones:
        return False, None
    blank = dict(s, **{LAP_KEYS[role]: None})
    main = role == "longitudinal"
    typed = [raw_lap_mm(s, role, z["bar"]) * (in_bundle(s, z, typed=True) if main else 1.0) for z in zones]
    used = [t if cuts(s, t) else raw_lap_mm(blank, role, z["bar"]) * (in_bundle(s, z) if main else 1.0) for t, z in zip(typed, zones)]
    if min(used) < 300.0 - TOL:
        issues.append(issue("K-03", "Warning", type=mark, role=role, lap=min(used), minimum=300.0))
    if max(typed) < s["stockLength"] / 2:
        return False, None
    at = typed.index(max(typed))
    cut = all(cuts(s, u) for u in used)
    finding = issue("K-01", "Warning", type=mark, role=role, bar=zones[at]["bar"], lap=typed[at], stock=s["stockLength"])
    replacement = None
    if cut and used[at] < typed[at]:
        finding["data"]["used"] = used[at]
        if main:
            replaced = {}
            for z, length, taken in zip(zones, typed, used):
                if taken < length:
                    replaced[z["bar"]] = max(length, replaced.get(z["bar"], 0))
            replacement = finding["data"], zones[at]["bar"], replaced
    if cut and main and level:
        finding["data"]["level"] = "true"
    issues.append(finding)
    return not cut, replacement


def coverage(zones, cage, mark, role, issues, shortest, s, made=None):
    """Z-01: internal gaps or overlaps stop a role. A different final depth only warns."""
    before = len(issues)
    cursor = 0.0
    for z in zones:
        if z["from"] > cursor + TOL:
            issues.append(issue("Z-01", "Error", type=mark, role=role, problem="uncovered", **{"from": cursor, "to": z["from"]}))
        elif z["from"] < cursor - TOL:
            issues.append(issue("Z-01", "Error", type=mark, role=role, problem="overlap",
                                **{"from": z["from"], "to": min(cursor, z["to"])}))
        cursor = max(cursor, z["to"])
    broken = len(issues) > before
    if abs(cursor - cage) > TOL:
        last = max((at for z in made or zones for at in ring_positions(z, s, cage)), default=0) if role == "ring" else \
            max(z["to"] for z in made or zones)
        extra = dict(pastToe=last - shortest) if last > shortest + TOL else {}
        issues.append(issue("Z-01", "Warning", type=mark, role=role, problem="beyond" if cursor > cage else "uncovered",
                            **{"from": min(cursor, cage), "to": max(cursor, cage)}, **extra))
    return broken


# A blank lap from 20 mm with 420 steel and f'c 30, in bar diameters: the owner's 60 for a main bar, where the code's rule
# gives 58.6 (#1368), and the same for a spiral (#1800; their table has 48, and the change is put to them).
OWNERS_LARGE = {"longitudinal": 60.0, "spiral": 60.0}
LAP_KEYS = {"longitudinal": "lapLongitudinal", "spiral": "lapSpiral", "ring": "lapRing"}
# The steel grades with laps of their own, by name in capitals (#1527): yield strength, MPa, and ACI 318-25 Table 25.4.2.5's
# grade factor. The table names no 500, which takes 550's (the coordinator's ruling, -7987823010).
STEELS = {"": (420.0, 1.0), "420": (420.0, 1.0), "GRADE420": (420.0, 1.0)}
STEELS.update({name: (500.0, 1.15) for name in ("B500A", "B500B", "B500C", "B500", "500", "GRADE500")})


def steel_of(s):
    """The project's steel, (yield strength, grade factor), its name read without spaces, case or MPa; None where it is not known."""
    typed = s.get("steelGrade") or ""
    name = "".join(typed.split()).upper()
    if name.endswith("MPA"):
        name = name[:-3]
    return STEELS.get(name) if name or not typed.strip() else None


def concrete(s):
    """The cylinder strength the project's blank laps are worked out for, MPa, and how its grade was read (#1800): "blank",
    "cylinder" for a pair such as C25/30, "cube" for one number, at 0.8 of it, 35 for 45 (EN 206, Table 12), or "unread",
    which keeps 30 as a blank does."""
    text = (s.get("concreteGrade") or "").strip().upper()
    if not text:
        return 30.0, "blank"
    for unit in ("MPA", "N/MM2", "N/MM²"):
        if text.endswith(unit):
            text = text[:-len(unit)].strip()
            break
    if text.startswith("C"):
        text = text[1:].strip()
    parts = [part.strip() for part in text.split("/")]
    if len(parts) > 2 or not all(re.fullmatch(r"[0-9]+(\.[0-9]+)?", part) for part in parts):
        return 30.0, "unread"
    numbers = [float(part) for part in parts]
    if len(numbers) == 2:
        strength, how = numbers[0], "cylinder"
        if numbers[1] <= numbers[0]:
            return 30.0, "unread"
    else:
        strength, how = {45.0: 35.0}.get(numbers[0], 0.8 * numbers[0]), "cube"
    return (strength, how) if 0.0 < strength <= 100.0 else (30.0, "unread")


def projection_mm(s, zone):
    """Straight tension Ld in SI (ACI 318-25 §§25.4.2, 25.6.1), above cut-off. No credit for ties in the cap."""
    bar = zone["bar"]
    if s.get("projection") is not None:
        return s["projection"] * (1 if s.get("projectionUnit") == "Millimetres" else bar)
    fy, grade = steel_of(s) or STEELS[""]
    places, bundle, overlap = zone.get("head", (zone["count"] / bundle_of(zone), bundle_of(zone), False))
    equivalent = bar * math.sqrt(bundle)
    gap = (zone.get("inside", 0) - bar) * math.sin(math.pi / places) - bundle * bar if places > 1 else math.inf
    spaced = not overlap and zone.get("headCover", 0) >= equivalent and gap >= 2 * equivalent
    divisor = (2.1 if bar < 20 else 1.7) if spaced else (1.4 if bar < 20 else 1.1)
    ld = max(300, fy * grade * bar / (divisor * min(8.3, math.sqrt(concrete(s)[0]))))
    return math.ceil(ld * (1.2 if bundle == 3 else 1) - 1e-9)


def class_b(s, large):
    """ACI 318-25's Class B splice in whole bar diameters, for a bar from 20 mm (`large`) or under: 1.3 (Table 25.5.2.1) times
    fy x the grade factor / (1.7 or 2.1 x the root of f'c) (Table 25.4.2.3), the root no more than 8.3 (§25.4.1.4)."""
    fy, factor = steel_of(s) or STEELS[""]
    strength = concrete(s)[0]
    needed = 1.3 * fy * factor / ((1.7 if large else 2.1) * min(math.sqrt(strength), 8.3))
    return float(math.ceil(needed - 1e-9))


def lap_mm(s, role, bar):
    """The lap a bar is cut with, mm: raw_lap_mm, or, where a typed one leaves less than 300 mm, what a blank takes (K-01)."""
    lap = raw_lap_mm(s, role, bar)
    return lap if role == "ring" or cuts(s, lap) else raw_lap_mm(dict(s, **{LAP_KEYS[role]: None}), role, bar)


def raw_lap_mm(s, role, bar):
    """A bar's lap, mm. A typed one is the bar times it. A blank one is the main bars' Class B splice (class_b); a spiral's is
    that or 48 bars (§25.7.3.6), the longer; both 300 mm at least. A ring's is a small spiral bar's at every size, with
    no least length (#1368, #1527, #1800)."""
    typed = s[LAP_KEYS[role]]
    if typed is not None:
        return typed * bar
    if role == "ring":
        return max(48.0, class_b(s, False)) * bar
    multiple = class_b(s, bar >= 20.0)
    if role == "spiral":
        multiple = max(48.0, multiple)
    fy = (steel_of(s) or STEELS[""])[0]
    if bar >= 20.0 and fy == 420.0 and concrete(s)[0] == 30.0:
        multiple = OWNERS_LARGE[role]
    return max(300.0, multiple * bar)


def lap_for(s, role):
    """The lap of each bar size of one bar type, as a function of the bar."""
    return lambda bar: lap_mm(s, role, bar)


class MainLaps:
    """One pile type's main bar laps (#1580). Called with a bar, the lap of a bar alone or in a pair. A blank lap that stands
    beside three bars to a bundle, in any part, is 20 % longer (ACI 318-25 §25.6.1.5, §25.6.1.7); a pair takes no more,
    and a typed lap never changes."""

    def __init__(self, s, zones):
        self.s, self.laps = s, {}
        self.threes = []
        # Where three bars stand together: the zone, the lap above it that its third bars start by, and what they run on
        # past it.
        found = []
        for j, z in enumerate(zones):
            if bundle_of(z) != 3:
                continue
            lap, top, bottom = self.zone(z), z["from"], z["to"]
            if j and zones[j - 1]["count"] < z["count"] and s.get("addedBarsStart") == "OneLapAbove":
                top -= lap
            if j + 1 < len(zones) and zones[j + 1]["count"] < z["count"]:
                bottom += run_on(s, z["bar"], lap)
            found.append((top, bottom))
        self.threes = found

    def __call__(self, bar):
        if bar not in self.laps:
            self.laps[bar] = lap_mm(self.s, "longitudinal", bar)
        return self.laps[bar]

    def zone(self, z):
        """The lap of a zone's own bars: where a bar is added there or stops there."""
        return self(z["bar"]) * in_bundle(self.s, z)

    def beside_three(self, bar):
        """Only a blank or replaced lap takes the extra 20 % (#2444)."""
        return 1.2 * self(bar) if blank_main_lap(self.s, bar) else self(bar)

    def ending(self, bar, end):
        """The lap that ends at `end`: the longer one where it would stand in a bundle of three, in any part."""
        longer = self.beside_three(bar)
        return longer if any(end - longer < b - TOL and a < end - TOL for a, b in self.threes) else self(bar)

    def starting(self, bar, start):
        """The lap that starts at `start`, as ending."""
        longer = self.beside_three(bar)
        return longer if any(start < b - TOL and a < start + longer - TOL for a, b in self.threes) else self(bar)

    def on(self, bar, start, end):
        """The laps of a run from `start` to `end`: one length, or, where it passes bundles of three, a function of where
        the lap ends, with its two lengths and the longest."""
        if not blank_main_lap(self.s, bar) or not any(start < b - TOL and a < end - TOL for a, b in self.threes):
            return self(bar)
        def lap(level):
            return self.ending(bar, level)
        def jumps(step):
            """The laps at the levels where the length jumps, as (top, length): the last that touches a bundle of three from
            below, and the last that ends above one. A lap just a stagger off can fall in the gap between the two."""
            single, longer = lap.lengths
            return [found for a, b in self.threes for found in ((b - step, longer), (a - single, single))]
        def turned(level):          # the same laps in the pile turned over, where one ends at `level`
            return self.starting(bar, -level)
        lap.jumps = jumps
        longer = self.beside_three(bar)
        turned.jumps = lambda step: [found for a, b in self.threes for found in ((-a - step, longer), (-b - self(bar), self(bar)))]
        for each in (lap, turned):
            each.lengths = (self(bar), longer)
            each.longest = longer
        lap.turned = turned
        return lap


def bundle_lap_issues(s, zones, mark):
    """K-10: a typed lap under the one ACI asks of a bundle of three, its blank lap for the project's grades and 20 % more,
    where the stagger is ACI's one lap. One a type, for the zone whose bar asks most in diameters, then the largest bar."""
    if s["lapLongitudinal"] is None or (s.get("bundleLapStagger") or "OnePointThreeLaps") != "OneLap":
        return []
    blank = dict(s, lapLongitudinal=None)
    short = [(1.2 * lap_mm(blank, "longitudinal", z["bar"]), z["bar"]) for z in zones if bundle_of(z) == 3]
    short = [(asked / bar, bar, asked) for asked, bar in short if s["lapLongitudinal"] * bar < asked - TOL and cuts(s, s["lapLongitudinal"] * bar)]
    if not short:
        return []
    _, bar, asked = max(short)
    stock, step = s["stockLength"], steps(s)[0]     # the third bar's first piece: two laps shorter, each down to the step
    third = floor_mm(floor_mm(stock - asked, step) - asked, step)
    fits = asked < stock / 2 and third - asked >= asked - TOL
    return [issue("K-10", "Warning", type=mark, bar=bar, lap=s["lapLongitudinal"] * bar, asked=asked, stock=stock,
                  fits=str(fits).lower())]


def unstaggered(s, zones, mark, issues):
    """K-01 for a bundle (#1501): the bar sizes whose bundles' laps do not fit a stock bar a stagger apart, the last bar's
    first piece less its lap being under a stagger. Warn and cut without staggering (#1839)."""
    stock, step = s["stockLength"], steps(s)[0]
    ratio = 1.0 if s.get("bundleLapStagger") == "OneLap" else 1.3
    quiet = any(raw_lap_mm(s, "longitudinal", z["bar"]) * in_bundle(s, z, typed=True) >= stock / 2 for z in zones)    # said for the lap itself
    tight = []
    for z in zones:
        bundle = bundle_of(z)
        lap = lap_mm(s, "longitudinal", z["bar"]) * in_bundle(s, z)
        first = stock
        for _ in range(bundle - 1):
            first = floor_mm(first - ratio * lap, step)
        if bundle > 1 and first - lap < ratio * lap - TOL:
            tight.append((lap, bundle, z["bar"]))
    if tight and not quiet:
        lap, bundle, _ = max(tight)
        issues.append(issue("K-01", "Warning", type=mark, role="longitudinal", lap=lap, stock=stock, bundle=bundle, stagger=ratio * lap))
    return {bar for _, _, bar in tight}


def grade_issues(s):
    """K-07 to K-09: the grades used for automatic projection or blank laps (#1527, #1800)."""
    if s.get("projection") is not None and all(s[name] is not None for name in LAP_KEYS.values()):
        return []
    found = []
    steel, typed = (s.get("steelGrade") or "").strip(), (s.get("concreteGrade") or "").strip()
    if steel_of(s) is None:
        found.append(issue("K-07", "Warning", grade=steel, steel=420.0))
    strength, how = concrete(s)
    if how == "unread":
        found.append(issue("K-08", "Warning", grade=typed, problem="unread", concrete=strength))
    elif strength < 17.0:
        found.append(issue("K-08", "Warning", grade=typed, problem="low", concrete=strength, least=17.0, cube=str(how == "cube").lower()))
    elif how == "cube":
        found.append(issue("K-09", "Warning", grade=typed, concrete=strength))
    return found


def run_on(s, bar, lap):
    """How far a bar that stops where a zone has fewer bars runs past the end of its last zone, mm (#1494): none by
    default, one lap of its own bar, or the typed length."""
    mode = s.get("barsPastZoneChange") or "None"
    if mode == "OneLap":
        return lap
    if mode == "TypedLength":
        return s["barsPastZoneChangeLength"]
    return 0.0


def size_change_lap(s, lap_of, above, below, up=None):
    """The lap where the bar size changes from zone `above` to zone `below`: the larger bar's, whichever runs on (#1558). The
    walk and K-04's suggestion both read it, as the core's SizeChangeLap. It stands below the change where the upper bar
    runs on, else above it, and is longer where it meets a bundle of three there (#1580). `up` is how far it is raised,
    else what the zone above raises it by (#1628)."""
    bar = max(above["bar"], below["bar"])
    if runs_on(s, above["bar"], below["bar"]) == "upper":
        return lap_of.starting(bar, above["to"] - (above.get("up", 0.0) if up is None else up))
    return lap_of.ending(bar, below["from"])


def raised_laps(zones, s, mark, over=None):
    """#1628: how far each longitudinal zone, as laid, raises the lap at its end, mm, and K-18 for a zone's own `raise` that is
    not used as typed. Only the upper bars' run down past the change can rise (the owner, #1447 -7965792946): by the whole
    lap at most, never above the lowest start of the bars it joins, which would shorten it, and never so far that the bars
    end inside the lap above theirs. `over`, (k, mm), is typed on zone k in place of its own: the build that prices K-04's
    suggestion."""
    lap_of = MainLaps(s, zones)
    entered = [z.get("entered", z) for z in zones]
    ups, found, starts = [0.0] * len(zones), [], {}
    reach = {}          # where the bar above each line's own ends, and the change of size it laps it at

    def note(z, typed, used, reason, **data):
        found.append(issue("K-18", "Warning", type=mark, typed=typed, used=used, reason=reason, to=z["to"], **data))

    for j, z in enumerate(entered):
        above = entered[j - 1] if j else None
        for i in range(int(z["count"])):
            if above is None:
                starts[i] = 0.0
            elif i < above["count"] and z["bar"] != above["bar"]:
                if runs_on(s, above["bar"], z["bar"]) == "upper":
                    starts[i] = z["from"] - ups[j - 1]
                    reach[i] = (starts[i] + size_change_lap(s, lap_of, above, z, ups[j - 1]), z["from"])
                else:
                    starts[i] = max(0.0, z["from"] - size_change_lap(s, lap_of, above, z))
                    reach.pop(i, None)
            elif i >= above["count"] and i not in zones[j - 1].get("through", ()):
                starts[i] = max(0.0, z["from"] - lap_of.zone(z)) if s.get("addedBarsStart") == "OneLapAbove" else z["from"]
                reach.pop(i, None)
        typed = over[1] if over and over[0] == j else z.get("raise") or 0.0
        if typed <= 0:
            continue
        if j + 1 == len(entered) or entered[j + 1]["bar"] == z["bar"]:
            note(z, typed, 0.0, "size")
            continue
        below = entered[j + 1]
        if runs_on(s, z["bar"], below["bar"]) != "upper":
            note(z, typed, 0.0, "above")
            continue
        joined = range(int(min(z["count"], below["count"])))
        room = z["to"] - max(starts[i] for i in joined)
        end, change = max((reach[i] for i in joined if i in reach), default=(-math.inf, 0.0))
        bar = max(z["bar"], below["bar"])
        for lap in (lap_of.beside_three(bar), lap_of(bar)):             # the longer one where it stands beside three bars
            fits = max(0.0, z["to"] + lap - end)
            up = min(typed, room, lap, fits)
            if size_change_lap(s, lap_of, z, below, up) > lap - TOL:
                break
        ups[j] = up
        if up < typed - TOL:
            if up > lap - TOL:
                note(z, typed, up, "lap")
            elif up > room - TOL:
                note(z, typed, up, "start")
            else:
                note(z, typed, up, "lapAbove", change=change)
    return ups, found


def runs_on(s, above, below):
    """Which bar runs on past a change of size from `above` to `below`: "upper", down, or "lower", up (BarPastSizeChange)."""
    chosen = {"Larger": max, "Smaller": min}[s["barPastSizeChange"]](above, below)
    return "upper" if chosen == above else "lower"


def count_drops(zones):
    """Whether the longitudinal count drops going down between two neighbouring zones."""
    return any(zones[i]["count"] < zones[i - 1]["count"] for i in range(1, len(zones)))


def lift_limit(s):
    """The longest cage the crane lifts, mm; blank is the stock length (the owner, #1222: «A نحسب 12 متر»)."""
    limit = s.get("maxLiftedCageLength")
    return s["stockLength"] if limit is None else limit


def cages_of(zones, chain, s, stock, step=1, level=(), laps_of=None, fellows=()):
    """The cages a pile is made in (#1222), as (from, to), mm from the cut-off, top down; `chain` is the runs of the first
    bar line, which stands in every zone and is the first of its bundle. The crane's limit alone decides: a cage gathers that
    line's whole stock bars while their feet are within the limit of its top, the projection counted. So a joint is a lap that
    is there anyway, from the lower bar's top to the upper bar's foot. One bar longer than the limit is still a cage. Where
    the bar size changes, the next bar can start above the last piece of the run before it: the two are one cage, from the
    higher top. A bar of a zone shorter than its lap can end above the bar before it: it is in that bar's cage, whose foot
    stays. No cage starts above the one before it: the two are one.

    The bars of a bundle end level at a joint (the owner, 2026-12-23) and lap a stagger apart inside a cage. So a cage that
    holds a bundle's lap and is closed by a stock bar ends the last rank's stagger higher (closing): each bar of the bundle then has
    its shorter stock bars in another place, and all their feet are at the joint. No cage is raised as far as the foot of the bar
    before its last, or its last bar would be all lap (#1903): so each cage ends below the one before it, and the walk ends."""
    lap_of, limit, stagger = laps_of or MainLaps(s, zones), lift_limit(s), BUNDLE_STAGGER[s.get("bundleLapStagger") or "OnePointThreeLaps"]

    def go_on(foot):
        """The highest rank of `fellows`, the runs (from, to, rank) of the bars after a bundle's first, that need a lap of their own to
        reach `foot` and go on past it. One that reaches it in one stock bar has no lap to stagger."""
        return max((rank for a, b, rank in fellows if foot - a > stock + TOL and b > foot + TOL), default=0)

    def closing(laps, foot, d, lap):
        """How much higher a cage's foot is than `foot`, its last stock bar's: `laps` are the feet its run laps at in it."""
        if not laps or d in level:
            return 0.0
        first = float(stock)
        for _ in range(go_on(foot)):
            first = float(floor_mm(first - stagger * (lap.longest if callable(lap) else lap), step))
        return stock - first if foot - (stock - first) > laps[-1] + TOL else 0.0

    cages = []
    for a, b, d, *_ in chain:
        lap, at, laps = lap_of.on(d, a, b), a, []       # laps: the feet of this run's stock bars in the cage at hand
        while True:
            last = b - at <= stock + TOL
            foot = b if last else at + stock
            short = 0.0 if last else closing(laps, foot, d, lap)
            if cages and (at < cages[-1][0] or CUT["bottom"] and at <= cages[-1][0] + TOL or foot <= cages[-1][1] + TOL or foot - short - cages[-1][0] <= limit + TOL):
                cages[-1] = [min(at, cages[-1][0]), max(foot, cages[-1][1])]
                while len(cages) > 1 and cages[-1][0] < cages[-2][0]:
                    cages[-2:] = [[cages[-1][0], cages[-1][1]]]
            else:
                if laps:        # the bar above closes its cage
                    up = closing(laps[:-1], laps[-1], d, lap)
                    if up:
                        cages[-1][1] -= up
                        at = cages[-1][1] - (lap(cages[-1][1]) if callable(lap) else lap)
                        last = b - at <= stock + TOL
                        foot = b if last else at + stock
                laps = []
                cages.append([at, foot])
            if last:
                break
            laps.append(foot)
            at = foot - (lap(foot) if callable(lap) else lap)
    return [tuple(c) for c in cages]


def full_length(cages, chains, s, zones, stock):
    """The cages with every bar line in them: a line of a larger bar than the first starts its lower cage's bar higher, by
    its own longer lap, and the crane lifts that length. A bar is in the cage its foot is in."""
    lap_of = MainLaps(s, zones)
    bars = [p for chain in chains for a, b, d, _, first in chain for p in stock_pieces(a, b, stock, lap_of.on(d, a, b), first)]
    if CUT["bottom"]:       # turned over: the upper cage's bars end at two levels where their laps differ
        if cages and bars:  # Include the longest projection when measuring the upper cage's foot.
            cages = [(min(a for a, _ in bars), cages[0][1])] + cages[1:]
        tops = [top for top, _ in cages] + [math.inf]
        return [(top, max((b for a, b in bars if top - TOL <= a < below - TOL), default=foot)) for (top, foot), below in zip(cages, tops[1:])]
    feet = [float("-inf")] + [foot for _, foot in cages]
    ordered = []
    for above, (top, foot) in zip(feet, cages):
        start = min((a for a, b in bars if above + TOL < b <= foot + TOL), default=top)
        # A returning bar can reach past whole cages that the first line left separate.
        while ordered and start < ordered[-1][0]:
            ordered.pop()
        ordered.append((start, foot))
    return ordered


def split_at_joints(chain, ends, cages, lap_of, stock, bundled=False):
    """A bar line's runs and their ends, no bar crossing a joint between two cages: a run that starts above a joint and
    ends below it, and has no stock lap there already, ends at the upper cage's foot, and the bar goes on from one lap above it.
    One that starts within that lap is the lower cage's, whole: its part above the foot would be all lap. In a type with
    bundles (`bundled`) a run that also laps inside a cage is parted at a stock lap at the joint too: staggering its laps would
    move it."""
    feet = [foot for _, foot in cages[:-1]]
    line, line_ends = [], []
    for (a, b, d, place, first), end in zip(chain, ends):
        for (_, foot), (top, _) in zip(cages, cages[1:]):
            if not (a < min(top, foot - lap_of.ending(d, foot)) - TOL and b > foot + TOL):
                continue
            cut = top_cut(a, b, stock, lap_of.on(d, a, b), first)
            inner = any(all(abs(to - x) > TOL for x in feet) for _, to in cut[:-1])
            if any(abs(to - foot) <= TOL for _, to in cut) and not (bundled and inner):
                continue
            line.append((a, foot, d, place, first))
            line_ends.append((end[0], "joint"))
            a, first = foot - lap_of.ending(d, foot), None
        line.append((a, b, d, place, first))
        line_ends.append(end)
    return line, line_ends


def split_from_bottom(line, ends, cages, lap_of, stock, bundled):
    """split_at_joints of the line turned over, and turned back: the lower cage's bars start at one level at a joint, its top, and
    the upper bars end one lap below it. `cages` are the cut's, turned over."""
    out, out_ends = [], []
    for (a, b, d, place, first), end in zip(line, ends):
        parts, _ = split_at_joints([(0.0 - b, 0.0 - a, d, place, first)], [end], cages, TurnedLaps(lap_of), stock, bundled)
        parts = [(0.0 - y, 0.0 - x, d, place, first) for x, y, d, place, first in reversed(parts)]
        out += parts
        out_ends += [(end[0], "joint")] * (len(parts) - 1) + [end]
    return out, out_ends


def laps_at_head(chains, stock, lap_of):
    """Whether two bars of one line lap across the cut-off."""
    for chain in chains:
        bars = [p for a, b, d, _, first in chain for p in stock_pieces(a, b, stock, lap_of.on(d, a, b), first)]
        if any(below[0] <= TOL < above[1] for above, below in zip(bars, bars[1:])):
            return True
    return False


def head_layout(zones, s, lapped=False):
    """All positions occupied at cut-off, including bars reaching it from a lower zone."""
    if not zones or s.get("projection") is not None:
        return zones
    laps = MainLaps(s, zones)
    present, overlap = [zones[0]], lapped       # `lapped`: a stock lap crosses the cut-off (#1222)
    for i, (above, z) in enumerate(zip(zones, zones[1:])):
        added = z["count"] > above["count"] and z["from"] <= (laps.zone(z) if s.get("addedBarsStart") == "OneLapAbove" else 0) + TOL
        resized = False
        if above["bar"] != z["bar"]:
            up = runs_on(s, above["bar"], z["bar"]) == "lower"
            reach = size_change_lap(s, laps, above, z) if up else above.get("up", 0.0)
            resized = z["from"] <= reach + TOL
        if added or resized:
            present.append(z)
            overlap |= resized or z["bar"] != zones[0]["bar"]
    places = max(z["count"] / bundle_of(z) for z in present)
    bundle = max(map(bundle_of, present))
    return [dict(z, head=(places, bundle, overlap)) for z in zones]


def filled_sizes(zones, s):
    """#1822: a short block between larger bars takes the smaller neighbouring size."""
    if s["barPastSizeChange"] != "Larger":
        return zones
    zones = list(zones)
    laps = MainLaps(s, zones)
    while True:
        starts = [j for j, z in enumerate(zones) if not j or z["bar"] != zones[j - 1]["bar"]] + [len(zones)]
        for a, b in zip(starts[1:-1], starts[2:-1]):
            size = min(zones[a - 1]["bar"], zones[b]["bar"])
            if zones[a]["bar"] >= size:
                continue
            filled = [dict(z, bar=size, typedBar=z.get("typedBar", z["bar"])) for z in zones[a:b]]
            if zones[b - 1]["to"] - zones[a]["from"] < min(laps.zone(z) for z in filled) - TOL:
                zones[a:b] = filled
                break  # Rebuild the blocks after the join.
        else:
            return zones


def continued_zones(zones, s):
    """#1511, #1618, #1716. Follow each line between successive zones that require it.
    Retain its original place on short returns. Neither the input nor a full lap changes."""
    if len(zones) < 3 or any("through" in z for z in zones):
        return zones
    laps = MainLaps(s, zones)
    through = [set() for z in zones]
    head_lap = False
    for i in range(max(int(z["count"]) for z in zones)):
        last = None
        for j, z in enumerate(zones):
            if j and z["bar"] != zones[j - 1]["bar"]:
                last = None
            if i >= z["count"]:
                continue
            if last is not None and last + 1 < j:
                prior = zones[last]
                end = min(zones[-1]["to"], prior["to"] + run_on(s, prior["bar"], laps.zone(prior)))
                lap = laps.zone(z)
                start = z["from"] - (lap if s.get("addedBarsStart") == "OneLapAbove" else 0)
                if start <= TOL:
                    start = -projection_mm(s, z)
                if abs(start - end) < lap - TOL:
                    for k in range(last + 1, j):
                        through[k].add(i)
                elif start <= TOL:
                    head_lap = True
            last = j
    if head_lap and "head" in zones[0]:
        zones = [dict(z, head=(*z["head"][:2], True)) for z in zones]
    laid = list(zones)
    for j, lines in enumerate(through):
        if not lines:
            continue
        above, z = laid[j - 1], zones[j]
        count = int(z["count"]) + len(lines)
        places = int(above["count"]) // bundle_of(above)
        bundle = bundle_of(z)
        if count <= above["count"] and count % places == 0:
            bundle = count // places
        elif count % bundle:
            bundle = 1
        laid[j] = dict(z, count=count, bundle=bundle, through=lines, entered=z)
    return laid


def runs(zones, s, stock=None, step=1, with_ends=False, level=(), uncut=None, outside=None, short=None):
    """The longitudinal runs as [start, end, bar, lines, first], walked bar line by bar line: line i is present in
    every zone with more than i bars, and each stretch of zones it is present in is one run, or more where the bar size
    changes. Also each bar line's runs, top down, as (start, end, bar, place, first), one list for each line: a bar
    added where one stopped stands in its place, on its line (#231 issuecomment-7564656022). A run's place is the place
    its bar stands at in the zone it starts in, and `first` is the length of a staggered bundle bar's first stock bar,
    else None (#1501); with no `stock`, a refused stock length, no run is staggered. With `with_ends`, also how each of
    those runs ends, in the same lists, as (zone, how): the index of the zone whose To gives its end, and "stop", "size"
    or "bottom". A run that would end past the final zone ends there, by the last zone's To, as a run that reaches it
    does (#1547). A zone's `up` raises the lap where its bars change size, the upper bars running down (raised_laps)."""
    zones = continued_zones(zones, s)
    bottom = zones[-1]["to"]
    lap_of = MainLaps(s, zones)
    stagger = BUNDLE_STAGGER[s.get("bundleLapStagger") or "OnePointThreeLaps"]
    entered = [z.get("entered", z) for z in zones]
    counts = [int(z["count"]) for z in entered]
    places = [int(z["count"]) // bundle_of(z) for z in zones]      # as laid: a bar laid single is no bundle's second bar (#3014)
    chains, spans, ends = [], [], []                # spans[i]: line i's runs as (start, its first zone, its last)
    additions, boundaries = [], []

    def ending(reach, zone, how):
        return (len(zones) - 1, "bottom") if reach >= bottom - TOL else (zone, how)

    for i in range(max(counts)):
        j = 0
        line, span, line_ends = [], [], []
        while j < len(zones):
            if counts[j] <= i:
                j += 1
                continue
            m = j
            while m < len(zones) and (counts[m] > i or i in zones[m].get("through", ())):
                m += 1
            if j == 0:
                start = 0.0
            elif s.get("addedBarsStart") == "OneLapAbove":
                start = max(0.0, zones[j]["from"] - lap_of.zone(entered[j]))
            else:
                start = zones[j]["from"]
                if s.get("addedBarsStart") == "AtLowerCageStart":
                    additions.append((i, len(line)))
            chain, top, chain_ends = [], j, []
            if j:
                boundaries.append(("added", j, i, len(line), chain))
            for q in range(j + 1, m):
                above, below = zones[q - 1]["bar"], zones[q]["bar"]
                if above == below:
                    continue
                lap = size_change_lap(s, lap_of, zones[q - 1], zones[q])
                if runs_on(s, above, below) == "upper":
                    up = zones[q - 1].get("up", 0.0)
                    chain.append((start, min(bottom, zones[q - 1]["to"] + lap - up), above, top, q - 1))
                    chain_ends.append(ending(zones[q - 1]["to"] + lap - up, q - 1, "size"))
                    start = zones[q]["from"] - up
                else:
                    chain.append((start, zones[q - 1]["to"], above, top, q - 1))
                    chain_ends.append(ending(zones[q - 1]["to"], q - 1, "size"))
                    start = max(0.0, zones[q]["from"] - lap)
                top = q
            last = entered[m - 1]
            if m == len(zones):
                end, how = last["to"], (m - 1, "bottom")
            else:
                boundaries.append(("past", m - 1, i, len(line) + len(chain), chain))
                reach = last["to"] + run_on(s, last["bar"], lap_of.zone(last))
                end, how = min(bottom, reach), ending(reach, m - 1, "stop")
            chain.append((start, end, last["bar"], top, m - 1))
            chain_ends.append(how)
            for a, b, d, z0, z1 in chain:
                a = a if a > TOL else 0.0 - projection_mm(s, entered[z0])
                line.append((a, b, d, i % places[z0], None))
                span.append((a, z0, z1))
            line_ends += chain_ends
            j = m
        chains.append(line)
        spans.append(span)
        ends.append(line_ends)
    cages = []
    if stock is not None:
        # A last piece may enter threes without a stock lap there.
        if lap_of.threes:
            def uncuttable(a, b, d):
                lap = lap_of.on(d, a, b)
                if not callable(lap) or cuts(s, lap.longest):
                    return 0
                if CUT["bottom"]:
                    a, b, lap = -b, -a, lap.turned
                foot = a + stock
                while foot < b - TOL:
                    length = lap(foot)
                    if not cuts(s, length):
                        return length
                    foot += stock - length
                return 0
            longest = max((uncuttable(a, b, d) for line in chains for a, b, d, *_ in line), default=0)
            if longest:
                if uncut is not None:
                    uncut.append(longest)
                return (None, None, None, []) if with_ends else (None, None)
        fellows = [(-b, -a, rank) if CUT["bottom"] else (a, b, rank) for i, line in enumerate(chains)
                   for (a, b, *_), span in zip(line, spans[i]) for rank in [i // places[span[1]]] if rank]
        if CUT["bottom"]:
            over = [dict(z, **{"from": -z["to"], "to": -z["from"]}) for z in reversed(zones)]
            line = [(-b, -a, d) for a, b, d, *_ in reversed(chains[0])]
            turned = cages_of(over, line, s, stock, step, level, TurnedLaps(lap_of), fellows)
            cages = [(0.0 - b, 0.0 - a) for a, b in reversed(turned)]
        else:
            cages = cages_of(zones, chains[0], s, stock, step, level, fellows=fellows)
        # Keep the zone runs untouched until the joints agree with the bars. A discarded
        # trial takes at least one joint out, so even a single cage gets its final pass.
        original, original_ends = chains, ends
        for _trial in range(len(cages)):
            chains = [line[:] for line in original]
            ends = [line[:] for line in original_ends]
            feet, tops = [foot for _, foot in cages[:-1]], [-top for top, _ in cages[1:]]
            if feet:
                if additions:
                    # An added line can extend up to a matching, single-bar lower cage.
                    refs = {(a, b, bar) for start, end, bar, _, first in chains[0]
                            for a, b in stock_pieces(start, end, stock, lap_of.on(bar, start, end), first)}
                    for i, j in additions:
                        a, b, bar, place, first = chains[i][j]
                        lower = next((c for c in reversed(cages[1:]) if c[0] <= a + TOL), None)
                        if lower is None:
                            continue
                        top, foot = lower
                        if (top <= TOL or not top + TOL < a < foot - TOL or b < foot - TOL or (top, foot, bar) not in refs
                                or (j and top - chains[i][j - 1][1] < lap_of.ending(bar, top) - TOL)):
                            continue
                        chains[i][j] = top, b, bar, place, first

            # The unsplit runs retain the first and last zones. Stock laps are not count changes, nor are size laps inside the line's zones.
            if outside is not None:
                outside.clear()
                reported = set()
                # Z-10: on equal reaches cite the first change in zone order, regardless of bar size (#2191).
                for problem, j, i, k, chain in boundaries:
                    start, end = chains[i][k][:2]
                    if problem == "added":
                        typed = entered[j]["from"]
                        if start < typed - TOL:
                            outside.append((problem, j, start))
                        # A size change's lap longer than the line's steel above the change starts above the line itself (#2470).
                        reaches = [(chains[i][k + n][0], chain[n][2], chain[n][3] - 1) for n in range(1, len(chain))]
                        far = min(reaches, key=lambda r: r[0], default=None)
                        if far and far[0] < min(typed, start) - TOL:
                            q = far[2]
                            outside.append(("lapAbove", j, far[0], far[1], zones[q]["to"], size_change_lap(s, lap_of, zones[q], zones[q + 1])))
                            reported.add((i, q))
                    if problem == "past":
                        typed = entered[j]["to"]
                        if end > typed + TOL:
                            outside.append((problem, j, end))
                        reaches = [(b, d, q) for _, b, d, _, q in chain[:-1]]
                        far = max(reaches, key=lambda r: r[0], default=None)
                        if far and far[0] > max(typed, end) + TOL:
                            q = far[2]
                            outside.append(("lapBelow", j, far[0], far[1], zones[q]["to"], size_change_lap(s, lap_of, zones[q], zones[q + 1])))
                            reported.add((i, q))

                if short is not None:
                    short.clear()
                    for i, line in enumerate(chains):
                        for k, (upper, lower) in enumerate(zip(line, line[1:])):
                            j = spans[i][k][2]
                            if spans[i][k + 1][1] != j + 1 or (i, j) in reported:
                                continue  # The line stopped, or Z-10 already names this lap.
                            lap = size_change_lap(s, lap_of, zones[j], zones[j + 1])
                            used = min(upper[1], lower[1]) - max(upper[0], lower[0])
                            if used >= lap - TOL:
                                continue
                            down = runs_on(s, upper[2], lower[2]) == "upper"
                            reason = ("head" if not down and lower[0] < -TOL else "cutOff" if not down and lower[0] <= TOL
                                      else "toe" if down and upper[1] >= bottom - TOL
                                      else "upper" if upper[0] > lower[0] + TOL else "lower")
                            data = short.setdefault(j, dict(to=zones[j]["to"], lap=lap, used=lap, count=0))
                            data["count"] += 1
                            if used < data["used"]:
                                data.update(used=used, reason=reason)

            bundled = any(bundle_of(z) > 1 for z in zones)
            walked = [list(line) for line in chains]
            for i, line in enumerate(chains):
                whole = line
                if feet:
                    if CUT["bottom"]:
                        line, ends[i] = split_from_bottom(line, ends[i], turned, lap_of, stock, bundled)
                    else:
                        line, ends[i] = split_at_joints(line, ends[i], cages, lap_of, stock, bundled)
                for j, (a, b, d, place, _) in enumerate(line):
                    # The run of the zones this one was walked in: a part of it starts at the joint's lap, its bundle's first bar too.
                    k = max(k for k in range(len(whole)) if whole[k][0] <= a + TOL and whole[k][1] >= b - TOL and whole[k][2] == d)
                    rank = i // places[spans[i][k][1]]
                    if not rank or d in level:
                        continue
                    if CUT["bottom"]:       # from the foot: the part's own at a joint, else its bundle's first bar's beside it
                        # The first bar's run in the zone this one ends in, not one lapped past it (the code review of #2078).
                        beside = [run[1] for run, span in zip(walked[place], spans[place]) if span[1] <= spans[i][k][2] <= span[2]]
                        anchor = -(b if b < whole[k][1] - TOL else min(beside, default=b))
                    else:
                        anchor = a if a > whole[k][0] + TOL else next(r[0] for r in spans[place] if r[1] <= spans[i][k][1] <= r[2])
                    lap = lap_of.on(d, a, b)
                    apart = stagger * (lap.longest if callable(lap) else lap)
                    if CUT["bottom"]:
                        line[j] = (a, b, d, place, first_piece(-b, -a, anchor, rank, stock, getattr(lap, "turned", lap), apart, step))
                    else:
                        line[j] = (a, b, d, place, first_piece(a, b, anchor, rank, stock, lap, apart, step))
                chains[i] = line
            for place in range(max(places)):
                at = [(i, j) for i, line in enumerate(chains) for j, run in enumerate(line) if run[3] == place]
                if CUT["bottom"]:
                    at.sort(key=lambda x: (x[0], -x[1]))
                    cut = bundle_firsts([(i, -chains[i][j][1], -chains[i][j][0], chains[i][j][2], chains[i][j][4]) for i, j in at], stock,
                                        TurnedLaps(lap_of), stagger, step, joints=tops)
                else:
                    cut = bundle_firsts([(i, *chains[i][j][:3], chains[i][j][4]) for i, j in at], stock, lap_of, stagger, step, joints=feet)
                for (i, j), first in zip(at, cut):
                    chains[i][j] = (*chains[i][j][:4], first)
            measured = full_length(cages, chains, s, zones, stock)
            if len(measured) == len(cages):
                cages = measured
                break
            remaining = {foot for _, foot in measured}
            cages = [pair for pair in cages if pair[1] in remaining]
        # A trial cut at a discarded joint cannot stop the final bars (#2190).
        if lap_of.threes:
            stopped = max((uncut_lap(-b, -a, stock, getattr(lap_of.on(d, a, b), "turned", lap_of.on(d, a, b)), first) if CUT["bottom"]
                           else uncut_lap(a, b, stock, lap_of.on(d, a, b), first) for line in chains for a, b, d, _, first in line), default=0)
            if stopped:
                if uncut is not None:
                    uncut.append(stopped)
                return (None, None, None, []) if with_ends else (None, None)
    groups = []
    for a, b, d, _, first in (run for line in chains for run in line):
        for g in groups:
            if abs(g[0] - a) < TOL and abs(g[1] - b) < TOL and g[2] == d and same_first(g[4], first):
                g[3] += 1
                break
        else:
            groups.append([a, b, d, 1, first])
    return (groups, chains, ends, cages) if with_ends else (groups, chains)


def fill_gaps(held, count):
    """Existing places stay put. Divide the remaining bar lines among the open arcs."""
    circle = sorted(held)
    arcs = [b - a for a, b in zip(circle, circle[1:] + [circle[0] + 1])]
    base, left = divmod(count - len(held), len(held))
    extra = set()
    by_width = {}
    for k, arc in enumerate(arcs):
        by_width.setdefault(round(arc, 12), []).append(k)
    for width in sorted(by_width, reverse=True):
        ties = by_width[width]
        n = min(left, len(ties))
        extra.update(ties[j * len(ties) // n] for j in range(n))
        left -= n
    result = list(held)
    for k, arc in enumerate(arcs):
        divisions = 1 + base + (k in extra)
        result.extend(circle[k] + j * arc / divisions for j in range(1, divisions))
    return result


def continuing_slots(slots, keep, first_drop):
    """After the first drop, the remaining slots can be uneven. Aim for equal angles,
    keeping the lower angle on a tie and leaving one slot for each later place."""
    if first_drop:
        return {k * len(slots) // keep for k in range(keep)}
    selected, i = set(), 0
    for k in range(keep):
        target = slots[0] + k / keep
        while i < len(slots) - (keep - k) and abs(slots[i + 1] - target) < abs(slots[i] - target) - 1e-12:
            i += 1
        selected.add(i)
        i += 1
    return selected


def place_layouts(changes):
    """Clockwise turns by sorted place key at each change of occupied places.
    Each group of new places takes free slots. Plan which of those slots continue
    before measuring laps above the stops. A stock lap alone adds no place."""
    if len(changes) == 1:
        yield None  # a uniform circle in line order throughout
        return
    turns = {}
    for i, (places, singles) in enumerate(changes):
        if not singles and len(places) > len(turns):
            turns.clear()  # an increase into bundles starts a fresh circle
        turns = {key: angle for key, angle in turns.items() if key in places}
        new = places - turns.keys()
        if new:
            if turns:
                added = fill_gaps(turns.values(), len(places))[len(turns):]
                slots = sorted(t % 1 for t in added)
            else:
                slots = [k / len(new) for k in range(len(new))]
            first_drop = True
            for j in range(i + 1, len(changes)):
                below, single_below = changes[j]
                if not single_below and len(below) > len(changes[j - 1][0]):
                    break
                live = new & below
                if not live:
                    break
                if live == new:
                    continue
                keep = continuing_slots(slots, len(live), first_drop)
                stopped = (t for k, t in enumerate(slots) if k not in keep)
                turns.update(zip(sorted(new - live), stopped))
                slots = [t for k, t in enumerate(slots) if k in keep]
                new, first_drop = live, False
            turns.update(zip(sorted(new), slots))
        yield [turns[key] for key in sorted(places)]


def gap_between_places(turns, inside, groups):
    """Measure the chord between the outermost bars of adjacent groups from their centres."""
    edges = []
    for turn, sizes in sorted(zip(turns, groups)):
        r = (inside - max(sizes)) / 2
        if r <= 0 or any(x + y > 4 * r for x, y in zip(sizes, sizes[1:])):
            return 0.0
        span = sum(math.asin((x + y) / (4 * r)) for x, y in zip(sizes, sizes[1:]))
        edges.append((turn * 2 * math.pi, span, r, sizes[0], sizes[-1]))
    distances = []
    for i, (angle, span, r, _, end) in enumerate(edges):
        nxt, half, radius, start, _ = edges[(i + 1) % len(edges)]
        a = angle + span
        b = nxt - half + (2 * math.pi if i + 1 == len(edges) else 0)
        distance = math.hypot(r * math.cos(a) - radius * math.cos(b), r * math.sin(a) - radius * math.sin(b)) if b > a else 0
        distances.append(distance - (end + start) / 2)
    return min(distances)


def lap_spacing(chains, Di, stock, lap_of, minimum, mode, mark, occupied=None, layouts=None, changed_places=False, joints=()):
    """S-01 at the laps. Each bar line's runs are cut as the bars are, full stock bars from each run's top; where two or
    more of one line's pieces overlap (a stock-length lap, the lap where the bar size changes, or a bar added where one
    stopped), they are lapped. Over
    every stretch with a lap, each bar there is counted: each place's pieces there, a bundle's and the bars lapping
    them (#1501), as one bar as wide as they are together (PairAsOneBar), or each piece alone (EachBarAlone), on the
    circle Di - the largest bar there. Neighbouring
    stretches with a lap are one lap, warned once, at its smallest clear spacing. A lap at one of `joints` (level_joints) gives how
    many bars of a bundle lap level there, K-15's: the two findings are of one joint (#1222)."""
    lines = []
    for chain in chains:
        parts = []
        for a, b, d, place, first in chain:
            parts += [(top, bottom, d, place) for top, bottom in stock_pieces(a, b, stock, lap_of.on(d, a, b), first)]
        lines.append(parts)
    cuts = []
    for x in sorted(v for parts in lines for p in parts for v in (p[0], p[1])):
        if not cuts or x - cuts[-1] >= TOL:
            cuts.append(x)
    pairs = mode == "PairAsOneBar"
    stretches, changes, previous = [], [], frozenset()
    for a, b in zip(cuts, cuts[1:]):
        middle = (a + b) / 2
        at, n_bars, largest, lapped = {}, 0, 0.0, False        # at: each place's bars there (#1501)
        active = 0
        for parts in lines:
            here = [p for p in parts if p[0] < middle < p[1]]
            if not here:
                continue
            active += 1
            n_bars += len(here)
            largest = max(largest, max(p[2] for p in here))
            lapped = lapped or len(here) > 1
            for p in here:
                at.setdefault(p[3], []).append(p[2])
        changed = b > TOL and at.keys() != previous
        if changed:
            previous = frozenset(at)
            changes.append((previous, len(at) == active))
        stretches.append((a, b, at, n_bars, largest, lapped, changed))

    # A straight bar stands above the cut-off where it stands below it: the first layout's places hold up there too (#2389).
    planned = list(place_layouts(changes))
    turns, positions, head = iter(planned), None, True
    laps, lap = [], None                        # [from, to, smallest clear, stretches, smallest physical gap]
    for a, b, at, n_bars, largest, lapped, changed in stretches:
        n = len(at)
        if head:
            positions = planned[0] if changes and at.keys() == changes[0][0] else None
        if changed:
            positions, head = next(turns), False
            if layouts is not None:
                layouts.append((a, positions))
        gap = math.inf
        if n >= 2 and (positions or lapped or (changed_places and n < n_bars)):
            if positions and len(positions) == n:
                gap = gap_between_places(positions, Di, [at[k] for k in sorted(at)])
            else:
                gap = gap_between_places([k / n for k in range(n)], Di, list(at.values()))
        if not lapped:
            if occupied is not None and gap != math.inf:
                occupied.append((a, b, gap, n_bars))
            if lap:
                laps.append(lap)
            lap = None
            continue
        stands = gap
        n = len(at) if pairs else n_bars
        clear = stands if pairs else min(stands, (Di - largest) * math.sin(math.pi / n) - largest)
        if lap is None:
            lap = [a, b, clear, [(clear, n)], stands]
        else:
            lap[4] = min(lap[4], stands)
            lap[1] = b
            lap[2] = min(lap[2], clear)
            lap[3].append((clear, n))
    if lap:
        laps.append(lap)
    return [issue("S-01", "Warning" if stands > TOL else "Error", type=mark, count=max(n for gap, n in counts if gap <= c + TOL),
                  clear=c, minimum=minimum,
                  lap="pairs" if pairs else "bars", **{"from": a, "to": b},
                  **{"level": k for k in sorted(k for k, _, foot in joints if a < foot <= b + TOL)[-1:]})
            for a, b, c, counts, stands in laps if c < minimum - TOL or stands <= TOL]


def line_laps(zones, chains, s, stock, ends):
    """Each bar line's laps (#1583), as {from, to, bar, lines}, the bar lines that lap alike counted together, top first:
    where two neighbouring bars of a run overlap, and where two neighbouring runs of a line do, whole, though the upper
    run's last bar can start inside that lap. `bar` is the diameter the lap is sized by: its run's own, or the larger
    bar's where the size changes; None where the overlap is not that bar's lap, cut short by the cage's end, or
    where the line stopped and came back, which no lap rule sizes. Which joins are size changes is read from the entered counts
    and the lines continuing through short zones, independently of the walk."""
    lap_of = MainLaps(s, zones)
    counts = [int(z.get("entered", z)["count"]) for z in zones]
    found = {}
    for i, chain in enumerate(chains):
        present = [i < n or i in z.get("through", ()) for n, z in zip(counts, zones)]
        joins = []          # for each run after the line's first: the bar that sizes its lap with the run above, or None
        for j in range(1, len(zones)):
            if not present[j]:
                continue
            if not present[j - 1]:
                if any(present[:j]):
                    joins.append(None)
            elif zones[j]["bar"] != zones[j - 1]["bar"]:
                joins.append(max(zones[j]["bar"], zones[j - 1]["bar"]))
        joins = iter(joins)
        pairs = [(one, other, one[2] if how == "joint" else next(joins)) for one, other, (_, how) in zip(chain, chain[1:], ends[i])]
        assert next(joins, 0) == 0
        for a, b, d, _, first in chain:
            cut = stock_pieces(a, b, stock, lap_of.on(d, a, b), first)
            pairs += [(one, other, d) for one, other in zip(cut, cut[1:])]
        for above, below, bar in pairs:
            lo, hi = max(above[0], below[0]), min(above[1], below[1])
            if hi - lo <= TOL:
                continue
            if bar is not None and all(abs(hi - lo - lap) > TOL for lap in
                                       ([lap_of(bar), lap_of.beside_three(bar)] if lap_of.threes else [lap_of(bar)])):
                bar = None
            at = (round(lo, 6), round(hi, 6), bar or 0.0)
            found[at] = found.get(at, 0) + 1
    return [{"from": lo, "to": hi, "bar": bar or None, "lines": n} for (lo, hi, bar), n in sorted(found.items())]


def longitudinal_bars(groups, stock, lap_of, step):
    bars = []
    for run, (start, end, d, lines, first) in enumerate(sorted(groups, key=group_order), 1):
        # a staggered bundle bar's first stock bar, then the rest cut from its lap (#1501)
        cut = as_cut(start, end, stock, lap_of.on(d, start, end), first)
        full, last = len(cut) - 1 - (first is not None), ceil_mm(cut[-1][1] - cut[-1][0], step)
        own = own_first(first, full, stock, step)
        if own:
            length = ceil_mm(first, step)
            bars.append(dict(role="longitudinal", shape="straight", bar=d, length=length, perPile=lines,
                             A=float(length), B=None, C=None, run=run, **{"from": start, "to": end}))
        if full:
            per_line = full + (first is not None and not own)
            bars.append(dict(role="longitudinal", shape="straight", bar=d, length=ceil_mm(stock, step),
                             perPile=lines * per_line, A=float(ceil_mm(stock, step)), B=None, C=None,
                             run=run, **{"from": start, "to": end}))
        bars.append(dict(role="longitudinal", shape="straight", bar=d, length=last,
                         perPile=lines, A=float(last), B=None, C=None, run=run, **{"from": start, "to": end}))
    return bars


def cutting_notices(groups, chains, bars, stock, lap_of, step, mark, suggest=None, feet=()):
    """K-04, K-05, K-06 and K-14 for one type. `bars` are its longitudinal bars, marked, in longitudinal_bars' order:
    each run gives its staggered first bar's mark, when it has one of its own (own_first), a full stock bar's mark, when
    it takes one, then its last bar's. Each bar line's runs are cut again as the bars are, each stock bar taking its run's
    last mark when it is the last, its second for a whole stock bar after a first bar with a mark of its own (#1501), and
    its first mark otherwise. `suggest`, given a K-04 run as (start, end, bar, first), gives the data K-04's suggestion
    adds (lap_rise); none is asked without it."""
    runs_cut, at = [], 0
    for start, end, d, _, first in sorted(groups, key=group_order):
        staggered = first is not None
        n = len(stock_pieces(start, end, stock, lap_of.on(d, start, end), first)) - staggered
        full = n - 1
        own = bars[at:at + own_first(first, full, stock, step) + (2 if full else 1)]
        at += len(own)
        runs_cut.append((start, end, d, first, n + staggered, own))

    def run_of(a, b, d, first):
        return next(r for r in runs_cut
                    if abs(r[0] - a) < TOL and abs(r[1] - b) < TOL and r[2] == d and same_first(r[3], first))

    def before(one, other):
        if abs(one[0] - other[0]) >= TOL:
            return one[0] < other[0]
        if abs(one[1] - other[1]) >= TOL:
            return one[1] < other[1]
        return one[2] < other[2]

    # Read by run and by the bars' place among `bars`, never by mark, which two bars can share (#1459).
    beside = {}         # run: (from, to, the third bar's place in `bars`, the marks of the bar lapped and of the third bar)
    # K-14. Read the overlaps back from the finished cuts, including joins between runs.
    by_place = {}
    for index, chain in enumerate(chains):
        line = []       # (from, to, its place in `bars`, place in its run, whether it is the run's last bar)
        previous = None
        for a, b, d, place, first in chain:
            own = run_of(a, b, d, first)[5]
            cut = stock_pieces(a, b, stock, lap_of.on(d, a, b), first)
            for k, (top, bottom) in enumerate(cut):
                j = len(cut) - 1 - k if CUT["bottom"] else k       # its place in the order of the cut
                is_last = j == len(cut) - 1
                cut_as = own[-1] if is_last else own[1] if j > 0 and len(own) == 3 else own[0]
                line.append((top, bottom, next(i for i, one in enumerate(bars) if one is cut_as), j, is_last))
                if previous:
                    lo, hi = max(previous[0], top), min(previous[1], bottom if k else b)
                    if hi > lo + TOL and all(abs((lo if CUT["bottom"] else hi) - level) > TOL for level in feet):
                        by_place.setdefault(place, []).append((lo, hi - lo, index, cut_as["mark"]))
                previous = (a if k == len(cut) - 1 else top, bottom)
        for k, (top, _, m, j, is_last) in enumerate(line):
            if j == 0 or not is_last:
                continue
            n = k + 1 if CUT["bottom"] else k - 1
            above = line[n]
            for c, third in enumerate(line):
                if c in (k, n):
                    continue
                lo, hi = max(top, above[0], third[0]), min(line[k][1], above[1], third[1])
                if hi - lo > TOL:
                    found = (lo, hi, third[2], bars[above[2]]["mark"], bars[third[2]]["mark"])
                    if bars[m]["run"] not in beside or before(found, beside[bars[m]["run"]]):
                        beside[bars[m]["run"]] = found

    notices = []
    ratio = BUNDLE_STAGGER[lap_of.s.get("bundleLapStagger") or "OnePointThreeLaps"]
    worst, warning = TOL, None
    for place in sorted(by_place):
        # At a shared start use the longer overlap, then break ties by bar mark.
        ordered = sorted(by_place[place], key=lambda o: (o[0], -o[1], o[3]))
        longest = max(lap[1] for lap in ordered)
        for k, (x, a, i, m) in enumerate(ordered):
            for y, b, j, n in ordered[k + 1:]:
                if y - x >= a + (ratio - 1) * longest - TOL:
                    break
                need = a + (ratio - 1) * max(a, b)
                if i != j and need - (y - x) > worst:
                    worst = need - (y - x)
                    warning = issue("K-14", "Warning", type=mark, upper=m, lower=n, actual=y-x, required=need,
                                    **{"from": x, "to": y})
    if warning:
        notices.append(warning)
    for start, end, d, first, n, own in runs_cut:
        cut = as_cut(start, end, stock, lap_of.on(d, start, end), first)      # lap j joins piece j - 1 to piece j
        if n > 1:
            lap = lap_of(d) if not callable(lap_of.on(d, start, end)) else \
                (lap_of.starting(d, cut[-2][0]) if CUT["bottom"] else lap_of.ending(d, cut[-2][1]))     # the last lap
            last = own[-1]["length"]
            if 2 * lap >= last - TOL:
                notices.append(issue("K-04", "Info", type=mark, mark=own[-1]["mark"], length=last, lap=lap,
                                     excess=last - lap, bar=d, run=end - start, stock=stock,
                                     **(suggest((start, end, d, first)) if suggest else {})))
            else:
                where = {}
                for j in range(1, len(cut)):
                    where["from%d" % j] = max(cut[j][0], cut[j - 1][0])
                    where["to%d" % j] = min(cut[j][1], cut[j - 1][1])
                if first is not None and len(own) == 3:        # a first bar with a mark of its own: the whole bars' (#1501)
                    where["full"] = own[1]["mark"]
                notices.append(issue("K-06", "Info", type=mark, first=own[0]["mark"], last=own[-1]["mark"], bar=d,
                                     run=end - start, stock=stock, laps=len(cut) - 1, **where))
        if own[-1]["run"] in beside:
            lo, hi, _, lapped, third = beside[own[-1]["run"]]
            notices.append(issue("K-05", "Info", type=mark, mark=own[-1]["mark"], lapped=lapped, beside=third, **{"from": lo, "to": hi}))
    return notices


def cage_findings(cages, s, mark):
    """K-11, an Info: a blank limit was read as the stock length, and it splits the cage. Where the last cage is half lap or
    more, K-04's measure, it names the limit that keeps the last two whole. K-12, a Warning: a cage longer than the limit."""
    limit, blank = lift_limit(s), s.get("maxLiftedCageLength") is None
    found = []
    if blank and len(cages) > 1:
        (above, foot), (top, bottom) = cages[:2] if CUT["bottom"] else cages[-2:]
        small = foot - above if CUT["bottom"] else bottom - top         # the one that took the remainder
        more = dict(whole=bottom - above, **({"short": "first"} if CUT["bottom"] else {})) if 2 * (foot - top) >= small - TOL else {}
        found.append(issue("K-11", "Info", type=mark, limit=limit, cages=len(cages), **more,
                           **{k + str(i): v for i, c in enumerate(cages, 1) for k, v in zip(("from", "to"), c)}))
    for a, b in cages:
        if b - a > limit + TOL:
            found.append(issue("K-12", "Warning", type=mark, length=b - a, limit=limit,
                               **{"from": a, "to": b}))
    return found


def level_joints(cages, chains, stock, lap_of):
    """Each cage joint where two or more bars of one place go on past it, and so lap level (#1222): (how many, the lap's top, its foot)."""
    joints = []
    if CUT["bottom"]:       # the lower cage's bars start level; the upper ones that lap them end below
        for top, _ in cages[1:]:
            places = {}
            for chain in chains:
                cut = [(a, b, place) for start, end, d, place, first in chain for a, b in stock_pieces(start, end, stock, lap_of.on(d, start, end), first)]
                lower = [x for x in cut if abs(x[0] - top) <= TOL]
                on = [x[1] for x in cut if x[0] < top - TOL and x[1] > top + TOL]
                if lower and on:
                    places.setdefault(lower[0][2], []).append(max(on))
            level = [feet for feet in places.values() if len(feet) > 1]
            if level:
                joints.append((max(map(len, level)), top, max(map(max, level))))
        return joints
    for _, foot in cages[:-1]:
        places = {}
        for chain in chains:
            cut = [(a, b, d, place) for start, end, d, place, first in chain for a, b in stock_pieces(start, end, stock, lap_of.on(d, start, end), first)]
            ending = [x for x in cut if abs(x[1] - foot) <= TOL]
            on = [x for x in cut if x[0] < foot - TOL and x[1] > foot + TOL]
            if ending and on:
                places.setdefault(ending[0][3], []).append(min(x[0] for x in on))
        most = max((len(tops) for tops in places.values()), default=0)
        if most > 1:
            joints.append((most, min(top for tops in places.values() if len(tops) > 1 for top in tops), foot))
    return joints


def level_bundles(joints, mark):
    """K-15, a Warning (#1222): at `joints` the bars of a bundle lap level."""
    if not joints:
        return []
    return [issue("K-15", "Warning", type=mark, bundle=max(n for n, _, _ in joints), joints=len(joints),
                  **{k + str(i): v for i, (_, a, b) in enumerate(joints, 1) for k, v in (("from", a), ("to", b))})]


def lap_rise(case, t, zones, chains, ends, blocked, kg_pile, run, level):
    """K-04's suggestion (#1447), the core's LapRise, for `run`, (start, end, bar, first), of type `t` with its sorted
    longitudinal `zones`, its bar lines' `chains` and `ends` (runs' with_ends), the bar types an Error `blocked` and its kg
    a pile. The zones' Lengths are the designer's; the lap where the bar size changes may rise (the owner, -7965792946)
    until the run's last bar is gone («لحد ما احل المشكلة»). A run whose every bar line ends where the size changes, the
    upper bars running down past it, is cut from one stock bar fewer when that lap rises by the run's length past where
    its last bar but one ends, rounded up to the step: for a run of two, past one stock bar, so the upper bar is a whole
    one. Never by more than the whole lap, nor so far that the lap starts at the cut-off or above it. The settings still
    place the lap: the message suggests the rise (-7965930660). The type alone, built again so with that lap raised and
    no suggestion, gives the change in its kg a pile; each other run the rise cuts from more stock bars is named, by its
    bar lines, how and where they end, the stock bars that held them and those that then do (question 3, -7958877657;
    #1595's review). None where that build stops a bar type this one does not, cuts a line of the run from other than one
    stock bar fewer, runs bars into each other that this one does not (#2390), or cuts another run that ends at that lap from fewer whole stock bars: the owner wastes no upper bar (-7965792946; their
    answer, -7979059092)."""
    s = case["preferences"]
    stock, lap_of = s["stockLength"], MainLaps(s, zones)
    step = steps(s)[0]
    start, end, d, first = run

    def same(one, other):
        return abs(one[0] - other[0]) < TOL and abs(one[1] - other[1]) < TOL and one[2] == other[2]

    def own(one):       # a bar line of the run itself, the core's group: its staggered first bar too (#1501)
        return same(one, run) and same_first(one[4], first)

    def pieces_of(one):     # the stock bars a bar line's run is cut from, a staggered first bar as cut (#1501)
        return stock_pieces(one[0], one[1], stock, lap_of.on(one[2], one[0], one[1]), one[4])

    def whole(bars):        # how many are whole stock bars: each cut, at the step, to a stock bar's length
        return sum(1 for a, b in bars if ceil_mm(b - a, step) >= ceil_mm(stock, step))

    # How each bar line of the run ends; the zone its first line ends by, as the core keeps the first line's (AddRun).
    found = [e for chain, line_ends in zip(chains, ends) for r, e in zip(chain, line_ends) if own(r)]
    k = found[0][0]
    if any(how != "size" for _, how in found) or runs_on(s, zones[k]["bar"], zones[k + 1]["bar"]) != "upper":
        return {}
    # Two stock bars or more, as K-04 names a run of two marks or more: the run may end where its last bar but one does,
    # and a run of two once a stock bar holds it, its first bar staggered or not (#1501).
    cut = as_cut(start, end, stock, lap_of.on(d, start, end), first)
    typed = zones[k].get("up", 0.0)
    over = max(0.0, end - start - stock) if len(cut) == 2 else cut[-2][0] - start if CUT["bottom"] else end - cut[-2][1]
    rise = ceil_mm(typed + over, step)          # from where the settings place the lap: the number to type (#1628)
    lap, now_lap = (size_change_lap(s, lap_of, zones[k], zones[k + 1], up) for up in (rise, typed))
    if lap > now_lap + TOL:                     # raised to where three bars stand together, it is longer (#1580)
        rise = ceil_mm(typed + over + lap - now_lap, step)
    to = zones[k]["to"]
    if rise > lap + TOL:
        return {}       # past the whole lap: the owner's limit, «حتى لو الوصلة كلها بقت فى zone الاولى»
    if to - rise <= TOL:
        return {}       # the lap would start at the cut-off or above it, in the pile cap (#1595's review)
    raised = raised_laps(zones, s, t["mark"], (k, rise))[0]     # raising this lap can give one below it the room it lacked
    if raised[k] < rise - TOL:
        return {}       # above the start of a bar the lap joins, which would shorten it (#1628)

    def mine(rows):
        return [r for r in rows if key(r["type"]) == key(t["mark"])]

    one = dict(case, types=[t], spiral=mine(case["spiral"]), ring=mine(case["ring"]), piles=mine(case["piles"]),
               longitudinal=mine(case["longitudinal"]))
    built = schedule(one, suggest=False, rise=(k, rise))
    priced = built["types"][0]
    if priced["computed"] != {role: role not in blocked for role in ROLES}:
        return {}

    def collide(found):     # its main bars run into each other, S-01's Error
        return any(i["rule"] == "S-01" and i["severity"] == "Error" for i in found["issues"])

    if collide(built) and not collide(schedule(one, suggest=False)):
        return {}       # no rise that runs bars into each other where the pile as typed does not (#2390)

    # The rise moves one lap alone, so each bar line keeps its runs, in the same order.
    zones = [dict(z, up=up) for z, up in zip(zones, raised)]
    if CUT["bottom"] and s.get("projection") is None:       # raised, the lap can leave the cut-off, or reach it (#1222)
        zones = head_layout(zones, s)
        if laps_at_head(runs(zones, s, stock, step, with_ends=True, level=level)[1] or [], stock, lap_of):
            zones = head_layout(zones, s, lapped=True)
    _, now, now_ends, now_cages = runs(zones, s, stock, step, with_ends=True, level=level)
    if now is None or len(now) != len(chains) or any(b - a > lift_limit(s) + TOL for a, b in now_cages):
        return {}       # the joint moves with the lap, and no rise takes a cage over the crane's limit (#1447)
    longer = []         # [start, end, bar, how, zone, held, bars, lines]: each line's own zone, as the core's Line.Zones
    for was, line, line_ends in zip(chains, now, now_ends):
        if len(line) != len(was):
            return {}
        for before, after, (zone, how) in zip(was, line, line_ends):
            cut_before, cut_after = pieces_of(before), pieces_of(after)
            held, bars = len(cut_before), len(cut_after)
            if own(before):
                if bars != held - 1:
                    return {}
                continue
            # A whole stock bar of another run at that lap, cut short (the owner's answer, -7979059092). A run lower down
            # may lose one, where a bundle's staggered first bar moves and evens out its bars (#1501).
            if (zone, how) == (k, "size") and whole(cut_after) < whole(cut_before):
                return {}
            if bars <= held:
                continue
            for g in longer:
                if same(g, after) and g[3:7] == [how, zone, held, bars]:
                    g[7] += 1
                    break
            else:
                longer.append([after[0], after[1], after[2], how, zone, held, bars, 1])
    if any(g[3] == "joint" for g in longer):
        return {}       # a run cut at a cage joint ends there whatever the zones say, so the words can't name its end
    # In mark order, as longitudinal_bars orders the runs; one run's lines by how, then where they end, then by the stock
    # bars that held them and then do.
    longer.sort(key=lambda g: (max(0.0, g[0]), -g[1], -g[2], ("stop", "size", "bottom").index(g[3]), g[4], g[5], g[6]))
    data = dict(nextBar=zones[k + 1]["bar"], rise=rise, raisedFrom=to - rise, raisedTo=to + lap - rise,
                raisedBars=len(cut) - 1, kg=priced["kgPerPile"] - kg_pile, longer=len(longer))
    if typed > 0:
        data["raised"] = typed
    for j, (a, b, bar, how, zone, held, bars, lines) in enumerate(longer, 1):
        data.update({"longerBar%d" % j: bar, "longerLines%d" % j: lines, "longerRun%d" % j: b - a,
                     "longerZone%d" % j: zone + 1, "longerEnd%d" % j: how, "longerHeld%d" % j: held,
                     "longerBars%d" % j: bars})
    if len(now_cages) > 1:      # the joint moves with the lap (#1222)
        data["cages"] = len(now_cages)
        data.update({"cage%d" % j: b - a for j, (a, b) in enumerate(now_cages, 1)})
    return data


def stretches(groups):
    """The cage cut at every run's ends; over each piece, the largest bar of the runs across it; neighbours of one bar
    joined."""
    cuts = []
    for x in sorted(v for g in groups for v in (g[0], g[1])):
        if not cuts or x - cuts[-1] >= TOL:
            cuts.append(x)
    out = []
    for a, b in zip(cuts, cuts[1:]):
        across = [g[2] for g in groups if g[0] < (a + b) / 2 < g[1]]
        if not across:
            continue
        d = max(across)
        if out and out[-1][2] == d and abs(out[-1][1] - a) < TOL:
            out[-1][1] = b
        else:
            out.append([a, b, d])
    if out:   # size rings beyond a short run from its last bar size
        out[-1][1] = math.inf
    return out


FIRST_TRANSVERSE = 75.0      # mm below the pile head: the first ring and the first spiral turn (#1561)
LAST_TRANSVERSE = 75.0       # mm above the pile's toe: the last ring and the last spiral turn (#1561)


def last_transverse(cage, shaft, bottom_cover):
    """The lowest level of a ring or a turn: LAST_TRANSVERSE above the toe of the shortest pile that holds the cage, or, with no
    levels, of the bottom cover below it; infinite where the cage ends higher, or passes every toe (P-05)."""
    gaps = [(top - toe) * 1000 - cage for top, toe in filter(None, shaft) if top > toe]
    if not gaps and bottom_cover is not None:
        gaps = [bottom_cover]
    gap = min((g for g in gaps if g > -TOL), default=math.inf)
    return cage + gap - LAST_TRANSVERSE if gap < LAST_TRANSVERSE - TOL else math.inf


def within(zones, last, cage):
    """One role's zones, none lower than `last`; one that starts there or below keeps its From, past its To. Where one is typed past
    the cage, all are made as typed (Z-01)."""
    past = any(z["to"] > cage + TOL for z in zones)
    return [dict(z, to=z["to"] if past else min(z["to"], last), typedTo=z["to"]) for z in zones]


def own_rings(zones, s, cage):
    """Each ring zone's own rings: the one at its top is the zone above's where that has one there."""
    found, before = [], None
    for z in zones:
        at = ring_positions(z, s, cage)
        found.append([x for x in at if before is None or abs(x - before) >= TOL])
        before = at[-1] if at else before
    return found


def changed_gaps(zones, own):
    """Each ring zone's widest gap where none of its gaps is its spacing or one is wider, else None (the owner, #2470).
    Its first ring can be the one it shares with the zone above."""
    gaps = []
    for z, at in zip(zones, own):
        if at and at[0] > z["from"] + TOL and any(abs(x - z["from"]) < TOL for other in own for x in other):
            at = [z["from"]] + at
        steps = [b - a for a, b in zip(at, at[1:])]
        changed = steps and (all(abs(g - z["spacing"]) > TOL for g in steps) or max(steps) > z["spacing"] + TOL)
        gaps.append(max(steps) if changed else None)
    return gaps


def spiral_laps(zones, s):
    """How far each spiral zone's bar runs on to lap the zone it meets, mm along the bar (#1214): the lower zone's by its
    lap where the bar is one; where the size changes, by the larger bar's lap, the larger or the smaller bar
    running on, down or up (BarPastSizeChange)."""
    on = [0.0] * len(zones)
    for i, (above, below) in enumerate(zip(zones, zones[1:])):
        if above["bar"] == below["bar"]:
            on[i + 1] += lap_mm(s, "spiral", below["bar"])
            continue
        upper = runs_on(s, above["bar"], below["bar"]) == "upper"
        on[i if upper else i + 1] += lap_mm(s, "spiral", max(above["bar"], below["bar"]))
    return on


def spiral_ends(zone, bar, top, toe, lap):
    """A spiral zone's extra turns, [turns, from, to] or None, and the lap its pieces take, mm or None (#1841). The extra turns
    touch each other, so they stand their number times the bar deep, from the spiral's end inward; no deeper than the zone."""
    a, b = zone["from"], zone["to"]
    deep = lambda turns: min(turns * bar, b - a)                                                    # noqa: E731
    return {"from": a, "to": zone.get("typedTo", b), "top": [top, a, a + deep(top)] if top else None,
            "toe": [toe, b - deep(toe), b] if toe else None, "lap": lap}


def first_transverse(s):
    return 0.0 if s.get("transverseBelowHead") is False else FIRST_TRANSVERSE


def wound(z, s):
    return z["to"] > first_transverse(s) + TOL and max(z["from"], first_transverse(s)) < z["to"] - TOL


def spiral_pitch(z, dim):
    down = float(floor_mm(z["pitch"], dim)) if dim else z["pitch"]
    return down if down > z["bar"] else z["pitch"]


def spiral_findings(mark, zones, last, dim, s):
    """Report the typed zones before cage joints split them into stretches."""
    made = [z for z in zones if wound(z, s)]
    if not made:
        return
    rounded = [z for z in made if abs(spiral_pitch(z, dim) - z["pitch"]) > TOL]
    if rounded:
        data = dict(type=mark, step=dim, zones=len(rounded))
        for i, z in enumerate(rounded, 1):
            data[f"from{i}"], data[f"to{i}"] = z["from"], z["typedTo"]
            data[f"pitch{i}"], data[f"used{i}"] = z["pitch"], spiral_pitch(z, dim)
        yield issue("Z-07", "Warning", **data)
    for problem, level in (("head", first_transverse(s)), ("toe", last)):
        empty = [z for z in zones if not wound(z, s) and (z["typedTo"] <= first_transverse(s) + TOL) == (problem == "head")]
        if empty:
            data = dict(type=mark, problem=problem, first=level, zones=len(empty))
            for i, z in enumerate(empty, 1):
                data[f"from{i}"], data[f"to{i}"] = z["from"], z["typedTo"]
            yield issue("Z-08", "Warning", **data)


def spiral_bars(zones, Di, stock, s, step, dim, joints=(), out=None, crossing=None):
    """Each zone is its own run; the top zone and the bottom zone take the extra turns of the spiral's two ends. With a
    dimension step `dim`, A goes up to it and the pitch down, but not to the bar or below (#1556). Where two
    zones meet, one runs on by the lap between them (spiral_laps, #1214). Each cage has its own spiral (#1222): a zone is cut at
    the foot of the upper cage, `joints`, whose spiral runs on past it by one lap, by the larger bar, and covers the main bars'
    lap; the lower cage's starts there. `spiralAtCageJoint` puts 1.5 closing turns on each side of a joint, with the lap or in
    its place; "Lap", the default, has none («تداخل 60Ø فقط»).
    `crossing` takes (level, joint) where the lap of a size change inside a cage reaches past the cage's joint (K-16).
    `out` takes each zone's spiral_ends (#1841), one for its parts in every cage."""
    lap_of = lap_for(s, "spiral")
    extra = 1.5 if s["spiralEndTurns"] == "OneAndAHalf" else 0.0
    option = s.get("spiralAtCageJoint", "Lap")
    closing = 0.0 if option == "Lap" else 1.5
    bars = []
    zones = [dict(z, **{"from": max(z["from"], first_transverse(s))}) for z in zones
             if wound(z, s)]
    whole, zones = zones, []
    for z in whole:
        for at in joints:
            if z["from"] + TOL < at < z["to"] - TOL:
                zones.append(dict(z, to=at, typedTo=at))
                z = dict(z, **{"from": at})
        zones.append(z)
    on = [0.0] * len(zones)
    for cage in {sum(z["from"] > at - TOL for at in joints) for z in zones}:
        mine = [i for i, z in enumerate(zones) if sum(z["from"] > at - TOL for at in joints) == cage]
        for i, lap in zip(mine, spiral_laps([zones[i] for i in mine], s)):
            on[i] = lap
        if mine[-1] + 1 < len(zones) and option != "ClosingTurns":
            on[mine[-1]] += lap_mm(s, "spiral", max(zones[mine[-1]]["bar"], zones[mine[-1] + 1]["bar"]))
    for i, z in enumerate(zones):
        ds, pitch = z["bar"], spiral_pitch(z, dim)
        A = Di + 2 * ds
        if dim:
            A = float(ceil_mm(A, dim))
        dc = A - ds
        around = math.pi * dc
        per_turn = math.sqrt(around * around + pitch * pitch)
        for other, at, down in ((zones[i + 1:i + 2], z["to"], True), (zones[max(i - 1, 0):i], z["from"], False)):
            if crossing is None or not other or other[0]["bar"] == ds or any(abs(at - x) <= TOL for x in joints):
                continue
            above, below = (ds, other[0]["bar"]) if down else (other[0]["bar"], ds)
            if (runs_on(s, above, below) == "upper") == down:
                deep = lap_mm(s, "spiral", max(above, below)) / per_turn * pitch
                lo, hi = (at, at + deep) if down else (at - deep, at)
                crossing += [(at, x) for x in joints if lo + TOL < x < hi - TOL][:1]
        turns = (z["to"] - z["from"]) / pitch + (extra if i == 0 else 0.0) + (extra if i == len(zones) - 1 else 0.0) \
            + on[i] / per_turn \
            + closing * sum(1 for at in joints for end in ([z["from"]] if i else []) + [z["to"]] if abs(end - at) <= TOL)
        total = turns * per_turn
        n, full, last = pieces(total, stock, lap_of(ds), step)
        if out is not None:
            part = spiral_ends(z, ds, extra if i == 0 else 0.0, extra if i == len(zones) - 1 else 0.0, lap_of(ds) if full else None)
            # Keep each cage's actual stretch even when the table row contains several cages.
            upper = extra if not i else closing * any(abs(z["from"] - at) <= TOL for at in joints)
            lower = (extra if i == len(zones) - 1 else 0) + closing * any(abs(z["to"] - at) <= TOL for at in joints)
            stretch = spiral_ends(z, ds, upper, lower, None)
            del stretch["lap"]
            stretch["to"] = z["to"]     # the steel's own end, the zone's typed one apart (#1561)
            if i and zones[i - 1]["row"] == z["row"]:
                previous = out[-1]
                previous.update(to=part["to"], toe=part["toe"], lap=part["lap"] or previous["lap"])
                previous["stretches"].append(stretch)
            else:
                out.append(dict(part, stretches=[stretch]))
        if full:
            L = ceil_mm(stock, step)
            bars.append(dict(role="spiral", shape="helix", bar=ds, length=L, perPile=full,
                             A=A, B=pitch, C=L / per_turn, row=z["row"], **{"from": z["from"], "to": z["to"]}))
        bars.append(dict(role="spiral", shape="helix", bar=ds, length=last, perPile=1,
                         A=A, B=pitch, C=last / per_turn, row=z["row"], **{"from": z["from"], "to": z["to"]}))
    return bars


def ring_positions(z, s, cage):
    """A ring zone's rings: from its top at its spacing, with a ring at its bottom where the spacing leaves none
    (FromTopWithBottomRing), except where `cage_end_rings` leaves the cage's last one out; evenly, as few as keep the spacing at most its own, with a ring at each end (EvenWithBothEnds); or
    from its top at its spacing alone (FromTop)."""
    mode = s["ringDistribution"]
    start, spacing = max(z["from"], first_transverse(s)), z["spacing"]
    length = z["to"] - start
    if length < -TOL:
        return []                                       # the zone ends above the first ring's level
    if mode == "EvenWithBothEnds":
        n = int(math.ceil((length - TOL) / spacing))
        return [start] if n < 1 else [start + length * i / n for i in range(n + 1)]
    at = [start + i * spacing for i in range(int(math.floor((length + TOL) / spacing)) + 1)]
    if mode == "FromTopWithBottomRing" and at[-1] < z.get("typedTo", z["to"]) - TOL:
        return cage_end_rings(z, at, cage) or (at + [z["to"]] if at[-1] < z["to"] - TOL else at)
    return at


def end_ring_left_out(z, s, cage):
    """Whether the zone leaves out the ring at the cage's end (#298): its rings all keep the spacing, and stop above the end."""
    if s["ringDistribution"] != "FromTopWithBottomRing":
        return False
    start = max(z["from"], first_transverse(s))
    at = [start + i * z["spacing"] for i in range(int(math.floor((z["to"] - start + TOL) / z["spacing"])) + 1)]
    return bool(at) and at[-1] < z.get("typedTo", z["to"]) - TOL and cage_end_rings(z, at, cage) is not None


def cage_end_rings(z, at, cage):
    """The rings of the zone that ends the cage without the one at its bottom, where little is left under the last whole spacing
    (the owner, #298): every gap stays the spacing typed. One zone takes a rest under half a spacing, shared by the cage's two
    ends, its first ring no higher than it stood; a zone under another takes up to a quarter of one, at the cage's end. Else None."""
    if len(at) < 2 or not z.get("last") or abs(z.get("typedTo", z["to"]) - cage) > TOL:
        return None
    if z["from"] > TOL:
        return at if cage - at[-1] <= z["spacing"] / 4 + TOL else None
    rest = cage - (at[-1] - at[0])
    if rest >= z["spacing"] / 2 - TOL:
        return None
    down = min(max(at[0], rest / 2), z["to"] - (at[-1] - at[0])) - at[0]
    return [x + down for x in at]


def ring_bars(zones, Di, sizes, lap_of, s, step, dim, extra, cage):
    """sizes: the stretches [from, to, largest bar] the rings sit in; extra: the edition's mm on shape 75 (RING_EXTRA).
    With a dimension step `dim`, a ring's A goes down to it and its lap B up (#1556)."""
    bars = []
    last_position = None
    for z in zones:
        dr = z["bar"]
        at = ring_positions(z, s, cage)
        if not at:
            continue
        last = at[-1]
        if last_position is not None and abs(at[0] - last_position) < TOL:
            at = at[1:]
        last_position = last
        marks = []                                  # [stretch, rings]
        for y in at:
            here = [st for st in sizes if st[0] - TOL <= y <= st[1] + TOL]
            if not here:
                continue
            st = max(here, key=lambda h: h[2])      # where two stretches meet, the larger bar's
            if marks and marks[-1][0] is st:
                marks[-1][1] += 1
            else:
                marks.append([st, 1])
        for st, n in marks:
            A, B = Di - 2 * st[2], lap_of(dr)     # shape 75: A outside, B the lap
            if dim:
                A, B = float(floor_mm(A, dim)), float(ceil_mm(B, dim))
            dcr = A - dr                            # the ring's centre line
            L = ceil_mm(math.pi * dcr + B + extra, step)
            bars.append(dict(role="ring", shape="ring", bar=dr, length=L, perPile=n,
                             A=A, B=B, C=None, row=z["row"], **{"from": max(z["from"], st[0]), "to": min(z.get("typedTo", z["to"]), st[1])}))
    return bars


def cap_ties(s, mark, chains, bars, spirals, rings, stock, step, issues, cage):
    """Loose steel follows the first working turn and ring, independent of cage joints."""
    above = min((-r[0] for line in chains or [] for r in line if r[0] < -TOL), default=0)
    if above <= FIRST_TRANSVERSE:
        issues.append(issue("C-06", "Warning", type=mark, problem="room", above=above, first=FIRST_TRANSVERSE))
        return []
    height = s.get("spiralIntoCapLength") or above - FIRST_TRANSVERSE
    if height > above:
        height = above - FIRST_TRANSVERSE
        issues.append(issue("C-06", "Warning", type=mark, problem="past", above=above,
                            length=s["spiralIntoCapLength"], used=height))
    bounds = {"from": -height, "to": 0.0}
    helix = next((b for b in bars if b["role"] == "spiral" and b["from"] <= FIRST_TRANSVERSE), None)
    if helix:
        extra = 1.5 if s["spiralEndTurns"] == "OneAndAHalf" else 0
        turn = math.hypot(math.pi * (helix["A"] - helix["bar"]), helix["B"])
        lap = lap_mm(s, "spiral", helix["bar"])
        _, full, last = pieces(turn * (height / helix["B"] + 2 * extra), stock, lap, step)
        for n, cut in ((full, ceil_mm(stock, step)), (1, last)):
            if n:
                bars.append(dict(helix, length=cut, perPile=n, C=cut / turn, inCap=True, **bounds))
        stretch = spiral_ends(bounds, helix["bar"], extra, extra, None)
        del stretch["lap"]
        spirals[0]["stretches"].insert(0, stretch)
        if full:
            spirals[0]["lap"] = lap
    else:
        issues.append(issue("C-06", "Warning", type=mark, problem="zone", first=FIRST_TRANSVERSE))
    # #2358 follows the first working ring. Its cut can start below the top of its
    # zone when #298 moves the ring past a change of longitudinal size.
    ring = next((b for b in bars if b["role"] == "ring"), None)
    if not ring:
        return []
    zone = next(z for z in rings if z["row"] == ring["row"])
    if zone["from"] > FIRST_TRANSVERSE:
        return []
    spacing, top = zone["spacing"], ring_positions(zone, s, cage)[0]
    levels = [min(0, i * spacing - height) for i in range(1 + math.floor((height + TOL) / spacing))]
    if levels[-1] < -TOL and top - levels[-1] > spacing + TOL:
        levels.append(0.0)
    if top < TOL:       # the cage's own first ring is at the head already
        levels = [at for at in levels if at < -TOL]
    bars.append(dict(ring, perPile=len(levels), inCap=True, **bounds))
    return levels


def steps(s):
    """The step cut lengths round up to and the step bending dimensions round to, mm: the bar-shapes reference's
    while the RoundAsCode box is ticked, else the whole mm and none (#1556). schedule and lap_rise both read it."""
    return STEPS[s["barShapeReference"]] if s.get("roundAsCode", True) else (1, 0)


def detailing(s, t, bottom, shaft, zones, blocked):
    """D-01 to D-08 (#1522): ACI 318-25's rules for a bored pile whose wound bar is read as ties. `shaft` is each pile's
    cut-off and toe, m, or None; `blocked` holds the roles whose bars are left out. A bar size V-01 names is not judged."""
    mark, D, cage, out = t["mark"].strip(), t["diameter"], t["cageLength"], []

    def found(rule, clause, value, limit, **more):
        out.append(issue(rule, "Warning", type=mark, reference="ACI 318-25", clause=clause, value=value, limit=limit, **more))

    truth = lambda x: "true" if x else "false"
    own = t.get("cover") is not None
    cover = t["cover"] if own else s["cover"]
    if cover < 75.0 - TOL and not t.get("coverRefused"):
        found("D-07", "Table 20.5.1.3.4", cover, 75.0, own=truth(own))
    made = lambda z: 4.0 <= z["bar"] <= 60.0
    long = [] if "longitudinal" in blocked else zones["longitudinal"]
    wound = [] if "spiral" in blocked else [z for z in zones["spiral"] if z["to"] > first_transverse(s) + TOL]
    if wound and s.get("spiralEndTurns") == "None":
        found("D-05", "13.4.4.1.1(e)", 0.0, 1.0)
    wound = [z for z in wound if made(z)]
    steel, (strength, reading) = steel_of(s), concrete(s)
    if wound and steel and reading != "unread" and all(raw_lap_mm(s, "spiral", z["bar"]) >= 300.0 - TOL for z in wound):
        # Table 25.5.2.1's 1.3 x Eq. 25.4.2.4a: fy ψt ψs ψg / (1.1 √f'c cb/db), ψt 1.3 (#2136), cb/db 2.5 at most, 300 at least;
        # never over what a blank lap gives
        def need(z):
            d = z["bar"]
            cb = cover + max(x["bar"] for x in zones["spiral"]) - d / 2      # the largest sets the cage; the pitch is not read
            full = 1.3 * steel[0] * 1.3 * (0.8 if d < 20 else 1.0) * steel[1] / (1.1 * min(math.sqrt(strength), 8.3) * min(2.5, cb / d)) * d
            return min(max(300.0, full), raw_lap_mm(dict(s, lapSpiral=None), "spiral", d))

        short = [z for z in wound if raw_lap_mm(s, "spiral", z["bar"]) < need(z) - TOL]
        if short:
            z = min(short, key=lambda z: (round(raw_lap_mm(s, "spiral", z["bar"]) / need(z), 9), z["bar"]))
            d = z["bar"]
            found("D-06", "13.4.4.1.1(e) and 25.5.2", raw_lap_mm(s, "spiral", d), need(z), bar=d, steelMpa=steel[0], concreteMpa=strength)
    if not long:
        return out
    top, whole = max(3000.0, 3 * D), math.inf
    if shaft and None not in shaft and bottom is not None:
        whole = max((a - b) * 1000 for a, b in shaft) - bottom
    shorter, top = whole < top, min(whole, top)
    end = max(z["to"] for z in long)
    if max(cage, end) < top - TOL and cage >= D - TOL:
        found("D-03", "13.4.4.1.1(c)", end, top, whole=truth(shorter))
    share = lambda z: z["count"] * z["bar"] ** 2 / D ** 2
    upper = [z for z in long if z["from"] < top - TOL]
    if not upper:                       # the levels give the pile no length
        return out
    few = min(upper, key=lambda z: z["count"])
    if few["count"] < 4:
        found("D-01", "13.4.4.1.1(a) and 10.7.3.1(b)", few["count"], 4.0, small=truth(D <= 600.0 + TOL), **{"from": few["from"], "to": few["to"]})
    if not all(made(z) for z in long):
        return out
    thin = min(upper, key=share)
    if share(thin) < 0.0025 - 1e-9:
        found("D-02", "13.4.4.1.1(b)", share(thin), 0.0025, **{"from": thin["from"], "to": thin["to"]})
    beside = [(w, z, max(w["from"], z["from"]), min(w["to"], z["to"])) for w in wound for z in long]
    beside = [b for b in beside if b[3] - b[2] > TOL]
    size = lambda z: 13.0 if z["bar"] >= 36 or bundle_of(z) >= 2 else 10.0
    small = [b for b in beside if b[2] < top - TOL and b[0]["bar"] < size(b[1]) - TOL]
    if small:
        w, z, a, b = min(small, key=lambda b: b[0]["bar"] / size(b[1]))
        found("D-04", "25.7.2.2" if size(z) > 10 else "13.4.4.1.1(e)", w["bar"], size(z), large=truth(size(z) > 10), **{"from": a, "to": b})
    pitch = lambda w, z: min(16 * z["bar"], 48 * w["bar"], D)
    wide = [b for b in beside if share(b[1]) > 0.01 + 1e-9 and b[0]["pitch"] > pitch(b[0], b[1]) + TOL]
    if wide:
        w, z, a, b = max(wide, key=lambda b: b[0]["pitch"] / pitch(b[0], b[1]))
        found("D-08", "13.4.4.1.1(f) and 25.7.2.1(b)", w["pitch"], pitch(w, z), steel=share(z), **{"from": a, "to": b})
    return out


def schedule(case, suggest=True, rise=None):
    """The schedule of `case`; `suggest` False leaves out K-04's suggestions, as the build that prices one does, and
    `rise`, (k, mm), is the lap that build raises (raised_laps)."""
    case, issues = usable(case)
    s = case["preferences"]
    CUT["bottom"] = s.get("fullStockBars") == "FromBottom"
    CUT["step"] = steps(s)[0]
    stock, minimum = s["stockLength"], s["minClearSpacing"]
    reference = s["barShapeReference"]                  # every case names it, as the core's reader asks (#1621)
    step, dim = steps(s)
    codes, ring_extra = SHAPE_CODES[reference], RING_EXTRA[reference]
    laps = {role: lap_for(s, role) for role in LAP_KEYS}
    types_out, kg_all, detail = [], 0.0, []
    issues += grade_issues(s)
    if case.get("projectNameFits") is False:
        issues.append(issue("V-07", "Warning"))

    embedment = s.get("embedment") or 0.0               # a blank embedment is none

    for field, lo, hi, whole in MODEL_FIELDS:           # #1132's inputs (#1488): checked, read by nothing yet
        refuse(issues, s.get(field[0].lower() + field[1:]), lo, hi, whole, field=field)

    caps, named = {}, {}                                # cap -> thickness or None (refused); cap -> [name, rows]
    for c in case.get("caps", []):
        name = c["cap"].strip()
        if not name:
            issues.append(issue("C-01", "Warning"))
            continue
        ok = 0.0 < c["thickness"] <= 10000.0
        if not ok:
            issues.append(issue("V-01", "Warning", field="Thickness", value=c["thickness"], min=0.0, max=10000.0, above="true"))
        if key(name) not in caps:
            caps[key(name)] = c["thickness"] if ok else None
            named[key(name)] = [name, 0]
        named[key(name)][1] += 1
    for name, n in named.values():
        if n > 1:
            issues.append(issue("C-02", "Warning", cap=name, count=n))

    by_key = {key(t["mark"]): t for t in case["types"]}
    bottom = s.get("bottomCover")                       # the preferences' bottom cover, mm (#1304)
    if bottom is None:
        bottom = 75.0                                   # blank takes 75
    elif not 0.0 <= bottom <= 500.0:
        if any(t.get("bottomCover") is None for t in case["types"]):
            issues.append(issue("V-01", "Warning", field="BottomCover", value=bottom, min=0.0, max=500.0))
        bottom = None                                   # refused: its types are not checked by P-05's cage
    bottoms = {}                                        # type key -> bottom cover, or None when refused
    for t in case["types"]:
        own = t.get("bottomCover")
        if own is None:
            bottoms[key(t["mark"])] = bottom
        elif 0.0 <= own <= 500.0:
            bottoms[key(t["mark"])] = own
        else:
            issues.append(issue("V-01", "Warning", type=t["mark"].strip(), field="BottomCover", value=own, min=0.0,
                                max=500.0))
            bottoms[key(t["mark"])] = None
        refuse(issues, t.get("cslTubes"), 0.0, 16.0, True, type=t["mark"].strip(), field="CslTubes")
    shafts = {}                                         # type key -> each pile's cut-off and toe, m, or None (#1523)
    rows, coordinates, lengths, under, cut_offs = {}, {}, {}, {}, {}
    for p in case["piles"]:
        cap = (p.get("cap") or "").strip()
        if cap and key(cap) not in caps:
            issues.append(issue("C-03", "Warning", pile=p["mark"].strip(), cap=cap))
        elif cap and caps[key(cap)] is not None and key(p["type"]) in by_key:
            under.setdefault(key(p["type"]), []).append(caps[key(cap)])
        rows[key(p["type"])] = rows.get(key(p["type"]), 0) + 1
        if has_coordinates(p):
            coordinates[key(p["type"])] = coordinates.get(key(p["type"]), 0) + 1
        t = by_key.get(key(p["type"]))
        type_mark = t["mark"].strip() if t else p["type"].strip()
        cut_off, toe = p.get("cutOff"), p.get("toe")
        refuse(issues, p.get("platform"), -1000.0, 10000.0, False, type=p["type"].strip(), field="Platform")
        if t:                                           # the type's levels: the cut-off all its piles share
            ok = cut_off is not None and -1000 <= cut_off <= 10000          # m: V-01's range of a level
            cut_offs.setdefault(key(p["type"]), []).append(cut_off if ok else None)
            whole = ok and toe is not None and -1000 <= toe <= min(cut_off, 10000)
            shafts.setdefault(key(p["type"]), []).append((cut_off, toe) if whole else None)
        if cut_off is None or toe is None:
            continue
        length = (cut_off - toe) * 1000                 # mm: what P-05 holds against the cage, and P-07 compares
        if t and toe <= cut_off:
            lengths.setdefault(key(p["type"]), []).append(length)
        if toe > cut_off:
            issues.append(issue("P-05", "Warning", type=type_mark, pile=p["mark"].strip(), problem="toe",
                                cutOff=cut_off, toe=toe))
        elif t and bottoms[key(t["mark"])] is not None and t["cageLength"] + bottoms[key(t["mark"])] > length + TOL:
            issues.append(issue("P-05", "Warning", type=type_mark, pile=p["mark"].strip(), problem="cage",
                                cutOff=cut_off, toe=toe, cage=t["cageLength"], length=length,
                                bottomCover=bottoms[key(t["mark"])]))

    for t in case["types"]:
        mark = t["mark"].strip()
        D, cage = t["diameter"], t["cageLength"]
        c = t["cover"] if t.get("cover") is not None else s["cover"]
        zones = {role: sorted([z for z in case[role] if key(z["type"]) == key(mark)], key=lambda z: (z["from"], z["to"]))
                 for role in ROLES}
        if zones["ring"]:
            zones["ring"][-1] = dict(zones["ring"][-1], last=True)      # only it can end the cage (#298)
        as_typed = {role: list(zones[role]) for role in ROLES}
        counted = rows.get(key(mark), 0)
        typed = t.get("piles")
        piles = counted if counted else int(typed)
        if cage < D - TOL:              # V-06: likely typed in metres; the session's own limit (#1839)
            issues.append(issue("V-06", "Warning", type=mark, cage=cage, diameter=D))
        if piles == 0:
            issues.append(issue("P-03", "Warning", type=mark))
        n_coordinates = coordinates.get(key(mark), 0)
        if n_coordinates and n_coordinates != piles:
            issues.append(issue("P-04", "Warning", type=mark, count=piles, coordinates=n_coordinates))
        if counted and typed is not None and int(typed) != counted:
            issues.append(issue("P-06", "Warning", type=mark, count=int(typed), piles=counted))
        if not counted and piles > 0 and case["piles"]:       # the piles are all of other types, or of none (#1962)
            issues.append(issue("P-08", "Info", type=mark, count=piles))
        members = [p for p in case["piles"] if key(p["type"]) == key(mark)]
        no_cut_off, no_toe = [p for p in members if p.get("cutOff") is None], [p for p in members if p.get("toe") is None]
        blank = sum(1 for p in members if p.get("cutOff") is None or p.get("toe") is None)
        if blank and any(p.get("cutOff") is not None or p.get("toe") is not None for p in members):
            issues.append(issue("P-09", "Warning", type=mark, count=blank, piles=len(members), cutOffs=len(no_cut_off), toes=len(no_toe)))
        lengths_found = kinds(lengths.get(key(mark), []))     # P-07, from the shortest
        if len(lengths_found) > 1:
            issues.append(issue("P-07", "Warning", **kinds_data(mark, "lengths", "length", lengths_found)))
        caps_found = kinds(under.get(key(mark), []))          # C-04, from the thinnest
        drawn = min(caps_found, key=lambda k: (-k[1], k[2])) if caps_found else None
        if len(caps_found) > 1:
            issues.append(issue("C-04", "Warning", **kinds_data(mark, "thicknesses", "thickness", caps_found), drawn=drawn[0]))
        shared = cut_offs.get(key(mark), [])           # the owner's «Real levels» (#788 issuecomment-7864135860)
        shared = shared[0] if shared and None not in shared and len(set(shared)) == 1 else None
        shaft = shafts.get(key(mark), [])              # the toes, m, and what is left below the cage, mm (#1523)
        shortest = min(((pair[0] - pair[1]) * 1000 for pair in shaft if pair and pair[0] > pair[1]), default=math.inf)
        shaft = shaft if shaft and None not in shaft else []
        toe_out = value_range([b for _, b in shaft])
        below = value_range([max(0.0, (a - b) * 1000 - cage) for a, b in shaft])
        cap_out = None if drawn is None or embedment is None else dict(thickness=drawn[0], embedment=embedment)

        # Where the longitudinal bar size changes, the rings sit inside the bars' arrangement, and what stops it stops them.
        sizes_vary = len(set(z["bar"] for z in zones["longitudinal"])) > 1
        # An Error on the main bars' zones stops the spiral too where the pile may be made in more than one cage (#1222).
        inside = D - 2 * c - 2 * max((z["bar"] for z in zones["spiral"]), default=0)
        filled = filled_sizes(zones["longitudinal"], s)
        zones["longitudinal"], filled = (head_layout([dict(z, inside=inside, headCover=c) for z in each], s)
                                         for each in (zones["longitudinal"], filled))
        reach = cage + max((projection_mm(s, z) for z in zones["longitudinal"]), default=0.0)
        arrangement = {"longitudinal"} | ({"ring"} if sizes_vary else set()) | ({"spiral"} if reach > lift_limit(s) + TOL else set())
        last_level = last_transverse(cage, shafts.get(key(mark), []), bottoms[key(mark)])
        blocked = set()
        for role in ROLES:
            if not zones[role]:
                if role != "ring":
                    issues.append(issue("Z-02", "Warning" if any(zones.values()) else "Info", type=mark, role=role))
                    blocked |= {role, "ring"} if role == "longitudinal" else {role}
                continue
            if role != "longitudinal" and role not in blocked:      # Z-02: the zone ends or the toe leave no room at the first level
                bottom = max(z["to"] for z in within(zones[role], last_level, cage))
                first = first_transverse(s)
                if bottom < first - TOL or role == "spiral" and bottom <= first + TOL:
                    typed = max(z["to"] for z in zones[role])
                    toe = {}
                    if typed > first + TOL or role == "ring" and typed >= first - TOL:      # the toe takes the room, not the zones' ends
                        levels = any(p and p[0] > p[1] for p in shafts.get(key(mark), []))
                        toe = dict(toe=last_level + LAST_TRANSVERSE, by="levels" if levels else "cover")
                    issues.append(issue("Z-02", "Warning", type=mark, role=role, cage=cage, first=first, **toe))
                    blocked.add(role)
            if coverage(zones[role], cage, mark, role, issues, shortest, s,
                        None if role == "longitudinal" else within(zones[role], last_level, cage)):
                blocked |= arrangement if role == "longitudinal" else {role}
        if "longitudinal" not in blocked:       # else no bars are laid, so the findings are of those typed
            zones["longitudinal"] = continued_zones(filled, s)
            for z in zones["longitudinal"]:
                if "through" in z or "typedBar" in z:
                    size = {"typedBar": z["typedBar"], "bar": z["bar"]} if "typedBar" in z else {}
                    issues.append(issue("Z-04", "Warning", type=mark, typed=int(z.get("entered", z)["count"]), actual=z["count"],
                                        **{"from": z["from"], "to": z["to"]}, **size))
            ups, unused = raised_laps(zones["longitudinal"], s, mark, rise)
            issues += unused
            laid = [dict(z, up=up) for z, up in zip(zones["longitudinal"], ups)]
            if s.get("projection") is None and any(up > 0 and z["to"] - up <= TOL for z, up in zip(laid, ups)):
                head = head_layout([dict(z.get("entered", z), up=z["up"]) for z in laid], s, lapped=laid[0]["head"][2])[0]["head"]
                laid = [dict(z, head=head, **({"entered": dict(z["entered"], head=head)} if "entered" in z else {})) for z in laid]
            zones["longitudinal"] = laid
        changes = bundle_changes(zones["longitudinal"], mark)
        issues += changes

        level = unstaggered(s, zones["longitudinal"], mark, issues)
        for role in ("longitudinal", "spiral"):         # K-01 and K-03: only a lap no bar can be cut with stops its bars
            omitted, replaced = lap_findings(s, zones[role], role, mark, issues, level)
            if role == "longitudinal":
                replacement = replaced
            if omitted:
                blocked |= {role, "ring"} if role == "longitudinal" and sizes_vary else {role}
        issues += bundle_lap_issues(s, zones["longitudinal"], mark)
        main = MainLaps(s, zones["longitudinal"])
        Di = inside

        bars = []
        # S-01 at the laps reads the bars' arrangement as well, known here wherever the longitudinal bars are not blocked.
        uncut, outside, short = [], [], {}
        groups, chains, ends, cages = (runs(zones["longitudinal"], s, stock, step, with_ends=True,
                                     level=level, uncut=uncut, outside=outside, short=short)
                                if "longitudinal" not in blocked else (None, None, None, []))
        if CUT["bottom"] and chains and s.get("projection") is None and laps_at_head(chains, stock, main):
            # The short bar on top laps at the cut-off: the longer projection of bars that lap there.
            zones["longitudinal"] = head_layout(zones["longitudinal"], s, lapped=True)
            groups, chains, ends, cages = runs(zones["longitudinal"], s, stock, step, with_ends=True, level=level, uncut=uncut, outside=outside, short=short)
        if uncut:
            issues = [i for i in issues if not (i["rule"] == "K-01" and i["data"]["type"] == mark
                                                and i["data"]["role"] == "longitudinal")]
            issues.append(issue("K-01", "Warning", type=mark, role="longitudinal", lap=uncut[0], stock=stock))
            blocked |= {"longitudinal", "ring"} if sizes_vary else {"longitudinal"}
        occupied, laps_found, layouts = [], [], []
        if chains is not None:
            for problem, option in (("added", "addedBarsStart"), ("past", "barsPastZoneChange"), ("lapAbove", None), ("lapBelow", None)):
                moves = sorted({move[1:] for move in outside if move[0] == problem})
                if not moves:
                    continue
                data = dict(type=mark, problem=problem, **({"option": s[option]} if option else {}), zones=len(moves))
                for n, move in enumerate(moves, 1):
                    z = zones["longitudinal"][move[0]]
                    data[f"typed{n}"] = z["from" if problem in ("added", "lapAbove") else "to"]
                    data[f"used{n}"] = move[1]
                    data[f"count{n}"] = outside.count((problem, *move))
                    if not option:
                        data[f"bar{n}"], data[f"change{n}"], data[f"lap{n}"] = move[2:]
                issues.append(issue("Z-10", "Warning", **data))
            issues.extend(issue("Z-14", "Warning", type=mark, **data) for data in short.values())
            changed_places = any(change["data"]["problem"] == "places" for change in changes)
            aggregate = s.get("maxAggregateSize") or 0
            lap_limit = 80 if minimum == 100 and 0 < aggregate <= 20 else minimum
            # The section lists lines that stopped above the foot first, then the lines
            # still present there. Within a place this determines which size faces out.
            live = int(zones["longitudinal"][-1]["count"])
            section_lines = chains[live:] + chains[:live]
            laps_found = lap_spacing(section_lines, Di, stock, main, lap_limit, s["lapClearSpacing"], mark,
                                     occupied, layouts, changed_places, level_joints(cages, chains, stock, main))
        # S-01 reads the spiral, the minimum and each zone's count and bar, so an Error that stops the longitudinal bars
        # for another reason does not stop it (owner ruling R4: an Error stops only what it feeds). A bundled zone's
        # spacing is between its places, less the bundle's width (#1501).
        if zones["longitudinal"]:
            for z in zones["longitudinal"]:
                n, bundle = int(z["count"]), bundle_of(z)
                if n // bundle < 2:
                    continue
                places = n // bundle
                clear = (Di - z["bar"]) * math.sin(math.pi / places) - z["bar"]
                if bundle > 1:
                    clear = gap_between_places([k / places for k in range(places)], Di, [[z["bar"]] * bundle] * places)
                if bundle == 1:
                    # Count changes at the actual starts and stops, which can differ from the zone limits.
                    turns = next((angles for depth, angles in reversed(layouts) if depth <= z["from"] + TOL), None)
                    if turns and len(turns) == n:
                        clear = gap_between_places(turns, Di, [[z["bar"]]] * n)
                first, last = z["from"], z["to"]
                for start, stop, actual, count in occupied:
                    a, b = max(z["from"], start), min(z["to"], stop)
                    if a < b - TOL and actual < clear - TOL:
                        clear, first, last, n = actual, a, b, count
                if clear < minimum - TOL or clear <= TOL:
                    issues.append(issue("S-01", "Warning" if clear > TOL else "Error", type=mark, count=n, clear=clear, minimum=minimum,
                                        **({"bundle": bundle} if bundle > 1 else {}),
                                        **{"from": first, "to": last}))

        issues += laps_found
        if groups is not None:
            bars += longitudinal_bars(groups, stock, main, step)
        n_long = len(bars)
        spiral_out, crossing = [], []
        spirals, ring_zones = within(zones["spiral"], last_level, cage), within(zones["ring"], last_level, cage)
        turn, ring = "spiral" not in blocked and any(z["typedTo"] > z["to"] + TOL for z in spirals), False
        if "spiral" not in blocked:
            issues.extend(spiral_findings(mark, spirals, last_level, dim, s))
            bars += spiral_bars(spirals, Di, stock, s, step, dim, [to for _, to in cages[:-1]], spiral_out, crossing)
            issues += [issue("K-16", "Warning", type=mark, at=at, joint=joint) for at, joint in crossing]
        if "ring" not in blocked:
            one = [[-math.inf, math.inf, zones["longitudinal"][0]["bar"]]]
            typed_rings, made_rings = own_rings(zones["ring"], s, cage), own_rings(ring_zones, s, cage)
            ring = typed_rings != made_rings
            for z, typed, own in zip(ring_zones, typed_rings, made_rings):      # Z-05 (#1594): shared, above the first one's level, or below the last's
                if not own:
                    top = max(z["from"], first_transverse(s))
                    problem = "head" if top > z["typedTo"] + TOL else "toe" if typed or top > z["to"] + TOL else "shared"
                    issues.append(issue("Z-05", "Warning", type=mark, problem=problem, first=last_level if problem == "toe" else top,
                                        spacing=z["spacing"], **{"from": z["from"], "to": z["typedTo"]}))
            rings = ring_bars(ring_zones, Di, stretches(groups) if sizes_vary else one, laps["ring"],
                              s, step, dim, ring_extra, cage)
            bars += rings
            gaps = [(z, gap) for z, gap in zip(ring_zones, changed_gaps(ring_zones, made_rings)) if gap is not None]
            if gaps:
                data = dict(type=mark, option=s["ringDistribution"], zones=len(gaps))
                for n, (z, gap) in enumerate(gaps, 1):
                    data[f"from{n}"], data[f"to{n}"] = z["from"], z["typedTo"]
                    data[f"spacing{n}"], data[f"used{n}"] = z["spacing"], gap
                issues.append(issue("Z-09", "Warning", **data))
            z = ring_zones[-1] if ring_zones else None                                  # Z-13: the ring left out at the cage's end (#298)
            if z and end_ring_left_out(z, s, cage):
                at = ring_positions(z, s, cage)
                issues.append(issue("Z-13", "Warning", type=mark, spacing=z["spacing"], bottom=cage - at[-1],
                                    **({"top": at[0]} if z["from"] <= TOL else {})))
            lap = s.get("lapRing")
            if lap is not None:
                rounded = sorted({(r["bar"], r["B"]) for r in rings if r["B"] > lap * r["bar"] + TOL})
                if rounded:
                    data = dict(type=mark, step=dim, lap=lap, sizes=len(rounded))
                    for n, (bar, used) in enumerate(rounded, 1):
                        data[f"bar{n}"], data[f"typed{n}"], data[f"used{n}"] = bar, lap * bar, used
                    issues.append(issue("K-17", "Warning", **data))
            # K-02: the longest ring in each zone is still listed when it exceeds the stock (#1903).
            longest = {}
            for bar in rings:
                longest[bar["row"]] = max(longest.get(bar["row"], 0), bar["length"])
            for length in longest.values():
                if length > stock:
                    issues.append(issue("K-02", "Warning", type=mark, length=length, stock=stock))

        if turn or ring:
            issues.append(issue("Z-06", "Warning", type=mark, gap=max(0.0, last_level + LAST_TRANSVERSE - cage), last=last_level, cage=cage,
                                by="levels" if any(p and p[0] > p[1] for p in shafts.get(key(mark), [])) else "cover",
                                part="both" if turn and ring else "spiral" if turn else "rings"))

        if first_transverse(s) == 0:
            roles = {b["role"] for b in bars if b["from"] < TOL}
            if "ring" in roles and not any(at < TOL for own in made_rings for at in own):
                roles.remove("ring")      # the first ring stands lower where one is left out at the cage's end (#298)
            if "spiral" in roles or "ring" in roles:
                part = "both" if {"spiral", "ring"} <= roles else "spiral" if "spiral" in roles else "rings"
                issues.append(issue("Z-11", "Warning", type=mark, part=part, first=FIRST_TRANSVERSE))

        cap_levels = cap_ties(s, mark, chains, bars, spiral_out, ring_zones, stock, step, issues, cage) if s.get("spiralIntoCap") else []
        kg_pile, kg_type = 0.0, 0.0
        by_cut = {}
        for i, b in enumerate(bars, 1):
            items = list(b.items())                 # the code after the shape, where the vectors keep it
            b = bars[i - 1] = dict(items[:2] + [("code", codes[b["shape"]])] + items[2:])
            cut = tuple(b.get(field) for field in ("role", "shape", "bar", "length", "A", "B", "inCap"))
            b["mark"] = by_cut[cut]["mark"] if cut in by_cut else "%s-%02d" % (mark, len(by_cut) + 1)
            b["piles"] = piles
            b["total"] = b["perPile"] * piles
            b["kgEach"] = b["length"] / 1000.0 * kg_per_m(b["bar"])
            b["kgTotal"] = b["kgEach"] * b["total"]
            kg_pile += b["kgEach"] * b["perPile"]
            kg_type += b["kgTotal"]
            # Keep every cut for the run slices and placements. Only the schedule combines counts.
            if cut not in by_cut:
                by_cut[cut] = {k: v for k, v in b.items() if k not in ("from", "to", "run", "row", "inCap")}
            else:
                row = by_cut[cut]
                row["perPile"] += b["perPile"]
                row["total"] += b["total"]
                row["kgTotal"] = row["kgEach"] * row["total"]
        if groups is not None:
            hint = None
            if suggest:         # called inside cutting_notices, before this loop moves on
                hint = lambda run: lap_rise(case, t, zones["longitudinal"], chains, ends, blocked, kg_pile, run, level)  # noqa: E731
            issues += cutting_notices(groups, chains, bars[:n_long], stock, main, step, mark, hint,
                                      [c[0] for c in cages[1:]] if CUT["bottom"] else [c[1] for c in cages[:-1]])
            issues += cage_findings(cages, s, mark)
            issues += level_bundles(level_joints(cages, chains, stock, main), mark)
            # C-05 (#1747): a typed projection past the thinnest cap's room, its top cover kept, 50 mm over an H16 and 40 to it.
            if s.get("projection") is not None and caps_found:
                thin, unit = caps_found[0][0], "mm" if s.get("projectionUnit") == "Millimetres" else "d"
                found = []
                for d in sorted({r[2] for line in chains for r in line if r[0] < -TOL}):
                    above = max(-r[0] for line in chains for r in line if r[2] == d)
                    room = thin - embedment - (50.0 if d > 16 else 40.0)
                    if above > room + TOL:
                        found.append((max(0, math.floor((room + TOL) / (d if unit == "d" else 1))), -d, above, room))
                if found:
                    most, d, above, room = min(found)
                    least = above + thin - room
                    stand = under.get(key(mark), [])
                    issues.append(issue("C-05", "Warning", type=mark, bar=-d, projection=s["projection"], unit=unit, above=above,
                                        thickness=thin, embedment=embedment, cover=thin - embedment - room, room=room, most=most, least=least,
                                        piles=sum(1 for v in stand if v < least - TOL), under=len(stand), thickest=max(stand)))
            if s.get("projection") is None and chains:
                first = min((r for line in chains for r in line), key=lambda r: r[0])
                room = caps_found[0][0] - embedment if caps_found else math.inf
                reaches = -first[0] >= room - TOL
                issues.append(issue("K-13", "Warning" if reaches else "Info", type=mark, bar=first[2], length=-first[0],
                                    steel=(steel_of(s) or STEELS[""])[0], concrete=concrete(s)[0],
                                    **({"available": room} if reaches else {})))
        kg_all += kg_type
        for i in issues:        # Z-01's pastToe is of the bars made: none where they are left out (#1968)
            if i["rule"] == "Z-01" and i["data"].get("type") == mark and not any(b["role"] == i["data"]["role"] for b in bars):
                i["data"].pop("pastToe", None)
        if suggest:
            detail += detailing(s, t, bottoms[key(mark)], shafts.get(key(mark), []),
                                dict(as_typed, longitudinal=zones["longitudinal"]), blocked)     # the main bars laid (Z-04)
        # The schedule's rows, and where the bars of each stand: its run, or its zone's row (#1459).
        placements = [dict({k: b[k] for k in ("mark", "role", "perPile", "from", "to")}, run=b.get("run"), row=b.get("row")) for b in bars]
        for b, placement in zip(bars, placements):
            if b.get("inCap"):
                placement["inCap"] = True
        bars = list(by_cut.values())
        actual_laps = [] if groups is None else line_laps(zones["longitudinal"], chains, s, stock, ends)
        if replacement and actual_laps:
            data, bar, replaced = replacement
            longer = main.beside_three(bar)
            if longer > data["used"] + TOL and any(
                    lap["bar"] == bar
                    and abs(lap["to"] - lap["from"] - longer) <= TOL
                    and main.ending(bar, lap["to"]) == longer for lap in actual_laps):
                data["beside"] = longer
            single = main(bar)
            if single < data["used"] - TOL and any(
                    lap["bar"] == bar and abs(lap["to"] - lap["from"] - single) <= TOL for lap in actual_laps):
                data["away"] = single
            others = []
            for size in sorted(replaced.keys() - {bar}, reverse=True):
                lengths = [lap["to"] - lap["from"] for lap in actual_laps if lap["bar"] == size]
                if lengths:
                    values = [size, replaced[size], min(lengths)]
                    if max(lengths) > min(lengths) + TOL:
                        values.append(max(lengths))
                    others.append(",".join(format(v, ".17G") for v in values))
            if others:
                data["others"] = ";".join(others)
        types_out.append(dict(type=mark, piles=piles,
                              computed={role: role not in blocked for role in ROLES},
                              spiralInsideDiameter=Di, cutOff=shared, cap=cap_out, kgPerPile=kg_pile, kgTotal=kg_type, bars=bars, placements=placements, spirals=spiral_out,
                              toe=toe_out, belowCage=below, bottomCover=bottoms[key(mark)],
                              **({"capRings": cap_levels} if s.get("spiralIntoCap") else {}),
                              laps=actual_laps))
    return dict(types=types_out, issues=issues + detail, kgTotal=kg_all)


def value_range(values):
    """The least and the most of a type's values, one value where they are within TOL; None for both with none."""
    if not values:
        return dict(least=None, most=None)
    least, most = min(values), max(values)
    return dict(least=least, most=least if most - least <= TOL else most)


def grid(prefix, type_mark, n, x0=1000.0, y0=2000.0, step=3.6, cut_off=-2.5, toe=-20.5):
    """n piles of one type on a grid of rows of 6, for the coordinates the piles table passes through."""
    return [dict(mark="%s%d" % (prefix, i + 1), type=type_mark, x=x0 + step * (i % 6), y=y0 + step * (i // 6),
                 cutOff=cut_off, toe=toe) for i in range(n)]


def preferences(lap_long=60.0, lap_spiral=60.0, lap_ring=60.0, stock=12000.0, minimum=100.0, past_size="Larger",
                added="AtZoneTop", lap_spacing="PairAsOneBar",
                rings="FromTopWithBottomRing", end_turns="OneAndAHalf", cover=75.0,
                round_as_code=True, shapes="Bs8666Of2005", projection=0.0, embedment=None, bottom_cover=0.0,
                stopping="None", stopping_length=None, stagger="OnePointThreeLaps", lifted=None, joint="Lap", full=None):
    return dict(stockLength=stock, lapLongitudinal=lap_long, lapSpiral=lap_spiral, lapRing=lap_ring,
                minClearSpacing=minimum, cover=cover, barPastSizeChange=past_size,
                addedBarsStart=added, lapClearSpacing=lap_spacing, ringDistribution=rings, spiralEndTurns=end_turns,
                roundAsCode=round_as_code, barShapeReference=shapes, projection=projection, embedment=embedment,
                bottomCover=bottom_cover, barsPastZoneChange=stopping, barsPastZoneChangeLength=stopping_length,
                bundleLapStagger=stagger, maxLiftedCageLength=lifted, spiralAtCageJoint=joint,
                **({"fullStockBars": full} if full else {}))


def cases():
    yield dict(
        id="project-name-overflow",
        note="The name overflows its sheet block. V-07 belongs to the project even before any piles are entered.",
        input=dict(projectNameFits=False, preferences=preferences(), types=[], longitudinal=[], spiral=[], ring=[], piles=[]))

    yield dict(
        id="workbook-spiral",
        note="The owner's workbook (D 1200, cover 75, T12 at 150, 1 m, lap 60 bar diameters) with the exact helix: "
             "12000 + 10483 where the workbook's simplified turn gives 12000 + 10460. No end turns, and lengths to the "
             "whole mm, as the workbook.",
        input=dict(preferences=preferences(end_turns="None", round_as_code=False),
                   types=[dict(mark="W", diameter=1200.0, cover=75.0, cageLength=1000.0, piles=1)],
                   longitudinal=[{"type": "W", "from": 0.0, "to": 1000.0, "count": 10, "bar": 25.0}],
                   spiral=[{"type": "W", "from": 0.0, "to": 1000.0, "bar": 12.0, "pitch": 150.0}],
                   ring=[], piles=grid("W", "W", 1)))
    yield dict(
        id="example-p1",
        note="The study's example pile P1 (#231 issuecomment-7493440403): 24 piles, 20T25 to 10 m then 10T25, "
             "T12 at 100 to 3 m then at 150, T20 rings at 2 m.",
        input=dict(preferences=preferences(), types=[dict(mark="P1", diameter=1200.0, cover=75.0, cageLength=18000.0, piles=24)],
                   longitudinal=[{"type": "P1", "from": 0.0, "to": 10000.0, "count": 20, "bar": 25.0},
                                 {"type": "P1", "from": 10000.0, "to": 18000.0, "count": 10, "bar": 25.0}],
                   spiral=[{"type": "P1", "from": 0.0, "to": 3000.0, "bar": 12.0, "pitch": 100.0},
                           {"type": "P1", "from": 3000.0, "to": 18000.0, "bar": 12.0, "pitch": 150.0}],
                   ring=[{"type": "P1", "from": 0.0, "to": 18000.0, "bar": 20.0, "spacing": 2000.0}],
                   piles=grid("P", "P1", 24)))
    yield dict(
        id="stock-off-the-step",
        note="The study's example pile P1 with a stock length of 12010 at 25 mm rounding (#697): a full bar would be 12025, "
             "longer than its stock bar, so the bars are cut from 12000, the step below it, with a Warning (V-01, #1839).",
        input=dict(preferences=preferences(stock=12010.0), types=[dict(mark="P1", diameter=1200.0, cover=75.0, cageLength=18000.0, piles=24)],
                   longitudinal=[{"type": "P1", "from": 0.0, "to": 10000.0, "count": 20, "bar": 25.0},
                                 {"type": "P1", "from": 10000.0, "to": 18000.0, "count": 10, "bar": 25.0}],
                   spiral=[{"type": "P1", "from": 0.0, "to": 3000.0, "bar": 12.0, "pitch": 100.0},
                           {"type": "P1", "from": 3000.0, "to": 18000.0, "bar": 12.0, "pitch": 150.0}],
                   ring=[{"type": "P1", "from": 0.0, "to": 18000.0, "bar": 20.0, "spacing": 2000.0}],
                   piles=grid("P", "P1", 24)))
    yield dict(
        id="stock-off-the-step-size-change",
        note="A stock length of 12010 at 25 mm (#697) on a cage whose bars change from T25 to T20 at 6.3 m: the bars "
             "are cut from 12000 with a Warning (V-01, #1839), and S-01 checks the lap where the bar size changes.",
        input=dict(preferences=preferences(stock=12010.0, minimum=120.0), types=[dict(mark="P1", diameter=1000.0, cover=75.0, cageLength=12000.0, piles=2)],
                   longitudinal=[{"type": "P1", "from": 0.0, "to": 6300.0, "count": 16, "bar": 25.0},
                                 {"type": "P1", "from": 6300.0, "to": 12000.0, "count": 16, "bar": 20.0}],
                   spiral=[{"type": "P1", "from": 0.0, "to": 12000.0, "bar": 10.0, "pitch": 150.0}],
                   ring=[], piles=grid("P", "P1", 2)))
    yield dict(
        id="stock-off-the-25-step-at-1-mm",
        note="A stock length of 12010 is on the 1 mm step (#697): taken, and the full bars are 12010 long.",
        input=dict(preferences=preferences(stock=12010.0, round_as_code=False), types=[dict(mark="P1", diameter=1200.0, cover=75.0, cageLength=18000.0, piles=24)],
                   longitudinal=[{"type": "P1", "from": 0.0, "to": 10000.0, "count": 20, "bar": 25.0},
                                 {"type": "P1", "from": 10000.0, "to": 18000.0, "count": 10, "bar": 25.0}],
                   spiral=[{"type": "P1", "from": 0.0, "to": 3000.0, "bar": 12.0, "pitch": 100.0},
                           {"type": "P1", "from": 3000.0, "to": 18000.0, "bar": 12.0, "pitch": 150.0}],
                   ring=[{"type": "P1", "from": 0.0, "to": 18000.0, "bar": 20.0, "spacing": 2000.0}],
                   piles=grid("P", "P1", 24)))
    yield dict(
        id="example-p1-whole-mm",
        note="The study's example pile P1 (#231 issuecomment-7493440403): 24 piles, 20T25 to 10 m then 10T25, "
             "T12 at 100 to 3 m then at 150, T20 rings at 2 m; cut lengths rounded up to the whole mm, as before #670.",
        input=dict(preferences=preferences(round_as_code=False), types=[dict(mark="P1", diameter=1200.0, cover=75.0, cageLength=18000.0, piles=24)],
                   longitudinal=[{"type": "P1", "from": 0.0, "to": 10000.0, "count": 20, "bar": 25.0},
                                 {"type": "P1", "from": 10000.0, "to": 18000.0, "count": 10, "bar": 25.0}],
                   spiral=[{"type": "P1", "from": 0.0, "to": 3000.0, "bar": 12.0, "pitch": 100.0},
                           {"type": "P1", "from": 3000.0, "to": 18000.0, "bar": 12.0, "pitch": 150.0}],
                   ring=[{"type": "P1", "from": 0.0, "to": 18000.0, "bar": 20.0, "spacing": 2000.0}],
                   piles=grid("P", "P1", 24)))
    yield dict(
        id="example-p1-projection",
        note="The study's example pile P1 with its bars projecting 40 bar diameters into the cap (#788 item 3, the owner's "
             "«اوافق على الموصى» on #660 issuecomment-7834487602): every one of the 20 T25 lines reaches the cut-off and "
             "starts 1000 mm above it. The 10 full-length lines go from 18000 to 19000, still a stock bar and 8500; the 10 "
             "that stop at 11500 become 12500, longer than a stock bar, so they are cut again: 12000 and 2000. The bars that "
             "stop run one lap past their zone (BarsPastZoneChange OneLap, as before #1494), so the cut is made.",
        input=dict(preferences=preferences(projection=40.0, stopping="OneLap"), types=[dict(mark="P1", diameter=1200.0, cover=75.0, cageLength=18000.0, piles=24)],
                   longitudinal=[{"type": "P1", "from": 0.0, "to": 10000.0, "count": 20, "bar": 25.0},
                                 {"type": "P1", "from": 10000.0, "to": 18000.0, "count": 10, "bar": 25.0}],
                   spiral=[{"type": "P1", "from": 0.0, "to": 3000.0, "bar": 12.0, "pitch": 100.0},
                           {"type": "P1", "from": 3000.0, "to": 18000.0, "bar": 12.0, "pitch": 150.0}],
                   ring=[{"type": "P1", "from": 0.0, "to": 18000.0, "bar": 20.0, "spacing": 2000.0}],
                   piles=grid("P", "P1", 24)))
    yield dict(
        id="projection-reaches-the-cut-off",
        note="Which runs reach the cut-off and project (#788): K1, 8T25 to 600 then 12T25: the 4 bars added start a lap "
             "(1000) above 600, which is at the cut-off, so they project 40 x 25 = 1000 as the first 8 do. K2, 12T32 to "
             "3 m then 12T25, the smaller bars running up the larger bar's lap: the T32 runs project 40 x 32 = 1280, the "
             "T25 runs start 1.72 m down and do not; the T32 bars keep their marks ahead of the T25, as without a "
             "projection. K3, 12T32 to 500 then 12T25: the T25 runs, a line's second run, start a lap (1280) above 500, at "
             "the cut-off, so they project too (#808 gate). K4, 22T20 the whole 12 m: each run, 12800 with its projection, "
             "is cut into a stock bar from -800 and the rest from 10400, so S-01 finds the stock lap from 10400 to 11200, "
             "where it would find none without the projection (#808 gate).",
        input=dict(preferences=preferences(40.0, 60.0, 40.0, past_size="Smaller", projection=40.0, added="OneLapAbove"),
                   types=[dict(mark="K1", diameter=1000.0, cover=75.0, cageLength=9000.0, piles=2),
                          dict(mark="K2", diameter=1200.0, cover=75.0, cageLength=12000.0, piles=3),
                          dict(mark="K3", diameter=1200.0, cover=75.0, cageLength=12000.0, piles=2),
                          dict(mark="K4", diameter=1000.0, cover=75.0, cageLength=12000.0, piles=2)],
                   longitudinal=[{"type": "K1", "from": 0.0, "to": 600.0, "count": 8, "bar": 25.0},
                                 {"type": "K1", "from": 600.0, "to": 9000.0, "count": 12, "bar": 25.0},
                                 {"type": "K2", "from": 0.0, "to": 3000.0, "count": 12, "bar": 32.0},
                                 {"type": "K2", "from": 3000.0, "to": 12000.0, "count": 12, "bar": 25.0},
                                 {"type": "K3", "from": 0.0, "to": 500.0, "count": 12, "bar": 32.0},
                                 {"type": "K3", "from": 500.0, "to": 12000.0, "count": 12, "bar": 25.0},
                                 {"type": "K4", "from": 0.0, "to": 12000.0, "count": 22, "bar": 20.0}],
                   spiral=[{"type": "K1", "from": 0.0, "to": 9000.0, "bar": 10.0, "pitch": 150.0},
                           {"type": "K2", "from": 0.0, "to": 12000.0, "bar": 12.0, "pitch": 150.0},
                           {"type": "K3", "from": 0.0, "to": 12000.0, "bar": 12.0, "pitch": 150.0},
                           {"type": "K4", "from": 0.0, "to": 12000.0, "bar": 10.0, "pitch": 150.0}],
                   ring=[{"type": "K1", "from": 0.0, "to": 9000.0, "bar": 16.0, "spacing": 2500.0},
                         {"type": "K2", "from": 0.0, "to": 12000.0, "bar": 20.0, "spacing": 2500.0}],
                   piles=grid("K", "K1", 2) + grid("J", "K2", 3) + grid("H", "K3", 2) + grid("G", "K4", 2)))
    yield dict(
        id="caps-example-p1",
        note="The study's example pile P1 under four pile caps of one thickness, 1500 mm, with the embedment the owner "
             "approved, 75 mm (#788 item 3; the Pile caps table, issuecomment-7836615841): its cap is 1500 thick, the "
             "soffit 75 below the cut-off. The bars are example-p1's.",
        input=dict(preferences=preferences(embedment=75.0),
                   types=[dict(mark="P1", diameter=1200.0, cover=75.0, cageLength=18000.0, piles=24)],
                   longitudinal=[{"type": "P1", "from": 0.0, "to": 10000.0, "count": 20, "bar": 25.0},
                                 {"type": "P1", "from": 10000.0, "to": 18000.0, "count": 10, "bar": 25.0}],
                   spiral=[{"type": "P1", "from": 0.0, "to": 3000.0, "bar": 12.0, "pitch": 100.0},
                           {"type": "P1", "from": 3000.0, "to": 18000.0, "bar": 12.0, "pitch": 150.0}],
                   ring=[{"type": "P1", "from": 0.0, "to": 18000.0, "bar": 20.0, "spacing": 2000.0}],
                   piles=[dict(p, cap="PC%d" % (i // 6 + 1)) for i, p in enumerate(grid("P", "P1", 24))],
                   caps=[dict(cap="PC%d" % n, thickness=1500.0) for n in range(1, 5)]))
    yield dict(
        id="caps-new-project-embedment",
        note="caps-example-p1 at the embedment a new project starts with, 100 mm (#1635, the owner's answer, "
             "issuecomment-7967481323, after the CRSI Design Guide for Pile Caps (2015), 4 in. for concrete piles; IBC 2018 "
             "1810.3.11's minimum is 75 mm): the soffit is 100 below the cut-off, and the bars are example-p1's.",
        input=dict(preferences=preferences(embedment=100.0),
                   types=[dict(mark="P1", diameter=1200.0, cover=75.0, cageLength=18000.0, piles=24)],
                   longitudinal=[{"type": "P1", "from": 0.0, "to": 10000.0, "count": 20, "bar": 25.0},
                                 {"type": "P1", "from": 10000.0, "to": 18000.0, "count": 10, "bar": 25.0}],
                   spiral=[{"type": "P1", "from": 0.0, "to": 3000.0, "bar": 12.0, "pitch": 100.0},
                           {"type": "P1", "from": 3000.0, "to": 18000.0, "bar": 12.0, "pitch": 150.0}],
                   ring=[{"type": "P1", "from": 0.0, "to": 18000.0, "bar": 20.0, "spacing": 2000.0}],
                   piles=[dict(p, cap="PC%d" % (i // 6 + 1)) for i, p in enumerate(grid("P", "P1", 24))],
                   caps=[dict(cap="PC%d" % n, thickness=1500.0) for n in range(1, 5)]))
    yield dict(
        id="caps-checks",
        note="The pile caps' checks (#788), the embedment blank, so none. The table: PC1 1500, a row with no name and an "
             "impossible thickness, -1, left out unchecked (C-01, no V-01), PC2 1800, ' pc1' again at 2000 and 'PC1 ' a third "
             "time at 2100 (C-02 count 3, PC1's 1500 counts), PC3 at 0 (V-01), PC4 1200, PC5 1800.0000005, a hair above "
             "PC2. C1: two piles under PC2, one under pc1 and one under PC5, so 1500 x 1 and 1800 x 3, PC5 within the "
             "tolerance of 1800 (C-04) and the cap is 1800; one under PC9, which the table lacks (C-03); one under none. "
             "C2: one under PC1, then one under PC4: a tie, so the first pile's 1500 is drawn, though 1200 is listed "
             "first. C3: its one pile under PC3, whose thickness was refused: no cap.",
        input=dict(preferences=preferences(),
                   types=[dict(mark="C1", diameter=900.0, cover=75.0, cageLength=10000.0, piles=None),
                          dict(mark="C2", diameter=900.0, cover=75.0, cageLength=10000.0, piles=None),
                          dict(mark="C3", diameter=900.0, cover=75.0, cageLength=10000.0, piles=None)],
                   longitudinal=[{"type": t, "from": 0.0, "to": 10000.0, "count": 12, "bar": 20.0} for t in ("C1", "C2", "C3")],
                   spiral=[{"type": t, "from": 0.0, "to": 10000.0, "bar": 10.0, "pitch": 150.0} for t in ("C1", "C2", "C3")],
                   ring=[],
                   piles=[dict(p, cap=c) for p, c in zip(grid("C", "C1", 6), ["PC2", "pc1 ", "PC2", "PC9", None, "PC5"])]
                         + [dict(p, cap=c) for p, c in zip(grid("D", "C2", 2), ["PC1", "PC4"])]
                         + [dict(p, cap="PC3") for p in grid("E", "C3", 1)],
                   caps=[dict(cap="PC1", thickness=1500.0), dict(cap="  ", thickness=-1.0), dict(cap="PC2", thickness=1800.0),
                         dict(cap=" pc1", thickness=2000.0), dict(cap="PC3", thickness=0.0), dict(cap="PC4", thickness=1200.0),
                         dict(cap="PC1 ", thickness=2100.0), dict(cap="PC5", thickness=1800.0000005)]))
    def past(name, note, bars, thick, piles=("PC1", "PC1"), projection=40.0, unit=None, embedment=75.0, size=None):
        """A 10 m cage of 12 `bars` under the caps `thick`, its piles' caps named in `piles`; `size` changes the bars at 500."""
        zones = [(0.0, 10000.0, bars)] if size is None else [(0.0, 500.0, bars), (500.0, 10000.0, size)]
        s = preferences(embedment=embedment, projection=projection)
        return dict(id="caps-past-" + name, note="C-05 (#1747): " + note, input=dict(
            preferences=dict(s, projectionUnit=unit) if unit else s,
            types=[dict(mark="Q1", diameter=1000.0, cover=75.0, cageLength=10000.0, piles=None)],
            longitudinal=[{"type": "Q1", "from": a, "to": b, "count": 12, "bar": d} for a, b, d in zones],
            spiral=[{"type": "Q1", "from": 0.0, "to": 10000.0, "bar": 10.0, "pitch": 150.0}], ring=[],
            piles=[dict(g, cap=c) for g, c in zip(grid("Q", "Q1", len(piles)), piles)],
            caps=[dict(cap="PC%d" % (i + 1), thickness=t) for i, t in enumerate(thick)]))

    yield past("thin", "case 14's cap of 600: 1,000 above, 475 of room, 19 diameters at the most, 1,125 thick at the least.", 25.0, (600.0,))
    yield past("fits", "1,125 takes them: nothing said.", 25.0, (1125.0,))
    yield past("h16", "An H16 keeps 40 of cover: 755 takes it and 754 does not.", 16.0, (754.0,))
    yield past("no-room", "A cap of 100 has 25 less than none.", 25.0, (100.0,))
    yield past("tied-caps", "C-04 draws the first pile's thicker cap.", 25.0, (1800.0, 1500.0), ("PC1", "PC2"))
    yield past("two-caps", "One pile of three under the thin cap: C-04, and C-05 with that pile alone.", 25.0, (1500.0, 900.0), ("PC1", "PC2", "PC1"))
    yield past("mm", "800 mm typed under a cap of 900: 775 fits.", 25.0, (900.0,), projection=800.0, unit="Millimetres")
    yield past("two-sizes", "H16 to 500 and H32 that laps up to the cut-off: the H32 allows less.", 16.0, (700.0,), size=32.0)
    yield dict(
        id="caps-embedment-refused",
        note="An embedment of 1200 mm is refused (V-01, 0 to 1000 the session's own range): it stops no bar, and is "
             "read as blank, none (#1839).",
        input=dict(preferences=preferences(embedment=1200.0),
                   types=[dict(mark="E1", diameter=900.0, cover=75.0, cageLength=10000.0, piles=None)],
                   longitudinal=[{"type": "E1", "from": 0.0, "to": 10000.0, "count": 12, "bar": 20.0}],
                   spiral=[{"type": "E1", "from": 0.0, "to": 10000.0, "bar": 10.0, "pitch": 150.0}],
                   ring=[],
                   piles=[dict(p, cap="PC1") for p in grid("E", "E1", 2)],
                   caps=[dict(cap="PC1", thickness=1500.0)]))
    yield dict(
        id="caps-cut-offs",
        note="The type's cut-off level (#788 3b2, the owner's «Real levels», issuecomment-7864135860), embedment 75, every "
             "pile under PC1, 1500: K1's two piles share -1.5, so K1 has it; K2's differ, -2.5 and -3.0; one of K3's "
             "is blank, and that pile's levels go unchecked: neither K2 nor K3 has one. K2's piles are 11.5 "
             "and 11.0 m long (P-07).",
        input=dict(preferences=preferences(embedment=75.0),
                   types=[dict(mark=k, diameter=900.0, cover=75.0, cageLength=10000.0, piles=None) for k in ("K1", "K2", "K3")],
                   longitudinal=[{"type": k, "from": 0.0, "to": 10000.0, "count": 12, "bar": 20.0} for k in ("K1", "K2", "K3")],
                   spiral=[{"type": k, "from": 0.0, "to": 10000.0, "bar": 10.0, "pitch": 150.0} for k in ("K1", "K2", "K3")],
                   ring=[],
                   piles=[dict(p, cap="PC1") for p in grid("K", "K1", 2, cut_off=-1.5, toe=-12.0)]
                         + [dict(p, cap="PC1", cutOff=c) for p, c in zip(grid("L", "K2", 2, toe=-14.0), [-2.5, -3.0])]
                         + [dict(p, cap="PC1", cutOff=c) for p, c in zip(grid("M", "K3", 2, toe=-14.0), [-2.5, None])],
                   caps=[dict(cap="PC1", thickness=1500.0)]))
    yield dict(
        id="spiral-sizes-and-ring-zones",
        note="Two types, laps 40/48/30. Q1: two spiral sizes (the T16 sets the cage), rings at 2 m then 3 m sharing "
             "the 6 m ring. Q2: rings at 2 m to 5 m with a ring at 5 m, the zone's bottom, then at 2.5 m: the ring at "
             "5 m is counted once, with the zone above. Zones given out of order. Q1 takes the project's cover, 75.",
        input=dict(preferences=preferences(40.0, 48.0, 30.0),
                   types=[dict(mark="Q1", diameter=1000.0, cover=None, cageLength=15000.0, piles=7),
                          dict(mark="Q2", diameter=800.0, cover=50.0, cageLength=15000.0, piles=5)],
                   longitudinal=[{"type": "Q1", "from": 6000.0, "to": 15000.0, "count": 12, "bar": 20.0},
                                 {"type": "Q1", "from": 0.0, "to": 6000.0, "count": 16, "bar": 20.0},
                                 {"type": "q2", "from": 0.0, "to": 15000.0, "count": 12, "bar": 16.0}],
                   spiral=[{"type": "Q1", "from": 4000.0, "to": 15000.0, "bar": 12.0, "pitch": 200.0},
                           {"type": "Q1", "from": 0.0, "to": 4000.0, "bar": 16.0, "pitch": 100.0},
                           {"type": "Q2", "from": 0.0, "to": 15000.0, "bar": 10.0, "pitch": 150.0}],
                   ring=[{"type": "Q1", "from": 0.0, "to": 6000.0, "bar": 16.0, "spacing": 2000.0},
                         {"type": "Q1", "from": 6000.0, "to": 15000.0, "bar": 16.0, "spacing": 3000.0},
                         {"type": "Q2", "from": 0.0, "to": 5000.0, "bar": 16.0, "spacing": 2000.0},
                         {"type": "Q2", "from": 5000.0, "to": 15000.0, "bar": 12.0, "spacing": 2500.0}],
                   piles=grid("A", "Q1", 7) + grid("B", " q2 ", 5, x0=1100.0)))
    yield dict(
        id="curtailment-at-the-bottom",
        note="Bars that stop 1 m above the cage bottom run one lap (1 m, BarsPastZoneChange OneLap) to the bottom "
             "and join the full-length group; a 12 m run is one stock bar. C1's number of piles is left out: its 3 rows "
             "in the piles table count.",
        input=dict(preferences=preferences(40.0, 60.0, 40.0, stopping="OneLap"),
                   types=[dict(mark="C1", diameter=900.0, cover=75.0, cageLength=12000.0, piles=None)],
                   longitudinal=[{"type": "C1", "from": 0.0, "to": 9000.0, "count": 16, "bar": 25.0},
                                 {"type": "C1", "from": 9000.0, "to": 11000.0, "count": 12, "bar": 25.0},
                                 {"type": "C1", "from": 11000.0, "to": 12000.0, "count": 8, "bar": 25.0}],
                   spiral=[{"type": "C1", "from": 0.0, "to": 12000.0, "bar": 10.0, "pitch": 150.0}],
                   ring=[{"type": "C1", "from": 0.0, "to": 12000.0, "bar": 16.0, "spacing": 2500.0}],
                   piles=grid("C", "C1", 3)))
    yield dict(
        id="long-cage",
        note="A 30 m cage: T32 runs need three stock bars, the spiral many.",
        input=dict(preferences=preferences(50.0, 60.0, 40.0),
                   types=[dict(mark="L1", diameter=1500.0, cover=75.0, cageLength=30000.0, piles=2)],
                   longitudinal=[{"type": "L1", "from": 0.0, "to": 30000.0, "count": 24, "bar": 32.0}],
                   spiral=[{"type": "L1", "from": 0.0, "to": 30000.0, "bar": 10.0, "pitch": 150.0}],
                   ring=[{"type": "L1", "from": 0.0, "to": 30000.0, "bar": 20.0, "spacing": 2500.0}],
                   piles=grid("L", "L1", 2, toe=-32.5)))
    yield dict(
        id="zones-that-do-not-cover",
        note="E1: a gap in the longitudinal zones, an overlap in the spiral zones, which block "
             "both. Rings run to the typed end past the cage bottom (#1839). E2: no spiral zones, so "
             "no spiral; its longitudinal bars and rings are made. E3 has a number of piles of 0.",
        input=dict(preferences=preferences(),
                   types=[dict(mark="E1", diameter=1000.0, cover=75.0, cageLength=10000.0, piles=2),
                          dict(mark="E2", diameter=1000.0, cover=75.0, cageLength=10000.0, piles=2),
                          dict(mark="E3", diameter=600.0, cover=75.0, cageLength=6000.0, piles=0)],
                   longitudinal=[{"type": "E1", "from": 0.0, "to": 4000.0, "count": 16, "bar": 20.0},
                                 {"type": "E1", "from": 4500.0, "to": 10000.0, "count": 12, "bar": 20.0},
                                 {"type": "E2", "from": 0.0, "to": 10000.0, "count": 12, "bar": 20.0},
                                 {"type": "E3", "from": 0.0, "to": 6000.0, "count": 8, "bar": 16.0}],
                   spiral=[{"type": "E1", "from": 0.0, "to": 3000.0, "bar": 10.0, "pitch": 100.0},
                           {"type": "E1", "from": 2500.0, "to": 10000.0, "bar": 10.0, "pitch": 150.0},
                           {"type": "E3", "from": 500.0, "to": 6000.0, "bar": 10.0, "pitch": 150.0}],
                   ring=[{"type": "E1", "from": 0.0, "to": 10500.0, "bar": 16.0, "spacing": 2500.0},
                         {"type": "E2", "from": 0.0, "to": 10000.0, "bar": 16.0, "spacing": 2500.0}],
                   piles=grid("E", "E1", 2) + grid("F", "E2", 2)))
    yield dict(
        id="clear-spacing",
        note="A 600 mm pile with 14T20 at the top: the clear spacing is about 71 mm, under 100 mm, a warning; the "
             "bars are still cut. The minimum is the project's number.",
        input=dict(preferences=preferences(40.0, 60.0, 40.0),
                   types=[dict(mark="S1", diameter=600.0, cover=75.0, cageLength=9000.0, piles=4)],
                   longitudinal=[{"type": "S1", "from": 0.0, "to": 5000.0, "count": 14, "bar": 20.0},
                                 {"type": "S1", "from": 5000.0, "to": 9000.0, "count": 8, "bar": 20.0}],
                   spiral=[{"type": "S1", "from": 0.0, "to": 9000.0, "bar": 10.0, "pitch": 150.0}],
                   ring=[],
                   piles=grid("S", "S1", 4)))
    yield dict(
        id="counts-and-levels",
        note="The number of piles entered and the piles table (#310 issuecomment-7747486697): N1 is entered as 6 and "
             "has 5 rows, with or without coordinates, so the schedule takes 5 and warns (P-06); 4 of them have "
             "coordinates, the fifth an easting and no northing, which P-04 warns; one N1 pile is 9.5 m long for "
             "a 10 m cage, one has its toe above its cut-off, one has no toe and is not checked. N2 is entered as 3 and "
             "has one row, with levels and no coordinates: the schedule takes 1 and warns (P-06), and P-04 is silent. N3 is entered as 0 and has no "
             "rows.",
        input=dict(preferences=preferences(),
                   types=[dict(mark="N1", diameter=900.0, cover=75.0, cageLength=10000.0, piles=6),
                          dict(mark="N2", diameter=900.0, cover=75.0, cageLength=10000.0, piles=3),
                          dict(mark="N3", diameter=700.0, cover=75.0, cageLength=8000.0, piles=0)],
                   longitudinal=[{"type": "N1", "from": 0.0, "to": 10000.0, "count": 12, "bar": 20.0},
                                 {"type": "N2", "from": 0.0, "to": 10000.0, "count": 12, "bar": 20.0},
                                 {"type": "N3", "from": 0.0, "to": 8000.0, "count": 8, "bar": 16.0}],
                   spiral=[{"type": "N1", "from": 0.0, "to": 10000.0, "bar": 10.0, "pitch": 150.0},
                           {"type": "N2", "from": 0.0, "to": 10000.0, "bar": 10.0, "pitch": 150.0},
                           {"type": "N3", "from": 0.0, "to": 8000.0, "bar": 10.0, "pitch": 150.0}],
                   ring=[{"type": "N1", "from": 0.0, "to": 10000.0, "bar": 16.0, "spacing": 2500.0},
                         {"type": "N2", "from": 0.0, "to": 10000.0, "bar": 16.0, "spacing": 2500.0}],
                   piles=[dict(mark="N-1", type="N1", x=1000.0, y=2000.0, cutOff=-1.5, toe=-11.5),
                          dict(mark="N-2", type="n1 ", x=1003.6, y=2000.0, cutOff=-1.5, toe=-11.0),
                          dict(mark="N-3", type="N1", x=1007.2, y=2000.0, cutOff=-11.5, toe=-1.5),
                          dict(mark="N-4", type="N1", x=1010.8, y=2000.0, cutOff=-1.5, toe=None),
                          dict(mark="N-5", type="N1", x=1014.4, y=None, cutOff=None, toe=None),
                          dict(mark="N2-1", type="N2", x=None, y=None, cutOff=-1.5, toe=-11.5)]))
    yield dict(
        id="lengths-in-a-type",
        note="P-07 (#592, «طول الخازوق (مُوصى به)»): L1's piles are 12 m (two, at two seats), 13 m (one), and one whose "
             "toe is above its cut-off, which has no length and is warned by P-05 alone. The cage is 11 m, so P-05 holds "
             "for the others.",
        input=dict(preferences=preferences(),
                   types=[dict(mark="L1", diameter=900.0, cover=75.0, cageLength=11000.0, piles=4)],
                   longitudinal=[{"type": "L1", "from": 0.0, "to": 11000.0, "count": 12, "bar": 20.0}],
                   spiral=[{"type": "L1", "from": 0.0, "to": 11000.0, "bar": 10.0, "pitch": 150.0}],
                   ring=[{"type": "L1", "from": 0.0, "to": 11000.0, "bar": 16.0, "spacing": 2500.0}],
                   piles=[dict(mark="L-1", type="L1", x=1000.0, y=2000.0, cutOff=-2.0, toe=-15.0),
                          dict(mark="L-2", type="L1", x=1003.6, y=2000.0, cutOff=-2.0, toe=-14.0),
                          dict(mark="L-3", type="L1", x=1007.2, y=2000.0, cutOff=-3.0, toe=-15.0),
                          dict(mark="L-4", type="L1", x=1010.8, y=2000.0, cutOff=-15.0, toe=-3.0)]))
    yield dict(
        id="counted-as-typed",
        note="P-08 (#1962): Piles holds two T1 piles and none of T2 or T3, so T2 is counted from its typed 4 and says so; T3's "
             "typed 0 gives P-03 alone.",
        input=dict(preferences=preferences(),
                   types=[dict(mark=m, diameter=900.0, cover=75.0, cageLength=11000.0, piles=n) for m, n in (("T1", 2), ("T2", 4), ("T3", 0))],
                   longitudinal=[{"type": m, "from": 0.0, "to": 11000.0, "count": 12, "bar": 20.0} for m in ("T1", "T2", "T3")],
                   spiral=[{"type": m, "from": 0.0, "to": 11000.0, "bar": 10.0, "pitch": 150.0} for m in ("T1", "T2", "T3")],
                   ring=[{"type": m, "from": 0.0, "to": 11000.0, "bar": 16.0, "spacing": 2500.0} for m in ("T1", "T2", "T3")],
                   piles=[dict(mark="T-1", type="T1", x=1000.0, y=2000.0, cutOff=-2.0, toe=-15.0),
                          dict(mark="T-2", type="T1", x=1003.6, y=2000.0, cutOff=-2.0, toe=-15.0)]))
    yield dict(
        id="rising-count",
        note="A count that rises, then falls (#231 issuecomment-7517020486, (3)): 10T25 to 4 m, 20T25 to 9 m, 12T25 to "
             "15 m. The 10 bars added start one lap (1 m) above 4 m; at 9 m the bars added last stop first, 8 of them, "
             "at the zone's end (#1494).",
        input=dict(preferences=preferences(40.0, 60.0, 40.0, added="OneLapAbove"),
                   types=[dict(mark="R1", diameter=1000.0, cover=75.0, cageLength=15000.0, piles=3)],
                   longitudinal=[{"type": "R1", "from": 0.0, "to": 4000.0, "count": 10, "bar": 25.0},
                                 {"type": "R1", "from": 4000.0, "to": 9000.0, "count": 20, "bar": 25.0},
                                 {"type": "R1", "from": 9000.0, "to": 15000.0, "count": 12, "bar": 25.0}],
                   spiral=[{"type": "R1", "from": 0.0, "to": 15000.0, "bar": 10.0, "pitch": 150.0}],
                   ring=[{"type": "R1", "from": 0.0, "to": 15000.0, "bar": 16.0, "spacing": 2500.0}],
                   piles=grid("R", "R1", 3)))
    yield dict(
        id="size-change",
        note="A bar size per zone (#231 issuecomment-7517020486, (2)), with the options left at their first choice: "
             "20T32 to 5 m, then 20T25 to 14 m. The T32 bars run the larger bar's lap (40 x 32 = 1280) down past 5 m; "
             "the rings above 6280 sit inside the T32 bars, those below inside the T25. Over that lap the 20 lapped "
             "pairs have 98.5 mm clear, just under 100: S-01.",
        input=dict(preferences=preferences(40.0, 60.0, 40.0),
                   types=[dict(mark="M1", diameter=1200.0, cover=75.0, cageLength=14000.0, piles=4)],
                   longitudinal=[{"type": "M1", "from": 0.0, "to": 5000.0, "count": 20, "bar": 32.0},
                                 {"type": "M1", "from": 5000.0, "to": 14000.0, "count": 20, "bar": 25.0}],
                   spiral=[{"type": "M1", "from": 0.0, "to": 14000.0, "bar": 12.0, "pitch": 150.0}],
                   ring=[{"type": "M1", "from": 0.0, "to": 14000.0, "bar": 20.0, "spacing": 2000.0}],
                   piles=grid("M", "M1", 4)))
    yield dict(
        id="size-change-options",
        note="The other choice of each option: the smaller bar runs on, by the larger bar's lap (40 x 25 = 1000), and "
             "bars added at their zone's top. M2: 12T20 to 6 m, then 18T25 to 13 m: the T20 bars run down to 7 m, and "
             "all 18 T25 bars start at 6 m; the rings from 6 m down sit inside the T25. M3 changes size across a gap: Z-01 stops its "
             "longitudinal bars and its rings, and leaves its spiral.",
        input=dict(preferences=preferences(40.0, 60.0, 40.0, past_size="Smaller", added="AtZoneTop"),
                   types=[dict(mark="M2", diameter=1000.0, cover=75.0, cageLength=13000.0, piles=2),
                          dict(mark="M3", diameter=1000.0, cover=75.0, cageLength=10000.0, piles=2)],
                   longitudinal=[{"type": "M2", "from": 0.0, "to": 6000.0, "count": 12, "bar": 20.0},
                                 {"type": "M2", "from": 6000.0, "to": 13000.0, "count": 18, "bar": 25.0},
                                 {"type": "M3", "from": 0.0, "to": 5000.0, "count": 16, "bar": 25.0},
                                 {"type": "M3", "from": 5500.0, "to": 10000.0, "count": 16, "bar": 20.0}],
                   spiral=[{"type": "M2", "from": 0.0, "to": 13000.0, "bar": 10.0, "pitch": 150.0},
                           {"type": "M3", "from": 0.0, "to": 10000.0, "bar": 10.0, "pitch": 150.0}],
                   ring=[{"type": "M2", "from": 0.0, "to": 13000.0, "bar": 16.0, "spacing": 2500.0},
                         {"type": "M3", "from": 0.0, "to": 10000.0, "bar": 16.0, "spacing": 2500.0}],
                   piles=grid("A", "M2", 2) + grid("B", "M3", 2)))

    def laps(lap_spacing):
        return dict(preferences=preferences(40.0, 60.0, 40.0, lap_spacing=lap_spacing, stopping="OneLap", added="OneLapAbove"),
                    types=[dict(mark="L4", diameter=1000.0, cover=75.0, cageLength=18000.0, piles=2),
                           dict(mark="L5", diameter=1000.0, cover=75.0, cageLength=12000.0, piles=3),
                           dict(mark="L6", diameter=1000.0, cover=75.0, cageLength=12000.0, piles=2)],
                    longitudinal=[{"type": "L4", "from": 0.0, "to": 11500.0, "count": 16, "bar": 25.0},
                                  {"type": "L4", "from": 11500.0, "to": 18000.0, "count": 16, "bar": 20.0},
                                  {"type": "L5", "from": 0.0, "to": 6000.0, "count": 10, "bar": 25.0},
                                  {"type": "L5", "from": 6000.0, "to": 12000.0, "count": 20, "bar": 20.0},
                                  {"type": "L6", "from": 0.0, "to": 6000.0, "count": 20, "bar": 25.0},
                                  {"type": "L6", "from": 6000.0, "to": 7500.0, "count": 12, "bar": 25.0},
                                  {"type": "L6", "from": 7500.0, "to": 12000.0, "count": 20, "bar": 25.0}],
                    spiral=[{"type": "L4", "from": 0.0, "to": 18000.0, "bar": 10.0, "pitch": 150.0},
                            {"type": "L5", "from": 0.0, "to": 12000.0, "bar": 10.0, "pitch": 150.0},
                            {"type": "L6", "from": 0.0, "to": 12000.0, "bar": 10.0, "pitch": 150.0}],
                    ring=[{"type": "L4", "from": 0.0, "to": 18000.0, "bar": 16.0, "spacing": 2500.0},
                          {"type": "L5", "from": 0.0, "to": 12000.0, "bar": 16.0, "spacing": 2500.0},
                          {"type": "L6", "from": 0.0, "to": 12000.0, "bar": 16.0, "spacing": 2500.0}],
                    piles=grid("L", "L4", 2) + grid("K", "L5", 3) + grid("S", "L6", 2))

    yield dict(
        id="laps-and-spacing",
        note="S-01 at the laps, each bar line's lapped bars as one bar (#231 issuecomment-7550283817). L4: 16T25 to "
             "11.5 m, then 16T20; the T25 run, 12500 with its 1000 lap past 11.5 m, takes a 12 m stock bar and the rest "
             "from 11 m, so from 11.5 to 12 m each bar line holds three bars: 87.0 mm clear over the lap from 11 to "
             "12.5 m, under 100. L5: 10T25 to 6 m, then 20T20: from 6 to 7 m, 10 lapped pairs and the 10 bars added "
             "from 5.2 m: 80.9 mm. L6: eight bars would overlap their replacements by only 500 mm. "
             "They continue through the middle zone (#1618), leaving 20 bars and no lap there.",
        input=laps("PairAsOneBar"))
    yield dict(
        id="laps-each-bar-alone",
        note="The same cages, each bar at a lap counted alone (LapClearSpacing EachBarAlone): L4's 48 bars from 11.5 to "
             "12 m give 27.6 mm; L5's 30 bars from 6 to 7 m give 59.1 mm. L6 has no lap.",
        input=laps("EachBarAlone"))

    def rings(distribution):
        return dict(preferences=preferences(40.0, 60.0, 40.0, rings=distribution),
                    types=[dict(mark="G1", diameter=1000.0, cover=75.0, cageLength=12000.0, piles=2),
                           dict(mark="G2", diameter=1000.0, cover=75.0, cageLength=12000.0, piles=2)],
                    longitudinal=[{"type": "G1", "from": 0.0, "to": 6300.0, "count": 16, "bar": 25.0},
                                  {"type": "G1", "from": 6300.0, "to": 12000.0, "count": 16, "bar": 20.0},
                                  {"type": "G2", "from": 0.0, "to": 12000.0, "count": 16, "bar": 20.0}],
                    spiral=[{"type": "G1", "from": 0.0, "to": 12000.0, "bar": 10.0, "pitch": 150.0},
                            {"type": "G2", "from": 0.0, "to": 12000.0, "bar": 10.0, "pitch": 150.0}],
                    ring=[{"type": "G1", "from": 0.0, "to": 12000.0, "bar": 16.0, "spacing": 2600.0},
                          {"type": "G2", "from": 0.0, "to": 5000.0, "bar": 16.0, "spacing": 2000.0},
                          {"type": "G2", "from": 5000.0, "to": 12000.0, "bar": 12.0, "spacing": 2500.0}],
                    piles=grid("G", "G1", 2) + grid("H", "G2", 2))

    yield dict(
        id="rings-even",
        note="Rings spread evenly with a ring at each end (RingDistribution EvenWithBothEnds). G1: T16 at 2.6 m from "
             "75 mm (#1561) to 12 m become 6 at 2.385 m; the T25 bars end at 7.3 m, so 4 rings sit inside them and 2 inside the T20. G2: "
             "4 T16 over 75 mm to 5 m at 1.64 m, then 3 T12 to 12 m at 2.33 m, the ring at 5 m counted once, with the zone "
             "above.",
        input=rings("EvenWithBothEnds"))
    yield dict(
        id="rings-from-top",
        note="Rings from each zone's top at its spacing alone (RingDistribution FromTop), v0.1's first reading. G1: 5 "
             "rings, 3 inside the T25 and 2 inside the T20, and none in the last 1.6 m. G2: 3 T16 at 75, 2,075 and 4,075 mm, then "
             "3 T12 from 5 m.",
        input=rings("FromTop"))
    yield dict(
        id="head-zones-in-the-top-75",
        note="The first ring and turn sit 75 mm below the head (#1561), whatever the first zone. H1's first spiral and ring "
             "zones end at 40: they make nothing, and the next zones start at 75, the spiral with its top end's turns. H2's "
             "end at 75: no turn, and one ring at 75, which the next ring zone does not count again. H3's end at 80: a turn "
             "of 5 mm and the end's, and one ring at 75 and one at 80, its bottom, which the next zone does not count again.",
        input=dict(preferences=preferences(40.0, 60.0, 40.0),
                   types=[dict(mark=m, diameter=1000.0, cover=75.0, cageLength=12000.0, piles=2) for m in ("H1", "H2", "H3")],
                   longitudinal=[{"type": m, "from": 0.0, "to": 12000.0, "count": 16, "bar": 20.0} for m in ("H1", "H2", "H3")],
                   spiral=[z for m, end in (("H1", 40.0), ("H2", 75.0), ("H3", 80.0)) for z in
                           ({"type": m, "from": 0.0, "to": end, "bar": 10.0, "pitch": 100.0},
                            {"type": m, "from": end, "to": 12000.0, "bar": 10.0, "pitch": 150.0})],
                   ring=[z for m, end in (("H1", 40.0), ("H2", 75.0), ("H3", 80.0)) for z in
                         ({"type": m, "from": 0.0, "to": end, "bar": 16.0, "spacing": 1000.0},
                          {"type": m, "from": end, "to": 12000.0, "bar": 16.0, "spacing": 2500.0})],
                   piles=grid("A", "H1", 2) + grid("B", "H2", 2) + grid("C", "H3", 2)))
    yield dict(
        id="rings-bs8666-2020",
        note="rings-from-top under BS 8666:2020 (BarShapeReference Bs8666Of2020, #1555), whose shape 75 adds 25 mm to "
             "the ring's length before the step rounds it: G1's T16 rings are 3075 inside the T25 and 3100 inside the "
             "T20, where 2005 gives 3050 and 3075; G2's T16 are 3100 and its T12 2950, where 2005 gives 3075 and 2925. "
             "Every other bar and every code is rings-from-top's.",
        input=dict(rings("FromTop"), preferences=preferences(40.0, 60.0, 40.0, rings="FromTop", shapes="Bs8666Of2020")))

    def p1_zones(mark):
        return dict(longitudinal=[{"type": mark, "from": 0.0, "to": 10000.0, "count": 20, "bar": 25.0},
                                  {"type": mark, "from": 10000.0, "to": 18000.0, "count": 10, "bar": 25.0}],
                    spiral=[{"type": mark, "from": 0.0, "to": 3000.0, "bar": 12.0, "pitch": 100.0},
                            {"type": mark, "from": 3000.0, "to": 18000.0, "bar": 12.0, "pitch": 150.0}],
                    ring=[{"type": mark, "from": 0.0, "to": 18000.0, "bar": 20.0, "spacing": 2000.0}])

    marks = ("B1", "B2", "B3", "B4")
    zones = [p1_zones(m) for m in marks]
    yield dict(
        id="bottom-cover",
        note="The bottom cover (#1304), P1's cage and zones under four marks, the preferences' bottom cover blank, so 75. "
             "B1: 18000 between a cut-off of -2.5 and a toe of -20.5, so 18075 > 18000: P-05 for each pile. B2 gives its "
             "own 0: no P-05. B3's toe is -20.575: 18075 fits. B4 gives -1: refused (V-01), and P-05 does not check it, though its toe of -20.45 leaves only 17950.",
        input=dict(preferences=preferences(bottom_cover=None),
                   types=[dict(mark="B1", diameter=1200.0, cover=75.0, cageLength=18000.0, piles=2),
                          dict(mark="B2", diameter=1200.0, cover=75.0, cageLength=18000.0, piles=2, bottomCover=0.0),
                          dict(mark="B3", diameter=1200.0, cover=75.0, cageLength=18000.0, piles=2),
                          dict(mark="B4", diameter=1200.0, cover=75.0, cageLength=18000.0, piles=2, bottomCover=-1.0)],
                   longitudinal=sum((z["longitudinal"] for z in zones), []),
                   spiral=sum((z["spiral"] for z in zones), []),
                   ring=sum((z["ring"] for z in zones), []),
                   piles=grid("A", "B1", 2) + grid("B", "B2", 2) + grid("C", "B3", 2, toe=-20.575) + grid("D", "B4", 2, toe=-20.45)))
    yield dict(
        id="bottom-cover-refused",
        note="example-p1 with the preferences' bottom cover 600, over 500: refused once on Settings (V-01), and P-05 "
             "does not check P1's cage.",
        input=dict(preferences=preferences(bottom_cover=600.0),
                   types=[dict(mark="P1", diameter=1200.0, cover=75.0, cageLength=18000.0, piles=24)],
                   piles=grid("P", "P1", 24), **p1_zones("P1")))
    yield dict(
        id="bottom-cover-refused-not-taken",
        note="The preferences' bottom cover 600, over 500, and P1 gives its own 75: no type takes the 600, so no V-01. The "
             "toe of -20.575 leaves 18075: P1's cage and its 75 fit (#1468).",
        input=dict(preferences=preferences(bottom_cover=600.0),
                   types=[dict(mark="P1", diameter=1200.0, cover=75.0, cageLength=18000.0, piles=2, bottomCover=75.0)],
                   piles=grid("P", "P1", 2, toe=-20.575), **p1_zones("P1")))
    greatest = [p1_zones(m) for m in ("B1", "B2")]
    yield dict(
        id="bottom-cover-greatest",
        note="500 is the greatest bottom cover taken, no V-01 (#1468). B1 takes the preferences' and B2 gives its own. The "
             "piles are 18475, and each cage and its 500 need 18500: P-05 for each pile.",
        input=dict(preferences=preferences(bottom_cover=500.0),
                   types=[dict(mark="B1", diameter=1200.0, cover=75.0, cageLength=18000.0, piles=1),
                          dict(mark="B2", diameter=1200.0, cover=75.0, cageLength=18000.0, piles=1, bottomCover=500.0)],
                   longitudinal=sum((z["longitudinal"] for z in greatest), []),
                   spiral=sum((z["spiral"] for z in greatest), []),
                   ring=sum((z["ring"] for z in greatest), []),
                   piles=grid("A", "B1", 1, toe=-20.975) + grid("B", "B2", 1, toe=-20.975)))
    fields = dict(cslTubeDiameter=50.0, cslAboveCutOff=1000.0, spacerFewest=4.0, spacerSpacing=2400.0,
                  overCasting=1000.0, positionTolerance=75.0, verticalityTolerance=75.0)
    piles = grid("P", "P1", 2)
    held = dict(concreteGrade="C40", slump="180 +/- 20", concreteMethod="Tremie", concreteTests="CSL", steelGrade="B500B",
                testPileTitle="PileTypeTestPile", settingOutPiles="Project", coordinateGrid="Wgs84UtmZone38N")
    yield dict(
        id="model-fields",
        note="#1132's inputs (#1488) at the owner's values, with every text and option given, P1 a test pile with 6 CSL "
             "tubes and its two piles a platform: example-p1's schedule, and no issue, since nothing reads them yet.",
        input=dict(preferences=dict(preferences(), **fields, **held),
                   types=[dict(mark="P1", diameter=1200.0, cover=75.0, cageLength=18000.0, piles=2, cslTubes=6.0,
                               testPile=True)],
                   piles=[dict(p, platform=0.5) for p in piles], **p1_zones("P1")))
    for end, at in (("low", 1), ("high", 2)):
        yield dict(
            id="model-fields-" + end,
            note="#1132's inputs (#1488) each at the %s end of its range, ends included: no issue." % end,
            input=dict(preferences=dict(preferences(), **{f[0][0].lower() + f[0][1:]: f[at] for f in MODEL_FIELDS}),
                       types=[dict(mark="P1", diameter=1200.0, cover=75.0, cageLength=18000.0, piles=2,
                                   cslTubes=0.0 if at == 1 else 16.0)],
                       piles=[dict(p, platform=-1000.0 if at == 1 else 10000.0) for p in piles], **p1_zones("P1")))
    yield dict(
        id="model-fields-refused",
        note="#1132's inputs (#1488) each one step outside its range, the spacers' fewest 2.5 not whole, a CSL tube count "
             "of 17 and a platform of 10001 m: a V-01 for each, and the schedule as example-p1's, since none stops a bar.",
        input=dict(preferences=dict(preferences(), cslTubeDiameter=201.0, cslAboveCutOff=-1.0, spacerFewest=2.5,
                                    spacerSpacing=499.0, overCasting=3001.0, positionTolerance=-1.0,
                                    verticalityTolerance=9.0),
                   types=[dict(mark="P1", diameter=1200.0, cover=75.0, cageLength=18000.0, piles=2, cslTubes=17.0)],
                   piles=[dict(piles[0], platform=10001.0), piles[1]], **p1_zones("P1")))


def d1000_count_drop(**options):
    """#1494's pile: Ø1000, cover 100, 25 m from the cut-off to the toe, a 24,900 cage with 100 of bottom cover, bars
    1,700 above the cut-off (53.125Ø), 26T32 to 20,900 then 13T32, the spiral T16 at 150 then T12 at 150, laps 1,400
    (43.75Ø) and 50Ø, 12 m stock bars cut to the whole mm, one pile, no rings."""
    options.setdefault("added", "OneLapAbove")  # #1494's existing workbook
    return dict(preferences=preferences(lap_long=43.75, lap_spiral=50.0, cover=100.0, round_as_code=False, projection=53.125,
                                        bottom_cover=100.0, **options),
                types=[dict(mark="D1000", diameter=1000.0, cover=100.0, cageLength=24900.0, piles=1, bottomCover=100.0)],
                longitudinal=[{"type": "D1000", "from": 0.0, "to": 20900.0, "count": 26, "bar": 32.0},
                              {"type": "D1000", "from": 20900.0, "to": 24900.0, "count": 13, "bar": 32.0}],
                spiral=[{"type": "D1000", "from": 0.0, "to": 20900.0, "bar": 16.0, "pitch": 150.0},
                        {"type": "D1000", "from": 20900.0, "to": 24900.0, "bar": 12.0, "pitch": 150.0}],
                ring=[], piles=[dict(mark="D1000-1", type="D1000", x=None, y=None, cutOff=0.0, toe=-25.0)])


def with_steady_type(inp):
    """#1494's pile beside a second type, E1000, with 13T32 the whole cage: its count never drops."""
    return dict(inp,
                types=inp["types"] + [dict(mark="E1000", diameter=1000.0, cover=100.0, cageLength=24900.0, piles=1,
                                           bottomCover=100.0)],
                longitudinal=inp["longitudinal"] + [{"type": "E1000", "from": 0.0, "to": 24900.0, "count": 13, "bar": 32.0}],
                spiral=inp["spiral"] + [{"type": "E1000", "from": 0.0, "to": 24900.0, "bar": 12.0, "pitch": 150.0}],
                piles=inp["piles"] + [dict(mark="E1000-1", type="E1000", x=None, y=None, cutOff=0.0, toe=-25.0)])


def pile_1447(zones=((0.0, 10000.0, 20, 25.0), (10000.0, 22000.0, 20, 20.0), (22000.0, 30000.0, 10, 18.0)), cage=30000.0,
              **options):
    """#1447's pile, its inputs alone, as CuttingNoticeTests builds it: Ø1200, cover 75, a 30 m cage, 0 to 10,000 20T25,
    to 22,000 20T20, to 30,000 10T18 (from, to, count, bar), the T16 spiral at 125, T25 rings at 1,600, the bars 40
    diameters above the cut-off, laps 60Ø, 12 m stock bars, one pile."""
    options.setdefault("added", "OneLapAbove")  # #1447 tests the original lap positions
    return dict(preferences=preferences(projection=40.0, embedment=75.0, **options),
                types=[dict(mark="p", diameter=1200.0, cover=None, cageLength=cage, piles=None)],
                longitudinal=[{"type": "p", "from": a, "to": b, "count": n, "bar": d} for a, b, n, d in zones],
                spiral=[{"type": "p", "from": 0.0, "to": cage, "bar": 16.0, "pitch": 125.0}],
                ring=[{"type": "p", "from": 0.0, "to": cage, "bar": 25.0, "spacing": 1600.0}],
                piles=[dict(mark="A1", type="p", x=None, y=None, cutOff=None, toe=None)])


def stopping_cases():
    """#1500: where the bars that stop at a count drop end, on #1494's pile; and K-04's suggestion on #1447's pile, at
    the zone end, #1500's default: the lap at a size change raised, the zones left as typed (#1447 -7965792946)."""
    yield dict(
        id="count-drop-zone-end",
        note="#1494's pile (#1500): the 13 bars that stop at 20,900 end there, as the design drawing gives it (the "
             "owner's «A · عند حد الـ zone (موصى به)», -7954944071): T32 52×12,000 + 13×5,400.",
        input=d1000_count_drop())
    yield dict(
        id="count-drop-one-lap",
        note="#1494's pile with BarsPastZoneChange OneLap, as RebarX ran them before #1494: the 13 bars that stop run "
             "1,400 past 20,900, to 22,300, which adds 13×2,800.",
        input=d1000_count_drop(stopping="OneLap"))
    yield dict(
        id="count-drop-typed-length",
        note="#1494's pile with a typed run of 500 mm: the 13 bars that stop end at 21,400; their second bar would be "
             "12,500, longer than a stock bar, so it is cut again: 12,000 and 1,900.",
        input=d1000_count_drop(stopping="TypedLength", stopping_length=500.0))
    yield dict(
        id="count-drop-typed-length-refused",
        note="#1494's pile with a typed run of 5,001 mm (V-01, 0 to 5000 the session's own range): it is read, and "
             "taken as none, so the bars of D1000 that stop end at their zone, with a Warning (#1839). E1000's count "
             "never drops.",
        input=with_steady_type(d1000_count_drop(stopping="TypedLength", stopping_length=5001.0)))
    yield dict(
        id="count-drop-typed-length-blank",
        note="#1494's pile with TypedLength chosen and no length: a blank is refused when it is read (V-01), and taken "
             "as none, so D1000's bars that stop end at their zone (#1839); E1000's count never drops.",
        input=with_steady_type(d1000_count_drop(stopping="TypedLength")))
    yield dict(
        id="example-p1-one-lap",
        note="The study's example pile P1 as RebarX ran it before #1494, BarsPastZoneChange OneLap: the 10 bars that stop "
             "at 10 m run one lap, 60 x 25 = 1500, past it: #670's case (issuecomment-7800459860), 41002.6 kg at the "
             "steel's density (#1024), where #670 read 41052.2 under the workbook's d*d/162.",
        input=dict(next(c for c in cases() if c["id"] == "example-p1")["input"], preferences=preferences(stopping="OneLap")))
    yield dict(
        id="count-drop-length-not-read",
        note="#1494's pile with a typed run of 5,001 mm and BarsPastZoneChange None: refused (V-01), but not read, so "
             "it stops nothing and the schedule is count-drop-zone-end's.",
        input=d1000_count_drop(stopping_length=5001.0))
    yield dict(
        id="lap-rise",
        note="#1447's pile at the zone end, #1500's default: p-02's K-04 suggests raising the T25 bars' lap with the T20 "
             "by 500 mm, to run from 9,500 to 11,000 (the owner's rule, -7965792946, as a suggestion, -7965930660), "
             "which cuts the T25 run as one bar, 99.8 kg a pile less, and makes the T20 bars of the 10 lines that stop "
             "at zone 2's end run 12,500 mm; p-04's suggests raising the T20 bars' lap with the T18 by 1,200 mm, to "
             "run from 20,800 to 22,000, 35.1 kg less, and makes no run longer.",
        input=pile_1447())
    yield dict(
        id="lap-rise-lines-that-stop",
        note="#1447's pile with zone 1 ending at 9,500: the 10 T20 lines that go on run 13,700 mm (K-06); the 10 that "
             "stop run 12,500 (K-04) and end where they stop, at no size change, so no lap rises and K-04 suggests "
             "nothing.",
        input=pile_1447(zones=((0.0, 9500.0, 20, 25.0), (9500.0, 22000.0, 20, 20.0), (22000.0, 30000.0, 10, 18.0))))
    yield dict(
        id="lap-rise-size",
        note="#1447's pile with zone 2 ending at 20,800 and all 20 lines on to 30,000: p-02's suggestion raises the T25 "
             "lap by 500 mm, 70.2 kg a pile less; the T20 bars, which change size at zone 2's end, then run 12,500 "
             "where one stock bar held them.",
        input=pile_1447(zones=((0.0, 10000.0, 20, 25.0), (10000.0, 20800.0, 20, 20.0), (20800.0, 30000.0, 20, 18.0))))
    yield dict(
        id="lap-rise-bottom",
        note="#1447's pile cut at 22,000, the cage's bottom: p-02's suggestion raises the T25 lap by 500 mm, 70.2 kg a "
             "pile less, and the T20 bars, which reach the bottom, then run 12,500 where one stock bar held them.",
        input=pile_1447(zones=((0.0, 10000.0, 20, 25.0), (10000.0, 22000.0, 20, 20.0)), cage=22000.0))
    yield dict(
        id="lap-rise-adds-steel",
        note="T16 to 10,000 over T32, the smaller bars running on: the T16 bars run down a T32 lap, 1,920 mm, to 12,560. Raising it 575 mm, 560 up "
             "to the cut's 25 mm step, saves their 1,525 mm last bars but starts the T32 bars 575 mm higher: 24.1 kg a "
             "pile more.",
        input=pile_1447(zones=((0.0, 10000.0, 20, 16.0), (10000.0, 30000.0, 20, 32.0)), past_size="Smaller"))
    yield dict(
        id="lap-rise-whole-lap",
        note="T25 to 11,000 over T20: the T25 bars run 13,500, so their lap rises 1,500 mm, all of it, to run from 9,500 "
             "to 11,000, wholly in zone 1, the owner's limit (-7965792946), 157.1 kg a pile less.",
        input=pile_1447(zones=((0.0, 11000.0, 20, 25.0), (11000.0, 30000.0, 20, 20.0))))
    yield dict(
        id="lap-rise-past-the-whole-lap",
        note="T25 to 10,995 over T20, laps of 48.5 bar diameters: the T25 bars run 13,207.5, 1,207.5 past a stock bar. "
             "Up to the cut's 25 mm step the lap would rise 1,225, past the whole of it, 1,212.5, so K-04 suggests nothing.",
        input=pile_1447(zones=((0.0, 10995.0, 20, 25.0), (10995.0, 30000.0, 20, 20.0)), lap_long=48.5))
    yield dict(
        id="lap-rise-lower-bars-run-up",
        note="The smaller bars run up, zone 1 to 11,500 and all 20 lines on to 30,000: the T25 bars end at 11,500 and run "
             "12,500 (K-04), but the T20 lap already lies wholly in zone 1, so none is left to raise and K-04 suggests "
             "nothing.",
        input=pile_1447(zones=((0.0, 11500.0, 20, 25.0), (11500.0, 22000.0, 20, 20.0), (22000.0, 30000.0, 20, 18.0)),
                        past_size="Smaller"))
    yield dict(
        id="zone-end-past-the-bottom",
        note="#1547: 20T20 to 10,000, then 10T20 to the cage bottom at 12,400, with a typed run of 5,000: the 10 bars "
             "that stop at 10,000 would end at 15,000, past the bottom, so they end there, by the last zone's To, with "
             "the 10 that go on: one run of 13,200 whose last bar, 2,400, is two laps (K-04). It ends at no size change, "
             "so no lap rises and K-04 suggests nothing.",
        input=pile_1447(zones=((0.0, 10000.0, 20, 20.0), (10000.0, 12400.0, 10, 20.0)), cage=12400.0,
                        stopping="TypedLength", stopping_length=5000.0))
    yield dict(
        id="lap-rise-three-bars",
        note="#1595's review: zone 1 to 21,000, then all 20 lines in T20: the T25 run is 23,500 mm, two stock bars and "
             "a 2,500 bar, half of it lap (K-04). Raising its lap with the T20 by 1,000 mm, to run from 20,000 to "
             "21,500, ends it where its second bar ends, so it is cut as two bars, 143.2 kg a pile less, and makes no "
             "run longer.",
        input=pile_1447(zones=((0.0, 21000.0, 20, 25.0), (21000.0, 30000.0, 20, 20.0))))
    yield dict(
        id="lap-rise-two-to-three",
        note="#1595's review: #1447's pile with zone 2 to 31,400 and a 36,000 cage: the 10 T20 lines that change size "
             "at 31,400 run 22,600 mm, two stock bars. Raising the T25 bars' lap by 500 mm makes them 23,100, three, so "
             "K-04 names them as cut from three stock bars instead of the two that held them.",
        input=pile_1447(zones=((0.0, 10000.0, 20, 25.0), (10000.0, 31400.0, 20, 20.0), (31400.0, 36000.0, 10, 18.0)),
                        cage=36000.0))
    yield dict(
        id="lap-rise-two-ends",
        note="#1595's review: zone 2 to 20,800, then 10 T16, the bars that stop running one lap on: the 10 T20 lines "
             "that stop end at 22,000, as far as the 10 that change size run down, so all 20 are one run of 12,000 mm, "
             "one stock bar. Raising the T25 bars' lap by 500 mm makes it 12,500, named by how its lines end: those "
             "that stop, then those that change size.",
        input=pile_1447(zones=((0.0, 10000.0, 20, 25.0), (10000.0, 20800.0, 20, 20.0), (20800.0, 30000.0, 10, 16.0)),
                        stopping="OneLap"))
    yield dict(
        id="lap-rise-two-runs",
        note="#1595's review: zone 1 to 10,725, zone 2 to 21,525, then 10 T16: raising the T25 bars' lap by 1,225 mm, "
             "to run from 9,500 to 11,000, makes two T20 runs longer than one stock bar, in mark order: the 10 lines "
             "that change size at 21,525, 13,225 mm, then the 10 that stop there, 12,025 mm.",
        input=pile_1447(zones=((0.0, 10725.0, 20, 25.0), (10725.0, 21525.0, 20, 20.0), (21525.0, 30000.0, 10, 16.0))))
    yield dict(
        id="lap-rise-merged-run",
        note="#1595's review: zone 2 ends at 20,000; 10 T20 lines go on to 20,700 and run down 1,200 mm into the T18, "
             "and the 10 that stop run a typed 1,900 mm, to the same 21,900: one run of 11,900 mm whose lines end in "
             "two zones. Raising the T25 bars' lap by 500 mm makes it 12,400, named by zone: the 10 lines that stop at "
             "zone 2's end, then the 10 that change size at zone 3's.",
        input=pile_1447(zones=((0.0, 10000.0, 20, 25.0), (10000.0, 20000.0, 20, 20.0), (20000.0, 20700.0, 10, 20.0),
                               (20700.0, 30000.0, 10, 18.0)), stopping="TypedLength", stopping_length=1900.0))
    cut_off = pile_1447(zones=((0.0, 500.0, 4, 32.0), (500.0, 30000.0, 4, 25.0)), stock=5000.0)
    yield dict(
        id="lap-rise-cut-off",
        note="#1595's review: 4 T32 to 500 mm, then 4 T25, with 5,000 mm stock bars and the bars 100 diameters above "
             "the cut-off: the T32 run, 5,620 mm, is cut as two bars (K-04), and one would hold it were its lap with the "
             "T25 raised by 625 mm, but the lap would then start 125 mm above the cut-off, in the pile cap, so K-04 "
             "suggests nothing.",
        input=dict(cut_off, preferences=dict(cut_off["preferences"], projection=100.0)))

    stagger = pile_1447(zones=((0.0, 10000.0, 10, 25.0), (10000.0, 12000.0, 10, 20.0), (12000.0, 31000.0, 20, 20.0)),
                        cage=31000.0)
    yield dict(
        id="lap-rise-bundle-stagger",
        note="#1595 after #1582: 10 T25 to 10,000 mm, 10 T20 to 12,000 mm, then 10 bundles of two T20 to the cage bottom "
             "at 31,000 mm. K-04 suggests raising the T25 bars' lap with the T20 by 500 mm; the T20 bars that go on then "
             "start 500 mm higher and their laps rise with them, so each bundle's second bar, its laps staggered from "
             "theirs, is cut from three stock bars where two held it: K-04 names that run, 20,200 mm, its pieces counted "
             "as they are cut, its first bar staggered (#1501).",
        input=dict(stagger, longitudinal=[dict(z, bundle=2) if z["from"] == 12000.0 else z
                                          for z in stagger["longitudinal"]]))
    yield dict(
        id="lap-rise-other-run-whole",
        note="#1595's review and the owner's answer (#1447 -7979059092): 10 T25 to 11,700 mm, 10 more T25 from there to "
             "21,200, then 20 T20. The 10 lines from the top run 23,700 mm, cut as three bars; raising their lap with "
             "the T20 by 1,200 mm would cut them as two, but the 10 lines added at 11,700, 12,500 mm, a whole stock bar "
             "and 2,000 mm, would then be one bar of 11,300 mm: a stock bar cut short, so K-04 suggests nothing for that "
             "run. Raising the lap by 500 mm instead cuts the added lines from one whole stock bar, and K-04 suggests it "
             "for their run.",
        input=pile_1447(zones=((0.0, 11700.0, 10, 25.0), (11700.0, 21200.0, 20, 25.0), (21200.0, 30000.0, 20, 20.0)), lifted=30000.0))
    yield dict(
        id="lap-rise-other-run-whole-warned",
        note="#3014: the pile above with 19.5 bars in the zone that ends at the lap, which V-01 reads as 20: the same bars, and the same K-04 with no suggestion.",
        input=pile_1447(zones=((0.0, 11700.0, 10, 25.0), (11700.0, 21200.0, 19.5, 25.0), (21200.0, 30000.0, 20, 20.0)), lifted=30000.0))
    apart = pile_1447(zones=((0.0, 10250.0, 10, 25.0), (10250.0, 12000.0, 10, 20.0), (12000.0, 30750.0, 20, 20.0),
                             (30750.0, 43750.0, 10, 20.0)), cage=43750.0)
    yield dict(
        id="lap-rise-runs-apart",
        note="#1595's tests review, its zones moved for #1624: 10 T25 to 10,250 mm, 10 T20 to 12,000, 10 bundles of two "
             "T20 to 30,750, then 10 T20 to the cage bottom at 43,750. Raising the T25 bars' lap with the T20 by 750 mm "
             "gives two T20 runs a stock bar more, named in mark order though they start and end apart: the bars that go "
             "on, 34,250 mm from the raised lap to the bottom, then the bundles' second bars, added one lap above zone 3 "
             "and stopping at its end, 19,950 mm, because the rise moves their staggered first bar (#1501).",
        input=dict(apart, longitudinal=[dict(z, bundle=2) if z["from"] == 12000.0 else z
                                        for z in apart["longitudinal"]]))
    evens = pile_1447(zones=((0.0, 10500.0, 8, 32.0), (10500.0, 19250.0, 8, 20.0), (19250.0, 39500.0, 16, 20.0)),
                      cage=39500.0)
    yield dict(
        id="lap-rise-bundle-evens-out",
        note="#1595's review, its zones moved for #1624: 8 T32 to 10,500 mm, 8 T20 to 19,250, then 8 bundles of two T20 to "
             "the cage bottom at 39,500. Raising the T32 bars' lap with the T20 by 1,700 mm brings the first bars' laps "
             "within a stagger of the second bars', which were cut plainly, 12,000 + 10,650, and are then staggered, "
             "11,975 + 10,675: still two stock bars, but none whole. They do not end at the raised lap and nothing is "
             "wasted, so K-04 suggests the rise.",
        input=dict(evens, longitudinal=[dict(z, bundle=2) if z["from"] == 19250.0 else z
                                        for z in evens["longitudinal"]]))
    fewer = pile_1447(zones=((0.0, 9750.0, 8, 32.0), (9750.0, 11750.0, 8, 20.0), (11750.0, 31000.0, 16, 20.0)),
                      cage=31000.0)
    yield dict(
        id="lap-rise-bundle-fewer-bars",
        note="#1709's tests review: 8 T32 to 9,750 mm, 8 T20 to 11,750, then 8 bundles of two T20 to the cage bottom at "
             "31,000. Raising the T32 bars' lap with the T20 by 950 mm moves the first bars' laps, so the bundles' second "
             "bars, 20,450 mm, three stock bars before it, 9,625 first, are cut from two. A run cut from fewer bars does "
             "not stand in the way of the rise.",
        input=dict(fewer, longitudinal=[dict(z, bundle=2) if z["from"] == 11750.0 else z
                                        for z in fewer["longitudinal"]]))


def rounding_input(round_as_code):
    """#1556's pile: Ø1750, cover 75, a 6,000 cage of 20T25, the spiral T16 at 100 then T12 at 152, T16 rings at 2,000
    with laps of 48 diameters, two piles. The spiral's inside is 1568, so the T12 spiral's A is 1592, the rings' A 1518
    and their lap 768: none of them on 5 mm."""
    return dict(preferences=preferences(lap_ring=48.0, round_as_code=round_as_code),
                types=[dict(mark="R1", diameter=1750.0, cover=75.0, cageLength=6000.0, piles=2)],
                longitudinal=[{"type": "R1", "from": 0.0, "to": 6000.0, "count": 20, "bar": 25.0}],
                spiral=[{"type": "R1", "from": 0.0, "to": 2000.0, "bar": 16.0, "pitch": 100.0},
                        {"type": "R1", "from": 2000.0, "to": 6000.0, "bar": 12.0, "pitch": 152.0}],
                ring=[{"type": "R1", "from": 0.0, "to": 6000.0, "bar": 16.0, "spacing": 2000.0}],
                piles=grid("R", "R1", 2))


def size_change_cases():
    for past, words in (("Larger", "the larger bar runs on, down or up, wherever it stands: the T25 of B, C and D up over the "
                                   "T20 or T16 above, and down past them"),
                        ("Smaller", "the smaller bar runs on by the larger bar's lap: C's T20 and T16 both run into the T25 "
                                    "zone, from above and from below")):
        def one(mark, *sizes):
            step = 12000.0 / len(sizes)
            return [{"type": mark, "from": j * step, "to": (j + 1) * step, "count": 14, "bar": d} for j, d in enumerate(sizes)]
        yield dict(
            id="size-change-%s-runs-on" % past.lower(),
            note="#1558: %s. A: T25 over T20. B: T20 over T25. C: T20, T25, T16. D: T16, T25, T32, T20." % words,
            input=dict(preferences=preferences(past_size=past),
                       types=[dict(mark=m, diameter=1200.0, cover=75.0, cageLength=12000.0, piles=1) for m in "ABCD"],
                       longitudinal=one("A", 25.0, 20.0) + one("B", 20.0, 25.0) + one("C", 20.0, 25.0, 16.0)
                       + one("D", 16.0, 25.0, 32.0, 20.0),
                       spiral=[{"type": m, "from": a, "to": b, "bar": d, "pitch": 150.0} for m, sizes in
                               (("A", (12.0, 10.0)), ("B", (10.0, 12.0)), ("C", (12.0, 12.0)), ("D", (10.0, 16.0)))
                               for a, b, d in ((0.0, 6000.0, sizes[0]), (6000.0, 12000.0, sizes[1]))],
                       ring=[{"type": m, "from": 0.0, "to": 12000.0, "bar": 20.0, "spacing": 2000.0} for m in "ABCD"],
                       piles=[p for m in "ABCD" for p in grid(m, m, 1)]))


def bundle_lap_cases():
    """#1580: a blank lap that stands beside three bars in a bundle is 20 % longer, whatever the stagger."""
    def pile(zones, lap=None, **changed):
        inp, cage = bundled(d1000_count_drop(), zones), zones[-1][1]
        inp = dict(inp, types=[dict(inp["types"][0], cageLength=cage)],
                   spiral=([inp["spiral"][0], dict(inp["spiral"][1], to=cage)] if cage > 20900.0 else
                           [dict(inp["spiral"][0], to=cage)]),
                   piles=[dict(inp["piles"][0], toe=-(cage + 100.0) / 1000.0)])
        return dict(inp, preferences=dict(inp["preferences"], lapLongitudinal=lap, **changed))

    three = [(0.0, 20900.0, 39, 32.0, 3), (20900.0, 24900.0, 13, 32.0, 1)]
    # #1726. A pair below a gap can keep whole stock even when the threes need the grid.
    apart = [(5000, 1), (20900, 3), (34000, 1), (50000, 2)]
    for name, note, zones, lap in (
            ("apart", "The lower pairs start with whole stock. The threes keep their grid.", apart, 70),
            ("blank", "The same stretches with a blank lap.", apart, None),
            ("bottom", "Turned over, full bars from the bottom.", [(16000, 2), (29100, 1), (45000, 3), (50000, 1)], 70),
            ("touch", "The threes and pairs touch, so they are cut together.", [(5000, 1), (20900, 3), (34000, 2), (50000, 1)], 70),
            ("lifts", "The same separated stretches in lifts of 24 m.", apart, 70),
            ("long", "A blank lap with the lower pairs over 22 m.", [(4000, 1), (19500, 3), (35300, 1), (57300, 2)], None)):
        inp = warned_pile(cage=zones[-1][0], diameter=1600, bar=32, laps=(lap, 48, 48),
                          full="FromBottom" if name == "bottom" else None, lifted=24000 if name == "lifts" else 200000)
        inp["preferences"]["projection"] = 0
        inp["longitudinal"] = []
        start = 0
        for end, size in zones:
            inp["longitudinal"].append({"type": "P1", "from": start, "to": end, "count": 13 * size, "bar": 32, "bundle": size})
            start = end
        yield dict(id="cages-bundle-stretch-" + name, note=note, input=inp)

    yield dict(id="bundle-lap-refit-middle",
               note="#1846: the last two H32 laps must start at least 2,995.2 mm apart. Refit the middle bar at 35,276.",
               input=pile([(0.0, 13700.0, 13, 32.0, 1), (13700.0, 30100.0, 26, 32.0, 2), (30100.0, 42500.0, 39, 32.0, 3)],
                          projection=40.0, addedBarsStart="AtZoneTop"))
    for name, note, inp in (
            ("blank", "3T32 a bundle, the lap blank: 72 bars, 2,304, where one bar takes 1,920; the laps 2,995 apart.", pile(three)),
            ("blank-one-lap", "The same with the stagger One lap: 2,304 long and 2,304 apart.", pile(three, bundleLapStagger="OneLap")),
            ("blank-to-pairs", "Three to a bundle to 10,000, then two to 34,900: the pairs' laps are 1,920, and one that touches "
             "the bundles of three 2,304.", pile([(0.0, 10000.0, 39, 32.0, 3), (10000.0, 34900.0, 26, 32.0, 2)])),
            ("blank-added", "One bar, then three to a bundle from 6,200, the added bars from one 2,304 lap above, running "
             "on one past 20,900.", pile([(0.0, 6200.0, 13, 32.0, 1), (6200.0, 20900.0, 39, 32.0, 3), (20900.0, 36000.0, 13, 32.0, 1)],
                                          barsPastZoneChange="OneLap")),
            ("blank-one-two-three", "One bar, two and three to a bundle down the cage, whose laps differ in length: cut plainly, the "
             "second bars leave the third no room, so the place is cut again from the grid.",
             pile([(0.0, 17700.0, 8, 32.0, 1), (17700.0, 21400.0, 16, 32.0, 2), (21400.0, 32200.0, 24, 32.0, 3)], projection=40.0)),
            ("blank-second-pass", "One, two and three to a bundle in a short cage: only the second pass finds bars whose laps "
             "clear each other.", pile([(0.0, 7000.0, 8, 32.0, 1), (7000.0, 11500.0, 16, 32.0, 2), (11500.0, 23000.0, 24, 32.0, 3)], projection=0.0)),
            ("blank-three-two-three", "Three, two and three to a bundle: a lap just a stagger off falls where the length jumps, so "
             "the bar is cut by the last lap before the jump.",
             pile([(0.0, 6500.0, 24, 32.0, 3), (6500.0, 14000.0, 16, 32.0, 2), (14000.0, 22000.0, 24, 32.0, 3)], projection=0.0)),
            ("blank-upper-shorter", "One, two and three to a bundle: a 1,920 lap above a 2,304 one is held 0.3 of the longer clear.",
             pile([(0.0, 4900.0, 8, 32.0, 1), (4900.0, 16000.0, 16, 32.0, 2), (16000.0, 19800.0, 24, 32.0, 3)], projection=0.0)),
            ("typed", "The lap typed at 60 with One lap: 1,920 everywhere, and K-10 asks for 2,304.", pile(three, 60.0, bundleLapStagger="OneLap")),
            ("typed-enough", "The lap typed at 72, ACI's: nothing said.", pile(three, 72.0, bundleLapStagger="OneLap"))):
        yield dict(id="bundle-lap-" + name, note="#1580: " + note, input=inp)


def blank_lap_cases():
    """Every lap blank, over the steel and concrete grades (#1527, #1800)."""
    for name, steel, strength, words in (
            ("none", None, None, "no grade: 420 and f'c 30, main bars 48 and 60, spirals 48 and 60, rings 48"),
            ("b500b-c25", "B500B", "C25/30", "72 and 88 for main bars and spirals, rings 72"),
            ("b500c-c40-cube", " b500c ", "C40", "one number, a cube's: f'c 32, 63 and 78, rings 63, and K-09"),
            ("unknown", "S400", "C250", "neither read: the laps of no grade, with K-07 and K-08"),
            ("low", "Grade 500", "C20", "a cube's 20 is f'c 16, under ACI's least and used as read: 89 and 110, with K-08"),
            ("strong", "420", "C80/95", "the root of f'c is no more than 8.3: 32 and 39 for main bars, 48 for the rest")):
        yield dict(
            id="blank-laps-" + name,
            note="Every lap blank; steel %s, concrete %s: %s." % (steel or "blank", strength or "blank", words),
            input=dict(preferences=dict(preferences(lap_long=None, lap_spiral=None, lap_ring=None), steelGrade=steel,
                                        concreteGrade=strength),
                       types=[dict(mark="P1", diameter=1200.0, cover=75.0, cageLength=30000.0, piles=2)],
                       longitudinal=[{"type": "P1", "from": 0.0, "to": 14000.0, "count": 12, "bar": 25.0},
                                     {"type": "P1", "from": 14000.0, "to": 30000.0, "count": 12, "bar": 16.0}],
                       spiral=[{"type": "P1", "from": 0.0, "to": 9000.0, "bar": 20.0, "pitch": 150.0},
                               {"type": "P1", "from": 9000.0, "to": 30000.0, "bar": 12.0, "pitch": 150.0}],
                       ring=[{"type": "P1", "from": 0.0, "to": 30000.0, "bar": 20.0, "spacing": 2500.0}],
                       piles=grid("P", "P1", 2)))


def spiral_lap_cases():
    yield dict(
        id="spiral-laps-both-ways",
        note="A spiral of T12 at 100 to 3 m, T16 at 100 to 6 m, T12 at 150 to 8 m and T12 at 200 below (#1214): the "
             "T16, the larger, runs on 60 x 16 = 960 mm of bar both up and down, and the last zone, whose bar is the one "
             "above's, starts 720 mm up.",
        input=dict(preferences=preferences(),
                   types=[dict(mark="S1", diameter=1200.0, cover=75.0, cageLength=12000.0, piles=2)],
                   longitudinal=[{"type": "S1", "from": 0.0, "to": 12000.0, "count": 16, "bar": 25.0}],
                   spiral=[{"type": "S1", "from": a, "to": b, "bar": d, "pitch": p}
                           for a, b, d, p in ((0.0, 3000.0, 12.0, 100.0), (3000.0, 6000.0, 16.0, 100.0),
                                              (6000.0, 8000.0, 12.0, 150.0), (8000.0, 12000.0, 12.0, 200.0))],
                   ring=[],
                   piles=grid("S", "S1", 2)))


def rounding_cases():
    """#1556: the schedule rounds as BS 8666 says, or to the whole mm alone."""
    yield dict(
        id="round-as-code",
        note="#1556's pile with the box ticked (the owner's answers -7964274316 and -7964322326): cut lengths up to 25 mm, "
             "dimensions to 5 mm. The T12 spiral's A goes up, 1592 to 1595, so it still goes round the bars; its pitch "
             "down, 152 to 150, and its turns and lengths follow; the rings' A down, 1518 to 1515, inside the bars; their "
             "lap up, 768 to 770.",
        input=rounding_input(True))
    yield dict(
        id="round-as-code-not-ticked",
        note="#1556's pile with the box not ticked: cut lengths up to the whole mm, and A 1592 and 1518, B 152 and 768 "
             "as worked out.",
        input=rounding_input(False))

    for name, note, rows in (
            ("near-bar", "Pitch 14 stays above the 12 mm bar, no Z-07.", [(20000, 14)]),
            ("formula", "A formula's 110.00000000000001 is 110 as typed, no Z-07.", [(20000, 110.00000000000001)]),
            ("two-cages", "One Z-07 for one zone across two cages.", [(20000, 148)]),
            ("two-zones", "One Z-07 names both pitches.", [(10000, 148), (20000, 154.9)]),
            ("toe", "Z-08 and Z-06 at the toe, no Z-07 for the omitted zone.", [(19950, 150), (20000, 148)])):
        given = rounding_input(True)
        given["types"][0]["cageLength"] = given["longitudinal"][0]["to"] = 20000.0
        given["piles"], given["ring"], given["spiral"] = [], [], []
        start = 0.0
        for end, pitch in rows:
            given["spiral"].append({"type": "R1", "from": start, "to": end, "bar": 12.0, "pitch": pitch})
            start = end
        yield dict(id="round-" + name, note=note, input=given)


def bundled(inp, zones):
    """`inp` with its D1000 longitudinal zones replaced by `zones`, each (from, to, count, bar, bars per bundle)."""
    return dict(inp, longitudinal=[dict({"type": "D1000", "from": a, "to": b, "count": n, "bar": d},
                                        **({"bundle": k} if k > 1 else {}))
                                   for a, b, n, d, k in zones] + inp["longitudinal"][2:])


def threes_pairs_singles(*sizes):
    """#2475: one pile's eight places in threes, singles, pairs, threes, threes and singles, a short zone among them, cut
    from the bottom in five cages. `sizes` are the bars typed in the six zones."""
    ends = (0.0, 13000.0, 13200.0, 14600.0, 16037.0, 16574.0, 20674.0)
    return dict(preferences=preferences(None, None, 48.0, stock=6000.0, added="AtLowerCageStart", lap_spacing="EachBarAlone",
                                        shapes="Bs8666Of2020", bottom_cover=75.0, stopping="OneLap", stopping_length=3000.0,
                                        stagger="OneLap", joint="ClosingTurns", full="FromBottom"),
                types=[dict(mark="P1", diameter=1200.0, cover=100.0, cageLength=20674.0, piles=4)],
                longitudinal=[{"type": "P1", "from": a, "to": b, "count": 8 * k, "bar": d, "bundle": k}
                              for a, b, k, d in zip(ends, ends[1:], (3, 1, 2, 3, 3, 1), sizes)],
                spiral=[{"type": "P1", "from": 0.0, "to": 20674.0, "bar": 12.0, "pitch": 150.0}],
                ring=[{"type": "P1", "from": a, "to": b, "bar": d, "spacing": 2000.0}
                      for a, b, d in ((0.0, 7800.0, 20.0), (7800.0, 20674.0, 25.0))], piles=[])


def bundle_cases():
    """#1501: bundled bars, their laps staggered, on #1494's pile (the owner's «A · حزم بوصلات متخالفة (موصى به)»,
    #1494 -7955087371)."""
    for name, note, places, lap, options, zones in (
            ("typed", "The H32 joint needs 3,120 mm of stagger. The H16 cuts clear it.", 4, 75,
             dict(added="AtLowerCageStart", stopping="TypedLength", stopping_length=1000),
             [(6225, 1, 16), (28075, 3, 16), (30525, 1, 32), (48250, 3, 32)]),
            ("blank", "With a blank lap and whole millimetres, the H20 cuts clear the H32 joint.", 4, None,
             dict(round_as_code=False),
             [(7300, 1, 20), (32525, 3, 20), (32750, 2, 20), (34600, 1, 32), (53225, 3, 32)]),
            ("return", "The third H40 bars return beside themselves. Only other lines count against their cuts.", 4, 50,
             dict(added="OneLapAbove", stopping="OneLap", stagger="OneLap"),
             [(7000, 3, 40), (7800, 2, 40), (27700, 3, 40), (39300, 1, 16)]),
            ("bottom", "No cut clears. Keep 3,315 of 3,744 mm instead of the grid's 290 mm.", 8, None,
             dict(full="FromBottom"),
             [(2000, 1, 40), (21100, 3, 20), (21800, 1, 40), (39225, 2, 20)]),
            ("short", "Cut from the bottom, the shorter run limits the overlap and sets the stock lap positions.", 8, 60,
             dict(full="FromBottom", added="OneLapAbove", stopping="OneLap", round_as_code=False),
             [(825, 1, 25), (15550, 2, 40), (16225, 3, 40), (31300, 1, 25), (32225, 1, 25), (50625, 2, 40)]),
            ("sum", "Both searches fall 1,664 mm short at worst. The measured one falls less short in all, so its cut stays.", 4, 40,
             dict(added="OneLapAbove", round_as_code=False), [(800, 2, 20), (12200, 2, 20), (12800, 3, 32)]),
            ("tie", "Both searches fall equally short, by 3,744 mm, so the old cut stays.", 4, None,
             dict(added="OneLapAbove", stopping="OneLap", round_as_code=False),
             [(10600, 1, 32), (23400, 3, 32), (26300, 2, 40), (28800, 2, 32), (37300, 3, 40)])):
        pile = warned_pile(cage=zones[-1][0], diameter=1600, laps=(lap, 48, 48), **options)
        pile["preferences"]["projection"] = 40 if options.get("full") == "FromBottom" else 0
        pile["longitudinal"] = [{"type": "P1", "from": a, "to": b, "count": places * k, "bar": d, "bundle": k}
                                for a, (b, k, d) in zip([0] + [z[0] for z in zones], zones)]
        yield dict(id="bundle-joint-" + name, note="#2457: " + note, input=pile)
    pair = [(0.0, 20900.0, 26, 32.0, 2), (20900.0, 24900.0, 13, 32.0, 1)]
    yield dict(
        id="bundle-count-drop",
        note="#1494's pile as the owner chose: 13x2T32 to 20,900, then 13T32. The second bar of each bundle starts with "
             "a 10,180 bar (12,000 less 1.3 x 1,400), so its laps run 7,080-8,480 and 17,680-19,080, against the first "
             "bar's 8,900-10,300 and 19,500-20,900: T32 39x12,000 + 13x10,180 + 13x5,400 + 13x3,220, 712.4 m, 4,497.6 kg "
             "(#1501's 4,503.1 took the workbook's d^2 / 162). S-01 "
             "is 112.1 in the zone and 80.1 at each of the four laps, three bars side by side, warned against 100.",
        input=bundled(d1000_count_drop(), pair))
    yield dict(
        id="bundle-count-drop-one-lap",
        note="#1494's bundled pile with BundleLapStagger OneLap, ACI's least, the laps touching: the second bar starts "
             "with a 10,600 bar, its laps 7,500-8,900 and 18,100-19,500, each running into the first bar's, so S-01 "
             "finds two laps, 7,500-10,300 and 18,100-20,900; the mass is 4,497.6 kg again, and the last bar, 2,800, two "
             "laps long, gets K-04.",
        input=bundled(d1000_count_drop(stagger="OneLap"), pair))
    yield dict(
        id="bundle-count-drop-each-bar-alone",
        note="#1494's bundled pile with LapClearSpacing EachBarAlone: at each lap the 39 bars are counted alone, as if "
             "spread evenly around the cage, 27.2, as the option says.",
        input=bundled(d1000_count_drop(lap_spacing="EachBarAlone"), pair))
    yield dict(
        id="bundle-count-drop-25-mm",
        note="#1494's bundled pile cut to 25 mm: the staggered first bar is rounded down, to 10,175, so the stagger is "
             "1,825, at least 1.3 laps, and the last bar is 3,225.",
        input=bundled(dict(d1000_count_drop(), preferences=dict(d1000_count_drop()["preferences"],
                                                                 roundAsCode=True)), pair))
    yield dict(
        id="bundle-of-three",
        note="#1494's pile with 13x3T25 to 20,900, then 13T25: the laps are 1,093.75, the stagger 1,421.875, so the "
             "second bar starts with a 10,578 bar and the third with a 9,156 one, each rounded down to the mm.",
        input=bundled(d1000_count_drop(), [(0.0, 20900.0, 39, 25.0, 3), (20900.0, 24900.0, 13, 25.0, 1)]))
    yield dict(
        id="bundle-added-below-the-top",
        note="#1494's pile with 13T32 to 6,000, 13x2T32 to 20,900, then 13T32: the second bars are added one lap above "
             "6,000, at 4,600, and cut plainly, 12,000 + 5,700: their lap, at 15,200, is 4,300 from the first bars' "
             "nearest, more than the 1,820 stagger (#1624).",
        input=bundled(d1000_count_drop(), [(0.0, 6000.0, 13, 32.0, 1), (6000.0, 20900.0, 26, 32.0, 2),
                                           (20900.0, 24900.0, 13, 32.0, 1)]))
    yield dict(
        id="bundle-first-bar-whole",
        note="#1494's pile cut from 6,000 stock bars, with 13T32 to 7,080, 13x2T32 to 20,900, then 13T32: the second "
             "bars, added one lap above 7,080, at 5,680, are cut plainly, their laps just a stagger, 1,820, above the "
             "first bars': 3 x 6,000 + 1,420, all under the whole stock bars' mark (#1582's review, #1624).",
        input=bundled(d1000_count_drop(stock=6000.0), [(0.0, 7080.0, 13, 32.0, 1), (7080.0, 20900.0, 26, 32.0, 2),
                                                       (20900.0, 24900.0, 13, 32.0, 1)]))
    yield dict(
        id="bundle-first-bar-whole-then-last",
        note="#1494's pile cut to 25 mm, with 13T32 to 8,485, 13x2T32 to 20,900, then 13T32: the second bars start at "
             "7,085 with an 11,990 staggered first bar, cut to 12,000, and then only their last bar, 3,225: with no "
             "whole stock bar after it, the first bar keeps a mark of its own (#1582's review).",
        input=bundled(dict(d1000_count_drop(), preferences=dict(d1000_count_drop()["preferences"],
                                                                 roundAsCode=True)),
                      [(0.0, 8485.0, 13, 32.0, 1), (8485.0, 20900.0, 26, 32.0, 2), (20900.0, 24900.0, 13, 32.0, 1)]))
    yield dict(
        id="bundle-added-too-near",
        note="#1624: the bundles from 9,000. The second bars start at 7,600, and cut plainly would lap at 18,200, 1,300 "
             "above the first bars' lap at 19,500, so they are staggered as from the top: 11,480 + 3,220.",
        input=bundled(d1000_count_drop(), [(0.0, 9000.0, 13, 32.0, 1), (9000.0, 20900.0, 26, 32.0, 2),
                                           (20900.0, 24900.0, 13, 32.0, 1)]))
    three = [(0.0, 6700.0, 13, 32.0, 1), (6700.0, 20900.0, 39, 32.0, 3), (20900.0, 24900.0, 13, 32.0, 1)]
    yield dict(
        id="bundle-of-three-added",
        note="#1624: 13x3T32 from 6,700. The second bars, from 5,300, are cut plainly, 12,000 + 5,000, and lap at 15,900. "
             "The third's grid would lap at 15,860, 40 from them, so its first bar is the longest that keeps the "
             "stagger from both, 10,180, lapping at 14,080, then 6,820.",
        input=bundled(d1000_count_drop(), three))
    yield dict(
        id="bundle-of-three-added-25-mm",
        note="bundle-of-three-added cut to 25 mm: the third bars' first bar is rounded down, to 10,175, so their lap is "
             "1,825 above the second bars'.",
        input=bundled(dict(d1000_count_drop(), preferences=dict(d1000_count_drop()["preferences"],
                                                                 roundAsCode=True)), three))
    yield dict(
        id="bundle-of-three-longest-first",
        note="bundle-of-three-added from 4,900: the third bars, from 3,500, would keep the stagger with a first bar of "
             "4,980 too, but the longest that does is 10,180, so they are 10,180 + 8,620, with one lap and not two.",
        input=bundled(d1000_count_drop(), [(0.0, 4900.0, 13, 32.0, 1), (4900.0, 20900.0, 39, 32.0, 3),
                                           (20900.0, 24900.0, 13, 32.0, 1)]))
    long_laps = d1000_count_drop()
    own_laps, all_lap, one_lap = (
        dict(d1000_count_drop(), preferences=dict(d1000_count_drop()["preferences"], roundAsCode=True, **changed))
        for changed in (dict(lapLongitudinal=45.0, stockLength=9000.0, bundleLapStagger="OneLap", barPastSizeChange="Smaller",
                         barsPastZoneChange="TypedLength",
                         barsPastZoneChangeLength=1400.0),
                    dict(lapLongitudinal=41.7, stockLength=6000.0, bundleLapStagger="OneLap", projection=40.0,
                         barPastSizeChange="Smaller", addedBarsStart="AtZoneTop"),
                    dict(lapLongitudinal=48.0, stockLength=9000.0, projection=0.0)))
    yield dict(
        id="bundle-of-three-nothing-clears",
        note="#1624: laps of 70 bar diameters, 2,240, the stagger 2,912, and 13x3T32 from 5,000. Beside second bars cut "
             "plainly, no first bar keeps the third bars' laps a stagger from both, so the second bars go back on the "
             "grid with them, as they are from the top.",
        input=bundled(dict(long_laps, preferences=dict(long_laps["preferences"], lapLongitudinal=70.0)),
                      [(0.0, 5000.0, 13, 32.0, 1), (5000.0, 20900.0, 39, 32.0, 3), (20900.0, 24900.0, 13, 32.0, 1)]))
    yield dict(
        id="bundle-beside-a-size-lap",
        note="#1709's review: 13T32 to 6,000, 13x2T32 to 17,000, 13T32 to 17,300, then 13T25, the smaller bars running up. "
             "The first bars' lap where they change size starts at 15,900, and no cut moves it. Cut plainly, the second "
             "bars, from 4,600, would lap at 15,200, 700 from it, so they stay on their grid: 3,880 + 9,920.",
        input=bundled(d1000_count_drop(past_size="Smaller"),
                      [(0.0, 6000.0, 13, 32.0, 1), (6000.0, 17000.0, 26, 32.0, 2), (17000.0, 17300.0, 13, 32.0, 1),
                       (17300.0, 24900.0, 13, 25.0, 1)]))
    yield dict(
        id="bundle-from-the-top-beside-a-size-lap",
        note="#1709's review: 13x2T32 to 9,500, 13T32 to 10,000, then 13T25, the smaller bars running up and the bars that "
             "stop running one lap on. The first bars have no lap but the one where they change size, from 8,600. The "
             "second bars' grid would lap at 7,080, 1,520 from it, so their first bar is the longest that keeps 1,820: "
             "9,880, its lap at 6,780.",
        input=bundled(d1000_count_drop(past_size="Smaller", stopping="OneLap"),
                      [(0.0, 9500.0, 26, 32.0, 2), (9500.0, 10000.0, 13, 32.0, 1), (10000.0, 24900.0, 13, 25.0, 1)]))
    yield dict(
        id="bundle-beside-a-bar-that-comes-back",
        note="#1716: the third bars continue across 16,500 to 17,200. The 700 mm overlap disappears.",
        input=bundled(d1000_count_drop(), [(0.0, 6100.0, 8, 32.0, 1), (6100.0, 16500.0, 24, 32.0, 3),
                                           (16500.0, 17200.0, 16, 32.0, 2), (17200.0, 20900.0, 24, 32.0, 3),
                                           (20900.0, 24900.0, 8, 32.0, 1)]))
    yield dict(
        id="bundle-beside-a-bar-back-after-a-gap",
        note="bundle-beside-a-bar-that-comes-back with two to a bundle from 13,500 to 17,300: the third bars stop at 13,500 "
             "and come back from 15,900, clear of themselves, so there is no lap there, and the second bars are cut "
             "plainly, 12,000 first, lapping at 15,300.",
        input=bundled(d1000_count_drop(), [(0.0, 6100.0, 8, 32.0, 1), (6100.0, 13500.0, 24, 32.0, 3),
                                           (13500.0, 17300.0, 16, 32.0, 2), (17300.0, 20900.0, 24, 32.0, 3),
                                           (20900.0, 24900.0, 8, 32.0, 1)]))
    yield dict(
        id="bundle-comes-back-beside-itself",
        note="#1709's tests review: 13x3T20 to 13,100, 13T20 to 13,300, then 13x3T20, laps of 45 diameters staggered one "
             "lap, 9 m stock, the bars that stop running 1,400 on. The third bars come back beside their own stopped "
             "bars. The two returning lines still share a 2,100 mm joint, but their stock cuts need fewer pieces.",
        input=bundled(own_laps, [(0.0, 13100.0, 39, 20.0, 3), (13100.0, 13300.0, 13, 20.0, 1),
                                 (13300.0, 24900.0, 39, 20.0, 3)]))
    yield dict(
        id="bundle-first-bar-all-lap",
        note="#1709's tests review: 13T32 to 14,700, 13x2T32 to 16,900, then 13x3T32, laps of 41.7 diameters staggered one "
             "lap, 6 m stock. The only first bar that keeps the third bars' laps clear beside plainly cut second bars is "
             "475 long, shorter than its own lap, so none clears and the bundles go back on the grid.",
        input=bundled(all_lap, [(0.0, 14700.0, 13, 32.0, 1), (14700.0, 16900.0, 26, 32.0, 2),
                                (16900.0, 24900.0, 39, 32.0, 3)]))
    yield dict(
        id="bundle-grid-first-bar-one-lap-long",
        note="#1709's tests review: 13T32 to 5,000, 13x3T32 to 20,900, then 13T32, laps of 48 diameters, 1,536, 9 m stock. "
             "Nothing clears for the third bars, and their grid's first lap would end where a first bar is just one lap "
             "long: they start with a whole 9,000 bar instead of a 1,536 one.",
        input=bundled(one_lap, [(0.0, 5000.0, 13, 32.0, 1), (5000.0, 20900.0, 39, 32.0, 3),
                                (20900.0, 24900.0, 13, 32.0, 1)]))
    whole_25 = d1000_count_drop(stock=6000.0)
    yield dict(
        id="bundle-first-bar-whole-25-mm",
        note="bundle-first-bar-whole cut to 25 mm, the bundles from 7,085: the second bars start at 5,685 with a 5,990 "
             "first bar, cut to 6,000, so it too is one of the run's whole stock bars, under their mark, 3 x 6,000 + "
             "1,425; its laps stay where the stagger puts them, 10,275-11,675, 14,875-16,275 and 19,475-20,875, each "
             "1,825 above the first bars' next lap (#1582's review).",
        input=bundled(dict(whole_25, preferences=dict(whole_25["preferences"], roundAsCode=True)),
                      [(0.0, 7085.0, 13, 32.0, 1), (7085.0, 20900.0, 26, 32.0, 2), (20900.0, 24900.0, 13, 32.0, 1)]))
    yield dict(
        id="bundle-first-bar-whole-run-over-stock",
        note="bundle-first-bar-whole-25-mm with its bundles to 23,000: the second bars' run, 5,685 to 23,000, is 3 x 6,000 + "
             "3,525, so less than half of its last bar is lap, and its K-06 reads as any run's: first, the mark of its "
             "first bar and its whole stock bars, and no full (#1582's review).",
        input=bundled(dict(whole_25, preferences=dict(whole_25["preferences"], roundAsCode=True)),
                      [(0.0, 7085.0, 13, 32.0, 1), (7085.0, 23000.0, 26, 32.0, 2), (23000.0, 24900.0, 13, 32.0, 1)]))
    yield dict(
        id="bundle-comes-back-lower",
        note="#1494's pile with 13x2T32 to 8,000, 13T32 to 14,000, then 13x2T32 again: the second bars stop at 8,000 "
             "with a 9,700 bar, and come back one lap above 14,000, at 12,600, cut plainly, 12,000 + 1,700: their lap, "
             "at 23,200, is 3,700 below the first bars' last (#1582's review, #1624).",
        input=bundled(d1000_count_drop(), [(0.0, 8000.0, 26, 32.0, 2), (8000.0, 14000.0, 13, 32.0, 1),
                                           (14000.0, 24900.0, 26, 32.0, 2)]))
    yield dict(
        id="bundle-of-three-to-two",
        note="#1494's pile with 13x3T32 to 10,000, then 13x2T32: the third bars stop at 10,000, with an 11,700 bar, "
             "and the second bars go on, staggered as bundle-count-drop's, 10,180 + 12,000 + 7,220 (#1582's review).",
        input=bundled(d1000_count_drop(), [(0.0, 10000.0, 39, 32.0, 3), (10000.0, 24900.0, 26, 32.0, 2)]))
    two = with_steady_type(bundled(d1000_count_drop(), [(0.0, 20900.0, 26, 32.0, 2), (20900.0, 24900.0, 20, 32.0, 1)]))
    yield dict(
        id="bundle-changes",
        note="Z-03 (#1579) warns on D1000's change from 13 pairs to 20 singles and E1000's change from pairs "
             "of T32 to single T25 bars. Both arrangements are scheduled.",
        input=dict(two, longitudinal=[z for z in two["longitudinal"] if z["type"] == "D1000"]
                   + [{"type": "E1000", "from": 0.0, "to": 20900.0, "count": 26, "bar": 32.0, "bundle": 2},
                      {"type": "E1000", "from": 20900.0, "to": 24900.0, "count": 13, "bar": 25.0}]))
    yield dict(
        id="cages-threes-pairs-singles",
        note="#2475: the second bars stop at 13,000 and return at 13,200, inside their own run-on. The third bars go on through "
             "both short zones.",
        input=threes_pairs_singles(32.0, 32.0, 16.0, 32.0, 12.0, 32.0))


def warned_pile(cage=9000.0, laps=(60.0, 48.0, 48.0), diameter=1200.0, cover=100.0, count=12, bar=25.0, spiral=12.0, end=None,
                spacing=2000.0, bundle=None, piles=1, **options):
    """The test pile of #1839's spec (issuecomment-7991362830): Ø1200, cover 100, cage 9,000, 12 H25, an H12 spiral at 150, H20
    rings at 2,000, laps 60Ø / 48Ø / 48Ø, 12 m stock, projection 40Ø, BS 8666:2020: 700.0 kg."""
    main = {"type": "P1", "from": 0.0, "to": cage if end is None else end, "count": count, "bar": bar}
    return dict(preferences=preferences(*laps, projection=40.0, shapes="Bs8666Of2020", bottom_cover=75.0, **options),
                types=[dict(mark="P1", diameter=diameter, cover=cover, cageLength=cage, piles=piles)],
                longitudinal=[main if bundle is None else dict(main, bundle=bundle)],
                spiral=[{"type": "P1", "from": 0.0, "to": cage, "bar": spiral, "pitch": 150.0}],
                ring=[{"type": "P1", "from": 0.0, "to": cage, "bar": 20.0, "spacing": spacing}] if spacing else [], piles=[])


def raised_cases():
    """#1628: Raise lap by, on the zone whose bars change size at its end."""
    size = ((0.0, 10000.0, 20, 25.0), (10000.0, 30000.0, 20, 20.0))
    short = ((0.0, 10000.0, 12, 25.0), (10000.0, 11000.0, 20, 25.0), (11000.0, 30000.0, 20, 20.0))
    for name, note, pile, raises in (
            ("as-suggested", "K-04's 500 mm: the lap runs from 9,500 to 11,000 and the T25 bars are whole stock bars.", pile_1447(), (500, None, None)),
            ("both-laps", "Both of K-04's raises: 500 and 1,200 mm.", pile_1447(), (500, 1200, None)),
            ("part-of-the-way", "200 mm leaves a last bar that is mostly lap: K-04 gives 500, the number to type.", pile_1447(), (200, None, None)),
            ("whole-lap", "1,500 mm, all of the lap, used as typed.", pile_1447(zones=size), (1500, None)),
            ("past-the-whole-lap", "2,000 mm is over the lap: raised by 1,500 (K-18).", pile_1447(zones=size), (2000, None)),
            ("blank-and-0", "0 leaves the lap where Settings places it.", pile_1447(zones=size), (0, None)),
            ("negative", "-100 is refused (V-01) and not used.", pile_1447(zones=size), (-100, None)),
            ("no-size-change", "The bars go on in the same size: not used (K-18).", pile_1447(zones=((0.0, 10000.0, 20, 25.0), (10000.0, 30000.0, 10, 25.0))), (500, None)),
            ("last-zone", "No bars below the last zone: not used (K-18).", pile_1447(zones=size), (None, 500)),
            ("lower-bars-run-up", "T20 over T25, the T25 bars run up: the lap is above the change already, so it is not raised (K-18).",
             pile_1447(zones=((0.0, 10000.0, 20, 20.0), (10000.0, 30000.0, 20, 25.0))), (500, None)),
            ("smaller-bars-run-down", "The same with the smaller bars running on: the T20 lap of 1,500 is raised 500.",
             pile_1447(zones=((0.0, 10000.0, 20, 20.0), (10000.0, 30000.0, 20, 25.0)), past_size="Smaller"), (500, None)),
            ("smaller-bars-whole-lap", "The same lap is the T25's, 1,500, so the T20 bars rise by 1,400 as typed, over their own 1,200.",
             pile_1447(zones=((0.0, 10000.0, 20, 20.0), (10000.0, 30000.0, 20, 25.0)), past_size="Smaller"), (1400, None)),
            ("bars-added-below", "Eight T25 bars start at 10,000, 1,000 above the change: raised by 1,000, not 1,400, or their lap would be short (K-18).",
             pile_1447(zones=short, **{"added": "AtZoneTop"}), (None, 1400, None)),
            ("bars-added-one-lap-above", "The same bars start one lap above their zone, at 8,500: 1,400 is used as typed.", pile_1447(zones=short), (None, 1400, None)),
            ("two-changes", "The T20 bars start at 9,500, raised with the T25 lap, so theirs can rise by its whole 1,200 (K-18 on 1,600).",
             pile_1447(zones=((0.0, 10000.0, 20, 25.0), (10000.0, 11000.0, 20, 20.0), (11000.0, 30000.0, 20, 16.0))), (500, 1600, None)),
            ("room-from-the-lap-above", "The T20 bars end where the T25 lap does, so theirs is not raised (K-18); K-04 prices its 500 with the 500 that then gives them.",
             pile_1447(zones=((0.0, 10000.0, 20, 25.0), (10000.0, 10300.0, 20, 20.0), (10300.0, 30000.0, 20, 16.0))), (None, 1200, None)),
            ("to-the-cut-off", "The top zone is 1,000 long: raised by 1,000, not 1,400 (K-18), and the T20 bars then go into the cap.",
             pile_1447(zones=((0.0, 1000.0, 20, 25.0), (1000.0, 30000.0, 20, 20.0))), (1400, None)),
            ("from-the-bottom", "The full stock bars from the bottom.", pile_1447(zones=size, full="FromBottom"), (500, None)),
            ("runs-through", "Four T25 bars run through the short second zone, so the third's lap can rise past where it starts.",
             pile_1447(zones=((0.0, 9000.0, 20, 25.0), (9000.0, 9600.0, 16, 25.0), (9600.0, 10200.0, 20, 25.0), (10200.0, 30000.0, 20, 20.0)),
                       **{"added": "AtZoneTop"}), (None, None, 1200, None)),
            ("beside-three", "Raised to where three T25 stand together, the lap is 20 % longer.", threes_over_singles(), (600, None)),
            ("beside-three-past-its-zone", "The same, and the longer lap ends below the 500 mm zone its T20 bars stop in: Z-10 names the 1,800.",
             threes_over_singles(((8000.0, 8500.0, 12, 20.0), (8500.0, 20000.0, 6, 20.0))), (600, None, None)),
            ("count-between-bars", "A count of 19.5 goes up to 20, and the lap still rises.",
             pile_1447(zones=((0.0, 10000.0, 19.5, 25.0), (10000.0, 30000.0, 20, 20.0))), (500, None)),
            ("filled-size", "The short T12 zone is laid in T20 as the zone below it, so no size changes at its end: not used (K-18).",
             pile_1447(zones=((0.0, 10000.0, 20, 25.0), (10000.0, 10500.0, 20, 12.0), (10500.0, 30000.0, 20, 20.0))), (None, 500, None)),
            ("after-a-lap-that-runs-up", "The T25 bars start one lap above their 1,000 mm zone, so the lap below them rises by 1,400 as typed.",
             pile_1447(zones=((0.0, 10000.0, 20, 20.0), (10000.0, 11000.0, 20, 25.0), (11000.0, 30000.0, 20, 20.0))), (None, 1400, None)),
            ("beside-bars-that-stop", "Eight T25 bars start 1,000 above the change and stop there: they lap nothing, so 1,400 is used as typed.",
             pile_1447(zones=((0.0, 10000.0, 12, 25.0), (10000.0, 11000.0, 20, 25.0), (11000.0, 30000.0, 12, 20.0)), **{"added": "AtZoneTop"}),
             (None, 1400, None)),
            ("suggestion-past-the-start", "490 would do and 500 is its step, but the added bars leave 495: K-04 suggests nothing.",
             pile_1447(zones=((0.0, 9495.0, 12, 25.0), (9495.0, 9990.0, 20, 25.0), (9990.0, 30000.0, 20, 20.0)), **{"added": "AtZoneTop"}),
             (None, None, None)),
            ("suggestion-above-added-bars", "225 would save a stock bar, but the bars added at 21,225 leave 125: K-04 suggests nothing.",
             singles_above_threes(), (None, None, None, None)),
            ("under-another-lap", "The T25 bars end at 6,500, so the T20 bars keep reaching it: raised by 700, not 1,000 (K-18).",
             pile_1447(zones=((0.0, 5000.0, 12, 25.0), (5000.0, 6000.0, 12, 20.0), (6000.0, 30000.0, 12, 16.0))), (None, 1000, None)),
            ("under-another-raised-lap", "The T25 lap is raised 200, so the T20 lap below it has 900.",
             pile_1447(zones=((0.0, 5000.0, 12, 25.0), (5000.0, 6000.0, 12, 20.0), (6000.0, 30000.0, 12, 16.0))), (200, 1000, None)),
            ("under-a-lap-with-no-room", "A 100 mm zone: the T20 bars end inside the T25 lap already, so their lap is not raised (K-18).",
             pile_1447(zones=((0.0, 5000.0, 12, 25.0), (5000.0, 5100.0, 12, 20.0), (5100.0, 30000.0, 12, 16.0))), (None, 500, None)),
            ("past-the-whole-lap-beside-three", "5,000 is raised by 1,800, the whole of the lap that stands beside three bars (K-18).",
             three_over_two(), (None, 5000, None)),
            ("past-the-whole-lap-clear-of-three", "1,800 would end the lap where the threes start, so it is a single bar's: raised by its 1,500 (K-18).",
             singles_over_threes(), (1800, None, None)),
            ("under-a-lap-of-bars-that-stopped", "The smaller bars run on: eight T20 bars end at 6,500 and lap T25 bars that stop at 5,600, so 1,500 is used as typed below.",
             pile_1447(zones=((0.0, 5000.0, 20, 20.0), (5000.0, 5600.0, 20, 25.0), (5600.0, 5800.0, 12, 20.0), (5800.0, 30000.0, 12, 25.0)), past_size="Smaller"),
             (None, None, 1500, None)),
            ("under-a-lap-of-bars-that-return", "The same eight return as T20 at 5,700, lapping nothing above: 1,200 is used as typed.",
             pile_1447(zones=((0.0, 5000.0, 20, 20.0), (5000.0, 5600.0, 20, 25.0), (5600.0, 5700.0, 12, 20.0), (5700.0, 5800.0, 20, 20.0),
                              (5800.0, 30000.0, 20, 25.0)), past_size="Smaller"), (None, None, None, 1200, None))):
        for z, up in zip(pile["longitudinal"], raises):
            if up is not None:
                z["raise"] = up
        yield dict(id="raise-lap-" + name, note="#1628: " + note, input=pile)
    head = pile_1447(zones=((0.0, 1000.0, 20, 25.0), (1000.0, 30000.0, 20, 20.0)))
    head["preferences"]["projection"] = None
    head["longitudinal"][0]["raise"] = 1000
    yield dict(id="raise-lap-automatic-projection", note="#1628: two sizes stand at the cut-off, so the projection worked out is the longer one.", input=head)


def threes_over_singles(below=((8000.0, 20000.0, 12, 20.0),)):
    """36 T25 in threes to 8,000 over 12 T20: the T25 lap below the change is a single bar's (#1580)."""
    pile = pile_1447(zones=((0.0, 8000.0, 36, 25.0),) + below, cage=20000.0, lap_long=None)
    pile["longitudinal"][0]["bundle"] = 3
    return pile


def three_over_two():
    """12 T25 to 7,000, 36 in threes to 8,000, then 12 T20: a lap raised far enough stands clear of the threes (#1628)."""
    pile = pile_1447(zones=((0.0, 7000.0, 12, 25.0), (7000.0, 8000.0, 36, 25.0), (8000.0, 20000.0, 12, 20.0)), cage=20000.0,
                     lap_long=None, **{"added": "AtZoneTop"})
    pile["longitudinal"][1]["bundle"] = 3
    return pile


def singles_over_threes():
    """12 T25 to 8,000 and 12 T20 to 8,100, over 36 T20 in threes (#1628)."""
    pile = pile_1447(zones=((0.0, 8000.0, 12, 25.0), (8000.0, 8100.0, 12, 20.0), (8100.0, 20000.0, 36, 20.0)), cage=20000.0,
                     lap_long=None, **{"added": "AtZoneTop"})
    pile["longitudinal"][2]["bundle"] = 3
    return pile


def singles_above_threes():
    """T32 and T16, 22 more T16 for the last 125 mm, over 12 T40 in threes, the smaller bars running on, in 3.8 m stock bars (#1628)."""
    pile = pile_1447(zones=((0.0, 16225.0, 24, 32.0), (16225.0, 21225.0, 8, 16.0), (21225.0, 21350.0, 30, 16.0), (21350.0, 30000.0, 12, 40.0)),
                     lap_long=None, stock=3800.0, past_size="Smaller", full="FromBottom", **{"added": "AtZoneTop"})
    pile["types"][0]["diameter"] = 2000.0
    pile["longitudinal"][3]["bundle"] = 3
    return pile


def warned_cases():
    """#1839: a finding warns and the bars are still made, except where they run into each other (S-01 an Error)."""
    for name, note, pile in (
            ("pile", "The spec's test pile: 700.0 kg.", warned_pile()),
            ("cover-over", "Cover 510, over its range, used as typed: 512.7 kg, S-01 at 8.9 mm.", warned_pile(cover=510.0)),
            ("cover-negative", "Cover -5 takes the project's 100: 700.0 kg.",
             warned_pile(cover=-5.0)),
            ("count", "A count of 11.5 goes up to 12: 700.0 kg.", warned_pile(count=11.5)),
            ("bundle", "12 bars in bundles of 5 are laid single: 700.0 kg.", warned_pile(bundle=5)),
            ("bundle-uneven", "13 bars in pairs are laid single.", warned_pile(count=13, bundle=2)),
            ("thin-spiral", "A spiral bar of 3 used as typed: 531.1 kg; its lap, 144, is under 300 (K-03).", warned_pile(spiral=3.0)),
            ("stock-off-step", "Stock 11,990 is cut as 11,975: 1,397.7 kg.", warned_pile(cage=18000.0, stock=11990.0)),
            ("stock-0", "Stock 0 is read as 12,000: 1,397.7 kg.", warned_pile(cage=18000.0, stock=0.0)),
            ("lap-half", "A lap of 240Ø, 6,000: used as typed, 1,883.3 kg.", warned_pile(cage=18000.0, laps=(240.0, 48.0, 48.0))),
            ("lap-stock", "A lap of 480Ø, 12,000, could cut no bar: the blank's 60Ø, 1,397.7 kg.",
             warned_pile(cage=18000.0, laps=(480.0, 48.0, 48.0))),
            ("lap-short", "A spiral lap of 20Ø, 240, used as typed: 695.2 kg.", warned_pile(laps=(60.0, 20.0, 48.0))),
            ("cage-in-metres", "A cage and its zones typed 9 for 9,000: 12 bars of 1,025, and Z-02 says that no spiral and no ring "
             "is made, the first standing 75 mm down.", warned_pile(cage=9.0)),
            ("cage-75", "A cage of 75 mm holds one ring, at its bottom, and no spiral turn.", warned_pile(cage=75.0)),
            ("past-the-end", "The main zone to 9,500 in a 9,000 cage keeps its full length: 723.1 kg.", warned_pile(end=9500.0)),
            ("one-level", "Pairs of H32 in 6 m stock bars: two staggered laps of 1,920 do not fit, so they lap at one level (K-01).",
             warned_pile(cage=18000.0, bar=32.0, bundle=2, stock=6000.0)),
            ("close", "Ø600 with 24 H32: 12.9 mm between bars, a Warning.",
             warned_pile(diameter=600.0, count=24, bar=32.0, spacing=None)),
            ("collide", "The same in an 18 m cage: -19.1 mm at its lap, so the bars run into each other: S-01 is an Error, and the "
             "bars stay in the schedule.", warned_pile(cage=18000.0, diameter=600.0, count=24, bar=32.0, spacing=None))):
        if name == "cover-negative":
            pile["preferences"]["cover"] = 100.0
        yield dict(id="warned-" + name, note="#1839: " + note, input=pile)
    for name, note, pile in (
            ("main-300", "H32 leaves exactly 300 mm and keeps its lap.",
             warned_pile(cage=20000.0, bar=32.0, stock=6000.0, laps=(178.125, 48.0, 48.0))),
            ("main-299", "H32 leaves 299 mm and takes the blank lap of 1,920.",
             warned_pile(cage=20000.0, bar=32.0, stock=6000.0, laps=(178.15625, 48.0, 48.0))),
            ("main-240", "H32 leaves 240 mm and takes the blank lap of 1,920.",
             warned_pile(cage=20000.0, bar=32.0, stock=6000.0, laps=(180.0, 48.0, 48.0))),
            ("threes-240", "H32 in threes takes the blank lap of 2,304 at one level.",
             warned_pile(cage=20000.0, bar=32.0, bundle=3, stock=6000.0, laps=(180.0, 48.0, 48.0))),
            ("main-250", "H25 leaves 250 mm of 12 m stock and takes the blank lap of 1,500.",
             warned_pile(cage=20000.0, laps=(470.0, 48.0, 48.0))),
            ("spiral-300", "The spiral keeps its lap of 475 diameters despite V-01.",
             warned_pile(bar=32.0, stock=6000.0, laps=(60.0, 475.0, 48.0))),
            ("spiral-240", "The spiral takes the blank lap of 576 and V-01 reports a blank.",
             warned_pile(bar=32.0, stock=6000.0, laps=(60.0, 480.0, 48.0))),
            ("blank-80", "The blank H32 lap leaves only 80 mm, so the main bars are left out.",
             warned_pile(bar=32.0, stock=2000.0, laps=(None, 48.0, 48.0)))):
        yield dict(id="cages-stock-" + name, note="#1903: " + note, input=pile)
    yield dict(id="warned-pairs-long", note="#1901: six pairs of H32 lap at one level with 3,200 mm laps in 6 m stock.",
               input=warned_pile(cage=18000.0, bar=32.0, bundle=2, stock=6000.0, laps=(100.0, 48.0, 48.0)))
    yield dict(id="warned-pairs-half", note="#1901: a blank lap on pairs of H50 is exactly half of 6 m stock.",
               input=warned_pile(cage=18000.0, bar=50.0, bundle=2, stock=6000.0, laps=(None, 48.0, 48.0)))
    empty = warned_pile(spacing=None)
    empty["longitudinal"], empty["spiral"] = [], []
    yield dict(id="warned-no-zones", note="#1886: a type with no zones in any table is not finished yet: Z-02 is an Info.", input=empty)
    yield dict(id="warned-lap-three", note="#1839: main laps of 480Ø, 12,000, on bundles of three: the blank's 60Ø and 20 % more, "
               "as a blank lap, 1,800 (#1580); K-10 has nothing to say.",
               input=warned_pile(cage=18000.0, count=24, bundle=3, laps=(480.0, 48.0, 48.0), stagger="OneLap"))
    for name, upper, lower, note in (
            ("singles", 1, 3, "The two replaced H40 laps beside the H32 threes grow from 2,400 to 2,880."),
            ("threes", 3, 1, "Only the replaced H40 laps beside their own threes grow to 2,880.")):
        pile = warned_pile(cage=18000, diameter=2000, count=12 * upper, bar=40, bundle=upper, end=6000,
                           laps=(150, 48, 48), stock=6000)
        pile["longitudinal"].append({"type": "P1", "from": 6000, "to": 18000, "count": 12 * lower, "bar": 32, "bundle": lower})
        yield dict(id="warned-replaced-" + name, note="#2573: " + note + " H32 keeps its typed 4,800.", input=pile)
    for name, note, stock, typed, options, zones in (
            ("other-bar", "K-01 gives the 2,880 of the H40 it names, not the typed 3,750 the H25 threes keep.", 5000, 150,
             dict(added="OneLapAbove"), ((3000, 12, 40, 1), (5000, 72, 25, 3))),
            ("sizes", "H40 and H32 both need shorter laps.", 5000, 150,
             dict(), ((9000, 12, 40, 1), (18000, 12, 32, 1))),
            ("sizes-threes", "H32 takes both 1,920 and 2,304 below H40.", 5000, 150,
             dict(), ((9000, 12, 40, 1), (18000, 12, 32, 1), (27000, 36, 32, 3))),
            ("sizes-all", "K-01 names H40 with both its laps, then H32 and H25, not H16, which has no lap of its own.", 5000, 300,
             dict(), ((9000, 12, 40, 1), (18000, 12, 25, 1), (27000, 36, 32, 3), (36000, 36, 40, 3), (38000, 12, 16, 1))),
            ("zone-below", "K-01 also gives the 2,880 of the H40 threes below the named zone.", 6000, 150,
             dict(added="OneLapAbove"), ((4500, 12, 40, 1), (9000, 12, 40, 3))),
            ("zone-above", "K-01 also gives the 2,304 of H32 above the named zone.", 6000, 200,
             dict(full="FromBottom"), ((1500, 12, 25, 3), (5000, 12, 32, 1))),
            ("zone-end", "The H32 lap past the end of their zone, among the H25 threes, by 2,304.", 6000, 200,
             dict(), ((1500, 12, 32, 1), (4500, 24, 25, 3))),
            ("zone-start", "The H40 lap above the start of their zone, among the H25 threes, by 2,880.", 6000, 150,
             dict(), ((3500, 24, 25, 3), (4500, 12, 40, 1))),
            ("blank", "The blank H40 lap is over half the stock bar. Nothing typed is replaced, so K-01 gives no other lap.", 4000, None,
             dict(), ((2000, 48, 25, 3), (4500, 24, 40, 1)))):
        pile, top = warned_pile(cage=zones[-1][0], diameter=2500, stock=stock, laps=(typed, 48, 48), stagger="OneLap", **options), 0
        pile["longitudinal"] = []
        for end, count, bar, bundle in zones:
            pile["longitudinal"].append({"type": "P1", "from": top, "to": end, "count": count, "bar": bar, "bundle": bundle})
            top = end
        issue_number = 2609 if name in ("sizes", "sizes-threes", "sizes-all", "zone-below", "zone-above") else 2573
        yield dict(id="warned-replaced-" + name, note=f"#{issue_number}: " + note, input=pile)
    mixed = warned_pile(cage=18000, diameter=2000, count=36, bar=40, bundle=3, end=6000,
                        laps=(150, 48, 48), stock=6000, stopping="OneLap")
    mixed["longitudinal"].append({"type": "P1", "from": 6000, "to": 18000, "count": 12, "bar": 32})
    yield dict(id="warned-typed-beside-threes", note="#2444: H40 in threes takes 2,880 in place of 6,000. "
               "The H32 beside it keeps the typed 4,800.", input=mixed)
    for name, note, diameter, stock, typed, options, zones in (
            ("cut", "The H25 and the H32 past the threes keep their typed 3,750 and 4,800.", 2000, 6000, 150,
             dict(stopping="OneLap"), ((6000, 36, 40, 3), (11200, 12, 25, 1), (15200, 12, 32, 1))),
            ("size-change", "The H32 runs on past the H25 by its typed 4,800, beside the threes.", 2000, 6000, 150,
             dict(past_size="Larger"), ((4000, 12, 32, 1), (9200, 12, 25, 1), (15200, 36, 40, 3))),
            ("stagger", "The pairs of H12 are staggered by their typed 1,428.", 1500, 5000, 119,
             dict(stopping="OneLap", stagger="OneLap", full="FromBottom", past_size="Smaller"), ((6200, 36, 12, 2), (9000, 12, 40, 3)))):
        pile, top = warned_pile(cage=zones[-1][0], diameter=diameter, stock=stock, laps=(typed, 48, 48), **options), 0
        pile["longitudinal"] = []
        for end, count, bar, bundle in zones:
            pile["longitudinal"].append({"type": "P1", "from": top, "to": end, "count": count, "bar": bar, "bundle": bundle})
            top = end
        yield dict(id="warned-typed-beside-threes-" + name, note="#2444: " + note, input=pile)
    short = warned_pile(cage=9000.0, bar=40.0, laps=(75.0, 48.0, 48.0), stock=3000.0, spacing=None)
    short["preferences"]["steelGrade"] = "B500B"
    yield dict(id="warned-lap-none-cuts", note="#1839: a 75Ø lap on H40, 3,000, with 3,000 stock bars, and the blank's 81Ø, 3,240: "
               "neither can be cut, so the main bars are left out and K-01 names the lap as typed.", input=short)
    rise = pile_1447()
    rise["longitudinal"][1]["bundle"] = 5
    yield dict(id="warned-lap-rise", note="#1839: lap-rise with zone 2's bars per bundle typed 5, so laid single: K-04 still names "
               "the runs its rise makes longer by their zone.", input=rise)


def cage_cases():
    """#1222: the cages a pile is made in, their joints at the laps of the first bar line, and a spiral for each."""
    def paired(cage, *main, **options):
        """Zones of H25, or the bar given (from, to, count, bars per bundle, bar)."""
        pile = warned_pile(cage=cage, **options)
        pile["longitudinal"] = [{"type": "P1", "from": a, "to": b, "count": n, "bar": d[0] if d else 25.0, "bundle": k} for a, b, n, k, *d in main]
        return pile

    def blank_head(pile):
        return dict(pile, preferences=dict(pile["preferences"], projection=None))

    def zoned(cage, *main, spiral=None, **options):
        pile = warned_pile(cage=cage, **options)
        pile["longitudinal"] = [{"type": "P1", "from": a, "to": b, "count": n, "bar": d} for a, b, n, d in main]
        if spiral:
            pile["spiral"] = [{"type": "P1", "from": a, "to": b, "bar": d, "pitch": p} for a, b, d, p in spiral]
        return pile

    def long_lap(*main, laps=(200.0, 48.0, 48.0), projection=0.0, **options):
        """Main zones (from, to, count, bars per bundle, bar), and no rings: 3 m stock bars are too short for one."""
        pile = dict(paired(main[-1][1], *main, laps=laps, **options), ring=[])
        pile["preferences"]["projection"] = projection
        return pile

    size = [(0.0, 9500.0, 12, 32.0), (9500.0, 18000.0, 12, 25.0)]
    gap = zoned(18000.0, (0.0, 9000.0, 12, 25.0), (10000.0, 18000.0, 12, 25.0))
    for name, note, pile in (
            ("two", "18 m: cages of 12,000 and 8,500, K-11, and 5,593.0 kg for four piles.", warned_pile(cage=18000.0, piles=4)),
            ("mostly-lap", "11.5 m: the last cage, 2,000, is mostly lap, so K-11 gives 12,500, the length of one cage.",
             warned_pile(cage=11500.0, piles=4)),
            ("one-typed", "The same with 12,500 typed: one cage, one spiral.", warned_pile(cage=11500.0, piles=4, lifted=12500.0)),
            ("just-over", "12,499 typed: two cages, and no K-11, for the limit is not blank.", warned_pile(cage=11500.0, lifted=12499.0)),
            ("over-limit", "8,000 typed on a cage of 10,000: K-12, and the bars as they were, 700.0 kg.", warned_pile(lifted=8000.0)),
            ("three", "30 m: three cages, two joints.", warned_pile(cage=30000.0)),
            ("closing-turns", "18 m with closing turns at the joint and no lap: 1.5 turns on each cage's spiral.",
             warned_pile(cage=18000.0, joint="ClosingTurns")),
            ("lap-and-closing-turns", "The same with the lap as well.", warned_pile(cage=30000.0, joint="LapAndClosingTurns")),
            ("two-bars", "40 m with 23,000 typed: each cage gathers two stock bars, 22,500.", warned_pile(cage=40000.0, lifted=23000.0)),
            ("limit-refused", "A limit of -1 is read as blank.", warned_pile(cage=18000.0, lifted=-1.0)),
            ("added", "4 bars added at 7,000 cross the joint: 4,000 and 8,500 (#1511).",
             zoned(18000.0, (0.0, 7000.0, 12, 25.0), (7000.0, 18000.0, 16, 25.0), added="AtZoneTop")),
            ("added-in-joint", "4 bars added at 10,000, inside the joint, are the lower cage's: one bar of 8,000.",
             zoned(18000.0, (0.0, 10000.0, 12, 25.0), (10000.0, 18000.0, 16, 25.0), added="AtZoneTop")),
            ("added-long", "4 bars added at 5,000 in 30 m cross both joints.",
             zoned(30000.0, (0.0, 5000.0, 12, 25.0), (5000.0, 30000.0, 16, 25.0), added="AtZoneTop")),
            ("stops-in-joint", "4 bars that stop at 10,500, inside the joint, stay whole in the upper cage.",
             zoned(18000.0, (0.0, 10500.0, 16, 25.0), (10500.0, 18000.0, 12, 25.0))),
            ("size", "H32 to H25 at 9,500: the joint is the H32's stock lap, and the size changes in the lower cage.", zoned(18000.0, *size)),
            ("size-smaller", "The same with the smaller bar running on, up.", zoned(18000.0, *size, past_size="Smaller")),
            ("size-short", "H32 to H25 in 8 m: one cage.", zoned(8000.0, (0.0, 4000.0, 12, 32.0), (4000.0, 8000.0, 12, 25.0))),
            ("size-short-piece", "H16 to H32 at 10,000, the H16 running on: its second piece starts at 10,400, below the H32's top, "
             "so the lower cage is 10,000 to 22,000 and no H32 bar is cut at the joint.",
             zoned(30000.0, (0.0, 10000.0, 12, 16.0), (10000.0, 30000.0, 12, 32.0), past_size="Smaller")),
            ("added-larger", "H16 to H32 at 11,800, and 4 H32 added a lap above: they start inside their own lap to the joint, so they "
             "are the lower cage's, whole, and it is that much longer.",
             zoned(28200.0, (0.0, 11800.0, 8, 16.0), (11800.0, 28200.0, 12, 32.0), past_size="Smaller", added="OneLapAbove")),
            ("short-zone", "26 m, H32 to 8,200, H20 to 9,800 and H25 below: the H20s end above the H32s' foot, 1,600 being less than a "
             "lap, so they are in the H32s' cage and no H32 is cut.",
             zoned(26000.0, (0.0, 8200.0, 12, 32.0), (8200.0, 9800.0, 12, 20.0), (9800.0, 26000.0, 12, 25.0))),
            ("short-zone-low-limit", "A zone of 100 mm and 8,000 typed: the joints go down in order, and each cage's spiral has a length.",
             zoned(18000.0, (0.0, 7700.0, 16, 32.0), (7700.0, 7800.0, 12, 25.0), (7800.0, 18000.0, 12, 20.0), lifted=8000.0)),
            ("spiral-lap-crosses", "18 m, the spiral H16 to 10,980 and H12 below, the H16 running on by its lap: past the joint at "
             "11,000, K-16.", zoned(18000.0, (0.0, 18000.0, 12, 25.0), spiral=[(0.0, 10980.0, 16, 150.0), (10980.0, 18000.0, 12, 150.0)])),
            ("spiral-lap-crosses-up", "The same with the smaller bar running on, H12 above: H16 below starts its lap above the joint.",
             zoned(18000.0, (0.0, 18000.0, 12, 25.0), spiral=[(0.0, 11020.0, 12, 150.0), (11020.0, 18000.0, 16, 150.0)])),
            ("spiral-sizes", "The spiral grows from H12 to H16 at 11,000, the joint's foot: the upper one runs on by the H16's lap.",
             zoned(18000.0, (0.0, 18000.0, 12, 25.0), spiral=[(0.0, 11000.0, 12.0, 150.0), (11000.0, 18000.0, 16.0, 150.0)],
                   past_size="Smaller")),
            ("spiral-near", "Spiral zones that meet at 5,000 and 12,000: #1214's laps inside the cages, the joint's at 11,000.",
             zoned(18000.0, (0.0, 18000.0, 12, 25.0),
                   spiral=[(0.0, 5000.0, 16.0, 100.0), (5000.0, 12000.0, 12.0, 150.0), (12000.0, 18000.0, 12.0, 200.0)])),
            ("pairs", "30 m of pairs: both bars of each lap level at both joints, K-15.", paired(30000.0, (0.0, 30000.0, 24, 2))),
            ("pairs-close", "The same on Ø800: S-01 at each joint's lap names K-15's bundle, level, as the two are of one joint.",
             paired(30000.0, (0.0, 30000.0, 24, 2), diameter=800.0)),
            ("pairs-two-bars", "40 m of pairs, 24,000 typed: laps inside a cage stay 1.3 laps apart, and the cage ends at 19,550, "
             "where 12,000 + 10,050 and 10,050 + 12,000 are level.", paired(40000.0, (0.0, 40000.0, 24, 2), lifted=24000.0)),
            ("threes-two-bars", "The same in bundles of three, a lap apart.", paired(40000.0, (0.0, 40000.0, 24, 3), lifted=24000.0, stagger="OneLap")),
            ("pairs-end-at-joint", "18 m, the pairs' second bars ending at the joint: no K-15.",
             paired(18000.0, (0.0, 11000.0, 24, 2), (11000.0, 18000.0, 12, 1))),
            ("pairs-added", "30 m, second bars added at 6,000 cross both joints: cut there with the first.",
             paired(30000.0, (0.0, 6000.0, 12, 1), (6000.0, 30000.0, 24, 2))),
            ("pairs-end-at-two-bar-joint", "40 m, 24,000 typed, the second bars ending at 21,500, the foot of the cage's second bar: nothing "
             "is cut shorter to level them, and the cage is 22,500.", paired(40000.0, (0.0, 21500.0, 24, 2), (21500.0, 40000.0, 12, 1), lifted=24000.0)),
            ("pairs-many-bars", "18 m of pairs from 4 m stock bars, 9,000 typed: the pairs lap inside each cage and level at each joint.",
             paired(18000.0, (0.0, 18000.0, 24, 2), lifted=9000.0, stock=4000.0, laps=(30.0, 48.0, 48.0))),
            ("long-lap-into-pairs", "#1903: laps of 200 bars, 17,000 typed, 12 H40 to 10,000 and pairs of H20 below, which the H40s' lap of "
             "8,000 runs into: too long to stagger, so no cage is raised for them, and the first gathers two bars, to 16,000.",
             long_lap((0.0, 10000.0, 12, 1, 40.0), (10000.0, 30000.0, 18, 2, 20.0), lifted=17000.0)),
            ("long-lap-from-bottom", "#1903: the same pile turned over, its full bars from the bottom: the same cages, turned over.",
             long_lap((0.0, 20000.0, 18, 2, 20.0), (20000.0, 30000.0, 12, 1, 40.0), lifted=17000.0, full="FromBottom")),
            ("long-lap-small-raise", "#1903: laps of 181.5 bars and a blank limit: a raise would start each cage 30 below the one before it.",
             long_lap((0.0, 10000.0, 12, 1, 40.0), (10000.0, 30000.0, 18, 2, 20.0), laps=(181.5, 48.0, 48.0))),
            ("blank-lap-beside-threes", "#1903: no lap typed and 2,800 stock bars: 2,400, and 2,880 beside the threes, which no bar is cut for.",
             long_lap((0.0, 1500.0, 12, 1, 40.0), (1500.0, 4000.0, 24, 2, 20.0), (4000.0, 8000.0, 24, 3, 20.0), laps=(None, 48.0, 48.0), stock=2800.0,
                      lifted=3300.0, stagger="OneLap")),
            ("from-bottom-foot-inside", "#1903: from the bottom, a cage of the threes ends at 2,837, inside the cage above it, which ends at "
             "3,004: that one's spiral covers it, and it has none of its own. The H10 zone spans one H12 lap (#1822).",
             long_lap((0.0, 1500.0, 18, 1, 32.0), (1500.0, 2100.0, 18, 3, 20.0), (2100.0, 2161.0, 24, 2, 12.0),
                      (2161.0, 2725.0, 24, 2, 10.0), (2725.0, 5300.0, 36, 3, 32.0),
                      laps=(47.0, 48.0, 48.0), diameter=2000.0, stock=2325.0, added="AtLowerCageStart", stagger="OneLap", round_as_code=False,
                      full="FromBottom")),
            ("from-bottom-pairs-decimal-lap", "#1903: laps of 63.1 bars, 1,009.6, in pairs: a joint and the laps that end there are worked out two ways, and are "
             "one level to the tolerance, so no K-14.",
             paired(20000.0, (0.0, 20000.0, 24, 2, 16.0), laps=(63.1, 48.0, 48.0), stock=4500.0, stagger="OneLap", full="FromBottom")),
            ("laps-from-one-level", "#1903: pairs of H25 over pairs of H40 from 3 m stock bars: a lap of each size starts at 3,000, and K-14 asks for the longer "
             "one's stagger.", long_lap((0.0, 3000.0, 12, 2, 25.0), (3000.0, 7000.0, 24, 2, 40.0), laps=(40.0, 48.0, 48.0), stock=3000.0,
                                        lifted=200000.0, stagger="OneLap", past_size="Smaller", added="OneLapAbove")),
            ("under-stock-order", "500 typed, H16, H20 and H32 to 1,300, 1,500 and 12,000: the H32 laps up past the top of the cage before it, "
             "so the two are one.", zoned(12000.0, (0.0, 1300.0, 12, 16.0), (1300.0, 1500.0, 12, 20.0), (1500.0, 12000.0, 12, 32.0), lifted=500.0)),
            ("from-bottom", "18 m, the full bars from the bottom: 8,500 on top and 12,000 below, the joint from 6,000 to 7,500.",
             warned_pile(cage=18000.0, piles=4, full="FromBottom")),
            ("from-bottom-three", "30 m: the top cage takes the remainder, 9,000, over two whole ones.", warned_pile(cage=30000.0, full="FromBottom")),
            ("from-bottom-mostly-lap", "11.5 m: the first cage, 2,000, is mostly lap, and K-11 says it is the first.",
             warned_pile(cage=11500.0, full="FromBottom")),
            ("from-bottom-two-bars", "40 m, 23,000 typed: the lower cage gathers two whole bars.", warned_pile(cage=40000.0, lifted=23000.0, full="FromBottom")),
            ("from-bottom-added", "4 bars added at 7,000 cross the joint.",
             zoned(30000.0, (0.0, 7000.0, 12, 25.0), (7000.0, 30000.0, 16, 25.0), added="AtZoneTop", full="FromBottom")),
            ("from-bottom-stopped", "4 bars that stop at 11,000 cross the joint.",
             zoned(30000.0, (0.0, 11000.0, 16, 25.0), (11000.0, 30000.0, 12, 25.0), full="FromBottom")),
            ("from-bottom-sizes", "H25 to 10,400 and H20 below: K-04's short bar is the top one, and its raised lap saves it.",
             zoned(18000.0, (0.0, 10400.0, 12, 25.0), (10400.0, 18000.0, 12, 20.0), full="FromBottom")),
            ("from-bottom-pairs", "30 m of pairs: level at both joints, K-15.", paired(30000.0, (0.0, 30000.0, 24, 2), full="FromBottom")),
            ("from-bottom-pairs-two-bars", "40 m of pairs, 24,000 typed: cages-pairs-two-bars turned over, the lower cage from 19,450.",
             paired(40000.0, (0.0, 40000.0, 24, 2), lifted=24000.0, full="FromBottom")),
            ("from-bottom-pairs-end", "Second bars that end above the first ones: each counts its stagger from the first's foot.",
             paired(40000.0, (0.0, 21000.0, 24, 2), (21000.0, 40000.0, 12, 1), lifted=200000.0, full="FromBottom")),
            ("from-bottom-threes", "Blank laps past threes: each lap as long as it is where it stands.",
             paired(40000.0, (0.0, 12000.0, 16, 2), (12000.0, 26000.0, 24, 3), (26000.0, 40000.0, 16, 2), lifted=24000.0, laps=(None, 48.0, 48.0),
                    stagger="OneLap", full="FromBottom")),
            ("from-bottom-end-beside", "Pairs that stop at 12,300 by first bars that go on: the second bars count from the first ones' foot.",
             paired(13337.0, (0.0, 12300.0, 16, 2, 40.0), (12300.0, 13337.0, 8, 1, 40.0), lifted=24000.0, laps=(75.0, 48.0, 48.0), stagger="OneLap",
                    full="FromBottom")),
            ("from-bottom-pairs-above", "Pairs, single bars, pairs, in cages of two bars: what goes on past a joint is read upward.",
             paired(26137.0, (0.0, 3137.0, 16, 2), (3137.0, 14437.0, 8, 1), (14437.0, 26137.0, 16, 2), lifted=24000.0, stock=11990.0,
                    laps=(75.0, 48.0, 48.0), stagger="OneLap", full="FromBottom")),
            ("from-bottom-pairs-sizes", "Pairs of H20, then H32, from 6 m bars: a line's runs are staggered from the lowest up.",
             paired(15337.0, (0.0, 1237.0, 16, 2, 20.0), (1237.0, 15337.0, 16, 2, 32.0), lifted=24000.0, stock=6000.0, stagger="OneLap",
                    past_size="Smaller", full="FromBottom")),
            ("from-bottom-k04-threes", "Blank laps: K-04's short bar on top laps the one under it, and its lap is as long as it is there.",
             paired(26287.0, (0.0, 3950.0, 16, 2), (3950.0, 15250.0, 24, 3, 12.0), (15250.0, 19750.0, 24, 3, 20.0), (19750.0, 26287.0, 16, 2, 32.0),
                    lifted=35000.0, stock=6000.0, laps=(None, 48.0, 48.0), stagger="OneLap", past_size="Smaller", added="OneLapAbove",
                    stopping="TypedLength", stopping_length=500.0, full="FromBottom")),
            ("from-bottom-tie", "Two runs alike but for where they start in the cap: the higher takes the first mark.",
             paired(11200.0, (0.0, 8800.0, 24, 3, 16.0), (8800.0, 11200.0, 16, 2, 20.0), lifted=8000.0, stock=9000.0, laps=(None, 48.0, 48.0),
                    added="OneLapAbove", stopping="OneLap", full="FromBottom")),
            ("from-bottom-threes-end-at-joint", "Blank laps, threes that end just above a joint: the joint is the lower bars' level top, so the "
             "through lines have no bar that is all lap.", paired(40000.0, (0.0, 17400.0, 24, 3), (17400.0, 40000.0, 8, 1), lifted=24000.0,
                                                                  laps=(None, 48.0, 48.0), full="FromBottom")),
            ("from-bottom-size-change", "H32 to 3,000 and H20 to 15,500: the lowest H20 is whole, 12,000, though the joint falls in the size's lap.",
             zoned(15500.0, (0.0, 3000.0, 12, 32.0), (3000.0, 15500.0, 12, 20.0), full="FromBottom")),
            ("from-bottom-lap-at-cut-off", "11 m, a blank projection: the short bar on top laps across the cut-off, so it takes the longer length of "
             "bars that lap there.", blank_head(warned_pile(cage=11000.0, full="FromBottom"))),
            ("from-bottom-no-lap-at-cut-off", "18 m, the same: the lap is far below, and the projection is the shorter one.",
             blank_head(warned_pile(cage=18000.0, full="FromBottom"))),
            ("from-bottom-rise-of-three", "One cage of H25 to 20,900 and H20 to 32,000: the H25 run, 23,400, takes three bars, and its lap raised by the 900 past "
             "two of them, 22,500, saves one.", zoned(32000.0, (0.0, 20900.0, 12, 25.0), (20900.0, 32000.0, 12, 20.0), lifted=200000.0, full="FromBottom")),
            ("from-bottom-stop-at-size-change", "Pairs of H20 that stop, run on one lap, where the first bars change to H32: the second bars count "
             "from the H20's foot beside them, so no K-14.", paired(22000.0, (0.0, 15000.0, 16, 2, 20.0), (15000.0, 22000.0, 8, 1, 32.0),
                                                                   lifted=200000.0, stopping="OneLap", full="FromBottom")),
            ("from-bottom-one-end", "8,000 typed, H32 to 7,500 and H25 below, the smaller running on: two cages that would end at 7,500 are one, and "
             "the spiral has two stretches.", zoned(18000.0, (0.0, 7500.0, 12, 32.0), (7500.0, 18000.0, 12, 25.0), lifted=8000.0, past_size="Smaller",
                                                    full="FromBottom")),
            ("from-bottom-stop-run-on-to-bottom", "Pairs of H20 that stop at 21,000 and run on to the bottom, 21,500, beside first bars that change to H32: "
             "staggered from the H20's foot.", paired(21500.0, (0.0, 21000.0, 16, 2, 20.0), (21000.0, 21500.0, 8, 1, 32.0),
                                                      lifted=200000.0, stopping="OneLap", full="FromBottom")),
            # Bundles that run on through a short zone of single bars (Z-04): the joint is raised for the bars that are there (#2083).
            ("joint-through-singles", "Pairs, 2,900 of single bars, pairs, from the bottom: two cages, the joint raised by the stagger.",
             paired(27400.0, (0.0, 14500.0, 16, 2), (14500.0, 17400.0, 8, 1), (17400.0, 27400.0, 16, 2), lifted=24000.0, added="OneLapAbove", full="FromBottom")),
            ("joint-through-singles-threes", "Threes, 2,400 of single bars, threes, H32, stopped bars one lap past: from the top the joint is at 15,800, each stagger of 2,496 rounded to the 25 of the cut.",
             paired(23500.0, (0.0, 9700.0, 24, 3, 32.0), (9700.0, 12100.0, 8, 1, 32.0), (12100.0, 23500.0, 24, 3, 32.0), lifted=24000.0, stopping="OneLap")),
            ("joint-two-stretches", "Pairs at the lap, 9,000 to 12,000, and others at the joint, from 20,100: not the same bars, so the joint stays at 21,500 "
             "(ChatGPT's review of #2248).", paired(30000.0, (0.0, 9000.0, 8, 1), (9000.0, 12000.0, 16, 2), (12000.0, 20100.0, 8, 1), (20100.0, 21000.0, 16, 2),
                                                    (21000.0, 22000.0, 8, 1), (22000.0, 30000.0, 16, 2), lifted=24000.0, added="AtZoneTop")),
            ("staggered-bar-lengthens-cage", "H32 pairs to 8,050, H25 pairs to 13,350, single below: the staggered second bar starts at 9,130, so the lower cage is "
             "15,220, over the 15,000 lifted, K-12.", paired(24350.0, (0.0, 8050.0, 16, 2, 32.0), (8050.0, 13350.0, 16, 2), (13350.0, 24350.0, 8, 1), lifted=15000.0,
                                                             stock=6000.0, laps=(None, 48.0, 48.0), added="AtZoneTop", stagger="OneLap", past_size="Smaller")),
            ("joint-pairs-named-single", "Pairs to 12,000 and from 16,000, the same 16 bars named single between (Z-03): the second bars go on, so the joint is "
             "raised to 19,550.", paired(30000.0, (0.0, 12000.0, 16, 2), (12000.0, 16000.0, 16, 1), (16000.0, 30000.0, 16, 2), lifted=24000.0, added="AtZoneTop")),
            ("joint-second-bar-whole", "Second bars from 10,500 reach the joint in one stock bar, 11,000: no lap of theirs to stagger, so it stays at 21,500.",
             paired(32000.0, (0.0, 12000.0, 8, 1), (12000.0, 32000.0, 16, 2), lifted=24000.0, added="OneLapAbove")),
            # Blank laps beside threes that are longer than the stock bar, met only once a run is parted at a joint (#2190).
            ("uncut-after-a-joint", "Stock 2,700: the H40 bars meet their lap beside the threes, 2,880, only once a joint parts their line. K-01, and no main bars.",
             paired(24000.0, (0.0, 2700.0, 12, 1, 40.0), (2700.0, 6800.0, 8, 1, 16.0), (6800.0, 24000.0, 24, 3, 16.0), lifted=5000.0, stock=2700.0,
                    laps=(None, None, None), stopping="TypedLength", stopping_length=4400.0)),
            ("stopped-past-toe", "A stretch no zone covers leaves the main bars out, so Z-01 says the zones pass the cage, and not that "
             "bars pass the toe (#1968).", dict(zoned(18000.0, (0.0, 9000.0, 12, 25.0), (10000.0, 20000.0, 12, 25.0)), piles=[
                 dict(mark="A1", type="P1", x=None, y=None, cutOff=-2.0, toe=-21.0)])),
            ("toe-ring-zones", "Bottom cover 0, rings from the top alone: the zone from 8,875 loses the ring at 8,975, Z-05, and Z-06.",
             dict(warned_pile(rings="FromTop"), preferences=dict(warned_pile(rings="FromTop")["preferences"], bottomCover=0.0), ring=[
                 {"type": "P1", "from": a, "to": b, "bar": 20.0, "spacing": c} for a, b, c in ((0.0, 8875.0, 200.0), (8875.0, 9000.0, 100.0))])),
            ("toe-spiral-past-cage", "Bottom cover 0, a last spiral zone typed past the cage: both zones as typed, Z-01, and the rings to 8,925.",
             dict(warned_pile(), preferences=dict(warned_pile()["preferences"], bottomCover=0.0), spiral=[
                 {"type": "P1", "from": a, "to": b, "bar": 12.0, "pitch": 150.0} for a, b in ((0.0, 8950.0), (8950.0, 9100.0))])),
            ("ring-zone-empty", "Rings from the top alone at 2,000, in zones to 6,075, 7,000 and 9,000: the second one's ring is the first "
             "one's, so it has none, Z-05 (#1594).", dict(warned_pile(rings="FromTop"), ring=[
                 {"type": "P1", "from": a, "to": b, "bar": 20.0, "spacing": 2000.0} for a, b in ((0.0, 6075.0), (6075.0, 7000.0), (7000.0, 9000.0))])),
            ("returning-bar", "Two returning H32 bars reach above the H12 cage. Only the joint at 4,350 remains.",
             pile_1447(((0, 100, 6, 12), (100, 1150, 4, 16), (1150, 12000, 6, 32)), cage=12000, lifted=2000, lap_long=100, past_size="Smaller")),
            ("lap-rise", "18 m, H25 to 10,400 and H20 below: K-04's raised lap moves the joint, and it gives the cages then.",
             zoned(18000.0, (0.0, 10400.0, 12, 25.0), (10400.0, 18000.0, 12, 20.0))),
            ("gap", "18 m with a stretch no zone covers: the main bars are left out, and the spiral with them.", gap),
            ("gap-one", "The same with 20,000 typed: one cage, so the spiral is made.", dict(gap, preferences=dict(gap["preferences"], maxLiftedCageLength=20000.0)))):
        yield dict(id="cages-" + name, note="#1222: " + note, input=pile)


    yield dict(id="cages-bottom-projection", note="The added H32 projects 1,280 above the head, making the upper lift 3,990.",
               input=pile_1447(((0, 150, 1, 16), (150, 4000, 2, 32)), cage=4000, lifted=1500,
                               lap_long=80, past_size="Smaller", full="FromBottom"))
    yield dict(id="cages-bottom-projection-foot", note="The upper H32 reaches from -1,280 to 1,920, past the H25 foot at 50.",
               input=pile_1447(((0, 50, 1, 25), (50, 150, 1, 16), (150, 4000, 2, 32)), cage=4000,
                               lifted=1500, lap_long=80, past_size="Smaller", full="FromBottom"))

    paired = pile_1447(((0, 300, 6, 12), (300, 1950, 4, 16), (1950, 32000, 6, 32)),
                       cage=32000, lifted=3000, lap_long=100, past_size="Smaller",
                       stopping="TypedLength", stopping_length=4500)
    for zone in paired["longitudinal"]:
        zone["bundle"] = 2
    yield dict(id="cages-stopping-pairs", input=paired,
               note="The stopping pair stays whole past 1,900. All six H32 bars lap level at each of four joints.")

    for change in (1150, 500):
        yield dict(id="cages-stopping-" + str(change),
                   note="The two stopping H12 bars stay whole through the former joint at 1,700.",
                   input=pile_1447(((0, 100, 6, 12), (100, change, 4, 16), (change, 12000, 6, 32)),
                                   cage=12000, lifted=2000, lap_long=100, past_size="Smaller",
                                   stopping="TypedLength", stopping_length=3000))

    yield dict(id="spacing-tie-c", note="#2280 C: after the joint fix the narrower stretch has 16 places.",
               input=zoned(21837, (0, 900, 10, 32), (900, 12600, 16, 20), (12600, 13037, 10, 16), (13037, 21837, 12, 20),
                           diameter=800, stock=6000, laps=(None, 48, 48), added="AtLowerCageStart", past_size="Smaller", stopping="OneLap"))
    yield dict(id="spacing-tie-d", note="#2280 D: 12 and 10 places at the same gap from 15287 to 17687.",
               input=blank_head(zoned(30887, (0, 3300, 10, 16), (3300, 14037, 8, 25), (14037, 15287, 12, 12), (15287, 30887, 10, 32),
                                      diameter=800, laps=(75, 48, 48), added="OneLapAbove", past_size="Smaller",
                                      stopping="OneLap", full="FromBottom")))
    rising = zoned(28874, (0, 6437, 10, 25), (6437, 17674, 12, 12), (17674, 28874, 16, 12),
                   diameter=800, stock=6000, laps=(40, 48, 48), past_size="Smaller", full="FromBottom")
    rising["preferences"]["projection"] = 0
    yield dict(id="spacing-tie-rising", note="#2280: the same gap first at 12 places and then at 16.", input=rising)
    yield dict(id="spacing-fewer-tightest", note="#2280: 14 bars stand in the lap from 8200, but its tightest place has 8.",
               input=zoned(12000, (0, 8300, 14, 20), (8300, 12000, 8, 12), diameter=800, stock=6000, laps=(75, 48, 48)))


def smaller_zone_cases():
    """#1822: only a short block between larger bars takes the smaller neighbouring size."""
    def pile(name, *rows, past="Larger", lift=20000, diameter=1200, minimum=100):
        p = warned_pile(cage=rows[-1][0], diameter=diameter, added="AtZoneTop", lifted=lift, past_size=past, spacing=None, minimum=minimum)
        p["preferences"]["projection"] = 0.0
        p["longitudinal"] = []
        start = 0
        for end, bar, count, bundle in rows:
            p["longitudinal"].append({"type": "P1", "from": start, "to": end, "bar": bar, "count": count, "bundle": bundle})
            start = end
        return dict(id="cages-smaller-" + name, note="#1822: " + name.replace("-", " "), input=p)

    top, toe = (4000, 25, 12, 1), (12000, 25, 12, 1)
    short = (4500, 20, 12, 1)
    yield pile("short", top, short, toe)
    yield pile("one-mm-under", top, (5499, 20, 12, 1), toe)
    yield pile("whole-lap", top, (5500, 20, 12, 1), toe)
    yield pile("smaller-runs-on", top, short, toe, past="Smaller")
    yield pile("count-returns", (6000, 25, 20, 1), (6500, 20, 10, 1), (18000, 25, 20, 1))
    yield pile("extra-bars", top, (4500, 20, 16, 1), toe)
    yield pile("unequal-neighbours", (4000, 32, 12, 1), short, toe)
    yield pile("fill-twice", top, (4300, 20, 12, 1), (4600, 16, 12, 1), toe)
    yield pile("combined-too-long", top, (4800, 20, 12, 1), (5600, 16, 12, 1), toe)
    yield pile("toe", (11500, 25, 12, 1), (12000, 20, 12, 1))
    yield pile("larger-middle", (4000, 20, 12, 1), (4500, 25, 12, 1), (12000, 20, 12, 1))
    yield pile("two-lifts", (6000, 25, 12, 1), (6500, 20, 12, 1), (18000, 25, 12, 1), lift=12000)
    yield pile("pairs", (4000, 25, 24, 2), short, (12000, 25, 24, 2))
    yield pile("clearance", (4000, 32, 12, 1), (4500, 16, 16, 2), (12000, 25, 36, 1), diameter=1000, minimum=0)
    # 12T16 are 0.21 % of the area and 12T25 are 0.52 %: the check of the least steel, D-02, reads the bars laid.
    yield pile("least-steel", (3000, 25, 12, 1), (3500, 16, 12, 1), toe)
    # A gap between the zones, Z-01, leaves the main bars out: nothing runs through, and Z-03 speaks of the bars typed.
    gap = pile("gap", (4000, 25, 24, 2), short, (12000, 25, 24, 2))
    gap["input"]["longitudinal"][2]["from"] = 4600
    yield gap
    # Left out by a gap, 12T25 project 1,743 as typed: past the 13,200 lifted, so the spiral is left out too. Filled, they would project 1,128.
    gap = pile("gap-spiral", (500, 25, 12, 1), (1000, 16, 12, 1), toe, lift=13200)
    gap["input"]["longitudinal"][2]["from"] = 1100
    gap["input"]["preferences"].update(projection=None, spiralEndTurns="None")
    yield gap
    # 3T25 single take the 24 in pairs beside them (#1618): the ACI checks read those, so D-04 and D-08 and not D-01 and D-02.
    count = pile("count-only", (3000, 25, 24, 2), (3500, 25, 3, 1), (12000, 25, 24, 2))
    count["input"]["spiral"] = [{"type": "P1", "from": a, "to": b, "bar": bar, "pitch": pitch}
                                for a, b, bar, pitch in ((0, 3000, 16, 150), (3000, 3500, 12, 425), (3500, 12000, 16, 150))]
    yield count


def short_zone_cases():
    """#1511's two tables, with and without a joint, and the staggered triple from #1716."""
    pile = warned_pile(cage=12000.0, diameter=1600.0, bar=32.0, laps=(70.0, 48.0, 48.0),
                       added="OneLapAbove", stopping="OneLap", lifted=12000.0)
    pile["preferences"]["projection"] = 0.0
    pile["longitudinal"] = [dict(pile["longitudinal"][0], count=n, to=b, **{"from": a})
                            for a, b, n in [(0, 6000, 39), (6000, 7200, 26), (7200, 8400, 13), (8400, 12000, 39)]]
    yield dict(id="return-mixed-lines", note="#2431: 13 lines pass through both short zones and 13 stop and return.", input=pile)
    for added in ("AtZoneTop", "OneLapAbove"):
        for height in (500, 1000, 1500, 2000):
            if height == 2000 and added == "AtZoneTop":
                continue
            for lifts, limit in ((1, 18000.0), (2, 12000.0)):
                pile = warned_pile(cage=18000.0, laps=(40.0, 60.0, 40.0), added=added, lifted=limit)
                pile["preferences"]["projection"] = 0.0
                pile["longitudinal"] = [{"type": "P1", "from": a, "to": b, "bar": 25.0, "count": n}
                                        for a, b, n in [(0, 6000, 20), (6000, 6000 + height, 10), (6000 + height, 18000, 20)]]
                yield dict(id=f"return-{added}-{height}-{lifts}", note=f"#1511: {height} mm, {added}, {lifts} lift(s).", input=pile)
    pile = warned_pile(cage=23700.0, diameter=1600.0, laps=(50.0, 60.0, 40.0), added="OneLapAbove", stagger="OneLap")
    pile["preferences"]["projection"] = 0.0
    pile["longitudinal"] = [{"type": "P1", "from": a, "to": b, "bar": 32.0, "count": 13 * k, "bundle": k}
                            for a, b, k in [(0, 10200, 3), (10200, 11500, 2), (11500, 23700, 3)]]
    yield dict(id="return-third-bar", note="#1716: all 13 third bars keep their original stagger.", input=pile)
    pile = warned_pile(cage=38000.0, added="OneLapAbove", stock=7500.0, lifted=12000.0)
    pile["preferences"]["projection"] = 0.0
    pile["longitudinal"] = [{"type": "P1", "from": a, "to": b, "bar": bar, "count": n, "bundle": k}
                            for a, b, n, bar, k in [(0, 14600, 12, 25.0, 1), (14600, 15900, 30, 20.0, 1), (15900, 16025, 16, 25.0, 2),
                                                    (16025, 38000, 30, 25.0, 1)]]
    yield dict(id="cages-pairs-not-laid", note="#2191: the pairs typed over 125 mm are laid as the single bars that pass through, so no run "
               "is parted at a joint where its own laps already are.", input=pile)
    pile = warned_pile(cage=49000.0, diameter=2000.0, lifted=22500.0, added="OneLapAbove", stopping="OneLap")
    pile["preferences"]["projection"] = 0.0
    pile["longitudinal"] = [{"type": "P1", "from": a, "to": b, "bar": 25.0, "count": n, "bundle": k}
                            for a, b, n, k in [(0, 11500, 17, 1), (11500, 12000, 12, 1), (12000, 14000, 16, 2), (14000, 49000, 17, 1)]]
    yield dict(id="cages-staggered-singles", note="#3022's review: every zone is laid single, but the lines that restart where pairs were "
               "typed are laid single too: no stagger, no K-14, and no bar over the joint at 22,500.", input=pile)


def projection_cases():
    for name, value, unit, steel, strength in [
            ("automatic", None, "BarDiameters", "420", "C30/37"),
            ("grades", None, "Millimetres", "B500B", "C40/50"),
            ("zero", 0, "BarDiameters", None, None),
            ("fixed", 750, "Millimetres", None, None)]:
        p = warned_pile(embedment=100.0)
        p["preferences"].update(projection=value, projectionUnit=unit, steelGrade=steel, concreteGrade=strength)
        yield dict(id="projection-" + name, note="Pile head: " + name + " projection above cut-off.", input=p)

    for name, lap, rows in [
            ("extra", 40, [(400, 12, 25, 1), (9000, 40, 25, 1)]),
            ("third", 40, [(500, 8, 25, 1), (9000, 24, 25, 3)]),
            ("mixed", 40, [(400, 12, 20, 1), (9000, 12, 25, 1)]),
            ("return", 60, [(200, 20, 25, 1), (700, 10, 25, 1), (9000, 20, 25, 1)]),
            ("overlap", 40, [(200, 20, 25, 1), (700, 10, 25, 1), (9000, 20, 25, 1)])]:
        p = warned_pile(laps=(lap, 48, 48), added="OneLapAbove")
        p["preferences"]["projection"] = None
        p["longitudinal"] = [{"type": "P1", "from": rows[i - 1][0] if i else 0, "to": bottom,
                              "count": count, "bar": bar, "bundle": bundle}
                             for i, (bottom, count, bar, bundle) in enumerate(rows)]
        yield dict(id="projection-head-" + name, note="Automatic Ld for all bars crossing cut-off.", input=p)


def short_size_lap_cases():
    """#3177: the H16 starts at -640 (40 x 16). The lap is 60 x 25 = 1,500, also for a typed lap in threes."""
    for name, at, bundle, full, used in (("just-short", 859, 1, "FromTop", 1499), ("just-enough", 860, 1, "FromTop", 1500),
                                         ("bottom", 500, 1, "FromBottom", 1140), ("three", 500, 3, "FromTop", 1140)):
        pile = pile_1447(((0, at, 12, 25), (at, 12000, 12, 16)), cage=12000, past_size="Smaller", full=full)
        for zone in pile["longitudinal"]:
            zone["bundle"] = bundle
        yield dict(id="short-size-lap-" + name, note=f"#3177: {at} + 640 = {used} mm of 1,500 mm.", input=pile)


def size_lap_cases():
    """A size change's lap longer than the steel its bar line was typed with there (#2470): Z-10 names it."""
    for name, note, rows in [
            ("line-start", "12 lines start at 5,000 with H20; their H32 below 5,300 laps 1,920 up, to 3,380.",
             [(5000, 12, 20), (5300, 24, 20), (12000, 24, 32)]),
            ("line-stop", "12 lines stop at 6,300 with H20; their H32 above 6,000 laps 1,920 down, to 7,920.",
             [(6000, 24, 32), (6300, 24, 20), (12000, 12, 20)]),
            ("line-start-head", "The lap from 500 reaches the head, so the 12 bars project above cut-off, though typed from 200.",
             [(200, 12, 20), (500, 24, 20), (12000, 24, 32)]),
            ("line-just-in", "1,920 of H20 holds the lap: no finding.",
             [(5000, 12, 20), (6920, 24, 20), (12000, 24, 32)]),
            ("line-start-returns", "The 12 lines stop at 5,200 and return at 6,500: the H32 lap from 6,600 passes both starts, and only the second is its own.",
             [(5000, 12, 20), (5200, 24, 20), (6500, 12, 20), (6600, 24, 20), (10000, 24, 32), (12000, 12, 32)]),
            ("line-stop-returns", "The 12 lines stop at 5,100, then at 6,500: the H32 lap from 5,000 passes both stops, and only the first is its own.",
             [(1000, 12, 32), (5000, 24, 32), (5100, 24, 20), (6400, 12, 20), (6500, 24, 20), (12000, 12, 20)])]:
        p = warned_pile(cage=12000)
        p["longitudinal"] = [{"type": "P1", "from": rows[i - 1][0] if i else 0, "to": bottom, "count": count, "bar": bar}
                             for i, (bottom, count, bar) in enumerate(rows)]
        yield dict(id="size-lap-past-" + name, note="#2470: " + note, input=p)


def short_ring_zone_cases():
    """A ring zone with one ring of its own is measured from the ring it shares with the zone above (#2470)."""
    for mode, note in [("FromTopWithBottomRing", "300 mm to the ring at its bottom, not the 1,000 typed."),
                       ("EvenWithBothEnds", "300 mm between the rings at its ends, not the 1,000 typed."),
                       ("FromTop", "No ring at its bottom, so no gap to tell.")]:
        p = warned_pile(cage=12375, rings=mode)
        p["ring"] = [{"type": "P1", "from": a, "to": b, "bar": 20, "spacing": 1000} for a, b in [(0, 1075), (1075, 1375), (1375, 12375)]]
        yield dict(id="ring-zone-short-" + mode, note="#2470: " + note, input=p)

    for name, end, start, note in [("empty", 50, 50, "Only the second zone has rings, so K-02 once."),
                                  ("overlap", 5000, 4000, "Overlapping zones have no rings and no K-02.")]:
        pile = warned_pile(stock=3000.0)
        ring = pile["ring"][0]
        pile["ring"] = [dict(ring, to=end), dict(ring, **{"from": start})]
        yield dict(id="stock-ring-" + name, note="#2445: " + note, input=pile)


def cage_end_ring_cases():
    """#298, the owner: little left under the cage's last whole ring spacing leaves that ring out, and every gap stays as typed."""
    for name, cage, zones, options, note in [
            ("shared", 12200, [(12200, 2000)], {}, "200 mm left: 100 at each end, 7 rings."),
            ("top", 12080, [(12080, 2000)], {}, "80 mm left: the first ring stays at 75 and 5 is left at the bottom."),
            ("no-depth", 12080, [(12080, 2000)], dict(transverseBelowHead=False), "80 mm left and no depth kept at the head: 40 at each end."),
            ("on-toe", 12100, [(12100, 2000)], dict(transverseBelowHead=False, bottomCover=0.0),
             "100 mm left, but the last ring stands 75 above the toe: 25 at the top."),
            ("on-toe-whole", 12150, [(12150, 2000)], dict(bottomCover=0.0), "The last whole spacing ends 75 above the toe: 75 at each end, and the ring at the cage's end is still told."),
            ("past", 12200, [(12200, 2000), (14500, 2000)], {}, "A zone goes on past the cage: its rings are made as typed."),
            ("under-half", 12999, [(12999, 2000)], {}, "999 mm left, under half a spacing: 499.5 at each end."),
            ("half", 13000, [(13000, 2000)], {}, "Half a spacing left: a ring at the bottom, as before."),
            ("no-room", 12050, [(12050, 2000)], {}, "Six spacings do not fit under 75 mm: a ring at the bottom, as before."),
            ("zones", 12500, [(6000, 1000), (12500, 2000)], {}, "Two zones: a quarter of a spacing, 500 mm, is left at the bottom."),
            ("zones-more", 12501, [(6000, 1000), (12501, 2000)], {}, "Two zones, over a quarter of a spacing: a ring at the bottom, as before."),
            ("even", 12200, [(12200, 2000)], dict(ringDistribution="EvenWithBothEnds"), "Even rings are left as they were."),
            ("from-top", 12200, [(12200, 2000)], dict(ringDistribution="FromTop"), "Rings from the top alone are left as they were."),
            ("whole", 12075, [(12075, 2000)], {}, "75 mm and six whole spacings: a ring at each end, so nothing is left out.")]:
        p = warned_pile(cage=cage)
        p["preferences"].update(options)
        p["ring"] = [{"type": "P1", "from": zones[i - 1][0] if i else 0, "to": to, "bar": 20, "spacing": spacing}
                     for i, (to, spacing) in enumerate(zones)]
        yield dict(id="cage-end-ring-" + name, note="#298: " + note, input=p)


def short_toe_cases():
    for cage, below in [(140, True), (60, False), (150, True)]:
        pile = warned_pile(cage=cage)
        pile["preferences"].update(bottomCover=0.0, transverseBelowHead=below)
        yield dict(id=f"toe-empty-{cage}", note="#2490: no spiral on the toe. Only the 150 mm cage holds a ring.", input=pile)
    pile = warned_pile(cage=140)
    pile["preferences"]["bottomCover"] = 0.0
    pile["ring"] = [dict(pile["ring"][0], to=90), dict(pile["ring"][0], **{"from": 60})]
    yield dict(id="toe-empty-overlap", note="#2490: ring zones that overlap, on a toe that leaves no room: Z-01 and Z-02 both speak.", input=pile)


def added_spacing_cases():
    p = warned_pile(cage=18000, diameter=1000, count=10, bar=32, spiral=16, added="AtLowerCageStart")
    head = p["longitudinal"][0]
    p["longitudinal"] = [dict(head, to=10000), {**head, "from": 10000, "count": 14}]
    yield dict(id="spacing-lower-cage", note="Four added H32 bars match the lower cage at 9200 mm each.", input=p)
    for first, count in [(10, 14), (13, 20), (10, 21)]:
        p = warned_pile(cage=18000, diameter=1000, count=first, bar=32, spiral=16, added="OneLapAbove")
        head = p["longitudinal"][0]
        p["longitudinal"] = [dict(head, to=10000), {**head, "from": 10000, "count": count}]
        yield dict(id=f"spacing-{first}-{count}", note="#1692: actual gaps beside added singles and their laps.", input=p)
    for size in (20, 25):
        p = warned_pile(cage=18000, count=20)
        p["preferences"]["maxAggregateSize"] = size
        yield dict(id=f"spacing-aggregate-{size}", note="#1222: default minimum along a cage joint.", input=p)


def detailing_cases():
    """D-01 to D-08 at their limits and just past them (#1522), on a Ø1500 pile unless said."""
    def pile(name, note, cage=12000.0, diameter=1500.0, below=None, pitch=150.0, turns=None, levels=None, thin=None, grade=None, project_cover=None, spiral_to=None, **given):
        inp = warned_pile(cage=cage, diameter=diameter, **given)
        inp["spiral"][0]["pitch"] = pitch
        if below:                       # (where it starts, count, bar) of a second main zone
            inp["longitudinal"][0]["to"] = below[0]
            inp["longitudinal"].append({"type": "P1", "from": below[0], "to": cage, "count": below[1], "bar": below[2]})
        if thin:                        # (where it starts, bar) of a second spiral zone
            inp["spiral"][0]["to"] = thin[0]
            inp["spiral"].append(dict(inp["spiral"][0], bar=thin[1], **{"from": thin[0], "to": cage}))
        if project_cover is not None:
            inp["preferences"]["cover"] = project_cover
        if spiral_to is not None:
            inp["spiral"][0]["to"] = spiral_to
        if turns:
            inp["preferences"]["spiralEndTurns"] = turns
        if grade:
            inp["preferences"]["concreteGrade"] = grade
        if levels:                      # each pile's length, m, from a cut-off at 0; None leaves its toe blank
            inp["piles"] = [dict(p, toe=None if length is None else -length)
                            for p, length in zip(grid("A", "P1", len(levels), cut_off=0.0, toe=0.0), levels)]
        return dict(id="detail-" + name, note=note, input=inp)

    yield pile("none", "Ø1500, 12 H25, H12 at 150, cover 100: nothing to warn of.")
    yield pile("bars-3", "D-01: three H40 in Ø1200, inside an H16 spiral.", diameter=1200.0, count=3, bar=40.0, spiral=16.0)
    yield pile("bars-4", "Four pass.", diameter=1200.0, count=4, bar=40.0, spiral=16.0)
    yield pile("steel-under", "D-02: 14 H20 are 0.2489 %.", count=14, bar=20.0)
    yield pile("steel-over", "15 H20 are 0.2667 %.", count=15, bar=20.0)
    yield pile("top-under", "D-03: a cage of 4,499 where 3 diameters are 4,500.", cage=4499.0)
    yield pile("top-at", "4,500 passes.", cage=4500.0)
    yield pile("top-3000", "Ø800: 3 m is the larger.", cage=2999.0, diameter=800.0)
    yield pile("top-whole", "A pile of 2,500 less its cover of 75 is all there is.", cage=2425.0, levels=(2.5,))
    yield pile("top-whole-under", "D-03: 2,424 of it.", cage=2424.0, levels=(2.5,))
    yield pile("top-no-levels", "D-03: a pile with no toe does not shorten the limit.", cage=2425.0, levels=(2.5, None))
    yield pile("top-no-length", "Cut-off and toe are one level: P-05 speaks, and no length is asked for.", levels=(0.0,))
    yield pile("bars-1-narrow", "D-01: one bar in Ø600, which may stand alone under a light load.", diameter=600.0, count=1)
    yield pile("top-zones-longer", "V-06 and Z-01 name a cage typed 9 for 9,000; D-03 is silent.", cage=9.0, end=9000.0)
    yield pile("top-zones-short", "Z-01 names zones that stop short of a long cage; D-03 is silent.", end=4000.0)
    yield pile("below-top", "Three H16 from 4,500 down: below the top length nothing is asked.", below=(4500.0, 3, 16.0))
    yield pile("in-top", "D-01 and D-02: the change is 1 mm inside the top length.", below=(4499.0, 3, 16.0))
    yield pile("tie-8", "D-04: an H8 spiral.", spiral=8.0)
    yield pile("tie-10", "10 mm passes.", spiral=10.0)
    yield pile("tie-8-below", "H8 below the top length only.", thin=(4500.0, 8.0))
    yield pile("tie-12-h40", "D-04: H12 round H40.", bar=40.0)
    yield pile("tie-12-h32", "H12 round H32 passes.", bar=32.0)
    yield pile("tie-12-pairs", "D-04: H12 round pairs of H25.", bundle=2)
    yield pile("tie-16-pairs", "H16 round pairs of H25 passes.", bundle=2, spiral=16.0)
    yield pile("turns-none", "D-05: no extra turns.", turns="None")
    yield pile("lap-under", "D-06: 37Ø of H12, 444, where 420 steel in f'c 30 needs 37.70Ø, 452.4.", laps=(60.0, 37.0, 48.0))
    yield pile("lap-over", "38Ø passes.", laps=(60.0, 38.0, 48.0))
    yield pile("lap-tight-pitch", "At a pitch of 50 too, 38Ø passes: the turns beside a lap run through.", pitch=50.0, laps=(60.0, 38.0, 48.0))
    yield pile("lap-thin-cover", "D-06: 10 mm over an H12 is cb/db 1.333, and the limit stays the 48Ø a blank gives; D-07 names the cover.", cover=10.0, laps=(60.0, 47.0, 48.0))
    yield pile("lap-thin-cover-blank", "The blank lap itself does not warn there.", cover=10.0, laps=(60.0, None, 48.0))
    yield pile("lap-large-bar", "D-06: an H20 takes the size factor 1.0: 47.12Ø; 47Ø is short.", spiral=20.0, laps=(60.0, 47.0, 48.0))
    yield pile("lap-k03", "K-03 names a lap of 240; D-06 is silent.", laps=(60.0, 20.0, 48.0))
    yield pile("lap-unread", "A concrete grade RebarX cannot read judges no lap.", laps=(60.0, 30.0, 48.0), grade="strong")
    yield pile("cover-74", "D-07.", cover=74.0)
    yield pile("cover-75", "75 passes.", cover=75.0)
    yield pile("pitch-over", "D-08: 40 H16 in Ø1000 are 1.024 %; 257 is over 16 x 16.", diameter=1000.0, count=40, bar=16.0, pitch=257.0)
    yield pile("pitch-at", "256 passes.", diameter=1000.0, count=40, bar=16.0, pitch=256.0)
    yield pile("pitch-little-steel", "39 H16 are 0.998 %: the pitch has no limit.", diameter=1000.0, count=39, bar=16.0, pitch=257.0)
    yield pile("pitch-diameter", "D-08: the pile's 300 mm governs; two H32 are D-01 too.", diameter=300.0, cover=75.0, count=2, bar=32.0, pitch=301.0)
    yield pile("tie-12-h36", "D-04: 36 mm is where 13 mm starts.", bar=36.0)
    yield pile("bars-1-601", "D-01: over 600 mm a single bar has no exception.", diameter=601.0, count=1)
    yield pile("worst-place", "D-04 and D-08 name the lower spiral zone, the further from both limits.", diameter=1000.0, count=17, bar=25.0,
               spiral=8.0, pitch=401.0, cage=5000.0, thin=(1000.0, 6.0))
    yield pile("cover-refused", "V-01 names the type's own cover of -5; the project's 60, used in its place, is not named too.", cover=-5.0, project_cover=60.0)
    yield pile("cover-project", "D-07 names the project's 60 where the type gives none.", cover=None, project_cover=60.0)
    yield pile("bar-3", "V-01 names a 3 mm main bar; its steel is not judged.", bar=3.0)
    yield pile("spiral-to-70", "No turn is made above 75 mm: Z-02 speaks, and D-05 does not.", turns="None", spiral_to=70.0)
    yield pile("lap-two-sizes", "D-06: two sizes fall equally short; the smaller is named.", laps=(60.0, 30.0, 48.0), spiral=10.0, thin=(6000.0, 12.0), grade="50")
    yield pile("pitch-tie-bars", "D-08: 48 x 8 = 384 governs over 16 x 25; the H8 is D-04 too.", diameter=1000.0, count=17, bar=25.0, spiral=8.0, pitch=385.0)


def at_head_cases():
    for name, mode in (("bottom", "FromTopWithBottomRing"), ("even", "EvenWithBothEnds"), ("top", "FromTop"),
                       ("short-zone", "FromTopWithBottomRing"), ("short-cage", "FromTopWithBottomRing"),
                       ("cap", "FromTopWithBottomRing"), ("cap-ring", "FromTopWithBottomRing"), ("tie", "FromTopWithBottomRing")):
        p = warned_pile(cage=60.0 if name == "short-cage" else 9000.0, rings=mode)
        p["preferences"]["transverseBelowHead"] = False
        if name == "tie":           # D-04 judges the H8 of the first 50 mm too
            zone = dict(p["spiral"][0], bar=8.0)
            p["spiral"] = [dict(zone, to=50.0), dict(zone, **{"from": 50.0})]
        if name == "short-zone":
            for role in ("spiral", "ring"):
                zone = p[role][0]
                p[role] = [dict(zone, to=60.0), dict(zone, **{"from": 60.0})]
        if name == "cap":
            p["preferences"]["spiralIntoCap"] = True
            p["ring"][0]["spacing"] = 950.0
        if name == "cap-ring":      # the loose rings at 500 from -500 would end on the cage's own at 0
            p["preferences"].update(spiralIntoCap=True, spiralIntoCapLength=500)
            p["ring"][0]["spacing"] = 500.0
        yield dict(id="at-head-" + name, note="First turn and ring at cut-off, Z-11.", input=p)


def cap_cases():
    for name, length in (("off", None), ("blank", None), ("short", 500), ("ends", 1000), ("past", 1200),
                         ("open", None), ("room", None), ("zone", None), ("900", None), ("950", None)):
        p = warned_pile(spacing=int(name) if name.isdigit() else 2000)
        p["preferences"].update(spiralIntoCap=name != "off", spiralIntoCapLength=length)
        if name == "open":
            p["preferences"]["spiralEndTurns"] = "None"
        if name == "room":
            p["preferences"]["projection"] = 0
        if name == "zone":
            p["spiral"][0]["from"] = 500
        yield dict(id="cap-ties-" + name, note="Loose spiral and rings above cut-off.", input=p)


def head_lap_cases():
    """The input of #2389: at -1,000 every other place holds two H32, 1.94 degrees each side of its centre, beside one bar;
    lower, two H32 beside an H32 and an H20: 944 sin((18 - 1.943 - 1.578) / 2) - 32 = 86.96."""
    p = warned_pile(spacing=2000)
    p["preferences"].update(stockLength=6000.0, barPastSizeChange="Smaller", addedBarsStart="AtZoneTop", barsPastZoneChange="OneLap")
    p["longitudinal"] = [{"type": "P1", "from": 0.0, "to": 665.0, "count": 20, "bar": 32.0},
                         {"type": "P1", "from": 665.0, "to": 9000.0, "count": 10, "bar": 20.0}]
    yield dict(id="lap-above-cut-off", note="#2389: the places above the cut-off are those below it.", input=p)


def rise_collides_cases():
    """The two piles of #2390: no rise is suggested, as the raised lap runs bars into each other. The first, by hand: H32, H20
    and H20 touch in one place, 7.668 degrees each side of its centre, 12.857 from the next bar's; the H32 on 172 mm and an H20 on
    178 leave a chord of 16.94, less 26: -9.06. As typed the least gap is 0.69."""
    def pile(cage, rows, **prefs):
        p = warned_pile(cover=100.0, spacing=2000)
        p["types"][0].update(diameter=600.0, cageLength=cage)
        p["preferences"].update(dict(stockLength=6000.0, lapLongitudinal=90.0, fullStockBars="FromBottom"), **prefs)
        p["longitudinal"] = [{"type": "P1", "from": a, "to": b, "count": n, "bar": d} for a, b, n, d in rows]
        p["spiral"][0]["to"] = p["ring"][0]["to"] = cage
        return p
    yield dict(id="rise-collides-three-in-a-place", note="#2390, pile 1: the raised lap would leave -9.1 mm.",
               input=pile(9000.0, [(0.0, 4648.0, 14, 32.0), (4648.0, 7147.0, 20, 20.0), (7147.0, 7541.0, 20, 20.0), (7541.0, 9000.0, 10, 12.0)],
                          projection=40.0, addedBarsStart="AtLowerCageStart", barsPastZoneChange="OneLap"))
    yield dict(id="rise-collides-long-pile", note="#2390, pile 2: the raised lap would leave -6.9 mm.",
               input=pile(17358.0, [(0.0, 7253.0, 14, 25.0), (7253.0, 7670.0, 20, 25.0), (7670.0, 17358.0, 12, 20.0)],
                          projection=None, addedBarsStart="AtZoneTop", barsPastZoneChange="None"))


def reach_and_ring_cases():
    """#2191: ties in the reach of size laps and a cap ring below a change of size."""
    p = pile_1447([(0, 100, 1, 25), (100, 200, 2, 25), (200, 300, 2, 16), (300, 4000, 2, 12)],
                  4000, past_size="Smaller", added="AtZoneTop")
    p["preferences"].update(projection=500, projectionUnit="Millimetres")
    yield dict(id="size-lap-tie-above", input=p,
               note="#2191: 200 - 60 x 25 and 300 - 60 x 16 both reach the head and project to -500. Cite H16 at 200.")
    p = pile_1447([(0, 200, 2, 12), (200, 300, 2, 16), (300, 400, 2, 25), (400, 1000, 1, 25)],
                  1000, past_size="Smaller")
    yield dict(id="size-lap-tie-below", input=p,
               note="#2191: 200 + 60 x 16 and 300 + 60 x 25 both stop at 1000. Cite H12 at 200.")

    p = pile_1447([(0, 100, 1, 16), (100, 4400, 1, 25)], 4400, past_size="Smaller")
    p["preferences"]["spiralIntoCap"] = True
    p["ring"][0]["spacing"] = 2000
    yield dict(id="cap-ties-shifted-ring", note="#2191: the first ring moves below a size change in the same ring zone.", input=p)

    # 0 to 50 makes no ring, so the next zone's first ring is the one the cap follows.
    p = pile_1447([(0, 4400, 8, 25)], 4400)
    p["preferences"]["spiralIntoCap"] = True
    ring = p["ring"][0]
    p["ring"] = [{**ring, "to": 50}, {**ring, "from": 50, "spacing": 2000}]
    yield dict(id="cap-ties-second-zone", note="#2191: the first ring zone is empty; the second starts above 75 mm.", input=p)


def vectors():
    out = []
    for case in list(cases()) + list(stopping_cases()) + list(bundle_cases()) + list(rounding_cases()) \
            + list(blank_lap_cases()) + list(bundle_lap_cases()) + list(spiral_lap_cases()) + list(size_change_cases()) \
            + list(warned_cases()) + list(raised_cases()) + list(cage_cases()) + list(short_zone_cases()) + list(projection_cases()) + list(added_spacing_cases()) + list(detailing_cases()) + list(cap_cases()) + list(head_lap_cases()) \
            + list(rise_collides_cases()) + list(smaller_zone_cases()) + list(at_head_cases()) + list(size_lap_cases()) + list(short_ring_zone_cases()) + list(short_toe_cases()) + list(cage_end_ring_cases()) + list(short_size_lap_cases()) + list(reach_and_ring_cases()):
        given = case["input"]
        if not case["id"].startswith("cages-") and any(bundle_of(z) in (2, 3) for z in given["longitudinal"]):
            given["preferences"]["maxLiftedCageLength"] = 200000.0      # one cage: these are about the stagger (#1222)
        case["expect"] = schedule(given)
        out.append(case)
    return {"schema": SCHEMA, "generator": "tools/rebarx/pile_model.py", "units": "mm", "cases": out}


if __name__ == "__main__":
    if len(sys.argv) == 3 and sys.argv[1] == "--vectors":
        with open(sys.argv[2], "w", encoding="utf-8", newline="\n") as f:
            json.dump(vectors(), f, indent=1)
            f.write("\n")
        sys.exit(0)

    print("== Workbook check (D=1200, c=75, T12, B=150, dist=1000, L=12000, lap 60 phi)")
    print(json.dumps(workbook_spiral(1200, 75, 12, 150, 1000, 12000, 60)))
    for case in list(cases()) + list(stopping_cases()):
        r = schedule(case["input"])
        print("==", case["id"])
        for t in r["types"]:
            print(" type", t["type"], "piles", t["piles"], "computed", t["computed"], "inside", t["spiralInsideDiameter"], "cut-off", t["cutOff"], "cap", t["cap"],
                  "kg/pile %.1f kg %.1f" % (t["kgPerPile"], t["kgTotal"]))
            for b in t["bars"]:
                print("  %-6s %-12s %-4s T%-4g L=%-6d x%-4d tot %-5d C=%s" % (
                    b["mark"], b["role"], b["code"], b["bar"], b["length"], b["perPile"], b["total"],
                    "-" if b["C"] is None else "%.3f" % b["C"]))
        for i in r["issues"]:
            print(" issue", i["rule"], i["severity"], i["data"])
        print(" kg total %.1f" % r["kgTotal"])

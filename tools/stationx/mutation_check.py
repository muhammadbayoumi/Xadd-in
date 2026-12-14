"""Do the vectors catch real faults? Plant one deliberate fault at a time in sxgeom.py (in memory only) and recompute
every vector file with check_vectors.py: each fault must fail comparisons, and the clean run none
(facts-geometry.md 9.4 records the counts).

Run from the repository root:  python -I tools/stationx/mutation_check.py [--vectors DIR]
Exit code 0 when every fault fails at least one comparison and the clean run fails none; 1 otherwise.
"""
import argparse
import collections
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import check_vectors as CV  # noqa: E402
import sxgeom as G  # noqa: E402

CLEAN = "no fault (must be 0 failures)"

# One run: the fault's label, the comparisons made and how many of them failed.
Row = collections.namedtuple("Row", "label comparisons failures")


def _patch(owner, name, replacement):
    """Put replacement in owner.name; return the function that puts the original back."""
    original = getattr(owner, name)
    setattr(owner, name, replacement)
    return lambda: setattr(owner, name, original)


def crossfall_side_flipped():
    rise = G.Crossfall.rise
    return _patch(G.Crossfall, "rise", lambda self, s, v: rise(self, s, -v))


def clothoid_ordinate_scaled():
    element_local = G.element_local

    def faulty(kind, length, k1, k2, t):
        x, y, d, k = element_local(kind, length, k1, k2, t)
        return (x, y * (1 + 1e-6), d, k) if kind == "clothoid" else (x, y, d, k)
    return _patch(G, "element_local", faulty)


def skew_sign_flipped():
    section_frame = G.section_frame
    return _patch(G, "section_frame", lambda al, law, s, skew=0.0: section_frame(al, law, s, -skew))


def unsymmetric_parabola_made_symmetric():
    return _patch(G, "_unsym_parabola",
                  lambda s_v, z_v, g1, g2, L1, L2: G._sym_parabola(s_v, z_v, g1, g2, L1 + L2))


def circle_made_parabola():
    return _patch(G, "_circular", lambda s_v, z_v, g1, g2, R: G._sym_parabola(s_v, z_v, g1, g2, R * abs(g2 - g1)))


def deck_surface_at_the_sections_station():
    place_point = G.place_point

    def faulty(al, law, prof, xf, s, dX, dY, skew=0.0, surfacing=0.0, mode="shear"):
        # the sample workbooks' rule: the deck surface taken at the section's own station even when it is skewed
        if mode == "shear" and skew != 0.0:
            e_b, n_b, psi, d = G.section_frame(al, law, s, skew)
            z_ref = prof.at(s)[0] + xf.rise(s, d) - surfacing
            return (e_b + dX * math.cos(psi), n_b + dX * math.sin(psi),
                    z_ref + dY + xf.rise(s, d + dX) - xf.rise(s, d))
        return place_point(al, law, prof, xf, s, dX, dY, skew, surfacing, mode)
    return _patch(G, "place_point", faulty)


# (label, plant): plant() puts the fault in sxgeom and returns the function that takes it out
FAULTS = [
    ("crossfall side flipped", crossfall_side_flipped),
    ("clothoid lateral ordinate scaled by 1 + 1e-6", clothoid_ordinate_scaled),
    ("skew sign flipped", skew_sign_flipped),
    ("unsymmetric parabola replaced by a symmetric one", unsymmetric_parabola_made_symmetric),
    ("circular vertical curve replaced by the parabola with the same K", circle_made_parabola),
    ("skewed section: deck surface taken at the section's station", deck_surface_at_the_sections_station),
]


def run(faults=None, folder=None):
    """One Row per fault, then one for the clean run; each fault is taken out before the next is planted."""
    faults = FAULTS if faults is None else faults
    folder = CV.VECTORS if folder is None else folder
    rows = []
    for label, plant in list(faults) + [(CLEAN, lambda: (lambda: None))]:
        undo = plant()
        try:
            results = CV.check(folder)
        finally:
            undo()
        rows.append(Row(label, sum(r.comparisons for r in results.values()),
                        sum(len(r.failures) for r in results.values())))
    return rows


def verdict(rows):
    """What is wrong with the runs, one line each: a fault that failed nothing, a clean run that failed something."""
    problems = []
    for row in rows:
        if row.label == CLEAN:
            if row.failures:
                problems.append("%s: %d comparison%s failed" % (row.label, row.failures, "" if row.failures == 1 else "s"))
        elif not row.failures:
            problems.append("%s: no comparison failed" % row.label)
    return problems


def main(argv=None):
    parser = argparse.ArgumentParser(description="Plant faults in sxgeom.py and check that the vectors catch each.")
    parser.add_argument("--vectors", default=CV.VECTORS, help="folder of the vector files (default: %(default)s)")
    args = parser.parse_args(argv)
    rows = run(folder=args.vectors)
    for row in rows:
        print("%-66s %5d comparisons, %d failures" % (row.label, row.comparisons, row.failures))
    problems = verdict(rows)
    for problem in problems:
        print("   PROBLEM", problem)
    return 1 if problems else 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())

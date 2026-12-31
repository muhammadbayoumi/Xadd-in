"""Generate paired cases for PileVectorTheories (#2191), without changing the committed vectors.

From the root, python -B tools/rebarx/sample_pile_vectors.py 0 100 bin/sample.json
gives projects 0 through 99 with default and varied grades, each cut both ways.
Use small batches in a test output copy of vectors/pile_schedule.json. The full
0 5000 sample is 20,000 cases. The starting index also lets a failure run alone.
"""

import argparse
import copy
import json
import random

from pile_model import SCHEMA, pile_1447, preferences, schedule


def project(rng, i):
    pick = rng.choice
    cage = pick([8000, 12000, 18000, 24000, 30000])
    cuts = [0] + sorted(rng.sample(range(50, cage, 50), rng.randint(1, 4))) + [cage]
    if i % 2:  # Concentrate half the changes near the head, closer than a typical lap.
        cuts = [0, pick([50, 150, 500]), pick([600, 800, 1000]), pick([1100, 2000, 4000]), cage]
    pile = pile_1447([(a, b, pick([4, 6, 8, 12]), pick([12, 16, 20, 25, 32]))
                      for a, b in zip(cuts, cuts[1:])], cage)
    bundle = pick([1, 2, 3])
    for zone in pile["longitudinal"]:
        zone["bundle"] = bundle if i % 3 else pick([1, 2, 3])
    fixed = pick([True, False])
    settings = preferences(
        lap_long=pick([None, 40, 60, 80, 90]), lap_spiral=pick([None, 48, 60]), lap_ring=pick([None, 48, 60]),
        stock=pick([6000, 9000, 12000]), minimum=pick([75, 100]), past_size=pick(["Larger", "Smaller"]),
        added=pick(["AtZoneTop", "OneLapAbove", "AtLowerCageStart"]), lap_spacing=pick(["PairAsOneBar", "EachBarAlone"]),
        rings=pick(["FromTop", "EvenWithBothEnds", "FromTopWithBottomRing"]), end_turns=pick(["None", "OneAndAHalf"]),
        cover=pick([60, 75]), round_as_code=pick([True, False]), shapes=pick(["Bs8666Of2005", "Bs8666Of2020"]),
        projection=pick([None, 0, 800 if fixed else 40]), embedment=pick([None, 75]), bottom_cover=pick([0, 75]),
        stopping=pick(["None", "OneLap", "TypedLength"]), stopping_length=pick([500, 3000]),
        stagger=pick(["OneLap", "OnePointThreeLaps"]), lifted=pick([None, 4000, 6000, 9000, 12000, 20000]),
        joint=pick(["Lap", "ClosingTurns", "LapAndClosingTurns"]))
    settings.update(projectionUnit="Millimetres" if fixed else "BarDiameters", spiralIntoCap=pick([True, False]),
                    spiralIntoCapLength=pick([None, 500]), transverseBelowHead=pick([True, False]),
                    maxAggregateSize=pick([None, 20]))
    pile["preferences"] = settings
    pile["ring"][0].update(spacing=pick([1000, 1600, 2000]), bar=pick([16, 20]))
    spiral = pile["spiral"][0]
    spiral.update(pitch=pick([100, 125, 150]), bar=pick([10, 12]))
    if i % 2:
        pile["spiral"].append({**spiral, "from": cuts[-2], "pitch": 200, "bar": 12})
        spiral["to"] = cuts[-2]
    return pile


def cases(start, count):
    rng = random.Random(2191)
    for i in range(start + count):
        pile = project(rng, i)
        if i < start:
            continue
        for grades in (False, True):
            for direction in ("FromTop", "FromBottom"):
                given = copy.deepcopy(pile)
                settings = given["preferences"]
                settings["fullStockBars"] = direction
                if grades:
                    settings.update(steelGrade=["B500B", "420", None][i % 3],
                                    concreteGrade=["C30/37", None, "C40/50"][i // 3 % 3])
                name = f"sample-{i}-{'grades' if grades else 'default'}-{direction}"
                yield dict(id=name, input=given, expect=schedule(copy.deepcopy(given)))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("start", type=int)
    parser.add_argument("count", type=int)
    parser.add_argument("output")
    args = parser.parse_args()
    with open(args.output, "w", encoding="utf-8") as out:
        out.write('{"schema": "' + SCHEMA + '", "units": "mm", "cases": [\n')
        for index, case in enumerate(cases(args.start, args.count)):
            if index:
                out.write(",\n")
            json.dump(case, out)
        out.write("]}\n")

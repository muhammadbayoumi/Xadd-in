"""Run from the repository root with python -B -m unittest discover -s tools/rebarx."""

import random
import unittest

from pile_model import MainLaps, lap_spacing, place_layouts, preferences, schedule, threes_pairs_singles


class SizeLapTests(unittest.TestCase):
    def test_size_laps(self):
        from pile_model import pile_1447
        for at, bundle, full, used in [(859, 1, "FromTop", 1499), (860, 1, "FromTop", None),
                                      (500, 1, "FromBottom", 1140), (500, 3, "FromTop", 1140)]:
            with self.subTest(at=at, bundle=bundle, full=full):
                pile = pile_1447(((0, at, 12, 25), (at, 12000, 12, 16)), cage=12000, past_size="Smaller", full=full)
                for zone in pile["longitudinal"]:
                    zone["bundle"] = bundle
                found = [i["data"] for i in schedule(pile)["issues"] if i["rule"] == "Z-14"]
                self.assertEqual([] if used is None else [(1500, used)], [(d["lap"], d["used"]) for d in found])


class ReturningBarTests(unittest.TestCase):
    def test_longer_projection_also_sets_the_upper_cages_foot(self):
        from pile_model import pile_1447
        pile = pile_1447(((0, 50, 1, 25), (50, 150, 1, 16), (150, 4000, 2, 32)), cage=4000,
                         lifted=1500, lap_long=80, past_size="Smaller", full="FromBottom")
        # The H32 starts at -40 x 32 and reaches -40 x 16 + 80 x 32, making the first lift 3,200.
        over = [i["data"] for i in schedule(pile)["issues"] if i["rule"] == "K-12"]
        self.assertEqual([(-1280, 1920, 3200), (-640, 2710, 3350), (150, 4000, 3850)],
                         [(c["from"], c["to"], c["length"]) for c in over])

    def test_highest_projection_sets_the_top_when_cut_from_the_bottom(self):
        from pile_model import pile_1447
        pile = pile_1447(((0, 150, 1, 16), (150, 4000, 2, 32)), cage=4000, lifted=1500,
                         lap_long=80, past_size="Smaller", full="FromBottom")
        # H32 projects 40 x 32 above zero and laps to 150 + 80 x 32. The lift is 1,280 + 2,710.
        over = [i["data"] for i in schedule(pile)["issues"] if i["rule"] == "K-12"]
        self.assertEqual([(-1280, 2710, 3990), (150, 4000, 3850)], [(c["from"], c["to"], c["length"]) for c in over])

    def test_stopping_pair_is_whole_and_staggers_in_longer_lifts(self):
        from pile_model import cage_cases
        pile = next(c["input"] for c in cage_cases() if c["id"] == "cages-stopping-pairs")
        result = schedule(pile)
        bars = result["types"][0]["bars"]
        self.assertEqual([(2400, 4), (5300, 2)], sorted((b["length"], b["perPile"]) for b in bars if b["bar"] == 12))
        self.assertEqual([5150, 13950, 22750, 31550, 32000],
                         [i["data"]["to"] for i in result["issues"] if i["rule"] == "K-12"])

        pile["preferences"]["maxLiftedCageLength"] = 20000
        laps = schedule(pile)["types"][0]["laps"]
        # Inside each cage the three second bars lap at least 1.3 x 3,200 before the first bars.
        starts = [lap["from"] for lap in laps if lap["bar"] == 32 and lap["lines"] == 3]
        self.assertEqual([6575, 10750, 20000, 24175], starts)
        for a, b in zip(starts[::2], starts[1::2]):
            self.assertGreaterEqual(b - a, 1.3 * 3200)

    def test_the_projection_cuts_the_lap_short(self):
        from pile_model import pile_1447
        for direction in ("FromTop", "FromBottom"):
            pile = pile_1447(((0, 50, 1, 25), (50, 1200, 1, 16)), cage=1200, lifted=1500,
                             lap_long=80, past_size="Smaller", full=direction)
            lap, = schedule(pile)["types"][0]["laps"]
            self.assertEqual((-640, 50, 690), (lap["from"], lap["to"], lap["to"] - lap["from"]))

    def test_bars_and_laps_fit_the_shared_stretch(self):
        from pile_model import CUT
        saved = CUT.copy()
        self.addCleanup(CUT.update, saved)
        for bottom in (False, True):
            with self.subTest(bottom=bottom):
                CUT.update(bottom=bottom, step=25)
                self.check_random_piles(bottom)

    def check_random_piles(self, bottom):
        from pile_model import continued_zones, line_laps, pile_1447, runs, stock_pieces
        rng = random.Random(1922)
        limited_piles = limited_joints = checked_joints = 0
        for i in range(3000):
            a = rng.randrange(50, 500, 50)
            b = a + rng.randrange(50, 750, 50)
            c = b + rng.randrange(50, 3000, 50)
            pile = pile_1447(((0, a, 6, 25), (a, b, 4 if i % 4 < 2 else 6, 16), (b, c, 8, 32), (c, 12000, 8, 12)),
                             cage=12000, lifted=rng.randrange(500, 6500, 500), lap_long=rng.randrange(60, 110, 10),
                             past_size="Smaller", stopping=("None", "OneLap", "TypedLength")[i // 3 % 3], stopping_length=3000)
            zones, settings = pile["longitudinal"], pile["preferences"]
            for row, zone in enumerate(zones):
                zone.update(row=row, bundle=1 + i % 3)
            zones = continued_zones(zones, settings)
            _, lines, ends, cages = runs(zones, settings, 12000, 25, with_ends=True)
            lap = MainLaps(settings, zones)
            self.assertTrue(lines)
            self.assertEqual(min(run[0] for line in lines for run in line), cages[0][0])
            checked, limited, unique = set(), set(), set()
            for index, line in enumerate(lines):
                bars = [(u, v, d) for x, y, d, _, first in line for u, v in stock_pieces(x, y, 12000, lap.on(d, x, y), first)]
                for x, y, _ in bars:
                    self.assertLessEqual(y - x, 12000)
                    holding = [k for k, (head, foot) in enumerate(cages) if head <= x and y <= foot]
                    self.assertTrue(holding, (i, bars, cages))
                    if len(holding) == 1:
                        unique.add(holding[0])
                # Ask for this line's laps alone, so another line cannot supply the missing lap.
                own = [dict(z, entered={"count": int(index < z.get("entered", z)["count"] or index in z.get("through", ()))},
                            through=()) for z in zones]
                recorded = line_laps(own, [line], settings, 12000, [ends[index]])
                for u, v in zip(bars, bars[1:]):
                    start, end = max(u[0], v[0]), min(u[1], v[1])
                    if end - start >= lap(max(u[2], v[2])):
                        self.assertTrue(any(l["from"] <= start and l["to"] >= end for l in recorded), (i, u, v))
                for (head, foot), (top, toe) in zip(cages, cages[1:]):
                    if min(b[0] for b in bars) >= top or max(b[1] for b in bars) <= foot:
                        continue
                    checked.add((top, foot))
                    # The H16 and H12 can lap directly across a short intervening H32 zone.
                    pairs = [(upper, lower, lap(max(upper[2], lower[2])))
                             for upper in bars if head <= upper[0] and upper[1] <= foot
                             for lower in bars if lower is not upper and top <= lower[0] and lower[1] <= toe]
                    if any(min(u[1], v[1]) - max(u[0], v[0]) >= need for u, v, need in pairs):
                        continue
                    inside = [l for l in recorded if top <= l["from"] and l["to"] <= foot]
                    capped = {(v[0], min(u[1], v[0] + need)) for u, v, need in pairs
                              if v[0] == -settings["projection"] * v[2]}
                    self.assertTrue(any((l["from"], l["to"]) in capped for l in inside),
                                    (i, index, bars, cages, recorded))
                    limited.add((top, foot))
            self.assertEqual(set(range(len(cages))), unique, (i, cages))
            checked_joints += len(checked)
            limited_joints += len(limited)
            limited_piles += bool(limited)
        self.assertLess(2 * limited_joints, checked_joints, (limited_piles, limited_joints, checked_joints))

    def test_removed_joint_leaves_no_stock_cut(self):
        from pile_model import pile_1447
        for end, kg in ((1150, 1222.625), (500, 1233.397)):
            with self.subTest(end=end):
                pile = pile_1447(((0, 100, 6, 12), (100, end, 4, 16), (end, 12000, 6, 32)),
                                 cage=12000, lifted=2000, lap_long=100, past_size="Smaller",
                                 stopping="TypedLength", stopping_length=3000)
                result = schedule(pile)
                t = result["types"][0]
                cages = [i["data"] for i in result["issues"] if i["rule"] == "K-12"]
                self.assertEqual([(-1280, end + 3200), (end, 12000)], [(c["from"], c["to"]) for c in cages])
                self.assertEqual([(2200, 4), (3600, 2)], sorted((b["length"], b["perPile"]) for b in t["bars"] if b["bar"] == 12))
                self.assertEqual([(-480, 3100), (100, 1700), (end, end + 3200)], [(l["from"], l["to"]) for l in t["laps"]])
                self.assertAlmostEqual(kg, result["kgTotal"], places=3)


class ShortZoneTests(unittest.TestCase):
    def test_first_change_wins_a_tie_in_reach(self):
        from pile_model import reach_and_ring_cases
        cases = {c["id"]: c["input"] for c in reach_and_ring_cases()}
        for end, expected in [("above", (-500, 16, 200, 1500)), ("below", (1000, 12, 200, 960))]:
            with self.subTest(end=end):
                result = schedule(cases["size-lap-tie-" + end])
                move, = [i["data"] for i in result["issues"] if i["rule"] == "Z-10"]
                self.assertEqual(expected, (move["used1"], move["bar1"], move["change1"], move["lap1"]))

    def test_only_the_lines_that_stop_have_a_return_lap(self):
        from pile_model import warned_pile
        for height in (1200, 1300, 1400, 1500, 2000, 2300):
            with self.subTest(height=height):
                pile = warned_pile(cage=12000, diameter=1600, bar=32, laps=(70, 48, 48),
                                   added="OneLapAbove", stopping="OneLap", lifted=12000)
                pile["preferences"]["projection"] = 0
                end = 7200 + height
                pile["longitudinal"] = [dict(pile["longitudinal"][0], count=n, to=b, **{"from": a})
                                        for a, b, n in [(0, 6000, 39), (6000, 7200, 26), (7200, end, 13), (end, 12000, 39)]]
                laps = schedule(pile)["types"][0]["laps"]
                self.assertEqual([13] if height < 2240 else [], [lap["lines"] for lap in laps])


class ThreesPairsSinglesTests(unittest.TestCase):
    def test_bars_that_stop_and_return_beside_bars_that_go_on_keep_their_laps(self):
        # #2475: line_laps counted the joins of the second and third bars wrongly, and stopped.
        for sizes in ((32.0, 32.0, 16.0, 32.0, 12.0, 32.0), (32.0,) * 6):
            with self.subTest(sizes=sizes):
                laps = schedule(threes_pairs_singles(*sizes))["types"][0]["laps"]
                self.assertEqual([(3586, 5890, 32, 24), (7282, 9586, 32, 24), (10978, 13282, 32, 24),
                                  (13200, 15304, None, 8), (14674, 16978, 32, 24)],
                                 [(lap["from"], lap["to"], lap["bar"], lap["lines"]) for lap in laps])


class ShortToeTests(unittest.TestCase):
    def test_no_room_between_head_and_toe(self):
        from pile_model import short_toe_cases
        for case in short_toe_cases():
            with self.subTest(case=case["id"]):
                issues = schedule(case["input"])["issues"]
                roles = ["spiral"] if case["id"] == "toe-empty-150" else ["ring", "spiral"]
                self.assertEqual(roles, sorted(i["data"]["role"] for i in issues if i["rule"] == "Z-02"))
                self.assertFalse(any(i["rule"] == "Z-05" or i["data"].get("last", 0) < 0 for i in issues))


class StockLapTests(unittest.TestCase):
    def test_only_blank_laps_grow_beside_threes(self):
        zones = [{"from": 0, "to": 6000, "count": 36, "bar": 40, "bundle": 3},
                 {"from": 6000, "to": 18000, "count": 12, "bar": 32}]
        for typed, bar, expected in [(150, 32, 4800), (150, 40, 2880), (None, 32, 2304)]:
            laps = MainLaps(preferences(typed, stock=6000, stopping="OneLap"), zones)
            with self.subTest(typed=typed, bar=bar):
                run = laps.on(bar, 6000, 18000)
                self.assertEqual([expected] * 3, [laps.ending(bar, 8000), laps.starting(bar, 6000),
                                                  run.longest if callable(run) else run])

    def test_replaced_laps_beside_threes_with_typed_laps(self):
        from pile_model import warned_cases
        for case in warned_cases():
            if case["id"] not in ("warned-replaced-singles", "warned-replaced-threes"):
                continue
            with self.subTest(case=case["id"]):
                result = schedule(case["input"])
                laps = result["types"][0]["laps"]
                lengths = [lap["to"] - lap["from"] for lap in laps]
                self.assertEqual([2400, 2880, 2880] if case["id"] == "warned-replaced-singles" else [2880, 2880, 2400],
                                 lengths[:3])
                self.assertEqual([4800] * 5, lengths[3:])
                warning, = [i for i in result["issues"] if i["rule"] == "K-01"]
                self.assertEqual("Warning", warning["severity"])
                data = warning["data"]
                if case["id"] == "warned-replaced-singles":
                    self.assertEqual(2400, data["used"])
                    self.assertEqual(2880, data["beside"])
                else:
                    self.assertEqual(2880, data["used"])
                    self.assertNotIn("beside", data)

    def test_replacement_reports_another_zones_longer_lap(self):
        from pile_model import warned_pile
        pile = warned_pile(cage=18000, diameter=2000, bar=40, end=4000, laps=(150, 48, 48), stock=6000)
        pile["longitudinal"] += [
            {"type": "P1", "from": 4000, "to": 12000, "bar": 32, "count": 12},
            {"type": "P1", "from": 12000, "to": 18000, "bar": 40, "count": 36, "bundle": 3}]
        result = schedule(pile)
        self.assertTrue(any(l["to"] - l["from"] == 2880 for l in result["types"][0]["laps"]))
        warning, = [i for i in result["issues"] if i["rule"] == "K-01"]
        self.assertEqual(2400, warning["data"]["used"])
        self.assertEqual(2880, warning["data"]["beside"])
        self.assertNotIn("others", warning["data"])

    def test_other_replaced_sizes(self):
        from pile_model import warned_cases
        cases = {case["id"]: case["input"] for case in warned_cases()}
        for suffix, expected in [("sizes", "32,4800,1920"), ("sizes-threes", "32,4800,1920,2304")]:
            with self.subTest(suffix=suffix):
                result = schedule(cases["warned-replaced-" + suffix])
                warning, = [i for i in result["issues"] if i["rule"] == "K-01"]
                self.assertEqual(expected, warning["data"]["others"])

    def test_only_finished_replacements_are_listed_once_largest_first(self):
        from pile_model import warned_pile
        for typed, bars, expected in [
                (150, [40, -32], "32,4800,2304"),
                (200, [40, 25, 32, 25], "32,6400,1920;25,5000,1500"),
                (150, [40, 25], None)]:
            with self.subTest(bars=bars):
                pile = warned_pile(cage=9000 * len(bars), diameter=2500, stock=5000, laps=(typed, 48, 48))
                pile["longitudinal"] = [{"type": "P1", "from": i * 9000, "to": (i + 1) * 9000, "bar": abs(bar),
                                         "count": 36 if bar < 0 else 12, "bundle": 3 if bar < 0 else 1}
                                        for i, bar in enumerate(bars)]
                warning, = [i for i in schedule(pile)["issues"] if i["rule"] == "K-01"]
                self.assertEqual(expected, warning["data"].get("others"))

    def test_no_replacements_when_no_main_bars_are_made(self):
        from pile_model import warned_cases
        pile = next(case["input"] for case in warned_cases() if case["id"] == "warned-lap-none-cuts")
        warning, = [i for i in schedule(pile)["issues"] if i["rule"] == "K-01"]
        self.assertTrue({"used", "beside", "others"}.isdisjoint(warning["data"]))

    def test_h25_lap_must_leave_300_mm(self):
        from pile_model import cuts
        stock = preferences(stock=12000)
        for left, accepted in [(299, False), (300, True), (301, True)]:
            with self.subTest(left=left):
                self.assertEqual(accepted, cuts(stock, 12000 - left))


class CapTiesTests(unittest.TestCase):
    def test_first_ring_below_a_size_change(self):
        from pile_model import reach_and_ring_cases
        case = next(c for c in reach_and_ring_cases() if c["id"] == "cap-ties-shifted-ring")
        # #298 shares 4400 - 2 x 2000 between the ends. The first ring at 200 is below
        # the change at 100. Its zone still starts at the head (#2358).
        pile = schedule(case["input"])["types"][0]
        self.assertEqual([75 - 40 * 16], pile["capRings"])
        rings = [p for p in pile["placements"] if p["role"] == "ring"]
        self.assertEqual([3, 1], [r["perPile"] for r in rings])

    def test_cap_cuts(self):
        from pile_model import warned_pile
        for length, last in [(None, 5650), (500, 8275), (1000, 7200), (1200, 5650), (0, 5650), (-5, 5650)]:
            case = warned_pile()
            case["preferences"].update(spiralIntoCap=True, spiralIntoCapLength=length)
            result = schedule(case)
            pile = result["types"][0]
            self.assertEqual([12000, last, 3850], [b["length"] for b in pile["bars"]
                             if any(p.get("inCap") and p["mark"] == b["mark"] for p in pile["placements"])])
            self.assertEqual(length in (0, -5), any(i["rule"] == "V-01" for i in result["issues"]))

    def test_gap_to_first_ring(self):
        from pile_model import warned_pile
        for spacing, levels in [(900, [-925, -25]), (950, [-925, 0]), (2000, [-925])]:
            case = warned_pile(spacing=spacing)
            case["preferences"]["spiralIntoCap"] = True
            self.assertEqual(levels, schedule(case)["types"][0]["capRings"])


class LapSpacingTests(unittest.TestCase):
    def setUp(self):
        self.pile = dict(
            preferences=dict(preferences(projection=1700), projectionUnit="Millimetres"),
            types=[dict(mark="P1", diameter=1000, cover=75, cageLength=25000, piles=1)],
            longitudinal=[{"type": "P1", "from": 0, "to": 20100, "bar": 32, "count": 26},
                          {"type": "P1", "from": 20100, "to": 25000, "bar": 32, "count": 13}],
            spiral=[{"type": "P1", "from": 0, "to": 20100, "bar": 16, "pitch": 150},
                    {"type": "P1", "from": 20100, "to": 25000, "bar": 12, "pitch": 150}],
            ring=[], piles=[])

    def test_project_name_only_adds_a_warning(self):
        normal = schedule(self.pile)
        self.assertEqual(normal, schedule(dict(self.pile, projectNameFits=True)))
        overflow = schedule(dict(self.pile, projectNameFits=False))
        warning, = [i for i in overflow["issues"] if i["rule"] == "V-07"]
        self.assertEqual("Warning", warning["severity"])
        overflow["issues"].remove(warning)
        self.assertEqual(normal, overflow)

    def test_26_to_13_alternates_lapped_pairs_and_stopping_singles(self):
        result = schedule(self.pile)
        self.assertEqual([26, 13], [lap["lines"] for lap in result["types"][0]["laps"]])
        first, second = [i["data"] for i in result["issues"]
                         if i["rule"] == "S-01" and i["data"].get("lap") == "pairs"]
        self.assertAlmostEqual(30.90, first["clear"], places=2)
        self.assertEqual((18460, 20380, 26), (second["from"], second["to"], second["count"]))
        # At 19,280 mm, each of the 13 pairs has a stopping single on either side.
        self.assertAlmostEqual(46.84, second["clear"], places=2)

    def test_early_additions_skip_a_count_seen_in_an_earlier_zone(self):
        levels = [0, 3000, 6000, 11500, 14000, 18000]
        pile = dict(
            preferences=preferences(added="AtLowerCageStart", lifted=12000),
            types=[dict(mark="P1", diameter=900, cover=75, cageLength=18000, piles=1)],
            longitudinal=[{"type": "P1", "from": a, "to": b, "bar": 20, "count": n}
                          for a, b, n in zip(levels, levels[1:], [20, 12, 6, 12, 13])],
            spiral=[{"type": "P1", "from": 0, "to": 18000, "bar": 12, "pitch": 150}],
            ring=[], piles=[])
        gaps = [i["data"] for i in schedule(pile)["issues"] if i["rule"] == "S-01"]
        # Thirteen places from 10800. Only the first 12-place zone has a 90.44 mm gap.
        self.assertEqual([3000], [g["from"] for g in gaps if g["count"] == 12 and "lap" not in g])

    def test_short_return_keeps_all_26_lines_through_the_second_lap(self):
        lower = self.pile["longitudinal"][-1]
        self.pile["longitudinal"][1:] = [dict(lower, to=20600), {**lower, "from": 20600, "count": 26}]
        result = schedule(self.pile)
        self.assertEqual([26, 26], [lap["lines"] for lap in result["types"][0]["laps"]])
        second, = [i["data"] for i in result["issues"]
                   if i["rule"] == "S-01" and i["data"]["from"] == 18460]
        self.assertAlmostEqual(30.90, second["clear"], places=2)


class PlaceLayoutTests(unittest.TestCase):
    def test_successive_drops_take_subsets_of_the_same_circle(self):
        top, middle, bottom = place_layouts([(set(range(n)), True) for n in (16, 12, 8)])
        self.assertEqual([k / 16 for k in range(16)], sorted(top))
        self.assertEqual(top[:12], middle)
        self.assertEqual(middle[:8], bottom)
        self.assertEqual([0, 1, 2, 4, 5, 6, 8, 9, 10, 12, 13, 14], sorted(t * 16 for t in middle))
        self.assertEqual([0, 2, 4, 6, 8, 10, 12, 14], [t * 16 for t in bottom])

    def test_equal_distance_to_the_next_target_favours_the_lower_angle(self):
        _, _, bottom = place_layouts([(set(range(n)), True) for n in (10, 8, 4)])
        self.assertEqual([0, .2, .5, .7], bottom)

    def test_lap_names_the_larger_count_when_a_place_returns_at_the_same_gap(self):
        chains = [[(0, 5000, 20, k, None), (3000, 9000, 20, k, None)] for k in range(7)]
        chains += [[(0, 2000, 20, 7, None)], [(4000, 9000, 20, 7, None)]]
        warning, = lap_spacing(chains, 500, 12000, MainLaps(preferences(), []), 200, "PairAsOneBar", "P1")
        self.assertEqual(8, warning["data"]["count"])

    def test_middle_keys_can_join_and_leave_without_moving_the_outer_keys(self):
        sparse = [*range(12), *range(14, 18)]
        chains = [[(0, 9000, 20, key, None)] for key in sparse]
        chains += [[(3000, 6000, 20, key, None)] for key in (12, 13)]
        layouts = []
        lap_spacing(chains, 818, 12000, MainLaps(preferences(), []), 100, "PairAsOneBar", "P1", layouts=layouts)
        (_, top), (_, middle), (_, bottom) = layouts
        self.assertEqual([k / 16 for k in range(16)], [middle[key] for key in sparse])
        self.assertEqual(top, bottom)
        self.assertEqual([1 / 32, 17 / 32], middle[12:14])

    def test_keys_can_change_even_at_constant_count(self):
        chains = [[(0, 9000, 20, key, None)] for key in (0, 2, 3)]
        chains += [[(0, 4000, 20, 1, None)], [(4000, 9000, 20, 4, None)]]
        layouts = []
        lap_spacing(chains, 818, 12000, MainLaps(preferences(), []), 100, "PairAsOneBar", "P1", layouts=layouts)
        (_, top), (_, bottom) = layouts
        self.assertEqual([0, .75, .25, .5], top)
        self.assertEqual([0, .25, .5, .75], bottom)

    def test_replacing_the_original_places_fills_the_gap_across_zero(self):
        keys = [range(4), range(8), range(4, 8), range(4, 12)]
        _, _, held, final = place_layouts([(set(group), True) for group in keys])
        self.assertEqual([.125, .375, .625, .875], held)
        self.assertEqual(held + [0, .25, .5, .75], final)

    def test_partial_return_thins_the_added_bars_only(self):
        _, added, partial, original = place_layouts([(set(range(n)), True) for n in (10, 14, 12, 10)])
        self.assertEqual([k / 10 for k in range(10)], original)
        self.assertEqual(original, added[:10])
        self.assertEqual(added[:12], partial)
        self.assertEqual([1, 11, 5, 15], [round(t * 20) for t in added[10:]])

    def test_an_empty_stretch_or_an_increase_into_bundles_starts_a_new_circle(self):
        for change in ([(0, True), (12, True)], [(12, False)]):
            changes = [(set(range(n)), singles) for n, singles in [(8, True), *change, (6, True)]]
            first, *_, top, bottom = place_layouts(changes)
            self.assertEqual([k / 8 for k in range(8)], first)
            self.assertEqual([k / 12 for k in range(12)], sorted(top))
            self.assertEqual([k / 6 for k in range(6)], bottom)


if __name__ == "__main__":
    unittest.main()

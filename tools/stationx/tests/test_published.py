"""published.py against the results docs/stationx/facts-geometry.md section 7 and 2.3 records for each example."""
import contextlib
import io
import json
import os
import shutil
import tempfile
import unittest

import published as P


def quietly(fn, *args):
    """fn(*args) with its printing kept out of the test output: (result, printed text)."""
    out = io.StringIO()
    with contextlib.redirect_stdout(out):
        result = fn(*args)
    return result, out.getvalue()


class TheClothoidExample(unittest.TestCase):
    """7.1: a clothoid out of a straight into an arc, coordinates printed to 1e-6 m."""

    def test_every_point_matches_to_the_last_printed_digit(self):
        res, _ = quietly(P.check_clothoid_example, [])
        self.assertEqual(7, len(res))
        for key, mm in res.items():
            self.assertLess(abs(mm), 0.0015, key)


class TheDataset(unittest.TestCase):
    """7.2: each segment from its own published start against the next segment's start."""

    def test_alignment_1_matches_within_the_printing_precision(self):
        (dx, dy, ddir), _ = quietly(P.check_dataset_alignment, "alignment 1", P.DATASET_ALIGNMENT_1, [])
        self.assertLess(dx, 0.1)        # mm; X printed to 0.1 mm
        self.assertLess(dy, 1.0)        # mm; Y printed to 1 mm
        self.assertLess(ddir, 2e-8)     # rad; directions printed to 1e-9 rad, rounded inconsistently

    def test_alignment_2_disagrees_with_itself_so_it_stays_out_of_the_vectors(self):
        (dx, dy, ddir), _ = quietly(P.check_dataset_alignment, "alignment 2", P.DATASET_ALIGNMENT_2, [])
        self.assertGreater(dy, 1000.0)
        self.assertGreater(ddir, 0.01)

    def test_the_profiles_curve_is_an_exact_circle_not_a_parabola(self):
        out = []
        quietly(P.check_dataset_profile, "alignment 1", P.DATASET_PROFILE_1, out)
        self.assertEqual(2, len(out))
        for row in out:
            self.assertAlmostEqual(row["Lh_published"], row["Lh_circle"], delta=5e-5)
            self.assertGreater(abs(row["Lh_parabola"] - row["Lh_published"]), 2e-3)


class TheSpiralTable(unittest.TestCase):
    """7.3: a printed spiral table in US survey feet, a loose check only."""

    def test_with_the_exact_arc_definition_the_angle_t_and_the_chord_match(self):
        out = []
        quietly(P.check_spiral_table, out)
        self.assertEqual(2, len(out))
        exact = out[1]["values"]
        self.assertAlmostEqual(10.8, exact["DE_deg"]["computed"], delta=1e-9)
        self.assertAlmostEqual(179.787, exact["t"]["computed"], delta=1e-4)
        self.assertAlmostEqual(359.432, exact["chord CS"]["computed"], delta=3e-4)
        self.assertAlmostEqual(358.718, exact["x"]["computed"], delta=0.01)     # the table's own x and y are off
        self.assertAlmostEqual(22.570, exact["y"]["computed"], delta=0.01)


class TheJsonOutput(unittest.TestCase):

    def setUp(self):
        self.folder = tempfile.mkdtemp(prefix="stationx-published-")
        self.addCleanup(shutil.rmtree, self.folder)

    def test_main_writes_every_result_named_by_its_section(self):
        path = os.path.join(self.folder, "published.json")
        code, text = quietly(P.main, ["--json", path])
        self.assertEqual(0, code)
        with open(path, encoding="utf-8") as fh:
            rows = json.load(fh)
        self.assertEqual(8 + 10 + 2 + 2 + 1 + 2, len(rows))
        self.assertEqual({"7.1", "7.2 alignment 1", "7.2 alignment 2", "7.2 alignment 1 profile",
                          "7.2 alignment 2 profile", "7.3"}, {r["source"] for r in rows})

    def test_main_without_json_writes_nothing(self):
        # main is told no folder, so a file it writes lands in the working folder: make that this one.
        back = os.getcwd()
        os.chdir(self.folder)
        try:
            code, _ = quietly(P.main, [])
        finally:
            os.chdir(back)
        self.assertEqual(0, code)
        self.assertEqual([], os.listdir(self.folder))


if __name__ == "__main__":
    unittest.main()

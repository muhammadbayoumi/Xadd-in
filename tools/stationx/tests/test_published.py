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


def hold(test, got, want, tol, label):
    """got is within tol of want; the tolerance each figure is held to is named where it is held."""
    test.assertLessEqual(abs(got - want), tol + 1e-12, "%s: got %r, want %r" % (label, got, want))


def json_rows(test):
    """The rows main(["--json", path]) writes into a folder removed after the test, main's printing kept out."""
    folder = tempfile.mkdtemp(prefix="stationx-published-")
    test.addCleanup(shutil.rmtree, folder)
    path = os.path.join(folder, "published.json")
    code, _ = quietly(P.main, ["--json", path])
    test.assertEqual(0, code)
    with open(path, encoding="utf-8") as fh:
        return json.load(fh)


def by_segment(rows, source):
    """The rows main wrote under source, keyed by segment."""
    return {row["segment"]: row for row in rows if row["source"] == source}


class TheClothoidExample(unittest.TestCase):
    """7.1: a clothoid out of a straight into an arc, coordinates printed to 1e-6 m."""

    def test_every_point_matches_to_the_last_printed_digit(self):
        res, _ = quietly(P.check_clothoid_example, [])
        self.assertEqual(7, len(res))
        for key, printed in (("KE1-1 dE mm", 0.000), ("KE1-1 dN mm", 0.000), ("PI dE mm", 0.000),
                             ("PI dN mm", 0.000), ("Center dE mm", -0.001), ("Center dN mm", 0.000),
                             ("KE1-2 radius - 150 mm", 0.001)):
            hold(self, res[key], printed, 0.0005, key)


# 7.2 alignment 1 as facts-geometry.md's table prints it, signed: each segment's computed end against the next
# segment's published start. dX_mm and dY_mm are held to 0.0005, ddir_rad to 0.5e-9.
ALIGNMENT_1 = (
    (1, 0.015, 0.047, 0.0),
    (2, 0.028, 0.013, -7.0e-9),
    (3, -0.045, -0.489, 1.2e-8),
    (4, -0.012, -0.226, -7.0e-9),
    (5, 0.005, 0.172, 0.0),
    (6, -0.013, 0.774, 7.0e-9),
    (7, -0.003, -0.307, -9.0e-9),
    (8, -0.007, -0.163, 7.0e-9),
)


class TheDataset(unittest.TestCase):
    """7.2: each segment from its own published start against the next segment's start, and the profiles."""

    def test_alignment_1_matches_to_the_printed_digits(self):
        rows = by_segment(json_rows(self), "7.2 alignment 1")
        self.assertEqual(list(range(1, 9)), sorted(rows))
        for segment, dx, dy, ddir in ALIGNMENT_1:
            for key, printed, tol in (("dX_mm", dx, 0.0005), ("dY_mm", dy, 0.0005), ("ddir_rad", ddir, 0.5e-9)):
                hold(self, rows[segment][key], printed, tol, "segment %d %s" % (segment, key))

    def test_alignment_2_disagrees_with_itself_so_it_stays_out_of_the_vectors(self):
        (dx, dy, ddir), _ = quietly(P.check_dataset_alignment, "alignment 2", P.DATASET_ALIGNMENT_2, [])
        self.assertGreater(dy, 1000.0)
        self.assertGreater(ddir, 0.01)

    def test_alignment_2_segment_5_is_held_to_the_sessions_pin(self):
        # No published figure: what published.py returned at fd9df63, the session's own pin.
        row = by_segment(json_rows(self), "7.2 alignment 2")[5]
        for key, pinned, tol in (("dX_mm", 15136.3761, 0.0005), ("dY_mm", -42639.8455, 0.0005),
                                 ("ddir_rad", -0.031693596, 0.5e-9)):
            hold(self, row[key], pinned, tol, key)

    def test_the_profiles_curve_is_an_exact_circle_not_a_parabola(self):
        out = []
        quietly(P.check_dataset_profile, "alignment 1", P.DATASET_PROFILE_1, out)
        self.assertEqual(2, len(out))
        for row in out:
            self.assertAlmostEqual(row["Lh_published"], row["Lh_circle"], delta=5e-5)
            self.assertGreater(abs(row["Lh_parabola"] - row["Lh_published"]), 2e-3)

    def test_each_profiles_lengths_are_held_to_what_2_3_prints(self):
        lengths = (
            # alignment, key, printed, tolerance
            ("alignment 1", "Lh_published", 49.9975, 5e-5),
            ("alignment 1", "Lh_circle", 49.9975002, 5e-8),
            ("alignment 1", "Lh_parabola", 50.0000, 5e-5),
            ("alignment 2", "Lh_published", 49.8646, 5e-5),
            ("alignment 2", "Lh_circle", 49.8625, 5e-5),
        )
        rows = json_rows(self)
        for alignment, key, printed, tol in lengths:
            arcs = by_segment(rows, "7.2 %s profile" % alignment)
            self.assertEqual([2, 4], sorted(arcs))
            for segment, row in sorted(arcs.items()):
                hold(self, row[key], printed, tol, "%s segment %d %s" % (alignment, segment, key))

    def test_each_arc_end_height_is_held_to_the_sessions_pin(self):
        # Each arc's end height: as published (the next segment's start height), as the exact circle gives it and as
        # the parabola gives it. Held to the session's pin, what published.py returned at fd9df63, not to a printed
        # figure.
        end_heights = (
            # source, segment, z_end_published, z_end_circle, z_end_parabola
            ("7.2 alignment 1 profile", 2, 4.75, 4.750018748, 4.75),
            ("7.2 alignment 1 profile", 4, 2.0, 2.000018748, 2.0),
            ("7.2 alignment 2 profile", 2, 4.7513, 4.751366724, 4.751348178),
            ("7.2 alignment 2 profile", 4, 2.0, 2.000066724, 2.000048178),
        )
        rows = json_rows(self)
        for source, segment, z_published, z_circle, z_parabola in end_heights:
            row = by_segment(rows, source)[segment]
            for key, pinned in (("z_end_published", z_published), ("z_end_circle", z_circle),
                                ("z_end_parabola", z_parabola)):
                hold(self, row[key], pinned, 1e-6, "%s segment %d %s" % (source, segment, key))


class TheSpiralTable(unittest.TestCase):
    """7.3: a printed spiral table in US survey feet, held to its last printed digit."""

    def test_with_the_exact_arc_definition_every_value_matches_to_the_last_printed_digit(self):
        out = []
        quietly(P.check_spiral_table, out)
        self.assertEqual(2, len(out))
        self.assertEqual(955.0, out[0]["R"])
        hold(self, out[1]["R"], 954.9297, 5e-5, "R")
        for name, printed in (("DE_deg", 10.800000), ("t", 179.787027), ("chord CS", 359.431831),
                              ("x", 358.723002), ("y", 22.562126), ("Q", 5.647696), ("DF_deg", 3.598916)):
            hold(self, out[1]["values"][name]["computed"], printed, 5e-7, name)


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

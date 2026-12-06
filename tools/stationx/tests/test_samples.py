"""samples.py, and the two sample files make_vectors.py writes from the owner's workbooks.

The workbooks never enter the repository. The tests that read them run only where the environment variable
STATIONX_SAMPLES names their folder; the others need neither the workbooks nor openpyxl.
"""
import contextlib
import hashlib
import io
import math
import os
import shutil
import subprocess
import sys
import tempfile
import unittest

import check_vectors as CV
import make_vectors as MV
import samples as SB

TOOLS = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
WORKBOOKS = os.environ.get("STATIONX_SAMPLES")
SAMPLE_FILES = ("sample_bridge1.json", "sample_bridge2.json")


def temporary_folder(test):
    folder = tempfile.mkdtemp(prefix="stationx-samples-")
    test.addCleanup(shutil.rmtree, folder)
    return folder


def quietly(function, *args):
    with contextlib.redirect_stdout(io.StringIO()) as out:
        result = function(*args)
    return result, out.getvalue()


class WithoutTheWorkbooks(unittest.TestCase):

    def test_importing_the_scripts_needs_no_openpyxl(self):
        code = "import sys; sys.path.insert(0, %r); import make_vectors, samples; print('openpyxl' in sys.modules)"
        run = subprocess.run([sys.executable, "-I", "-c", code % TOOLS], capture_output=True, text=True)
        self.assertEqual("False", run.stdout.strip(), run.stderr)

    def test_without_samples_the_eight_other_files_are_written(self):
        folder = temporary_folder(self)
        code, printed = quietly(MV.main, ["--out", folder])
        self.assertEqual(0, code, printed)
        self.assertEqual(8, len(os.listdir(folder)))
        self.assertFalse(set(SAMPLE_FILES) & set(os.listdir(folder)))
        self.assertIn("--samples DIR", printed)

    def test_a_missing_workbook_stops_the_run_before_any_file_is_written(self):
        # the disk saying no: the folder named for the workbooks has none
        out, empty = temporary_folder(self), temporary_folder(self)
        with self.assertRaises(FileNotFoundError) as raised:
            quietly(MV.main, ["--out", out, "--samples", empty])
        self.assertIn(SB.WORKBOOKS[0], str(raised.exception))
        self.assertEqual([], os.listdir(out))

    def test_samples_needs_the_folder_of_the_workbooks(self):
        with self.assertRaises(SystemExit), contextlib.redirect_stderr(io.StringIO()):
            SB.main([])


class TheFits(unittest.TestCase):
    """The alignments are not in the workbooks: they are fitted to the secondary axis's typed points."""

    def test_a_line_through_points_with_their_station_spacing(self):
        phi, e0, n0 = 0.7, 500000.0, 2700000.0
        pts = [(s, e0 + (s - 100.0) * math.cos(phi), n0 + (s - 100.0) * math.sin(phi)) for s in (90.0, 100.0, 125.5)]
        e, n, heading = SB.fit_line(pts, 100.0)
        self.assertAlmostEqual(e0, e, delta=1e-8)
        self.assertAlmostEqual(n0, n, delta=1e-8)
        self.assertAlmostEqual(phi, heading, delta=1e-12)

    def test_an_arc_through_points_outside_a_left_turning_arc(self):
        cx, cy, R, d_out, lam0, s_ref = 1000.0, 2000.0, 300.0, 4.25, 0.3, 50.0
        pts = [(s, cx + (R + d_out) * math.cos(lam0 + (s - s_ref) / R), cy + (R + d_out) * math.sin(lam0 + (s - s_ref) / R))
               for s in (0.0, 20.0, 50.0, 80.0, 110.0)]
        for R_fixed in (None, 300.0):
            ex, ey, r, lam, rms = SB.fit_arc(pts, s_ref, d_out, R_fixed)
            self.assertAlmostEqual(cx, ex, delta=1e-7)
            self.assertAlmostEqual(cy, ey, delta=1e-7)
            self.assertAlmostEqual(R, r, delta=1e-7)
            self.assertAlmostEqual(lam0, lam, delta=1e-10)
            self.assertLess(rms, 1e-7)

    def test_the_profile_is_the_workbooks_segments(self):
        rows = [{"Segment Type": "Straight", "PVC [STATION]": 0.0, "PVC [ELEVATION]": 100.0, "PVT [STATION]": 50.0,
                 "PVT [ELEVATION]": 101.0},
                {"Segment Type": "Vertical Curve", "PVC [STATION]": 50.0, "PVC [ELEVATION]": 101.0,
                 "PVI [STATION]": 100.0, "PVI [ELEVATION]": 102.0, "PVT [STATION]": 150.0, "PVT [ELEVATION]": 101.5}]
        self.assertEqual([[0.0, 100.0, None], [50.0, 101.0, None], [100.0, 102.0, ["sym", 100.0]],
                          [150.0, 101.5, None]], SB.profile_from_segments(rows))
        off_centre = [dict(rows[1], **{"PVI [STATION]": 90.0})]
        with self.assertRaises(ValueError):
            SB.profile_from_segments([rows[0]] + off_centre)
        with self.assertRaises(ValueError):
            SB.profile_from_segments([rows[0], dict(rows[1], **{"PVC [STATION]": 60.0})])

    def test_theta_is_measured_toward_the_workbooks_dx_side(self):
        self.assertAlmostEqual(30.0, SB.theta_of({"dx_side_of_workbook": "left"}, math.radians(30.0)), delta=1e-12)
        self.assertAlmostEqual(210.0, SB.theta_of({"dx_side_of_workbook": "right"}, math.radians(30.0)), delta=1e-12)
        self.assertEqual(-10.0, SB.wrap180(350.0))


@unittest.skipUnless(WORKBOOKS, "STATIONX_SAMPLES does not name the folder of the two sample workbooks")
class WithTheWorkbooks(unittest.TestCase):

    def test_the_two_sample_files_come_out_byte_for_byte(self):
        folder = temporary_folder(self)
        code, printed = quietly(MV.main, ["--out", folder, "--samples", WORKBOOKS])
        self.assertEqual(0, code, printed)
        for name in SAMPLE_FILES:
            with open(os.path.join(CV.VECTORS, name), "rb") as fh:
                committed = fh.read().replace(b"\r\n", b"\n")
            with open(os.path.join(folder, name), "rb") as fh:
                self.assertEqual(committed, fh.read(), name)
        results = CV.check(folder)
        self.assertEqual(0, sum(len(r.failures) for r in results.values()))

    def test_reading_leaves_the_workbooks_as_they_were(self):
        def digest(name):
            with open(os.path.join(WORKBOOKS, name), "rb") as fh:
                return hashlib.sha256(fh.read()).hexdigest()
        before = [digest(name) for name in SB.WORKBOOKS]
        for name in SB.WORKBOOKS:
            SB.read_workbook(os.path.join(WORKBOOKS, name))
        self.assertEqual(before, [digest(name) for name in SB.WORKBOOKS])

    def test_the_report_prints_both_samples(self):
        code, printed = quietly(SB.main, ["--samples", WORKBOOKS])
        self.assertEqual(0, code)
        self.assertIn("## SAMPLE 1", printed)
        self.assertIn("## SAMPLE 2", printed)


if __name__ == "__main__":
    unittest.main()

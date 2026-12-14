"""samples.py, and the two sample files make_vectors.py writes from the owner's workbooks.

The workbooks never enter the repository. The tests that read them run only where the environment variable
STATIONX_SAMPLES names their folder; the others need neither the workbooks nor openpyxl.
"""
import contextlib
import hashlib
import io
import math
import os
import re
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
# the document whose section 8 holds the report's tables, at the root of the repository
FACTS_GEOMETRY = os.path.join(os.path.dirname(os.path.dirname(TOOLS)), "docs", "stationx", "facts-geometry.md")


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

    def test_an_arc_fit_ends_at_the_least_squares_arc_when_the_algebraic_circle_is_not_it(self):
        """Points typed up to half a metre off the parallel: the algebraic circle fit_arc starts from is then not
        their least-squares arc (metres away here), and the answer comes from its iterations; on points exactly on
        the parallel the start is already the answer, and nothing shows whether the iterations work. That arc is
        found here by another road: the model is linear in the centre, so the best centre for given lam0 and R is
        the mean of the points less the parallel's points. With R fixed, lam0 alone is left: it is bisected where
        the cost of the rest changes slope. With R free two are left, and R is not determined to a millimetre by
        four points: there the fit has to stop where that cost is flat along lam0 and along R."""
        R, s_ref, lam = 300.0, 1132.6, 0.3
        pts = []
        for s, de, dn in ((1100.0, 0.21, -0.08), (1130.0, -0.35, 0.12), (1160.0, 0.05, 0.44), (1190.0, -0.27, -0.19)):
            e, n = arc_point(s)
            pts.append((s, e + de, n + dn))
        # about their mean, as fit_arc takes them: the smaller numbers keep more digits of the cost
        be, bn = (sum(p[k] for p in pts) / len(pts) for k in (1, 2))
        pts = [(s, e - be, n - bn) for s, e, n in pts]

        def cost(lam0, r):
            """(centre, cost) of the fit over the centre at this lam0 and R: the mean of the points less the
            parallel's points, and the squares of those about it."""
            q = [(e - (r + 4.25) * math.cos(lam0 + (s - s_ref) / r), n - (r + 4.25) * math.sin(lam0 + (s - s_ref) / r))
                 for s, e, n in pts]
            c = [sum(p[k] for p in q) / len(q) for k in (0, 1)]
            return c, sum((x - c[0]) ** 2 + (y - c[1]) ** 2 for x, y in q)

        def turning(slope, lo, hi):
            """Where `slope` turns from under 0 to over 0 between lo and hi."""
            for _ in range(60):
                mid = 0.5 * (lo + hi)
                lo, hi = (lo, mid) if slope(mid) > 0 else (mid, hi)
            return 0.5 * (lo + hi)

        lam0 = turning(lambda x: cost(x + 1e-5, R)[1] - cost(x - 1e-5, R)[1], lam - 0.01, lam + 0.01)
        c, _ = cost(lam0, R)
        ex, ey, r, l0, rms = SB.fit_arc(pts, s_ref, 4.25, R)
        self.assertEqual(R, r)
        for want, got in zip(c + [lam0], (ex, ey, l0)):
            self.assertAlmostEqual(want, got, delta=1e-9)
        self.assertAlmostEqual(math.sqrt(cost(l0, R)[1] / len(pts)), rms, delta=1e-12)
        # R free: from where the fit stopped, the cost neither falls nor rises over 1e-5 in lam0 nor over 1e-2 in R
        _, _, r, l0, _ = SB.fit_arc(pts, s_ref, 4.25, None)
        for d_lam, d_r in ((1e-5, 0.0), (0.0, 1e-2)):
            self.assertLess(abs(cost(l0 + d_lam, r + d_r)[1] - cost(l0 - d_lam, r - d_r)[1]), 1e-9)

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


def line_point(station):
    """A point of the straight secondary axis the tests invent: on the line of heading 0.4 through (500000, 2700000),
    which it passes at the station 2429.02, where model_bridge1 refers its fit to."""
    return 500000.0 + (station - 2429.02) * math.cos(0.4), 2700000.0 + (station - 2429.02) * math.sin(0.4)


def arc_point(station):
    """A point of the curved secondary axis the tests invent: on the parallel 4.25 m outside a left turn of 300 m
    about (1000, 2000), at the angle 0.3 + (station - 1132.6) / 300, the station model_bridge2 refers its fit to."""
    lam = 0.3 + (station - 1132.6) / 300.0
    return 1000.0 + 304.25 * math.cos(lam), 2000.0 + 304.25 * math.sin(lam)


def line_points():
    """Four typed points of a straight secondary axis: invented stations on the line of line_point()."""
    return [{"Axis": "P%d" % i, "Station": s, SB.X: e, SB.Y: n}
            for i, (s, (e, n)) in enumerate((s, line_point(s)) for s in (2405.0, 2429.02, 2460.0, 2520.0))]


def arc_points():
    """Four typed points of a curved secondary axis: invented stations on the parallel of arc_point()."""
    return [{"Axis": "P%d" % i, "Station": s, SB.X: e, SB.Y: n}
            for i, (s, (e, n)) in enumerate((s, arc_point(s)) for s in (1100.0, 1130.0, 1160.0, 1190.0))]


def made_up_workbook():
    """The tables compute() and the two models read, in the shape read_workbook() gives them: one profile segment,
    one section, a support and a coordinate axis, on the points of line_points()."""
    return {
        "PROFILE_DATA": [{"Segment Type": "Straight", "PVC [STATION]": 2400.0, "PVC [ELEVATION]": 100.0,
                          "PVT [STATION]": 2650.0, "PVT [ELEVATION]": 101.0}],
        "SECTION_DATA": [{"Section": "S1", "Superstructure Depth": 1.2, "Bearing Height": 0.5}],
        "AXIS_DATA": [{"Axis": "B1", "Axis Type": "Bearing axis", "Station": 2450.0, "Section": "S1",
                       "Foundation Level": 97.0, "Foundation Depth": 1.0, SB.DESIGNER_HEIGHT: 1.3},
                      {"Axis": "C1", "Axis Type": "Coordinate axis", "Station": 2475.0, "Section": "S1"}],
        "COORDINATE_DATA": line_points(),
        "Level_Verification_Calculations": []}


def support_rows(wb):
    """compute() on the straight model of the workbook `wb`."""
    return SB.compute(wb, SB.model_bridge1(wb))


CELLS = ("founding_level", "foundation_thickness", "h_designer")     # where compute() keeps a support's three cells


def support(name, station, section, kind="Bearing axis"):
    """An axis row of a support whose three cells are ints, as a workbook may hold them."""
    return {"Axis": name, "Axis Type": kind, "Station": station, "Section": section,
            "Foundation Level": 97, "Foundation Depth": 1, SB.DESIGNER_HEIGHT: 7}


def section_rows(section, points=((1, 4.0), (2, -4.0))):
    """Two points of a section by default, one on each side of the workbook's axis, each typed on the side it lies
    on: 'N' where its dX is over 0, 'S' where it is not (a point on the axis agrees with either side)."""
    return [{"Section": section, "Point": i, "ΔX": dx, "ΔY": -0.5, "North-South": "N" if dx > 0 else "S"}
            for i, dx in points]


def straight_workbook():
    """made_up_workbook() as make_vectors.v_samples needs Sample 1: its two section axes, their section's points
    and nothing in its Points sheet."""
    wb = made_up_workbook()
    wb["AXIS_DATA"] += [support("SEC06, STATION 2+463.02, LENGTH 4.00m", 2463.02, "S1"),
                        support("A1, STATION 2+429.02", 2429.02, "S1")]
    wb.update(SECTION_PROPERTY=section_rows("S1"), Points={})
    return wb


def arc_workbook(skewed="S1"):
    """The like on the points of arc_points(), as v_samples needs Sample 2: the profile 1000 to 1300, the supports S1
    and A1, each with a typed point and a theta, that of `skewed` 0.4 degrees off the model's own (a skew of its
    section), and their section's points."""
    wb = {"PROFILE_DATA": [{"Segment Type": "Straight", "PVC [STATION]": 1000.0, "PVC [ELEVATION]": 100.0,
                            "PVT [STATION]": 1300.0, "PVT [ELEVATION]": 103.0}],
          "SECTION_DATA": [{"Section": "T1", "Superstructure Depth": 1.2, "Bearing Height": 0.5}],
          "AXIS_DATA": [support("S1", 1145.0, "T1"), support("A1", 1200.0, "T1")],
          "COORDINATE_DATA": arc_points(), "Level_Verification_Calculations": [],
          "SECTION_PROPERTY": section_rows("T1"), "Points": {}}
    for r in SB.compute(wb, SB.model_of_record(wb)):
        lam = 0.3 + (r["station"] - 1132.6) / 300.0
        wb["COORDINATE_DATA"].append({"Axis": r["axis"], "Station": r["station"],
                                      "θ": r["theta_deg"] + (0.4 if r["axis"] == skewed else 0.0),
                                      SB.X: 1000.0 + 304.25 * math.cos(lam),
                                      SB.Y: 2000.0 + 304.25 * math.sin(lam)})
    return wb


def sample1_workbook():
    """The workbook of Sample 1 as the tests of the sample code need it, made up: the points of line_points(), two
    of them (P1, P2) coordinate axes with a typed theta, P1's a turn less (as ATAN2 gives an angle), P2's half a
    degree over the model's; the supports B1 and 'SEC06, STATION 2+463.02, LENGTH 4.00m' on S1; the fixed axis F1
    on S2, a section with a bearing height; 'A1, STATION 2+429.02' on S3, whose point 3 is typed 'N' at a dX
    under 0."""
    pts = line_points()
    theta = math.degrees(0.4 + 0.5 * math.pi) % 360.0
    pts[1]["θ"], pts[2]["θ"] = theta - 360.0, theta + 0.5     # the model's theta: +dX is 90 deg left of the heading
    s3 = section_rows("S3", ((1, 4.0), (2, 0.0), (3, -3.5), (4, -6.0)))
    s3[1]["North-South"] = s3[2]["North-South"] = "N"     # point 2 on the axis agrees; point 3, at dX = -3.5, does not
    return {
        "PROFILE_DATA": [{"Segment Type": "Straight", "PVC [STATION]": 2400.0, "PVC [ELEVATION]": 100.0,
                          "PVT [STATION]": 2650.0, "PVT [ELEVATION]": 101.0}],
        "SECTION_DATA": [{"Section": "S1", "Superstructure Depth": 1.2, "Bearing Height": 0.5},
                         {"Section": "S2", "Superstructure Depth": 1.5, "Bearing Height": 0.8},
                         {"Section": "S3", "Superstructure Depth": 1.4, "Bearing Height": 0.3}],
        "AXIS_DATA": [support("B1", 2450.0, "S1"), support("SEC06, STATION 2+463.02, LENGTH 4.00m", 2463.02, "S1"),
                      {"Axis": "P1", "Axis Type": "Coordinate axis", "Station": 2429.02},
                      {"Axis": "P2", "Axis Type": "Coordinate axis", "Station": 2460.0},
                      support("F1", 2440.0, "S2", "Fixed axis"), support("A1, STATION 2+429.02", 2429.02, "S3")],
        "COORDINATE_DATA": pts,
        "Level_Verification_Calculations": [],
        "SECTION_PROPERTY": section_rows("S1") + section_rows("S2", ((1, 6.0), (2, 0.0), (3, -6.0))) + s3,
        "Points": {}}


def sample2_workbook():
    """arc_workbook() with its fourth point, 'P3', typed 0.35 m east of the parallel, with the model's theta, and
    made a coordinate axis: the model of record leaves P3 out of the fit, so the fit is the generated arc, and in
    the fit P3 would move the centre; compute() gives P3 the residual of where it is typed."""
    wb = arc_workbook()
    p3 = wb["COORDINATE_DATA"][3]
    p3[SB.X] += 0.35
    p3["θ"] = math.degrees(0.3 + (1190.0 - 1132.6) / 300.0) % 360.0     # the model's theta there: the parallel's angle
    wb["AXIS_DATA"].append({"Axis": "P3", "Axis Type": "Coordinate axis", "Station": 1190.0})
    return wb


class RefusingWhatCannotBeRead(unittest.TestCase):
    """A cell or a row that cannot be read is refused by name (table, axis or segment, column): it is no longer
    turned into 0.0, a point left out of a fit or a joint left out of a profile. The tables are made up."""

    def refusal(self, function, *named):
        """`function` raises a ValueError whose message holds every string of `named`."""
        with self.assertRaises(ValueError) as raised:
            function()
        for word in named:
            self.assertIn(word, str(raised.exception))

    def test_the_made_up_workbook_reads(self):
        wb = made_up_workbook()
        b1 = support_rows(wb)[0]
        self.assertEqual(("Bearing axis", 1.2, 0.5), (b1["type"], b1["depth"], b1["bearing_height"]))
        self.assertIn("4 typed bridge-axis points", SB.model_bridge1(wb)["fit"]["method"])
        self.assertIn("4 typed bridge-axis points",
                      SB.model_bridge2(dict(wb, COORDINATE_DATA=arc_points()))["fit"]["method"])

    def test_a_support_whose_section_is_not_in_section_data_is_refused(self):
        wb = made_up_workbook()
        wb["AXIS_DATA"][0]["Section"] = "S9"
        self.refusal(lambda: support_rows(wb), "AXIS_DATA", "'B1'", "'Section'", "'S9'")
        wb["AXIS_DATA"][0]["Axis Type"] = "Coordinate axis"    # reads nothing of its section
        self.assertEqual("B1", support_rows(wb)[0]["axis"])

    def test_a_section_without_the_depth_column_is_refused(self):
        wb = made_up_workbook()
        del wb["SECTION_DATA"][0]["Superstructure Depth"]
        self.refusal(lambda: support_rows(wb), "SECTION_DATA", "'B1'", "'Superstructure Depth'")

    def test_a_bearing_axis_section_without_the_bearing_height_column_is_refused(self):
        wb = made_up_workbook()
        del wb["SECTION_DATA"][0]["Bearing Height"]
        self.refusal(lambda: support_rows(wb), "SECTION_DATA", "'B1'", "'Bearing Height'")
        wb["AXIS_DATA"][0]["Axis Type"] = "Fixed axis"         # a fixed axis reads no bearing height
        self.assertEqual(0.0, support_rows(wb)[0]["bearing_height"])

    def test_a_section_cell_that_is_no_number_is_refused(self):
        for column in ("Superstructure Depth", "Bearing Height"):
            with self.subTest(column=column):
                wb = made_up_workbook()
                wb["SECTION_DATA"][0][column] = "1,2"
                self.refusal(lambda: support_rows(wb), "SECTION_DATA", "'B1'", "'%s'" % column)

    def test_an_empty_bearing_height_cell_reads_as_zero(self):
        for column, key in (("Bearing Height", "bearing_height"), ("Superstructure Depth", "depth")):
            for empty in (None, ""):
                with self.subTest(column=column, cell=empty):
                    wb = made_up_workbook()
                    wb["SECTION_DATA"][0][column] = empty
                    self.assertEqual(0.0, support_rows(wb)[0][key])

    def test_a_named_axis_row_without_a_number_in_its_station_is_refused(self):
        for cell in (None, "2450"):
            with self.subTest(cell=cell):
                wb = made_up_workbook()
                wb["AXIS_DATA"][0]["Station"] = cell
                self.refusal(lambda: support_rows(wb), "AXIS_DATA", "'B1'", "'Station'")

    def test_a_named_axis_row_with_an_unknown_axis_type_is_refused(self):
        wb = made_up_workbook()
        wb["AXIS_DATA"][1]["Axis Type"] = "Bearing Axis"       # another spelling: the support's levels would drop out
        self.refusal(lambda: support_rows(wb), "AXIS_DATA", "'C1'", "'Axis Type'")

    def test_a_support_cell_that_is_no_number_is_refused(self):
        for column in ("Foundation Level", "Foundation Depth", SB.DESIGNER_HEIGHT):
            for cell in ("97", None, True):                  # True is an int to Python, and no number of a workbook
                with self.subTest(column=column, cell=cell):
                    wb = made_up_workbook()
                    wb["AXIS_DATA"][0][column] = cell
                    self.refusal(lambda: support_rows(wb), "AXIS_DATA", "'B1'", "'%s'" % column)

    def test_a_section_point_typed_with_a_side_that_is_neither_n_nor_s_is_refused(self):
        for typed in ("s", ""):
            with self.subTest(typed=typed):
                self.refusal(lambda: SB.side_disagrees(-4.0, typed), repr(typed))
                wb = straight_workbook()
                wb["SECTION_PROPERTY"][1]["North-South"] = typed     # read as 'S' it would agree: without a word
                self.refusal(lambda: SB.section_points(wb, SB.model_bridge1(wb), "B1"), repr(typed))

    def test_an_axis_row_without_a_name_is_skipped(self):
        wb = made_up_workbook()
        named = support_rows(wb)
        wb["AXIS_DATA"][0:0] = [{"Axis": None, "Axis Type": "Pier", "Station": "2450"}]
        self.assertEqual(named, support_rows(wb))

    def test_a_named_coordinate_row_without_a_number_is_refused(self):
        for model, points in ((SB.model_bridge1, line_points), (SB.model_bridge2, arc_points)):
            for column in ("Station", SB.X, SB.Y):
                with self.subTest(model=model.__name__, column=column):
                    wb = made_up_workbook()
                    wb["COORDINATE_DATA"] = points()
                    wb["COORDINATE_DATA"][1][column] = ""
                    self.refusal(lambda: model(wb), "COORDINATE_DATA", "'P1'", "'%s'" % column)

    def test_too_few_points_to_fit_a_line_are_refused(self):
        wb = made_up_workbook()
        wb["COORDINATE_DATA"] = line_points()[:1]
        self.refusal(lambda: SB.model_bridge1(wb), "COORDINATE_DATA", "'Station'", "needs 2")

    def test_too_few_points_to_fit_an_arc_are_refused(self):
        wb = made_up_workbook()
        wb["COORDINATE_DATA"] = arc_points()[:2]
        self.refusal(lambda: SB.model_bridge2(wb), "COORDINATE_DATA", "'Station'", "needs 3")

    def test_a_coordinate_row_with_nothing_in_it_is_skipped(self):
        wb = made_up_workbook()
        straight, curved = SB.model_bridge1(wb), SB.model_bridge2(dict(wb, COORDINATE_DATA=arc_points()))
        wb["COORDINATE_DATA"][2:2] = [{}, {"Axis": None, "Station": None, SB.X: None, SB.Y: None}]
        self.assertEqual(straight, SB.model_bridge1(wb))
        self.assertEqual(curved, SB.model_bridge2(dict(wb, COORDINATE_DATA=arc_points() + [{}])))

    def test_a_profile_without_any_segment_is_refused(self):
        for rows in ([], [{"Segment Type": "Curve", "PVC [STATION]": 0.0, "PVT [STATION]": 10.0}]):
            with self.subTest(rows=rows):
                self.refusal(lambda: SB.profile_from_segments(rows), "PROFILE_DATA", "'Segment Type'")

    def test_a_step_between_two_profile_segments_is_refused(self):
        first = made_up_workbook()["PROFILE_DATA"]
        second = {"Segment Type": "Straight", "PVC [STATION]": 2650.0, "PVC [ELEVATION]": 105.0,
                  "PVT [STATION]": 2700.0, "PVT [ELEVATION]": 106.0}
        self.refusal(lambda: SB.profile_from_segments(first + [second]), "PROFILE_DATA", "segment 2",
                     "'PVC [ELEVATION]'", "'PVT [ELEVATION]'")
        second["PVC [ELEVATION]"] = 101.0 + 1e-6           # a step of a micron is still a step
        self.refusal(lambda: SB.profile_from_segments(first + [second]), "PROFILE_DATA", "'PVC [ELEVATION]'")
        second["PVC [ELEVATION]"] = 101.0 + 1e-10          # within 1e-9 m of the last segment's PVT: the same joint
        self.assertEqual([[2700.0, 106.0, None]], SB.profile_from_segments(first + [second])[2:])


class EachValueInOnePlace(unittest.TestCase):
    """What the workbooks decide is decided once, in samples.py: the side rule, the three cells of a support, Sample
    2's model of record and its skews. make_vectors.v_samples takes them from there, on made-up tables."""

    def written(self, wb1, wb2):
        """The cases v_samples hands to write(), by file name: nothing is written."""
        cases = {}

        def keep(folder, name, title, rows, extra=None):
            cases[name] = rows
        write, MV.write = MV.write, keep
        try:
            MV.v_samples(None, wb1, wb2)
        finally:
            MV.write = write
        return cases

    def test_the_typed_side_disagrees_with_a_point_on_the_other_side_of_the_axis(self):
        self.assertEqual([True, True, False, False],
                         [SB.side_disagrees(4.0, "S"), SB.side_disagrees(-4.0, "N"),
                          SB.side_disagrees(4.0, "N"), SB.side_disagrees(-4.0, "S")])
        for typed in ("N", "S"):                          # a point on the axis agrees with either side
            self.assertFalse(SB.side_disagrees(0.0, typed))

    def test_the_three_cells_of_a_support_stay_as_the_workbook_gives_them(self):
        wb = made_up_workbook()
        wb["AXIS_DATA"][0].update({"Foundation Level": 97, "Foundation Depth": 1.5, SB.DESIGNER_HEIGHT: 7})
        b1 = support_rows(wb)[0]
        self.assertEqual([97, 1.5, 7], [b1[k] for k in CELLS])
        self.assertEqual([int, float, int], [type(b1[k]) for k in CELLS])        # an int is not turned into 97.0

    def test_the_support_cases_of_a_sample_file_carry_the_three_cells_as_they_are(self):
        cases = self.written(straight_workbook(), arc_workbook())["sample_bridge2.json"]
        for c in cases:
            if "founding_level" in c["inputs"]:
                with self.subTest(case=c["id"]):
                    self.assertEqual([97, 1, 7], [c["inputs"][k] for k in CELLS])
                    self.assertEqual([int, int, int], [type(c["inputs"][k]) for k in CELLS])

    def test_the_model_of_record_is_the_fit_named_bridge2(self):
        wb = dict(made_up_workbook(), COORDINATE_DATA=arc_points())
        m = SB.model_of_record(wb)
        self.assertEqual(SB.model_bridge2(wb, R_fixed=300.0, exclude=("P3",)), m)
        self.assertEqual("bridge2", m["name"])
        # every other fit is a named variant: another R, P3 not left out, another profile
        self.assertEqual(["bridge2_variant_R_free_without_P3", "bridge2_variant_R300_all_points",
                          "bridge2_variant_R300_without_P3_3pvi"],
                         [SB.model_bridge2(wb, exclude=("P3",))["name"], SB.model_bridge2(wb, R_fixed=300.0)["name"],
                          SB.model_bridge2(wb, R_fixed=300.0, exclude=("P3",), profile="three_pvi")["name"]])

    def test_the_typed_skews_are_the_theta_deviations_over_a_hundredth_of_a_degree(self):
        rows = [{"axis": "S1", "residual": {"theta_deg": -0.7664462}},        # 0.7664462 deg off: a skew of 0.76645
                {"axis": "A1", "residual": {"theta_deg": 0.004}}]            # under 0.01 deg: no skew
        self.assertEqual({"S1": 0.76645}, SB.typed_skews_deg(rows))

    def test_s1s_skew_in_the_sample_file_is_what_samples_computes_from_the_rows(self):
        cases = self.written(straight_workbook(), arc_workbook())["sample_bridge2.json"]
        s1 = next(c for c in cases if c["id"] == "BRIDGE2-SECTION-S1-SKEW")
        self.assertEqual((0.4, math.radians(0.4)), (s1["inputs"]["skew_deg"], s1["inputs"]["skew"]))

    def test_without_a_typed_deviation_of_s1_there_is_no_skew_for_its_section(self):
        with self.assertRaises(ValueError) as raised:
            self.written(straight_workbook(), arc_workbook(skewed="A1"))       # A1 is off the model, S1 is not
        self.assertIn("'S1'", str(raised.exception))


class TheCheckerOnAMadeUpSection(unittest.TestCase):
    """check_vectors keeps a side rule of its own: a side it does not know is a failure by name, not the other side."""

    def test_a_typed_side_that_is_neither_n_nor_s_is_recorded_not_read_as_s(self):
        point = {"point": 1, "dX_left": 4.0, "dY": -0.5, "side_typed_in_workbook": "s"}
        case = {"id": "BRIDGE1-SECTION-B1", "inputs": {"station": 2450.0, "points": [point]},
                "expected": {"points": []}}
        ck = CV.Checker()
        CV.sample_bridge(ck, case, MV.TOLERANCES, {"model": SB.model_bridge1(made_up_workbook())}, None)
        self.assertEqual(1, len(ck.fail))               # read as 'S', the point would disagree too: a second failure
        for word in ("BRIDGE1-SECTION-B1", "'s'"):
            self.assertIn(word, ck.fail[0])


class TheSampleCodeOnMadeUpWorkbooks(unittest.TestCase):
    """What ran so far only where the owner's workbooks are (WithTheWorkbooks), on two workbooks made up here: the
    two models, compute(), section_points() and make_vectors.v_samples. Their typed points lie on a line and on a
    parallel the tests generate themselves (line_point(), arc_point()), so what the sample code must give is known
    without any workbook."""

    def test_sample_1_is_the_line_through_its_typed_points_starting_right_of_it(self):
        m = SB.model_bridge1(sample1_workbook())
        fit, ra = m["fit"], m["road_axis"]
        # the line itself, unrounded: its heading and its point at the station it is referred to
        for want, got in zip(line_point(2429.02) + (0.4,), (fit["E_ref"], fit["N_ref"], fit["heading"])):
            self.assertAlmostEqual(want, got, delta=1e-9)
        self.assertAlmostEqual(0.4, ra["start_heading"], delta=1e-9)
        # the alignment starts at 2400 on the secondary axis's point there, 9.425 m to the right of the line, away
        # from its left-hand normal (-sin phi, cos phi); the start is written to 4 decimals
        e, n = line_point(2400.0)
        for want, got in zip((e + 9.425 * math.sin(0.4), n - 9.425 * math.cos(0.4)), (ra["start_e"], ra["start_n"])):
            self.assertAlmostEqual(want, got, delta=5e-5 + 1e-9)
        self.assertEqual((2400.0, [["line", 250.0, 0.0, 0.0]]), (ra["start_station"], ra["elements"]))
        self.assertEqual([[2400.0, 9.425]], m["bridge_offset"])

    def test_sample_2_is_the_arc_through_its_typed_points_with_p3_left_out(self):
        wb = sample2_workbook()
        m = SB.model_of_record(wb)
        fit, ra = m["fit"], m["road_axis"]
        self.assertEqual(300.0, fit["R_road"])
        for want, got in zip((1000.0, 2000.0), (fit["centre_e"], fit["centre_n"])):
            self.assertAlmostEqual(want, got, delta=1e-6)
        self.assertAlmostEqual(0.3, fit["lam0"], delta=1e-12)
        self.assertLess(fit["rms_m"], 1e-9)          # P3, typed off the parallel, is left out of the fit
        self.assertIn("(excluded: P3)", fit["method"])
        # P3 lies off the parallel: in the fit it would move the centre
        p3_in = SB.model_bridge2(wb, R_fixed=300.0)["fit"]
        self.assertGreater(math.hypot(p3_in["centre_e"] - 1000.0, p3_in["centre_n"] - 2000.0), 1e-3)
        # the alignment is the arc inside the parallel, from 1100 to 1260, turning left: its heading is the angle's
        # tangent, the angle + pi/2; the start is written to 4 decimals
        lam_s = 0.3 + (1100.0 - 1132.6) / 300.0
        self.assertAlmostEqual(lam_s + 0.5 * math.pi, ra["start_heading"], delta=1e-9)
        for want, got in zip((1000.0 + 300.0 * math.cos(lam_s), 2000.0 + 300.0 * math.sin(lam_s)),
                             (ra["start_e"], ra["start_n"])):
            self.assertAlmostEqual(want, got, delta=5e-5 + 1e-9)
        self.assertEqual([["arc", 160.0, round(1.0 / 300.0, 15), round(1.0 / 300.0, 15)]], ra["elements"])
        self.assertEqual([[1100.0, -4.25]], m["bridge_offset"])

    def test_compute_places_every_axis_on_the_typed_secondary_axis_at_its_station(self):
        """E and N where the points were typed, on the line and on the parallel; theta toward the workbook's +dX side,
        90 deg left of a straight's heading and the parallel's own angle outside a left turn; the residual what the
        model has less what the workbook typed. The alignment's start is written to 4 decimals: E and N to 0.1 mm."""
        for wb, model, point, theta, s0, grade, rise in (
                (sample1_workbook(), SB.model_bridge1, line_point, lambda s: math.degrees(0.4 + 0.5 * math.pi) % 360.0,
                 2400.0, 0.004, 0.235625),
                (sample2_workbook(), SB.model_of_record, arc_point,
                 lambda s: math.degrees(0.3 + (s - 1132.6) / 300.0) % 360.0, 1000.0, 0.01, 0.244375)):
            typed = {c["Axis"]: c["θ"] for c in wb["COORDINATE_DATA"] if "θ" in c}
            for r in SB.compute(wb, model(wb)):
                with self.subTest(model=model.__name__, axis=r["axis"]):
                    for want, got in zip(point(r["station"]), (r["E"], r["N"])):
                        self.assertAlmostEqual(want, got, delta=1e-4)
                    self.assertAlmostEqual(theta(r["station"]), r["theta_deg"], delta=1e-9)
                    # the profile: one straight rising from 100.0 at `s0` with the grade `grade`; the crossfall: one
                    # slope rising 2.5 % to the left, 5.75 % to the right, over the 9.425 m, the 4.25 m, of the offset
                    self.assertAlmostEqual(100.0 + grade * (r["station"] - s0), r["z_road"], delta=1e-9)
                    self.assertAlmostEqual(rise, r["rise_to_bridge_axis"], delta=1e-12)
                    self.assertAlmostEqual(r["z_road"] + rise - 0.06, r["z_structure"], delta=1e-9)
                    if r["axis"] in typed:      # the model's theta less the typed one, within half a turn either way
                        want = (theta(r["station"]) - typed[r["axis"]] + 180.0) % 360.0 - 180.0
                        self.assertAlmostEqual(want, r["residual"]["theta_deg"], delta=1e-9)
                    if r["axis"] == "P3":        # typed 0.35 m east of the model
                        # that residual along the axis and to its left (the alignment's heading is the angle + pi/2)
                        heading = 0.3 + (r["station"] - 1132.6) / 300.0 + 0.5 * math.pi
                        for want, got in zip((-0.35 * math.cos(heading), 0.35 * math.sin(heading)),
                                             (r["residual_along_axis"], r["residual_across_axis_left"])):
                            self.assertAlmostEqual(want, got, delta=1e-4)

    def test_compute_gives_each_support_its_levels_and_a_fixed_axis_no_bearing_height(self):
        """The depth is its section's; the bearing height is the section's for a bearing axis and 0.0 for a fixed
        axis, whatever its section holds; the levels are level_comparison's, given what the row holds."""
        rows = {r["axis"]: r for r in support_rows(sample1_workbook())}
        levels = ("z_pier_top", "z_foundation_top", "h_current", "diff_current_minus_designer")
        for axis, kind, depth, bearing in (("B1", "Bearing axis", 1.2, 0.5),
                                           ("SEC06, STATION 2+463.02, LENGTH 4.00m", "Bearing axis", 1.2, 0.5),
                                           ("A1, STATION 2+429.02", "Bearing axis", 1.4, 0.3),
                                           ("F1", "Fixed axis", 1.5, 0.8)):
            with self.subTest(axis=axis):
                r = rows[axis]
                self.assertEqual((kind, depth), (r["type"], r["depth"]))
                read = 0.0 if kind == "Fixed axis" else bearing
                self.assertEqual(read, r["bearing_height"])
                lc = SB.G.level_comparison(r["z_road"], r["rise_to_bridge_axis"], 0.06, depth, read,
                                           *[r[k] for k in CELLS])
                self.assertEqual([lc[k] for k in levels], [r[k] for k in levels])

    def test_section_points_mark_the_point_typed_on_the_other_side_and_no_other(self):
        wb = sample1_workbook()
        station, pts = SB.section_points(wb, SB.model_bridge1(wb), "A1, STATION 2+429.02")
        self.assertEqual(2429.02, station)
        self.assertEqual([1, 2, 3, 4], [p["point"] for p in pts])
        self.assertEqual([4.0, 0.0, -3.5, -6.0], [p["dX_left"] for p in pts])    # the workbook's +dX is the model's left
        self.assertEqual(["N", "N", "N", "S"], [p["side_typed"] for p in pts])
        self.assertEqual([False, False, True, False], [p["side_disagrees"] for p in pts])     # point 3 only
        # the section's point on the axis (dX = 0) lies on the secondary axis at the station
        for want, got in zip(line_point(2429.02), (pts[1]["E"], pts[1]["N"])):
            self.assertAlmostEqual(want, got, delta=1e-4)
        # every other section of the two workbooks has its points typed on the side they lie
        wb2 = sample2_workbook()
        for book, model, axes in ((wb, SB.model_bridge1(wb), ("B1", "SEC06, STATION 2+463.02, LENGTH 4.00m", "F1")),
                                  (wb2, SB.model_of_record(wb2), ("A1", "S1"))):
            for axis in axes:
                marked = [p["point"] for p in SB.section_points(book, model, axis)[1] if p["side_disagrees"]]
                self.assertEqual([], marked, axis)

    def test_the_two_sample_files_are_written_from_the_made_up_workbooks_and_pass_the_check(self):
        folder = temporary_folder(self)
        _, printed = quietly(MV.v_samples, folder, sample1_workbook(), sample2_workbook())
        self.assertEqual(sorted(SAMPLE_FILES), sorted(os.listdir(folder)), printed)
        # no other file a rule expects is in the folder: what the check says of these two is what there is to read
        results = CV.check(folder)
        for name in SAMPLE_FILES:
            self.assertGreater(results[name].comparisons, 0, name)
            self.assertEqual([], results[name].failures, name)


def facts_geometry():
    """The lines of facts-geometry.md, the document whose section 8 holds the report's tables."""
    with open(FACTS_GEOMETRY, encoding="utf-8") as fh:
        return fh.read().splitlines()


def cells(line):
    """The cells of one row of a Markdown table, without the spaces around them."""
    return [c.strip() for c in line.strip().strip("|").split("|")]


def table(lines, header):
    """The Markdown table among `lines` whose header row begins `header`: the cells of that row and those of every
    row under it, up to the first line that is no row. No line begins `header`: LookupError, so that nothing is
    compared with an empty table."""
    for i, line in enumerate(lines):
        if line.startswith(header):
            rows = []
            for line in lines[i + 2:]:               # past the rule under the header
                if not line.startswith("|"):
                    break
                rows.append(cells(line))
            return cells(lines[i]), rows
    raise LookupError("no line begins %r" % (header,))


def lines_under(lines, heading):
    """The lines after the one that begins `heading`, up to the next heading. No line begins `heading`: []."""
    for i, line in enumerate(lines):
        if line.startswith(heading):
            end = next((j for j in range(i + 1, len(lines)) if lines[j].startswith("#")), len(lines))
            return lines[i + 1:end]
    return []


def number(text):
    """The number `text` is; None where it is none ('-', 'none', 'SEC06')."""
    try:
        return float(text)
    except ValueError:
        return None


def to_the_digits(printed, typed):
    """The number `printed` with as many decimals as `typed`, a number as facts-geometry.md prints it (300.0000 is
    300 there, and -0.0 is 0.0): as text, to compare the two digit by digit. What is no number, as it is."""
    digits = len(typed.partition(".")[2])
    try:
        value = round(float(printed), digits)
    except ValueError:
        return printed
    return "%.*f" % (digits, value + 0.0)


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

    def test_the_other_fits_of_sample_2_are_what_section_83_prints(self):
        """Every fit of the table of facts-geometry.md 8.3: the report's line for it under 'other fits of Sample 2'
        gives the same R, rms, worst plan residual without P3 and P3 along and across, to the digits the doc prints.
        The doc's 'R = 300 m, P3 left out (the model)' is the report's 'R = 300, P3 left out (the model)'."""
        code, printed = quietly(SB.main, ["--samples", WORKBOOKS])
        self.assertEqual(0, code, printed)
        fit = re.compile(r"^- (.*): R = (\S+) m, rms (\S+) mm, worst plan residual without P3 (\S+) mm, "
                         r"P3 along (\S+) mm across (\S+) mm$")
        under = lines_under(printed.splitlines(), "### information: other fits of Sample 2")
        fits = {m.group(1): m.groups()[1:] for m in map(fit.match, under) if m}
        header, rows = table(facts_geometry(), "| Fit | R (m) |")
        for row in rows:
            label = row[0].replace(" m,", ",")       # the doc's 'R = 300 m, ...' is the report's 'R = 300, ...'
            along, across = row[4].split(" / ")
            doc = row[1:4] + [along, across]
            with self.subTest(fit=row[0]):
                self.assertIn(label, fits, "the report's lines: %s" % under)
                self.assertEqual([to_the_digits(d, d) for d in doc],
                                 [to_the_digits(got, d) for got, d in zip(fits[label], doc)], header[1:])

    def test_the_section_points_are_what_section_84_prints(self):
        """Every row of the table of facts-geometry.md 8.4: the report's row of the same sample, axis and station
        gives the same numbers, to the digits the doc prints ('0.4 (the other 33)' is 0.4), and a dash where the doc
        prints one. The report prints more rows of Sample 1 than the doc: they are no error."""
        code, printed = quietly(SB.main, ["--samples", WORKBOOKS])
        self.assertEqual(0, code, printed)
        _, printed_rows = table(printed.splitlines(), "| Sample | Axis | Station |")
        header, rows = table(facts_geometry(), "| Bridge | Axis | Station |")
        for row in rows:
            with self.subTest(row=" | ".join(row[:3])):
                of_that_axis = [r for r in printed_rows if r[:2] == row[:2]]
                same = [r for r in of_that_axis if to_the_digits(r[2], row[2]) == to_the_digits(row[2], row[2])]
                self.assertEqual(1, len(same), "the report's stations of that sample and axis: %s"
                                 % [r[2] for r in of_that_axis])
                for name, doc, got in zip(header[3:], row[3:], same[0][3:]):
                    word = doc.partition(" ")[0]            # '0.4 (the other 33)': 0.4
                    if number(word) is not None:            # a number: to the digits the doc prints
                        self.assertEqual(to_the_digits(word, word), to_the_digits(got, word), name)
                    elif doc == "-":                        # no number where the doc prints none
                        self.assertEqual("-", got, name)


if __name__ == "__main__":
    unittest.main()

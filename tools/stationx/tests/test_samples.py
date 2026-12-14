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


def line_points():
    """Four typed points of a straight secondary axis: invented stations on one line through (500000, 2700000)."""
    phi = 0.4
    return [{"Axis": "P%d" % i, "Station": s, SB.X: 500000.0 + (s - 2429.02) * math.cos(phi),
             SB.Y: 2700000.0 + (s - 2429.02) * math.sin(phi)} for i, s in enumerate((2405.0, 2429.02, 2460.0, 2520.0))]


def arc_points():
    """Four typed points of a curved secondary axis: 4.25 m outside a left turn of 300 m about (1000, 2000)."""
    def point(i, s):
        lam = 0.3 + (s - 1132.6) / 300.0
        return {"Axis": "P%d" % i, "Station": s, SB.X: 1000.0 + 304.25 * math.cos(lam),
                SB.Y: 2000.0 + 304.25 * math.sin(lam)}
    return [point(i, s) for i, s in enumerate((1100.0, 1130.0, 1160.0, 1190.0))]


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


def support(name, station, section):
    """An axis row of a support whose three cells are ints, as a workbook may hold them."""
    return {"Axis": name, "Axis Type": "Bearing axis", "Station": station, "Section": section,
            "Foundation Level": 97, "Foundation Depth": 1, SB.DESIGNER_HEIGHT: 7}


def section_rows(section):
    """Two points of a section, one on each side of the workbook's axis, both typed on the side they lie."""
    return [{"Section": section, "Point": i, "ΔX": dx, "ΔY": -0.5, "North-South": "N" if dx > 0 else "S"}
            for i, dx in ((1, 4.0), (2, -4.0))]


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

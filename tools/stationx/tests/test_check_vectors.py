"""check_vectors.py against the committed vectors in tests/StationX.Core.Tests/vectors/, and the ways it must fail."""
import collections
import contextlib
import copy
import io
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import unittest

import check_vectors as CV
import sxgeom as G

REPO = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".."))
COMMITTED = os.path.join(REPO, "tests", "StationX.Core.Tests", "vectors")

# Cases and comparisons per file, as the C# harness counts them (tests/StationX.Core.Tests/VectorTheories.cs holds
# the same table, a twin recorded on #193): a case or a value that one checker compares and the other skips shows
# here as a different count; a value that neither compares does not show at all.
COUNTS = {
    "alignment.json": (4, 464),
    "crossfall.json": (2, 254),
    "fresnel.json": (9, 18),
    "horizontal_elements.json": (11, 208),
    "level_comparison.json": (3, 24),
    "published_clothoids.json": (10, 35),
    "sample_bridge1.json": (35, 351),
    "sample_bridge2.json": (13, 167),
    "section_placement.json": (9, 270),
    "vertical.json": (9, 115),
}


def run_main(*argv):
    """check_vectors.main(argv): (exit code, printed text)."""
    out = io.StringIO()
    with contextlib.redirect_stdout(out):
        code = CV.main(list(argv))
    return code, out.getvalue()


class CopyOfTheVectors(unittest.TestCase):
    """Each test gets its own copy of the committed vectors to break."""

    def setUp(self):
        self.folder = tempfile.mkdtemp(prefix="stationx-vectors-")
        self.addCleanup(shutil.rmtree, self.folder)
        for name in COUNTS:
            shutil.copyfile(os.path.join(COMMITTED, name), os.path.join(self.folder, name))

    def edit(self, name, change):
        path = os.path.join(self.folder, name)
        with open(path, encoding="utf-8") as fh:
            doc = json.load(fh)
        change(doc)
        with open(path, "w", encoding="utf-8", newline="\n") as fh:
            json.dump(doc, fh, indent=1, ensure_ascii=False)


class TheCommittedVectors(unittest.TestCase):

    def test_the_default_folder_is_the_test_projects_vectors(self):
        self.assertEqual(os.path.normcase(COMMITTED), os.path.normcase(os.path.normpath(CV.VECTORS)))

    def test_every_file_passes_with_the_counts_the_csharp_harness_makes(self):
        results = CV.check(CV.VECTORS)
        self.assertEqual(sorted(COUNTS), sorted(results))
        for name, (cases, comparisons) in COUNTS.items():
            r = results[name]
            self.assertEqual((cases, comparisons, []), (r.cases, r.comparisons, r.failures), name)

    def test_main_reports_the_total_and_exits_0(self):
        code, text = run_main()
        self.assertEqual(0, code, text)
        cases, comparisons = (sum(column) for column in zip(*COUNTS.values()))
        self.assertIn("TOTAL %d cases, %d comparisons, 0 failures" % (cases, comparisons), text)


class WhatMustFail(CopyOfTheVectors):

    def test_a_copy_of_the_committed_vectors_passes(self):
        # the baseline of every test below: the copy itself is sound
        code, text = run_main("--vectors", self.folder)
        self.assertEqual(0, code, text)

    def test_a_value_outside_its_tolerance_fails_and_exits_1(self):
        def nudge(doc):
            doc["cases"][0]["expected"]["C"] += 1e-6      # C(0.1) ~ 0.1, tolerance 1e-9 relative
        self.edit("fresnel.json", nudge)
        results = CV.check(self.folder)
        self.assertEqual(1, len(results["fresnel.json"].failures), results["fresnel.json"].failures)
        self.assertEqual(18, results["fresnel.json"].comparisons)
        code, text = run_main("--vectors", self.folder)
        self.assertEqual(1, code)
        self.assertIn("FAIL FRESNEL-z0.1 C", text)

    def test_a_tolerance_named_after_a_field_wins_over_its_kind(self):
        # the first published circle whose Lh has its own tolerance computes Lh 1.9e-7 m from the printed value:
        # inside the file's length tolerance (1e-6 m), outside this field tolerance. The C# harness reads a field's
        # own tolerance first (Harness/Checker.cs).
        tightened = []

        def tighten(doc):
            case = next(c for c in doc["cases"] if "Lh" in c.get("tolerance", {}))
            case["tolerance"] = {"Lh": {"abs": 1e-9}}
            tightened.append(case["id"])
        self.edit("vertical.json", tighten)
        failures = CV.check(self.folder)["vertical.json"].failures
        self.assertEqual(1, len(failures), failures)
        self.assertTrue(failures[0].startswith(tightened[0] + " Lh"), failures[0])

    def test_a_case_expecting_an_error_fails_when_the_input_is_accepted(self):
        def accept(doc):
            # the stations of XF-OUTSIDE moved inside the table: the reference computes them, so the case must fail
            doc["cases"][1]["inputs"]["stations"] = [1000.0, 1400.0]
        self.edit("crossfall.json", accept)
        self.assertEqual(2, len(CV.check(self.folder)["crossfall.json"].failures))

    def test_a_case_its_rule_cannot_read_fails_and_the_rest_is_still_checked(self):
        def drop(doc):
            del doc["cases"][0]["inputs"]["z"]
        self.edit("fresnel.json", drop)
        results = CV.check(self.folder)
        failures = results["fresnel.json"].failures
        self.assertEqual(1, len(failures), failures)
        self.assertTrue(failures[0].startswith("FRESNEL-z0.1: cannot be checked: KeyError"), failures[0])
        self.assertEqual(16, results["fresnel.json"].comparisons)       # the 8 other cases, 2 values each
        self.assertEqual([], results["vertical.json"].failures)

    def test_a_missing_alignment_file_fails_every_case_that_uses_its_alignment(self):
        os.remove(os.path.join(self.folder, "alignment.json"))
        results = CV.check(self.folder)
        self.assertEqual(["the file is missing"], results["alignment.json"].failures)
        failures = results["section_placement.json"].failures
        self.assertEqual(9, len(failures), failures)
        self.assertTrue(all("the alignment of alignment.json is missing" in f for f in failures), failures)
        self.assertEqual([], results["fresnel.json"].failures)

    def test_a_file_that_is_not_json_fails(self):
        with open(os.path.join(self.folder, "fresnel.json"), "w", encoding="utf-8") as fh:
            fh.write("{ not json")
        results = CV.check(self.folder)
        self.assertEqual(1, len(results["fresnel.json"].failures), results["fresnel.json"].failures)
        self.assertTrue(results["fresnel.json"].failures[0].startswith("the file is not valid JSON"))
        self.assertEqual(1, run_main("--vectors", self.folder)[0])

    def test_a_file_with_no_rule_fails(self):
        shutil.copyfile(os.path.join(self.folder, "fresnel.json"), os.path.join(self.folder, "unknown.json"))
        results = CV.check(self.folder)
        self.assertEqual(["no rule checks this file"], results["unknown.json"].failures)
        self.assertEqual(1, run_main("--vectors", self.folder)[0])

    def test_a_missing_file_fails(self):
        os.remove(os.path.join(self.folder, "level_comparison.json"))
        results = CV.check(self.folder)
        self.assertEqual(["the file is missing"], results["level_comparison.json"].failures)
        self.assertEqual(1, run_main("--vectors", self.folder)[0])

    def test_an_empty_folder_fails(self):
        empty = tempfile.mkdtemp(prefix="stationx-empty-")
        self.addCleanup(shutil.rmtree, empty)
        code, text = run_main("--vectors", empty)
        self.assertEqual(1, code, text)


def case_named(doc, cid):
    return next(c for c in doc["cases"] if c["id"] == cid)


class WhatTheCSharpHarnessFails(CopyOfTheVectors):
    """Folder states the C# harness fails (tests/StationX.Core.Tests/Harness/VectorRunner.cs), which the checker
    must fail too."""

    def failures(self, name):
        return CV.check(self.folder)[name].failures

    def test_a_profile_refused_by_another_rule_fails(self):
        def swap(doc):
            a, b = case_named(doc, "V-ERR-OVERLAP"), case_named(doc, "V-ERR-CURVE-AT-END")
            a["inputs"]["pvis"], b["inputs"]["pvis"] = b["inputs"]["pvis"], a["inputs"]["pvis"]
        self.edit("vertical.json", swap)
        failures = self.failures("vertical.json")
        self.assertEqual(["V-ERR-CURVE-AT-END", "V-ERR-OVERLAP"], sorted(f.split(":")[0] for f in failures), failures)

    def test_a_profile_refused_for_a_malformed_value_fails(self):
        def typo(doc):
            case_named(doc, "V-ERR-PASSES-PVI")["inputs"]["pvis"][0][0] = "typo"
        self.edit("vertical.json", typo)
        failures = self.failures("vertical.json")
        self.assertEqual(1, len(failures), failures)
        self.assertTrue(failures[0].startswith("V-ERR-PASSES-PVI: expected error: the vertical curve passes"),
                        failures[0])

    def test_a_section_blocked_at_other_points_fails(self):
        def elsewhere(doc):
            case = next(c for c in doc["cases"] if "result" in c["expected"])
            case["expected"]["result"] = case["expected"]["result"].replace("[38]", "[1]")
        self.edit("sample_bridge1.json", elsewhere)
        failures = self.failures("sample_bridge1.json")
        self.assertEqual(1, len(failures), failures)
        self.assertIn("the side rule found [38]", failures[0])

    def test_an_element_end_added_or_removed_fails(self):
        def ends(change):
            self.edit("alignment.json", lambda doc: change(case_named(doc, "AL-ELEMENT-ENDS")["expected"]
                                                           ["element_starts_and_end"]))
            return self.failures("alignment.json")

        def add_one(rows):
            rows.append(dict(rows[-1]))

        def drop_two(rows):
            del rows[-2:]
        self.assertEqual(["AL-ELEMENT-ENDS: 12 element ends, expected 13"], ends(add_one))
        self.assertEqual(["AL-ELEMENT-ENDS: 12 element ends, expected 11"], ends(drop_two))

    def test_a_circle_is_built_from_its_profile_not_from_its_expected_values(self):
        # the expected circle rewritten, consistently, for R 3300 while the profile keeps its R 3000
        def rebuild(doc):
            case = case_named(doc, "V-PROFILE-B")
            circle = case["expected"]["circular_curves"][0]
            z = next(q[1] for q in case["inputs"]["pvis"] if q[0] == circle["pvi_station"])
            gg = G.circular_vc_geometry(circle["pvi_station"], z, circle["g1"], circle["g2"], 3300.0)
            circle.update({key: gg[key] for key in ("T", "s_a", "z_a", "s_e", "z_e", "Lh", "arc")}, R=3300.0)
        self.edit("vertical.json", rebuild)
        failures = self.failures("vertical.json")
        self.assertEqual(["T", "s_a", "z_a", "s_e", "z_e", "Lh", "arc"],
                         [f.split(":")[0].split()[-1] for f in failures], failures)

    def test_a_crossfall_case_reads_its_own_rows(self):
        # XF-OUTSIDE given rows of its own that hold its two stations: the reference computes them, so it must fail
        def widen(doc):
            rows = copy.deepcopy(case_named(doc, "XF-TABLE")["inputs"]["rows"])
            rows[0][0], rows[-1][0] = 990.0, 1410.0
            case_named(doc, "XF-OUTSIDE")["inputs"]["rows"] = rows
        self.edit("crossfall.json", widen)
        failures = self.failures("crossfall.json")
        self.assertEqual(2, len(failures), failures)
        self.assertTrue(all(f.startswith("XF-OUTSIDE: expected an error") for f in failures), failures)

    def test_the_crossfall_cases_pass_in_either_order(self):
        self.edit("crossfall.json", lambda doc: doc["cases"].reverse())
        self.assertEqual([], self.failures("crossfall.json"))

    def test_a_file_of_another_schema_fails(self):
        self.edit("fresnel.json", lambda doc: doc.update(schema="stationx-geometry-vectors/2"))
        self.assertEqual(["the schema is 'stationx-geometry-vectors/2', not 'stationx-geometry-vectors/1'"],
                         self.failures("fresnel.json"))

    def test_a_case_that_compares_nothing_fails(self):
        def no_points(doc):
            case_named(doc, "AL-INVERSE")["expected"]["points"] = []

        def no_stations(doc):
            case_named(doc, "XF-OUTSIDE")["inputs"]["stations"] = []
        self.edit("alignment.json", no_points)
        self.edit("crossfall.json", no_stations)
        results = CV.check(self.folder)
        self.assertEqual(["AL-INVERSE: compared nothing"], results["alignment.json"].failures)
        self.assertEqual(["XF-OUTSIDE: compared nothing"], results["crossfall.json"].failures)


# One value at each place the checker compares, with each field's kind: (file, case index, path to the block, the
# fields compared there as name:kind; a list's item as index=name:kind). A case by its index, so that the ids of the
# published cases, which carry their sources' names, are not written here.
SITES = (
    ("alignment.json", 0, "expected element_starts_and_end 0", "station:length E:length N:length heading:angle"),
    ("alignment.json", 1, "expected points 0", "E:length N:length heading:angle curvature:curvature"),
    ("alignment.json", 2, "expected points 0", "station:length offset:length"),
    ("crossfall.json", 0, "expected points 0", "qL:grade qR:grade crown:length rise:length"),
    ("fresnel.json", 0, "expected", "C:coefficient S:coefficient"),
    ("horizontal_elements.json", 0, "expected points 0", "E:length N:length heading:angle curvature:curvature"),
    ("horizontal_elements.json", 3, "expected standard_quantities",
     "A:length tau:angle X:length Y:length p:length k:length T_long:length T_short:length"),
    ("level_comparison.json", 0, "expected", "z_road:length z_structure:length z_pier_top:length "
     "z_foundation_top:length h_current:length h_designer:length diff_current_minus_designer:length "
     "diff_designer_minus_current:length"),
    ("published_clothoids.json", 0, "expected spiral_end_KE_EN", "0=E:length 1=N:length"),
    ("published_clothoids.json", 1, "expected", "E:length N:length heading:angle"),
    ("published_clothoids.json", 9, "expected", "k:length chord:length X:length Y:length p:length"),
    ("sample_bridge1.json", 0, "expected", "E:length N:length psi:angle theta_deg:angle_deg z_road:length "
     "grade:grade rise_to_bridge_axis:length z_structure:length z_pier_top:length z_foundation_top:length "
     "h_current:length diff_current_minus_designer:length diff_designer_minus_current:length"),
    ("sample_bridge1.json", 34, "expected points 0", "E:length N:length Z:length"),
    ("sample_bridge2.json", 0, "expected", "E:length N:length psi:angle theta_deg:angle_deg z_road:length "
     "grade:grade rise_to_bridge_axis:length z_structure:length z_pier_top:length z_foundation_top:length "
     "h_current:length diff_current_minus_designer:length diff_designer_minus_current:length"),
    ("sample_bridge2.json", 11, "expected points 0", "E:length N:length Z:length"),
    ("section_placement.json", 0, "expected", "E_B:length N_B:length psi:angle d:length psi_bridge:angle z_ref:length"),
    ("section_placement.json", 0, "expected points 0", "E:length N:length Z:length"),
    ("vertical.json", 0, "expected points 0", "z:length grade:grade"),
    ("vertical.json", 0, "expected circular_curves 0", "T:length s_a:length z_a:length s_e:length z_e:length "
     "Lh:length arc:length"),
    ("vertical.json", 3, "expected", "Lh:length"),
)
FIELD = re.compile(r" (\w+): actual ")


def values():
    """(file, case index, path to one value, field, kind) for every field of SITES."""
    for name, index, path, fields in SITES:
        steps = [int(step) if step.isdigit() else step for step in path.split()]
        for item in fields.split():
            key, _, field_kind = item.rpartition("=")
            field, kind = field_kind.split(":")
            yield name, index, steps + [int(key) if key else field], field, kind


class EveryComparedField(unittest.TestCase):
    """Each value is moved by a multiple of its own tolerance, all at once: ten tolerances up or down must fail each
    one once, under its own field's name; a tenth of a tolerance must fail none. So a comparison made one-sided, a
    field read under a looser kind, a tolerance widened, or a value compared with itself fails here."""

    @classmethod
    def setUpClass(cls):
        cls.docs = {}
        for name in COUNTS:
            with open(os.path.join(COMMITTED, name), encoding="utf-8") as fh:
                cls.docs[name] = json.load(fh)

    def failing_fields(self, factor):
        """{file: Counter of the failing fields} with every value moved by factor x its tolerance."""
        docs = copy.deepcopy(self.docs)
        for name, index, path, field, kind in values():
            doc = docs[name]
            case = doc["cases"][index]
            block = case
            for step in path[:-1]:
                block = block[step]
            # the tolerance a value must meet: a case's own over its file's, then a field's own over its kind's
            merged = dict(doc["tolerances"], **case.get("tolerance", {}))
            t = merged.get(field) or merged[kind]
            value = block[path[-1]]
            block[path[-1]] = value + factor * (t["abs"] if "abs" in t else t["rel"] * max(abs(value), t["floor"]))
        folder = tempfile.mkdtemp(prefix="stationx-fields-")
        self.addCleanup(shutil.rmtree, folder)
        for name, doc in docs.items():
            with open(os.path.join(folder, name), "w", encoding="utf-8", newline="\n") as fh:
                json.dump(doc, fh)
        found = {}
        for name, r in CV.check(folder).items():
            found[name] = collections.Counter(FIELD.search(f).group(1) if FIELD.search(f) else f for f in r.failures)
        return found

    def test_ten_tolerances_up_or_down_fail_every_value_once(self):
        want = {name: collections.Counter() for name in COUNTS}
        for name, _, _, field, _ in values():
            want[name][field] += 1
        for factor in (10.0, -10.0):
            with self.subTest(factor=factor):
                self.assertEqual(want, self.failing_fields(factor))

    def test_a_tenth_of_a_tolerance_fails_none(self):
        self.assertEqual({name: collections.Counter() for name in COUNTS}, self.failing_fields(0.1))


class TheScript(CopyOfTheVectors):
    """check_vectors.py run as a process: the exit code is what a caller sees, not what main() returns."""

    def run_script(self):
        done = subprocess.run([sys.executable, "-I", os.path.join(REPO, "tools", "stationx", "check_vectors.py"),
                               "--vectors", self.folder], capture_output=True, text=True, encoding="utf-8")
        return done.returncode, done.stdout + done.stderr

    def test_it_exits_0_on_the_committed_vectors_and_1_on_a_failure(self):
        code, text = self.run_script()
        self.assertEqual(0, code, text)

        def nudge(doc):
            doc["cases"][0]["expected"]["C"] += 1e-6
        self.edit("fresnel.json", nudge)
        code, text = self.run_script()
        self.assertEqual(1, code, text)
        self.assertIn("FAIL FRESNEL-z0.1 C", text)


if __name__ == "__main__":
    unittest.main()

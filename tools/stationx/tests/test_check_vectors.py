"""check_vectors.py against the committed vectors in tests/StationX.Core.Tests/vectors/, and the ways it must fail."""
import contextlib
import io
import json
import os
import shutil
import tempfile
import unittest

import check_vectors as CV

REPO = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".."))
COMMITTED = os.path.join(REPO, "tests", "StationX.Core.Tests", "vectors")

# Cases and comparisons per file, as the C# harness counts them (tests/StationX.Core.Tests/VectorTheories.cs holds
# the same table): a case or a value that one checker compares and the other skips shows here as a different count.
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


if __name__ == "__main__":
    unittest.main()

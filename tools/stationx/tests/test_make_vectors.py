"""make_vectors.py regenerates the committed vectors in tests/StationX.Core.Tests/vectors/, as git stores them."""
import contextlib
import decimal
import io
import json
import os
import shutil
import subprocess
import tempfile
import unittest

import check_vectors as CV
import make_vectors as MV
import published as P

# The eight files that use no workbook. Five come out byte for byte. Three differ only where the study cited outside
# sources: each case's "ref" now points to facts-geometry.md, and "url" is no longer written.
SAME = ("alignment.json", "crossfall.json", "horizontal_elements.json", "level_comparison.json",
        "section_placement.json")
CITED = ("fresnel.json", "published_clothoids.json", "vertical.json")


# The repository root, three folders up from this file: tools/stationx/tests/.
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))


def committed(name):
    """The committed file as git stores it at HEAD, with LF line ends (a Windows working copy may have CRLF).

    It is not read from the folder on disk: that is the generator's default output, so a file there may be one the
    generator has just rewritten.
    """
    return subprocess.run(["git", "-C", ROOT, "show", "HEAD:tests/StationX.Core.Tests/vectors/" + name],
                          capture_output=True, check=True).stdout


class TheRegeneratedVectors(unittest.TestCase):

    @classmethod
    def setUpClass(cls):
        # The committed files are read with git. Without it there is nothing to compare the generated files with.
        if shutil.which("git") is None or subprocess.run(["git", "-C", ROOT, "rev-parse", "--git-dir"],
                                                         capture_output=True).returncode != 0:
            raise unittest.SkipTest("git is needed to read the committed vectors")
        cls.folder = tempfile.mkdtemp(prefix="stationx-make-")
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            cls.code = MV.main(["--out", cls.folder])
        cls.printed = out.getvalue()

    @classmethod
    def tearDownClass(cls):
        shutil.rmtree(cls.folder)

    def generated(self, name):
        with open(os.path.join(self.folder, name), "rb") as fh:
            return fh.read()

    def test_it_writes_the_eight_files_that_need_no_workbook(self):
        self.assertEqual(0, self.code, self.printed)
        self.assertEqual(sorted(SAME + CITED), sorted(os.listdir(self.folder)))

    def test_five_files_come_out_byte_for_byte(self):
        for name in SAME:
            self.assertEqual(committed(name), self.generated(name), name)

    def test_three_files_differ_only_in_their_citations(self):
        for name in CITED:
            old = json.loads(committed(name))
            new = json.loads(self.generated(name))
            self.assertEqual([c["id"] for c in old["cases"]], [c["id"] for c in new["cases"]], name)
            for c_old, c_new in zip(old["cases"], new["cases"]):
                self.assertNotIn("url", c_new, c_new["id"])
                c_old.pop("url", None)
                c_old["ref"] = c_new["ref"]
            # the committed file with the new citations put in is the generated file, byte for byte
            self.assertEqual(json.dumps(old, indent=1, ensure_ascii=False).encode("utf-8"), self.generated(name), name)

    def test_the_published_cases_come_from_published_py(self):
        """7.1 and 7.3 are typed once, in published.py: each case carries its table's values."""
        by_id = {c["id"]: c for c in json.loads(self.generated("published_clothoids.json"))["cases"]}
        # 7.1: the table holds (northing, easting) as printed; the case writes E, N
        en = lambda k: [P.CLOTHOID_EXAMPLE[k][1], P.CLOTHOID_EXAMPLE[k][0]]  # noqa: E731
        c = by_id[MV.IDS["clothoid example"]]
        self.assertEqual({"line_start_BP_EN": en("BP"), "spiral_start_KA_EN": en("KA")},
                         {k: c["inputs"][k] for k in ("line_start_BP_EN", "spiral_start_KA_EN")})
        self.assertEqual({"spiral_end_KE_EN": en("KE"), "spiral_PI_EN": en("PI"), "curve_centre_EN": en("CEN")},
                         c["expected"])
        # 7.3: the case's names for the table's quantities
        c = by_id[MV.IDS["spiral table"]]
        self.assertEqual({"D_deg": P.SPIRAL_TABLE["D_deg"], "Ls": P.SPIRAL_TABLE["Ls_ft"]},
                         {k: c["inputs"][k] for k in ("D_deg", "Ls")})
        pub = P.SPIRAL_TABLE["printed"]
        self.assertEqual({"tau_deg": pub["DE_deg"], "k": pub["t"], "chord": pub["chord CS"], "X": pub["x"],
                          "Y": pub["y"], "p": pub["Q"]}, c["expected"])

    def test_every_citation_points_to_facts_geometry(self):
        for name in SAME + CITED:
            for case in json.loads(self.generated(name))["cases"]:
                self.assertTrue(case["ref"].startswith("facts-geometry.md "), (name, case["id"], case["ref"]))

    def test_the_regenerated_files_pass_the_checker(self):
        results = CV.check(self.folder)
        for name in SAME + CITED:
            self.assertEqual([], results[name].failures, name)

    def test_the_double_reference_stays_far_inside_every_tolerance(self):
        # the largest |sxgeom - hiprec| per file and kind, at most a hundredth of the tolerance the vectors set
        self.assertIn("Largest |double (sxgeom) - reference (hiprec)| per file and kind:", self.printed)
        expected = {
            ("alignment.json", "angle"),
            ("alignment.json", "curvature"),
            ("alignment.json", "length"),
            ("crossfall.json", "grade"),
            ("crossfall.json", "length"),
            ("fresnel.json", "coefficient"),
            ("horizontal_elements.json", "angle"),
            ("horizontal_elements.json", "curvature"),
            ("horizontal_elements.json", "length"),
            ("level_comparison.json", "length"),
            ("section_placement.json", "angle"),
            ("section_placement.json", "length"),
            ("vertical.json", "grade"),
            ("vertical.json", "length"),
        }
        self.assertEqual(expected, set(MV.DIFFS))
        for (name, kind), diff in MV.DIFFS.items():
            t = MV.TOLERANCES[kind]
            allowed = t["abs"] if "abs" in t else t["rel"] * t["floor"]
            self.assertLess(diff, allowed / 100, (name, kind))

    def test_note_diff_measures_the_exact_double(self):
        saved = dict(MV.DIFFS)
        try:
            MV.DIFFS.clear()
            MV.note_diff("x", "k", 0.1, decimal.Decimal("0.1"))
            diff = MV.DIFFS[("x", "k")]
            self.assertGreater(diff, 5e-18)
            self.assertLess(diff, 6e-18)
        finally:
            MV.DIFFS.clear()
            MV.DIFFS.update(saved)


class WhatMustFail(unittest.TestCase):

    def test_two_cases_with_one_id_are_refused(self):
        folder = tempfile.mkdtemp(prefix="stationx-make-")
        self.addCleanup(shutil.rmtree, folder)
        with self.assertRaises(ValueError):
            MV.write(folder, "x.json", "title", [{"id": "A"}, {"id": "A"}])
        self.assertEqual([], os.listdir(folder))

    def test_the_default_folder_is_the_test_projects_vectors(self):
        self.assertEqual(CV.VECTORS, MV.arguments([]).out)

    def test_a_folder_the_disk_refuses_stops_the_run(self):
        # --out names a file, so no folder can be made there: the run raises the disk's error, it never reports 0
        folder = tempfile.mkdtemp(prefix="stationx-make-")
        self.addCleanup(shutil.rmtree, folder)
        blocked = os.path.join(folder, "a-file")
        open(blocked, "w").close()
        with self.assertRaises(OSError), contextlib.redirect_stdout(io.StringIO()):
            MV.main(["--out", blocked])
        self.assertEqual(["a-file"], os.listdir(folder))


if __name__ == "__main__":
    unittest.main()

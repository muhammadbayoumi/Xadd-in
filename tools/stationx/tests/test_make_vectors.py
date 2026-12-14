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

# The citation of 24 cases of the three cited files, held as make_vectors.py writes it today and keyed by
# (file name, case id). Every other case of those files carries the citation of the committed case.
NEW_REFS = {
    ("fresnel.json", "FRESNEL-z0.1"):
        "facts-geometry.md 1.3: the definitions of C and S, and their power series summed at 60 digits",
    ("fresnel.json", "FRESNEL-z0.5"):
        "facts-geometry.md 1.3: the definitions of C and S, and their power series summed at 60 digits",
    ("fresnel.json", "FRESNEL-z1.0"):
        "facts-geometry.md 1.3: the definitions of C and S, and their power series summed at 60 digits",
    ("fresnel.json", "FRESNEL-z1.2533141373155001"):
        "facts-geometry.md 1.3: the definitions of C and S, and their power series summed at 60 digits",
    ("fresnel.json", "FRESNEL-z1.4142135623730951"):
        "facts-geometry.md 1.3: the definitions of C and S, and their power series summed at 60 digits",
    ("fresnel.json", "FRESNEL-z2.0"):
        "facts-geometry.md 1.3: the definitions of C and S, and their power series summed at 60 digits",
    ("fresnel.json", "FRESNEL-z3.0"):
        "facts-geometry.md 1.3: the definitions of C and S, and their power series summed at 60 digits",
    ("fresnel.json", "FRESNEL-z4.0"):
        "facts-geometry.md 1.3: the definitions of C and S, and their power series summed at 60 digits",
    ("fresnel.json", "FRESNEL-z6.0"):
        "facts-geometry.md 1.3: the definitions of C and S, and their power series summed at 60 digits",
    ("vertical.json", "V-PROFILE-A"): "facts-geometry.md 2.2 (symmetric and unsymmetric parabolas; exact circle)",
    ("vertical.json", "V-PROFILE-B"): "facts-geometry.md 2.2 (symmetric and unsymmetric parabolas; exact circle)",
    ("vertical.json", "V-PROFILE-C"): "facts-geometry.md 2.2 (symmetric and unsymmetric parabolas; exact circle)",
    ("vertical.json", "V-AL22-A1-SEG2"):
        "facts-geometry.md 2.3 and 7.2: the published dataset, alignment 1, vertical segment 2",
    ("vertical.json", "V-AL22-A1-SEG4"):
        "facts-geometry.md 2.3 and 7.2: the published dataset, alignment 1, vertical segment 4",
    ("published_clothoids.json", "PUB-JLANDXML-P63"):
        "facts-geometry.md 7.1: a published clothoid example, a line, a spiral and an arc printed to 1e-6 m",
    ("published_clothoids.json", "PUB-AL22-A1-SEG1"):
        "facts-geometry.md 7.2: the published dataset, alignment 1, segment 1 end = segment 2 start",
    ("published_clothoids.json", "PUB-AL22-A1-SEG2"):
        "facts-geometry.md 7.2: the published dataset, alignment 1, segment 2 end = segment 3 start",
    ("published_clothoids.json", "PUB-AL22-A1-SEG3"):
        "facts-geometry.md 7.2: the published dataset, alignment 1, segment 3 end = segment 4 start",
    ("published_clothoids.json", "PUB-AL22-A1-SEG4"):
        "facts-geometry.md 7.2: the published dataset, alignment 1, segment 4 end = segment 5 start",
    ("published_clothoids.json", "PUB-AL22-A1-SEG5"):
        "facts-geometry.md 7.2: the published dataset, alignment 1, segment 5 end = segment 6 start",
    ("published_clothoids.json", "PUB-AL22-A1-SEG6"):
        "facts-geometry.md 7.2: the published dataset, alignment 1, segment 6 end = segment 7 start",
    ("published_clothoids.json", "PUB-AL22-A1-SEG7"):
        "facts-geometry.md 7.2: the published dataset, alignment 1, segment 7 end = segment 8 start",
    ("published_clothoids.json", "PUB-AL22-A1-SEG8"):
        "facts-geometry.md 7.2: the published dataset, alignment 1, segment 8 end = segment 9 start",
    ("published_clothoids.json", "PUB-WSDOT-M22-97"):
        "facts-geometry.md 7.3: a published spiral table in US survey feet, a loose check",
}


# The repository root, three folders up from this file: tools/stationx/tests/.
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))


def committed(name):
    """The committed file as git stores it at HEAD, with LF line ends (a Windows working copy may have CRLF).

    It is not read from the folder on disk: that is the generator's default output, so a file there may be one the
    generator has just rewritten.
    """
    return subprocess.run(["git", "-C", ROOT, "show", "HEAD:tests/StationX.Core.Tests/vectors/" + name],
                          capture_output=True, check=True).stdout


def keys_at_any_depth(value):
    """Every key of every dict in value, at any depth, lists walked too: of the case, its inputs, its expected."""
    found = set()
    if isinstance(value, dict):
        found.update(value)
        value = list(value.values())
    if isinstance(value, list):
        for item in value:
            found |= keys_at_any_depth(item)
    return found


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

    def test_the_three_cited_files_hold_their_citations(self):
        for name in CITED:
            old_doc = json.loads(committed(name))
            old, new = old_doc["cases"], json.loads(self.generated(name))["cases"]
            self.assertEqual([c["id"] for c in old], [c["id"] for c in new], name)
            # every citation held in NEW_REFS belongs to a case of the file
            self.assertEqual(sorted(cid for f, cid in NEW_REFS if f == name),
                             sorted(c["id"] for c in new if (name, c["id"]) in NEW_REFS), name)
            for c_old, c_new in zip(old, new):
                where = (name, c_new["id"])
                # a case in NEW_REFS carries the citation held for it; any other case, the committed case's citation
                self.assertEqual(NEW_REFS.get(where, c_old["ref"]), c_new["ref"], where)
                # and with the citation set, and the "url" the committed case carried dropped, the cases are the same
                c_old.pop("url", None)
                c_old["ref"] = c_new["ref"]
                self.assertEqual(c_old, c_new, where)
            # and the committed document, with each case's "url" dropped and citation set, is the generated file
            # byte for byte: a change outside the cases is caught too
            self.assertEqual(json.dumps(old_doc, indent=1, ensure_ascii=False).encode("utf-8"), self.generated(name),
                             name)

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

    def test_no_case_carries_a_url(self):
        for name in SAME + CITED:
            for case in json.loads(self.generated(name))["cases"]:
                self.assertNotIn("url", keys_at_any_depth(case), (name, case["id"]))
                self.assertNotIn("http", case["ref"], (name, case["id"]))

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

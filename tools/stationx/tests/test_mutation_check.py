"""mutation_check.py: every fault it plants must fail comparisons, the clean run none, and the check must say so."""
import contextlib
import io
import json
import os
import shutil
import subprocess
import sys
import tempfile
import unittest

import check_vectors as CV
import mutation_check as MC
import sxgeom as G


class TheFaults(unittest.TestCase):

    @classmethod
    def setUpClass(cls):
        cls.rows = MC.run()

    def test_each_fault_fails_as_many_comparisons_as_section_9_4_records(self):
        # docs/stationx/facts-geometry.md 9.4: 317, 242, 80, 6, 27, 26, and none without a fault
        self.assertEqual([317, 242, 80, 6, 27, 26, 0], [r.failures for r in self.rows])
        self.assertEqual(MC.CLEAN, self.rows[-1].label)

    def test_the_verdict_is_clean(self):
        self.assertEqual([], MC.verdict(self.rows))

    def test_every_fault_is_undone(self):
        names = ("element_local", "section_frame", "_unsym_parabola", "_circular", "place_point")
        before = {n: getattr(G, n) for n in names}
        rise = G.Crossfall.rise
        MC.run()
        self.assertEqual(before, {n: getattr(G, n) for n in names})
        self.assertIs(rise, G.Crossfall.rise)

    def test_main_exits_0(self):
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            code = MC.main([])
        self.assertEqual(0, code, out.getvalue())


class WhatMustFail(unittest.TestCase):

    def test_a_fault_the_vectors_miss_fails_the_check(self):
        rows = MC.run([("a fault that changes nothing", lambda: (lambda: None))])
        self.assertEqual(["a fault that changes nothing: no comparison failed"], MC.verdict(rows))

    def test_failures_without_a_fault_fail_the_check(self):
        folder = tempfile.mkdtemp(prefix="stationx-mutation-")
        self.addCleanup(shutil.rmtree, folder)
        for name in os.listdir(CV.VECTORS):
            shutil.copyfile(os.path.join(CV.VECTORS, name), os.path.join(folder, name))
        path = os.path.join(folder, "fresnel.json")
        with open(path, encoding="utf-8") as fh:
            doc = json.load(fh)
        doc["cases"][0]["expected"]["C"] += 1e-6
        with open(path, "w", encoding="utf-8", newline="\n") as fh:
            json.dump(doc, fh, indent=1, ensure_ascii=False)
        rows = MC.run([], folder)
        self.assertEqual(["%s: 1 comparison failed" % MC.CLEAN], MC.verdict(rows))
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            self.assertEqual(1, MC.main(["--vectors", folder]))

    def test_process_exit_code(self):
        tools_dir = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
        repo_root = os.path.dirname(os.path.dirname(tools_dir))
        script = os.path.join(tools_dir, "mutation_check.py")
        vectors = os.path.join(repo_root, "tests", "StationX.Core.Tests", "vectors")

        clean = subprocess.run([sys.executable, "-I", script, "--vectors", vectors],
                               capture_output=True, text=True)
        self.assertEqual(0, clean.returncode, clean.stdout + clean.stderr)

        folder = tempfile.mkdtemp(prefix="stationx-mutation-proc-")
        self.addCleanup(shutil.rmtree, folder)
        for name in os.listdir(vectors):
            shutil.copyfile(os.path.join(vectors, name), os.path.join(folder, name))
        path = os.path.join(folder, "fresnel.json")
        with open(path, encoding="utf-8") as fh:
            doc = json.load(fh)
        doc["cases"][0]["expected"]["C"] += 1e-6
        with open(path, "w", encoding="utf-8", newline="\n") as fh:
            json.dump(doc, fh, indent=1, ensure_ascii=False)

        broken = subprocess.run([sys.executable, "-I", script, "--vectors", folder],
                                capture_output=True, text=True)
        self.assertEqual(1, broken.returncode, broken.stdout + broken.stderr)


if __name__ == "__main__":
    unittest.main()

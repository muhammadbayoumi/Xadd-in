"""Run with python -B -m unittest discover -s docs/rebarx/cases."""
import os
import unittest

import run


class BuildFolderTests(unittest.TestCase):
    def test_same_name_in_different_parents(self):
        self.assertNotEqual(run.build_folder("one/repo"), run.build_folder("two/repo"))

    def test_same_checkout_reuses_folder(self):
        self.assertEqual(run.build_folder("one/repo"), run.build_folder(os.path.abspath("one/repo")))

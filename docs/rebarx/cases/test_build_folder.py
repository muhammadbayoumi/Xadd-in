"""Run with python -B -m unittest discover -s docs/rebarx/cases. CI runs it with pytest, which leaves this folder off the path."""
import os
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from build_folder import build_folder  # noqa: E402


class BuildFolderTests(unittest.TestCase):
    def test_same_name_in_different_parents(self):
        self.assertNotEqual(build_folder("one/repo"), build_folder("two/repo"))

    def test_same_checkout_reuses_folder(self):
        self.assertEqual(build_folder("one/repo"), build_folder(os.path.abspath("one/repo")))

"""Where run.py builds: a folder of this checkout's own. It imports the standard library alone, so its test runs where openpyxl is not installed."""
import hashlib
import os
import tempfile


def build_folder(repo):
    path = os.path.normcase(os.path.realpath(repo))
    key = hashlib.sha256(os.fsencode(path)).hexdigest()[:16]
    return os.path.join(tempfile.gettempdir(), "rebarx-cases-bin-" + key)

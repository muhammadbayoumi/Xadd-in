"""hidden-run.ps1 ends every process its run started, when the run times out or the script itself is ended (#1672), and
nothing else.

The program is cmd.exe with its output sent to a log, as hidden-test.ps1 starts it. It starts a "child", which waits, and
the child leaves an "orphan": a process whose own parent has ended, as a build server's has, so a walk from parent to child
does not find it. Each is held by a handle from while it runs, so a process id used again cannot answer for it. No process
here opens a window, and each ends by itself after a minute.
"""
import ctypes
import os
import subprocess
import sys
import time
from ctypes import wintypes
from pathlib import Path

import pytest

if sys.platform != "win32":
    pytest.skip("hidden-run.ps1 is Windows' own", allow_module_level=True)

HERE = Path(__file__).resolve().parent

PROCESS = r"""
import os, subprocess, sys, time
role, folder = sys.argv[1:3]
def start(other): subprocess.Popen([sys.executable, __file__, other, folder])
def wait_for(other):
    while not os.path.exists(os.path.join(folder, other + ".id")): time.sleep(0.05)
if role == "parent":            # of the orphan: it ends at once
    start("orphan")
    sys.exit()
if role in ("child", "ends"):
    start("parent")
    wait_for("orphan")
with open(os.path.join(folder, role + ".new"), "w") as file: file.write(str(os.getpid()))
os.rename(os.path.join(folder, role + ".new"), os.path.join(folder, role + ".id"))
if role == "ends": sys.exit(7)  # a run that ends by itself
time.sleep(60)
"""

kernel32 = ctypes.WinDLL("kernel32", use_last_error=True)
kernel32.OpenProcess.restype = wintypes.HANDLE
kernel32.OpenProcess.argtypes = [wintypes.DWORD, wintypes.BOOL, wintypes.DWORD]
kernel32.WaitForSingleObject.argtypes = [wintypes.HANDLE, wintypes.DWORD]
kernel32.TerminateProcess.argtypes = [wintypes.HANDLE, wintypes.UINT]
kernel32.CloseHandle.argtypes = [wintypes.HANDLE]
TERMINATE_AND_SYNCHRONIZE = 0x0001 | 0x00100000


class Run:
    """One run of hidden-run.ps1, and the processes it started, each held by a handle."""

    def __init__(self, folder, role, seconds):
        self.folder, self.held = folder, {}
        self.log = folder / "run.log"
        process = folder / "process.py"
        process.write_text(PROCESS, encoding="utf-8")
        inner = f'"{sys.executable}" "{process}" {role} "{folder}" > "{self.log}" 2>&1'
        self.script = subprocess.Popen(
            ["powershell.exe", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass",
             "-File", str(HERE / "hidden-run.ps1"), "-Exe", os.environ["ComSpec"],
             "-Arguments", f'/s /c "{inner}"', "-TimeoutSec", str(seconds)],
            stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, creationflags=subprocess.CREATE_NO_WINDOW)

    def hold(self, *roles):
        """Waits until each process runs, and holds it."""
        end = time.monotonic() + 30
        for role in roles:
            file = self.folder / (role + ".id")
            while not file.exists():
                assert time.monotonic() < end, f"{role} did not start"
                time.sleep(0.05)
            handle = kernel32.OpenProcess(TERMINATE_AND_SYNCHRONIZE, False, int(file.read_text()))
            assert handle, f"{role} had ended before the run did: error {ctypes.get_last_error()}"
            self.held[role] = handle

    def running(self, ms=0):
        """The held processes that still run, each given ms to end."""
        return [role for role, handle in self.held.items() if kernel32.WaitForSingleObject(handle, ms) != 0]

    def close(self):
        for handle in self.held.values():
            kernel32.TerminateProcess(handle, 1)
            kernel32.CloseHandle(handle)
        self.script.kill()
        self.script.communicate()  # last: a process left running holds the script's output open


@pytest.fixture
def start(tmp_path):
    runs = []

    def begin(role, seconds):
        runs.append(Run(tmp_path, role, seconds))
        return runs[-1]

    yield begin
    for run in runs:
        run.close()


@pytest.fixture
def bystander():
    """Another session's process, of the same program: no run may end it."""
    process = subprocess.Popen([sys.executable, "-c", "import time; time.sleep(120)"], creationflags=subprocess.CREATE_NO_WINDOW)
    yield process
    process.kill()
    process.wait()


def test_a_timeout_ends_every_process_the_run_started_and_no_other(start, bystander):
    run = start("child", 15)
    run.hold("child", "orphan")
    output, _ = run.script.communicate(timeout=60)

    assert run.running() == []
    assert bystander.poll() is None
    assert output.startswith("timed out")  # with no line before it that says some had not ended
    assert run.script.returncode == 99
    run.log.unlink()  # as hidden-test.ps1 does next: a process that still ran would hold it


def test_ending_the_script_ends_its_run(start, bystander):
    run = start("child", 60)
    run.hold("child", "orphan")
    run.script.kill()

    assert run.running(ms=10000) == []
    assert bystander.poll() is None


def test_a_run_that_ends_by_itself_gives_its_code_and_ends_nothing(start):
    run = start("ends", 60)
    run.hold("orphan")
    output, _ = run.script.communicate(timeout=60)

    assert run.script.returncode == 7, output
    assert "timed out" not in output
    assert run.running() == ["orphan"]

"""Makes round 8's copies of the key-and-break and twin runs (1299c, #1299 stage 5 round 8), from round 6's, which round 7's
page names and GitHub keeps as they ran. Two things changed under them in round 8:
- the ring's corners are chosen once, before the paint, as first and last, which the words' centring reads too; the
  ring's break now rounds the ring's two frames at every corner, and leaves the words' centring as it is;
- ChoiceRowConceptTests.cs reads what the row only has since round 8, so the runs on an older ChoiceRow.cs set it aside
  with ChoiceRowLookTests.cs, put both back, and say so in their headers.
Usage: python -I -X utf8 make_r8_scripts.py <scratch 1299c folder>"""
import pathlib, sys

S = pathlib.Path(sys.argv[1])


def edit(text, old, new, count=1):
    n = text.count(old)
    if n != count:
        sys.exit("found %d times, not %d: %r" % (n, count, old[:100]))
    return text.replace(old, new)


raw = (S / "keys-and-break-r6.ps1").read_bytes().decode("utf-8")
crlf = "\r\n" in raw
t = raw.replace("\r\n", "\n")
t = edit(t, "# The second break run (stage 5 round 3): the ring's corners all rounded again, as before the fix, and the corner test run.\n"
            "$corners = '                bool left = !grouped || segment.GroupLeft >= 0, right = !grouped || segment.GroupRight <= box.Width;'\n"
            "$lines = [System.IO.File]::ReadAllLines($file)\n"
            "$at = [Array]::IndexOf($lines, $corners)\n"
            "if ($at -lt 0) { throw \"no line choosing the ring's corners in ChoiceRow.cs\" }\n"
            "$lines[$at] = '                bool left = true, right = true;'\n"
            "[System.IO.File]::WriteAllLines($file, $lines)\n",
         "# The second break run (stage 5 round 3): the ring's corners all rounded again, as before the fix, and the corner test run.\n"
         "# Since round 8 the corners are chosen once, as first and last, which the words' centring reads too: the break rounds\n"
         "# the ring's two frames at every corner, and leaves the centring as it is.\n"
         "$frames = @('Frame(whole, radius, ring, first, last))', 'Math.Max(1, radius - ring), band, first, last))')\n"
         "$lines = [System.IO.File]::ReadAllLines($file)\n"
         "$ats = @()\n"
         "foreach ($f in $frames) {\n"
         "    $found = @(0..($lines.Length - 1) | Where-Object { $lines[$_].Contains($f) })\n"
         "    if ($found.Count -ne 1) { throw \"the ring's frame '$f' is in ChoiceRow.cs $($found.Count) times, not once\" }\n"
         "    $lines[$found[0]] = $lines[$found[0]].Replace($f, $f.Replace('first, last))', 'true, true))'))\n"
         "    $ats += $found[0] + 1\n"
         "}\n"
         "[System.IO.File]::WriteAllLines($file, $lines)\n")
t = edit(t, "$headC = \"# #1299c break run 2: ChoiceRow.cs line $($at + 1), the ring's corners all rounded (left = true, right = true), then",
         "$headC = \"# #1299c break run 2: ChoiceRow.cs lines $($ats -join ' and '), the ring's two frames rounded at every corner (first, last made true, true), then")
# The runs on an older ChoiceRow.cs: the concept tests set aside with the look tests, and put back.
t = edit(t, "Remove-Item 'tests/Platform.Tests/Window/ChoiceRowLookTests.cs'\n",
         "Remove-Item 'tests/Platform.Tests/Window/ChoiceRowLookTests.cs', 'tests/Platform.Tests/Window/ChoiceRowConceptTests.cs'\n", 2)
t = edit(t, "    git checkout HEAD -- platform/mbi.platform/Window/ChoiceRow.cs tests/Platform.Tests/Window/ChoiceRowLookTests.cs\n",
         "    git checkout HEAD -- platform/mbi.platform/Window/ChoiceRow.cs tests/Platform.Tests/Window/ChoiceRowLookTests.cs tests/Platform.Tests/Window/ChoiceRowConceptTests.cs\n", 2)
t = edit(t, "git status --short platform/mbi.platform/Window/ChoiceRow.cs tests/Platform.Tests/Window/ChoiceRowKeyTests.cs tests/Platform.Tests/Window/ChoiceRowLookTests.cs\n",
         "git status --short platform/mbi.platform/Window/ChoiceRow.cs tests/Platform.Tests/Window/ChoiceRowKeyTests.cs tests/Platform.Tests/Window/ChoiceRowLookTests.cs tests/Platform.Tests/Window/ChoiceRowConceptTests.cs\n")
t = edit(t, "param([string]$Root, [string]$Notes, [switch]$KeysOnly)\n",
         "param([string]$Root, [string]$Notes, [switch]$KeysOnly)\n"
         "# Round 8's copy of keys-and-break-r6.ps1 (make_r8_scripts.py says what changed in it).\n")
# Their headers say both are set aside.
SAID_OLD = "ChoiceRowLookTests.cs set aside for the run, as it tests the line's looks, which that row lacks"
SAID_NEW = ("ChoiceRowLookTests.cs and ChoiceRowConceptTests.cs set aside for the run, as they test the line's looks and the row against concept v26, which that row lacks")
t = edit(t, SAID_OLD, SAID_NEW, 2)
(S / "keys-and-break-r8.ps1").write_bytes((t.replace("\n", "\r\n") if crlf else t).encode("utf-8"))

raw = (S / "twin-runs-r6.ps1").read_bytes().decode("utf-8")
crlf = "\r\n" in raw
t = raw.replace("\r\n", "\n")
t = edit(t, "    Remove-Item 'tests/Platform.Tests/Window/ChoiceRowLookTests.cs'\n",
         "    Remove-Item 'tests/Platform.Tests/Window/ChoiceRowLookTests.cs', 'tests/Platform.Tests/Window/ChoiceRowConceptTests.cs'\n")
t = edit(t, "    git checkout HEAD -- platform/mbi.platform/Window/ChoiceRow.cs tests/Platform.Tests/Window/ChoiceRowLookTests.cs\n",
         "    git checkout HEAD -- platform/mbi.platform/Window/ChoiceRow.cs tests/Platform.Tests/Window/ChoiceRowLookTests.cs tests/Platform.Tests/Window/ChoiceRowConceptTests.cs\n")
t = edit(t, "    git checkout HEAD -- platform/mbi.platform/Window/ChoiceRow.cs platform/mbi.platform/Drawing/DrawingCanvas.cs tests/Platform.Tests/Window/ChoiceRowLookTests.cs\n",
         "    git checkout HEAD -- platform/mbi.platform/Window/ChoiceRow.cs platform/mbi.platform/Drawing/DrawingCanvas.cs tests/Platform.Tests/Window/ChoiceRowLookTests.cs tests/Platform.Tests/Window/ChoiceRowConceptTests.cs\n")
t = edit(t, "git status --short platform/mbi.platform/Window/ChoiceRow.cs platform/mbi.platform/Drawing/DrawingCanvas.cs tests/Platform.Tests/Window/ChoiceRowLookTests.cs\n",
         "git status --short platform/mbi.platform/Window/ChoiceRow.cs platform/mbi.platform/Drawing/DrawingCanvas.cs tests/Platform.Tests/Window/ChoiceRowLookTests.cs tests/Platform.Tests/Window/ChoiceRowConceptTests.cs\n")
t = edit(t, "param([string]$Root, [string]$Notes, [string]$Before)\n",
         "param([string]$Root, [string]$Notes, [string]$Before)\n"
         "# Round 8's copy of twin-runs-r6.ps1: the concept tests set aside with the look tests (make_r8_scripts.py).\n")
t = edit(t, SAID_OLD, SAID_NEW)
(S / "twin-runs-r8.ps1").write_bytes((t.replace("\n", "\r\n") if crlf else t).encode("utf-8"))
print("written keys-and-break-r8.ps1 and twin-runs-r8.ps1")

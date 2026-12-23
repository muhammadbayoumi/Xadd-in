"""#1377 task 3's pictures: the capture-only patch, applied to a build's tree and never committed to a PR. A copy of task 2's
(../task2/capture_patch.py).

    python -I -X utf8 capture_patch.py <checkout root>

It makes two changes, and nothing else:
- tools/gallery/ScenarioCatalog.cs: MBI_GALLERY_ONLY keeps the scenarios whose state is one of its '|'-separated
  states, so a capture takes only the states the pictures show (the mock branch's filter, #1377 stage 4, matched by
  equality here because the TableEditor states hold commas);
- tools/gallery/RebarXScenarios.cs: RebarX's pages are drawn at the window's least size too, 600 x 400
  (WindowSizes.MinimumWidth, MinimumHeight), beside 1100 x 640.
Undo it with: git checkout -- tools/gallery/ScenarioCatalog.cs tools/gallery/RebarXScenarios.cs
"""
import io
import pathlib
import sys

CRLF = chr(13) + chr(10)


def edit(path, swaps):
    raw = path.read_bytes()
    text = raw.decode("utf-8")
    for old, new in swaps:
        if text.count(old) != 1:
            raise SystemExit("%s: %r occurs %d times" % (path, old, text.count(old)))
        text = text.replace(old, new)
    path.write_bytes(text.encode("utf-8"))
    print("patched", path.name)


root = pathlib.Path(sys.argv[1])
only = CRLF.join([
    ".Concat(RebarXScenarios.All()).ToList());",
    "",
    "        // #1377 task 3's pictures, a capture-only patch that never merges: MBI_GALLERY_ONLY keeps the scenarios whose state",
    "        // is one of its '|'-separated states.",
    "        private static IReadOnlyList<Scenario> Only(List<Scenario> all)",
    "        {",
    "            string only = System.Environment.GetEnvironmentVariable(\"MBI_GALLERY_ONLY\");",
    "            return string.IsNullOrEmpty(only) ? all : all.Where(s => only.Split('|').Contains(s.State)).ToList();",
    "        }",
])
edit(root / "tools/gallery/ScenarioCatalog.cs", [
    ("All = DialogScenarios.All()", "All = Only(DialogScenarios.All()"),
    (".Concat(RebarXScenarios.All()).ToList();", only),
])
edit(root / "tools/gallery/RebarXScenarios.cs", [
    ("private static readonly ScenarioSize[] Sizes = { ScenarioSize.Logical(1100, 640) };",
     "private static readonly ScenarioSize[] Sizes = { ScenarioSize.Logical(1100, 640), "
     "ScenarioSize.Logical(WindowSizes.MinimumWidth, WindowSizes.MinimumHeight) };"),
])

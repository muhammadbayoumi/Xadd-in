# Capture-only patch of a scratch copy of the gallery (never committed): only RebarX's data states of Pile types and
# Cage, each at the working size and at the window's minimum size (600 x 400, WindowSizes), for #1378 part 2's pictures.
import sys

root = sys.argv[1]
catalog = root + "/tools/gallery/ScenarioCatalog.cs"
s = open(catalog, encoding="utf-8").read()
old = "DialogScenarios.All().Concat(WindowScenarios.All()).Concat(CanvasScenarios.All()).Concat(TableEditorScenarios.All()).Concat(TableViewScenarios.All()).Concat(RebarXScenarios.All()).ToList();"
assert old in s, "catalog line moved"
s = s.replace(old, "RebarXScenarios.All().Where(x => x.State.EndsWith(\"-data-pile-types\") || x.State.EndsWith(\"-data-cage\")).ToList();")
open(catalog, "w", encoding="utf-8").write(s)

rebarx = root + "/tools/gallery/RebarXScenarios.cs"
s = open(rebarx, encoding="utf-8").read()
old = 'yield return Make(pack.Item1 + "-data-" + page, () => OpenTakingData(theme, newWorkbook: false), page);'
assert old in s, "data state line moved"
s = s.replace(old, 'yield return Make(pack.Item1 + "-data-" + page, () => OpenTakingData(theme, newWorkbook: false), page, '
                   'new[] { ScenarioSize.Logical(1100, 640), ScenarioSize.Logical(WindowSizes.MinimumWidth, WindowSizes.MinimumHeight) });')
open(rebarx, "w", encoding="utf-8").write(s)
print("patched", root)

# StationX vector tools

The independent reference behind the StationX test vectors in
[`tests/StationX.Core.Tests/vectors/`](../../tests/StationX.Core.Tests/vectors/). It is not product code: the product
is C#, in [`modules/stationx/mbi.stationx.core`](../../modules/stationx/mbi.stationx.core/). The facts it computes are
written in [`docs/stationx/facts-geometry.md`](../../docs/stationx/facts-geometry.md).

Python 3, standard library only, except where `samples.py` reads the owner's two workbooks, with openpyxl.

| File | What it does |
|---|---|
| `sxgeom.py` | The geometry in double precision: horizontal elements and the alignment with its inverse, a secondary axis at an offset, the vertical profile, crossfall, placing a section, the level comparison. Written so that it ports line by line. |
| `check_vectors.py` | Recomputes every vector file from its inputs with `sxgeom.py` and compares the expected values the C# harness compares, within the file's tolerances, failing what the harness fails. |
| `hiprec.py` | The same geometry at 60 significant digits (Python's `decimal`), sharing no code with `sxgeom.py`: the reference the expected values come from. |
| `check_methods.py` | Measures the error of `sxgeom.py`'s methods against `hiprec.py` (facts-geometry.md 1.3 and 1.4 record the results). |
| `mutation_check.py` | Plants one fault at a time in `sxgeom.py`, in memory, and checks that the vectors catch each (facts-geometry.md 9.4). |
| `circle_vs_parabola.py` | How far a parabola departs from an exact circular vertical curve (facts-geometry.md 2.3). |
| `published.py` | Computes the published examples of facts-geometry.md section 7 from their printed inputs and prints each result against the printed values. |
| `samples.py` | The two samples, as test examples only: reads the owner's two workbooks (their saved values; nothing is written back), fits each alignment to the secondary axis's typed points, and reports every support and coordinate axis against the workbook (facts-geometry.md section 8). |
| `make_vectors.py` | Writes the vector files: expected values from `hiprec.py`, each also computed with `sxgeom.py`. |

## Regenerate the vectors

From the repository root:

```
python -I tools/stationx/make_vectors.py --samples DIR
```

It writes every file into the test project's `vectors/` folder (`--out DIR` writes them elsewhere), then prints the
largest difference between `sxgeom.py` and `hiprec.py` per file and kind. `check_vectors.py` and
`mutation_check.py` then confirm the files.

The default output folder is the committed one, `tests/StationX.Core.Tests/vectors/`. The tests compare the generated
files with git's copy of them (`HEAD`), so running the generator does not hide a difference. `--out <folder>`
regenerates them without touching the committed files.

The two samples, `sample_bridge1.json` and `sample_bridge2.json`, come from the owner's two workbooks, which never
enter the repository: `--samples DIR` names their folder. Without it those two files are not written and the
committed ones stay as they are; a missing workbook stops the run before any file is written.

Seven files come out byte for byte as committed. In `fresnel.json`, `vertical.json` and `published_clothoids.json`
only the citations differ: each case's `ref` points to a section of facts-geometry.md, and no `url` is written.
The ids of the published cases stay as committed, because the C# harness chooses how to check a published case by
its id.

## Check the vectors

From the repository root:

```
python -I tools/stationx/check_vectors.py
```

It prints one line per file and the total. The exit code is 1 when a file is missing, has another schema or no rule,
a case cannot be read or compares nothing, a refusal is not the case's own, or a value is outside its tolerance.
`--vectors DIR` checks another folder.

```
python -I tools/stationx/mutation_check.py
```

It prints each fault with the comparisons it failed. The exit code is 1 when a fault fails none, or when the run
without a fault fails any. `check_methods.py` and `circle_vs_parabola.py` print their measures and exit 0.

## Tests

```
python -I -m unittest discover -s tools/stationx -v
```

The three tests that read the workbooks run only where the environment variable `STATIONX_SAMPLES` names their
folder; the others need neither the workbooks nor openpyxl.

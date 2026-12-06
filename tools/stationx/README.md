# StationX vector tools

The independent reference behind the StationX test vectors in
[`tests/StationX.Core.Tests/vectors/`](../../tests/StationX.Core.Tests/vectors/). It is not product code: the product
is C#, in [`modules/stationx/mbi.stationx.core`](../../modules/stationx/mbi.stationx.core/). The facts it computes are
written in [`docs/stationx/facts-geometry.md`](../../docs/stationx/facts-geometry.md).

Python 3, standard library only.

| File | What it does |
|---|---|
| `sxgeom.py` | The geometry in double precision: horizontal elements and the alignment with its inverse, a secondary axis at an offset, the vertical profile, crossfall, placing a section, the level comparison. Written so that it ports line by line. |
| `check_vectors.py` | Recomputes every vector file from its inputs with `sxgeom.py` and compares each expected value within the file's tolerances, as the C# harness does. |

## Check the vectors

From the repository root:

```
python -I tools/stationx/check_vectors.py
```

It prints one line per file and the total. The exit code is 1 when a file is missing, a file has no rule, a case
cannot be read, or a value is outside its tolerance. `--vectors DIR` checks another folder.

## Tests

```
python -I -m unittest discover -s tools/stationx -v
```

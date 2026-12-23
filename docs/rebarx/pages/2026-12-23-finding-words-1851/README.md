# The warnings page in plain sentences (#1851)

The page an export saves, before (main at `149f0fa3`) and after (`21487643`, on #1853):

- `warnings-09.png`, `warnings-13.png`: cases `09-diameter-700` and `13-wrong-input`. Every sentence on these two is #1853's.
- `warnings-piles.png`: a sample made for #1851, a type with five faulty piles and four pile caps rows, to show its own sentences.

`print-warnings.cs.txt` printed them, as a temporary test in RebarX.UI.Tests of each checkout; set its <folder> first.
`compose.py` sets the prints side by side.

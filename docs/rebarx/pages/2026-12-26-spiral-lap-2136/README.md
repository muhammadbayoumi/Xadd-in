# #2136: ACI's 1.3 for bars cast over concrete, and the lap of a pile's spiral (2026-12-26)

**When the 1.3 is due:** a horizontal bar with more than 300 mm of fresh concrete placed below it (ACI 318-25, Table 25.4.2.5). The code does not name a pile's spiral. The bar lies almost flat, nearly all of it has that much concrete below, and the commentary (R25.4.2.5) says to consider the factor for inclined bars too. So the page counts it, and says that the design engineer decides.

**What changes the question:** the code lets the length come from its short table (25.4.2.3) or from its full equation (25.4.2.4a). By the equation, with the 1.3 in it, these piles need a shorter lap than RebarX gives today. It takes the pile's own cover and pitch: 100 and 150 here.

| B500B, f'c 30 | Lap, H12 | Lap, H16 | Spiral, Ø1200, 9 m cage | Spiral, Ø1500, 30 m cage | 24 piles |
|---|---|---|---|---|---|
| **A (recommended):** as today | 780 | 1,040 | 184.2 kg | 1,415.0 kg | |
| B: 1.3 on the short table | 1,020 | 1,360 | 187.8 | 1,455.5 | +87 and +973 kg |
| C: the full equation, 1.3 in it | 624 | 832 | 181.9 | 1,387.4 | −56 and −662 kg |

A covers the equation while the pitch is at least 4.02 bar diameters, and the cover to the bar's centre at least 2.01. Below that it would need checking.

- **The artifact:** https://claude.ai/artifact/MTH8fazDxbB5zFYXfuz63Z
- **The record:** #2136. The owner has not answered yet.

## Rebuild

```
python -X utf8 build.py --model <checkout>/tools/rebarx/pile_model.py --out index.html
```

**The owner's answer, 2026-12-27:** A, the recommended: the lap stays as it is. His words, for this and the other questions put to him together through the coordinator: «بالنسبة للاسئلة موافق على الموصى به».

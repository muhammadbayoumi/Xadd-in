# RebarX: the owner's 18 m pile, how it is cut (2026-12-20)

The owner's own pile: 18 m, Ø32 main bars with a 2 m lap, and a spiral in three 6 m zones (Ø16@100, Ø12@100, Ø12@150). It is drawn as RebarX cuts it today and under #1214's recommended lap rule. The diameter (1,000 mm) and the cover (75 mm) are assumed, and the page says so. Artifact: https://claude.ai/artifact/MRvNczrrSeqakWeNzWTikt

The cage-segment rule the owner raised next (#1222) is not drawn yet.

- `build.py` reuses the drawing helpers of `../2026-12-20-spiral-laps-and-cap/build.py`. It checks its runs against the model's `spiral_bars` and `longitudinal_bars`.

Rebuild from the repository root:

    python -I docs/rebarx/pages/2026-12-20-owner-pile-18m/build.py --model tools/rebarx/pile_model.py --out docs/rebarx/pages/2026-12-20-owner-pile-18m/index.html

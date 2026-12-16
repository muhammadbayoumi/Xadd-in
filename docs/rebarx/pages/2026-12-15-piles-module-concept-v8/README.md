# RebarX concept page, v8 (2026-12-15)

The owner's concept page for RebarX is the artifact "Piles module concept"
(https://claude.ai/artifact/9mKjkWyxTwosBxpHWAMGBL, slug `46f961dd-e409-4de5-80fc-ca4c72741fc3`, version
`1797363302-f36d`). Its plan is #310.

v8 is v7 with the owner's decision of 2026-12-15: «احفظ تفصيل الرأس والطرف كأعمدة في PileTypes» (#344
issuecomment-7747280427, #310 issuecomment-7747281077).

The head and toe detail from study #344 is now seven columns of `RebarX_PileTypes`:
- cap depth;
- embedment;
- clear space below the cap top;
- Ld;
- critical section a;
- projection P;
- toe setback.

How v8 shows them:
- **Pile types:** the seven columns appear in italics, with a dashed frame, in the table.
- **Cage:** the open type's detail, its check and its change to the schedule show under its page.
- **Blank values:** a type whose seven values are blank shows **Cage only** on the Cage page and on the schedule.
- **No separate page:** v7's Head and toe page is gone.

All of it stays marked **Later · #344**. The numbers are the study's example D1 on type P1, recomputed and asserted in
`build.py`.

v1 to v7 are copied unchanged, with their hashes pinned.

## Rebuild

    python -I docs/rebarx/pages/2026-12-15-piles-module-concept-v8/build.py . docs/rebarx/pages/2026-12-15-piles-module-concept-v8

## Adding a version

Never edit a published version file. A later version goes in a new dated folder with its own builder. That builder
copies every earlier version file unchanged and adds a row at the top of `VERSIONS` in the switcher.
